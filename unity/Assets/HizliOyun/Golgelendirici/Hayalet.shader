// Hayalet araba: kenarı parlak, yarı saydam. Önce yalnız derinlik yazılır ki iç yüzler üst üste binmesin.
Shader "HizliOyun/Hayalet"
{
    Properties
    {
        _BaseMap ("Doku", 2D) = "white" {}
        _Renk ("Renk", Color) = (0.365, 0.435, 0.878, 1)
        _Guc ("Görünürlük", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Renk;
            half _Guc;
        CBUFFER_END
        float4 _HizliUzak;
        struct Giris { float4 yer : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
        struct Ara { float4 yer : SV_POSITION; float3 normal : TEXCOORD0; float3 dunya : TEXCOORD1; float2 uv : TEXCOORD2; };
        Ara vert(Giris i)
        {
            Ara o;
            o.dunya = TransformObjectToWorld(i.yer.xyz);
            o.yer = TransformWorldToHClip(o.dunya);
            o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
            o.normal = TransformObjectToWorldNormal(i.normal);
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "Derinlik"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment bos
            half4 bos(Ara i) : SV_Target { clip(_Guc - 0.02); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "Renk"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Ara i) : SV_Target
            {
                float3 n = normalize(i.normal), b = normalize(GetWorldSpaceViewDir(i.dunya));
                half kenar = smoothstep(0.35, 0.85, 1 - saturate(dot(n, b)));
                half isik = 0.80 + 0.35 * saturate(dot(n, normalize(float3(-0.45, 0.8, -0.35))));
                half3 c = lerp(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Renk.rgb * isik, half3(1, 1, 1), kenar * 0.8);
                return half4(c, saturate(_Guc * (1 + kenar * 0.6)) * (_HizliUzak.y > 0 ? 1 - smoothstep(_HizliUzak.x, _HizliUzak.y, distance(i.dunya.xz, _WorldSpaceCameraPos.xz)) : 1));
            }
            ENDHLSL
        }
    }
}
