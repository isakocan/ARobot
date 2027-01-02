// Son dünyanın bütün binaları ve yol kenarı dizisi tek ağdır (SonDunya.cs). Pencereler kodla, camı gerçek odayı yansıtır. Dünya değişimi oraya ulaşınca her biri yerden yükselir, çimen haritası gizliyse çizilmez.
Shader "HizliOyun/DunyaBina"
{
    Properties { _Ayna ("Ayna", Float) = 0 _Kay ("K", Float) = 1 _Hed ("H", Float) = 0 _Yuz ("Y", Float) = 2 }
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
            #include "DunyaBuyu.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half _Ayna, _Kay, _Hed, _Yuz;
            CBUFFER_END
            struct Giris { float4 yer : POSITION; float3 normal : NORMAL; half4 renk : COLOR; float4 p : TEXCOORD0; float4 m : TEXCOORD1; };      // p: katın içindeki yer (m) ve numara, m: merkez xz, katın boyu, tür (0 bina, 1 düz renk)
            struct Ara { float4 yer : SV_POSITION; float3 n : TEXCOORD0; float3 d : TEXCOORD1; float3 p : TEXCOORD2; half3 no : TEXCOORD3; nointerpolation float3 ek : TEXCOORD4; half4 renk : TEXCOORD5; };
            Ara vert(Giris i)
            {
                Ara o; o.d = Buyut(i.yer.xyz, i.m.xy); o.n = i.normal; o.no = i.normal; if (_Ayna > 0.5) { o.d.y = -o.d.y; o.n.y = -o.n.y; }
                o.yer = TransformWorldToHClip(o.d); o.p = i.p.xyz; o.ek = float3(i.p.w, i.m.z, i.m.w); o.renk = i.renk; return o;
            }
            half4 frag(Ara i) : SV_Target
            {
                float guc = 1; if (_Ayna > 0.5) { guc = Aynada(i.d); clip(guc - 0.01); }
                float3 V = normalize(i.d - _WorldSpaceCameraPos), n = normalize(i.n), a = abs(i.no); float t = i.ek.x; float3 oda = Isilti(Oda(float3(i.d.x, abs(i.d.y), i.d.z), reflect(V, n), 0.8)), c;
                if (i.ek.z > 0.5) c = i.renk.rgb * (0.55 + 0.45 * saturate(n.y * 0.5 + 0.5) + i.renk.a * 1.6) + oda * i.renk.rgb * 0.12;      // yol kenarı: düz renk ve kendi ışığı
                else
                {
                    float3 beton = lerp(float3(0.045, 0.055, 0.085), float3(0.12, 0.13, 0.17), Kar(float2(t, 3))); float ters = 1 - saturate(-dot(n, V)); ters *= ters; float fr = lerp(0.10, 1, ters * ters);
                    if (a.y < 0.5)
                    {
                        c = beton * (0.7 + 0.5 * a.x); float2 uv = a.x > 0.5 ? i.p.zy : i.p.xy, hu = float2(0.023 + 0.007 * Kar(float2(t, 1)), 0.031 + 0.009 * Kar(float2(t, 2))), q = uv / hu, h = floor(q), f = frac(q); float2 dq = fwidth(uv) / hu; float ince = max(dq.x, dq.y);
                        float yum = 0.05 + ince * 0.6; float2 k = smoothstep(0.15 - yum, 0.15 + yum, f) * smoothstep(0.15 - yum, 0.15 + yum, 1 - f);
                        float acik = step(0.56, Kar(h + t)); float3 is = lerp(float3(1.0, 0.72, 0.34), float3(0.45, 0.80, 1.0), step(0.62, Kar(h * 1.7 + t + 5))) * (0.50 + 0.45 * Kar(h + t + 9));
                        float3 cam = lerp(float3(0.02, 0.03, 0.05) + oda * (0.35 + 0.65 * fr), is, acik * 0.92);
                        c = lerp(lerp(c, cam, k.x * k.y), beton * 0.6 + float3(0.23, 0.20, 0.17) + oda * 0.12, smoothstep(0.16, 0.48, ince));      // uzakta pencereler erir, titremez
                        c = lerp(c, i.renk.rgb * 1.5, smoothstep(0.0075, 0.004, abs(i.ek.y * 0.5 - i.p.y - 0.012)) * step(0.35, Kar(float2(t, 8))));
                        c *= lerp(0.45, 1, smoothstep(0, 0.07, abs(i.d.y)));
                    }
                    else c = beton * 1.4 + oda * 0.10;
                }
                return _Ayna > 0.5 ? half4(c * guc, 0.85 * guc) : half4(c, 1);
            }
            ENDHLSL
        }
    }
}
