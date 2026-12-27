// Metal boya, cam, far ve kendi ışığı olan parçalar. Yansıyan şey gerçek odadır. _Ayna: ıslak yoldaki baş aşağı görüntü, _Sil: noktalı eleme (0 bütün, 1 yok).
Shader "HizliOyun/DunyaBoya"
{
    Properties { _Renk ("Renk", Color) = (0.7, 0.03, 0.02, 1) _Yansi ("Yansıma", Range(0,1)) = 0.6 _Isik ("Işık", Float) = 0 _Sil ("Sil", Float) = 0 _Ayna ("Ayna", Float) = 0 _Kay ("K", Float) = 1 _Hed ("H", Float) = 0 _Yuz ("Y", Float) = 2 }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend [_Kay] [_Hed]
            Cull [_Yuz]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "DunyaOda.hlsl"
            #include "DunyaMaske.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Renk; half _Yansi, _Isik, _Sil, _Ayna, _Kay, _Hed, _Yuz;
            CBUFFER_END
            struct Giris { float4 yer : POSITION; float3 normal : NORMAL; };
            struct Ara { float4 yer : SV_POSITION; float3 n : TEXCOORD0; float3 d : TEXCOORD1; half3 dolgu : TEXCOORD2; };
            Ara vert(Giris i)
            {
                Ara o; o.d = TransformObjectToWorld(i.yer.xyz); o.n = TransformObjectToWorldNormal(i.normal); o.dolgu = Oda(o.d, normalize(o.n + float3(0, 0.35, 0)), 5);
                if (_Ayna > 0.5) { o.d.y = -o.d.y; o.n.y = -o.n.y; }
                o.yer = TransformWorldToHClip(o.d); return o;
            }
            half4 frag(Ara i) : SV_Target
            {
                clip(frac(52.9829189 * frac(dot(floor(i.yer.xy), float2(0.06711056, 0.00583715)))) - _Sil * 1.001);
                float guc = 1; if (_Ayna > 0.5) { guc = Aynada(i.d); clip(guc - 0.01); }
                float3 n = normalize(i.n), V = normalize(i.d - _WorldSpaceCameraPos); float ters = 1 - saturate(-dot(n, V)), y = abs(i.d.y); ters *= ters;
                float3 oda = Isilti(Oda(float3(i.d.x, i.d.y < -20 ? i.d.y : y, i.d.z), reflect(V, n), lerp(3.2, 0.3, _Yansi)));
                float3 c = _Renk.rgb * (0.30 + 0.45 * saturate(n.y * 0.5 + 0.5) + 0.55 * i.dolgu) * lerp(0.35, 1, smoothstep(0.0, 0.05, y));
                c = lerp(c, oda, lerp(0.10, 1.0, ters * ters) * _Yansi) + oda * _Renk.rgb * 0.45 * _Yansi + _Renk.rgb * _Isik;
                return _Ayna > 0.5 ? half4(c * guc, 0.85 * guc) : half4(c, 1);
            }
            ENDHLSL
        }
    }
}
