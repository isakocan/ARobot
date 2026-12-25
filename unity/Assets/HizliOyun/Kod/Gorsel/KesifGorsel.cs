using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>
    /// Keşif turunun AR görüntüsü: arkadan uzayan kaba şerit yerine
    /// her 0,50 m'de zemine yaylanarak konan 6 yüzlü holografik iz fenerleri,
    /// onları bağlayan parlayan kesikli AR kılavuz çizgisi ve 5 m sonra kemerde parlayan dönüş halkası.
    /// </summary>
    public sealed class KesifGorsel : MonoBehaviour
    {
        sealed class Fener
        {
            public Transform Kok, Kristal;
            public Material Mat;
            public float Yas, Mesafe;
        }

        Kesif _k;
        Varliklar _v;
        Camera _kam;
        Transform _kapi, _hedefHalka;
        Material _hedefMat, _hatMat;
        LineRenderer _hat;
        float _kapiYas, _alfa = 1f, _sonFenerYol;
        int _sonYolAdet;
        readonly List<Fener> _fenerler = new List<Fener>();
        readonly List<Vector3> _hatNokta = new List<Vector3>();
        RectTransform _ok, _secDugme;
        Text _yonerge;
        GameObject _hap;
        static Mesh _halkaMesh, _elmasMesh;
        static Texture2D _hatDoku;

        public Kumanda Kumanda { get; private set; }
        /// <summary>Üst köşedeki BAŞTAN ve ÇIK düğmeleri.</summary>
        public Action BastanBas, CikBas;

        public static KesifGorsel Kur(Kesif k, Varliklar v, Camera kam)
        {
            var g = new GameObject("Kesif").AddComponent<KesifGorsel>();
            g._k = k; g._v = v; g._kam = kam;
            if (_halkaMesh == null)
                _halkaMesh = Bicim.Dondur(new[] { new Vector2(0.062f, 0.002f), new Vector2(0.084f, 0.002f), new Vector2(0.084f, 0.014f), new Vector2(0.062f, 0.014f) }, 24);
            if (_elmasMesh == null)
                _elmasMesh = Bicim.Dondur(new[] { new Vector2(0.001f, -0.036f), new Vector2(0.025f, 0f), new Vector2(0.001f, 0.036f) }, 6);
            if (_hatDoku == null) _hatDoku = KesikliDoku();

            g._hatMat = new Material(v.parcacik) { renderQueue = 2998 };
            g._hatMat.SetTexture("_BaseMap", _hatDoku);
            g._hatMat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.85f));
            var lrGo = new GameObject("KilavuzHatti");
            lrGo.transform.SetParent(g.transform, false);
            g._hat = lrGo.AddComponent<LineRenderer>();
            g._hat.useWorldSpace = true;
            g._hat.startWidth = 0.020f;
            g._hat.endWidth = 0.020f;
            g._hat.textureMode = LineTextureMode.Tile;
            g._hat.material = g._hatMat;
            g._hat.positionCount = 0;

            g.Kumanda = Kumanda.Kur(v, true, false, false);
            var ust = new Vector2(0.5f, 1f);
            var h = Parca.Resim(g.Kumanda.Oyun, Parca.Hap, Ayarlar.HapRengi, ust, new Vector2(0, -30), new Vector2(520, 64));
            g._hap = h.gameObject;
            g._yonerge = Parca.Yazi(h.transform, v.kucukYazi, 27, "", TextAnchor.MiddleCenter, Parca.Orta, Vector2.zero, new Vector2(504, 60), 0);
            g._ok = Parca.Resim(g.Kumanda.Oyun, Parca.Ok, Ayarlar.Altin, ust, new Vector2(0, -112), new Vector2(88, 88)).rectTransform;
            g._ok.pivot = Parca.Orta; g._ok.anchoredPosition = new Vector2(0, -184);
            g._secDugme = Parca.Dugme(g.Kumanda.Oyun, v.buyukYazi, "BURADAN BAŞLA", Ayarlar.AnaDugme, ust, new Vector2(0, -130), new Vector2(380, 84), k.BuradanBasla);
            g._secDugme.gameObject.SetActive(false);
            var solUst = new Vector2(0f, 1f);
            Parca.Dugme(g.Kumanda.Oyun, v.buyukYazi, "BAŞTAN", Ayarlar.KoyuDugme, solUst, new Vector2(140, -60), new Vector2(210, 68), () => g.BastanBas?.Invoke());
            Parca.Dugme(g.Kumanda.Oyun, v.buyukYazi, "ÇIK", Ayarlar.KoyuDugme, solUst, new Vector2(400, -60), new Vector2(130, 68), () => g.CikBas?.Invoke());
            return g;
        }

        static Texture2D KesikliDoku()
        {
            var t = new Texture2D(64, 4, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int x = 0; x < 64; x++)
            {
                bool dolu = x < 34;
                Color c = dolu ? Color.Lerp(Ayarlar.Nitro, Color.white, x > 24 ? 0.5f : 0f) : Color.clear;
                for (int y = 0; y < 4; y++) t.SetPixel(x, y, c);
            }
            t.Apply();
            return t;
        }

        public void Sil() { Kumanda.Sil(); Destroy(gameObject); }

        /// <summary>Yeni deneme: kapı ve iz fenerleri baştan.</summary>
        public void Sifirla()
        {
            if (_kapi != null) Destroy(_kapi.gameObject);
            _kapi = null; _hedefHalka = null; _hedefMat = null; _kapiYas = 0f; _alfa = 1f;
            _sonYolAdet = 0; _sonFenerYol = 0f;
            foreach (var f in _fenerler) if (f.Kok != null) Destroy(f.Kok.gameObject);
            _fenerler.Clear();
            _hatNokta.Clear();
            if (_hat != null) _hat.positionCount = 0;
        }

        public void Guncelle(Girdi g, float dt)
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
            FenerleriGuncelle(don, dt);

            bool surus = _k.Durum == KesifDurumu.Surus;
            _hap.SetActive(_k.Durum <= KesifDurumu.Surus && _k.Duraklama == null);
            Parca.Yaz(_yonerge, _k.SecimBekliyor ? "Robotu başlamak istediğin yere sür" : _k.GeriDonuyor ? "Düz pist! Aynı yoldan kapıya dön" : don ? "Altın kapıya dön, pist açılsın!" : surus && _k.Boy > 1f ? $"Fener izi bırak, {_k.Boy.ToString("0.0", Hud.Tr)} m" : "Odada bir tur at, kapıya dön");
            _ok.gameObject.SetActive(don);
            if (don)
            {
                var f = _k.KapiYer - new Vector2(_kam.transform.position.x, _kam.transform.position.z);
                float a = Mathf.DeltaAngle(_kam.transform.eulerAngles.y, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg);
                _ok.localRotation = Quaternion.Euler(0f, 0f, -a);
            }
            Kumanda.Guncelle(g, 0f, _k.Duraklama, surus, dt);
        }

        /// <summary>Her 0,50 m'de bir zemine 6 yüzlü holografik iz feneri yerleştirir ve kesikli çizgiyle bağlar.</summary>
        void FenerleriGuncelle(bool don, float dt)
        {
            const float FenerAralik = 0.50f;
            if (_k.Durum == KesifDurumu.Surus && _k.Yol.Count > _sonYolAdet + 4)
            {
                int i = _k.Yol.Count - 5;
                _sonYolAdet = i;
                if (_k.Boy - _sonFenerYol >= FenerAralik || _fenerler.Count == 0)
                {
                    _sonFenerYol = _k.Boy;
                    var p = _k.Yol[i];
                    var kok = new GameObject("IzFeneri").transform;
                    kok.SetParent(transform, false);
                    kok.position = new Vector3(p.x, 0f, p.y);
                    var renk = _fenerler.Count % 2 == 0 ? Ayarlar.Nitro : Ayarlar.Altin;
                    var mat = Bicim.Toon(_v, renk);
                    mat.SetFloat("_KonturKalinlik", 0.0010f);
                    Bicim.Nesne("Halka", kok, _halkaMesh, mat);
                    Bicim.Golge(_v, kok, 0.16f, 0.16f);
                    var kr = Bicim.Nesne("Elmas", kok, _elmasMesh, mat).transform;
                    kr.localPosition = new Vector3(0f, 0.085f, 0f);
                    _fenerler.Add(new Fener { Kok = kok, Kristal = kr, Mat = mat, Mesafe = _k.Boy });

                    _hatNokta.Add(new Vector3(p.x, 0.015f, p.y));
                    if (_hat != null && _hatNokta.Count >= 2)
                    {
                        _hat.positionCount = _hatNokta.Count;
                        _hat.SetPositions(_hatNokta.ToArray());
                    }
                }
            }
            if (_hatMat != null)
            {
                _hatMat.SetTextureOffset("_BaseMap", new Vector2(-Time.time * 1.4f, 0f));
                Color hc = don ? Ayarlar.Altin : Ayarlar.Nitro;
                hc.a = _alfa * 0.80f;
                _hatMat.SetColor("_Renk", hc);
            }
            float dalgaPos = don ? Mathf.Repeat(Time.time * 3.5f, Mathf.Max(1f, _k.Boy)) : -10f;
            for (int i = 0; i < _fenerler.Count; i++)
            {
                var f = _fenerler[i];
                f.Yas += dt;
                float u = Mathf.Clamp01(f.Yas / 0.4f);
                float yay = u >= 1f ? 1f : 1f - Mathf.Pow(2f, -8f * u) * Mathf.Cos(u * Mathf.PI * 2.5f);
                f.Kok.localScale = Vector3.one * Mathf.Max(0.001f, yay * _alfa);
                f.Kristal.localPosition = new Vector3(0f, 0.085f + Mathf.Sin(Time.time * 4f + i * 0.7f) * 0.018f, 0f);
                f.Kristal.Rotate(Vector3.up, 115f * dt, Space.World);
                float dalga = don ? Mathf.Clamp01(1f - Mathf.Abs(f.Mesafe - dalgaPos) / 0.9f) : 0f;
                f.Mat.SetFloat("_Parlama", 0.15f + dalga * 0.55f);
                f.Mat.SetFloat("_Cozulme", 1f - _alfa);
            }
        }
    }
}
