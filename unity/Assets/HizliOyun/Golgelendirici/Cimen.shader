// Odanın zemininde büyüyen çimen (serbest sürüş, yarış, safari): maske dokusunun r'si büyüme, g'si görünürlük. Kenarı düz değil öbek öbek, kalın oyuncak halı gibi.
Shader "HizliOyun/Cimen"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "DunyaOda.hlsl"
            #include "DunyaMaske.hlsl"
            struct Giris { float4 yer : POSITION; };
            struct Ara { float4 yer : SV_POSITION; float2 xz : TEXCOORD0; };
            Ara vert(Giris i) { Ara o; float3 d = TransformObjectToWorld(i.yer.xyz); o.yer = TransformWorldToHClip(d); o.xz = d.xz; return o; }
            half4 frag(Ara i) : SV_Target
            {
                float2 m = SAMPLE_TEXTURE2D(_HizliCimen, sampler_HizliCimen, (i.xz - _HizliCimenKose.xy) * _HizliCimenKose.z).rg;
                if (m.r * m.g < 0.02) discard;      // çimensiz yerde gerisi hesaplanmaz
                float obek = Obek(i.xz);
                float g = m.r * 1.35 - obek * 0.62, rr = GecisUzak(i.xz, obek); if (_DunyaGecis.w > 0.5) clip(rr - _DunyaGecis.z);      // dünya değişince halka halka yerini bırakır
                float2 w = fwidth(i.xz); float ince = max(w.x, w.y);
                float yum = clamp(ince * 5, 0.02, 0.25);
                half a = smoothstep(0.20 - yum, 0.20 + yum, g) * m.g;
                clip(a - 0.004);
                // biçilmiş çim şeritleri ve iki ton öbek
                half serit = smoothstep(-0.12, 0.12, sin(i.xz.x * 9.0 + i.xz.y * 4.0));
                half3 c = lerp(half3(0.055, 0.32, 0.060), half3(0.090, 0.42, 0.070), serit);
                c = lerp(c, c * 1.28 + half3(0.02, 0.03, 0), smoothstep(0.45, 0.75, Gur(i.xz * 5.0)));
                half ayrinti = saturate(1 - ince * 90);
                c *= 1 + (Gur(i.xz * float2(210, 150)) - 0.5) * 0.45 * ayrinti;
                c = lerp(c * 0.42, c, smoothstep(0.24, 0.36 + yum, g));      // koyu kenar: halının kalınlığı
                if (_DunyaGecis.w > 0.5) { half ke = saturate(1 - (rr - _DunyaGecis.z) / 0.35); c += half3(0.9, 0.75, 0.35) * ke * ke * 0.8; }
                return half4(c, a * 0.97);
            }
            ENDHLSL
        }
    }
}
