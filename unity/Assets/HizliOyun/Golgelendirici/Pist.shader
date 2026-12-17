// Yol, kenar taşı ve oklar: köşe rengi × doku, uzakta solar. Kesitin saydamlığı köşe alfasındadır.
Shader "HizliOyun/Pist"
{
    Properties
    {
        _BaseMap ("Doku", 2D) = "white" {}
        _Dalga ("Akan ışık", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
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
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half _Dalga;
            CBUFFER_END
            float4 _HizliSolma;   // x başlangıç, y bitiş (m)
            float4 _HizliAkis;    // x: oyuncuya doğru akan ışığın yolu (m), y: parlaklığı
            struct Giris { float4 yer : POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; float2 yol : TEXCOORD1; };
            struct Ara { float4 yer : SV_POSITION; half4 renk : COLOR; float2 uv : TEXCOORD0; float yol : TEXCOORD1; float2 xz : TEXCOORD2; };
            Ara vert(Giris i)
            {
                Ara o;
                float3 d = TransformObjectToWorld(i.yer.xyz);
                o.yer = TransformWorldToHClip(d);
                o.renk = half4(SRGBToLinear(i.renk.rgb), i.renk.a);   // köşe renkleri sRGB yazılır, çizim doğrusal
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.yol = i.yol.x; o.xz = d.xz;
                return o;
            }
            half4 frag(Ara i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * i.renk;
                half dalga = pow(saturate(sin((i.yol + _HizliAkis.x) * 4.2) * 0.5 + 0.5), 8);
                c.rgb += dalga * _Dalga * _HizliAkis.y;
                c.a *= 1 - smoothstep(_HizliSolma.x, _HizliSolma.y, distance(i.xz, _WorldSpaceCameraPos.xz));
                return c;
            }
            ENDHLSL
        }
    }
}
