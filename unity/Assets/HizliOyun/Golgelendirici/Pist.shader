// Yol, kenar taşı ve oklar: köşe rengi × doku, uzakta solar. Kesitin saydamlığı köşe alfasındadır.
Shader "HizliOyun/Pist"
{
    Properties
    {
        _BaseMap ("Doku", 2D) = "white" {}
        _Dalga ("Akan ışık", Range(0, 1)) = 0
        _Serbest ("Pist kesitine bağlı değil", Range(0, 1)) = 0
        _Alfa ("Saydamlık", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _Dalga;
                half _Serbest;
                half _Alfa;
            CBUFFER_END
            float4 _HizliSolma;   // x başlangıç, y bitiş (m)
            float4 _HizliKalkis;  // x: pistin nereye kadar yerden kalktığı (m), y: pist boyu
            TEXTURE2D(_HizliGorunur); SAMPLER(sampler_HizliGorunur);   // her kesitin görünürlüğü
            float4 _HizliAkis;    // x: oyuncuya doğru akan ışığın yolu (m), y: parlaklığı
            float _HizliRitim;    // müzik ritim zarfı 0..1
            struct Giris { float4 yer : POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; float2 yol : TEXCOORD1; };
            struct Ara { float4 yer : SV_POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; float2 yol : TEXCOORD1; float2 xz : TEXCOORD2; half gor : TEXCOORD3; };
            Ara vert(Giris i)
            {
                Ara o;
                float kalk = lerp(smoothstep(0, 0.8, _HizliKalkis.x - i.yol.x), 1, _Serbest);
                i.yer.y *= kalk;
                // Bayraklarda canlı rüzgâr dalgalanması (_Dalga == 0 ve y > 0.045 olan dik yüzeyler)
                if (_Dalga < 0.01 && _Serbest < 0.5 && i.yer.y > 0.045)
                {
                    float ruzgar = sin(_Time.y * 6.5 + i.yol.x * 3.2) * 0.015 * i.uv.x;
                    float ruzgarZ = cos(_Time.y * 5.2 + i.yol.x * 2.6) * 0.012 * i.uv.x;
                    i.yer.x += ruzgar;
                    i.yer.z += ruzgarZ;
                }
                float3 d = TransformObjectToWorld(i.yer.xyz);
                o.gor = saturate(kalk * 2) * _Alfa * lerp(SAMPLE_TEXTURE2D_LOD(_HizliGorunur, sampler_HizliGorunur, float2(i.yol.x / max(_HizliKalkis.y, 1), 0.5), 0).r, 1, _Serbest);
                o.yer = TransformWorldToHClip(d);
                o.renk = half4(SRGBToLinear(i.renk.rgb), i.renk.a);   // köşe renkleri sRGB yazılır, çizim doğrusal
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.yol = i.yol; o.xz = d.xz;
                return o;
            }
            half4 frag(Ara i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.renk;
                if (_Dalga > 0.5)
                {
                    // Yola hafif iç oluk gölgesi ve kenar derinliği: halıda yapıştırma gibi durmaz
                    half merkezUzak = abs(i.uv.x - 0.5) * 2.0;
                    c.rgb *= lerp(1.0, 0.86, merkezUzak * merkezUzak);
                    if (i.yol.y > 0.5)
                    {
                        half3 enerjiRenk = half3(0.32, 0.92, 1.0);
                        half okDalga = pow(saturate(sin((i.yol.x + _HizliAkis.x) * 9.5 - merkezUzak * 5.2) * 0.5 + 0.5), 10.0) * (1.0 - merkezUzak * 0.55);
                        half ray = smoothstep(0.84, 0.96, merkezUzak) * (1.0 - smoothstep(0.97, 1.0, merkezUzak));
                        half rayNabiz = 0.65 + 0.35 * sin(i.yol.x * 6.0 - _Time.y * 5.0) + _HizliRitim * 0.35;
                        half serit = pow(abs(sin(i.uv.x * 3.14159 * 6.0)), 18.0) * 0.08;
                        half gucOk = okDalga * (_HizliAkis.y * 1.65 + 0.08);
                        half gucRay = ray * rayNabiz * (0.26 + _HizliAkis.y * 1.35);
                        half gucSerit = serit * (0.45 + _HizliAkis.y * 2.0);
                        c.rgb += enerjiRenk * (gucOk + gucRay + gucSerit) * (1.0 + _HizliRitim * 0.32);
                    }
                }
                half dalga = pow(saturate(sin((i.yol.x + _HizliAkis.x) * 4.2) * 0.5 + 0.5), 8);
                c.rgb += dalga * _Dalga * _HizliAkis.y * (1.0 + _HizliRitim * 0.45);
                c.a *= i.gor;
                c.a *= 1 - smoothstep(_HizliSolma.x, _HizliSolma.y, distance(i.xz, _WorldSpaceCameraPos.xz));
                return c;
            }
            ENDHLSL
        }
    }
}
