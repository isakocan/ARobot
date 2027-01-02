// Dikiz aynasının arkası: 360 karenin geriye bakan parçası, tam çözünürlükte.
Shader "HizliOyun/DunyaAyna"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_DunyaKare); SAMPLER(sampler_DunyaKare); float4x4 _DunyaOda, _DunyaMount, _DunyaLens2;
            struct Ara { float4 yer : SV_POSITION; float3 d : TEXCOORD0; };
            Ara vert(float4 yer : POSITION) { Ara o; o.d = TransformObjectToWorld(yer.xyz); o.yer = TransformWorldToHClip(o.d); return o; }
            float3 LensOku(float3 c, float4 l) { float th = acos(clamp(c.z, -1, 1)); float2 yan = c.xy / max(length(c.xy), 1e-6), px = l.xy + float2(yan.x, -yan.y) * (th * (1 + l.w * (th * th - 1)) * l.z); return SAMPLE_TEXTURE2D_LOD(_DunyaKare, sampler_DunyaKare, float2(px.x / 1280, 1 - px.y / 720), 0).rgb; }
            half4 frag(Ara i) : SV_Target
            {
                float3 m = normalize(mul((float3x3)_DunyaMount, mul((float3x3)_DunyaOda, normalize(i.d - _WorldSpaceCameraPos)))); float w = saturate(m.z / 0.05 * 0.5 + 0.5);
                return half4(lerp(LensOku(mul((float3x3)_DunyaLens2, float3(-m.x, m.y, -m.z)), float4(960.28, 317.94, 190.24, -0.0256)), LensOku(m, float4(318.20, 316.51, 189.07, -0.0280)), w), 1);
            }
            ENDHLSL
        }
    }
}
