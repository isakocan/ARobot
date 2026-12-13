// Robot kamera görüntüsüne yapay karanlık, yumuşak 3D fener hüzmesi ve derinlik sisi uygular.
// Derinlik bilgisi ham MiDaS'tan değil, DerinlikGorunurlukSistemi'nin bulanık + zamanda süzülmüş
// 64x64 dokusundan (_ARakiYumusakDerinlik) gelir. Böylece dik yüzeylerde hiç titremez, 1,5 m ötesini
// korku atmosferiyle kapatır.
Shader "ARaki/FenerKaranlik"
{
    Properties
    {
        _MainTex ("Kamera görüntüsü", 2D) = "black" {}
        _FenerMerkez ("Fener merkezi (UV)", Vector) = (0.50, 0.44, 0, 0)
        _FenerYaricap ("Fener konisi (x, y)", Vector) = (0.42, 0.46, 0, 0)
        _FenerRenk ("Fener rengi", Color) = (1.06, 0.98, 0.88, 1)
        _OrtamRenk ("Karanlık ortam rengi", Color) = (0.86, 0.96, 1.08, 1)
        _SisRenk ("Uzak sis rengi", Color) = (0.06, 0.07, 0.09, 1)
        _SisGucu ("Sis gücü", Range(0, 1)) = 0.78
        _FenerGucu ("Fener gücü", Range(0, 1.5)) = 0.96
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "FenerKaranlik"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ARakiOrtam.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_ARakiYumusakDerinlik);
            SAMPLER(sampler_ARakiYumusakDerinlik);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _FenerMerkez;
                float4 _FenerYaricap;
                float4 _FenerRenk;
                float4 _OrtamRenk;
                float4 _SisRenk;
                float _SisGucu;
                float _FenerGucu;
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
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                // Kamera dereceye yalnız ~3,5 piksel verir, ekranda beş kat büyür. Kenarlar yaklaşık bir kamera pikseli
                // aralıkla belirginleştirilir, komşuların en açık ve en koyusunu aşmadığı için hale ve kumlanma üretmez.
                float2 adim = float2(_ScreenParams.y / _ScreenParams.x, 1.0) * 0.0062;
                float3 k1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(adim.x, 0)).rgb, k2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(adim.x, 0)).rgb;
                float3 k3 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(0, adim.y)).rgb, k4 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(0, adim.y)).rgb;
                float3 enAz = min(col, min(min(k1, k2), min(k3, k4))), enCok = max(col, max(max(k1, k2), max(k3, k4)));
                col = clamp(col + (col - 0.25 * (k1 + k2 + k3 + k4)) * 1.1, enAz, enCok);
                float z = SAMPLE_TEXTURE2D(_ARakiYumusakDerinlik, sampler_ARakiYumusakDerinlik, i.uv).r;
                z = (z > 0.05) ? clamp(z, 0.25, 3.80) : 2.50;
                z = ARakiArkaPlanZ(i.uv, z);

                // Işık ve sis ARakiOrtam.hlsl'de: yaratıklar ve eşyalar da aynı formülle aydınlanır
                float3 sonuc = ARakiKameraIsigi(col, i.uv, z);

                return half4(saturate(sonuc), 1.0);
            }
            ENDHLSL
        }
    }
}
