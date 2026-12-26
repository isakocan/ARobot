using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    public enum SahneModu { Yaris, Kesif, Yakala }

    /// <summary>
    /// Gerçek ArUco işaret levhalarını ve ayaklarını önden, yandan ve arkadan tamamen örten
    /// tam hacimli 360° 3B AR yapıları.
    /// Robot işareti ham videodan okuduğu için bu katman konumu hiç bozmaz.
    /// - Yaris: çift ID'lerde 360° stadyum seyirci köşkü, tek ID'lerde 8 yüzlü çift halkalı aero-pilon kulesi
    /// - Kesif: her işarette seyirci köşkü, işaret bulununca seyirciler sevinir
    /// - Yakala (Safari): çift yüzlü dönen girdap portallı 3B kristal anıt
    /// </summary>
    public sealed class IsaretSahnesi : MonoBehaviour
    {
        static readonly string[] Seyirciler = { "Panda", "Cactus", "Penguin", "Mushroom", "Crab", "Alien", "Pig", "Chicken" };

        sealed class Yapi
        {
            public int Id;
            public SahneModu Mod;
            public Transform Kok, Doner, Halka, Halka2, Girdap, GirdapArka, HalkaArka, Sutun;
            public Transform[] Flama;
            public YaratikModeli[] Seyirci;
            public Vector3[] SeyirciYer;
            public Material VurguMat, SutunMat, IsinMat;
            public LineRenderer SarjIsin;
            public int SonSarjTur = -1;
            public float Yas, Cosku, IsinSure, YakinVar = 1f;
            public Vector2 Yer;
            public float NormalAci;
            public bool CoskuVerdin;
            // piste sığma: yapının küçültülmesi, işarete göre kayması, terasların açık olması
            public float Sigar = 1f; public Vector2 Kayma; public bool Dar;
            public Pist SigPist; public Vector2 SigYer = new Vector2(999f, 999f); public float SigAci;
            public readonly List<GameObject> Teras = new List<GameObject>();
        }

        Varliklar _v;
        readonly Dictionary<int, Yapi> _yapilar = new Dictionary<int, Yapi>();
        SahneModu _mod = SahneModu.Yaris;
        static Texture2D _damaDoku, _girdapDoku, _panoYaris, _panoYakala, _sutunDoku;
        static Mesh _kristalMesh, _kaideMesh, _isikSutunMesh, _halkaBuyuk, _halkaKucuk, _girdapDisk;
        static Mesh _kule8Mesh, _kemerRingMesh;

        public static IsaretSahnesi Kur(Varliklar v)
        {
            var s = new GameObject("IsaretSahnesi").AddComponent<IsaretSahnesi>();
            s._v = v;
            AgVeDokuHazirla();
            return s;
        }

        static void AgVeDokuHazirla()
        {
            if (_kristalMesh == null)
            {
                _kristalMesh = Bicim.Dondur(new[]
                {
                    new Vector2(0.001f, -0.058f),
                    new Vector2(0.036f, -0.008f),
                    new Vector2(0.036f, 0.008f),
                    new Vector2(0.001f, 0.058f),
                }, 6);
            }
            if (_kaideMesh == null)
            {
                _kaideMesh = Bicim.Dondur(new[]
                {
                    new Vector2(0.225f, 0f),
                    new Vector2(0.225f, 0.018f),
                    new Vector2(0.205f, 0.044f),
                    new Vector2(0.0f, 0.044f),
                }, 12);
            }
            if (_kule8Mesh == null)
            {
                _kule8Mesh = Bicim.Dondur(new[]
                {
                    new Vector2(0.225f, 0f),
                    new Vector2(0.225f, 0.035f),
                    new Vector2(0.205f, 0.055f),
                    new Vector2(0.195f, 0.365f),
                    new Vector2(0.215f, 0.390f),
                    new Vector2(0.001f, 0.400f),
                }, 8);
            }
            if (_kemerRingMesh == null)
            {
                _kemerRingMesh = Bicim.Dondur(new[]
                {
                    new Vector2(0.200f, -0.012f),
                    new Vector2(0.218f, -0.012f),
                    new Vector2(0.218f, 0.012f),
                    new Vector2(0.200f, 0.012f),
                }, 16);
            }
            if (_isikSutunMesh == null)
            {
                _isikSutunMesh = Bicim.Dondur(new[]
                {
                    new Vector2(0.095f, 0.04f),
                    new Vector2(0.165f, 0.85f),
                }, 16);
            }
            if (_halkaBuyuk == null)
                _halkaBuyuk = Bicim.Dondur(new[] { new Vector2(0.118f, -0.014f), new Vector2(0.146f, -0.014f), new Vector2(0.146f, 0.014f), new Vector2(0.118f, 0.014f) }, 24);
            if (_halkaKucuk == null)
                _halkaKucuk = Bicim.Dondur(new[] { new Vector2(0.070f, -0.010f), new Vector2(0.088f, -0.010f), new Vector2(0.088f, 0.010f), new Vector2(0.070f, 0.010f) }, 20);
            if (_girdapDisk == null)
            {
                _girdapDisk = new Mesh
                {
                    vertices = new[] { new Vector3(-0.12f, -0.12f), new Vector3(0.12f, -0.12f), new Vector3(-0.12f, 0.12f), new Vector3(0.12f, 0.12f) },
                    uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                    triangles = new[] { 0, 2, 1, 1, 2, 3 },
                    colors = new[] { Color.white, Color.white, Color.white, Color.white },
                };
            }
            if (_damaDoku == null) _damaDoku = Dama();
            if (_girdapDoku == null) _girdapDoku = GirdapDokusu();
            if (_sutunDoku == null) _sutunDoku = SutunDokusu();
            if (_panoYaris == null) _panoYaris = PanoDokusu(0);
            if (_panoYakala == null) _panoYakala = PanoDokusu(2);
        }

        public void ModAyarla(SahneModu yeni)
        {
            if (_mod == yeni) return;
            _mod = yeni;
            Temizle();
        }

        public void Temizle()
        {
            foreach (var kv in _yapilar) if (kv.Value.Kok != null) Destroy(kv.Value.Kok.gameObject);
            _yapilar.Clear();
        }

        public void Guncelle(List<IsaretYeri> isaretler, Vector3 kameraYer, Vector3 arabaYer, Pist pist, int tur, bool birinci, Efekt efekt, System.Action<int, Vector3> kuleSarj, float dt)
        {
            if (isaretler == null) return;
            for (int i = 0; i < isaretler.Count; i++)
            {
                var isr = isaretler[i];
                if (!_yapilar.TryGetValue(isr.id, out var y) || y.Mod != _mod)
                {
                    if (y != null && y.Kok != null) Destroy(y.Kok.gameObject);
                    y = Olustur(isr);
                    _yapilar[isr.id] = y;
                }
                y.Yer = new Vector2(isr.x, isr.z);
                y.NormalAci = isr.aci;
                if (y.SigPist != pist || (y.SigYer - y.Yer).sqrMagnitude > 0.0004f || Mathf.Abs(Mathf.DeltaAngle(y.SigAci * Mathf.Rad2Deg, isr.aci * Mathf.Rad2Deg)) > 6f) Sigdir(y, pist);
                var hedefPos = new Vector3(isr.x + y.Kayma.x, 0f, isr.z + y.Kayma.y);
                var hedefRot = Quaternion.Euler(0f, isr.aci * Mathf.Rad2Deg, 0f);
                float k = 1f - Mathf.Exp(-dt * 6f);
                if (y.Yas < 0.01f) y.Kok.SetPositionAndRotation(hedefPos, hedefRot);
                else y.Kok.SetPositionAndRotation(Vector3.Lerp(y.Kok.position, hedefPos, k), Quaternion.Slerp(y.Kok.rotation, hedefRot, k));

                // Yaylanarak yerden yükselme
                y.Yas += dt;
                float u = Mathf.Clamp01(y.Yas / 0.55f);
                float olcek = u >= 1f ? 1f : 1f - Mathf.Pow(2f, -8f * u) * Mathf.Cos(u * Mathf.PI * 2.5f);
                float goz = Vector2.Distance(new Vector2(kameraYer.x, kameraYer.z), new Vector2(y.Kok.position.x, y.Kok.position.z));
                y.YakinVar = Mathf.MoveTowards(y.YakinVar, goz < (y.YakinVar > 0.3f ? 0.30f : 0.38f) ? 0f : Mathf.Min(y.Sigar, Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(0.6f, 1.4f, goz))), dt * 4f);      // yaklaştıkça küçülür ama işareti örtmeyi sürdürür, yalnız dibine girince kaybolur
                y.Kok.localScale = Vector3.one * Mathf.Max(0.001f, olcek * y.YakinVar);

                // Yakından geçince tepki: Seyirci Köşkü konfeti + tezahürat, Şarj Kulesi elektrik arkı + Nitro!
                float mesafe = Vector2.Distance(new Vector2(arabaYer.x, arabaYer.z), y.Yer);
                if (_mod != SahneModu.Yaris) mesafe = Vector2.Distance(new Vector2(kameraYer.x, kameraYer.z), y.Yer);
                bool yakin = mesafe < Ayarlar.KuleSarjMenzil;
                if (yakin && !y.CoskuVerdin)
                {
                    y.CoskuVerdin = true;
                    y.Cosku = 1f;
                    if (_mod != SahneModu.Yakala && efekt != null)
                    {
                        if (y.Seyirci != null)
                        {
                            efekt.Parca.KonfetiSac(hedefPos + Vector3.up * 0.42f, 18);
                            efekt.Ses.Cal3B("seyirci_cosku", hedefPos + Vector3.up * 0.35f, 0.44f, 1f, 0.06f);
                        }
                        else
                        {
                            efekt.Parca.Sac(Parcaciklar.YildizBicim, 10, hedefPos + Vector3.up * 0.46f, Vector3.up * 0.50f, 0.42f, Ayarlar.Nitro, 0.028f, 0.55f, 0.9f);
                        }
                    }
                }
                else if (mesafe > 1.85f) y.CoskuVerdin = false;
                y.Cosku = Mathf.MoveTowards(y.Cosku, 0f, dt * 0.85f);

                // Şarj Kulesi (tek ID'li yarış kulesi): her turda bir kez yakından geçince +%20 Nitro ve +1 Altın!
                bool sarjHazir = _mod == SahneModu.Yaris && y.SarjIsin != null && tur > 0 && y.SonSarjTur < tur;
                if (sarjHazir && kuleSarj != null && yakin)
                {
                    y.SonSarjTur = tur;
                    y.Cosku = 1f;
                    y.IsinSure = 0.48f;
                    kuleSarj(y.Id, hedefPos + Vector3.up * 0.48f);
                }
                if (y.SarjIsin != null)
                {
                    bool isinAcik = y.IsinSure > 0f;
                    y.SarjIsin.enabled = isinAcik;
                    if (isinAcik)
                    {
                        y.IsinSure -= dt;
                        Vector3 bas = y.Kok.position + Vector3.up * 0.49f;
                        Vector3 bit = arabaYer + Vector3.up * 0.06f;
                        for (int p = 0; p < 10; p++)
                        {
                            float t = p / 9f;
                            Vector3 pt = Vector3.Lerp(bas, bit, t);
                            if (p > 0 && p < 9) pt += Random.insideUnitSphere * (0.045f * Mathf.Sin(t * Mathf.PI));
                            y.SarjIsin.SetPosition(p, pt);
                        }
                        Color ic = Color.Lerp(Ayarlar.Nitro, Ayarlar.Altin, Mathf.PingPong(Time.time * 12f, 1f));
                        ic.a = Mathf.Clamp01(y.IsinSure / 0.18f);
                        y.IsinMat.SetColor("_Renk", ic);
                    }
                }

                if (y.Doner != null)
                {
                    float hizD = sarjHazir ? 130f : 65f;
                    y.Doner.Rotate(Vector3.up, (hizD + y.Cosku * 200f) * dt, Space.World);
                    float yBaz = _mod == SahneModu.Yakala ? 0.46f : 0.49f;
                    y.Doner.localPosition = new Vector3(0f, yBaz + Mathf.Sin(Time.time * 3.8f + y.Id) * 0.022f, 0f);
                }
                if (y.Halka != null)
                {
                    float hiz = _mod == SahneModu.Yakala ? 75f : sarjHazir ? 145f : 80f;
                    float nb = 1f + 0.08f * Mathf.Sin(Time.time * 4.5f + y.Id) + y.Cosku * 0.18f;
                    y.Halka.localRotation = Quaternion.Euler(0f, 0f, Time.time * hiz + y.Id * 45f);
                    y.Halka.localScale = Vector3.one * nb;
                    if (y.HalkaArka != null)
                    {
                        y.HalkaArka.localRotation = Quaternion.Euler(0f, 180f, Time.time * hiz + y.Id * 45f);
                        y.HalkaArka.localScale = Vector3.one * nb;
                    }
                }
                if (y.Halka2 != null)
                {
                    y.Halka2.localRotation = Quaternion.Euler(Time.time * 48f, -Time.time * 130f, y.Id * 30f);
                }
                if (y.Girdap != null)
                {
                    y.Girdap.localRotation = Quaternion.Euler(0f, 0f, -Time.time * (110f + y.Cosku * 150f));
                    if (y.GirdapArka != null)
                        y.GirdapArka.localRotation = Quaternion.Euler(0f, 180f, -Time.time * (110f + y.Cosku * 150f));
                }
                if (y.VurguMat != null)
                    y.VurguMat.SetFloat("_Parlama", Mathf.Clamp01((sarjHazir ? 0.24f : 0.12f) + 0.10f * Mathf.Sin(Time.time * 3.8f + y.Id) + y.Cosku * 0.50f));
                if (y.SutunMat != null)
                {
                    Color baz = _mod == SahneModu.Yakala ? Ayarlar.Renk(0x7B5CFF) : _mod == SahneModu.Kesif ? Ayarlar.Nitro : (birinci || sarjHazir ? Ayarlar.Altin : Ayarlar.Nitro);
                    baz.a = (sarjHazir ? 0.20f : 0.13f) + 0.07f * Mathf.Sin(Time.time * 3.2f + y.Id) + y.Cosku * 0.20f;
                    y.SutunMat.SetColor("_Renk", baz);
                }

                if (y.Seyirci != null)
                {
                    for (int s = 0; s < y.Seyirci.Length; s++)
                    {
                        var m = y.Seyirci[s];
                        if (m == null) continue;
                        int modS = Mathf.FloorToInt(Time.time / 1.8f + s + y.Id) % 3;
                        m.Oynat(yakin || y.Cosku > 0.15f ? "Jump" : modS == 0 ? "Dance" : modS == 1 ? "Yes" : "Jump");
                        float zip = Mathf.Abs(Mathf.Sin(Time.time * (yakin ? 12f : 6.8f) + s * 1.9f + y.Id)) * (yakin ? 0.055f : 0.024f);
                        var baz = y.SeyirciYer[s];
                        m.transform.localPosition = new Vector3(baz.x, baz.y + zip, baz.z);
                    }
                }
                if (y.Flama != null)
                {
                    for (int f = 0; f < y.Flama.Length; f++)
                        if (y.Flama[f] != null)
                            y.Flama[f].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 8f + y.Id + f * 1.5f) * 20f);
                }
            }
        }

        /// <summary>
        /// Yapı gerçek işaretin üstüne kurulur ama yolun üstüne taşmaz (kullanıcı, 26 Ara: "seyirci tribünü piste girmiş gibi"): önce yoldan biraz uzağa
        /// kayar, sonra küçülür. Yine sığmazsa terasları kalkar, seyirciler çatıya çıkar. Kayma, işaret levhası içeride kalacak kadardır.
        /// </summary>
        static void Sigdir(Yapi y, Pist pist)
        {
            y.SigPist = pist; y.SigYer = y.Yer; y.SigAci = y.NormalAci;
            float olcek = 1f; Vector2 kayma = Vector2.zero; bool dar = false;
            if (pist != null)
            {
                const float pay = 0.03f, genis = 0.26f;
                float bos = pist.YolaUzak(y.Yer);
                if (bos < genis + pay)
                {
                    const float e = 0.03f;
                    var n = new Vector2(pist.YolaUzak(y.Yer + Vector2.right * e) - pist.YolaUzak(y.Yer - Vector2.right * e), pist.YolaUzak(y.Yer + Vector2.up * e) - pist.YolaUzak(y.Yer - Vector2.up * e));
                    n = n.sqrMagnitude > 1e-8f ? n.normalized : Vector2.zero;
                    float c = Mathf.Cos(y.NormalAci), s = Mathf.Sin(y.NormalAci);
                    Vector2 on = new Vector2(s, c), yan = new Vector2(c, -s);
                    float nx = Mathf.Abs(Vector2.Dot(n, yan)), nz = Mathf.Abs(Vector2.Dot(n, on));
                    float kay = Mathf.Min(genis + pay - bos, 1f / Mathf.Max(nx / 0.035f, nz / 0.07f, 0.01f));
                    kayma = n * kay; bos = pist.YolaUzak(y.Yer + kayma);
                    dar = bos - pay < genis * (y.Dar ? 0.82f : 0.75f);
                    olcek = Mathf.Clamp((bos - pay) / (dar ? nx * 0.22f + nz * 0.17f : genis), 0.6f, 1f);
                }
            }
            y.Sigar = olcek; y.Kayma = kayma;
            if (y.Dar == dar) return;
            y.Dar = dar;
            foreach (var t in y.Teras) t.SetActive(!dar);
            if (y.SeyirciYer == null) return;
            y.SeyirciYer = dar ? new[] { new Vector3(-0.13f, 0.405f, 0.05f), new Vector3(0.13f, 0.405f, 0.05f), new Vector3(0f, 0.405f, -0.06f) } : TerasYer();
        }

        static Vector3[] TerasYer() => new[] { new Vector3(-0.095f, 0.082f, 0.165f), new Vector3(0.095f, 0.082f, 0.165f), new Vector3(0f, 0.082f, -0.165f) };

        Yapi Olustur(IsaretYeri isr)
        {
            AgVeDokuHazirla();
            var kok = new GameObject($"Isaret_{isr.id}_{_mod}").transform;
            kok.SetParent(transform, false);
            var y = new Yapi { Id = isr.id, Mod = _mod, Kok = kok, Yer = new Vector2(isr.x, isr.z), NormalAci = isr.aci };

            // Geniş dairesel temas gölgesi (merkezli)
            Bicim.Golge(_v, kok, 0.56f, 0.56f).localPosition = new Vector3(0f, 0.004f, 0f);

            // Yarı saydam yükselen ışık sütunu (her açıdan okunan canlı AR işareti)
            var sutunMat = new Material(_v.parcacik) { renderQueue = 3002 };
            sutunMat.SetTexture("_BaseMap", _sutunDoku);
            sutunMat.SetColor("_Renk", new Color(Ayarlar.Nitro.r, Ayarlar.Nitro.g, Ayarlar.Nitro.b, 0.16f));
            y.SutunMat = sutunMat;
            var sutun = Bicim.Nesne("IsikSutunu", kok, _isikSutunMesh, sutunMat).transform;
            sutun.localPosition = Vector3.zero;
            y.Sutun = sutun;

            if (_mod == SahneModu.Yakala)
            {
                // 360° 3B Safari Kristal Anıt Portalı (ön + arka çift girdap, yan enerji kanatları)
                var kaideMat = Bicim.Toon(_v, Ayarlar.Kontur);
                kaideMat.SetFloat("_KonturKalinlik", 0.0014f);
                var kaide = Bicim.Nesne("Kaide", kok, _kaideMesh, kaideMat).transform;
                kaide.localScale = new Vector3(1.15f, 1f, 1.15f); y.Teras.Add(kaide.gameObject);

                var govde = PistAgi.Parca(kok, PrimitiveType.Cube, _v, Color.white, _panoYakala, new Vector3(0f, 0.195f, 0f), new Vector3(0.40f, 0.39f, 0.28f));
                govde.GetComponent<Renderer>().sharedMaterial.SetFloat("_KonturKalinlik", 0.0015f);

                var vurgu = Bicim.Toon(_v, Ayarlar.Nitro);
                vurgu.SetFloat("_KonturKalinlik", 0.0012f);
                y.VurguMat = vurgu;

                foreach (int yan in new[] { -1, 1 })
                    PistAgi.Parca(kok, PrimitiveType.Cube, _v, Ayarlar.Nitro, null, new Vector3(yan * 0.208f, 0.20f, 0f), new Vector3(0.028f, 0.26f, 0.12f)).GetComponent<Renderer>().sharedMaterial = vurgu;

                var girdapMat = new Material(_v.parcacik) { renderQueue = 3004 };
                girdapMat.SetTexture("_BaseMap", _girdapDoku);
                girdapMat.SetColor("_Renk", Color.white);

                // Ön portal
                var hOn = new GameObject("PortalHalkaOn").transform;
                hOn.SetParent(kok, false);
                hOn.localPosition = new Vector3(0f, 0.21f, 0.148f);
                Bicim.Nesne("DisHalka", hOn, _halkaBuyuk, vurgu).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                y.Halka = hOn;
                var gOn = Bicim.Nesne("GirdapOn", kok, _girdapDisk, girdapMat).transform;
                gOn.localPosition = new Vector3(0f, 0.21f, 0.144f);
                y.Girdap = gOn;

                // Arka portal (arkadan bakınca da canlı 3B geçit görünür)
                var hArka = new GameObject("PortalHalkaArka").transform;
                hArka.SetParent(kok, false);
                hArka.localPosition = new Vector3(0f, 0.21f, -0.148f);
                Bicim.Nesne("DisHalka", hArka, _halkaBuyuk, vurgu).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                y.HalkaArka = hArka;
                var gArka = Bicim.Nesne("GirdapArka", kok, _girdapDisk, girdapMat).transform;
                gArka.localPosition = new Vector3(0f, 0.21f, -0.144f);
                gArka.localRotation = Quaternion.Euler(0f, 180f, 0f);
                y.GirdapArka = gArka;

                var altinMat = Bicim.Toon(_v, Ayarlar.Altin);
                altinMat.SetFloat("_KonturKalinlik", 0.0010f);
                var don = new GameObject("PortalKristal").transform;
                don.SetParent(kok, false);
                don.localPosition = new Vector3(0f, 0.46f, 0f);
                Bicim.Nesne("Elmas", don, _kristalMesh, altinMat);
                y.Doner = don;
            }
            else if (_mod == SahneModu.Kesif || isr.id % 2 == 0)      // keşifte bulunan her işarete seyirci gelir
            {
                // 360° 3B Stadyum Seyirci Köşkü: ön + arka teras, 4 altın sütun, damalı çatı
                var kaideMat = Bicim.Toon(_v, Ayarlar.Kontur);
                kaideMat.SetFloat("_KonturKalinlik", 0.0014f);
                var kaide = Bicim.Nesne("Kaide", kok, _kaideMesh, kaideMat).transform;
                kaide.localScale = new Vector3(1.15f, 1f, 1.15f); y.Teras.Add(kaide.gameObject);

                var kosk = PistAgi.Parca(kok, PrimitiveType.Cube, _v, Color.white, _panoYaris, new Vector3(0f, 0.18f, 0f), new Vector3(0.40f, 0.36f, 0.28f));
                kosk.GetComponent<Renderer>().sharedMaterial.SetFloat("_KonturKalinlik", 0.0015f);
                PistAgi.Parca(kok, PrimitiveType.Cube, _v, Color.white, _damaDoku, new Vector3(0f, 0.375f, 0f), new Vector3(0.44f, 0.055f, 0.34f));

                // Ön ve arka basamak terasları
                y.Teras.Add(PistAgi.Parca(kok, PrimitiveType.Cube, _v, Ayarlar.KenarTasi, null, new Vector3(0f, 0.058f, 0.165f), new Vector3(0.36f, 0.042f, 0.10f)).gameObject);
                y.Teras.Add(PistAgi.Parca(kok, PrimitiveType.Cube, _v, Ayarlar.KenarTasi, null, new Vector3(0f, 0.058f, -0.165f), new Vector3(0.30f, 0.042f, 0.10f)).gameObject);

                var s1 = YaratikModeli.Kur(_v, Seyirciler[Mathf.Abs(isr.id * 2) % Seyirciler.Length], kok, 0.165f);
                var s2 = YaratikModeli.Kur(_v, Seyirciler[Mathf.Abs(isr.id * 2 + 1) % Seyirciler.Length], kok, 0.165f);
                var s3 = YaratikModeli.Kur(_v, Seyirciler[Mathf.Abs(isr.id * 2 + 2) % Seyirciler.Length], kok, 0.165f);
                y.SeyirciYer = TerasYer();
                s1.transform.localPosition = y.SeyirciYer[0];
                s2.transform.localPosition = y.SeyirciYer[1];
                s3.transform.localPosition = y.SeyirciYer[2];
                s3.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                y.Seyirci = new[] { s1, s2, s3 };

                var vurgu = Bicim.Toon(_v, Ayarlar.Altin);
                y.VurguMat = vurgu;
                var flamaList = new List<Transform>();
                foreach (int yan in new[] { -1, 1 })
                {
                    foreach (int onArka in new[] { -1, 1 })
                    {
                        var direk = PistAgi.Parca(kok, PrimitiveType.Cylinder, _v, Ayarlar.Altin, null, new Vector3(yan * 0.195f, 0.19f, onArka * 0.135f), new Vector3(0.022f, 0.19f, 0.022f));
                        direk.GetComponent<Renderer>().sharedMaterial = vurgu;
                        var elmas = Bicim.Nesne("TepeElmas", kok, _kristalMesh, vurgu).transform;
                        elmas.localPosition = new Vector3(yan * 0.195f, 0.435f, onArka * 0.135f);
                        elmas.localScale = Vector3.one * 0.42f;
                        if (onArka == 1)
                        {
                            var fKok = new GameObject("TezahuratFlama").transform;
                            fKok.SetParent(kok, false);
                            fKok.localPosition = new Vector3(yan * 0.195f, 0.435f, 0.135f);
                            PistAgi.Parca(fKok, PrimitiveType.Cube, _v, yan < 0 ? Ayarlar.Nitro : Ayarlar.KenarTasi, null, new Vector3(yan * 0.048f, 0.04f, 0f), new Vector3(0.085f, 0.052f, 0.01f));
                            flamaList.Add(fKok);
                        }
                    }
                }
                y.Flama = flamaList.ToArray();
            }
            else
            {
                // 360° 8 yüzlü Aero Yarış Pilon Kulesi: enerji kemerleri + çift zıt dönen jiroskopik halka
                var kuleMat = Bicim.Toon(_v, Color.white);
                kuleMat.SetTexture("_BaseMap", _panoYaris);
                kuleMat.SetFloat("_KonturKalinlik", 0.0015f);
                Bicim.Nesne("AeroKule", kok, _kule8Mesh, kuleMat);

                var vurgu = Bicim.Toon(_v, Ayarlar.Nitro);
                vurgu.SetFloat("_KonturKalinlik", 0.0012f);
                y.VurguMat = vurgu;
                var altinMat = Bicim.Toon(_v, Ayarlar.Altin);
                altinMat.SetFloat("_KonturKalinlik", 0.0010f);

                Bicim.Nesne("KemerAlt", kok, _kemerRingMesh, vurgu).transform.localPosition = new Vector3(0f, 0.13f, 0f);
                Bicim.Nesne("KemerUst", kok, _kemerRingMesh, altinMat).transform.localPosition = new Vector3(0f, 0.28f, 0f);

                var don = new GameObject("PilonTepesi").transform;
                don.SetParent(kok, false);
                don.localPosition = new Vector3(0f, 0.49f, 0f);
                var h1 = new GameObject("PilonHalkaDis").transform;
                h1.SetParent(don, false);
                Bicim.Nesne("H1", h1, _halkaKucuk, vurgu).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var h2 = new GameObject("PilonHalkaIc").transform;
                h2.SetParent(don, false);
                var ic = Bicim.Nesne("H2", h2, _halkaKucuk, altinMat).transform;
                ic.localRotation = Quaternion.Euler(0f, 0f, 90f);
                ic.localScale = Vector3.one * 0.72f;
                Bicim.Nesne("Cekirdek", don, _kristalMesh, altinMat).transform.localScale = Vector3.one * 0.65f;
                y.Doner = don;
                y.Halka = h1;
                y.Halka2 = h2;

                // Nitro Şarj Arkı (LineRenderer): yakından geçince oyuncunun arabasına elektrik arkı fırlatır
                y.IsinMat = new Material(_v.parcacik) { renderQueue = 3032 };
                y.IsinMat.SetColor("_Renk", Ayarlar.Nitro);
                var lrGo = new GameObject("SarjIsin");
                lrGo.transform.SetParent(kok, false);
                y.SarjIsin = lrGo.AddComponent<LineRenderer>();
                y.SarjIsin.useWorldSpace = true;
                y.SarjIsin.positionCount = 10;
                y.SarjIsin.startWidth = 0.022f;
                y.SarjIsin.endWidth = 0.010f;
                y.SarjIsin.material = y.IsinMat;
                y.SarjIsin.enabled = false;
            }
            if (_mod == SahneModu.Kesif) y.Cosku = 1.4f;      // yeni bulunan işaret sevinçle karşılanır
            return y;
        }

        static Texture2D Dama()
        {
            var t = new Texture2D(12, 2, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 12; x++) for (int y = 0; y < 2; y++)
                t.SetPixel(x, y, (x + y) % 2 == 0 ? Color.white : Ayarlar.Kontur);
            t.Apply();
            return t;
        }

        static Texture2D SutunDokusu()
        {
            var t = new Texture2D(4, 64, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float v = y / 63f;
                float a = Mathf.Sin(Mathf.Clamp01(v * 2.5f) * Mathf.PI * 0.5f) * Mathf.Pow(1f - v, 1.8f);
                var c = new Color(1f, 1f, 1f, a);
                for (int x = 0; x < 4; x++) t.SetPixel(x, y, c);
            }
            t.Apply();
            return t;
        }

        static Texture2D GirdapDokusu()
        {
            const int b = 128;
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < b; y++)
            {
                for (int x = 0; x < b; x++)
                {
                    Vector2 q = new Vector2((x - 63.5f) / 63.5f, (y - 63.5f) / 63.5f);
                    float r = q.magnitude;
                    if (r > 1f) { t.SetPixel(x, y, Color.clear); continue; }
                    float ang = Mathf.Atan2(q.y, q.x);
                    float kol = Mathf.Sin(ang * 4f + r * 14f) * 0.5f + 0.5f;
                    Color dis = Color.Lerp(Ayarlar.Renk(0x2B1B66), Ayarlar.Nitro, kol * 0.85f);
                    Color ic = Color.Lerp(Ayarlar.Altin, Color.white, 0.4f);
                    Color c = Color.Lerp(ic, dis, Mathf.SmoothStep(0.05f, 0.78f, r));
                    c.a = Mathf.Clamp01((1f - r) * 3.2f) * (0.65f + 0.35f * kol);
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }

        static Texture2D PanoDokusu(int mod)
        {
            const int b = 128;
            var t = new Texture2D(b, b, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            Color zemin = mod == 2 ? Ayarlar.Renk(0x161B3A) : mod == 1 ? Ayarlar.Renk(0x102E46) : (Ayarlar.Gece ? Ayarlar.Renk(0x0D142B) : Ayarlar.Renk(0x1D3264));
            Color vurgu = mod == 2 ? Ayarlar.Renk(0x7B5CFF) : mod == 1 ? Ayarlar.Nitro : Ayarlar.KenarTasi;
            Color vurgu2 = mod == 0 ? Ayarlar.Altin : Ayarlar.Nitro;
            for (int y = 0; y < b; y++)
            {
                for (int x = 0; x < b; x++)
                {
                    Color c = zemin;
                    bool cerceve = x < 6 || x >= b - 6 || y < 6 || y >= b - 6;
                    if (cerceve) c = vurgu2;
                    else if (mod == 0)
                    {
                        int band = (x + y) / 14;
                        if (y > 96) c = ((x / 12 + y / 12) % 2 == 0) ? Color.white : Ayarlar.Kontur;
                        else if (band % 3 == 0 && y > 22 && y < 88) c = Color.Lerp(zemin, vurgu, 0.72f);
                    }
                    else if (mod == 1)
                    {
                        float r = new Vector2(x - 63.5f, y - 63.5f).magnitude;
                        if (Mathf.Abs(r - 44f) < 2.5f || Mathf.Abs(r - 26f) < 2.2f) c = Color.Lerp(zemin, vurgu, 0.75f);
                        if (Mathf.Abs(x - 64) < 1.5f || Mathf.Abs(y - 64) < 1.5f) c = Color.Lerp(zemin, vurgu, 0.35f);
                    }
                    else
                    {
                        float r = new Vector2(x - 63.5f, y - 63.5f).magnitude;
                        if (Mathf.Abs(r - 46f) < 3f) c = Color.Lerp(zemin, vurgu2, 0.8f);
                        else if (r < 42f && ((x + y) % 16 < 3 || (x - y + 256) % 16 < 3)) c = Color.Lerp(zemin, vurgu, 0.32f);
                    }
                    t.SetPixel(x, y, c);
                }
            }
            t.Apply();
            return t;
        }
    }
}
