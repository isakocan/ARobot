using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Safari'de atılan voleybol topu. Gerçek yay çizer (yerçekimi), hedef kıpırdarsa yolunu ona göre düzeltir,
    /// çarpınca geri seker, yerde zıplayıp yuvarlanır ve küçülüp kaybolur. Kurala karışmaz: çarpınca haber verir, ödülü YakalaOyunu verir.
    /// </summary>
    public sealed class Top : MonoBehaviour
    {
        public const float Yaricap = 0.05f;
        const float Yercekimi = 6.5f, YerdeOmur = 1.25f, Kucul = 0.22f, CarpmaPayi = 0.12f;
        static Texture2D _doku;

        Transform _govde, _golge;
        TrailRenderer _iz;
        Vector3 _yer, _hiz, _nokta;
        AvGorsel _hedef;
        float _sure, _yas, _serbestYas, _ezil, _ezilHiz;
        bool _ucus = true, _vurdu, _mukemmel, _yuvarlaniyor;

        /// <summary>Bir yaratığa değdi (mükemmel anda mı atıldı).</summary>
        public Action<AvGorsel, bool> Carpti;
        /// <summary>Yere vurdu (yer, vuruş gücü 0..1).</summary>
        public Action<Vector3, float> Sekti;

        /// <param name="hedef">null ise top yalnız <paramref name="nokta"/>ya gider</param>
        public static Top At(Varliklar v, Vector3 bas, AvGorsel hedef, Vector3 nokta, float sure, bool mukemmel)
        {
            var t = new GameObject("Top").AddComponent<Top>();
            t._yer = bas; t._hedef = hedef; t._nokta = nokta; t._sure = Mathf.Max(0.12f, sure); t._mukemmel = mukemmel;
            t._govde = Gorsel(v, t.transform, Vector3.zero, Yaricap * 2f);
            t._golge = Bicim.Golge(v, t.transform, Yaricap * 2.4f, Yaricap * 2.4f);
            var izMat = new Material(v.parcacik) { renderQueue = 3005 };
            izMat.SetColor("_Renk", mukemmel ? Ayarlar.Altin : Color.white);
            t._iz = t._govde.gameObject.AddComponent<TrailRenderer>();
            t._iz.sharedMaterial = izMat;
            t._iz.time = 0.17f; t._iz.minVertexDistance = 0.012f; t._iz.startWidth = Yaricap * 1.3f; t._iz.endWidth = 0f;
            t._iz.startColor = new Color(1f, 1f, 1f, 0.55f); t._iz.endColor = new Color(1f, 1f, 1f, 0f);
            t._iz.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            t.Yerlestir(0f);
            t._iz.Clear();
            return t;
        }

        /// <summary>Voleybol topunun görüntüsü (atılan top ve arabanın üstünde bekleyen top aynı).</summary>
        public static Transform Gorsel(Varliklar v, Transform ust, Vector3 yer, float cap)
        {
            var g = PistAgi.Parca(ust, PrimitiveType.Sphere, v, Color.white, Doku(), yer, Vector3.one * cap);
            g.name = "Voleybol";
            g.GetComponent<Renderer>().sharedMaterial.SetFloat("_KonturKalinlik", 0.0010f);
            return g.transform;
        }

        /// <summary>false dönünce iş bitti, nesne silinebilir.</summary>
        public bool Guncelle(List<AvGorsel> avlar, float dt)
        {
            if (dt <= 0f) return true;
            dt = Mathf.Min(dt, 0.05f);
            _yas += dt;
            if (_ucus)
            {
                if (_hedef != null) { if (_hedef.Av.Durum == AvDurumu.Var) _nokta = _hedef.Merkez; else _hedef = null; }
                float kalan = _sure - _yas;
                if (kalan > 0.001f)
                {
                    _hiz = (_nokta - _yer) / (kalan + dt) + Vector3.up * (0.5f * Yercekimi * (kalan + dt));
                    _yer += _hiz * dt + Vector3.down * (0.5f * Yercekimi * dt * dt);
                    _hiz.y -= Yercekimi * dt;
                }
                else
                {
                    _yer = _nokta; _ucus = false;
                    if (_hedef != null) Vur(_hedef);
                }
            }
            else
            {
                _serbestYas += dt;
                if (!_yuvarlaniyor) _hiz.y -= Yercekimi * dt;
                _yer += _hiz * dt;
                if (_yer.y < Yaricap)
                {
                    _yer.y = Yaricap;
                    float guc = -_hiz.y;
                    if (guc > 0.45f)
                    {
                        _hiz = new Vector3(_hiz.x * 0.78f, guc * 0.60f, _hiz.z * 0.78f);
                        _ezilHiz = -Mathf.Min(9f, guc * 5f);
                        Sekti?.Invoke(_yer, Mathf.Clamp01(guc / 2.4f));
                    }
                    else { _hiz.y = 0f; _yuvarlaniyor = true; }
                }
                if (_yuvarlaniyor) _hiz *= Mathf.Exp(-1.8f * dt);
            }
            // Boşa atılan ya da ıskalayan top yolda başka yaratığa değerse o da sayılır
            if (!_vurdu && _hedef == null)
                foreach (var g in avlar)
                    if (g.Av.Durum == AvDurumu.Var && g.Av.Kacis <= 0f && (g.Merkez - _yer).sqrMagnitude < CarpmaPayi * CarpmaPayi) { _ucus = false; Vur(g); break; }

            _ezilHiz += (-_ezil * 420f - _ezilHiz * 18f) * dt; _ezil = Mathf.Clamp(_ezil + _ezilHiz * dt, -0.30f, 0.22f);
            Yerlestir(dt);
            return _serbestYas < YerdeOmur;
        }

        void Vur(AvGorsel g)
        {
            _vurdu = true; _hedef = null;
            var yatay = new Vector3(_hiz.x, 0f, _hiz.z); yatay = yatay.sqrMagnitude > 1e-4f ? yatay.normalized : Vector3.forward;
            var yana = Vector3.Cross(Vector3.up, yatay) * UnityEngine.Random.Range(-0.35f, 0.35f);
            _hiz = -yatay * 0.55f + yana + Vector3.up * 1.35f;       // yaratıktan oyuncuya doğru geri seker
            _ezilHiz = -8f;
            Carpti?.Invoke(g, _mukemmel);
        }

        void Yerlestir(float dt)
        {
            // Elden küçük çıkar, yolun başında gerçek boyuna gelir (kameraya yakınken ekranı kapatmaz)
            float boy = Mathf.Lerp(0.42f, 1f, Mathf.Clamp01(_yas / (_sure * 0.45f))) * Mathf.Clamp01((YerdeOmur - _serbestYas) / Kucul);
            transform.position = new Vector3(_yer.x, 0f, _yer.z);
            _govde.localPosition = new Vector3(0f, _yer.y, 0f);
            float yan = 1f / Mathf.Sqrt(1f + _ezil);
            _govde.localScale = new Vector3(yan, 1f + _ezil, yan) * (Yaricap * 2f * Mathf.Max(0.001f, boy));
            var yatay = new Vector3(_hiz.x, 0f, _hiz.z); float v = yatay.magnitude;
            if (v > 0.01f && dt > 0f)
            {
                float derece = _yuvarlaniyor || _vurdu ? v / Yaricap * Mathf.Rad2Deg : 640f;      // yerde kaymadan yuvarlanır, havada kendi etrafında döner
                _govde.rotation = Quaternion.AngleAxis(derece * dt, Vector3.Cross(Vector3.up, yatay / v)) * _govde.rotation;
            }
            float yakin = Mathf.Clamp01(1f - _yer.y * 1.1f);
            _golge.localScale = new Vector3(1f, 0f, 1f) * (Yaricap * 2.4f * boy * Mathf.Lerp(0.55f, 1f, yakin)) + Vector3.up;
            _iz.emitting = _ucus || !_yuvarlaniyor;
        }

        void OnDestroy()
        {
            if (_iz != null) Destroy(_iz.sharedMaterial);
            if (_govde != null) Destroy(_govde.GetComponent<Renderer>().sharedMaterial);
            if (_golge != null) Destroy(_golge.GetComponent<Renderer>().sharedMaterial);
        }

        /// <summary>Altı yüzde üçer şerit, komşu yüzlerde şerit yönü değişir: voleybol topunun bilinen dikişi.</summary>
        static Texture2D Doku()
        {
            if (_doku != null) return _doku;
            const int en = 512, boy = 256;
            Color beyaz = Ayarlar.Renk(0xFBF7EC), sari = Ayarlar.Renk(0xFFC61A), mavi = Ayarlar.Renk(0x2C5BE0), dikis = Ayarlar.Renk(0x24304F);
            var c = new Color[en * boy];
            for (int y = 0; y < boy; y++)
                for (int x = 0; x < en; x++)
                {
                    float bo = (x + 0.5f) / en * Mathf.PI * 2f, e = ((y + 0.5f) / boy - 0.5f) * Mathf.PI;
                    var d = new Vector3(Mathf.Cos(e) * Mathf.Cos(bo), Mathf.Sin(e), Mathf.Cos(e) * Mathf.Sin(bo));
                    float ax = Mathf.Abs(d.x), ay = Mathf.Abs(d.y), az = Mathf.Abs(d.z), a, b; Color yan1, yan2;
                    if (ax >= ay && ax >= az) { a = d.y / ax; b = d.z / ax; yan1 = yan2 = sari; }
                    else if (ay >= az) { a = d.z / ay; b = d.x / ay; yan1 = yan2 = mavi; }
                    else { a = d.x / az; b = d.y / az; yan1 = sari; yan2 = mavi; }
                    // küre üstünde eşit genişlik: teğet yerine açı
                    a = Mathf.Atan(a) * 4f / Mathf.PI; b = Mathf.Atan(b) * 4f / Mathf.PI;
                    var renk = a < -0.333f ? yan1 : a > 0.333f ? yan2 : beyaz;
                    float cizgi = Mathf.Min(Mathf.Abs(Mathf.Abs(a) - 0.333f), 1f - Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)));
                    c[y * en + x] = Color.Lerp(dikis, renk, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.022f, 0.050f, cizgi)));
                }
            _doku = new Texture2D(en, boy, TextureFormat.RGBA32, true) { wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp, name = "Voleybol" };
            _doku.SetPixels(c); _doku.Apply(true, true);
            return _doku;
        }
    }
}
