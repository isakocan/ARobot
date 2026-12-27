// Yol kenarı lambalarının yere vuran yumuşak ışığı: hepsi tek ağ, koyulaştırmaz.
Shader "HizliOyun/DunyaHale"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-22" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "DunyaOda.hlsl"
            #include "DunyaMaske.hlsl"
            #include "DunyaBuyu.hlsl"
            struct Giris { float4 yer : POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; float4 m : TEXCOORD1; };
            struct Ara { float4 yer : SV_POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; };
            Ara vert(Giris i) { Ara o; float k = saturate(Buyume(i.m.xy)); o.yer = TransformWorldToHClip(i.yer.xyz); o.renk = i.renk; o.renk.a *= k; o.uv = i.uv; return o; }
            half4 frag(Ara i) : SV_Target { half a = saturate(1 - length(i.uv)); a *= a * i.renk.a; return half4(lerp(i.renk.rgb, 1, a * 0.7) * a * 1.35, a * 0.35); }
            ENDHLSL
        }
    }
}
