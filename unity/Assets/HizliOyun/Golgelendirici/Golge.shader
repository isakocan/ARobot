// Nesnelerin altındaki yumuşak temas gölgesi. ARaki/TemasGolgesi'nin aynısı, tek farkı 2 m sınırında nesneyle birlikte solması.
Shader "HizliOyun/Golge"
{
    Properties
    {
        _GolgeRenk ("Gölge rengi", Color) = (0.02, 0.03, 0.05, 0.55)
        _Yumusaklik ("Kenar yumuşaklığı", Range(0.1, 1.0)) = 0.55
        _CozulmeAlfa ("Görünürlük", Range(0, 1)) = 1.0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _GolgeRenk;
                float _Yumusaklik;
                float _CozulmeAlfa;
            CBUFFER_END
            float4 _HizliUzak;
            struct Giris { float4 yer : POSITION; float2 uv : TEXCOORD0; };
            struct Ara { float4 yer : SV_POSITION; float2 uv : TEXCOORD0; float3 dunya : TEXCOORD1; };
            Ara vert(Giris i) { Ara o; o.dunya = TransformObjectToWorld(i.yer.xyz); o.yer = TransformWorldToHClip(o.dunya); o.uv = i.uv; return o; }
            half4 frag(Ara i) : SV_Target
            {
                float r = length((i.uv - 0.5) * 2.0);
                float genis = 1.0 - smoothstep(1.0 - _Yumusaklik, 1.0, r);
                float temas = 1.0 - smoothstep(0.18, 0.56, r);
                float alfa = saturate(genis * _GolgeRenk.a * 0.48 + temas * 0.68) * saturate(_CozulmeAlfa);
                if (_HizliUzak.y > 0 && i.dunya.y > -50) alfa *= 1.0 - smoothstep(_HizliUzak.x, _HizliUzak.y, distance(i.dunya.xz, _WorldSpaceCameraPos.xz));
                if (alfa <= 0.005) discard;
                return half4(_GolgeRenk.rgb, alfa);
            }
            ENDHLSL
        }
    }
}
