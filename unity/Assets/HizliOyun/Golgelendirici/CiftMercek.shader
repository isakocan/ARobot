// Çift balık gözü kareyi (1280x720) yansıtma ağına kaplar. ARaki/DualFisheye ile aynı mercek ölçüleri kullanılır, iki farkı var.
// 1) Büyütme Catmull-Rom: tırtık yapmaz, bulanıklaştırmaz. Görüntüye başka efekt konmaz (kullanıcı, 25 Ara), yalnız merceğin kendi kenar kararması geri alınır.
// 2) Birleşme yeri: iki mercek birkaç santim ayrı durduğu için yakın cisimler ±7,5° karışımda iki kere görünüyordu.
// MercekDikis.cs her karede birleşme çemberi boyunca iki görüntü arasındaki kaymayı ölçer, burada iki yana 10° içinde yayılarak kapatılır.
Shader "HizliOyun/CiftMercek"
{
    Properties
    {
        _MainTex ("Çift balık gözü kare", 2D) = "black" {}
        _Lens1 ("Lens 1: merkez x, y (px), ölçek (px/rad), eğrilik", Vector) = (318.20, 316.51, 189.07, -0.0280)
        _Lens2 ("Lens 2: merkez x, y (px), ölçek (px/rad), eğrilik", Vector) = (960.28, 317.94, 190.24, -0.0256)
        _FrameSize ("Kare boyutu (px)", Vector) = (1280, 720, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_HizliDikis); SAMPLER(sampler_HizliDikis);   // çember boyunca x: kayma (radyan), y: ln parlaklık oranı
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _Lens1;
                float4 _Lens2;
                float4 _FrameSize;
                float4 _MainTex_TexelSize;
            CBUFFER_END
            float4x4 _Mount;          // robot → kamera (takılış açısı)
            float4x4 _Lens2Rotation;
            float _HizliDikisVar;     // 0: henüz ölçülmedi, kayma sıfır

            #define YAY 0.17453       // kaymanın yayıldığı açı (10°)
            #define BANT 0.028        // iki görüntünün karıştığı dar bant (±1,6°)

            struct Giris { float4 yer : POSITION; };
            struct Ara { float4 yer : SV_POSITION; float3 yon : TEXCOORD0; };
            Ara vert(Giris i) { Ara o; o.yer = TransformObjectToHClip(i.yer.xyz); o.yon = i.yer.xyz; return o; }

            float3 Al(float2 uv) { return sqrt(max(0, SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb)); }
            // Catmull-Rom bikubik: büyütürken bulanıklaştırmaz, 9 çift doğrusal örnekle
            float3 Bikubik(float2 uv)
            {
                float2 size = _MainTex_TexelSize.zw, p = uv * size, t1 = floor(p - 0.5) + 0.5, f = p - t1;
                float2 w0 = f * (-0.5 + f * (1.0 - 0.5 * f)), w1 = 1.0 + f * f * (-2.5 + 1.5 * f);
                float2 w2 = f * (0.5 + f * (2.0 - 1.5 * f)), w3 = f * f * (-0.5 + 0.5 * f);
                float2 w12 = w1 + w2, t0 = (t1 - 1.0) / size, t3 = (t1 + 2.0) / size, t12 = (t1 + w2 / w12) / size;
                float3 c = (Al(t0) * w0.x + Al(float2(t12.x, t0.y)) * w12.x + Al(float2(t3.x, t0.y)) * w3.x) * w0.y;
                c += (Al(float2(t0.x, t12.y)) * w0.x + Al(t12) * w12.x + Al(float2(t3.x, t12.y)) * w3.x) * w12.y;
                c += (Al(float2(t0.x, t3.y)) * w0.x + Al(float2(t12.x, t3.y)) * w12.x + Al(t3) * w3.x) * w3.y;
                c = max(0, c); return c * c;
            }
            float3 Ornek(float3 c, float4 lens)
            {
                float th = acos(clamp(c.z, -1.0, 1.0));
                float2 yan = c.xy / max(length(c.xy), 1e-6);
                float2 px = lens.xy + float2(yan.x, -yan.y) * (th * (1.0 + lens.w * (th * th - 1.0)) * lens.z);
                // merceğin kenara doğru kararması (iki kayıtta ölçüldü: 40°'de %6, 88°'de %17). Önü ve arkası birleşme yerleri kadar aydınlık olsun
                float kararma = 1.0 - 0.085 * th - 0.006 * th * th * th * th;
                return Bikubik(float2(px.x / _FrameSize.x, 1.0 - px.y / _FrameSize.y)) / max(kararma, 0.75);
            }
            float3 Halka(float fi, float2 ps) { float c = cos(fi); return float3(c * ps.x, c * ps.y, sin(fi)); }

            half4 frag(Ara i) : SV_Target
            {
                float3 d = normalize(mul((float3x3)_Mount, normalize(i.yon)));
                float fi = asin(clamp(d.z, -1.0, 1.0));       // 0: birleşme çemberi, artı: 1. mercek
                float2 ps = d.xy / max(length(d.xy), 1e-6);
                float2 q = 0;
                if (_HizliDikisVar > 0.5 && abs(fi) < YAY) q = SAMPLE_TEXTURE2D_LOD(_HizliDikis, sampler_HizliDikis, float2(atan2(d.y, d.x) / 6.2831853, 0.5), 0).xy;
                float u1 = saturate(0.5 - fi / (2.0 * YAY)), u2 = 1.0 - u1, w = saturate(d.z / BANT * 0.5 + 0.5);
                float3 c = 0;
                if (w > 0.0) c += w * Ornek(Halka(fi - q.x * u1, ps), _Lens1) * exp(q.y * u1);
                if (w < 1.0)
                {
                    float3 e = Halka(fi + q.x * u2, ps);
                    c += (1.0 - w) * Ornek(mul((float3x3)_Lens2Rotation, float3(-e.x, e.y, -e.z)), _Lens2) * exp(-q.y * u2);
                }
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
