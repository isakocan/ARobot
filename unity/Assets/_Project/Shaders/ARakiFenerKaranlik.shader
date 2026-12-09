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

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            TEXTURE2D(_ARakiYumusakDerinlik);
            SAMPLER(sampler_ARakiYumusakDerinlik);

            float _ARakiFenerAcik;
            float4 _ARakiSisAralik;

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
                float z = SAMPLE_TEXTURE2D(_ARakiYumusakDerinlik, sampler_ARakiYumusakDerinlik, i.uv).r;
                z = (z > 0.05) ? clamp(z, 0.25, 3.80) : 2.50;

                float2 d = (i.uv - _FenerMerkez.xy) / max(_FenerYaricap.xy, 0.01);
                float r = length(d);
                float koni = 1.0 - smoothstep(0.18, 1.05, r);
                float vinyet = 1.0 - 0.38 * smoothstep(0.55, 1.35, r);

                float mesafeIsik = pow(saturate((2.45 - z) / 1.95), 1.35);
                float3 ortam = (0.14 + 0.14 * saturate((1.70 - z) / 1.40)) * _OrtamRenk.rgb;
                float3 huzme = (_FenerGucu * _ARakiFenerAcik * koni * (0.24 + 0.76 * mesafeIsik)) * _FenerRenk.rgb;

                float3 isik = min(ortam + huzme, 1.18);
                float3 sonuc = col * isik * vinyet;

                float sisBas = (_ARakiSisAralik.x > 0.01) ? _ARakiSisAralik.x : 1.45;
                float sisBit = (_ARakiSisAralik.y > sisBas) ? _ARakiSisAralik.y : 2.55;
                float sis = smoothstep(sisBas, sisBit, z) * _SisGucu;
                sonuc = lerp(sonuc, _SisRenk.rgb, sis);

                return half4(saturate(sonuc), 1.0);
            }
            ENDHLSL
        }
    }
}
