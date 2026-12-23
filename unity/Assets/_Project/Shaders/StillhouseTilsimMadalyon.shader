// Tılsım madalyonu (sol üst HUD). Metalin ışığı ve cam parçaların metale düşen yansıması Blender'da dokuya işlenmiştir
// (tools/gorsel_pilot/tilsim/pirinc/madalyon_yap.py). Oyun yalnız dört ışığı (mercek + üç dalga) ayrı ayrı açar.
Shader "ARaki/TilsimMadalyon"
{
    Properties
    {
        _BaseMap ("Stüdyo ışığında madalyon", 2D) = "white" {}
        _IsimaMap ("R mercek, G iç, B orta, A dış dalga (karekök)", 2D) = "black" {}
        _Kanal ("Dört ışığın gücü", Vector) = (0.2, 0, 0, 0)
        _Renk ("Işık rengi (doğrusal)", Vector) = (1, 0.5, 0.12, 1)
        _Metal ("Metalin parlaklığı", Float) = 0.85
        _Yalim ("Metalde gezen parlama (konum)", Float) = -2
        _Tarama ("Dönen ışık: açı, güç, ikinci kol", Vector) = (0, 0, 0, 0)
        _Akis ("Camın içinde akan dalga: evre, güç", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_IsimaMap); SAMPLER(sampler_IsimaMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _Kanal;
                float4 _Renk;
                float _Metal;
                float _Yalim;
                float4 _Tarama;
                float4 _Akis;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            V vert(A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.uv = i.uv;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                float4 e = SAMPLE_TEXTURE2D(_IsimaMap, sampler_IsimaMap, i.uv);
                float4 cam = e * e;
                // Cam dalgaların içinde dolaşan sinyal (doku önden izdüşümdür, madalyonun ortası 0,5-0,5)
                float2 d = i.uv - 0.5;
                float aci = atan2(d.y, d.x), uzak = length(d);
                float kol = exp(-4.0 * (1.0 - cos(aci + _Tarama.x))) + _Tarama.z * exp(-4.0 * (1.0 - cos(aci + _Tarama.x + 3.14159)));
                float akis = 1.0 + _Akis.y * sin(uzak * 90.0 - _Akis.x * 2.0 + aci);
                float isik = cam.r * _Kanal.x + dot(cam.gba, _Kanal.yzw) * akis;
                isik += (cam.g + cam.b * 0.8 + cam.a * 0.6) * kol * _Tarama.y;
                // Sallandıkça pirincin üstünde gezen ince parlama: koyu mine payını almaz
                float serit = exp(-pow((i.uv.x + i.uv.y - 1.0 - _Yalim) * 7.0, 2.0));
                c *= _Metal * (1.0 + 0.9 * serit);
                c += isik * _Renk.rgb;
                // Çok parlakken camın ortası akkor gibi ağarır
                c += max(0.0, isik - 1.0) * float3(0.30, 0.22, 0.10);
                return half4(c, 1.0);
            }
            ENDHLSL
        }
    }
}
