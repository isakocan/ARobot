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
        const float RobotEnM = 0.23f, KesM = 0.086f;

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

        public RenderTexture TilsimDoku => _hudRt;

        public int Mod => _mod;

        public void Kur(Camera kam, int mod)
        {
            _kam = kam;
            if (kam.nearClipPlane > 0.01f) kam.nearClipPlane = 0.01f;
            kam.cullingMask &= ~(1 << TilsimHudKatman);
            _kamEgim = kam.transform.localEulerAngles.x;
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
            _hudRt = new RenderTexture(192, 192, 16, RenderTextureFormat.ARGB32)
            {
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

            // Sıcak pirinç ışığı + soğuk spektral kenar ışığı
            var isikGo = new GameObject("HudAnaIsik");
            isikGo.transform.SetParent(_hudKok, false);
            isikGo.transform.localPosition = new Vector3(-0.14f, 0.14f, -0.26f);
            _hudIsik = isikGo.AddComponent<Light>();
            _hudIsik.type = LightType.Point;
            _hudIsik.color = new Color(0.95f, 0.84f, 0.62f);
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

        public void TilsimGuncelle(float tilsim01, float hiz01, bool aktif)
        {
            if (_hudKam != null && _hudKam.enabled != aktif) _hudKam.enabled = aktif;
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
            if (_hudCekirdek != null && _hudCekirdekMat != null)
            {
                float nabiz = 1f + Mathf.Sin(t * (3.2f + tilsim01 * 12f)) * (0.06f + tilsim01 * 0.18f);
                _hudCekirdek.localScale = Vector3.one * (0.040f * nabiz);
                _hudCekirdekMat.SetColor("_BaseColor", Color.Lerp(new Color(0.74f, 0.92f, 0.94f), new Color(1f, 0.72f, 0.24f), tilsim01));
            }
            if (_hudIsik != null)
            {
                _hudIsik.intensity = 1.5f + tilsim01 * 2.6f;
                _hudIsik.color = Color.Lerp(new Color(0.88f, 0.84f, 0.72f), new Color(1f, 0.62f, 0.18f), tilsim01);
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

        /// <summary>Sürüş hızı ve darbe/fren sarsıntısına göre 3B kaputta ince mekanik titreşim üretir.</summary>
        public void GovdeTitreGuncelle(float hiz01, float sarsinti01)
        {
            if (_robot == null) return;
            float dt = Time.deltaTime;
            _govdeFazi += dt * (12f + hiz01 * 24f);
            float motorTit = hiz01 > 0.03f ? 0.0014f * hiz01 : 0f;
            float darbe = sarsinti01 > 0.02f ? 0.0045f * sarsinti01 : 0f;
            float ox = Mathf.Sin(_govdeFazi * 1.7f) * (motorTit + darbe);
            float oy = Mathf.Cos(_govdeFazi * 2.1f) * (motorTit * 0.8f + darbe);
            float oz = sarsinti01 > 0.05f ? -darbe * 1.2f : 0f;
            _robot.localPosition = _robotBazPos + new Vector3(ox, oy, oz);
        }

        public void ModAyarla(int mod)
        {
            _mod = Mathf.Clamp(mod, 0, 2);
            if (_robot != null) _robot.gameObject.SetActive(_mod == 0);
            if (_kanca != null) _kanca.gameObject.SetActive(_mod == 2 || _aletModeli != null);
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

            // 2) Kanca ucundaki seçili alet (hem Tür hem Yakalama aleti seçilince kancada görünür!)
            bool kancaDolu = seciliSlot >= 0 && seciliSlot < slotlar.Length && slotlar[seciliSlot].Dolu;
            int kancaAnahtar = kancaDolu ? ((slotlar[seciliSlot].Yakalama ? 100 : 0) + slotlar[seciliSlot].Alet) : -1;
            if (kancaAnahtar != _aletAnahtar)
            {
                _aletAnahtar = kancaAnahtar;
                if (_aletModeli != null) Destroy(_aletModeli);
                _aletModeli = null;
                if (kancaDolu && V != null)
                {
                    var s = slotlar[seciliSlot];
                    var prefab = s.Yakalama ? V.yakalamaModelleri[s.Alet] : V.turAletiModelleri[s.Alet];
                    if (prefab != null)
                    {
                        _aletModeli = Instantiate(prefab, _aletYeri, false);
                        // Ekranın altını boğmayacak çok zarif ve alçak 3B kanca ucu boyutu
                        Olcekle(_aletModeli.transform, _aletYeri, s.Yakalama ? 0.036f : 0.030f, true);
                        Malzemele(_aletModeli, 0.30f, false);
                    }
                }
            }

            // Ön kanca şimdilik kapalı — yalnız gerçek 3B robot gövdesi görünür!
            _aletYeri.gameObject.SetActive(false);
            if (_kanca != null) _kanca.gameObject.SetActive(false);
            if (_aletModeli != null)
            {
                _sallanma += Time.deltaTime * (1.8f + 10f * tehlike);
                float s = Mathf.Sin(_sallanma) * (2.2f + 9f * tehlike);
                _aletYeri.localRotation = Quaternion.Euler(s, 0f, s * 0.55f) * Quaternion.Euler(0f, Time.time * (14f + 22f * dolum), 0f);
            }
        }

        void KaputKur()
        {
            var V = StillhouseGorsel.V;
            if (V == null || V.robotModel == null) return;
            float kamH = _kam.transform.position.y > 0.05f ? _kam.transform.position.y : CanliOnKamera.KameraYukseklik;
            var tut = new GameObject("Kaput").transform;
            tut.SetParent(_seviye, false);
            var robot = Instantiate(V.robotModel, tut, false);
            var rendler = robot.GetComponentsInChildren<Renderer>(true);
            Sinirlar(_seviye, rendler, out var mn, out var mx);
            if (mx.x - mn.x < 1e-4f) return;
            robot.transform.localScale *= RobotEnM / (mx.x - mn.x);
            Sinirlar(_seviye, rendler, out mn, out mx);
            // Gerçek 3B robot gövdesi kameranın tam altında: düz bakarken ön tamponun şık küçük kenarı görünür, aşağı/arkaya dönünce gövde ortaya çıkar!
            robot.transform.localPosition += new Vector3(-(mn.x + mx.x) * 0.5f, -kamH - mn.y - 0.008f, -(mn.z + mx.z) * 0.5f + 0.045f);

            float kes = Mathf.Min(KesM, kamH - 0.036f);

            var tabanMat = PirincMalzeme(V, new Color(0.10f, 0.12f, 0.13f));
            var taban = StillhouseGorsel.Parca(PrimitiveType.Cylinder, tut, "AltOrtu",
                new Vector3(0f, -kamH + 0.006f, 0f), new Vector3(0.24f, 0.006f, 0.24f), tabanMat);
            taban.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            foreach (var r in rendler)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var eski = r.sharedMaterials;
                var yeni = new Material[eski.Length];
                for (int i = 0; i < eski.Length; i++)
                {
                    var m = new Material(V.hayalet) { name = eski[i] != null ? eski[i].name : "robot" };
                    Color col = new Color(0.24f, 0.27f, 0.26f, 1f);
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
                    m.SetColor("_RimColor", pirinc ? new Color(0.95f, 0.78f, 0.42f, 1f) : parlak ? col : new Color(0.72f, 0.62f, 0.44f, 1f));
                    m.SetFloat("_RimPower", pirinc ? 2.0f : 3.0f);
                    m.SetFloat("_RimStrength", pirinc ? 0.90f : parlak ? 0.65f : 0.50f);
                    m.SetFloat("_KesYukseklik", kes + 0.014f);
                    m.SetFloat("_FenerEtkisi", parlak ? 0.05f : 0.22f);
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
            }
            _robot = tut;
            _robotBazPos = tut.localPosition;
            Debug.Log($"[RobotOnu] merkez 360° gövde hazır (kesim {kes * 100f:0} cm)");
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

        /// <summary>Pirinç kanca: ekranın en alt ortasında zarif kol ve üzerinde belirgin biçimde duran seçili 3B alet.</summary>
        void KancaKur()
        {
            var V = StillhouseGorsel.V;
            _kanca = new GameObject("Kanca").transform;
            _kanca.SetParent(_seviye, false);
            float kamH = CanliOnKamera.KameraYukseklik;
            _kanca.localPosition = new Vector3(0f, -kamH + 0.014f, 0.220f);
            var pirinc = PirincMalzeme(V);
            var koyu = PirincMalzeme(V, new Color(0.18f, 0.16f, 0.14f));
            StillhouseGorsel.Parca(PrimitiveType.Cylinder, _kanca, "kol", new Vector3(0f, 0f, -0.044f), new Vector3(0.009f, 0.050f, 0.009f), pirinc).localRotation = Quaternion.Euler(90f, 0f, 0f);
            StillhouseGorsel.Parca(PrimitiveType.Cylinder, _kanca, "bilezik", new Vector3(0f, 0f, -0.008f), new Vector3(0.017f, 0.005f, 0.017f), koyu).localRotation = Quaternion.Euler(90f, 0f, 0f);
            var catal = new GameObject("catal").transform;
            catal.SetParent(_kanca, false);
            catal.localPosition = new Vector3(0f, 0f, 0.010f);
            for (int i = -1; i <= 1; i += 2)
            {
                var d = StillhouseGorsel.Parca(PrimitiveType.Cylinder, catal, "dis" + i, new Vector3(0.013f * i, -0.002f, 0.012f), new Vector3(0.005f, 0.015f, 0.005f), pirinc);
                d.localRotation = Quaternion.Euler(72f, 0f, -18f * i);
            }
            _aletYeri = new GameObject("AletYeri").transform;
            _aletYeri.SetParent(_kanca, false);
            // Seçili alet kancanın tam üstünde, dik ve belirgin biçimde durur
            _aletYeri.localPosition = new Vector3(0f, 0.004f, 0.022f);
            _aletYeri.gameObject.SetActive(false);
            foreach (var r in _kanca.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
