// Canlı 360 kareyi sekizyüzlü küçük dokuya çizer (OdaIsigi.cs, yalnız yeni kare gelince). Robot görüntüsü yokken düz bir stüdyo ışığı.
Shader "HizliOyun/DunyaIsik"
{
    Properties { _MainTex ("bos", 2D) = "black" {} _Var ("Kare var", Float) = 0 }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _DunyaKare; float4x4 _DunyaMount, _DunyaLens2; float _Var;
            struct A { float4 yer : SV_POSITION; float2 uv : TEXCOORD0; };
            A vert(appdata_img i) { A o; o.yer = UnityObjectToClipPos(i.vertex); o.uv = i.texcoord; return o; }
            float3 LensOku(float3 c, float4 l) { float th = acos(clamp(c.z, -1, 1)); float2 yan = c.xy / max(length(c.xy), 1e-6), px = l.xy + float2(yan.x, -yan.y) * (th * (1 + l.w * (th * th - 1)) * l.z); return tex2Dlod(_DunyaKare, float4(px.x / 1280, 1 - px.y / 720, 0, 0)).rgb; }
            float4 frag(A i) : SV_Target
            {
                float2 p = i.uv * 2 - 1; float3 r = float3(p.x, 1 - abs(p.x) - abs(p.y), p.y); if (r.y < 0) r.xz = (1 - abs(r.zx)) * (r.xz >= 0 ? 1.0 : -1.0); r = normalize(r);
                if (_Var < 0.5)
                {
                    float3 c = lerp(float3(0.16, 0.17, 0.20), float3(0.46, 0.50, 0.58), smoothstep(-0.25, 0.55, r.y)); float2 q = r.xz / max(r.y, 0.05);
                    c += float3(0.95, 0.97, 1.0) * smoothstep(0.62, 0.50, abs(q.x - 0.25)) * smoothstep(1.7, 1.4, abs(q.y)) * step(0.05, r.y); c += float3(0.30, 0.28, 0.24) * smoothstep(0.10, 0.02, abs(r.y - 0.16)); return float4(c, 1);
                }
                float3 m = normalize(mul((float3x3)_DunyaMount, r)); float w = saturate(m.z / 0.05 * 0.5 + 0.5);
                return float4(lerp(LensOku(mul((float3x3)_DunyaLens2, float3(-m.x, m.y, -m.z)), float4(960.28, 317.94, 190.24, -0.0256)), LensOku(m, float4(318.20, 316.51, 189.07, -0.0280)), w), 1);
            }
            ENDHLSL
        }
    }
}
