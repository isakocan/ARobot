// Stillhouse AR efektleri: alev, kule lambası, portal, tuz izi, kıvılcım. Işıksız, dokulu, yarı saydam.
// _Ekle = 1: ışık gibi eklenir (alev, parıltı), 0: normal saydam (iz, duman). _CozulmeAlfa derinlik örtmesiyle çarpılır.
Shader "ARaki/StillhouseEfekt"
{
    Properties
    {
        _BaseMap ("Doku (alfa kullanılır)", 2D) = "white" {}
        [HDR] _BaseColor ("Renk", Color) = (1, 1, 1, 1)
        _Ekle ("Eklemeli (1) / saydam (0)", Range(0, 1)) = 0
        _Titreme ("Titreme", Range(0, 1)) = 0
        _OrtamIsigi ("Odanın ışığını alsın (tuz)", Range(0, 1)) = 0
        _CozulmeAlfa ("Görünürlük", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Derinlik testi", Float) = 4
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ARakiOrtam.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _Ekle;
                half _Titreme;
                half _OrtamIsigi;
                half _CozulmeAlfa;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 ekran : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                o.ekran = ComputeScreenPos(o.pos);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half4 c = t * _BaseColor;
                if (_OrtamIsigi > 0.5)
                {
                    // Işık yaymayan iz: kameranın rengini, fener ışığını ve sisi arka planla aynı formülle alır
                    float2 suv = i.ekran.xy / max(i.ekran.w, 1e-5);
                    c.rgb = lerp(ARakiKameraRengi(c.rgb) * ARakiFenerIsik(suv, i.ekran.w), SIS_RENK, ARakiSis(i.ekran.w));
                }
                half tit = 1.0 - _Titreme * 0.35 * (0.5 + 0.5 * sin(_Time.y * 23.0 + i.uv.y * 9.0)) * (0.5 + 0.5 * sin(_Time.y * 37.0));
                c.a *= _CozulmeAlfa * tit;
                // Önceden çarpılmış alfa: eklemelide alfa 0 olur, renk arka planın üstüne ışık gibi eklenir
                c.rgb *= c.a;
                c.a = lerp(c.a, 0.0, _Ekle);
                return c;
            }
            ENDHLSL
        }
    }
}
