// Stillhouse: Derinlik haritasıyla çalışan yapay karanlık + loş robot farı shader'ı.
// Gündüz çekilmiş oda görüntüsünü (_MainTex) metre cinsinden derinlik haritasıyla (_DepthTex)
// geceye çevirir: far kapalıyken ortam hafifçe seçilebilir, kenarlar doğal biçimde derin siyaha
// kararır, far açıldığında ise loşluğu bozmadan derinliğe göre zayıflayan yumuşak ışık konisi verir.
// Not (tools/sim_ortme/recete_onizleme.py): _DepthTex olarak bulanıklaştırılmış ve zamanda EMA (0.25)
// ile yumuşatılmış MiDaS derinliği beslenirse far hüzmesi hiç titremeden kararlı çalışır.
Shader "ARaki/StillhouseYapayKaranlik"
{
    Properties
    {
        _MainTex ("Kamera Goruntusu (RGB)", 2D) = "black" {}
        _DepthTex ("Derinlik Haritasi (Metre, R)", 2D) = "white" {}
        _DerinlikOlcek ("Derinlik Olcegi (m)", Float) = 1.0

        [Header(Yapay Karanlik)]
        _Karanlik ("Karanlik Siddeti", Range(0, 1)) = 0.94
        _OrtamIsik ("Far Kapali Gorunurluk", Range(0.03, 0.35)) = 0.16
        _GeceRenk ("Gece Tonu", Color) = (0.48, 0.58, 0.74, 1)
        _DerinlikSis ("Uzaklik Kararmasi", Range(0, 1)) = 0.58
        _SisBaslangic ("Kararma Baslangic (m)", Float) = 1.8
        _SisBitis ("Kararma Bitis (m)", Float) = 5.4

        [Header(Robot Fari)]
        _FarAcik ("Far Acik (0-1)", Range(0, 1)) = 1.0
        _FarSiddet ("Far Parlakligi (Los)", Range(0, 2.5)) = 1.02
        _FarMenzil ("Far Menzili (m)", Float) = 3.2
        _FarIcAci ("Far Ic Koni (derece)", Range(5, 45)) = 18.0
        _FarDisAci ("Far Dis Koni (derece)", Range(15, 70)) = 44.0
        _FarMerkez ("Far Merkez UV", Vector) = (0.5, 0.49, 0, 0)
        _FarRenk ("Far Rengi", Color) = (1.0, 0.91, 0.76, 1)
        _GolgeSiddet ("Derinlik Golge Siddeti", Range(0, 1)) = 0.52
        _FarTitreme ("Korku / Elektrik Far Titremesi", Range(0, 1)) = 0.0

        [Header(Kamera ve Atmosfer)]
        _FovDerece ("Yatay FOV (derece)", Float) = 95.0
        _EnBoy ("En-Boy Orani", Float) = 1.684
        _Vinyet ("Kenar Siyahligi", Range(0, 1)) = 0.72
        _Bugu ("Soguk Ton Kaymasi", Range(0, 1)) = 0.0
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
                float _FarTitreme;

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

                if (_Parazit > 0.01)
                {
                    float satir = floor(uv.y * 140.0);
                    float kayma = (rastgele(float2(satir, floor(_Time.y * 24.0))) - 0.5) * 0.016 * _Parazit;
                    uv.x = saturate(uv.x + kayma);
                }

                half3 gunduz = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                float d = derinlikOku(uv);

                // 1) Far kapaliyken hafifce secilebilen los gece tabani
                half3 yumusakBaz = pow(max(gunduz, 0.0001), 1.15);
                half luma = dot(yumusakBaz, half3(0.299, 0.587, 0.114));
                half3 geceTon = lerp(_GeceRenk.rgb, half3(0.40, 0.56, 0.78), _Bugu * 0.45);
                half3 geceBaz = lerp(yumusakBaz, luma.xxx, 0.48) * geceTon;
                float uzakKararma = exp(-0.24 * max(d - 0.5, 0.0));
                half3 karanlik = geceBaz * (_OrtamIsik * (0.42 + 0.58 * uzakKararma));

                // 2) Derinlik farkinda los robot fari (normalde sabit; korku/elektrik aninda _FarTitreme ile titrer)
                half3 farKatki = half3(0, 0, 0);
                if (_FarAcik > 0.001)
                {
                    float2 farMerkez = _FarMerkez.xy;
                    float titremeCarpani = 1.0;
                    float menzilCarpani = 1.0;
                    if (_FarTitreme > 0.005)
                    {
                        float t = _Time.y;
                        // Tungsten ampul kesik titremesi + hafif huzme nefeslenmesi (Gremlin/Kikimora/Dullahan/korku)
                        float dalga = sin(t * 23.0) * 0.45 + sin(t * 53.0 + 1.3) * 0.35 + sin(t * 11.0 + 2.7) * 0.20;
                        float kirpik = step(0.78, frac(sin(floor(t * 18.0) * 91.7) * 43758.5453));
                        titremeCarpani = saturate(1.0 - _FarTitreme * (0.28 * (0.5 - 0.5 * dalga) + 0.42 * kirpik));
                        menzilCarpani = 1.0 + _FarTitreme * 0.14 * sin(t * 14.5);
                        farMerkez += float2(sin(t * 19.0), cos(t * 16.0)) * (0.014 * _FarTitreme);
                    }

                    float yarimX = tan(radians(_FovDerece * 0.5));
                    float yarimY = yarimX / max(_EnBoy, 0.5);
                    float2 fark = uv - farMerkez;
                    float3 isin = normalize(float3(fark.x * 2.0 * yarimX, fark.y * 2.0 * yarimY, 1.0));
                    float cosAci = isin.z;

                    float cosIc = cos(radians(_FarIcAci));
                    float cosDis = cos(radians(_FarDisAci));
                    float koni = smoothstep(cosDis, cosIc, cosAci);
                    // Genis yumusak cevre sacilimi (sert daire sinirini kirar)
                    float sacilim = smoothstep(cos(radians(62.0)), cos(radians(20.0)), cosAci) * 0.34;

                    float menzil = max(_FarMenzil * menzilCarpani, 0.5);
                    float mesafeZayif = 1.0 / (1.0 + 0.46 * d * d);
                    float menzilMaske = 1.0 - smoothstep(menzil * 0.60, menzil * 1.30, d);

                    // Ekran-uzayi derinlik golgesi (ondeki cisim arkaya golge dusurur)
                    float2 merkeze = farMerkez - uv;
                    float golge = 1.0;
                    [unroll]
                    for (int k = 1; k <= 3; k++)
                    {
                        float2 ornekUv = uv + merkeze * (0.045 * k);
                        float dOn = derinlikOku(ornekUv);
                        float farkD = d - dOn;
                        golge *= 1.0 - smoothstep(0.14, 0.55, farkD) * (0.30 * _GolgeSiddet);
                    }

                    float dx = derinlikOku(uv + float2(0.004, 0.0)) - d;
                    float dy = derinlikOku(uv + float2(0.0, 0.006)) - d;
                    float egim = saturate(1.0 / (1.0 + 4.5 * (dx * dx + dy * dy)));
                    float yuzey = 0.76 + 0.24 * egim;

                    float toplamIsik = (koni + sacilim) * mesafeZayif * menzilMaske * golge * yuzey * _FarSiddet * _FarAcik * titremeCarpani;
                    farKatki = gunduz * _FarRenk.rgb * toplamIsik;
                }

                // Yumusak filmik ton sikistirma: fener zemini beyazlatip patlatmaz, los atmosferi korur
                half3 geceSonuc = karanlik + farKatki;
                geceSonuc = geceSonuc / (1.0 + geceSonuc * 0.42);

                // 3) Uzaklik derin siyahina karisma (soluk mavi sis yok)
                float uzakSis = smoothstep(_SisBaslangic, _SisBitis, d) * _DerinlikSis;
                geceSonuc = lerp(geceSonuc, half3(0.008, 0.011, 0.016), uzakSis);

                // 4) Gunduz <-> yapay karanlik
                half3 renk = lerp(gunduz, geceSonuc, _Karanlik);

                // 5) Kenarlara kadar tam siyah vinyet (kose beyazlamasi/bugu halkasi yok)
                float2 kenar = (uv - 0.5) * 2.0;
                float r = length(kenar * float2(0.92, 1.05));
                float vinyetMaske = smoothstep(0.42, 1.38, r);
                renk *= 1.0 - vinyetMaske * _Vinyet * _Karanlik;

                // 6) Analog kamera paraziti
                if (_Parazit > 0.01)
                {
                    float kum = rastgele(uv * float2(320.0, 190.0) + floor(_Time.y * 30.0)) - 0.5;
                    float cizgi = sin(uv.y * 360.0 + _Time.y * 12.0) * 0.035;
                    renk += (kum * 0.24 + cizgi) * _Parazit;
                }

                return half4(saturate(renk), 1.0);
            }
            ENDHLSL
        }
    }
}
