// Stillhouse: Derinlik haritasıyla çalışan yapay karanlık + robot farı shader'ı.
// Gündüz çekilmiş gerçek oda kamera görüntüsünü (_MainTex) metre cinsinden derinlik haritasıyla
// (_DepthTex) geceye çevirir, derinliğe göre zayıflayan 3B far konisi, öndeki eşyaların arkaya
// düşürdüğü hafif ekran-uzayı gölge, soğuk sis, buğu ve kamera paraziti ekler.
// URP mobil uyumlu tek geçiş (single-pass); tam ekran blit veya kamera quad'ı üstünde çalışır.
Shader "ARaki/StillhouseYapayKaranlik"
{
    Properties
    {
        _MainTex ("Kamera Goruntusu (RGB)", 2D) = "black" {}
        _DepthTex ("Derinlik Haritasi (Metre, R)", 2D) = "white" {}
        _DerinlikOlcek ("Derinlik Olcegi (m)", Float) = 1.0

        [Header(Yapay Karanlik)]
        _Karanlik ("Karanlik Siddeti", Range(0, 1)) = 0.92
        _OrtamIsik ("Gece Ortam Isigi", Range(0.01, 0.35)) = 0.08
        _GeceRenk ("Gece Tonu", Color) = (0.09, 0.15, 0.26, 1)
        _DerinlikSis ("Uzaklik Sisi", Range(0, 1)) = 0.38
        _SisBaslangic ("Sis Baslangic (m)", Float) = 1.6
        _SisBitis ("Sis Bitis (m)", Float) = 5.2

        [Header(Robot Fari)]
        _FarAcik ("Far Acik (0-1)", Range(0, 1)) = 1.0
        _FarSiddet ("Far Parlakligi", Range(0, 3)) = 1.65
        _FarMenzil ("Far Menzili (m)", Float) = 2.8
        _FarIcAci ("Far Ic Koni (derece)", Range(5, 45)) = 14.0
        _FarDisAci ("Far Dis Koni (derece)", Range(10, 65)) = 32.0
        _FarMerkez ("Far Merkez UV", Vector) = (0.5, 0.44, 0, 0)
        _FarRenk ("Far Rengi", Color) = (1.0, 0.90, 0.72, 1)
        _GolgeSiddet ("Derinlik Golge Siddeti", Range(0, 1)) = 0.55

        [Header(Kamera ve Atmosfer)]
        _FovDerece ("Yatay FOV (derece)", Float) = 95.0
        _EnBoy ("En-Boy Orani", Float) = 1.684
        _Vinyet ("Lens Vinyeti", Range(0, 1)) = 0.42
        _Bugu ("Soguk Bugu", Range(0, 1)) = 0.0
        _Parazit ("Kamera Paraziti", Range(0, 1)) = 0.0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "StillhouseYapayKaranlik"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);  SAMPLER(sampler_MainTex);
            TEXTURE2D(_DepthTex); SAMPLER(sampler_DepthTex);

            CBUFFER_START(UnityPerMaterial)
                float _DerinlikOlcek;
                float _Karanlik;
                float _OrtamIsik;
                half4 _GeceRenk;
                float _DerinlikSis;
                float _SisBaslangic;
                float _SisBitis;

                float _FarAcik;
                float _FarSiddet;
                float _FarMenzil;
                float _FarIcAci;
                float _FarDisAci;
                float4 _FarMerkez;
                half4 _FarRenk;
                float _GolgeSiddet;

                float _FovDerece;
                float _EnBoy;
                float _Vinyet;
                float _Bugu;
                float _Parazit;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float derinlikOku(float2 uv)
            {
                float d = SAMPLE_TEXTURE2D(_DepthTex, sampler_DepthTex, saturate(uv)).r * _DerinlikOlcek;
                return clamp(d, 0.15, 8.0);
            }

            float rastgele(float2 p)
            {
                return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;

                // Elektrik paraziti varsa yatay hafif kayma ekle
                if (_Parazit > 0.01)
                {
                    float satir = floor(uv.y * 140.0);
                    float kayma = (rastgele(float2(satir, floor(_Time.y * 24.0))) - 0.5) * 0.018 * _Parazit;
                    uv.x = saturate(uv.x + kayma);
                }

                half3 gunduz = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float d = derinlikOku(uv);

                // 1) Yapay karanlik tabani: gunduz beyaz duvarlari ezerek derin geceye cek, uzaklastikca karart
                half3 koyuBaz = pow(max(gunduz, 0.0001), 1.35);
                half luma = dot(koyuBaz, half3(0.299, 0.587, 0.114));
                half3 geceBaz = lerp(koyuBaz, luma.xxx, 0.40) * _GeceRenk.rgb * 1.65;
                float uzakKararma = exp(-0.42 * max(d - 0.5, 0.0));
                half3 karanlik = geceBaz * (_OrtamIsik * (0.30 + 0.70 * uzakKararma));

                // 2) Derinlik farkli 3B robot fari
                half3 farKatki = half3(0, 0, 0);
                if (_FarAcik > 0.001)
                {
                    float yarimX = tan(radians(_FovDerece * 0.5));
                    float yarimY = yarimX / max(_EnBoy, 0.5);
                    float2 fark = uv - _FarMerkez.xy;
                    float3 isin = normalize(float3(fark.x * 2.0 * yarimX, fark.y * 2.0 * yarimY, 1.0));
                    float cosAci = isin.z;

                    float cosIc = cos(radians(_FarIcAci));
                    float cosDis = cos(radians(_FarDisAci));
                    float koni = smoothstep(cosDis, cosIc, cosAci);
                    // Yakinda genis yumusak sacilim (robot tampon onunu aydinlatir)
                    float sacilim = smoothstep(cos(radians(54.0)), cos(radians(18.0)), cosAci) * 0.24;

                    // Mesafeye gore ters-kare zayiflama + menzil sonu yumusak kesim
                    float menzil = max(_FarMenzil, 0.5);
                    float mesafeZayif = 1.0 / (1.0 + 0.65 * d * d);
                    float menzilMaske = 1.0 - smoothstep(menzil * 0.65, menzil * 1.25, d);

                    // Ekran-uzayi derinlik golgesi: far merkezine dogru 3 kucuk ornekte daha yakin cisim varsa golgele
                    float2 merkeze = _FarMerkez.xy - uv;
                    float golge = 1.0;
                    [unroll]
                    for (int k = 1; k <= 3; k++)
                    {
                        float2 ornekUv = uv + merkeze * (0.045 * k);
                        float dOn = derinlikOku(ornekUv);
                        float farkD = d - dOn;
                        golge *= 1.0 - smoothstep(0.14, 0.55, farkD) * (0.32 * _GolgeSiddet);
                    }

                    // Yuzey egimi yaklasimi (derinlik gradyani): kameraya bakan yuzey biraz daha parlak
                    float dx = derinlikOku(uv + float2(0.004, 0.0)) - d;
                    float dy = derinlikOku(uv + float2(0.0, 0.006)) - d;
                    float egim = saturate(1.0 / (1.0 + 4.5 * (dx * dx + dy * dy)));
                    float yuzey = 0.72 + 0.28 * egim;

                    float toplamIsik = (koni + sacilim) * mesafeZayif * menzilMaske * golge * yuzey * _FarSiddet * _FarAcik;
                    // Far sicak rengiyle gercek yuzey dokusunu ortaya cikarir
                    farKatki = gunduz * _FarRenk.rgb * toplamIsik;
                }

                half3 geceSonuc = karanlik + farKatki;

                // 3) Uzaklik sisi (derinlige bagli soguk Stillhouse pusu)
                float sis = smoothstep(_SisBaslangic, _SisBitis, d) * _DerinlikSis;
                half3 sisRenk = _GeceRenk.rgb * 0.09;
                geceSonuc = lerp(geceSonuc, sisRenk, sis);

                // 4) Gunduz <-> yapay karanlik karisimi
                half3 renk = lerp(gunduz, geceSonuc, _Karanlik);

                // 5) Lens vinyeti
                float2 kenar = (uv - 0.5) * 2.0;
                float r2 = dot(kenar, kenar);
                renk *= 1.0 - saturate(r2 * 0.45) * _Vinyet * _Karanlik;

                // 6) Soguk bugu (kenarlarda buzlumsu acik mavi halka)
                if (_Bugu > 0.01)
                {
                    float kenarMaske = smoothstep(0.45, 1.35, r2) * _Bugu;
                    renk = lerp(renk, half3(0.58, 0.76, 0.88), kenarMaske * 0.42);
                }

                // 7) Analog kamera paraziti ve ince tarama cizgisi
                if (_Parazit > 0.01)
                {
                    float kum = rastgele(uv * float2(320.0, 190.0) + floor(_Time.y * 30.0)) - 0.5;
                    float cizgi = sin(uv.y * 360.0 + _Time.y * 12.0) * 0.04;
                    renk += (kum * 0.28 + cizgi) * _Parazit;
                }

                return half4(saturate(renk), 1.0);
            }
            ENDHLSL
        }
    }
}
