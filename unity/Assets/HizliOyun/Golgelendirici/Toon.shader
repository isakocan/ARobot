// Arabalar ve yaratıklar: doku, üç kademeli gölge, kenar ışığı ve 3 mm koyu kontur. Işıksız, kendi ışığını taşır.
Shader "HizliOyun/Toon"
{
    Properties
    {
        _BaseMap ("Doku", 2D) = "white" {}
        _Renk ("Renk", Color) = (1, 1, 1, 1)
        _Doygunluk ("Doygunluk", Float) = 1.3
        _KenarGucu ("Kenar ışığı", Range(0, 1)) = 0.35
        _Parlama ("Parlama", Range(0, 1)) = 0
        _Cozulme ("Çözülme (1 yok olur)", Range(0, 1)) = 0
        _Kontur ("Kontur rengi", Color) = (0.102, 0.114, 0.169, 1)
        _KonturKalinlik ("Kontur kalınlığı (m)", Float) = 0.003
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Renk;
            half4 _Kontur;
            half _Doygunluk;
            half _KenarGucu;
            half _Parlama;
            half _Cozulme;
            float _KonturKalinlik;
        CBUFFER_END

        // Saydamlık sıralaması gerekmesin diye çözülme noktalı elemeyle yapılır
        void Ele(float2 piksel)
        {
            float g = frac(52.9829189 * frac(dot(floor(piksel), float2(0.06711056, 0.00583715))));
            clip(g - _Cozulme * 1.001);
        }
        struct Giris { float4 yer : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Ara { float4 yer : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 dunya : TEXCOORD2; };
        ENDHLSL

        Pass
        {
            Name "Toon"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            Ara vert(Giris i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Ara o;
                o.dunya = TransformObjectToWorld(i.yer.xyz);
                o.yer = TransformWorldToHClip(o.dunya);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }
            half4 frag(Ara i) : SV_Target
            {
                Ele(i.yer.xy);
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Renk.rgb;
                half gri = dot(c, half3(0.299, 0.587, 0.114));
                c = max(0, lerp(gri.xxx, c, _Doygunluk));
                float3 n = normalize(i.normal);
                float3 bakis = normalize(GetWorldSpaceViewDir(i.dunya));
                half isik = dot(n, normalize(float3(-0.45, 0.8, -0.35)));
                half kademe = 0.62 + 0.22 * smoothstep(-0.18, -0.12, isik) + 0.20 * smoothstep(0.42, 0.48, isik);
                half3 golge = lerp(half3(0.82, 0.86, 1.08), half3(1, 1, 1), saturate((kademe - 0.62) * 2.4));
                half kenar = smoothstep(0.62, 0.80, 1 - saturate(dot(n, bakis))) * saturate(n.y * 0.6 + 0.5);
                c = c * kademe * golge + kenar * _KenarGucu;
                return half4(lerp(c, half3(1, 1, 1), _Parlama), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Kontur"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vertK
            #pragma fragment fragK
            #pragma multi_compile_instancing
            Ara vertK(Giris i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Ara o;
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.dunya = TransformObjectToWorld(i.yer.xyz) + o.normal * _KonturKalinlik;
                o.yer = TransformWorldToHClip(o.dunya);
                o.uv = i.uv;
                return o;
            }
            half4 fragK(Ara i) : SV_Target { Ele(i.yer.xy); return half4(_Kontur.rgb, 1); }
            ENDHLSL
        }
    }
}
