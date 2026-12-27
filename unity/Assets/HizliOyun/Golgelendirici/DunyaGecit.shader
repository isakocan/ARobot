// Başlangıç kapısı son turdan önce geçide dönüşür: sıradaki dünyanın iki rengiyle dönen ışık perdesi.
Shader "HizliOyun/DunyaGecit"
{
    Properties { _Renk ("Renk", Color) = (0.5, 0.2, 1, 1) _Renk2 ("Renk2", Color) = (0.1, 0.8, 1, 1) _Guc ("Güç", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+8" "RenderPipeline" = "UniversalPipeline" }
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
            CBUFFER_START(UnityPerMaterial)
                half4 _Renk, _Renk2; half _Guc;
            CBUFFER_END
            struct Giris { float4 yer : POSITION; float2 uv : TEXCOORD0; };
            struct Ara { float4 yer : SV_POSITION; float2 uv : TEXCOORD0; };
            Ara vert(Giris i) { Ara o; o.yer = TransformObjectToHClip(i.yer.xyz); o.uv = i.uv; return o; }
            half4 frag(Ara i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * float2(2.0, 1.0); float r = length(p), a = atan2(p.y, p.x), t = _Time.y;
                float s = GurL(float2(a * 1.6 + r * 6 - t * 1.6, r * 7 + t * 0.9)) * 0.6 + GurL(float2(a * 3.2 - r * 9 + t * 1.1, r * 13 - t * 1.4)) * 0.4;
                float kenar = smoothstep(0.0, 0.10, i.uv.x) * smoothstep(0.0, 0.10, 1 - i.uv.x) * smoothstep(0.0, 0.12, 1 - i.uv.y);
                float3 c = lerp(_Renk.rgb, _Renk2.rgb, s) * (0.35 + 1.2 * s * s) + exp(-r * r * 9) * 0.7; float g = saturate(0.35 + 0.6 * s) * kenar * _Guc;
                c += lerp(_Renk2.rgb, 1, 0.5) * (1 - kenar) * 0.9 * _Guc; g = max(g, (1 - kenar) * _Guc * 0.8);
                return half4(c * g, g * 0.75);
            }
            ENDHLSL
        }
    }
}
