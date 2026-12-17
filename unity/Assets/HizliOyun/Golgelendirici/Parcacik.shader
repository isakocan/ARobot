// Duman, kıvılcım, yıldız, konfeti: köşe rengi × doku. Derinliğe yazmaz, bulanıklık yok, kenarı keskin.
Shader "HizliOyun/Parcacik"
{
    Properties { _BaseMap ("Doku", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            struct Giris { float4 yer : POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; };
            struct Ara { float4 yer : SV_POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; };
            Ara vert(Giris i)
            {
                Ara o;
                o.yer = TransformObjectToHClip(i.yer.xyz);
                o.renk = half4(SRGBToLinear(i.renk.rgb), i.renk.a); o.uv = i.uv;
                return o;
            }
            half4 frag(Ara i) : SV_Target { return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.renk; }
            ENDHLSL
        }
    }
}
