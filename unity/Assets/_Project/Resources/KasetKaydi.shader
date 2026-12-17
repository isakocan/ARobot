Shader "Hidden/ARaki/KasetKaydi"
{
    Properties { _MainTex ("", 2D) = "black" {} _No ("", Float) = 0 }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _No;
            struct v2f { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img v) { v2f o; o.p = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
            float R(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233)) + _No * 3.17) * 43758.5453); }
            half4 frag(v2f i) : SV_Target
            {
                // Eski kaset: satırlar hafif kayar, bir bant yukarı çıkarken daha çok kayar
                float satir = floor(i.uv.y * 144.0);
                float bant = 1.0 - smoothstep(0.0, 0.06, abs(i.uv.y - frac(_No * 0.137)));
                float kay = (R(float2(satir, 1.0)) - 0.5) * 0.006 + bant * (R(float2(satir, 2.0)) - 0.5) * 0.05;
                float2 uv = float2(i.uv.x + kay, i.uv.y), e = float2(_MainTex_TexelSize.x * 1.5, 0.0);
                float3 c = (tex2D(_MainTex, uv).rgb + tex2D(_MainTex, uv + e).rgb + tex2D(_MainTex, uv - e).rgb) / 3.0;
                float l = dot(c, float3(0.299, 0.587, 0.114));
                #ifndef UNITY_COLORSPACE_GAMMA
                l = LinearToGammaSpaceExact(l);
                #endif
                l = saturate(l * 1.35 + 0.05);
                l += (R(floor(i.uv * float2(256.0, 144.0))) - 0.5) * 0.13 + bant * 0.06;
                l *= 0.90 + 0.10 * step(0.25, frac(satir * 0.5));
                float2 k = i.uv - 0.5;
                l *= 1.0 - dot(k, k) * 0.9;
                float3 o = saturate(l * float3(0.90, 1.0, 0.93));
                #ifndef UNITY_COLORSPACE_GAMMA
                o = GammaToLinearSpace(o);
                #endif
                return half4(o, 1.0);
            }
            ENDHLSL
        }
    }
}
