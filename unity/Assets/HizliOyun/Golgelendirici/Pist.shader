// Yol, kenar taşı ve oklar: köşe rengi × doku, uzakta solar. Kesitin saydamlığı köşe alfasındadır.
Shader "HizliOyun/Pist"
{
    Properties
    {
        _BaseMap ("Doku", 2D) = "white" {}
        _Dalga ("Akan ışık", Range(0, 1)) = 0
        _Serbest ("Pist kesitine bağlı değil", Range(0, 1)) = 0
        _Alfa ("Saydamlık", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Yuz ("Gizlenen yüz", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull [_Yuz]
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
            float4 _HizliAkis;    // x: ileri akan okların yolu (m), y: parlaklığı, z: gidiş yönü (düz pistte dönüş −1)
            float _HizliRitim;    // müzik ritim zarfı 0..1
            float4 _HizliIsikDalga;   // xy: çıktığı yer, z: yarıçapı (m), w: gücü
            float Dalga(float2 xz) { float u = (distance(xz, _HizliIsikDalga.xy) - _HizliIsikDalga.z) / 0.22; return _HizliIsikDalga.w * exp(-u * u); }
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
                if (_Serbest < 0.5 && i.yol.y < 0.5) d.y += Dalga(d.xz) * 0.022 * step(0.006, i.yer.y);      // kenar taşları sırayla zıplar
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
                    half merkezUzak = abs(i.uv.x - 0.5) * 2.0;
                    if (i.yol.y > 0.5)
                    {
                        // Canlı ve net oyuncak pist yüzeyi: koyu kenar omuzları, hafif yarış çizgisi ve keskin çift şerit
                        half omuz = smoothstep(0.55, 1.0, merkezUzak);
                        half yarisIzi = exp(-pow((merkezUzak - 0.42) * 5.2, 2.0)) * 0.14;
                        c.rgb *= lerp(1.06, 0.80, omuz) * (1.0 - yarisIzi);

                        // İki yanda keskin beyaz-altın yarış kenar şeritleri
                        half icCizgi = smoothstep(0.84, 0.87, merkezUzak) * (1.0 - smoothstep(0.92, 0.95, merkezUzak));
                        c.rgb = lerp(c.rgb, half3(0.98, 0.98, 1.0), icCizgi * 0.92);

                        // Hafif temiz asfalt dokusu (yapay holografik dalga yok)
                        half mikro = frac(sin(dot(floor(half2(i.uv.x * 90.0, i.yol.x * 48.0)), half2(12.9898, 78.233))) * 43758.5453) - 0.5;
                        c.rgb += mikro * 0.032;

                        // Sadece nitro hızlanmasında net, keskin ileri ok vurgusu
                        if (_HizliAkis.y > 0.14)
                        {
                            float ok = step(0.82, sin((i.yol.x * _HizliAkis.z - _HizliAkis.x) * 11.0 + merkezUzak * 4.5));      // uç ortada ve önde: ok gidilen yönü gösterir
                            half nitroGuc = saturate((_HizliAkis.y - 0.14) * 5.0);
                            c.rgb += half3(0.28, 0.88, 1.0) * ok * (1.0 - merkezUzak * 0.7) * nitroGuc * 0.35;
                        }
                    }
                    else
                    {
                        c.rgb *= lerp(1.0, 0.88, merkezUzak * merkezUzak);
                    }
                }
                if (_Serbest < 0.5) c.rgb = lerp(c.rgb, half3(1.0, 0.95, 0.62), Dalga(i.xz) * (i.yol.y > 0.5 ? 0.42 : 0.75));
                c.a *= i.gor;
                c.a *= 1 - smoothstep(_HizliSolma.x, _HizliSolma.y, distance(i.xz, _WorldSpaceCameraPos.xz));
                return c;
            }
            ENDHLSL
        }
    }
}
