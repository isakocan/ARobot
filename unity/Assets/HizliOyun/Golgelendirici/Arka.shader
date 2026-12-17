// Robotun kamera görüntüsü: kenarı biraz belirgin, soluk ve koyu. Göz parlak oyun nesnelerine gitsin.
Shader "HizliOyun/Arka"
{
    Properties { _MainTex ("Kamera görüntüsü", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
            CBUFFER_END
            float4 _HizliArka;      // x doygunluk, y parlaklık, z kenar karartma
            float4 _HizliTon;
            struct Giris { float4 yer : POSITION; float2 uv : TEXCOORD0; };
            struct Ara { float4 yer : SV_POSITION; float2 uv : TEXCOORD0; };
            Ara vert(Giris i) { Ara o; o.yer = TransformObjectToHClip(i.yer.xyz); o.uv = TRANSFORM_TEX(i.uv, _MainTex); return o; }
            half4 frag(Ara i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                // kenar netleştirme: ARakiFenerKaranlik.shader ile aynı
                float2 a = float2(_ScreenParams.y / _ScreenParams.x, 1.0) * 0.0062;
                float3 k1 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(a.x, 0)).rgb, k2 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(a.x, 0)).rgb;
                float3 k3 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(0, a.y)).rgb, k4 = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(0, a.y)).rgb;
                float3 enAz = min(c, min(min(k1, k2), min(k3, k4))), enCok = max(c, max(max(k1, k2), max(k3, k4)));
                c = clamp(c + (c - 0.25 * (k1 + k2 + k3 + k4)) * 0.35, enAz, enCok);
                float gri = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(gri.xxx, c, _HizliArka.x) * _HizliTon.rgb * _HizliArka.y;
                float2 u = i.yer.xy / _ScreenParams.xy - 0.5;
                c *= 1 - _HizliArka.z * smoothstep(0.25, 0.75, length(u * float2(1.1, 1.0)));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
