using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Zeminde sırayla yanan küçük sinyal lambaları. İki işi vardır: kuleye bağlanırken robottan kuleye bir kez akan hat
    /// (Hat) ve hedefe giden, robotun önünden başlayıp yavaş yavaş açılan yol (Rehber). Noktalar hedeften geriye sayılarak
    /// dizilir, robot ilerlerken yerlerinden oynamaz. Önü kapalı nokta yanmaz. Tek ağ, tek malzeme, tek çizim.
    /// </summary>
    public sealed class YolIsiklari : MonoBehaviour
    {
        const int EnCok = 36;
        const float Aralik = 0.26f, CizgiEn = 0.034f, CizgiBoy = 0.085f, LambaYari = 0.017f;

        public static readonly Color KuleRengi = new Color(1f, 0.58f, 0.20f), KapiRengi = new Color(0.30f, 0.72f, 1f), BaglantiRengi = new Color(0.34f, 0.90f, 0.96f);

        /// <summary>Nokta robotun kamerasından görülebilir mi. Boşsa yalnız derinlik testi gizler (simülasyon evi).</summary>
        public System.Func<Vector2, bool> Gorunur;

        readonly Vector2[] _yer = new Vector2[EnCok], _yon = new Vector2[EnCok], _eskiYer = new Vector2[EnCok];
        readonly float[] _yolda = new float[EnCok], _yanma = new float[EnCok], _eskiYanma = new float[EnCok], _acik = new float[EnCok], _eskiAcik = new float[EnCok];
        readonly bool[] _goz = new bool[EnCok];
        readonly Vector3[] _kose = new Vector3[EnCok * 8];
        readonly Color32[] _renk = new Color32[EnCok * 8];
        int _n, _sira;
        float _t, _boy, _guc, _hedefGuc;
        bool _hat;
        Mesh _ag;
        Material _mat;
        MeshRenderer _cizer;

        public bool Acik => _hedefGuc > 0f || _guc > 0.01f;
        /// <summary>Hat kuleye ulaştı mı (bağlanma anının ikinci yarısı bununla başlar).</summary>
        public bool HatUlasti => !_hat || _t * HatHizi >= _boy;
        public const float HatHizi = 3.4f;

        public static YolIsiklari Yap(Transform ebeveyn, string ad)
        {
            var go = new GameObject(ad);
            go.transform.SetParent(ebeveyn, false);
            var y = go.AddComponent<YolIsiklari>();
            y._ag = new Mesh { name = ad };
            y._ag.MarkDynamic();
            var uv = new Vector2[EnCok * 8];
            var uc = new int[EnCok * 12];
            for (int i = 0; i < EnCok * 2; i++)
            {
                uv[i * 4] = new Vector2(0, 0); uv[i * 4 + 1] = new Vector2(1, 0); uv[i * 4 + 2] = new Vector2(1, 1); uv[i * 4 + 3] = new Vector2(0, 1);
                int b = i * 4, u = i * 6;
                uc[u] = b; uc[u + 1] = b + 2; uc[u + 2] = b + 1; uc[u + 3] = b; uc[u + 4] = b + 3; uc[u + 5] = b + 2;
            }
            y._ag.vertices = y._kose;
            y._ag.uv = uv;
            y._ag.colors32 = y._renk;
            y._ag.triangles = uc;
            y._ag.bounds = new Bounds(Vector3.zero, Vector3.one * 200f);
            go.AddComponent<MeshFilter>().sharedMesh = y._ag;
            y._cizer = go.AddComponent<MeshRenderer>();
            y._cizer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            y._cizer.receiveShadows = false;
            y._mat = new Material(StillhouseGorsel.V.tilsimEfekt) { renderQueue = 3011 };
            y._mat.SetFloat("_Mod", 1f);
            y._mat.SetFloat("_Gorunur", 1f);
            y._mat.SetTexture("_BaseMap", StillhouseGorsel.Yuvarlak);
            y._cizer.sharedMaterial = y._mat;
            y._cizer.enabled = false;
            return y;
        }

        /// <summary>Hedefe giden yol. Aynı hedef için sık çağrılabilir: yanan noktalar yerinde kalır, yenileri belirerek eklenir.</summary>
        public void Rehber(List<Vector2> yol, Color renk, bool yeniHedef)
        {
            if (yeniHedef || _hat || _hedefGuc <= 0f) { _t = 0f; System.Array.Clear(_acik, 0, EnCok); System.Array.Clear(_yanma, 0, EnCok); if (_guc < 0.05f) _n = 0; }
            _hat = false;
            Diz(yol, renk);
        }

        /// <summary>Robottan kuleye bir kez akan hat.</summary>
        public void Hat(List<Vector2> yol, Color renk)
        {
            _hat = true;
            _t = 0f;
            _n = 0;
            _guc = 1f;
            Diz(yol, renk);
        }

        public void Kapat() => _hedefGuc = 0f;

        void Diz(List<Vector2> yol, Color renk)
        {
            _hedefGuc = 1f;
            _mat.SetVector("_Renk", renk.linear * 1.35f);
            int eski = _n;
            System.Array.Copy(_yer, _eskiYer, eski);
            System.Array.Copy(_yanma, _eskiYanma, eski);
            System.Array.Copy(_acik, _eskiAcik, eski);
            float boy = 0f;
            for (int i = 1; i < yol.Count; i++) boy += Vector2.Distance(yol[i - 1], yol[i]);
            _boy = boy;
            // Hedeften geriye doğru eşit aralıkla, en çok EnCok nokta (robota yakın olanlar kalır)
            int toplam = Mathf.Max(0, Mathf.FloorToInt((boy - 0.45f) / Aralik) + 1);
            int atla = Mathf.Max(0, toplam - EnCok);
            _n = 0;
            float hedeften = 0.18f + atla * Aralik, geri = 0f;
            for (int i = yol.Count - 1; i > 0 && _n < EnCok; i--)
            {
                Vector2 a = yol[i], b = yol[i - 1];
                float uz = Vector2.Distance(a, b);
                if (uz < 1e-4f) continue;
                while (hedeften <= geri + uz && _n < EnCok && _n < toplam - atla)
                {
                    _yer[_n] = Vector2.Lerp(a, b, (hedeften - geri) / uz);
                    _yon[_n] = (a - b) / uz;
                    _yolda[_n] = boy - hedeften;
                    _n++;
                    hedeften += Aralik;
                }
                geri += uz;
            }
            for (int i = 0; i < _n; i++)
            {
                _yanma[i] = _acik[i] = 0f;
                _goz[i] = Gorunur == null || Gorunur(_yer[i]);
                for (int j = 0; j < eski; j++)
                    if ((_eskiYer[j] - _yer[i]).sqrMagnitude < 0.0225f) { _yanma[i] = _eskiYanma[j]; _acik[i] = _eskiAcik[j]; break; }
            }
        }

        void LateUpdate()
        {
            var kam = Camera.main;
            float dt = Time.deltaTime;
            _t += dt;
            _guc = Mathf.MoveTowards(_guc, _hedefGuc, dt / 0.45f);
            if (_hat && _t > _boy / HatHizi + 1.5f) _hedefGuc = 0f;
            bool ciz = kam != null && _n > 0 && _guc > 0.004f;
            if (_cizer.enabled != ciz) _cizer.enabled = ciz;
            if (!ciz) return;
            var kt = kam.transform;
            Vector3 sag = kt.right, yukari = kt.up, kp = kt.position;
            var robot = new Vector2(kp.x, kp.z);
            // Görünürlük sırayla yoklanır: karede en çok 5 nokta
            if (Gorunur != null)
                for (int k = 0; k < 5; k++) { _sira = (_sira + 1) % _n; _goz[_sira] = Gorunur(_yer[_sira]); }
            float dalgaBoyu = _boy + 1.4f;
            float dalga = Mathf.Repeat(_t * 1.75f, dalgaBoyu) - 0.3f;
            for (int i = 0; i < EnCok; i++)
            {
                float a = 0f;
                if (i < _n)
                {
                    float uzak = Vector2.Distance(_yer[i], robot);
                    if (_hat)
                    {
                        float once = _t * HatHizi - _yolda[i];
                        // Yanar, kısa parlar, sonra robottan kuleye doğru söner
                        a = Mathf.Clamp01(once / 0.22f) * (0.55f + 0.75f * Mathf.Exp(-Mathf.Max(0f, once) * 3.2f));
                        a *= 1f - Mathf.Clamp01((_t - _boy / HatHizi - 0.55f - _yolda[i] * 0.10f) / 0.5f);
                    }
                    else
                    {
                        // Yol robottan hedefe doğru 1,6 m/sn ile açılır, üstünden hedefe akan bir dalga geçer
                        float acilma = Mathf.Clamp01((_t * 1.6f - _yolda[i] + 0.35f) / 0.3f);
                        _acik[i] = Mathf.Max(_acik[i], acilma);
                        float d = (_yolda[i] - dalga) / 0.34f;
                        a = _acik[i] * (0.30f + 0.80f * Mathf.Exp(-d * d));
                    }
                    a *= Mathf.InverseLerp(0.26f, 0.52f, uzak) * Mathf.InverseLerp(4.6f, 3.2f, uzak);
                    _yanma[i] = Mathf.MoveTowards(_yanma[i], _goz[i] ? 1f : 0f, dt / 0.25f);
                    a *= _yanma[i] * _guc;
                }
                Noktaciz(i, a, sag, yukari);
            }
            _ag.vertices = _kose;
            _ag.colors32 = _renk;
        }

        void Noktaciz(int i, float a, Vector3 sag, Vector3 yukari)
        {
            int b = i * 8;
            if (a < 0.01f)
            {
                for (int k = 0; k < 8; k++) { _kose[b + k] = Vector3.zero; _renk[b + k] = default; }
                return;
            }
            var m = new Vector3(_yer[i].x, 0.012f, _yer[i].y);
            var ileri = new Vector3(_yon[i].x, 0f, _yon[i].y);
            var yan = new Vector3(ileri.z, 0f, -ileri.x);
            // Yerdeki uzun yumuşak ışık: kuleye doğru uzanır
            Vector3 bo = ileri * (CizgiBoy * 1.5f), en = yan * (CizgiEn * 1.9f);
            _kose[b] = m - en - bo; _kose[b + 1] = m + en - bo; _kose[b + 2] = m + en + bo; _kose[b + 3] = m - en + bo;
            // Üstünde küçük parlak lamba: alçak kameradan uzakta da seçilir
            var l = m + Vector3.up * 0.016f;
            Vector3 s = sag * (LambaYari * 1.8f), y = yukari * (LambaYari * 1.8f);
            _kose[b + 4] = l - s - y; _kose[b + 5] = l + s - y; _kose[b + 6] = l + s + y; _kose[b + 7] = l - s + y;
            var yer = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a * 0.50f) * 255f));
            var lamba = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            for (int k = 0; k < 4; k++) { _renk[b + k] = yer; _renk[b + 4 + k] = lamba; }
        }

        void OnDestroy()
        {
            if (_ag != null) Destroy(_ag);
            if (_mat != null) Destroy(_mat);
        }
    }
}
