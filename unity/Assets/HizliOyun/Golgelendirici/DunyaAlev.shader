// Egzoz alevi ve helikopterin ışık hüzmesi. Boyu 0..1 (yerel y), içi parlak, ucu renkli, titreşen gürültü.
Shader "HizliOyun/DunyaAlev"
{
    Properties { _Renk ("Dış", Color) = (0.2, 0.35, 1, 1) _Ic ("İç", Color) = (0.75, 0.95, 1, 1) _Guc ("Güç", Float) = 1 _Tit ("Titreşim", Float) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "DunyaOda.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Renk, _Ic; half _Guc, _Tit;
            CBUFFER_END
            struct Giris { float4 yer : POSITION; float3 normal : NORMAL; };
            struct Ara { float4 yer : SV_POSITION; float3 p : TEXCOORD0; float3 n : TEXCOORD1; float3 d : TEXCOORD2; };
            Ara vert(Giris i) { Ara o; o.p = i.yer.xyz; o.d = TransformObjectToWorld(i.yer.xyz); o.n = TransformObjectToWorldNormal(i.normal); o.yer = TransformWorldToHClip(o.d); return o; }
            half4 frag(Ara i) : SV_Target
            {
                float y = saturate(i.p.y), n = lerp(0.5, GurL(float2(i.p.x * 4 + i.p.z * 3 + 9, y * 6 - _Time.y * 11)), _Tit), on = saturate(abs(dot(normalize(i.n), normalize(_WorldSpaceCameraPos - i.d))));
                float a = pow(on, 1.6) * pow(1 - y, 1.25) * (0.55 + 0.75 * n) * _Guc; float3 c = lerp(_Ic.rgb * 1.5, _Renk.rgb * 1.3, smoothstep(0.0, 0.60, y + 0.30 * (n - 0.5) + (1 - on) * 0.35));
                return half4(c * a, a);
            }
            ENDHLSL
        }
    }
}
