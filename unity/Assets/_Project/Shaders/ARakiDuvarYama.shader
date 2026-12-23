// Duvardaki ArUco kağıdını gizler: kağıdın yerini, kenarının hemen dışındaki gerçek kamera renkleriyle doldurur.
// Böylece kule ve Kapı'nın arkasında işaret değil duvarın (ya da kutunun) kendisi görünür.
// Renk arka planla aynı fener/karanlık formülünden geçer, kenarı yumuşak karışır.
Shader "ARaki/DuvarYama"
{
    Properties
    {
        _CozulmeAlfa ("Görünürlük", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ARakiOrtam.hlsl"

            TEXTURE2D(_ARakiKameraDoku); SAMPLER(sampler_ARakiKameraDoku);
            TEXTURE2D(_ARakiYumusakDerinlik); SAMPLER(sampler_ARakiYumusakDerinlik);
            CBUFFER_START(UnityPerMaterial)
                half _CozulmeAlfa;
            CBUFFER_END

            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 ekran : TEXCOORD1; };

            V vert(A i)
            {
                V o;
                o.pos = TransformObjectToHClip(i.pos.xyz);
                o.ekran = ComputeScreenPos(o.pos);
                o.uv = i.uv;
                return o;
            }

            // Yamanın kendi düzlemindeki bir noktanın (0-1, dışına taşabilir) kameradaki rengi. w: nokta ekranda mı.
            float4 Kenar(float2 p)
            {
                float4 e = ComputeScreenPos(TransformObjectToHClip(float3(p - 0.5, 0.0)));
                float2 s = e.xy / max(e.w, 1e-4);
                float ic = (e.w > 1e-3 && all(s > 0.002) && all(s < 0.998)) ? 1.0 : 0.02;
                return float4(SAMPLE_TEXTURE2D_LOD(_ARakiKameraDoku, sampler_ARakiKameraDoku, saturate(s), 0).rgb, ic);
            }

            half4 frag(V i) : SV_Target
            {
                const float D = 0.05;
                float3 top = 0; float ag = 0;
                // Dört kenardan üçer örnek: yakın kenarın rengi ağır basar (iki yönlü yumuşak geçiş)
                for (int k = -1; k <= 1; k++)
                {
                    float o = k * 0.07;
                    float4 a = Kenar(float2(-D, i.uv.y + o)), b = Kenar(float2(1.0 + D, i.uv.y + o));
                    float4 c = Kenar(float2(i.uv.x + o, -D)), d = Kenar(float2(i.uv.x + o, 1.0 + D));
                    float4 w = float4(a.w, b.w, c.w, d.w) / (float4(i.uv.x, 1.0 - i.uv.x, i.uv.y, 1.0 - i.uv.y) + D);
                    top += a.rgb * w.x + b.rgb * w.y + c.rgb * w.z + d.rgb * w.w;
                    ag += dot(w, 1.0);
                }
                float3 col = top / max(ag, 1e-4);

                float2 suv = i.ekran.xy / max(i.ekran.w, 1e-5);
                float z = SAMPLE_TEXTURE2D(_ARakiYumusakDerinlik, sampler_ARakiYumusakDerinlik, suv).r;
                z = (z > 0.05) ? clamp(z, 0.25, 3.80) : 2.50;
                col = ARakiKameraIsigi(col, suv, ARakiArkaPlanZ(suv, z));
                col += ARakiKum(i.pos.xy) * 0.4;

                float2 kn = min(i.uv, 1.0 - i.uv);
                float alfa = smoothstep(0.0, 0.06, min(kn.x, kn.y)) * _CozulmeAlfa;
                return half4(saturate(col), alfa);
            }
            ENDHLSL
        }
    }
}
