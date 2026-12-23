// Tılsım madalyonunun HUD efektleri (sol üst köşe, ayrı RenderTexture kamerası).
// _Mod = 0: ATEŞ — ısı haritası + yukarı akan türbülans gürültüsü; keskin alev dili, sıcak çekirdek.
// _Mod = 1: DOKU — hale ve parçacıklar (parıltı, kıvılcım, kor): doku alfası × renk × köşe rengi.
// Tarayıcı önizlemesi tools/gorsel_pilot/tilsim/onizleme.html ile aynı formüller.
// HUD dokusu GUI.DrawTexture ile düz alfa karışımıyla çizildiği için renk alfayla çarpılır,
// alfa biraz güçlendirilir (yoksa kenarlar iki kez sönükleşir).
Shader "ARaki/TilsimEfekt"
{
    Properties
    {
        _BaseMap ("Doku (ateşte ısı haritası, dokuda alfa)", 2D) = "white" {}
        _Mod ("0 ateş / 1 doku", Float) = 1
        _Renk ("Asıl renk (doğrusal)", Vector) = (0.35, 0.7, 1, 1)
        _Sicak ("Çekirdek rengi (doğrusal)", Vector) = (0.85, 0.95, 1, 1)
        _Guc ("Alev boyu 0-1", Float) = 0
        _Gorunur ("Görünürlük 0-1", Float) = 1
        _Zaman ("Zaman (ölçeksiz, koddan)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _Mod;
                float4 _Renk;
                float4 _Sicak;
                float _Guc;
                float _Gorunur;
                float _Zaman;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; half4 renk : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half4 renk : COLOR; };

            V vert(A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.uv = i.uv;
                o.renk = i.renk;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float gurultu(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), u.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), u.x), u.y);
            }
            float fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                [unroll] for (int k = 0; k < 5; k++) { v += a * gurultu(p); p = p * 2.03 + 17.0; a *= 0.5; }
                return v;
            }

            half4 frag(V i) : SV_Target
            {
                float3 c;
                float a;
                if (_Mod < 0.5)
                {
                    float2 p = i.uv;
                    // 1) Büyük, yavaş salınım: alev perdesini sağa sola büker
                    float w = fbm(float2(p.x * 4.0, p.y * 2.0 - _Zaman * 1.2));
                    float2 b = p + float2((w - 0.5) * 0.09, -0.02);
                    float h = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, b).r;
                    // 2) Dikey uzamış, hızla yükselen gürültü: ayrı ayrı alev dilleri
                    float n = fbm(float2(b.x * 10.0 + w, b.y * 3.0 - _Zaman * 3.0));
                    float f = h * (0.55 + 1.0 * _Guc) - n * 0.85 + 0.10;
                    a = smoothstep(0.0, 0.09, f);
                    // 3) Renk: dış dil koyu -> asıl renk -> sıcak çekirdek
                    c = lerp(_Renk.rgb * 0.55, _Renk.rgb * 1.1, smoothstep(0.02, 0.30, f));
                    c = lerp(c, _Sicak.rgb, smoothstep(0.30, 0.65, f));
                    a *= _Gorunur;
                }
                else
                {
                    half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                    a = t.a * t.r * i.renk.a * _Gorunur;
                    c = _Renk.rgb * i.renk.rgb;
                }
                return half4(c * a, saturate(a * 1.6));
            }
            ENDHLSL
        }
    }
}
