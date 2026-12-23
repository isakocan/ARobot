// Yaratık ve eşyaların hemen altında düz zemine oturan yumuşak temas gölgesi.
// DerinlikliARObjesi aynı _CozulmeAlfa değerini buraya da gönderdiği için nesne kaybolunca gölge de silinir.
Shader "ARaki/TemasGolgesi"
{
    Properties
    {
        _GolgeRenk ("Gölge rengi", Color) = (0.02, 0.03, 0.05, 0.55)
        _Yumusaklik ("Kenar yumuşaklığı", Range(0.1, 1.0)) = 0.55
        _CozulmeAlfa ("Görünürlük", Range(0, 1)) = 1.0
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "TemasGolgesi"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _GolgeRenk;
                float _Yumusaklik;
                float _CozulmeAlfa;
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

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;
                float r = length(p);
                // Tabanı sıkı saran koyu temas izi + yumuşak kısa geçiş (havada durma hissini bitirir)
                float genis = 1.0 - smoothstep(1.0 - _Yumusaklik, 1.0, r);
                float temas = 1.0 - smoothstep(0.18, 0.56, r);
                float alfa = saturate(genis * _GolgeRenk.a * 0.48 + temas * 0.68) * saturate(_CozulmeAlfa);
                if (alfa <= 0.005) discard;
                return half4(_GolgeRenk.rgb, alfa);
            }
            ENDHLSL
        }
    }
}
