// Yarış sonu küçük gezegen. Gerçek oda canlı 360 kareden ışın izlenerek, oyun nesneleri küp dokudan (örtüsüyle) gelir. _K 1 normal göz, 2 küçük gezegen.
Shader "HizliOyun/DunyaGezegen"
{
    Properties { _MainTex ("bos", 2D) = "black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            samplerCUBE _Kup; sampler2D _DunyaKare; float4x4 _Don, _DunyaOda, _DunyaMount, _DunyaLens2; float4 _Goz; float _K, _Fov, _Oran, _Gok, _Kay2;
            struct A { float4 yer : SV_POSITION; float2 uv : TEXCOORD0; };
            A vert(appdata_img i) { A o; o.yer = UnityObjectToClipPos(i.vertex); o.uv = i.texcoord; return o; }
            float Kar(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float3 LensOku(float3 c, float4 l) { float th = acos(clamp(c.z, -1, 1)); float2 yan = c.xy / max(length(c.xy), 1e-6), px = l.xy + float2(yan.x, -yan.y) * (th * (1 + l.w * (th * th - 1)) * l.z); return tex2Dlod(_DunyaKare, float4(px.x / 1280, 1 - px.y / 720, 0, 0)).rgb; }
            float3 OdaTam(float3 d, float3 r)
            {
                float3 p = mul(_DunyaOda, float4(d, 1)).xyz, y = mul((float3x3)_DunyaOda, r);
                float a = dot(y.xz, y.xz), b = dot(p.xz, y.xz), c = dot(p.xz, p.xz) - 2.5 * 2.5, t = (-b + sqrt(max(b * b - a * c, 0))) / max(a, 1e-5);
                t = min(t, y.y > 0 ? (2.3 - p.y) / max(y.y, 1e-4) : (-0.189 - p.y) / min(y.y, -1e-4));
                float3 m = normalize(mul((float3x3)_DunyaMount, normalize(p + y * t))); float w = saturate(m.z / 0.05 * 0.5 + 0.5);
                return lerp(LensOku(mul((float3x3)_DunyaLens2, float3(-m.x, m.y, -m.z)), float4(960.28, 317.94, 190.24, -0.0256)), LensOku(m, float4(318.20, 316.51, 189.07, -0.0280)), w);
            }
            float4 frag(A i) : SV_Target
            {
                float2 p = (i.uv * 2 - 1) * float2(_Oran, 1); p.x += _Kay2; float R = max(length(p), 1e-5), th = min(_K * atan(R * tan(_Fov * 0.5 / _K)), 3.10);
                float3 d = mul((float3x3)_Don, float3(p / R * sin(th), cos(th))); float4 ar = texCUBE(_Kup, d);
                float3 c = OdaTam(_Goz.xyz, d); float y = asin(clamp(normalize(d).y, -1, 1));
                float g = _Gok * smoothstep(0.42, 0.80, y);
                float3 gok = lerp(float3(0.010, 0.014, 0.060), float3(0.050, 0.018, 0.110), saturate(0.5 + 0.5 * sin(p.x * 1.3 + p.y * 2.1)));
                for (int k = 0; k < 2; k++) { float ol = 26 + 30 * k; float2 a = floor(p * ol), f = frac(p * ol) - 0.5; float h = Kar(a + k * 7); gok += step(0.90, h) * smoothstep(0.16, 0.02, length(f + (float2(Kar(a + 3), Kar(a + 5)) - 0.5) * 0.6)) * (0.35 + 0.65 * Kar(a + 9)); }
                c = lerp(c, gok, g); return float4(ar.rgb + c * (1 - saturate(ar.a)), 1);
            }
            ENDHLSL
        }
    }
}
