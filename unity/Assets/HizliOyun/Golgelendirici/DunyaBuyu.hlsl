// Dünya değişimi bir halka gibi yayılır: merkezi m olan parça, halka ona ulaşınca yerden hafif taşarak yükselir. Zaman SonDunya.cs'teki yarıçap formülünün tersidir.
#ifndef HIZLI_DUNYA_BUYU
#define HIZLI_DUNYA_BUYU
float _DunyaYas;      // kapıdan geçeli kaç saniye oldu, eksi: henüz geçilmedi
float Buyume(float2 m)
{
    float d = distance(m, _DunyaGecis.xy), ta = (-1.15 + sqrt(1.3225 + 3 * max(d - 0.10, 0))) / 1.5, y = _DunyaYas - ta;
    float2 c = SAMPLE_TEXTURE2D_LOD(_HizliCimen, sampler_HizliCimen, (m - _HizliCimenKose.xy) * _HizliCimenKose.z, 0).rg;
    float u = saturate(y / 0.75) - 1; return y <= 0 ? 0 : (1 + 2.2 * u * u * u + 1.2 * u * u) * smoothstep(0.02, 0.6, c.g);
}
float3 Buyut(float3 d, float2 m) { float k = Buyume(m); float en = saturate(k * 4); return k <= 0.001 ? float3(m.x, -5, m.y) : float3(m.x + (d.x - m.x) * en, d.y * k, m.y + (d.z - m.y) * en); }
#endif
