// Stilize yaratık ve aletler için yumuşak çözülme (hayalet erimesi) gölgelendiricisi.
// _CozulmeAlfa (1 = görünür, 0 = yok) DerinlikliARObjesi tarafından MaterialPropertyBlock ile sürülür.
// Nesne eşya arkasına geçince ya da 1,6 m'den uzaklaşınca piksel piksel kesilmez, yumuşak duman
// kenarıyla bütün hâlde eriyip kaybolur.
Shader "ARaki/HayaletCozulme"
{
    Properties
    {
        _BaseMap ("Doku", 2D) = "white" {}
        _BaseColor ("Ana renk", Color) = (1, 1, 1, 1)
        _ShadeColor ("Gölge rengi", Color) = (0.30, 0.32, 0.45, 1)
        [HDR] _RimColor ("Kenar parıltısı", Color) = (0.65, 0.80, 0.95, 1)
        _RimPower ("Kenar keskinliği", Range(0.5, 8)) = 3.0
        _RimStrength ("Kenar gücü", Range(0, 2)) = 0.45
        _LightDir ("Işık yönü", Vector) = (-0.45, 0.80, -0.35, 0)
        _CozulmeAlfa ("Görünürlük (erime)", Range(0, 1)) = 1.0
        _DumanRenk ("Erime duman rengi", Color) = (0.72, 0.84, 0.92, 1)
        _SisRenk ("Uzak sis rengi", Color) = (0.08, 0.09, 0.11, 1)
        _GurultuOlcek ("Duman dokusu ölçeği", Float) = 6.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "HayaletCozulme"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            float4 _ARakiSisAralik;

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _ShadeColor;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float4 _LightDir;
                float _CozulmeAlfa;
                float4 _DumanRenk;
                float4 _SisRenk;
                float _GurultuOlcek;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float4 color : COLOR;
            };

            // Ek doku gerektirmeyen hafif 2B yumuşak değer gürültüsü
            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float a = saturate(_CozulmeAlfa);
                if (a <= 0.005) discard;

                float3 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float3 baseCol = texCol * _BaseColor.rgb * i.color.rgb;

                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndl = dot(n, normalize(_LightDir.xyz));
                float band = smoothstep(-0.15, 0.12, ndl) * 0.6 + smoothstep(0.25, 0.50, ndl) * 0.4;
                float3 col = lerp(_ShadeColor.rgb * baseCol * 1.35, baseCol, band);

                float rim = pow(1.0 - saturate(dot(n, v)), _RimPower) * _RimStrength;
                col += _RimColor.rgb * rim;

                // Mesafeye göre karanlık sisle kaynaşma
                float uzak = length(_WorldSpaceCameraPos - i.positionWS);
                float sisBas = (_ARakiSisAralik.x > 0.01) ? _ARakiSisAralik.x : 1.45;
                float sisBit = (_ARakiSisAralik.y > sisBas) ? _ARakiSisAralik.y : 2.35;
                float sis = smoothstep(sisBas, sisBit, uzak) * 0.55;
                col = lerp(col, _SisRenk.rgb, sis);

                // Yumuşak duman çözülmesi
                float finalAlfa = _BaseColor.a * i.color.a;
                if (a < 0.99)
                {
                    float2 gp = i.positionWS.xz * _GurultuOlcek + float2(0.0, i.positionWS.y * _GurultuOlcek);
                    float nVal = 0.65 * ValueNoise(gp) + 0.35 * ValueNoise(gp * 2.1 + 13.7);
                    float esik = 1.0 - a;
                    float maske = smoothstep(esik - 0.16, esik + 0.16, nVal);
                    float dumanKenar = exp(-pow((nVal - esik) / 0.10, 2.0)) * (1.0 - abs(2.0 * a - 1.0));
                    col = lerp(col, _DumanRenk.rgb, saturate(dumanKenar * 0.65));
                    finalAlfa *= maske * saturate(a * 1.25);
                    if (finalAlfa <= 0.01) discard;
                }

                return half4(col, finalAlfa);
            }
            ENDHLSL
        }
    }
}
