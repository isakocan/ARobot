// Yaratık, eşya ve robot modelleri için gölgelendirici.
// - Işık: arka plandaki kamera görüntüsüyle aynı fener/karanlık/sis formülü (ARakiOrtam.hlsl). Nesne kendi
//   sabit ışığıyla parlamaz, fenerin dışında kalınca kamera görüntüsü kadar kararır.
// - Kamera uyumu: o anki kamera görüntüsünden ölçülen pozlama, doygunluk, beyaz dengesi, kumlanma ve
//   bulanıklık nesneye de uygulanır (KameraUyumu.cs). Model "temiz bilgisayar çizimi" gibi durmaz.
// - _GovdeAlfa: yaratıkları yarı saydam (hayalet) yapar. Önce yalnız derinlik yazılır, sonra renk çizilir:
//   modelin arka yüzleri ön yüzlerinin içinden görünmez.
// - _CozulmeAlfa (1 görünür, 0 yok): eşya arkasına geçince ya da eşyanın içine girince yumuşak duman
//   kenarıyla bütün hâlde erir. DerinlikliARObjesi MaterialPropertyBlock ile sürer.
Shader "ARaki/HayaletCozulme"
{
    Properties
    {
        _BaseMap ("Doku", 2D) = "white" {}
        _BaseColor ("Ana renk", Color) = (1, 1, 1, 1)
        _ShadeColor ("Gölge rengi", Color) = (0.30, 0.32, 0.45, 1)
        [HDR] _RimColor ("Kenar parıltısı", Color) = (0.65, 0.80, 0.95, 1)
        _RimPower ("Kenar keskinliği", Range(0.5, 8)) = 3.0
        _RimStrength ("Kenar gücü", Range(0, 2)) = 0.12
        _GovdeAlfa ("Saydamlık (1 = katı)", Range(0, 1)) = 1.0
        _CozulmeAlfa ("Görünürlük (erime)", Range(0, 1)) = 1.0
        _DumanRenk ("Erime duman rengi", Color) = (0.72, 0.84, 0.92, 1)
        _GurultuOlcek ("Duman dokusu ölçeği", Float) = 6.5
        _KesYukseklik ("Bu yükseklikten (m) yukarısını çizme", Float) = 100
        _FenerEtkisi ("Fener ışığının etkisi (1 tam, 0 yok)", Range(0, 1)) = 1
        _YumusakKenar ("Kenar saydamlaşması (silüet)", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        // 1) Yalnız derinlik: yarı saydam gövdenin arka yüzleri öndekilerin içinden görünmesin
        Pass
        {
            Name "DerinlikOn"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ColorMask 0
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _ShadeColor;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _GovdeAlfa;
                float _CozulmeAlfa;
                float4 _DumanRenk;
                float _GurultuOlcek;
                float _KesYukseklik;
                float _FenerEtkisi;
                float _YumusakKenar;
            CBUFFER_END

            struct DV { float4 positionCS : SV_POSITION; float y : TEXCOORD0; };

            DV vert(float4 positionOS : POSITION)
            {
                DV o;
                float3 w = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(w);
                o.y = w.y;
                return o;
            }

            half4 frag(DV i) : SV_Target
            {
                // Eriyen nesne derinlik yazmaz (arkasındaki yaratığı kesmesin)
                if (_CozulmeAlfa < 0.99 || i.y > _KesYukseklik) discard;
                return 0;
            }
            ENDHLSL
        }

        // 2) Renk
        Pass
        {
            Name "HayaletCozulme"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ARakiOrtam.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BaseColor;
                float4 _ShadeColor;
                float4 _RimColor;
                float _RimPower;
                float _RimStrength;
                float _GovdeAlfa;
                float _CozulmeAlfa;
                float4 _DumanRenk;
                float _GurultuOlcek;
                float _KesYukseklik;
                float _FenerEtkisi;
                float _YumusakKenar;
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
                float4 ekran : TEXCOORD3;
                float4 color : COLOR;
            };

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
                o.ekran = ComputeScreenPos(o.positionCS); // kamera görüntü alanına göre 0-1 (arka planın uv'si)
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float a = saturate(_CozulmeAlfa);
                if (a <= 0.005 || i.positionWS.y > _KesYukseklik) discard;

                // Seçenek 2-C (dengeli netlik): aşırı bulanıklaştırma yok, nesne uzaktan da net okunur
                float3 texCol = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, i.uv, min(_ARakiKamUyum.w, 0.35)).rgb;
                float3 baseCol = texCol * _BaseColor.rgb * i.color.rgb;

                // Işık robotun üstündeki fenerden geliyor: kameraya bakan yüzler aydınlık, yan yüzler gölgede
                float3 n = normalize(i.normalWS);
                float3 v = normalize(GetWorldSpaceViewDir(i.positionWS));
                float ndv = saturate(dot(n, v));
                float ust = saturate(n.y * 0.5 + 0.5);
                float band = smoothstep(0.05, 0.45, ndv) * 0.72 + ust * 0.28;
                float3 col = lerp(_ShadeColor.rgb * baseCol * 1.15, baseCol, band);
                // Zemine değen alt 5,5 cm daha koyu temas gölgesi alır: nesne havada değil yere oturmuş görünür
                col *= lerp(0.40, 1.0, smoothstep(0.0, 0.055, i.positionWS.y));
                col += _RimColor.rgb * pow(1.0 - ndv, _RimPower) * (_RimStrength * 0.55) * _GovdeAlfa;

                // Kameranın rengine uydur, sonra arka planla aynı fener ışığını ve sisi uygula
                col = ARakiKameraRengi(col);
                float2 suv = i.ekran.xy / max(i.ekran.w, 1e-5);
                float z = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                col *= lerp((0.55 * lerp(0.30, 1.0, _ARakiFenerAcik)).xxx, ARakiFenerIsik(suv, z), _FenerEtkisi);
                col = lerp(col, SIS_RENK, ARakiSis(z));
                // Silüetin kenarında ince, soğuk bir duman hattı: koyu odada bile "orada bir şey var" dedirtir
                col += float3(0.075, 0.092, 0.105) * _YumusakKenar * smoothstep(0.02, 0.28, ndv) * (1.0 - smoothstep(0.30, 0.62, ndv));

                // Yumuşak duman çözülmesi
                float finalAlfa = _BaseColor.a * i.color.a * _GovdeAlfa;
                finalAlfa *= lerp(1.0, smoothstep(0.0, 0.62, ndv), _YumusakKenar);
                if (a < 0.99)
                {
                    float2 gp = i.positionWS.xz * _GurultuOlcek + float2(0.0, i.positionWS.y * _GurultuOlcek);
                    float nVal = 0.65 * ValueNoise(gp) + 0.35 * ValueNoise(gp * 2.1 + 13.7);
                    float esik = 1.0 - a;
                    float maske = smoothstep(esik - 0.16, esik + 0.16, nVal);
                    float dumanKenar = exp(-pow((nVal - esik) / 0.10, 2.0)) * (1.0 - abs(2.0 * a - 1.0));
                    col = lerp(col, _DumanRenk.rgb * ARakiFenerIsik(suv, z), saturate(dumanKenar * 0.65));
                    finalAlfa *= maske * saturate(a * 1.25);
                    if (finalAlfa <= 0.01) discard;
                }

                // Kameranınki kadar kumlanma (son adım: ışıktan sonra, sensör gürültüsü gibi)
                col += ARakiKum(i.positionCS.xy) * (0.35 + 0.65 * dot(col, float3(0.3, 0.6, 0.1)));
                return half4(saturate(col), finalAlfa);
            }
            ENDHLSL
        }
    }
}
