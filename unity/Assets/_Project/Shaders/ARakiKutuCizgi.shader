// Geliştirici görünümü: AR nesnelerinin sınır kutusu ve yere değdiği nokta için düz, yarı saydam renk.
Shader "ARaki/KutuCizgi"
{
    Properties
    {
        _Renk ("Renk", Color) = (0.2, 1, 0.6, 0.8)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Derinlik testi", Float) = 8
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Yüz atma", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Renk;
                float _ZTest;
                float _Cull;
            CBUFFER_END
            float4 vert(float4 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p.xyz); }
            half4 frag() : SV_Target { return _Renk; }
            ENDHLSL
        }
    }
}
