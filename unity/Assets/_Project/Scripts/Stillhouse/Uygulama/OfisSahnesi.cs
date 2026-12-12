using System.Collections.Generic;
using ARaki.AR;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Gerçek 3B Stillhouse Inc. ofis odası (y = -60, ayrı katman 29):
    ///   - Tüm 3B modeller (masa, bilgisayar, yeşil saha kitabı, katalog, kupa, posta kutusu, robot standı + robot,
    ///     dosya dolabı, sandalye, bitki, duvarda poster + saat + çalışan belgesi, tavanda floresan) gerçek sınır
    ///     kutularıyla zemine ve masa tablasına milimetrik oturtulur (havada duran eşya olmaz).
    ///   - Fizik modülü olmadan ekran projeksiyonuyla her eşyaya doğrudan dokunulur.
    ///   - Açılışta, sinematik tanıtımda ve eşya açıldığında kamera yumuşakça kayar.
    ///   - Tur sırasında tamamen kapanır (0 GPU yükü).
    /// </summary>
    public sealed class OfisSahnesi : MonoBehaviour
    {
        public const int Katman = 29;
        static readonly Vector3 KokYer = new Vector3(0f, -60f, 0f);

        public enum KameraModu { Baglanti, Tanitim, Ofis, Odak }

        public sealed class Oge
        {
            public string Ad;
            public string Etiket;
            public Transform Kok;
            public Bounds DunyaSinir;
            public Vector3 OdakKamera;
            public Vector3 OdakHedef;
        }

        Camera _kam;
        Light _floresanIsik, _masaIsik, _robotIsik;
        Transform _ofisRobotu;
        Vector3 _robotMerkezDunya;
        readonly List<Oge> _ogeler = new List<Oge>();
        readonly Dictionary<string, Oge> _ogeSozluk = new Dictionary<string, Oge>();
        KameraModu _mod = KameraModu.Baglanti;
        string _odakAd = "";
        float _tanitimOran;
        bool _tasma;
        bool _etkin;
        Vector3 _hedefPos, _hedefBak;
        Vector3 _mevcutBak;

        public bool Etkin
        {
            get => _etkin;
            set
            {
                _etkin = value;
                gameObject.SetActive(value);
                if (_kam != null) _kam.enabled = value;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = value
                    ? new Color(0.32f, 0.34f, 0.32f, 1f)
                    : new Color(0.20f, 0.22f, 0.23f, 1f);
            }
        }

        public IReadOnlyList<Oge> Ogeler => _ogeler;

        public void Kur(StillhouseVarliklar v, Camera anaKamera)
        {
            transform.position = KokYer;
            if (anaKamera != null) anaKamera.cullingMask &= ~(1 << Katman);

            // Ofis kamerası
            var kamGo = new GameObject("OfisKamera");
            kamGo.transform.SetParent(transform, false);
            kamGo.layer = Katman;
            _kam = kamGo.AddComponent<Camera>();
            _kam.clearFlags = CameraClearFlags.SolidColor;
            _kam.backgroundColor = new Color(0.05f, 0.06f, 0.06f, 1f);
            _kam.cullingMask = 1 << Katman;
            _kam.fieldOfView = 44f;
            _kam.nearClipPlane = 0.05f;
            _kam.farClipPlane = 20f;
            _kam.depth = 5f;
            var urp = kamGo.AddComponent<UniversalAdditionalCameraData>();
            urp.renderPostProcessing = false;
            urp.renderShadows = false;

            OdaMimarisiKur(v);
            IsiklariKur();
            EsyalariKur(v);

            _hedefPos = KokYer + new Vector3(-0.65f, 1.48f, -1.95f);
            _hedefBak = KokYer + new Vector3(0.05f, 0.92f, 0.35f);
            _kam.transform.position = _hedefPos;
            _mevcutBak = _hedefBak;
            _kam.transform.LookAt(_mevcutBak);
        }

        public void ModAyarla(KameraModu mod, string odak = "", float tanitim01 = 0f, bool tasma = false, bool aninda = false)
        {
            _mod = mod;
            _odakAd = odak ?? "";
            _tanitimOran = Mathf.Clamp01(tanitim01);
            _tasma = tasma;
            if (aninda && _kam != null)
            {
                HedefHesapla(Time.unscaledTime);
                _kam.transform.position = _hedefPos;
                _mevcutBak = _hedefBak;
                _kam.transform.LookAt(_mevcutBak);
            }
        }

        void HedefHesapla(float t)
        {
            if (_mod == KameraModu.Baglanti)
            {
                float salinim = Mathf.Sin(t * 0.45f) * 0.04f;
                // Açılışta ofis masası sağ tarafa dengeli oturur, sol taraf koyu ve ferah kalır
                _hedefPos = KokYer + new Vector3(-0.32f + salinim, 1.44f + Mathf.Cos(t * 0.35f) * 0.02f, -2.38f);
                _hedefBak = KokYer + new Vector3(-0.48f, 0.96f, 0.35f);
            }
            else if (_mod == KameraModu.Tanitim)
            {
                float u = Mathf.SmoothStep(0f, 1f, _tanitimOran);
                var basPos = KokYer + new Vector3(-1.42f, 1.62f, -2.85f);
                var sonPos = KokYer + new Vector3(0.0f, 1.44f, -2.36f);
                var basBak = KokYer + new Vector3(0.05f, 1.18f, 0.55f);
                var sonBak = KokYer + new Vector3(0.0f, 0.96f, 0.30f);
                _hedefPos = Vector3.Lerp(basPos, sonPos, u);
                _hedefBak = Vector3.Lerp(basBak, sonBak, u);
            }
            else if (_mod == KameraModu.Odak && _ogeSozluk.TryGetValue(_odakAd, out var o))
            {
                _hedefPos = o.OdakKamera;
                _hedefBak = o.OdakHedef;
            }
            else
            {
                float salinim = Mathf.Sin(t * 0.35f) * 0.015f;
                _hedefPos = KokYer + new Vector3(salinim, 1.44f, -2.36f);
                _hedefBak = KokYer + new Vector3(0.0f, 0.96f, 0.30f);
            }
        }

        /// <summary>Etkileşimli 3B eşyanın sanal 1080p ekrandaki tıklama kutusunu ve etiket merkezini verir.</summary>
        public bool EkranKutusu(string ad, float olcek, out Rect kutu, out Vector2 etiket)
        {
            kutu = default;
            etiket = default;
            if (_kam == null || !_etkin || !_ogeSozluk.TryGetValue(ad, out var o)) return false;
            var b = o.DunyaSinir;
            var c = b.center;
            var e = b.extents;
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            bool gorunur = false;
            for (int i = 0; i < 8; i++)
            {
                var p = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                var sp = _kam.WorldToScreenPoint(p);
                if (sp.z <= 0.1f) continue;
                gorunur = true;
                float sx = sp.x / olcek;
                float sy = (Screen.height - sp.y) / olcek;
                if (sx < minX) minX = sx;
                if (sx > maxX) maxX = sx;
                if (sy < minY) minY = sy;
                if (sy > maxY) maxY = sy;
            }
            if (!gorunur) return false;
            kutu = Rect.MinMaxRect(minX - 16f, minY - 16f, maxX + 16f, maxY + 16f);
            var ust = _kam.WorldToScreenPoint(new Vector3(c.x, b.max.y + 0.04f, c.z));
            etiket = new Vector2(ust.x / olcek, (Screen.height - ust.y) / olcek);
            return true;
        }

        /// <summary>Market ekranında 3B robot üzerindeki bir yükseltme noktasının 1080p ekran koordinatını verir.</summary>
        public bool RobotNoktaEkran(Vector3 ofset, float olcek, out Vector2 nokta)
        {
            nokta = default;
            if (_kam == null || !_etkin || _ofisRobotu == null) return false;
            var p = _robotMerkezDunya + _ofisRobotu.rotation * ofset;
            var sp = _kam.WorldToScreenPoint(p);
            if (sp.z <= 0.1f) return false;
            nokta = new Vector2(sp.x / olcek, (Screen.height - sp.y) / olcek);
            return true;
        }

        void Update()
        {
            if (!_etkin || _kam == null) return;
            float t = Time.unscaledTime;
            HedefHesapla(t);

            float k = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
            _kam.transform.position = Vector3.Lerp(_kam.transform.position, _hedefPos, k);
            _mevcutBak = Vector3.Lerp(_mevcutBak, _hedefBak, k);
            _kam.transform.LookAt(_mevcutBak);

            // Market açıkken 3B robot standında yavaşça dönerek tüm parçalarını gösterir
            if (_ofisRobotu != null)
            {
                if (_mod == KameraModu.Odak && _odakAd == "Tedarik")
                    _ofisRobotu.Rotate(0f, 18f * Time.unscaledDeltaTime, 0f, Space.Self);
                else
                    _ofisRobotu.localRotation = Quaternion.Slerp(_ofisRobotu.localRotation, Quaternion.Euler(0f, 150f, 0f), k);
            }

            // Floresan ışığı (Taşma sonrası gerçekçi ara sıra titreme)
            if (_floresanIsik != null)
            {
                float titre = _tasma ? (Mathf.PerlinNoise(t * 11f, 0.2f) > 0.32f ? 1f : 0.35f) : (0.98f + 0.02f * Mathf.Sin(t * 3.1f));
                _floresanIsik.intensity = 3.2f * titre;
            }
            if (_masaIsik != null)
                _masaIsik.intensity = 1.85f + 0.08f * Mathf.Sin(t * 2.1f);
        }

        // ------------------------------------------------------------ mimari & ışık
        void OdaMimarisiKur(StillhouseVarliklar v)
        {
            var lit = v.lit != null ? v.lit : Shader.Find("Universal Render Pipeline/Lit");
            Material Mat(Color c, float p = 0.12f, float m = 0f)
            {
                var mat = new Material(lit);
                mat.SetColor("_BaseColor", c);
                mat.SetFloat("_Smoothness", p);
                mat.SetFloat("_Metallic", m);
                return mat;
            }
            var zemin = Mat(new Color(0.11f, 0.13f, 0.12f), 0.18f);
            var duvar = Mat(new Color(0.16f, 0.19f, 0.18f), 0.08f);
            var tavan = Mat(new Color(0.12f, 0.14f, 0.13f), 0.05f);
            var supurgelik = Mat(new Color(0.08f, 0.09f, 0.09f), 0.2f);
            var cerceve = Mat(new Color(0.10f, 0.11f, 0.11f), 0.25f, 0.3f);

            // Zemin, arka duvar, yan duvarlar, tavan
            KutuParca("Zemin", new Vector3(0f, -0.05f, -0.5f), new Vector3(5.6f, 0.1f, 5.2f), zemin);
            KutuParca("ArkaDuvar", new Vector3(0f, 1.4f, 1.05f), new Vector3(5.6f, 2.9f, 0.1f), duvar);
            KutuParca("SolDuvar", new Vector3(-2.65f, 1.4f, -0.5f), new Vector3(0.1f, 2.9f, 5.2f), duvar);
            KutuParca("SagDuvar", new Vector3(2.65f, 1.4f, -0.5f), new Vector3(0.1f, 2.9f, 5.2f), duvar);
            KutuParca("Tavan", new Vector3(0f, 2.85f, -0.5f), new Vector3(5.6f, 0.1f, 5.2f), tavan);
            KutuParca("Supurgelik", new Vector3(0f, 0.06f, 0.99f), new Vector3(5.4f, 0.12f, 0.03f), supurgelik);
            KutuParca("DuvarSeridi", new Vector3(0f, 1.02f, 0.99f), new Vector3(5.4f, 0.03f, 0.02f), supurgelik);

            // Orijinal STILLHOUSE INC. duvar posteri (üst HUD şeridinin altında net ve tam görünür)
            if (v.poster != null)
            {
                KutuParca("PosterCerceve", new Vector3(-1.08f, 1.54f, 0.985f), new Vector3(0.64f, 0.82f, 0.025f), cerceve);
                var q = Ilkel.Yap(PrimitiveType.Quad, "PosterYuz", transform);
                q.layer = Katman;
                q.transform.localPosition = new Vector3(-1.08f, 1.54f, 0.97f);
                q.transform.localScale = new Vector3(0.58f, 0.76f, 1f);
                var pm = new Material(lit);
                pm.SetTexture("_BaseMap", v.poster);
                pm.SetColor("_BaseColor", new Color(0.92f, 0.90f, 0.85f));
                pm.SetFloat("_Smoothness", 0.05f);
                q.GetComponent<Renderer>().sharedMaterial = pm;
            }

            // Sol tarafta robot standı için sade koyu çelik yan sehpa (robot tam göz hizasında görünür)
            var sehpaMat = Mat(new Color(0.14f, 0.16f, 0.16f), 0.22f, 0.35f);
            var sehpaUst = Mat(new Color(0.24f, 0.20f, 0.15f), 0.18f, 0.05f);
            KutuParca("RobotSehpaGovde", new Vector3(-1.26f, 0.21f, 0.34f), new Vector3(0.58f, 0.42f, 0.54f), sehpaMat);
            KutuParca("RobotSehpaTabla", new Vector3(-1.26f, 0.43f, 0.34f), new Vector3(0.62f, 0.03f, 0.58f), sehpaUst);
        }

        void IsiklariKur()
        {
            // 1) Tavan floresanı: tüm odayı eşit ve yumuşak aydınlatır
            _floresanIsik = IsikEkle("FloresanIsik", LightType.Point, new Vector3(0f, 2.45f, -0.1f), new Color(0.84f, 0.90f, 0.87f), 2.6f, 8.5f);
            // 2) Masaya sıcak odak ışığı (bilgisayar + kitap + katalog)
            _masaIsik = IsikEkle("MasaIsik", LightType.Point, new Vector3(0.05f, 1.52f, -0.35f), new Color(0.98f, 0.84f, 0.58f), 1.45f, 4.5f);
            // 3) Robot standı sıcak vurgusu
            _robotIsik = IsikEkle("RobotIsik", LightType.Point, new Vector3(-1.22f, 0.95f, -0.15f), new Color(0.95f, 0.78f, 0.48f), 1.1f, 3.2f);
            // 4) Yumuşak yönlü dolgu (3B formlar net çıksın)
            var dirGo = new GameObject("OfisDolgu");
            dirGo.transform.SetParent(transform, false);
            dirGo.transform.localRotation = Quaternion.Euler(35f, -25f, 0f);
            var dl = dirGo.AddComponent<Light>();
            dl.type = LightType.Directional;
            dl.color = new Color(0.75f, 0.80f, 0.78f);
            dl.intensity = 0.55f;
            dl.cullingMask = 1 << Katman;
            dl.shadows = LightShadows.None;
        }

        Light IsikEkle(string ad, LightType tur, Vector3 yer, Color renk, float siddet, float menzil)
        {
            var go = new GameObject(ad);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = yer;
            var l = go.AddComponent<Light>();
            l.type = tur;
            l.color = renk;
            l.intensity = siddet;
            l.range = menzil;
            l.cullingMask = 1 << Katman;
            l.shadows = LightShadows.None;
            return l;
        }

        // ------------------------------------------------------------ 3B eşyalar (0 mm boşluk garantisi)
        void EsyalariKur(StillhouseVarliklar v)
        {
            GameObject OfisModel(int idx) => v.ofisModelleri != null && idx < v.ofisModelleri.Length ? v.ofisModelleri[idx] : null;
            // ofisModelleri: 0 bitki, 1 kupa, 2 posta_kutusu, 3 saat, 4 tilsim, 5 termometre

            // 1) Ana ofis masası (tam zemine oturur)
            var masaB = Yerlestir(v.ofisMasa, "Masa", new Vector3(0.02f, 0f, 0.22f), 1.55f, true, 180f, false);
            float masaUstY = masaB.size.y > 0.1f ? masaB.max.y - KokYer.y : 0.76f;

            // 2) Sandalye (masanın önünde hafif sol yana çekili, görüşü kapatmaz)
            Yerlestir(v.ofisSandalye, "Sandalye", new Vector3(-0.46f, 0f, -0.78f), 0.88f, false, 128f, false);

            // 3) Tavanda floresan lamba
            if (v.ofisFloresan != null)
            {
                var fb = Yerlestir(v.ofisFloresan, "Floresan", new Vector3(0f, 2.66f, 0.15f), 1.15f, true, 0f, false);
                var ft = transform.Find("Floresan");
                if (ft != null && fb.size.y > 0.01f) ft.position += new Vector3(0f, (KokYer.y + 2.79f) - fb.max.y, 0f);
            }

            // 4) MASANIN ÜSTÜNDEKİLER (her biri tam masaUstY'ye oturur!)
            // Bilgisayara basınca kamera monitörün dibine yaklaşır (ekran monitörün içindeymiş gibi!)
            var pcB = Yerlestir(v.ofisBilgisayar, "Bilgisayar", new Vector3(0.02f, masaUstY, 0.28f), 0.45f, false, 180f, false);
            OgeKaydet("Isler", "Bilgisayar", transform.Find("Bilgisayar"), pcB,
                KokYer + new Vector3(0.02f, masaUstY + 0.25f, -0.26f), KokYer + new Vector3(0.02f, masaUstY + 0.23f, 0.28f));

            // Yeşil deri Saha Kitabı (masanın sol önü)
            var kitapB = Yerlestir(v.ofisKitap, "SahaKitabi", new Vector3(-0.48f, masaUstY, 0.04f), 0.34f, true, 205f, false);
            OgeKaydet("Kitap", "Saha Kitabı", transform.Find("SahaKitabi"), kitapB,
                KokYer + new Vector3(-0.48f, masaUstY + 0.48f, -0.42f), KokYer + new Vector3(-0.48f, masaUstY + 0.06f, 0.04f));

            // Posta kutusu (masanın sağında, önünde hiçbir engel yok!)
            var postaB = Yerlestir(OfisModel(2), "PostaKutusu", new Vector3(0.50f, masaUstY, 0.22f), 0.27f, false, 166f, false);
            OgeKaydet("Posta", "Posta", transform.Find("PostaKutusu"), postaB,
                KokYer + new Vector3(0.50f, masaUstY + 0.35f, -0.45f), KokYer + new Vector3(0.50f, masaUstY + 0.14f, 0.22f));

            // Kahve kupası (dekor, masanın sol arkası)
            Yerlestir(OfisModel(1), "Kupa", new Vector3(-0.56f, masaUstY, 0.38f), 0.115f, false, 140f, false);

            // 5) ODADAKİ BÜYÜK EŞYALAR
            // Sol yan sehpada 3B Robot Standı -> doğrudan MARKET (tıklayınca robot döner ve parçalar seçilir!)
            const float sehpaUstY = 0.445f;
            var standB = Yerlestir(v.ofisStand, "RobotStandi", new Vector3(-1.26f, sehpaUstY, 0.34f), 0.46f, true, 150f, false);
            float standUstY = standB.size.y > 0.05f ? standB.max.y - KokYer.y - 0.03f : sehpaUstY + 0.15f;
            var robotB = YerlestirSecenekBRobot(v, "OfisRobotu", new Vector3(-1.26f, standUstY, 0.34f), 0.34f, 150f);
            _ofisRobotu = transform.Find("OfisRobotu");
            _robotMerkezDunya = robotB.center;
            var birlesikStand = standB;
            if (robotB.size.sqrMagnitude > 0.001f) birlesikStand.Encapsulate(robotB);
            OgeKaydet("Tedarik", "Market", transform.Find("RobotStandi"), birlesikStand,
                KokYer + new Vector3(-0.78f, 0.90f, -0.48f), KokYer + new Vector3(-1.02f, 0.67f, 0.34f));

            // Dosya dolabı (sağ yanda çekmeceleri doğrudan kameraya dönük -> Raporlar)
            var dolapB = Yerlestir(v.ofisDolap, "DosyaDolabi", new Vector3(1.36f, 0f, 0.54f), 1.12f, false, 268f, false);
            OgeKaydet("Raporlar", "Raporlar", transform.Find("DosyaDolabi"), dolapB,
                KokYer + new Vector3(1.18f, 1.05f, -0.62f), KokYer + new Vector3(1.36f, 0.68f, 0.54f));

            // Bitki (sol köşe dekor)
            Yerlestir(OfisModel(0), "Bitki", new Vector3(-1.84f, 0f, 0.68f), 0.72f, false, 30f, false);

            // 6) ARKA DUVARDAKİLER (üst HUD şeridinin altında, çakışmasız)
            Yerlestir(OfisModel(3), "Saat", new Vector3(0.02f, 1.76f, 0.95f), 0.27f, false, 180f, true);
            var belgeB = Yerlestir(v.ofisBelge, "CalisanBelgesi", new Vector3(0.98f, 1.54f, 0.94f), 0.42f, false, 180f, true);
            OgeKaydet("Belge", "Çalışan Belgesi", transform.Find("CalisanBelgesi"), belgeB,
                KokYer + new Vector3(0.98f, 1.54f, -0.15f), KokYer + new Vector3(0.98f, 1.54f, 0.94f));
        }

        void OgeKaydet(string ad, string etiket, Transform kok, Bounds b, Vector3 kamPos, Vector3 kamHedef)
        {
            if (b.size.sqrMagnitude < 1e-5f) return;
            var o = new Oge { Ad = ad, Etiket = etiket, Kok = kok, DunyaSinir = b, OdakKamera = kamPos, OdakHedef = kamHedef };
            _ogeler.Add(o);
            _ogeSozluk[ad] = o;
        }

        /// <summary>Modeli hedef ölçüye ölçekler ve tabanını (ya da merkezini) milimetrik oturtur.</summary>
        Bounds Yerlestir(GameObject prefab, string ad, Vector3 yerelHedef, float hedefOlcu, bool yatayOlcu, float yawDerece, bool merkezY)
        {
            if (prefab == null) return default;
            var tut = new GameObject(ad).transform;
            tut.SetParent(transform, false);
            tut.localPosition = yerelHedef;
            tut.localRotation = Quaternion.Euler(0f, yawDerece, 0f);
            var inst = Instantiate(prefab, tut, false);
            KatmanAyarla(tut.gameObject, Katman);

            var b = DunyaSiniri(tut.gameObject);
            float mevcut = yatayOlcu ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
            if (mevcut > 1e-4f)
            {
                float s = hedefOlcu / mevcut;
                inst.transform.localScale *= s;
                b = DunyaSiniri(tut.gameObject);
            }
            var hedefDunya = KokYer + yerelHedef;
            float dy = merkezY ? (hedefDunya.y - b.center.y) : (hedefDunya.y - b.min.y);
            inst.transform.position += new Vector3(hedefDunya.x - b.center.x, dy, hedefDunya.z - b.center.z);
            return DunyaSiniri(tut.gameObject);
        }

        Bounds YerlestirSecenekBRobot(StillhouseVarliklar v, string ad, Vector3 yerelHedef, float hedefOlcu, float yawDerece)
        {
            var shader = (v != null && v.lit != null) ? v.lit : Shader.Find("Universal Render Pipeline/Lit");
            var tut = new GameObject(ad).transform;
            tut.SetParent(transform, false);
            tut.localPosition = yerelHedef;
            tut.localRotation = Quaternion.Euler(0f, yawDerece, 0f);
            var inst = RobotOnu.SecenekBRobotKur(tut, shader, sahaModu: false);
            KatmanAyarla(tut.gameObject, Katman);

            var b = DunyaSiniri(tut.gameObject);
            float mevcut = Mathf.Max(b.size.x, b.size.z);
            if (mevcut > 1e-4f)
            {
                inst.transform.localScale *= hedefOlcu / mevcut;
                b = DunyaSiniri(tut.gameObject);
            }
            var hedefDunya = KokYer + yerelHedef;
            inst.transform.position += new Vector3(hedefDunya.x - b.center.x, hedefDunya.y - b.min.y, hedefDunya.z - b.center.z);
            return DunyaSiniri(tut.gameObject);
        }

        void KutuParca(string ad, Vector3 yer, Vector3 olcek, Material m)
        {
            var g = Ilkel.Yap(PrimitiveType.Cube, ad, transform);
            g.layer = Katman;
            g.transform.localPosition = yer;
            g.transform.localScale = olcek;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static void KatmanAyarla(GameObject go, int katman)
        {
            go.layer = katman;
            foreach (Transform c in go.transform) KatmanAyarla(c.gameObject, katman);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        static Bounds DunyaSiniri(GameObject go)
        {
            var rends = go.GetComponentsInChildren<Renderer>(true);
            bool varMi = false;
            var b = new Bounds();
            foreach (var r in rends)
            {
                if (!varMi) { b = r.bounds; varMi = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }
    }
}
