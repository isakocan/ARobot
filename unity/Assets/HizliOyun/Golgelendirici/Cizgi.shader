// Nitrodaki hız çizgileri. Ekranı kaplayan arayüz resmi, ortası boştur.
Shader "HizliOyun/Cizgi"
{
    Properties { [PerRendererData] _MainTex ("", 2D) = "white" {} _Guc ("Güç", Range(0, 1)) = 0 _Mavi ("Hızlandırıcının mavi kenarı", Range(0, 1)) = 0 }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Guc, _Mavi;
            struct v2f { float4 yer : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_img i) { v2f o; o.yer = UnityObjectToClipPos(i.vertex); o.uv = i.texcoord; return o; }
            float rast(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
            half4 frag(v2f i) : SV_Target
            {
                float2 p = (i.uv - float2(0.5, 0.52)) * float2(2.0, 1.25);
                float uzak = length(p), dilim = (atan2(p.y, p.x) / 6.2831853 + 0.5) * 110;
                float tohum = rast(float2(floor(dilim), floor(_Time.y * 8)));
                float ince = smoothstep(0.5, 0.0, abs(frac(dilim) - 0.5) / max(0.02, uzak - 0.35));
                float a = step(0.66, tohum) * ince * smoothstep(0.62 + tohum * 0.22, 1.18, uzak);
                // Üst ve alt HUD köşelerinde yumuşak söndürme: sıra ve süre yazıları hiç kapanmaz
                float hudMaske = smoothstep(0.04, 0.24, i.uv.y) * smoothstep(0.96, 0.72, i.uv.y);
                half3 renk = lerp(half3(0.42, 0.90, 1.0), half3(1, 1, 1), step(0.84, tohum));
                a *= 0.26 * hudMaske * _Guc;
                // hızlandırıcı: kenarlarda hafif mavi ışık, ortası (yol ve araba) olduğu gibi kalır, titremez
                float kenar = smoothstep(0.62, 1.30, length((i.uv - 0.5) * float2(2.0, 1.7))) * 0.42 * _Mavi;
                float top = a + kenar * (1 - a);
                return half4((renk * a + half3(0.12, 0.46, 1.0) * kenar * (1 - a)) / max(top, 1e-3), top);
            }
            ENDCG
        }
    }
}
