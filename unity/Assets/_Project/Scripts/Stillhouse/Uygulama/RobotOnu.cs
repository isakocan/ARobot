using System.Collections.Generic;
using ARaki.AR;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Mario Kart tarzı 3B robot gövdesi + ön alet rafı + pirinç kanca:
    /// - 0 kaput: robotun ön burnu ekranın alt ~%16'sında görünür, 360° aşağı bakınca gerçek robotu örter.
    /// - 1 gizli: gövde kapalı (yalnız kancada alet varken kanca ucu görünür).
    /// - 2 kanca ucu: yalnız pirinç kanca ve seçili alet görünür.
    /// - Yüklü 3 alet robotun ön rafında 3B olarak durur, seçilen alet kanca ucuna geçer.
    /// </summary>
    public sealed class RobotOnu : MonoBehaviour
    {
        // Kuşbakışı gerçek şasi ölçümünden (en 25 cm + kablo, boy 24 cm, 2,5 cm oynama payıyla 35x34 cm, alçak 12 cm kaput)
        const float RobotEnM = 0.35f, RobotBoyM = 0.34f, RobotYukOlcek = 0.41f, KesM = 0.105f;

        Camera _kam;
        Transform _seviye, _robot, _kanca, _aletYeri;
        Transform[] _rafYerleri = new Transform[3];
        GameObject[] _rafModelleri = new GameObject[3];
        int[] _rafAnahtar = { -1, -1, -1 };

        GameObject _aletModeli;
        int _aletAnahtar = -1;
        int _mod = -1;
        float _sallanma;
        float _kamEgim;
        float _govdeFazi;
        Vector3 _robotBazPos;

        // Seçenek B: canlı 3B kristal-pirinç geometrik Tılsım çekirdeği (ayrı şeffaf RenderTexture kamerası)
        const int TilsimHudKatman = 28;
        Transform _hudKok, _hudMadalyon, _hudKafes, _hudCekirdek;
        Camera _hudKam;
        Light _hudIsik;
        Material _hudCekirdekMat;
        RenderTexture _hudRt;
        float _tilsimSalinim;
        TilsimMadalyon _tilsim;

        public RenderTexture TilsimDoku => _hudRt;
        /// <summary>Yeni madalyon kullanılıyor mu (arayüz eski yuvarlak yuvayı çizmesin diye).</summary>
        public bool YeniTilsim => _tilsim != null;

        public int Mod => _mod;

        public void Kur(Camera kam, int mod)
        {
            _kam = kam;
            if (kam.nearClipPlane > 0.01f) kam.nearClipPlane = 0.01f;
            kam.cullingMask &= ~(1 << TilsimHudKatman);
            _kamEgim = CanliOnKamera.Egim;
            _kancaUcKonum = new Vector3(0f, -CanliOnKamera.KameraYukseklik + 0.045f, 0.24f);
            _seviye = new GameObject("RobotOnu").transform;
            _seviye.SetParent(kam.transform, false);
            _seviye.localRotation = Quaternion.Euler(-_kamEgim, 0f, 0f);
            KaputKur();
            KancaKur();
            TilsimHudKur();
            RafKur();
            ModAyarla(mod);
        }

        /// <summary>Witcher 3 tarzı sol üst 3B pirinç Tılsım madalyonu — şeffaf arka planlı canlı 3B render.</summary>
        void TilsimHudKur()
        {
            var V = StillhouseGorsel.V;
            _hudRt = new RenderTexture(320, 320, 16, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4,
                name = "TilsimHud3D",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            _hudRt.Create();

            _hudKok = new GameObject("TilsimHudSahne").transform;
            _hudKok.position = new Vector3(0f, -320f, 0f);

            var kamGo = new GameObject("TilsimHudKamera");
            kamGo.transform.SetParent(_hudKok, false);
            kamGo.transform.localPosition = new Vector3(0f, 0f, -0.34f);
            kamGo.transform.localRotation = Quaternion.identity;
            _hudKam = kamGo.AddComponent<Camera>();
            _hudKam.cullingMask = 1 << TilsimHudKatman;
            _hudKam.clearFlags = CameraClearFlags.SolidColor;
            _hudKam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _hudKam.nearClipPlane = 0.05f;
            _hudKam.farClipPlane = 2f;
            _hudKam.fieldOfView = 34f;
            _hudKam.depth = -15f;
            _hudKam.targetTexture = _hudRt;
            var urp = kamGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            urp.renderPostProcessing = false;
            urp.renderShadows = false;
            urp.requiresDepthOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
            urp.requiresColorOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;

            _hudMadalyon = new GameObject("MadalyonPivot").transform;
            _hudMadalyon.SetParent(_hudKok, false);
            _hudMadalyon.localPosition = Vector3.zero;

            if (TilsimMadalyon.Hazir(V))
            {
                // Eskimiş pirinç şirket madalyonu: zincirinde asılı, düz (perspektifsiz) görünür
                _tilsim = TilsimMadalyon.Kur(_hudMadalyon, TilsimHudKatman, V);
                kamGo.transform.localPosition = new Vector3(0f, TilsimMadalyon.KadrajMerkezY, -0.42f);
                _hudKam.orthographic = true;
                _hudKam.orthographicSize = TilsimMadalyon.KadrajYari;
                _hudKam.enabled = false;
                return;   // ışığı dokusunda, ayrıca lamba gerekmez
            }
            else
            {
                Debug.LogWarning("[RobotOnu] Tılsım madalyonu varlıkları bağlı değil (ARaki > Sahne > Stillhouse çalıştırılmalı); eski kristal tılsım çiziliyor.");
                EskiTilsimGeometrisi(V);
            }

            // Sıcak ana ışık + soğuk kenar ışığı
            var isikGo = new GameObject("HudAnaIsik");
            isikGo.transform.SetParent(_hudKok, false);
            isikGo.transform.localPosition = new Vector3(-0.14f, 0.14f, -0.26f);
            _hudIsik = isikGo.AddComponent<Light>();
            _hudIsik.type = LightType.Point;
            _hudIsik.color = new Color(0.95f, 0.88f, 0.78f);
            _hudIsik.intensity = 1.6f;
            _hudIsik.range = 1.6f;
            _hudIsik.cullingMask = 1 << TilsimHudKatman;
            _hudIsik.shadows = LightShadows.None;

            var kenarGo = new GameObject("HudKenarIsik");
            kenarGo.transform.SetParent(_hudKok, false);
            kenarGo.transform.localPosition = new Vector3(0.18f, -0.10f, -0.16f);
            var kl = kenarGo.AddComponent<Light>();
            kl.type = LightType.Point;
            kl.color = new Color(0.45f, 0.82f, 0.88f);
            kl.intensity = 1.4f;
            kl.range = 1.4f;
            kl.cullingMask = 1 << TilsimHudKatman;
            kl.shadows = LightShadows.None;
            _hudKam.enabled = false;
        }

        /// <summary>Eski kristal-pirinç kafes tılsım: yeni madalyonun varlıkları bağlı değilse yedek olarak çizilir.</summary>
        void EskiTilsimGeometrisi(StillhouseVarliklar V)
        {
            var lit = V != null && V.lit != null ? V.lit : Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? lit;

            // 1) İçte ışıldayan enerji kristali (sakin: soğuk camgöbeği-beyaz, yakın: sıcak kehribar-altın!)
            _hudCekirdekMat = new Material(unlit);
            _hudCekirdekMat.SetColor("_BaseColor", new Color(0.74f, 0.92f, 0.94f, 1f));
            var ic = Ilkel.Yap(PrimitiveType.Sphere, "KristalCekirdek", _hudMadalyon);
            ic.layer = TilsimHudKatman;
            ic.transform.localScale = Vector3.one * 0.044f;
            ic.GetComponent<Renderer>().sharedMaterial = _hudCekirdekMat;
            _hudCekirdek = ic.transform;

            // 2) Etrafında dönen antik pirinç geometrik kristal kafes (Seçenek B oktahedron görünümü!)
            _hudKafes = new GameObject("PirincKafes").transform;
            _hudKafes.SetParent(_hudMadalyon, false);
            var pirincMat = new Material(lit);
            pirincMat.SetColor("_BaseColor", new Color(0.84f, 0.66f, 0.34f));
            pirincMat.SetFloat("_Metallic", 0.82f);
            pirincMat.SetFloat("_Smoothness", 0.68f);

            // 6 köşeli oktahedron kenar çubukları (12 gerçek 3B pirinç kenar!)
            Vector3[] koseler =
            {
                new Vector3(0f,  0.072f, 0f),
                new Vector3(0f, -0.072f, 0f),
                new Vector3( 0.062f, 0f, 0f),
                new Vector3(-0.062f, 0f, 0f),
                new Vector3(0f, 0f,  0.062f),
                new Vector3(0f, 0f, -0.062f),
            };
            int[,] kenarlar =
            {
                {0,2}, {0,3}, {0,4}, {0,5},
                {1,2}, {1,3}, {1,4}, {1,5},
                {2,4}, {4,3}, {3,5}, {5,2},
            };
            for (int i = 0; i < kenarlar.GetLength(0); i++)
            {
                var a = koseler[kenarlar[i, 0]];
                var b = koseler[kenarlar[i, 1]];
                var orta = (a + b) * 0.5f;
                var fark = b - a;
                var cubuk = Ilkel.Yap(PrimitiveType.Cylinder, "kenar_" + i, _hudKafes);
                cubuk.layer = TilsimHudKatman;
                cubuk.transform.localPosition = orta;
                cubuk.transform.localRotation = Quaternion.FromToRotation(Vector3.up, fark.normalized);
                cubuk.transform.localScale = new Vector3(0.0068f, fark.magnitude * 0.5f, 0.0068f);
                var r = cubuk.GetComponent<Renderer>();
                r.sharedMaterial = pirincMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // Köşelere küçük pirinç düğüm noktaları
            for (int i = 0; i < koseler.Length; i++)
            {
                var n = Ilkel.Yap(PrimitiveType.Sphere, "kose_" + i, _hudKafes);
                n.layer = TilsimHudKatman;
                n.transform.localPosition = koseler[i];
                n.transform.localScale = Vector3.one * 0.012f;
                var r = n.GetComponent<Renderer>();
                r.sharedMaterial = pirincMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // İç yarı-saydam kristal cam yüzeyi (oktahedron hissi)
            var camMat = StillhouseGorsel.Hayalet(new Color(0.32f, 0.48f, 0.52f), new Color(0.86f, 0.78f, 0.52f), 0.1f, 0.45f);
            camMat.SetFloat("_KesYukseklik", 10f);
            var cam = Ilkel.Yap(PrimitiveType.Cube, "KristalCam", _hudKafes);
            cam.layer = TilsimHudKatman;
            cam.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            cam.transform.localScale = Vector3.one * 0.072f;
            var camR = cam.GetComponent<Renderer>();
            camR.sharedMaterial = camMat;
            camR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void TilsimGuncelle(float tilsim01, float hiz01, bool aktif, TilsimDurum durum = TilsimDurum.Normal, float nabiz = 0f)
        {
            if (_hudKam != null && _hudKam.enabled != aktif) _hudKam.enabled = aktif;
            if (_tilsim != null)
            {
                if (aktif) _tilsim.Guncelle(tilsim01, hiz01, durum, nabiz);
                return;
            }
            if (!aktif || _hudMadalyon == null) return;
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;
            _tilsimSalinim += dt * (2.5f + hiz01 * 5f + tilsim01 * 28f);

            // Geometrik çekirdek sakin yavaşça döner, enerji artınca hızlanıp titrer!
            if (_hudKafes != null)
            {
                _hudKafes.Rotate(Vector3.up, dt * (22f + tilsim01 * 140f), Space.World);
                _hudKafes.Rotate(Vector3.right, dt * (9f + tilsim01 * 45f), Space.Self);
            }
            float titX = tilsim01 > 0.10f ? Mathf.Sin(_tilsimSalinim) * (tilsim01 * 0.008f) : 0f;
            float titY = tilsim01 > 0.10f ? Mathf.Cos(_tilsimSalinim * 1.37f) * (tilsim01 * 0.006f) : Mathf.Sin(t * 2.1f) * 0.003f;
            _hudMadalyon.localPosition = new Vector3(titX, titY, 0f);
            Color durumRenk = TilsimGorunum.IsimaRengi(tilsim01, durum);
            if (_hudCekirdek != null && _hudCekirdekMat != null)
            {
                float atim = 1f + Mathf.Sin(t * (3.2f + tilsim01 * 12f)) * (0.06f + tilsim01 * 0.18f);
                _hudCekirdek.localScale = Vector3.one * (0.040f * atim);
                _hudCekirdekMat.SetColor("_BaseColor", durumRenk);
            }
            if (_hudIsik != null)
            {
                _hudIsik.intensity = 1.5f + tilsim01 * 2.6f;
                _hudIsik.color = durumRenk;
            }
        }

        void OnDestroy()
        {
            if (_hudRt != null) _hudRt.Release();
            if (_hudKok != null) Destroy(_hudKok.gameObject);
        }

        /// <summary>
        /// 360° bakış açısına göre 3B robot gövdesini gerçek robotun ekseninde tam yatay sabit tutar.
        /// Kamera robotun tam üst-ortasındadır: aşağı bakınca ön gövde, arkaya dönüp aşağı bakınca arka gövde görünür!
        /// </summary>
        public void BakisGuncelle(float bakisYaw, float bakisPitch)
        {
            if (_seviye == null || _kam == null) return;
            // Kamera rotasyonu Ry(yaw+bakisYaw)*Rx(egim+bakisPitch) olduğundan tam tersi Rx(-egim-bakisPitch)*Ry(-bakisYaw) olur!
            _seviye.localRotation = Quaternion.Euler(-_kamEgim - bakisPitch, 0f, 0f) * Quaternion.Euler(0f, -bakisYaw, 0f);
        }

        /// <summary>Sürüşte kaput tamamen sabit kalır; yalnız darbe/saldırı sarsıntısında kısa tepki verir.</summary>
        public void GovdeTitreGuncelle(float hiz01, float sarsinti01)
        {
            if (_robot == null) return;
            if (sarsinti01 <= 0.02f)
            {
                _robot.localPosition = _robotBazPos;
                return;
            }
            _govdeFazi += Time.deltaTime * 28f;
            float darbe = 0.0040f * sarsinti01;
            _robot.localPosition = _robotBazPos + new Vector3(
                Mathf.Sin(_govdeFazi * 1.7f) * darbe,
                Mathf.Cos(_govdeFazi * 2.1f) * darbe,
                -darbe * 1.1f);
        }

        /// <summary>Fotoğraf çekilirken burun, raf ve kanca kadraja girmez.</summary>
        public void Gizle(bool gizle) { if (_seviye != null) _seviye.gameObject.SetActive(!gizle); }

        public void ModAyarla(int mod)
        {
            _mod = Mathf.Clamp(mod, 0, 2);
            if (_robot != null) _robot.gameObject.SetActive(_mod == 0);
            if (_kanca != null) _kanca.gameObject.SetActive(_mod != 1);
            if (_aletYeri != null) _aletYeri.gameObject.SetActive(_aletModeli != null && _mod != 1);
            for (int i = 0; i < 3; i++)
                if (_rafYerleri[i] != null) _rafYerleri[i].gameObject.SetActive(_mod == 0);
        }

        /// <summary>
        /// Yüklü 3 aleti 3B ön rafta gösterir, seçili aleti öne pirinç kancaya alır (Mario Kart etkileşimli gövde hissi).
        /// </summary>
        public void RafVeKancaGuncelle(Slot[] slotlar, int seciliSlot, float dolum, float tehlike)
        {
            if (_seviye == null || slotlar == null) return;
            var V = StillhouseGorsel.V;

            // 1) Ön rafta asimetrik boşluk görünmesin: seçili alet doğrudan merkez pirinç kancada net ve belirgin durur
            for (int i = 0; i < 3; i++)
            {
                if (_rafModelleri[i] != null) { Destroy(_rafModelleri[i]); _rafModelleri[i] = null; _rafAnahtar[i] = -1; }
            }

            // 2) Sağ alt köşede sade ve alçak seçili eşya (kaba kanca/kol olmadan)
            bool aletDolu = seciliSlot >= 0 && seciliSlot < slotlar.Length && slotlar[seciliSlot].Dolu;
            int aletAnahtar = aletDolu ? ((slotlar[seciliSlot].Yakalama ? 100 : 0) + slotlar[seciliSlot].Alet) : -1;
            if (aletAnahtar != _aletAnahtar)
            {
                _aletAnahtar = aletAnahtar;
                if (_aletModeli != null) Destroy(_aletModeli);
                _aletModeli = null;
                if (aletDolu && V != null)
                {
                    var s = slotlar[seciliSlot];
                    var prefab = s.Yakalama ? V.yakalamaModelleri[s.Alet] : V.turAletiModelleri[s.Alet];
                    if (prefab != null)
                    {
                        _aletModeli = Instantiate(prefab, _aletYeri, false);
                        // Kancanın içinde net görünen, ekranı kapatmayan zarif ve kompakt 3B eşya
                        Olcekle(_aletModeli.transform, _aletYeri, s.Yakalama ? 0.032f : 0.027f, true);
                        Malzemele(_aletModeli, 0.92f, true);
                    }
                }
            }

            // Tam ortadaki K4 3 pençeli pirinç kavrayıcı + içindeki seçili 3B eşya (asla havada durmaz!)
            // Seçili yuva boşsa kanca boş hâliyle görünür
            if (_kanca != null) _kanca.gameObject.SetActive(_mod != 1);
            if (_aletYeri != null) _aletYeri.gameObject.SetActive(_aletModeli != null && _mod != 1);
            if (_aletModeli != null)
            {
                _sallanma += Time.deltaTime * (1.6f + 8f * tehlike);
                float s = Mathf.Sin(_sallanma) * (1.2f + 5f * tehlike);
                _aletYeri.localRotation = Quaternion.Euler(s, -12f + Mathf.Sin(Time.time * 0.9f) * 3f, s * 0.4f);
            }
        }

        /// <summary>
        /// Seçenek B — 1970'ler Yuvarlatılmış Emaye Rover (gizli/alçak 360° kamera, pirinç bel şeridi, ön ızgara, çift yuvarlak far).
        /// Hem 3B Ofis / Market standında hem sahadaki 360° kaput görünümünde ortak kullanılır.
        /// </summary>
        public static GameObject SecenekBRobotKur(Transform ebeveyn, Shader shader, bool sahaModu, float kesYukseklik = 10f)
        {
            var kok = new GameObject("SecenekB_Rover");
            kok.transform.SetParent(ebeveyn, false);
            var t = kok.transform;

            Material Mat(string ad, Color col, float met, float smooth, bool pirinc = false, bool parlak = false, bool cam = false)
            {
                var m = new Material(shader) { name = ad };
                if (sahaModu)
                {
                    m.SetColor("_BaseColor", col);
                    m.SetColor("_ShadeColor", parlak ? col : col * 0.40f);
                    m.SetColor("_RimColor", pirinc ? new Color(0.95f, 0.78f, 0.44f, 1f) : parlak ? col : new Color(0.68f, 0.62f, 0.48f, 1f));
                    m.SetFloat("_RimPower", pirinc ? 2.1f : 3.2f);
                    m.SetFloat("_RimStrength", pirinc ? 0.85f : parlak ? 0.70f : 0.42f);
                    m.SetFloat("_KesYukseklik", kesYukseklik);
                    m.SetFloat("_FenerEtkisi", parlak ? 0.04f : 0.92f);
                }
                else
                {
                    m.SetColor("_BaseColor", col);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", met);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                    if (parlak && m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", col * 1.45f);
                    }
                    else if (cam && m.HasProperty("_Smoothness"))
                    {
                        m.SetFloat("_Smoothness", 0.92f);
                    }
                }
                return m;
            }

            var emaye    = Mat("Emaye",     new Color(0.34f, 0.39f, 0.34f, 1f), 0.24f, 0.50f);
            var emayeKoy = Mat("EmayeKoyu", new Color(0.24f, 0.28f, 0.25f, 1f), 0.30f, 0.42f);
            var demir    = Mat("Demir",     new Color(0.14f, 0.15f, 0.16f, 1f), 0.58f, 0.36f);
            var pirinc   = Mat("Pirinc",    new Color(0.76f, 0.59f, 0.30f, 1f), 0.84f, 0.64f, pirinc: true);
            var lastik   = Mat("Lastik",    new Color(0.11f, 0.11f, 0.12f, 1f), 0.04f, 0.20f);
            var farMat   = Mat("Far",       new Color(1.00f, 0.90f, 0.68f, 1f), 0.05f, 0.90f, parlak: true);
            var camMat   = Mat("Cam360",    new Color(0.08f, 0.11f, 0.13f, 1f), 0.20f, 0.92f, cam: true);

            // Ölçek: ~0.22 m genişlik, ~0.27 m uzunluk, ~0.125 m yükseklik (+Z = ön!)
            // 1) Alt şasi ve koyu tampon tabanı
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "AltSasi", new Vector3(0f, 0.044f, 0f), new Vector3(0.165f, 0.022f, 0.240f), demir);
            var onTampon = StillhouseGorsel.Parca(PrimitiveType.Capsule, t, "OnTampon", new Vector3(0f, 0.042f, 0.124f), new Vector3(0.020f, 0.088f, 0.020f), demir);
            onTampon.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var arkaTampon = StillhouseGorsel.Parca(PrimitiveType.Capsule, t, "ArkaTampon", new Vector3(0f, 0.042f, -0.124f), new Vector3(0.018f, 0.084f, 0.018f), demir);
            arkaTampon.localRotation = Quaternion.Euler(0f, 0f, 90f);

            // 2) Yuvarlatılmış 1970'ler döküm emaye ana gövde (kutu + yuvarlak köşe silindirleri + hafif bombeli tavan)
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "GovdeMerkez", new Vector3(0f, 0.078f, 0f), new Vector3(0.156f, 0.048f, 0.206f), emaye);
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "GovdeEn",     new Vector3(0f, 0.078f, 0f), new Vector3(0.178f, 0.044f, 0.184f), emaye);
            // 4 yuvarlatılmış dikey köşe
            float[] kx = { -0.078f, 0.078f };
            float[] kz = { -0.092f, 0.092f };
            for (int ix = 0; ix < 2; ix++)
                for (int iz = 0; iz < 2; iz++)
                    StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, $"Kose_{ix}_{iz}", new Vector3(kx[ix], 0.078f, kz[iz]), new Vector3(0.022f, 0.024f, 0.022f), emaye);
            // Ön & arka yuvarlatılmış üst kaput kenarları
            var onKenar = StillhouseGorsel.Parca(PrimitiveType.Capsule, t, "OnKaputKenar", new Vector3(0f, 0.098f, 0.096f), new Vector3(0.018f, 0.080f, 0.018f), emaye);
            onKenar.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var arkaKenar = StillhouseGorsel.Parca(PrimitiveType.Capsule, t, "ArkaKaputKenar", new Vector3(0f, 0.098f, -0.096f), new Vector3(0.018f, 0.080f, 0.018f), emaye);
            arkaKenar.localRotation = Quaternion.Euler(0f, 0f, 90f);
            // Hafif kubbeli üst kapak
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "UstKapak", new Vector3(0f, 0.104f, 0f), new Vector3(0.148f, 0.010f, 0.188f), emaye);

            // 3) Antik pirinç bel şeridi (Seçenek B'nin imza detayı!)
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "BelSeritOn",  new Vector3(0f, 0.076f, 0.105f),  new Vector3(0.158f, 0.006f, 0.006f), pirinc);
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "BelSeritArk", new Vector3(0f, 0.076f, -0.105f), new Vector3(0.158f, 0.006f, 0.006f), pirinc);
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "BelSeritSol", new Vector3(-0.090f, 0.076f, 0f), new Vector3(0.006f, 0.006f, 0.190f), pirinc);
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "BelSeritSag", new Vector3(0.090f, 0.076f, 0f),  new Vector3(0.006f, 0.006f, 0.190f), pirinc);
            // Üst kaput kenarında ince pirinç şerit (kameradan bakınca çok şık görünür)
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "UstSeritOn", new Vector3(0f, 0.108f, 0.094f), new Vector3(0.144f, 0.0035f, 0.005f), pirinc);

            // 4) Ön pirinç çerçeveli havalandırma ızgarası (Seçenek B ön yüzü)
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "IzgaraCerceve", new Vector3(0f, 0.064f, 0.104f), new Vector3(0.068f, 0.022f, 0.006f), pirinc);
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "IzgaraIc",      new Vector3(0f, 0.064f, 0.106f), new Vector3(0.060f, 0.016f, 0.004f), demir);
            for (int g = -2; g <= 2; g++)
                StillhouseGorsel.Parca(PrimitiveType.Cube, t, "Izgara_" + g, new Vector3(g * 0.011f, 0.064f, 0.108f), new Vector3(0.0025f, 0.014f, 0.002f), pirinc);

            // 5) Çift yuvarlak sıcak pirinç çerçeveli far (ön yüze gömülü — kameraya çıkıntı yapmaz!)
            for (int s = -1; s <= 1; s += 2)
            {
                var kasa = StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, "FarKasa_" + s, new Vector3(s * 0.062f, 0.076f, 0.104f), new Vector3(0.026f, 0.008f, 0.026f), pirinc);
                kasa.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var cam = StillhouseGorsel.Parca(PrimitiveType.Sphere, t, "FarCam_" + s, new Vector3(s * 0.062f, 0.076f, 0.110f), new Vector3(0.020f, 0.020f, 0.008f), farMat);
                cam.localRotation = Quaternion.identity;
            }

            // 6) Arka batarya kutusu & ince havalandırma (arkaya bakınca şık retro detay)
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "ArkaBatarya", new Vector3(0f, 0.112f, -0.052f), new Vector3(0.092f, 0.014f, 0.054f), emayeKoy);
            StillhouseGorsel.Parca(PrimitiveType.Cube, t, "ArkaBant",    new Vector3(0f, 0.119f, -0.052f), new Vector3(0.094f, 0.003f, 0.012f), pirinc);

            // 7) Gizli / gömülü alçak 360° optik lens yuvası (tepede göze batan kule/küre YOK!)
            StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, "KameraHalka", new Vector3(0f, 0.111f, 0.005f), new Vector3(0.044f, 0.004f, 0.044f), pirinc);
            StillhouseGorsel.Parca(PrimitiveType.Sphere,   t, "KameraCam",   new Vector3(0f, 0.113f, 0.005f), new Vector3(0.036f, 0.016f, 0.036f), camMat);

            // 8) Arka solda ince pirinç anten (yalnız dış görünüm / arkaya bakışta zarif siluet)
            if (!sahaModu)
            {
                StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, "AntenTaban", new Vector3(-0.068f, 0.112f, -0.082f), new Vector3(0.012f, 0.006f, 0.012f), pirinc);
                StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, "AntenCubuk", new Vector3(-0.068f, 0.168f, -0.082f), new Vector3(0.0035f, 0.056f, 0.0035f), pirinc);
                StillhouseGorsel.Parca(PrimitiveType.Sphere,   t, "AntenUc",    new Vector3(-0.068f, 0.226f, -0.082f), new Vector3(0.008f, 0.008f, 0.008f), pirinc);
            }

            // 9) 4 adet kalın lastik tekerlek + pirinç jant göbeği
            float[] tx = { -0.104f, 0.104f };
            float[] tz = { -0.072f, 0.072f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    float sx = tx[ix];
                    float sz = tz[iz];
                    var teker = StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, $"Teker_{ix}_{iz}", new Vector3(sx, 0.040f, sz), new Vector3(0.078f, 0.022f, 0.078f), lastik);
                    teker.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    var jant = StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, $"Jant_{ix}_{iz}", new Vector3(sx + Mathf.Sign(sx) * 0.016f, 0.040f, sz), new Vector3(0.042f, 0.008f, 0.042f), pirinc);
                    jant.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    var aks = StillhouseGorsel.Parca(PrimitiveType.Cylinder, t, $"Aks_{ix}_{iz}", new Vector3(sx * 0.72f, 0.040f, sz), new Vector3(0.014f, 0.022f, 0.014f), demir);
                    aks.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }
            }

            foreach (var r in kok.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = sahaModu ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            return kok;
        }

        void KaputKur()
        {
            var V = StillhouseGorsel.V;
            if (V == null || V.robotModel == null) return;
            float kamH = _kam.transform.position.y > 0.05f ? _kam.transform.position.y : CanliOnKamera.KameraYukseklik;
            var tut = new GameObject("Kaput").transform;
            tut.SetParent(_seviye, false);
            var robot = Instantiate(V.robotModel, tut, false);

            // 1. şahısta 360° kamera çubuğu, alt kanca ve sahte 3B anten gizlenir (gerçek fiziksel antenler arka köşeden görünür)
            foreach (var tr in robot.GetComponentsInChildren<Transform>(true))
                if (tr.name.StartsWith("kamera_360") || tr.name.StartsWith("kanca_k4") || tr.name.StartsWith("anten")) tr.gameObject.SetActive(false);

            var rendler = robot.GetComponentsInChildren<Renderer>(false);
            Sinirlar(_seviye, rendler, out var mn, out var mx);
            if (mx.x - mn.x < 1e-4f || mx.z - mn.z < 1e-4f) return;
            var ls = robot.transform.localScale;
            robot.transform.localScale = new Vector3(
                ls.x * (RobotEnM / (mx.x - mn.x)),
                ls.y * RobotYukOlcek,
                ls.z * (RobotBoyM / (mx.z - mn.z)));
            Sinirlar(_seviye, rendler, out mn, out mx);
            // Kuşbakışı ölçülmüş gerçek şasi merkezi (z=-2,2 cm): her yönden ~2,5 cm güvenlik payıyla gerçek gövde ve turuncu kablo tam örtülür
            robot.transform.localPosition += new Vector3(-(mn.x + mx.x) * 0.5f, -kamH - mn.y + 0.002f, -(mn.z + mx.z) * 0.5f - 0.022f);

            float kes = Mathf.Min(KesM, kamH - 0.024f);
            var tabanMat = PirincMalzeme(V, new Color(0.08f, 0.09f, 0.10f));
            var taban = StillhouseGorsel.Parca(PrimitiveType.Cube, tut, "AltOrtu",
                new Vector3(0f, -kamH + 0.030f, -0.020f), new Vector3(0.25f, 0.050f, 0.25f), tabanMat);
            taban.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            Renderer kancaPenceR = null, govdeR = null;
            foreach (var r in rendler)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (r.name.Contains("kanca_k4_pence")) kancaPenceR = r;
                if (r.name == "govde" || r.name.Contains("govde")) govdeR = r;
                var eski = r.sharedMaterials;
                var yeni = new Material[eski.Length];
                for (int i = 0; i < eski.Length; i++)
                {
                    var m = new Material(V.hayalet) { name = eski[i] != null ? eski[i].name : "robot" };
                    Color col = new Color(0.18f, 0.20f, 0.21f, 1f);
                    if (eski[i] != null)
                    {
                        foreach (var ad in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                            if (eski[i].HasProperty(ad) && eski[i].GetTexture(ad) != null) { m.SetTexture("_BaseMap", eski[i].GetTexture(ad)); break; }
                        foreach (var ad in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                            if (eski[i].HasProperty(ad)) { col = eski[i].GetColor(ad); break; }
                    }
                    string mnAd = eski[i] != null ? eski[i].name : "";
                    bool pirinc = mnAd.Contains("Pirinc");
                    bool parlak = mnAd.Contains("Far") || mnAd.Contains("Led");
                    m.SetColor("_BaseColor", col);
                    m.SetColor("_ShadeColor", parlak ? col : col * 0.42f);
                    m.SetColor("_RimColor", pirinc ? new Color(0.95f, 0.78f, 0.42f, 1f) : parlak ? col : new Color(0.72f, 0.65f, 0.52f, 1f));
                    m.SetFloat("_RimPower", pirinc ? 2.0f : 3.0f);
                    m.SetFloat("_RimStrength", pirinc ? 0.88f : parlak ? 0.65f : 0.45f);
                    m.SetFloat("_KesYukseklik", 10f);
                    m.SetFloat("_FenerEtkisi", parlak ? 0.05f : 0.92f);
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
            }

            // Seçili eşya tam ortada kaputun ön dudağının hemen üstünde, düz bakışta bile tamamen görünür!
            _robot = tut;
            _robotBazPos = tut.localPosition;
            if (govdeR != null)
            {
                Sinirlar(tut, new[] { govdeR }, out var gMn, out var gMx);
                // Kaputun ön dudağına iyice yapışık, ekranı kapatmayan konum
                _kancaUcKonum = new Vector3(0f, gMx.y - 0.024f, gMx.z + 0.005f);
            }
            else
            {
                _kancaUcKonum = new Vector3(0f, -kamH + 0.095f, 0.175f);
            }
            Debug.Log($"[RobotOnu] V1-Antrasit + ortalı K4 kanca hazır (kesim {kes * 100f:0} cm, aletY={_kancaUcKonum.y:0.000}, aletZ={_kancaUcKonum.z:0.000})");
        }

        void RafKur()
        {
            float kamH = CanliOnKamera.KameraYukseklik;
            float[] xs = { -0.072f, 0f, 0.072f };
            for (int i = 0; i < 3; i++)
            {
                var t = new GameObject("Raf_" + i).transform;
                t.SetParent(_seviye, false);
                t.localPosition = new Vector3(xs[i], -kamH + 0.014f, 0.265f);
                _rafYerleri[i] = t;
            }
        }

        /// <summary>Tam ortada kaput ön dudağından çıkan K4 3 pençeli pirinç kavrayıcı ve içindeki seçili 3B eşya.</summary>
        Vector3 _kancaUcKonum;
        void KancaKur()
        {
            var V = StillhouseGorsel.V;
            _kanca = new GameObject("KancaK4").transform;
            // _seviye'ye bağlanır ki Mod 2 (Kanca Ucu) kaputu gizlerken kancayı ve seçili eşyayı kapatmasın!
            _kanca.SetParent(_seviye, false);
            _kanca.localPosition = _kancaUcKonum;

            var pirinc = PirincMalzeme(V, new Color(0.78f, 0.60f, 0.29f));
            var demir  = PirincMalzeme(V, new Color(0.14f, 0.15f, 0.16f));

            // Kaput dudağından öne çıkan çok ince koyu demir bilek + narin pirinç yaka
            var bilek = StillhouseGorsel.Parca(PrimitiveType.Cylinder, _kanca, "bilek", new Vector3(0f, -0.002f, -0.012f), new Vector3(0.008f, 0.014f, 0.008f), demir);
            bilek.localRotation = Quaternion.Euler(80f, 0f, 0f);
            var yaka = StillhouseGorsel.Parca(PrimitiveType.Cylinder, _kanca, "yaka", new Vector3(0f, 0f, -0.001f), new Vector3(0.011f, 0.003f, 0.011f), pirinc);
            yaka.localRotation = Quaternion.Euler(80f, 0f, 0f);

            // Eşyanın yalnız en alt kenarını zarifçe kavrayan 3 ince pirinç tırnak (eşyanın tamamı net görünür!)
            for (int k = 0; k < 3; k++)
            {
                float a = (k * 120f - 90f) * Mathf.Deg2Rad;
                float r = 0.0095f;
                var tirnak = StillhouseGorsel.Parca(PrimitiveType.Cube, _kanca, "pence_" + k,
                    new Vector3(Mathf.Cos(a) * r, 0.004f, 0.006f + Mathf.Sin(a) * r),
                    new Vector3(0.0028f, 0.011f, 0.0032f), pirinc);
                tirnak.localRotation = Quaternion.Euler(Mathf.Sin(a) * 20f, 0f, -Mathf.Cos(a) * 20f);
            }
            foreach (var r in _kanca.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _kanca.gameObject.SetActive(false);

            _aletYeri = new GameObject("AletYeri").transform;
            _aletYeri.SetParent(_kanca, false);
            // Eşya 3 narin pirinç tırnağın tam ortasına oturur, tamamı rahatça görünür!
            _aletYeri.localPosition = new Vector3(0f, 0.0025f, 0.0075f);
            _aletYeri.gameObject.SetActive(false);
        }

        static Material PirincMalzeme(StillhouseVarliklar V, Color? renk = null)
        {
            var m = new Material(V != null && V.hayalet != null ? V.hayalet : Shader.Find("ARaki/HayaletCozulme")) { name = "kanca" };
            m.SetColor("_BaseColor", renk ?? new Color(0.80f, 0.62f, 0.32f));
            m.SetFloat("_KesYukseklik", 10f);
            m.SetFloat("_FenerEtkisi", 0.4f);
            m.SetFloat("_RimStrength", 0.35f);
            return m;
        }

        static void Malzemele(GameObject go, float fener, bool parlakVurgu)
        {
            var V = StillhouseGorsel.V;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var eski = r.sharedMaterials;
                var yeni = new Material[eski.Length];
                for (int i = 0; i < eski.Length; i++)
                {
                    var m = new Material(V.hayalet) { name = "kanca_alet" };
                    Color col = new Color(0.85f, 0.80f, 0.72f, 1f);
                    if (eski[i] != null)
                    {
                        foreach (var ad in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                            if (eski[i].HasProperty(ad) && eski[i].GetTexture(ad) != null) { m.SetTexture("_BaseMap", eski[i].GetTexture(ad)); break; }
                        foreach (var ad in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                            if (eski[i].HasProperty(ad)) { col = eski[i].GetColor(ad); break; }
                    }
                    m.SetColor("_BaseColor", parlakVurgu ? Color.Lerp(col, Color.white, 0.20f) : col);
                    m.SetColor("_ShadeColor", col * (parlakVurgu ? 0.65f : 0.45f));
                    m.SetColor("_RimColor", parlakVurgu ? new Color(1f, 0.84f, 0.48f, 1f) : new Color(0.8f, 0.7f, 0.5f, 1f));
                    m.SetFloat("_RimPower", parlakVurgu ? 2.0f : 3.0f);
                    m.SetFloat("_RimStrength", parlakVurgu ? 0.85f : 0.35f);
                    m.SetFloat("_KesYukseklik", 10f);
                    m.SetFloat("_FenerEtkisi", fener);
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
            }
        }

        static void Olcekle(Transform model, Transform cerceve, float boy, bool tabanOtur)
        {
            var rendler = model.GetComponentsInChildren<Renderer>(true);
            Sinirlar(cerceve, rendler, out var mn, out var mx);
            float b = Mathf.Max(mx.y - mn.y, Mathf.Max(mx.x - mn.x, mx.z - mn.z));
            if (b < 1e-5f) return;
            model.localScale *= boy / b;
            Sinirlar(cerceve, rendler, out mn, out mx);
            model.localPosition -= new Vector3((mn.x + mx.x) * 0.5f, tabanOtur ? mn.y : mx.y, (mn.z + mx.z) * 0.5f);
        }

        static Mesh Agi(Renderer r) => r is SkinnedMeshRenderer smr ? smr.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null);

        static void Sinirlar(Transform cerceve, Renderer[] rendler, out Vector3 mn, out Vector3 mx)
        {
            mn = Vector3.one * float.MaxValue;
            mx = Vector3.one * float.MinValue;
            foreach (var r in rendler)
            {
                var m = Agi(r);
                if (m == null) continue;
                foreach (var v in m.vertices)
                {
                    var p = cerceve.InverseTransformPoint(r.transform.TransformPoint(v));
                    mn = Vector3.Min(mn, p);
                    mx = Vector3.Max(mx, p);
                }
            }
        }
    }
}
