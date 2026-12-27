// Kameranın önündeki 3B çimen yaprakları. Tek sabit ağ: köşe yalnız hücre ve yaprak numarası taşır, yeri dünyadaki hücreye göre bulunur, bu yüzden kamera gezerken yapraklar kaymaz.
// Boyları çimen haritasıyla uzar, araba geçerken yana yatar, hafif rüzgârda sallanır.
Shader "HizliOyun/CimenYaprak"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+5" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_HizliCimen); SAMPLER(sampler_HizliCimen);
            float4 _DunyaGecis, _HizliCimenKose, _HizliCimenTaban, _HizliCimenAraba;      // taban: xy ilk hücre, zw ağın ortası (m). araba: xy yer, z ezme gücü
            struct Giris { float4 yer : POSITION; float2 uv : TEXCOORD0; };      // yer: x,z hücre, y uç mu. uv: x yaprak no, y yan
            struct Ara { float4 yer : SV_POSITION; half3 renk : TEXCOORD0; };
            float3 Kar3(float3 p) { p = frac(p * float3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yxz + 33.33); return frac((p.xxy + p.yxx) * p.zyx); }
            Ara vert(Giris i)
            {
                Ara o;
                float2 hucre = _HizliCimenTaban.xy + i.yer.xz;
                float3 r = Kar3(float3(hucre + 71, i.uv.x * 3 + 5)), r2 = Kar3(float3(hucre.yx + 19, i.uv.x * 7 + 2));
                float2 kok = _HizliCimenKose.xy + (hucre + r.xy) * _HizliCimenKose.w;
                float2 m = SAMPLE_TEXTURE2D_LOD(_HizliCimen, sampler_HizliCimen, (kok - _HizliCimenKose.xy) * _HizliCimenKose.z, 0).rg;
                float boy = lerp(0.014, 0.036, r.z) * smoothstep(0.55, 0.95, m.r) * smoothstep(0.5, 1, m.g);
                boy *= 1 - smoothstep(1.25, 1.75, distance(kok, _HizliCimenTaban.zw));
                boy *= smoothstep(0.20, 0.45, distance(kok, _WorldSpaceCameraPos.xz)); if (_DunyaGecis.w > 0.5) boy *= smoothstep(0, 0.15, distance(kok, _DunyaGecis.xy) - _DunyaGecis.z);
                float2 f = kok - _HizliCimenAraba.xy; float u = max(length(f), 1e-3), ez = smoothstep(0.17, 0.05, u) * _HizliCimenAraba.z;
                float a = r2.x * 6.2832; float2 yon = float2(cos(a), sin(a));
                float ruzgar = sin(_Time.y * 2.3 + kok.x * 3.1 + kok.y * 2.3) * 0.16 + sin(_Time.y * 5.1 + r2.y * 6) * 0.05;
                float2 egim = float2(yon.y, -yon.x) * (r2.z - 0.5) * 0.9 + float2(0.8, 0.45) * ruzgar + f / u * ez * 1.6;
                float2 p = kok + yon * (i.uv.y * (0.0030 + 0.0012 * r.z) * (1 - i.yer.y)) * step(0.001, boy) + egim * boy * i.yer.y;
                o.yer = TransformWorldToHClip(float3(p.x, 0.001 + boy * i.yer.y * (1 - 0.65 * ez), p.y));
                half3 dip = half3(0.045, 0.27, 0.050), uc = lerp(half3(0.17, 0.56, 0.08), half3(0.36, 0.70, 0.10), r2.y);
                o.renk = lerp(dip, uc, i.yer.y);
                return o;
            }
            half4 frag(Ara i) : SV_Target { return half4(i.renk, 1); }
            ENDHLSL
        }
    }
}
