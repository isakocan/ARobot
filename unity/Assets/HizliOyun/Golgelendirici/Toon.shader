// Arabalar ve yaratıklar: doku, üç kademeli gölge, kenar ışığı ve 3 mm koyu kontur. Işıksız, kendi ışığını taşır.
Shader "HizliOyun/Toon"
{
    Properties
    {
        _BaseMap ("Doku", 2D) = "white" {}
        _Renk ("Renk", Color) = (1, 1, 1, 1)
        _Doygunluk ("Doygunluk", Float) = 1.3
        _KenarGucu ("Kenar ışığı", Range(0, 1)) = 0.35
        _Parlama ("Parlama", Range(0, 1)) = 0
        _Cozulme ("Çözülme (1 yok olur)", Range(0, 1)) = 0
        _Kontur ("Kontur rengi", Color) = (0.102, 0.114, 0.169, 1)
        _KonturKalinlik ("Kontur kalınlığı (m)", Float) = 0.003
        _Sinirsiz ("Uzaklık sınırı yok (sanal oda)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Renk;
            half4 _Kontur;
            half _Doygunluk;
            half _KenarGucu;
            half _Parlama;
            half _Cozulme;
            float _KonturKalinlik;
            half _Sinirsiz;
        CBUFFER_END

        float4 _ARakiKamTon;
        float _HizliRitim;
        float4 _HizliUzak;     // x başlangıç, y bitiş (m), y 0 ise kapalı: derinliğin güvenilir olduğu uzaklıktan ötesi çizilmez. z 1: oyunda noktalı eleme, 0: çekimde zemin rengine solma
        float4 _HizliZemin;    // çekimde arkadaki düz renk
        half3 UzakSol(half3 c, float3 d) { return _HizliUzak.y > 0 && _HizliUzak.z < 0.5 ? lerp(c, _HizliZemin.rgb, smoothstep(_HizliUzak.x, _HizliUzak.y, distance(d.xz, _WorldSpaceCameraPos.xz))) : c; }
        // Saydamlık sıralaması gerekmesin diye çözülme noktalı elemeyle yapılır
        void Ele(float2 piksel, float3 d)
        {
            float g = frac(52.9829189 * frac(dot(floor(piksel), float2(0.06711056, 0.00583715))));
            // y -50'nin altı menüdeki portre sahnesi, onun kendi kamerası var
            float uzak = _HizliUzak.y > 0 && _HizliUzak.z > 0.5 && _Sinirsiz < 0.5 && d.y > -50 ? smoothstep(_HizliUzak.x, _HizliUzak.y, distance(d.xz, _WorldSpaceCameraPos.xz)) : 0;
            clip(g - max(_Cozulme, uzak) * 1.001);
        }
        struct Giris { float4 yer : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Ara { float4 yer : SV_POSITION; float2 uv : TEXCOORD0; float3 normal : TEXCOORD1; float3 dunya : TEXCOORD2; };
        ENDHLSL

        Pass
        {
            Name "Toon"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            Ara vert(Giris i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Ara o;
                o.dunya = TransformObjectToWorld(i.yer.xyz);
                o.yer = TransformWorldToHClip(o.dunya);
                o.normal = TransformObjectToWorldNormal(i.normal);
                o.uv = TRANSFORM_TEX(i.uv, _BaseMap);
                return o;
            }
            half4 frag(Ara i) : SV_Target
            {
                Ele(i.yer.xy, i.dunya);
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Renk.rgb;
                half gri = dot(c, half3(0.299, 0.587, 0.114));
                c = max(0, lerp(gri.xxx, c, _Doygunluk));
                float3 n = normalize(i.normal);
                float3 bakis = normalize(GetWorldSpaceViewDir(i.dunya));
                half isik = dot(n, normalize(float3(-0.45, 0.8, -0.35)));
                half kademe = 0.62 + 0.22 * smoothstep(-0.18, -0.12, isik) + 0.20 * smoothstep(0.42, 0.48, isik);
                half3 golge = lerp(half3(0.82, 0.86, 1.08), half3(1, 1, 1), saturate((kademe - 0.62) * 2.4));
                half kenar = smoothstep(0.62, 0.80, 1 - saturate(dot(n, bakis))) * saturate(n.y * 0.6 + 0.5);
                c = c * kademe * golge + kenar * (_KenarGucu + _HizliRitim * 0.08 * _KenarGucu);
                c = lerp(c, half3(1, 1, 1), _Parlama);
                half3 ortam = _ARakiKamTon.x > 0.1 ? _ARakiKamTon.rgb : half3(1, 1, 1);
                c *= lerp(half3(1, 1, 1), clamp(ortam, 0.78, 1.22), 0.12);
                if (_ARakiKamTon.x > 0.1)
                {
                    float gren = frac(sin(dot(i.yer.xy + frac(_Time.y * 15.0), float2(12.9898, 78.233))) * 43758.5453) - 0.5;
                    c += gren * 0.022;
                }
                return half4(UzakSol(c, i.dunya), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Kontur"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vertK
            #pragma fragment fragK
            #pragma multi_compile_instancing
            Ara vertK(Giris i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Ara o;
                o.normal = TransformObjectToWorldNormal(i.normal);
                float3 dunyaHam = TransformObjectToWorld(i.yer.xyz);
                float mesafe = distance(dunyaHam, _WorldSpaceCameraPos);
                float olcek = clamp(mesafe * 0.8, 0.45, 1.35);
                o.dunya = dunyaHam + o.normal * (_KonturKalinlik * olcek);
                o.yer = TransformWorldToHClip(o.dunya);
                o.uv = i.uv;
                return o;
            }
            half4 fragK(Ara i) : SV_Target { Ele(i.yer.xy, i.dunya); return half4(UzakSol(_Kontur.rgb, i.dunya), 1); }
            ENDHLSL
        }
    }
}
