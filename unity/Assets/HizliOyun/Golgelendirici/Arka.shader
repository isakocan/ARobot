// Robotun kamera görüntüsü: 3 aşamalı gerçek zamanlı iyileştirme.
// 1) YCbCr bilateral chroma ve düz bölgede hafif H.264 8x8 blok temizleme
// 2) Halosuz AMD CAS uyarlamalı keskinleştirme (Canlı) ya da bitirme videosundaki iki kademeli netleştirme (Doğal Net)
// 3) Loş ortamda canlı gölge açma ve doğal kontrast
Shader "HizliOyun/Arka"
{
    Properties { _MainTex ("Kamera görüntüsü", 2D) = "black" {} _Saydam ("Saydamlık", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Saydam;
            CBUFFER_END
            float4 _HizliArka;      // x doygunluk, y parlaklık, z vinyet, w CAS keskinlik
            float4 _HizliArka2;     // x deblock/chroma temizlik, y kontrast, z gölge açma, w iki kademeli netlik (arka.py: 0,55)
            float4 _HizliTon;
            float4 _ARakiKamUyum;   // KameraUyumu: x ortalama pozlama
            struct Giris { float4 yer : POSITION; float2 uv : TEXCOORD0; };
            struct Ara { float4 yer : SV_POSITION; float2 uv : TEXCOORD0; };
            Ara vert(Giris i) { Ara o; o.yer = TransformObjectToHClip(i.yer.xyz); o.uv = TRANSFORM_TEX(i.uv, _MainTex); return o; }

            float Luma(float3 p) { return dot(p, float3(0.299, 0.587, 0.114)); }

            half4 frag(Ara i) : SV_Target
            {
                float3 c0 = max(0, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb);
                float deblock = saturate(_HizliArka2.x);
                float casGuc = saturate(_HizliArka.w);

                // Algısal uzay (kare kök): H.264 gürültüsü ve gölge açma daha doğal çalışır
                float3 p0 = sqrt(c0);

                if (deblock > 0.001 || casGuc > 0.001)
                {
                    float2 a = float2(_ScreenParams.y / max(_ScreenParams.x, 1.0), 1.0) * 0.0036;
                    float3 pn = sqrt(max(0, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(0, a.y)).rgb));
                    float3 ps = sqrt(max(0, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(0, a.y)).rgb));
                    float3 pe = sqrt(max(0, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(a.x, 0)).rgb));
                    float3 pw = sqrt(max(0, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(a.x, 0)).rgb));

                    float y0 = Luma(p0), yn = Luma(pn), ys = Luma(ps), ye = Luma(pe), yw = Luma(pw);

                    // 1) YCbCr bilateral chroma temizliği (4:2:0 renk lekelerini kenarlara dokunmadan siler)
                    float3 ch0 = p0 - y0;
                    float wn = exp(-abs(yn - y0) * 18.0);
                    float ws = exp(-abs(ys - y0) * 18.0);
                    float we = exp(-abs(ye - y0) * 18.0);
                    float ww = exp(-abs(yw - y0) * 18.0);
                    float3 chTemiz = (ch0 + (pn - yn) * wn + (ps - ys) * ws + (pe - ye) * we + (pw - yw) * ww) / (1.0 + wn + ws + we + ww);
                    float3 ch = lerp(ch0, chTemiz, deblock * 0.85);

                    // Düz bölgelerde hafif 8x8 H.264 blok yumuşatma (gerçek kenarlara dokunmaz)
                    float bn = smoothstep(0.032, 0.006, abs(yn - y0));
                    float bs = smoothstep(0.032, 0.006, abs(ys - y0));
                    float be = smoothstep(0.032, 0.006, abs(ye - y0));
                    float bw = smoothstep(0.032, 0.006, abs(yw - y0));
                    float wSum = bn + bs + be + bw;
                    float yOrt = wSum > 0.001 ? (yn * bn + ys * bs + ye * be + yw * bw) / wSum : y0;
                    float yTemiz = lerp(y0, yOrt, saturate(wSum * 0.25) * 0.18 * deblock);

                    // 2) AMD CAS uyarlamalı keskinleştirme (halosuz, gürültü kapılı)
                    float mn = min(yTemiz, min(min(yn, ys), min(ye, yw)));
                    float mx = max(yTemiz, max(max(yn, ys), max(ye, yw)));
                    float gate = smoothstep(0.015, 0.045, mx - mn);
                    float amp = sqrt(saturate(min(mn, 1.0 - mx) / max(mx, 1e-4))) * gate;
                    float w = -amp * lerp(0.0, 0.20, casGuc);
                    float ySon = saturate((yTemiz + (yn + ys + ye + yw) * w) / max(1.0 + 4.0 * w, 0.1));

                    // 2b) tools/bitirme_videosu/arka.py netleştirmesi: 1920 genişlikte sigma 1,6 ve 4 px, iki halkadan (8 + 8 örnek) yaklaşık.
                    // Yalnız parlaklıkta, videodaki parazit titremesin diye küçük farklar (sıkıştırma gürültüsü) dışarıda bırakılır.
                    float net = _HizliArka2.w;
                    if (net > 0.001)
                    {
                        float2 e = float2(1.0, _ScreenParams.x / max(_ScreenParams.y, 1.0)) / 1920.0;
                        float i1 = 0.0, o2 = 0.0;
                        [unroll] for (int n = 0; n < 8; n++)
                        {
                            float2 y1, y2;
                            sincos(n * 0.7853982, y1.y, y1.x); sincos(n * 0.7853982 + 0.3926991, y2.y, y2.x);
                            i1 += Luma(sqrt(max(0, SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv + y1 * e * 2.613, 0).rgb)));
                            o2 += Luma(sqrt(max(0, SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, i.uv + y2 * e * 8.440, 0).rgb)));
                        }
                        i1 *= 0.125; o2 *= 0.125;
                        float b1 = 0.25 * y0 + 0.75 * i1, b2 = 0.10 * y0 + 0.50 * i1 + 0.40 * o2, g = net * 0.5;
                        float fark = (1.0 + g) * ((1.0 + g) * y0 - g * b1) - g * b2 - y0;
                        ySon += fark * smoothstep(0.004, 0.020, abs(fark));
                    }

                    p0 = max(0, ySon + ch);
                }

                // 3) Loş odada gölge açma + yumuşak doğal kontrast
                float poz = _ARakiKamUyum.x > 0.05 ? _ARakiKamUyum.x : 1.0;
                float lift = saturate((0.92 - poz) * 0.55) * _HizliArka2.z;
                if (lift > 0.001)
                {
                    p0 = saturate(p0 + lift * (1.0 - p0) * p0 * 1.45);
                }
                float kontrast = _HizliArka2.y;
                if (kontrast > 0.001)
                {
                    float3 sEgrisi = p0 * p0 * (3.0 - 2.0 * p0);
                    p0 = lerp(p0, sEgrisi, kontrast);
                }

                // Tekrar doğrusal uzaya dön, renk tonu / doygunluk / parlaklık / hafif vinyet uygula
                float3 c = p0 * p0;
                float gri = Luma(c);
                c = max(0, lerp(gri.xxx, c, _HizliArka.x) * _HizliTon.rgb * _HizliArka.y);
                float2 u = i.yer.xy / max(_ScreenParams.xy, float2(1.0, 1.0)) - 0.5;
                c *= 1.0 - _HizliArka.z * smoothstep(0.32, 0.80, length(u * float2(1.05, 1.0)));
                return half4(c, saturate(_Saydam));
            }
            ENDHLSL
        }
    }
}
