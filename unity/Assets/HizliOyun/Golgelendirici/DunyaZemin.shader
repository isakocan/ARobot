// Son turun zemini. Çimenle aynı haritayı ve kenarı kullanır, kapıdan geçilen yerden halka halka yayılır. LAV, UZAY, DENIZ ya da (hiçbiri) ŞEHİR.
Shader "HizliOyun/DunyaZemin"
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
            #pragma multi_compile_local _ LAV UZAY DENIZ
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "DunyaOda.hlsl"
            #include "DunyaMaske.hlsl"
            TEXTURE2D(_DunyaYol); SAMPLER(sampler_DunyaYol);      // yola uzaklık, 1 = 0,64 m
            struct Giris { float4 yer : POSITION; };
            struct Ara { float4 yer : SV_POSITION; float2 xz : TEXCOORD0; };
            Ara vert(Giris i) { Ara o; float3 d = TransformObjectToWorld(i.yer.xyz); o.yer = TransformWorldToHClip(d); o.xz = d.xz; return o; }
            float2 Kar2(float2 p) { float n = Kar(p); return float2(n, Kar(p + n + 17.3)); }
            float Yildiz(float2 p, float yog) { float2 a = floor(p), f = frac(p) - 0.5, h = Kar2(a); float r = 0.03 + 0.10 * h.x * h.x; return step(1 - yog, Kar(a + 7.7)) * smoothstep(r, r * 0.15, length(f - (h - 0.5) * 0.7)) * (0.5 + 0.5 * h.y); }
            half4 frag(Ara i) : SV_Target
            {
                float2 uv = (i.xz - _HizliCimenKose.xy) * _HizliCimenKose.z, m = SAMPLE_TEXTURE2D(_HizliCimen, sampler_HizliCimen, uv).rg;
                if (m.r * m.g < 0.02) discard;
                float yol = SAMPLE_TEXTURE2D(_DunyaYol, sampler_DunyaYol, uv).r * 0.64, obek = Obek(i.xz), rr = GecisUzak(i.xz, obek); if (_DunyaGecis.w > 0.5) clip(_DunyaGecis.z - rr);
                float g = m.r * 1.35 - obek * 0.55; float2 w = fwidth(i.xz); float ince = max(w.x, w.y), yum = clamp(ince * 4, 0.012, 0.25), a = smoothstep(0.20 - yum, 0.20 + yum, g) * m.g; clip(a - 0.004);
                float3 d = float3(i.xz.x, 0, i.xz.y), V = normalize(d - _WorldSpaceCameraPos), c = 0; float u = distance(d, _WorldSpaceCameraPos), t = _Time.y, net = saturate(1 - ince * 14);
                float3 halka = float3(1.0, 0.45, 2.0);      // yayılan kenarın ışığı
            #if defined(LAV)
                halka = float3(2.2, 0.85, 0.15);
                float2 p = i.xz * 5.2; p += 0.35 * float2(Gur(p * 0.7 + t * 0.10), Gur(p * 0.7 + 11 - t * 0.12)); float2 l = Levha(p); float gur = Fbm(i.xz * 9 + t * 0.05), havuz = smoothstep(0.50, 0.64, Fbm(i.xz * 1.7 + 4.2 + t * 0.012));
                float catlak = smoothstep(0.03, 0.20 + 0.10 * gur, l.x) * (1 - havuz * 0.96), ak = Fbm(i.xz * 6 + float2(t * 0.10, -t * 0.07) + 2 * Fbm(i.xz * 4 - t * 0.05));
                float3 kor = lerp(float3(0.95, 0.075, 0.004), float3(1.35, 0.52, 0.045), smoothstep(0.30, 0.66, ak)); kor = lerp(kor, float3(1.5, 1.05, 0.35), smoothstep(0.62, 0.80, ak)) * (0.86 + 0.14 * sin(t * 1.7 + l.y * 6.28));
                float3 kabuk = lerp(float3(0.018, 0.013, 0.016), float3(0.060, 0.042, 0.044), gur) * (0.75 + 0.6 * l.y) + float3(0.55, 0.06, 0.003) * smoothstep(0.42, 0.10, l.x) * 0.55;      // çatlağa bakan yanlar kızarır
                c = lerp(float3(0.015, 0.010, 0.012), lerp(kor, kabuk, catlak), smoothstep(0.24, 0.42, g)) + float3(0.40, 0.05, 0.0) * smoothstep(0.44, 0.34, yol) * 0.35;
            #elif defined(UZAY)      // zeminin altı boşluk
                float2 s = V.xz / max(-V.y, 0.05), q = i.xz + s * 0.045, mm = SAMPLE_TEXTURE2D(_HizliCimen, sampler_HizliCimen, (q - _HizliCimenKose.xy) * _HizliCimenKose.z).rg; float ic = 1 - smoothstep(0.18, 0.24, mm.r * 1.35 - Obek(q) * 0.55);
                float2 uz = i.xz + s * 3.2, yy = uz / (1 + 0.10 * length(uz - _WorldSpaceCameraPos.xz)); float n1 = Fbm(yy * 0.9 + 3), n2 = Fbm(yy * 1.6 + 20 + n1);
                c = lerp(float3(0.004, 0.005, 0.030), float3(0.10, 0.02, 0.24), smoothstep(0.32, 0.70, n1)); c = lerp(c, float3(0.02, 0.22, 0.42), smoothstep(0.50, 0.80, n2) * 0.75); float bulut = smoothstep(0.52, 0.86, n1 * 0.6 + n2 * 0.4); c += float3(0.60, 0.10, 0.38) * bulut * bulut * 0.6;
                c += Yildiz((i.xz + s * 0.9) * 7, 0.34) * float3(1.0, 0.95, 0.82) * 1.2 + Yildiz((i.xz + s * 2.0) * 6 + 9, 0.45) * float3(0.75, 0.86, 1.0) + Yildiz((i.xz + s * 4.0) * 5 + 31, 0.5) * 0.7;
                for (int k = 0; k < 3; k++)      // aşağıda duran gezegenler
                {
                    float3 o = k == 0 ? float3(0.9, -1.5, 1.2) : k == 1 ? float3(-1.5, -2.2, -0.6) : float3(0.2, -1.1, -1.9); float R = k == 0 ? 0.62 : k == 1 ? 0.95 : 0.30; o.xz += _HizliCimenKose.xy + 0.5 / _HizliCimenKose.z;
                    float3 oc = _WorldSpaceCameraPos - o; float b = dot(oc, V), h = b * b - dot(oc, oc) + R * R; if (h < 0) continue;
                    float3 n = normalize(oc + V * (-b - sqrt(h))); float is = saturate(dot(n, float3(-0.533, 0.799, -0.320))), ba = GurL(float2(n.y * 5 + GurL(n.xz * 3) * 1.4, k * 7)), ke = 1 - saturate(dot(n, -V));
                    float3 r1 = k == 0 ? float3(1.0, 0.42, 0.12) : k == 1 ? float3(0.10, 0.45, 0.90) : float3(0.75, 0.75, 0.80), r2 = k == 0 ? float3(1.0, 0.80, 0.42) : k == 1 ? float3(0.35, 0.90, 0.85) : float3(0.45, 0.42, 0.50);
                    c = lerp(r1, r2, smoothstep(0.35, 0.65, ba)) * (0.10 + 1.05 * is) + ke * ke * ke * float3(0.3, 0.5, 0.9) * 0.7;
                }
                c = lerp(c, float3(0.46, 0.48, 0.55) * (0.55 + 0.45 * Gur(i.xz * 60)), ic) + float3(0.10, 0.65, 1.0) * smoothstep(0.32, 0.22, g) * (1 - ic) * 0.6;
            #elif defined(DENIZ)
                halka = float3(0.7, 1.7, 1.9);
                float2 q = i.xz * 7, q2 = q * 2.1 - t * 0.9; q += t * 0.7; const float e = 0.12; float h0 = Gur(q) + 0.6 * Gur(q2), hx = Gur(q + float2(e, 0)) + 0.6 * Gur(q2 + float2(e * 2.1, 0)), hz = Gur(q + float2(0, e)) + 0.6 * Gur(q2 + float2(0, e * 2.1));
                float yumusa = saturate(1.1 - u * 0.28) * 0.10 / e; float3 n = normalize(float3((h0 - hx) * yumusa, 1, (h0 - hz) * yumusa)), r = reflect(V, n); r.y = abs(r.y); float fr = 1 - saturate(dot(-V, n)); fr = 0.10 + 0.80 * fr * fr * fr;
                float kos = saturate(1 - Levha(i.xz * 5 + float2(Gur(i.xz * 4 + t * 0.4), Gur(i.xz * 4 + 9 - t * 0.35)) * 0.9).x * 2.6); float kk = kos * kos; float3 su = lerp(float3(0.0, 0.17, 0.30), float3(0.01, 0.42, 0.50), Fbm(i.xz * 1.5 + 5)) + float3(0.35, 0.75, 0.75) * kk * kk * kos * 0.40 * net;
                c = lerp(su, Oda(d, r, 1) * float3(0.90, 1.0, 1.05), fr * 0.80);
                float kop = smoothstep(0.375, 0.335, yol + 0.022 * sin(t * 1.4 + i.xz.x * 9) + 0.05 * (Gur(i.xz * 22 + t * 0.5) - 0.5)) + smoothstep(0.45, 0.30, g + 0.05 * sin(t * 1.2 + obek * 6)); c = lerp(c, float3(0.93, 0.98, 1.0), saturate(kop) * 0.92);
            #else      // ŞEHİR: ıslak asfalt, kaldırım, neon bordür
                float su = smoothstep(0.40, 0.60, Fbm(i.xz * 1.6 + 7)), puruz = (0.012 + (1 - su) * 0.06) * saturate(1.35 - u * 0.5), gr = Gur(i.xz * 70);
                float3 n = normalize(float3((gr - 0.5) * puruz, 1, (Gur(i.xz * 70 + 13) - 0.5) * puruz)), oda = Isilti(Oda(d, reflect(V, n), 1.2 - su)); float fr = 1 - saturate(-V.y); fr *= fr; fr = 0.05 + 0.95 * fr * fr;
                float2 ta = i.xz / 0.055 + 0.5, kar = abs(frac(ta) - 0.5); float kaldirim = smoothstep(0.500, 0.494, yol); float3 tas = float3(0.17, 0.18, 0.21) * (0.80 + 0.25 * Kar(floor(ta))) * lerp(1, smoothstep(0.02, 0.05, min(kar.x, kar.y)) * 0.5 + 0.5, net);
                float3 asf = float3(0.030, 0.033, 0.042) * (0.90 + 0.5 * (Gur(i.xz * 210) - 0.3) * net + 0.3 * su); c = lerp(asf, tas, kaldirim) + oda * fr * lerp(0.45 + 0.55 * su, 0.30, kaldirim);
                float hat = (yol - 0.505) / max(0.0045, ince * 1.5); c += lerp(float3(0.05, 0.85, 1.0), float3(1.0, 0.12, 0.70), smoothstep(-0.3, 0.3, sin(i.xz.x * 1.3 + i.xz.y * 0.9))) * exp(-hat * hat) * 1.1;
            #endif
                if (_DunyaGecis.w > 0.5) { float kz = saturate(1 - (_DunyaGecis.z - rr) / 0.26); c += halka * kz * kz; }
                return half4(max(c, 0), a);
            }
            ENDHLSL
        }
    }
}
