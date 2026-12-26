using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>
    /// Keşif turunun AR görüntüsü: robotun geçtiği yol zemine yatık, kesintisiz bir yol şeridi olarak çizilir (arabanın altından çıkar, içinde gidiş yönüne akan oklar),
    /// 5 m sonra kemer altın olur ve şerit de altına döner. Eskiden yarım metrede bir fener ve ince çizgi vardı (kullanıcı, 26 Ara gece: "yerde çizgi olsun, fenerli şeyler kötü").
    /// </summary>
    public sealed class KesifGorsel : MonoBehaviour
    {
        Kesif _k;
        Varliklar _v;
        Camera _kam;
        Transform _kapi, _hedefHalka;
        Material _hedefMat, _izMat;
        LineRenderer _iz;
        float _kapiYas, _alfa = 1f, _altin, _akis, _tik;
        int _izAdet;
        Vector3[] _nokta = new Vector3[64];
        RectTransform _ok, _secDugme;
        Text _yonerge;
        GameObject _hap;
        static Texture2D _izDoku;
        const float IzEn = 0.17f, IzKare = 0.30f;      // şeridin eni ve bir okun boyu, metre

        public Kumanda Kumanda { get; private set; }
        /// <summary>Üst köşedeki BAŞTAN düğmesi.</summary>
        public Action BastanBas;

        public static KesifGorsel Kur(Kesif k, Varliklar v, Camera kam)
        {
            var g = new GameObject("Kesif").AddComponent<KesifGorsel>();
            g._k = k; g._v = v; g._kam = kam;
            if (_izDoku == null) _izDoku = IzDokusu();
            g._izMat = new Material(v.parcacik) { renderQueue = 2998 };
            g._izMat.SetTexture("_BaseMap", _izDoku);
            g._izMat.SetTextureScale("_BaseMap", new Vector2(1f / IzKare, 1f));
            var iz = new GameObject("YolIzi");
            iz.transform.SetParent(g.transform, false);
            iz.transform.rotation = Quaternion.Euler(90f, 0f, 0f);      // yere yatık, kameraya dönmez
            g._iz = iz.AddComponent<LineRenderer>();
            g._iz.useWorldSpace = true; g._iz.alignment = LineAlignment.TransformZ;
            g._iz.startWidth = g._iz.endWidth = IzEn;
            g._iz.textureMode = LineTextureMode.Tile; g._iz.numCornerVertices = 3;
            g._iz.material = g._izMat; g._iz.positionCount = 0;

            g.Kumanda = Kumanda.Kur(v, false);
            var ust = new Vector2(0.5f, 1f);
            var h = Parca.Resim(g.Kumanda.Oyun, Parca.Hap, Ayarlar.HapRengi, ust, new Vector2(0, -30), new Vector2(520, 64));
            g._hap = h.gameObject;
            g._yonerge = Parca.Yazi(h.transform, v.kucukYazi, 27, "", TextAnchor.MiddleCenter, Parca.Orta, Vector2.zero, new Vector2(504, 60), 0);
            g._ok = Parca.Resim(g.Kumanda.Oyun, Parca.Ok, Ayarlar.Altin, ust, new Vector2(0, -112), new Vector2(88, 88)).rectTransform;
            g._ok.pivot = Parca.Orta; g._ok.anchoredPosition = new Vector2(0, -184);
            g._secDugme = Parca.Dugme(g.Kumanda.Oyun, v.buyukYazi, "BURADAN BAŞLA", Ayarlar.AnaDugme, ust, new Vector2(0, -130), new Vector2(380, 84), k.BuradanBasla);
            g._secDugme.gameObject.SetActive(false);
            var solUst = new Vector2(0f, 1f);
            Parca.Dugme(g.Kumanda.Oyun, v.buyukYazi, "BAŞTAN", Ayarlar.KoyuDugme, solUst, new Vector2(256, -30), new Vector2(180, 60), () => g.BastanBas?.Invoke());
            return g;
        }

        /// <summary>Bir karelik yol: iki kenarda beyaz çizgi, içi yol rengi (renk malzemeden gelir), ortada gidiş yönünü gösteren ok.</summary>
        static Texture2D IzDokusu()
        {
            const int en = 128, boy = 72;
            var t = new Texture2D(en, boy, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, anisoLevel = 8 };
            for (int x = 0; x < en; x++)
                for (int y = 0; y < boy; y++)
                {
                    float d = Mathf.Abs(y - (boy - 1) * 0.5f) / (boy * 0.5f), ok = Mathf.Abs(x - (78f - d * 46f));
                    float beyaz = Mathf.Max(Mathf.Clamp01((d - 0.80f) * 18f), d < 0.52f ? Mathf.Clamp01(8.5f - ok) * Mathf.Clamp01((0.52f - d) * 18f) : 0f);
                    float a = Mathf.Clamp01((0.985f - d) * 30f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, a * Mathf.Lerp(0f, 1f, beyaz)));
                }
            t.Apply();
            return t;
        }

        public void Sil() { Kumanda.Sil(); Destroy(gameObject); }

        /// <summary>Yeni deneme: kapı ve yol izi baştan.</summary>
        public void Sifirla()
        {
            if (_kapi != null) Destroy(_kapi.gameObject);
            _kapi = null; _hedefHalka = null; _hedefMat = null; _kapiYas = 0f; _alfa = 1f;
            _izAdet = 0; _altin = 0f; _tik = 1f;
            if (_iz != null) _iz.positionCount = 0;
            if (_govde != null) _govde.positionCount = 0;
        }

        /// <param name="araba">oyuncunun arabasının yerdeki yeri: iz onun altından çıkar</param>
        public void Guncelle(Girdi g, Transform araba, float dt)
        {
            if (_k.KapiVar && _kapi == null)
            {
                _kapi = PistAgi.KemerKur(_k.KapiYer, _k.KapiYaw, _v, transform);
                _hedefMat = Bicim.Toon(_v, Ayarlar.Altin);
                var hm = Bicim.Dondur(new[] { new Vector2(0.065f, -0.015f), new Vector2(0.092f, -0.015f), new Vector2(0.092f, 0.015f), new Vector2(0.065f, 0.015f) }, 24);
                _hedefHalka = Bicim.Nesne("DonusHalkasi", _kapi, hm, _hedefMat).transform;
                _hedefHalka.localPosition = new Vector3(0f, 0.50f, 0f);
                _hedefHalka.gameObject.SetActive(false);
                _kapiYas = 0f;
            }
            if (_kapi != null && _k.Durum == KesifDurumu.Kapi)
            {
                var hedef = new Vector3(_k.KapiYer.x, 0f, _k.KapiYer.y);
                float p = _k.SecimBekliyor ? 1f - Mathf.Exp(-dt * 8f) : 1f;
                _kapi.SetPositionAndRotation(Vector3.Lerp(_kapi.position, hedef, p), Quaternion.Slerp(_kapi.rotation, Quaternion.Euler(0f, _k.KapiYaw, 0f), p));
            }
            if (_secDugme != null) _secDugme.gameObject.SetActive(_k.SecimBekliyor && _k.Duraklama == null);
            bool don = _k.KapiyaDon;
            if (_kapi != null)
            {
                _kapiYas += dt;
                float u = Mathf.Clamp01(_kapiYas / 0.5f) - 1f;
                _kapi.localScale = new Vector3(1f, Mathf.Max(0.001f, 1f + 2.7f * u * u * u + 1.7f * u * u), 1f);
                _kapi.gameObject.SetActive(_k.Durum != KesifDurumu.Hazir);
                if (_hedefHalka != null)
                {
                    _hedefHalka.gameObject.SetActive(don);
                    if (don)
                    {
                        _hedefHalka.localPosition = new Vector3(0f, 0.50f + Mathf.Sin(Time.time * 5f) * 0.045f, 0f);
                        _hedefHalka.localRotation = Quaternion.Euler(90f, Time.time * 90f, 0f);
                        _hedefMat.SetFloat("_Parlama", 0.35f + 0.25f * Mathf.Sin(Time.time * 6f));
                    }
                }
            }
            if (_k.Durum == KesifDurumu.Hazir || _k.Durum == KesifDurumu.Red) _alfa = Mathf.MoveTowards(_alfa, 0f, dt / 0.35f);
            IzGuncelle(don, araba.position, dt); OnuGuncelle(g, araba, dt);

            bool surus = _k.Durum == KesifDurumu.Surus;
            _hap.SetActive(_k.Durum <= KesifDurumu.Surus && _k.Duraklama == null);
            Parca.Yaz(_yonerge, _k.SecimBekliyor ? "Robotu başlamak istediğin yere sür" : surus && _k.IsaretYakin ? "İşarete çok yakınsın, biraz açıl" : _k.GeriDonuyor ? "Düz pist! Aynı yoldan kapıya dön" : don ? "Altın kapıya dön, pist açılsın!" : surus && _k.Boy > 1f ? $"Pisti çiziyorsun, {_k.Boy.ToString("0.0", Hud.Tr)} m" : "Odada bir tur at, kapıya dön");
            _ok.gameObject.SetActive(don);
            if (don)
            {
                var f = _k.KapiYer - new Vector2(_kam.transform.position.x, _kam.transform.position.z);
                float a = Mathf.DeltaAngle(_kam.transform.eulerAngles.y, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg);
                _ok.localRotation = Quaternion.Euler(0f, 0f, -a);
            }
            Kumanda.Guncelle(g, 0f, _k.Duraklama, surus, dt);
        }

        LineRenderer _govde;      // şeridin renkli içi, beyaz çizgiler ve oklar üstünde
        LineRenderer _onu, _onuGovde;
        float _cubuk, _onuAlfa;
        readonly Vector3[] _onuNokta = new Vector3[17];

        /// <summary>Arabanın önünde soluklaşan devam çizgisi: oyuncu direksiyonla yolun nereye kıvrılacağını görür (arkadaki iz öne bakarken kadraja girmez).</summary>
        void OnuGuncelle(Girdi g, Transform araba, float dt)
        {
            if (_govde == null) return;
            if (_onu == null)
            {
                _onu = Instantiate(_iz.gameObject, transform).GetComponent<LineRenderer>(); _onuGovde = Instantiate(_govde.gameObject, transform).GetComponent<LineRenderer>();
                _onu.name = "YolOnu"; _onuGovde.name = "YolOnuGovde";
                _onu.sharedMaterial = _izMat; _onuGovde.sharedMaterial = _govde.sharedMaterial;
                var r = new Gradient(); r.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0.45f, 0.5f), new GradientAlphaKey(0f, 1f) });
                _onu.colorGradient = _onuGovde.colorGradient = r;
            }
            _cubuk = Mathf.Lerp(_cubuk, g.Cubuk, 1f - Mathf.Exp(-dt / 0.12f));
            _onuAlfa = Mathf.MoveTowards(_onuAlfa, _k.Durum == KesifDurumu.Surus && _k.Duraklama == null ? 1f : 0f, dt * 4f);
            _onu.enabled = _onuGovde.enabled = _onuAlfa > 0.01f;
            if (!_onu.enabled) return;
            const float adim = 0.075f;
            float yon = araba.eulerAngles.y; Vector3 q = araba.position; q.y = 0.004f;
            for (int i = 0; i < _onuNokta.Length; i++)
            {
                _onuNokta[i] = q;
                q += Quaternion.Euler(0f, yon, 0f) * Vector3.forward * (adim * _onuAlfa); yon += _cubuk * 75f * adim;
            }
            _onu.positionCount = _onuGovde.positionCount = _onuNokta.Length;
            _onu.SetPositions(_onuNokta); _onuGovde.SetPositions(_onuNokta);
        }

        /// <summary>Geçilen yol (titremesin diye komşularıyla ortalanır) ve son noktadan arabaya kadarki parça.</summary>
        void IzGuncelle(bool don, Vector3 araba, float dt)
        {
            if (_govde == null)
            {
                _govde = Instantiate(_iz.gameObject, transform).GetComponent<LineRenderer>(); _govde.name = "YolIziGovde";
                _govde.material = new Material(_v.parcacik) { renderQueue = 2997 };
                _govde.startWidth = _govde.endWidth = IzEn * 0.95f;
            }
            var yol = _k.Yol; int n = yol.Count;
            if (n >= 2 && (_k.Durum == KesifDurumu.Surus || n != _izAdet))
            {
                if (_nokta.Length < n + 2) System.Array.Resize(ref _nokta, n * 2 + 2);
                for (int i = n == _izAdet ? n : Mathf.Max(0, Mathf.Min(_izAdet, n) - 4); i < n; i++)      // yalnız sondaki noktalar yeniden hesaplanır
                {
                    int p = Mathf.Min(3, Mathf.Min(i, n - 1 - i)); Vector2 q = Vector2.zero;
                    for (int j = -p; j <= p; j++) q += yol[i + j];
                    q /= 2 * p + 1; _nokta[i] = new Vector3(q.x, 0.004f, q.y);
                }
                _izAdet = n;
                int adet = n;
                if (_k.Durum == KesifDurumu.Surus)
                {
                    // arabanın altındaki uç: son noktayla araba arasında yumuşak bağlanır
                    Vector3 uc = new Vector3(araba.x, 0.004f, araba.z), son = _nokta[n - 1];
                    if ((uc - son).sqrMagnitude > 0.0025f) _nokta[adet++] = uc;
                }
                _iz.positionCount = _govde.positionCount = adet;
                _iz.SetPositions(_nokta); _govde.SetPositions(_nokta);
            }
            if (_k.Durum == KesifDurumu.Surus && _k.Boy >= _tik) { _tik += 1f; Titresim.Cal(Titresim.Fener); }      // her metrede küçük bir tık
            _altin = Mathf.MoveTowards(_altin, don ? 1f : 0f, dt * 2f);
            _akis = Mathf.Repeat(_akis + dt * 0.9f, 1f);
            _izMat.SetTextureOffset("_BaseMap", new Vector2(-_akis, 0f));
            Color ic = Color.Lerp(Ayarlar.Yol, Ayarlar.Altin, _altin); ic.a = 0.92f * _alfa; _govde.material.SetColor("_Renk", ic);
            _izMat.SetColor("_Renk", new Color(1f, 1f, 1f, 0.95f * _alfa));
        }
    }
}
