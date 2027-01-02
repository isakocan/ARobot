// Odanın ışığı ve gürültü. Boya, cam, ıslak yol ve su gerçek odayı yansıtır: canlı 360 kare her yeni karede bir kez küçük bir dokuya çizilir (OdaIsigi.cs), burada yalnız okunur.
#ifndef HIZLI_DUNYA_ODA
#define HIZLI_DUNYA_ODA
TEXTURE2D(_DunyaIsik); SAMPLER(sampler_DunyaIsik);
TEXTURE2D(_DunyaGur); SAMPLER(sampler_DunyaGur);      // r: gürültü (32 hücre), g: katmanlı gürültü (8 hücre), b: levha çatlağına uzaklık (8 hücre), a: levhanın numarası
float4x4 _DunyaOda;      // dünya -> karenin çekildiği yer ve yön

float Gur(float2 p) { return SAMPLE_TEXTURE2D(_DunyaGur, sampler_DunyaGur, p / 32).r; }
float GurL(float2 p) { return SAMPLE_TEXTURE2D_LOD(_DunyaGur, sampler_DunyaGur, p / 32, 0).r; }
float Fbm(float2 p) { return SAMPLE_TEXTURE2D(_DunyaGur, sampler_DunyaGur, p / 8).g; }
float2 Levha(float2 p) { return SAMPLE_TEXTURE2D(_DunyaGur, sampler_DunyaGur, p / 8).ba; }
float Kar(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }

float2 SekizYuz(float3 r) { r /= abs(r.x) + abs(r.y) + abs(r.z); float2 p = r.y >= 0 ? r.xz : (1 - abs(r.zx)) * (r.xz >= 0 ? 1.0 : -1.0); return p * 0.5 + 0.5; }
/// d: dünyadaki nokta, r: yansıyan yön, bulanik: 0 ayna .. 6 yalnız ortam ışığı. Oda 3,2 m yarıçaplı, 2,3 m tavanlı sayılır
float3 Oda(float3 d, float3 r, float bulanik)
{
    float3 p = d.y < -20 ? 0 : mul(_DunyaOda, float4(d, 1)).xyz, y = mul((float3x3)_DunyaOda, r);      // menüdeki araba oyunun çok altında durur
    float a = dot(y.xz, y.xz), b = dot(p.xz, y.xz), c = dot(p.xz, p.xz) - 3.2 * 3.2;
    float t = (-b + sqrt(max(b * b - a * c, 0))) / max(a, 1e-5); if (y.y > 0) t = min(t, (2.3 - p.y) / max(y.y, 1e-4));
    return SAMPLE_TEXTURE2D_LOD(_DunyaIsik, sampler_DunyaIsik, SekizYuz(p + y * t), bulanik).rgb;
}
float3 Isilti(float3 c) { float l = max(c.r, max(c.g, c.b)); float k = saturate(l); k *= k; return c * (1 + 2.2 * k * k * saturate(l)); }      // patlayan pencere ve lamba yansımada da parlar
#endif
