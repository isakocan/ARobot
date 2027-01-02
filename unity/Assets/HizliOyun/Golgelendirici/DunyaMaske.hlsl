// Yeni zemin bu noktada var mı ve dünya değişimi oraya ulaştı mı. Çimen, yeni zemin ve ıslak yerdeki yansıma aynı kenarı kullanır.
#ifndef HIZLI_DUNYA_MASKE
#define HIZLI_DUNYA_MASKE
TEXTURE2D(_HizliCimen); SAMPLER(sampler_HizliCimen);
float4 _HizliCimenKose;      // xy: haritanın köşesi (m), z: 1 / boyu, w: hücre (m)
float4 _DunyaGecis;      // xy: kapıdan geçilen yer, z: yayılan değişimin yarıçapı (m), w: değişim başladı mı
float Obek(float2 xz) { return Gur(xz * 13) * 0.6 + Gur(xz * 31 + 9) * 0.4; }
float GecisUzak(float2 xz, float obek) { return distance(xz, _DunyaGecis.xy) + (obek - 0.5) * 0.20; }
float ZeminVar(float2 xz)
{
    float2 m = SAMPLE_TEXTURE2D_LOD(_HizliCimen, sampler_HizliCimen, (xz - _HizliCimenKose.xy) * _HizliCimenKose.z, 0).rg;
    float obek = GurL(xz * 13) * 0.6 + GurL(xz * 31 + 9) * 0.4;
    return smoothstep(0.16, 0.26, m.r * 1.35 - obek * 0.55) * m.g * (_DunyaGecis.w > 0.5 ? step(GecisUzak(xz, obek), _DunyaGecis.z) : 1);
}
/// Yerin altındaki ayna görüntüsünün gücü: bakış ışınının yere değdiği yerdeki ıslaklık ve açı
float Aynada(float3 d)
{
    float3 k = _WorldSpaceCameraPos; float2 q = k.xz + (d.xz - k.xz) * (k.y / max(k.y - d.y, 1e-4)); float3 V = normalize(d - k); float a = 1 - saturate(-V.y); a *= a;
    return ZeminVar(q) * (0.05 + 0.95 * a * a) * smoothstep(0.42, 0.02, -d.y);
}
#endif
