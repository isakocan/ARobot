using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ARaki.AR;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HizliOyun
{
    /// <summary>
    /// Kendi kendine deneme (AROBOT_SHOT_DIR). Modlar: yaris, kesif, hayalet, yakala, garaj, kurulum, odul.
    /// AROBOT_SHOT_TEK: rakam pist şekli, iyi/orta/gaz oyuncu, video, hizli (3 kat), gece (tema).
    /// Kayıtlar deneme klasörüne yazılır, gerçek skora dokunulmaz.
    /// </summary>
    public sealed partial class Uygulama
    {
        string _klasor, _tek;
        DenemeOyuncusu _bot; KesifOyuncusu _kesifBot;
        int _atis; float _atisBekle;
        static readonly Vector2 Uzakta = new Vector2(9f, 9f);

        /// <summary>Kamera görüntüsü, derinliğin girdisi ve portreler penceresizde kendiliğinden çizilmez.</summary>
        static void YanKameralar()
        {
            foreach (var k in FindObjectsByType<Camera>(FindObjectsSortMode.None)) if (k.enabled && k.targetTexture != null) k.Render();
        }

        Camera _cekKam; RenderTexture _cekRt; Texture2D _cekOku;

        /// <summary>Ekran görüntüsü. Penceresiz (-batchmode) çalışırken ekran olmadığı için sahne ve arayüz bir dokuya çizilir: kullanıcı PC'deyken de denenebilir.</summary>
        void Cek(string ad)
        {
            string yol = Path.Combine(_klasor, ad + ".png");
            if (!Application.isBatchMode) { ScreenCapture.CaptureScreenshot(yol); return; }
            if (_cekRt == null)
            {
                var bicim = UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB;
                _cekRt = new RenderTexture(Screen.width, Screen.height, 24, bicim) { antiAliasing = 4 }; _cekRt.Create();
                _cekOku = new Texture2D(_cekRt.width, _cekRt.height, bicim, UnityEngine.Experimental.Rendering.TextureCreationFlags.None);
                _cekKam = new GameObject("CekimArayuz").AddComponent<Camera>();
                _cekKam.transform.position = new Vector3(0f, -500f, 0f); _cekKam.orthographic = true; _cekKam.nearClipPlane = 0.1f; _cekKam.farClipPlane = 50f; _cekKam.enabled = false;
                _cekKam.clearFlags = CameraClearFlags.SolidColor;
                _cekKam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            }
            Color32[] Ciz(Camera k)
            {
                var hedef = k.targetTexture; k.targetTexture = _cekRt; k.Render(); k.targetTexture = hedef;
                var eski = RenderTexture.active; RenderTexture.active = _cekRt;
                _cekOku.ReadPixels(new Rect(0, 0, _cekRt.width, _cekRt.height), 0, 0, false); RenderTexture.active = eski;
                return _cekOku.GetPixels32();
            }
            YanKameralar();
            var sahne = Ciz(kamera);
            if (Gorunurluk.Dokum != null) { File.WriteAllBytes(yol, _cekOku.EncodeToPNG()); return; }      // pist denetimi: menüsüz
            var tuval = new List<Canvas>();
            foreach (var t in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (t.isRootCanvas && t.renderMode == RenderMode.ScreenSpaceOverlay) { tuval.Add(t); t.renderMode = RenderMode.ScreenSpaceCamera; t.worldCamera = _cekKam; t.planeDistance = 5f; }
            _cekKam.targetTexture = _cekRt; Canvas.ForceUpdateCanvases();
            _cekKam.backgroundColor = Color.black; var siyah = Ciz(_cekKam);
            _cekKam.backgroundColor = Color.white; var beyaz = Ciz(_cekKam);
            foreach (var t in tuval) t.renderMode = RenderMode.ScreenSpaceOverlay;
            var dogru = new float[256]; for (int i = 0; i < 256; i++) dogru[i] = Mathf.GammaToLinearSpace(i / 255f);
            byte Kat(byte s, byte b, byte alt) => b == s ? s : b - s == 255 ? alt : (byte)(Mathf.LinearToGammaSpace(Mathf.Clamp01(dogru[s] + (dogru[b] - dogru[s]) * dogru[alt])) * 255f + 0.5f);
            for (int i = 0; i < sahne.Length; i++) sahne[i] = new Color32(Kat(siyah[i].r, beyaz[i].r, sahne[i].r), Kat(siyah[i].g, beyaz[i].g, sahne[i].g), Kat(siyah[i].b, beyaz[i].b, sahne[i].b), 255);
            _cekOku.SetPixels32(sahne);
            File.WriteAllBytes(yol, _cekOku.EncodeToPNG());
        }
        int Sekil { get { foreach (char c in _tek) if (char.IsDigit(c)) return Mathf.Min(c - '0', Deneme.Sekiller.Length - 1); return 0; } }

        void DenemeBaslat(string klasor, string mod, string tek)
        {
            _klasor = klasor; _tek = tek; Directory.CreateDirectory(klasor);
            string kayit = Path.Combine(klasor, "kayit");
            if (tek.Contains("gece")) { Ayarlar.TemaSec(true); } else Ayarlar.TemaSec(false);
            if (tek.Contains("hizli")) Time.timeScale = 3f;
            Ayarlar.DilDene(tek.Contains("english")); if (tek.Contains("centik")) Ayarlar.DenemeCentik = 0.0625f;
            if (Ayarlar.Ingilizce) Dil.Eksik = new HashSet<string>();
            _bot = new DenemeOyuncusu(tek.Contains("gaz") ? DenemeOyuncusu.Tip.Gaz : tek.Contains("orta") ? DenemeOyuncusu.Tip.Orta : DenemeOyuncusu.Tip.Iyi);
            _deneme = BotKarar;
            StartCoroutine(mod == "kesif" ? KesifDene() : mod == "hayalet" ? HayaletDene() : mod == "yakala" ? YakalaDene() : mod == "garaj" ? GarajDene() : mod == "giris" ? GirisDene() : mod == "eslesme" ? EslesmeDene() : mod == "hizlandirici" ? HizlandiriciDene() : mod == "kurulum" ? KurulumDene() : mod == "ayar" ? AyarDene() : mod == "gamepad" ? GamepadDene() : mod == "cikis" ? CikisDene() : mod == "kor" ? KorDene() : mod == "serbest" ? SerbestDene() : mod == "coklu_ev" ? CokluEvDene() : mod == "coklu_misafir" ? CokluMisafirDene() : YarisDene());
        }

        Girdi BotKarar()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_ekran == Ekran.Yaris && _oyun != null) return _bot.Karar(_oyun, dt);
            if (_ekran == Ekran.Kesif && _kesif != null) return _kesif.Durum == KesifDurumu.Surus && _kesifBot != null ? _kesifBot.Karar(_kaynak, _kesif) : default;
            if (_ekran == Ekran.Ayar) return new Girdi { Gaz = true };
            if (_ekran == Ekran.Yakala)
            {
                if (_yakala != null && _yakala.Isinma) return new Girdi { Gaz = true };
                // oyuncu gibi: GAZ'la gider, ara sıra şerit değiştirir, en yakın yaratığa döner (saniyede en çok 110 derece), halka küçülünce top atar
                AvGorsel hedef = null; float enAz = 999f;
                foreach (var g in _av)
                {
                    if (g == null || g.Av.Durum != AvDurumu.Var) continue;
                    float u = Mathf.Abs(AvAcisi(g)) * (g.Av.Tur.Kisilik == AvKisilik.Ejder ? 0.4f : 1f);
                    if (u < enAz) { enAz = u; hedef = g; }
                }
                if (hedef != null) _bakis.Ayarla(_bakis.EkYaw + Mathf.Clamp(AvAcisi(hedef), -110f * dt, 110f * dt));
                float yz = Mathf.Repeat(Time.time, 6f);
                return new Girdi { Gaz = true, Nitro = _yakala != null && _yakala.Depo > 0.5f || _yakala != null && _yakala.NitroAcik, Cubuk = yz < 1f ? 1f : yz > 3f && yz < 4f ? -1f : 0f, AtBasti = _yakala != null && _yakala.AtisHazir && _toplar.Count < 2 && _kilitliAv != null && _kilitliAv.Halka < Ayarlar.HalkaMukemmel * 0.9f };
            }
            return default;
        }

        static Pist SekilPisti(int i)
        {
            var p = PistCikarici.Cikar(Deneme.CizTuru(Deneme.Sekiller[i].kose, false), out string hata);
            if (p == null) Debug.LogError("[HizliOyun] pist yok: " + hata);
            return p;
        }

        void HazirPist(int sekil)
        {
            var p = SekilPisti(sekil);
            SanalKur(p, default, default, default, 0f);
            _kayit.PistYaz(p, null);
            PistKur(p, false);
        }

        IEnumerator Ekranda(Ekran e, float ust = 20f) { float t = 0f; while ((_ekran != e || _karartma.Suruyor) && (t += Time.unscaledDeltaTime) < ust) yield return null; if (_ekran != e) Debug.LogError($"[HizliOyun] beklenen ekran gelmedi: {e}, simdi {_ekran}"); yield return new WaitForSecondsRealtime(0.45f); }

        void Cik() { if (Dil.Eksik != null) Debug.Log("[HizliOyun] cevrilmeyen: " + string.Join(" | ", Dil.Eksik)); Debug.Log("[HizliOyun] deneme bitti"); Application.Quit(); }

        /// <summary>Oyuncunun arabası ekranda gittiği yana mı bakıyor: virajda ve çubukta burnun yönü sayılır (26 Ara: eski çizim virajların bir kısmında ters bakıyordu).</summary>
        IEnumerator BurunSay()
        {
            int viraj = 0, vTers = 0, cubuk = 0, cTers = 0, disari = 0, hepsi = 0; float cYas = 0f, cOnce = 0f;
            while (_oyun != null && _oyun.Durum <= YarisDurumu.Yaris && _govde != null)
            {
                yield return null;
                if (_oyun == null || _govde == null || _oyun.Durum != YarisDurumu.Yaris || _oyun.OyuncuHizi < 0.15f || _oyun.Takla > 0f) continue;
                hepsi++; var g = _govde.transform; if (_pist.YolaUzak(new Vector2(g.position.x, g.position.z)) > -0.05f) disari++;
                if (_oyun.Oto.UcDonusu) continue;
                float s = _oyun.Oyuncu.S, yol = Mathf.DeltaAngle(_pist.YawS(s - 0.15f), _pist.YawS(s + 0.35f)), burun = Mathf.DeltaAngle(_goz.Yaw, g.eulerAngles.y);
                float c = Mathf.Abs(_oyun.Cubuk) > 0.5f ? Mathf.Sign(_oyun.Cubuk) : 0f; cYas = c == cOnce ? cYas + Time.deltaTime : 0f; cOnce = c;
                if (c == 0f && Mathf.Abs(_oyun.Yan.YanHiz) < 0.03f && Mathf.Abs(yol) > 14f) { viraj++; if (burun * Mathf.Sign(yol) < -2f) vTers++; }
                if (c != 0f && cYas > 0.15f && cYas < 0.4f && Mathf.Abs(_oyun.Yan.D) < 0.12f) { cubuk++; if (_oyun.Yan.YanHiz * c < 0.05f) cTers++; }
            }
            Debug.Log($"[HizliOyun] burun: virajda {viraj} karenin {vTers} tanesi ters, cubukta {cubuk} karenin {cTers} tanesinde araba o yana gitmiyor, {hepsi} karenin {disari} tanesinde araba kenar tasina degiyor");
        }

        // ---------------------------------------------------------------- çok oyunculu
        IEnumerator CokluEvDene()
        {
            OdaModu mod = _tek.Contains("safari") ? OdaModu.Safari : _tek.Contains("serbest") ? OdaModu.Serbest : OdaModu.Yaris;
            if (mod != OdaModu.Serbest) HazirPist(Sekil);
            else SanalKur(null, Vector2.zero, new Vector2(1.9f, 1.5f), new Vector2(-0.4f, -0.3f), 0f);
            _kisi = _kayit.Bul("EvSahibi");
            _kisi.takili = new Takili { araba = 0, surucu = "Alien", iz = "yildiz" };
            _bot = new DenemeOyuncusu(DenemeOyuncusu.Tip.Iyi);
            if (mod == OdaModu.Serbest) _deneme = () => new Girdi { Gaz = true, Cubuk = Mathf.Sin(Time.time * 0.8f) * 0.4f };
            OdaAcBas(mod);
            float t0 = Time.realtimeSinceStartup;
            while (_coklu.Oyuncular.Count < 2 && Time.realtimeSinceStartup - t0 < 25f) yield return null;
            if (_coklu.Oyuncular.Count < 2) { Debug.LogError("[HizliOyun] coklu_ev: misafir gelmedi"); Cik(); yield break; }
            yield return new WaitForSecondsRealtime(0.8f);
            Cek(mod == OdaModu.Safari ? "e_oda_safari" : mod == OdaModu.Serbest ? "e_oda_serbest" : "e_oda");
            _coklu.OyunBaslat(4242, DunyaTuru.Sehir, _pist != null ? YarisOyunu.TurHesapla(_pist) : 3);
            if (mod == OdaModu.Safari)
            {
                yield return Ekranda(Ekran.Yakala, 10f);
                t0 = Time.realtimeSinceStartup;
                while (_yakala != null && !_yakala.Basladi && Time.realtimeSinceStartup - t0 < 15f) yield return null;
                yield return new WaitForSeconds(10f);
                Cek("e_safari");
                _yakala?.DenemeBitir();
                yield return Ekranda(Ekran.Sonuc, 12f);
                yield return new WaitForSecondsRealtime(2.0f);
                Cek("e_safari_sonuc");
                var g = _agGezgin.Count > 0 ? _agGezgin[0] : null;
                Debug.Log($"[HizliOyun] coklu_ev safari: rakip {g?.Ad} (para {g?.SkorPara}, adet {g?.SkorAdet}, ilk {g?.Ilk})");
                yield return new WaitForSecondsRealtime(1.5f); Cik(); yield break;
            }
            if (mod == OdaModu.Serbest)
            {
                yield return Ekranda(Ekran.Serbest, 10f);
                yield return new WaitForSeconds(6f);
                Cek("e_serbest");
                var g = _agGezgin.Count > 0 ? _agGezgin[0] : null;
                Debug.Log($"[HizliOyun] coklu_ev serbest: rakip {g?.Ad} ({g?.Yer.x:0.00},{g?.Yer.y:0.00}, ilk {g?.Ilk})");
                SerbestBitir();
                yield return Ekranda(Ekran.Oda, 10f);
                yield return new WaitForSecondsRealtime(0.8f);
                Debug.Log("[HizliOyun] coklu_ev serbest: odaya donuldu " + _ekran);
                Cik(); yield break;
            }
            yield return Ekranda(Ekran.Yaris, 10f);
            foreach (int sn in new[] { 5, 15 })
            {
                while (_oyun != null && _oyun.Saat < sn && _oyun.Durum != YarisDurumu.Bitti) yield return null;
                Cek($"e_y{sn:00}");
            }
            while (_oyun != null && _oyun.Durum != YarisDurumu.Bitti) yield return null;
            yield return Ekranda(Ekran.Sonuc, 10f);
            yield return new WaitForSecondsRealtime(1.5f); Cek("e_sonuc");
            var r = _oyun != null && _oyun.Herkes.Length > 0 ? _oyun.Herkes[0] : null;
            float bekle = Time.realtimeSinceStartup;
            while (r != null && r.BitisSuresi < 0f && Time.realtimeSinceStartup - bekle < 30f) yield return null;
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log($"[HizliOyun] coklu_ev: rakip {r?.Ad} ({r?.S:0.0} m, bitis {r?.BitisSuresi:0.0}), ben sira {_oyun?.Sira}, sure {_oyun?.Oyuncu.BitisSuresi:0.0}");
            yield return new WaitForSecondsRealtime(0.4f); Cik();
        }

        IEnumerator CokluMisafirDene()
        {
            OdaModu mod = _tek.Contains("safari") ? OdaModu.Safari : _tek.Contains("serbest") ? OdaModu.Serbest : OdaModu.Yaris;
            _kisi = _kayit.Bul("Misafir2");
            _kisi.takili = new Takili { araba = 2, surucu = "Panda", iz = "gokkusagi" };
            _bot = new DenemeOyuncusu(DenemeOyuncusu.Tip.Orta);
            if (mod == OdaModu.Serbest) _deneme = () => new Girdi { Gaz = true, Cubuk = -0.35f * Mathf.Sin(Time.time * 0.7f) };
            AnaGoster();
            float t0 = Time.realtimeSinceStartup;
            while (_coklu.BulunanOda == null && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            if (_coklu.BulunanOda == null) { Debug.LogError("[HizliOyun] coklu_misafir: oda bulunamadi"); Cik(); yield break; }
            yield return new WaitForSecondsRealtime(0.5f); Cek("m_ana_oda");
            var oda = _coklu.BulunanOda;
            _coklu.Katil(oda.ip, oda.tcpPort, oda.udpPort, _kisi.ad, _kisi.takili);
            OdaGoster();
            t0 = Time.realtimeSinceStartup;
            bool mOdaCekildi = false;
            Ekran hedef = mod == OdaModu.Safari ? Ekran.Yakala : mod == OdaModu.Serbest ? Ekran.Serbest : Ekran.Yaris;
            while (_ekran != hedef && Time.realtimeSinceStartup - t0 < 20f)
            {
                if (!mOdaCekildi && _coklu.Oyuncular.Count >= 2 && _ekran == Ekran.Oda && Time.realtimeSinceStartup - t0 > 0.35f)
                {
                    mOdaCekildi = true;
                    Cek(mod == OdaModu.Safari ? "m_oda_safari" : mod == OdaModu.Serbest ? "m_oda_serbest" : "m_oda");
                }
                yield return null;
            }
            if (_ekran != hedef) { Debug.LogError("[HizliOyun] coklu_misafir: oyun baslamadi (" + hedef + " != " + _ekran + ")"); Cik(); yield break; }
            if (_tek.Contains("kayitoda"))
            {
                t0 = Time.realtimeSinceStartup;
                while ((_oyun == null || _oyun.Durum < YarisDurumu.Yaris) && Time.realtimeSinceStartup - t0 < 15f) yield return null;
                yield return new WaitForSeconds(0.5f);
                var dtList = new List<float>();
                for (int w = 0; w < 20; w++) { yield return null; dtList.Add(Time.unscaledDeltaTime * 1000f); }
                for (int i = 0; i < 150; i++)
                {
                    if (_oyun == null) break;
                    float yaw = 0f;
                    if (i >= 50 && i < 75) yaw = -70f * Mathf.Sin((i - 50) / 24f * Mathf.PI);
                    else if (i >= 75 && i < 100) yaw = 70f * Mathf.Sin((i - 75) / 24f * Mathf.PI);
                    _bakis.Ayarla(yaw);
                    yield return new WaitForSeconds(0.067f);
                    _bakis.Ayarla(yaw);
                    yield return null;
                    Cek($"m_v{i:000}");
                }
                _bakis.Ayarla(0f);
                dtList.Sort();
                float med = dtList.Count > 0 ? dtList[dtList.Count / 2] : 0f;
                float p90 = dtList.Count > 0 ? dtList[dtList.Count * 9 / 10] : 0f;
                Debug.Log($"[HizliOyun] salon fps: ortanca {med:0.0} ms ({(med > 0f ? 1000f / med : 0f):0} fps), %90 {p90:0.0} ms, isaret {_sanal?.Isaretler.Count ?? 0}");
                Cik(); yield break;
            }
            if (mod == OdaModu.Safari)
            {
                t0 = Time.realtimeSinceStartup;
                while (_yakala != null && !_yakala.Basladi && Time.realtimeSinceStartup - t0 < 15f) yield return null;
                yield return new WaitForSeconds(10f);
                Cek("m_safari");
                _yakala?.DenemeBitir();
                yield return Ekranda(Ekran.Sonuc, 12f);
                yield return new WaitForSecondsRealtime(1.0f);
                Cek("m_safari_sonuc");
                var g = _agGezgin.Count > 0 ? _agGezgin[0] : null;
                Debug.Log($"[HizliOyun] coklu_misafir safari: rakip {g?.Ad} (para {g?.SkorPara}, adet {g?.SkorAdet}, ilk {g?.Ilk})");
                Cik(); yield break;
            }
            if (mod == OdaModu.Serbest)
            {
                yield return new WaitForSeconds(6f);
                Cek("m_serbest");
                var g = _agGezgin.Count > 0 ? _agGezgin[0] : null;
                Debug.Log($"[HizliOyun] coklu_misafir serbest: rakip {g?.Ad} ({g?.Yer.x:0.00},{g?.Yer.y:0.00}, ilk {g?.Ilk})");
                t0 = Time.realtimeSinceStartup;
                while (_ekran != Ekran.Oda && Time.realtimeSinceStartup - t0 < 15f) yield return null;
                Debug.Log("[HizliOyun] coklu_misafir serbest: odaya donuldu " + _ekran);
                Cik(); yield break;
            }
            foreach (int sn in new[] { 5, 15 })
            {
                while (_oyun != null && _oyun.Saat < sn && _oyun.Durum != YarisDurumu.Bitti) yield return null;
                Cek($"m_y{sn:00}");
            }
            while (_oyun != null && _oyun.Durum != YarisDurumu.Bitti) yield return null;
            yield return Ekranda(Ekran.Sonuc, 10f);
            yield return new WaitForSecondsRealtime(1.5f); Cek("m_sonuc");
            var r = _oyun != null && _oyun.Herkes.Length > 0 ? _oyun.Herkes[0] : null;
            Debug.Log($"[HizliOyun] coklu_misafir: pist {_pist?.Id}, rakip {r?.Ad} ({r?.S:0.0} m, bitis {r?.BitisSuresi:0.0}), ben sira {_oyun?.Sira}, sure {_oyun?.Oyuncu.BitisSuresi:0.0}");
            yield return new WaitForSecondsRealtime(0.4f); Cik();
        }

        // ---------------------------------------------------------------- yarış
        IEnumerator YarisDene()
        {
            HazirPist(Sekil);
            _kisi = _kayit.Bul("Deneme");
            if (_tek.Contains("kokpit")) Ayarlar.GorusDene(true); else Ayarlar.GorusDene(false);
            if (int.TryParse(Arg("AROBOT_DENEME_TOHUM", "0"), out int th)) DenemeTohum = th;
            string bas0 = Arg("AROBOT_DENEME_BAS", "");      // "ileri,yan,aci": robot çizgiye göre nerede başlasın
            if (bas0 != "")
            {
                var q0 = Array.ConvertAll(bas0.Split(','), z => float.Parse(z, System.Globalization.CultureInfo.InvariantCulture)); var tg = _pist.TegetS(0f);
                _sanal.Yerlestir(Mathf.Abs(q0[0]) > 1.2f ? _pist.Yer(q0[0], q0[1]) : _pist.Orta[0] + tg * q0[0] + new Vector2(tg.y, -tg.x) * q0[1], _pist.YawS(Mathf.Abs(q0[0]) > 1.2f ? q0[0] : 0f) + q0[2]); _goz.Sifirla(); yield return new WaitForSeconds(0.3f);
            }
            YarisBaslat();
            if (bas0 != "")
            {
                float t0 = Time.time, enYan = 0f; int kn = 0; yield return null; yield return null;
                while (_oyun.Yanas != null && Time.time - t0 < 60f) { if (Time.time - t0 > 0.6f + kn * 2.2f && kn < 8) Cek($"g{kn++}_giris"); enYan = Mathf.Max(enYan, Vector2.Distance(_sanal.GercekKonum, _pist.Orta[_pist.EnYakin(_sanal.GercekKonum)])); yield return null; }
                var fr = _sanal.GercekKonum - _pist.Orta[0]; var t1 = _pist.TegetS(0f);
                Debug.Log($"[HizliOyun] giris {bas0}: {(_oyun.Yanas == null ? "tamam" : "OLMADI")} {Time.time - t0:0.0} sn, ileri {Vector2.Dot(fr, t1) * 100f:0} cm, yan {Vector2.Dot(fr, new Vector2(t1.y, -t1.x)) * 100f:0} cm, aci {Mathf.DeltaAngle(_pist.YawS(0f), _kaynak.YawDerece):0.0}, pistten en cok {enYan * 100f:0} cm");
                yield return new WaitForSeconds(0.4f); Cek("g9_cizgide"); if (_tek.Contains("giris")) { yield return new WaitForSeconds(0.5f); Cik(); yield break; }
            }
            StartCoroutine(EngelCek());
            bool video = _tek.Contains("video");
            bool nitro = false, engel = false, gecti = false, kivilcim = false;
            StartCoroutine(BurunSay());
            _oyun.Oldu += (o, _) => { nitro |= o == Olay.Nitro; engel |= o == Olay.Engel; gecti |= o == Olay.Gecti; kivilcim |= o == Olay.KivilcimDoldu; };
            IEnumerator Bekleyip(Func<bool> f, float ek, string ad) { while (!f()) yield return null; yield return new WaitForSeconds(ek); Cek(ad); }
            StartCoroutine(Bekleyip(() => nitro, 0.35f, "e1_nitro"));
            StartCoroutine(Bekleyip(() => engel, 0.3f, "e2_engel"));
            StartCoroutine(Bekleyip(() => gecti, 0.2f, "e3_gecti"));
            StartCoroutine(Bekleyip(() => kivilcim, 0.05f, "e4_kivilcim"));
            yield return new WaitForSeconds(1.2f);
            Cek("y00");
            foreach (int t in video ? new[] { 1, 3, 8 } : new[] { 1, 3, 8, 14, 20, 30, 45, 60 })
            {
                while (_oyun.Saat < t) yield return null;
                Cek($"y{t:00}");
            }
            if (video) { yield return Videola(900); Cik(); yield break; }
            float enKotu = 0f, bas = Time.unscaledTime; int kare = 0; var sureler = new List<float>();
            while (_oyun.Durum != YarisDurumu.Bitti) { sureler.Add(Time.unscaledDeltaTime); enKotu = Mathf.Max(enKotu, Time.unscaledDeltaTime); kare++; yield return null; }
            sureler.Sort();
            YarisYaz("yaris");
            Debug.Log($"[HizliOyun] kare {kare / (Time.unscaledTime - bas):0}/sn, en yavas %5 {sureler[(int)(sureler.Count * 0.95f)] * 1000f:0.0} ms, en kotu {enKotu * 1000f:0} ms, " + _akisOlcer.Yaz());
            yield return new WaitForSeconds(0.5f);
            Cek("z1_bitis");
            yield return Ekranda(Ekran.Sonuc);
            Cek("z2_sonuc");
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log($"[HizliOyun] bitisten sonra robot cizgiden {(_oyun.Oto.S - _oyun.Toplam) * 100f:0} cm uzakta durdu");
            Gec(() => OdulGoster(YarisBaslat));
            yield return Ekranda(Ekran.Odul);
            yield return new WaitForSecondsRealtime(0.6f); Cek("z3_odul");
            yield return new WaitForSecondsRealtime(0.4f);
            _ekranlar.OdulSec(1);
            yield return new WaitForSecondsRealtime(0.8f); Cek("z4_secildi");
            yield return new WaitForSecondsRealtime(0.4f);
            Gec(AnaGoster);
            yield return Ekranda(Ekran.Ana);
            yield return new WaitForSecondsRealtime(0.5f); Cek("z5_ana");
            yield return new WaitForSecondsRealtime(0.4f);
            Cik();
        }

        int DenemeTohum;

        /// <summary>Her engel türüne yaklaşırken bir kare, rampada, yıldızda ve çarpmada bir kare.</summary>
        IEnumerator EngelCek()
        {
            var gorulen = new HashSet<string>(); string iste = null; float an = 0f; var say = new Dictionary<string, int>();
            _oyun.Oldu += (o, v) =>
            {
                string ad = o == Olay.Kalkis || o == Olay.Yildiz || o == Olay.YildizCarpti || o == Olay.RakipKaydi || o == Olay.YagmurAltin ? o.ToString() : o == Olay.Engel ? "vur_" + _oyun.Turler[(int)v] : null; if (ad == null) return;
                say.TryGetValue(ad, out int n); say[ad] = n + 1; if (iste == null && gorulen.Add(ad)) { iste = ad; an = Time.time + (o == Olay.Kalkis ? 0.45f : 0.22f); }
            };
            while (_oyun != null && _oyun.Durum != YarisDurumu.Bitti)
            {
                yield return null;
                if (iste != null && Time.time > an) { Cek("k_" + iste); iste = null; continue; }
                if (iste != null || _oyun.Durum != YarisDurumu.Yaris) continue;
                for (int i = 0; i < _oyun.Engeller.Length; i++) { float f = Mathf.Repeat(_oyun.Engeller[i].s - _oyun.Oyuncu.S, _pist.Boy); if (f > 0.35f && f < 0.6f && gorulen.Add("n_" + _oyun.Turler[i])) { Cek("n_" + _oyun.Turler[i]); break; } }
                if (_oyun.Rampa >= 0f) { float f = Mathf.Repeat(_oyun.Rampa - _oyun.Oyuncu.S, _pist.Boy); if (f > 0.35f && f < 0.6f && gorulen.Add("n_Rampa")) Cek("n_Rampa"); }
            }
            var l = new List<string>(); foreach (var kv in say) l.Add(kv.Key + " x" + kv.Value); Debug.Log("[HizliOyun] olaylar: " + string.Join(", ", l) + " | turler " + string.Join(" ", _oyun.Turler) + $" | rampa {_oyun.Rampa:0.0} m");
        }

        void YarisYaz(string ad)
        {
            var fark = new List<string>();
            foreach (var h in _oyun.Hayaletler) fark.Add($"{h.Ad} {h.Kayit.sure:0.0}");
            Debug.Log($"[HizliOyun] {ad}: {_kisi.ad} sure {_oyun.Saat:0.0}, tur {_oyun.TurSayisi}, sira {_oyun.Sira}, altin {_oyun.ToplananAltin}, carpma {_oyun.CarpmaSayisi}, tamam {_oyun.Tamamladi}, hayalet [{string.Join(", ", fark)}], kasa {_kisi.para}");
        }

        /// <summary>Saniyede 60 kare jpg. Akıcılık tools/hizli_oyun/video_akis.py ile ölçülür.</summary>
        IEnumerator Videola(int adet)
        {
            string yer = Path.Combine(_klasor, "kare"); Directory.CreateDirectory(yer);
            Time.captureFramerate = 60;
            for (int i = 0; i < adet; i++)
            {
                yield return new WaitForEndOfFrame();
                var t = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(yer, $"k{i:0000}.jpg"), t.EncodeToJPG(88));
                Destroy(t);
            }
            Time.captureFramerate = 0;
        }

        // ---------------------------------------------------------------- keşif: dört şekil
        void KesifHazirla(int sekil)
        {
            var yol = Deneme.CizTuru(Deneme.Sekiller[sekil].kose, false);
            Vector2 a = yol[0], b = a;
            foreach (var p in yol) { a = Vector2.Min(a, p); b = Vector2.Max(b, p); }
            var (yer, yaw) = KesifOyuncusu.Baslangic(yol);
            a = Vector2.Min(a, yer); b = Vector2.Max(b, yer);
            PistSil();
            SanalKur(null, (a + b) * 0.5f, (b - a) * 0.5f, yer, yaw);
            _kesifBot = new KesifOyuncusu(yol);
        }

        IEnumerator AdGir(string ad, string goruntu)
        {
            yield return Ekranda(Ekran.Ad);
            _ekranlar.AdKoy(ad);
            yield return new WaitForSecondsRealtime(0.4f);
            if (goruntu != null) { Cek(goruntu); yield return new WaitForSecondsRealtime(0.3f); }
            _ekranlar.AdTamamla();
        }

        IEnumerator KesifDene()
        {
            bool tekSekil = false; foreach (char c in _tek) tekSekil |= char.IsDigit(c);
            for (int i = tekSekil ? Sekil : 0; i < (tekSekil ? Sekil + 1 : Deneme.Sekiller.Length); i++)
            {
                KesifHazirla(i);
                AnaGoster();
                yield return new WaitForSecondsRealtime(0.5f);
                if (i == 0 || tekSekil) { Cek("k0_ana"); yield return new WaitForSecondsRealtime(0.3f); }
                Gec(() => KesifBaslat(true));
                yield return Ekranda(Ekran.Kesif);
                yield return new WaitForSeconds(0.4f); Cek($"k{i}_1_kapi");
                float bas = Time.time; bool orta = false, don = false;
                while (_ekran == Ekran.Kesif && _kesif != null && _kesif.Durum <= KesifDurumu.Surus && Time.time - bas < 120f)
                {
                    if (!orta && _kesif.Boy > 3.4f) { orta = true; Cek($"k{i}_2_yol"); yield return null; _bakis.Ayarla(150f); yield return new WaitForSeconds(0.35f); Cek($"k{i}_2_iz"); yield return null; _bakis.Ayarla(0f); }
                    if (!don && _kesif.KapiyaDon) { don = true; yield return new WaitForSeconds(0.5f); Cek($"k{i}_3_don"); }
                    yield return null;
                }
                Debug.Log($"[HizliOyun] kesif {Deneme.Sekiller[i].ad}: {_kesif?.Durum}, {Time.time - bas:0} sn, yol {_kesif?.Boy:0.0} m, pist {(_kesif?.Pist != null ? _kesif.Pist.Boy : 0f):0.0} m {_kesif?.Hata}");
                yield return new WaitForSeconds(0.35f); Cek($"k{i}_4_kalkis");
                yield return new WaitForSeconds(1.1f); Cek($"k{i}_5_hazir");
                yield return AdGir("Kâşif " + (i + 1), $"k{i}_6_ad");
                yield return Ekranda(Ekran.Yaris);
                while (_oyun.Saat < 4f) yield return null;
                Cek($"k{i}_7_yaris");
                yield return new WaitForSecondsRealtime(0.3f);
                DunyaTemizle();
            }
            Cik();
        }

        // ---------------------------------------------------------------- hayalet: üç yarış arka arkaya
        IEnumerator HayaletDene()
        {
            HazirPist(Sekil);
            AnaGoster();
            var kim = new[] { ("Ahmet", DenemeOyuncusu.Tip.Gaz), ("Mehmet", DenemeOyuncusu.Tip.Iyi), ("ahmet", DenemeOyuncusu.Tip.Orta) };
            for (int i = 0; i < kim.Length; i++)
            {
                _bot = new DenemeOyuncusu(kim[i].Item2);
                AdSec(false);
                yield return AdGir(kim[i].Item1, $"h{i}_0_ad");
                yield return Ekranda(Ekran.Yaris);
                foreach (int t in new[] { 2, 6, 20, 50 })
                {
                    while (_oyun.Saat < t && _oyun.Durum != YarisDurumu.Bitti) yield return null;
                    Cek($"h{i}_{t:00}");
                }
                while (_oyun.Durum != YarisDurumu.Bitti) yield return null;
                YarisYaz($"hayalet{i}");
                yield return new WaitForSeconds(0.2f); Cek($"h{i}_90_bitis");
                yield return Ekranda(Ekran.Sonuc);
                Cek($"h{i}_95_sonuc");
                yield return new WaitForSecondsRealtime(0.4f);
                Gec(AnaGoster);
                yield return Ekranda(Ekran.Ana);
            }
            Cek("h9_ana");
            yield return new WaitForSecondsRealtime(0.3f);
            // uygulama kapanıp açılmış gibi: kayıtlar diskten okunur
            var yeni = new Kayitlar(Path.Combine(_klasor, "kayit")) { Sanal = true };
            Debug.Log($"[HizliOyun] diskten: pist {(yeni.PistOku() != null ? yeni.PistOku().pistId : "yok")}, hayalet {yeni.Hayaletler(_pist.Id, YarisOyunu.TurHesapla(_pist)).Count}, ahmet kasa {yeni.Varsa("AHMET")?.para}");
            Gec(GosteriBaslat);
            yield return Ekranda(Ekran.Gosteri);
            yield return new WaitForSeconds(6f); Cek("h9_gosteri");
            yield return new WaitForSecondsRealtime(0.4f);
            Cik();
        }

        // ---------------------------------------------------------------- yakala (safari)
        /// <summary>Serbest sürüş: oyuncu gibi en yakın oyuncağa ya da yaratığa sürer, yere dokunur, işaret kaybolur, yarıda biter.</summary>
        static string Arg(string ad, string yoksa) { string s = System.Environment.GetEnvironmentVariable(ad); return string.IsNullOrEmpty(s) ? yoksa : s; }

        IEnumerator SerbestDene()
        {
            if (_tek.Contains("pistsiz")) SanalKur(null, Vector2.zero, new Vector2(2.1f, 1.8f), new Vector2(-1.6f, -1.4f), 35f); else HazirPist(Sekil);
            _kisi = _kayit.Bul("Gezgin"); _kisi.takili.top = Arg("AROBOT_DENEME_TOP", "plaj"); int para0 = _kisi.para;
            AnaGoster(); yield return new WaitForSeconds(0.8f); Cek("s00_ana"); yield return null;
            Gec(SerbestBaslat); yield return Ekranda(Ekran.Serbest);
            float bas = Time.time, enYakin = 9f, yol = 0f; Vector2 y0 = _sanal.GercekKonum; int kare = 0, cek = 0; var olay = new Dictionary<string, int>(); var sureler = new List<float>();
            _deneme = () => SerbestBot();
            while (_park == null) yield return null;
            var eski = _park.Kazandi; string bekleyen = null; float cekAn = 0f;
            _park.Kazandi = (p, yer, yazi, f) => { eski(p, yer, yazi, f); if (string.IsNullOrEmpty(yazi)) return; olay.TryGetValue(yazi, out int n); olay[yazi] = n + 1; if (n == 0 && bekleyen == null) { bekleyen = "s2_" + yazi.Trim('!').Replace(' ', '_').Replace("İ", "I").Replace("Ü", "U"); cekAn = Time.time + 0.45f; } };
            var an = new[] { 0.7f, 1.5f, 3f, 5f, 8f, 12f, 17f, 23f, 30f, 38f, 47f, 57f, 68f, 80f };
            while (Time.time - bas < 85f)
            {
                yield return null; kare++; sureler.Add(Time.unscaledDeltaTime);
                yol += Vector2.Distance(y0, _sanal.GercekKonum); y0 = _sanal.GercekKonum; var o = _sanal.Oda.Value;
                enYakin = Mathf.Min(enYakin, Mathf.Min(Mathf.Min(y0.x - o.xMin, o.xMax - y0.x), Mathf.Min(y0.y - o.yMin, o.yMax - y0.y)));
                if (bekleyen != null && Time.time > cekAn) { Cek(bekleyen); bekleyen = null; }
                else if (cek < an.Length && Time.time - bas > an[cek]) Cek($"s1_{an[cek++]:00}");
                if (cek == 6 && Time.time - bas > 13f && olay.Count < 90) { cek++; for (int i = 0; i < 3; i++) _park.Dokun(new Vector3(_goz.Konum.x, 0f, _goz.Konum.y) + Quaternion.Euler(0f, _goz.Yaw - 25f + i * 25f, 0f) * Vector3.forward * (0.95f + 0.1f * i)); yield return new WaitForSeconds(0.7f); Cek("s3_dokun"); }
            }
            sureler.Sort(); var l = new List<string>(); foreach (var kv in olay) l.Add(kv.Key + " x" + kv.Value);
            Debug.Log($"[HizliOyun] serbest: yol {yol:0.0} m, duvara en yakin {enYakin * 100f:0} cm, cimen {_park.Cimen.Alan * 0.01f:0.0} m2, bitki {_park.BitkiSayisi}, suru {_park.Suru}, para {_serbestPara}, olaylar [{string.Join(", ", l)}], kare {sureler[sureler.Count / 2] * 1000f:0.0} ms, en yavas %5 {sureler[(int)(sureler.Count * 0.95f)] * 1000f:0.0} ms");
            // sağa dönerken GAZ bırakılınca bakış yerinde kalır
            for (int tek = 0; tek < 2; tek++)
            {
                float yn = tek == 0 ? 1f : -1f; _deneme = () => new Girdi { Gaz = true, Cubuk = yn }; yield return new WaitForSeconds(1.2f); _deneme = () => default; yield return null; yield return null;
                float b0 = _goz.Yaw, az = 0f, cok = 0f, z0 = Time.time; while (Time.time - z0 < 1.5f) { float e = Mathf.DeltaAngle(b0, _goz.Yaw); az = Mathf.Min(az, e); cok = Mathf.Max(cok, e); yield return null; }
                Debug.Log($"[HizliOyun] serbest birakinca bakis: {az:0.0} .. {cok:0.0} derece (cubuk {yn:0})");
            }
            // gaz bırakılınca robot durur
            _deneme = () => default; yield return new WaitForSeconds(1.2f); Vector2 d0 = _sanal.GercekKonum; yield return new WaitForSeconds(1f); Debug.Log($"[HizliOyun] serbest gaz birakildi: 1 sn'de {Vector2.Distance(d0, _sanal.GercekKonum) * 100f:0.0} cm");
            _bakis.Ayarla(100f); yield return null; yield return null; Cek("s4_yana"); yield return null; _bakis.Ayarla(0f);
            _sanal.IsaretYok = true; yield return new WaitForSeconds(5f); Debug.Log($"[HizliOyun] serbest kor: park {(_park.gameObject.activeSelf ? "GORUNUYOR" : "gizli")}, pist {(_pistAgi != null && _pistAgi.gameObject.activeSelf ? "GORUNUYOR" : "gizli")}"); Cek("s5_kor");
            _sanal.IsaretYok = false; yield return new WaitForSeconds(2f); Debug.Log($"[HizliOyun] serbest isaret gelince: park {(_park.gameObject.activeSelf ? "gorunuyor" : "GIZLI")}");
            int kazanc = _serbestPara; SerbestBitir(); yield return new WaitForSeconds(1.1f); Cek("s6_final"); yield return Ekranda(Ekran.Ana);
            Debug.Log($"[HizliOyun] serbest bitti: {para0} + {kazanc} = {_kayit.Bul("Gezgin").para}, robot {_kaynak.Hiz:0.00}, park {(_park == null ? "silindi" : "KALDI")}, pist {(_pistAgi == null ? "yok" : _pistAgi.gameObject.activeSelf ? "gorunuyor" : "GIZLI")}");
            yield return new WaitForSecondsRealtime(0.5f); Cik();
        }

        Girdi SerbestBot()
        {
            if (_park == null || _serbest == null) return new Girdi { Gaz = true };
            var h = _park.DenemeHedefi(_goz.Konum, _goz.Yaw); var f = h - _goz.Konum;
            var o = _sanal.Oda.Value; if (!h.Equals(Vector2.zero) && f.magnitude < 0.05f) f = o.center - _goz.Konum;
            if (h == Vector2.zero || _kaynak.OnKapali) f = o.center - _goz.Konum + new Vector2(0.4f, 0.2f);
            float a = Mathf.DeltaAngle(_serbest.YonVar ? _serbest.Yon : _goz.Yaw, Mathf.Atan2(f.x, f.y) * Mathf.Rad2Deg);
            return new Girdi { Gaz = true, Cubuk = Mathf.Clamp(a / 30f, -1f, 1f), Nitro = Mathf.Repeat(Time.time, 9f) > 7f };
        }

        IEnumerator YakalaDene()
        {
            HazirPist(Sekil);
            _kisi = _kayit.Bul("Avcı"); _kisi.takili.top = Arg("AROBOT_DENEME_TOP", "futbol");
            YakalaBaslat();
            bool atis = false, muk = false, ejder = false; float yol = 0f, enYan = 0f; int on = 0, yan = 0, arka = 0, yolda = 0; Vector2 y0 = _sanal.GercekKonum;
            _yakala.Oldu += (o, a, _) =>
            {
                muk |= o == Olay.Mukemmel;
                if (o == Olay.YaratikCikti && a != null) { float d = Mathf.Abs(Mathf.DeltaAngle(_goz.Yaw, Mathf.Atan2(a.Yer.x - _goz.Konum.x, a.Yer.y - _goz.Konum.y) * Mathf.Rad2Deg)); if (d < 45f) on++; else if (d < 135f) yan++; else arka++; if (a.Tur.Kisilik != AvKisilik.Ejder && _pist.YolaUzak(a.Yer) < 0f) yolda++; }
                ejder |= o == Olay.YaratikCikti && a != null && a.Tur.Kisilik == AvKisilik.Ejder;
            };
            IEnumerator Bekleyip(Func<bool> f, float ek, string ad) { while (!f()) yield return null; yield return new WaitForSeconds(ek); Cek(ad); }
            StartCoroutine(Bekleyip(() => { atis |= _toplar.Count > 0; return atis; }, 0.18f, "a0_top"));
            StartCoroutine(Bekleyip(() => muk, 0.12f, "a1_mukemmel"));
            StartCoroutine(Bekleyip(() => ejder, 0.8f, "a3_ejder"));
            int i = 0; var an = new[] { 86f, 75f, 55f, 35f, 12f };
            while (!_yakala.Bitti)
            {
                if (i < an.Length && _yakala.Kalan < an[i]) Cek($"a{10 + i++}");
                yol += Vector2.Distance(y0, _sanal.GercekKonum); y0 = _sanal.GercekKonum; if (!_yakala.Oto.UcDonusu) enYan = Mathf.Max(enYan, Mathf.Abs(_yakala.Oto.Yan));
                yield return null;
            }
            Debug.Log($"[HizliOyun] yakala: {_yakala.Yakalananlar.Count} yaratik, {_yakala.Para} para, atis {atis}, ejder {ejder}, robot {yol:0.0} m gitti, orta cizgiden en cok {enYan * 100f:0} cm, cikis yeri on {on}, yan {yan}, arka {arka}, yolun ustunde {yolda}");
            yield return Ekranda(Ekran.Sonuc);
            yield return new WaitForSecondsRealtime(2f); Cek("a20_sonuc");
            yield return new WaitForSecondsRealtime(0.4f);
            Gec(() => OdulGoster(YakalaBaslat));
            yield return Ekranda(Ekran.Odul);
            yield return new WaitForSecondsRealtime(0.6f); Cek("a21_odul");
            yield return new WaitForSecondsRealtime(0.4f);
            Cik();
        }

        // ---------------------------------------------------------------- garaj
        /// <summary>Bütün gövde, sürücü ve şapka eşleşmeleri tek bakışta: önden ve arkadan (eslesme_*.png).</summary>
        IEnumerator EslesmeDene()
        {
            var surucu = Esya.Hepsi.FindAll(e => e.Yuva == "surucu").ConvertAll(e => e.Id);
            var sapka = Esya.Hepsi.FindAll(e => e.Yuva == "sapka" && e.Id != "").ConvertAll(e => e.Id);
            IEnumerator Yaz(string ad, List<Takili> l, float don)
            {
                var p = Portre.Kur(varliklar, l.Count, 300);
                for (int i = 0; i < l.Count; i++) p.Araba(i, l[i]);
                foreach (var a in p.GetComponentsInChildren<Araba>()) a.transform.localRotation = Quaternion.Euler(0f, don, 0f);
                yield return new WaitForSecondsRealtime(0.6f);
                var k = p.GetComponentInChildren<Camera>(); k.Render();
                var rt = k.targetTexture; var once = RenderTexture.active; RenderTexture.active = rt;
                var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                RenderTexture.active = once; File.WriteAllBytes(Path.Combine(_klasor, ad + ".png"), t.EncodeToPNG());
                Destroy(t); Destroy(p.gameObject); yield return null;
            }
            for (int a = 0; a < 5; a++)
                for (int b = 0; b < surucu.Count; b += 11)
                {
                    var l = surucu.GetRange(b, Mathf.Min(11, surucu.Count - b)).ConvertAll(s => new Takili { araba = a, surucu = s });
                    yield return Yaz($"eslesme_{a}_{b / 11}_on", l, 145f); yield return Yaz($"eslesme_{a}_{b / 11}_arka", l, 20f);
                }
            foreach (string s in new[] { "Cactus", "Panda", "Alien_Tall", "Bat", "Crab", "Deer" }) yield return Yaz("sapka_" + s, sapka.ConvertAll(x => new Takili { araba = 3, surucu = s, sapka = x }), 145f);
            string[] neon = { "", "mavi", "pembe", "yesil", "mor", "altin", "gokkusagi", "mavi", "pembe", "altin" };
            var hepsi = new List<Takili>(); for (int i = 0; i < 10; i++) hepsi.Add(new Takili { araba = i, surucu = surucu[i], neon = neon[i] });
            yield return Yaz("arabalar", hepsi, 145f);
            Cik();
        }

        /// <summary>Hızlandırıcının mavi ışığı, yeni izler ve neon oyunda. Sonra yana ve arkaya bakış: rakipler görünüyor mu.</summary>
        IEnumerator HizlandiriciDene()
        {
            HazirPist(Sekil);
            string[] iz = { "baloncuk", "kar", "nota", "simsek", "alev" }; int say = 0;
            foreach (string z in iz)
            {
                _kisi = _kayit.Bul("Elif"); _kisi.takili = new Takili { araba = 5 + say, surucu = new[] { "Penguin", "Skull", "Ghost", "Deer", "Cthulhu" }[say], iz = z, neon = new[] { "pembe", "mavi", "gokkusagi", "yesil", "altin" }[say], sapka = new[] { "kovboy", "viking", "sihirbaz", "", "hale" }[say] };
                Gec(YarisBaslat); yield return new WaitForSecondsRealtime(0.6f);
                yield return Ekranda(Ekran.Yaris);
                Debug.Log($"[HizliOyun] dizilis {say}: engel {string.Join(" ", Array.ConvertAll(_oyun.Engeller, e => $"{e.s:0.0}/{e.d:0.00}"))} serit {string.Join(" ", Array.ConvertAll(_oyun.Seritler, e => $"{e.s:0.0}/{e.d:0.00}"))}");
                while (_oyun.Saat < 3f) yield return null;
                Cek($"h{say}_surus");
                float t0 = Time.realtimeSinceStartup;
                while (_oyun.SeritIsik < 0.99f && Time.realtimeSinceStartup - t0 < 14f) yield return null;
                float b = _oyun.Saat; yield return new WaitForSeconds(0.7f); Cek($"h{say}_mavi");
                while (_oyun.SeritIsik > 0f) yield return null;
                Debug.Log($"[HizliOyun] hizlandirici {_oyun.Saat - b:0.0} sn surdu");
                if (say == 0)
                    foreach (int yon in new[] { 90, -90, 150, 180 })
                    {
                        for (int k = 0; k < 40; k++) { _bakis.Ayarla(yon); yield return null; }
                        Cek($"h_bakis_{yon}");
                        Debug.Log($"[HizliOyun] bakis {yon}: rakip farki {string.Join(" ", Array.ConvertAll(_oyun.Herkes, h => $"{h.S - _oyun.Oto.S:0.0}"))}");
                    }
                say++;
            }
            Cik();
        }

        /// <summary>Oyuna giriş: ilk oyuncu, garajda sürücü seçme, geri dönme, kaydolma, sonra ad yazmadan yeniden oynama ve yeni oyuncu.</summary>
        IEnumerator GirisDene()
        {
            BasmaTepkisi Bul(string ad) => Array.Find(FindObjectsByType<BasmaTepkisi>(FindObjectsSortMode.None), x => x.isActiveAndEnabled && Array.Exists(x.GetComponentsInChildren<UnityEngine.UI.Text>(), t => t.text == Parca.Cevir(ad)));
            WaitForSecondsRealtime B(float s) => new WaitForSecondsRealtime(s);
            HazirPist(Sekil); AnaGoster(); yield return B(0.6f); Cek("a00_ana"); yield return B(0.2f);
            _ekranlar.Ana(true, new List<(string, float)> { ("Muhammed A", 77f), ("Ayşe", 81.4f), ("Zeynep", 92.3f) }, () => "Robot hazır, 6 işaret biliniyor", null, null, null, () => { }, null, () => { }, null, () => new OdaBilgisi { ad = "Muhammed A", sayi = 1 }, () => { }); yield return B(0.5f); Cek("a01_dolu"); yield return B(0.2f);
            _ekranlar.Ana(false, new List<(string, float)>(), () => "Robot aranıyor", null, null, null, null, null, () => { }, null, () => null, () => { }); yield return B(0.5f); Cek("a02_bos"); yield return B(0.2f);
            AdSec(false); yield return Ekranda(Ekran.Ad); yield return B(0.6f); Cek("a0_ilk"); yield return B(0.2f);
            _ekranlar.AdKoy("Ayşe"); yield return B(0.3f); Bul("GARAJ").Bas(); yield return Ekranda(Ekran.Garaj); yield return B(0.6f); Cek("a1_garaj"); yield return B(0.2f);
            EsyaBas(Esya.Hepsi.Find(e => e.Anahtar == "surucu:Panda"), () => { }); yield return B(0.2f);
            string taslak = _kisi.takili.surucu;
            AdCiz(false, "Ayşe", _kisi.takili); yield return B(0.6f); Cek("a2_donus"); yield return B(0.2f);
            _ekranlar.AdTamamla(); yield return Ekranda(Ekran.Yaris); yield return B(0.5f);
            Debug.Log($"[HizliOyun] giris: yeni oyuncu {_kisi.ad}, surucu {taslak} > {_kisi.takili.surucu}, kayitli {_kayit.Varsa("Ayşe") != null}");
            foreach (var (ad, araba, surucu, para) in new[] { ("Mehmet", 3, "Mushroom", 240), ("Zeynep", 2, "Panda", 1120) }) { var k = _kayit.Bul(ad); k.para = para; k.takili = new Takili { araba = araba, surucu = surucu }; k.son = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - para; }
            Gec(AnaGoster); yield return Ekranda(Ekran.Ana); yield return B(0.5f);
            AdSec(true); yield return Ekranda(Ekran.Ad); yield return B(0.6f); Cek("a3_tekrar"); yield return B(0.2f);
            Bul("Zeynep").Bas(); yield return B(0.5f); Cek("a4_zeynep"); yield return B(0.2f);
            Bul("Yeni oyuncu").Bas(); yield return B(0.5f); Cek("a5_yeni"); yield return B(0.2f);
            Bul("Ayşe").Bas(); yield return B(0.2f); _ekranlar.AdTamamla(); yield return Ekranda(Ekran.Yakala); yield return B(0.3f);
            Debug.Log($"[HizliOyun] giris: ikinci oyun {_kisi.ad}, surucu {_kisi.takili.surucu}, son oynayanlar {string.Join(", ", _kayit.SonOynayanlar(3))}");
            Cik();
        }

        IEnumerator GarajDene()
        {
            HazirPist(Sekil);
            _kisi = _kayit.Bul("Elif"); _kisi.para = 1490; _kisi.yakalanan.AddRange(new[] { "Alien", "Pig", "YellowDragon", "Crab" });
            _garajYuva = 0;
            GarajGoster(AnaGoster);
            for (int i = 0; i < Esya.Yuvalar.Length; i++)
            {
                _garajYuva = i; GarajCiz("", AnaGoster);
                yield return new WaitForSecondsRealtime(0.5f); Cek("g" + i);
                yield return new WaitForSecondsRealtime(0.3f);
            }
            foreach (string s in new[] { "araba:2", "surucu:Alien", "iz:gokkusagi", "neon:pembe", "sapka:parti", "top:basketbol", "korna:EF_EZGI1", "araba:4" })
            {
                _garajYuva = Array.IndexOf(Esya.Yuvalar, s.Split(':')[0]);
                EsyaBas(Esya.Hepsi.Find(e => e.Anahtar == s), AnaGoster);
            }
            yield return new WaitForSecondsRealtime(0.5f); Cek("g8_alindi");
            Debug.Log($"[HizliOyun] garaj: para {_kisi.para}, takili {JsonUtility.ToJson(_kisi.takili)}, acik {string.Join(" ", _kisi.acik)}");
            _kisi.takili.sapka = "tac";
            GarajCiz("", AnaGoster);
            yield return new WaitForSecondsRealtime(0.5f); Cek("g9_tac");
            yield return new WaitForSecondsRealtime(0.3f);
            YarisBaslat();
            yield return Ekranda(Ekran.Yaris);
            while (_oyun.Saat < 12f) yield return null;
            Cek("g10_yaris");
            yield return new WaitForSecondsRealtime(0.4f);
            Cik();
        }

        // ---------------------------------------------------------------- ekip kurulumu
        // ---------------------------------------------------------------- oyun içi AYARLAR, yana bakış, jiroskop, safaride dönüş, robotu kapat düğmesi
        /// <summary>İşaretler kaybolunca: 1,5 sn sonra yavaşlar, 4 sn sonra oyun ve süre durur, GAZ ile elle sürülür, işaret gelince sürer.</summary>
        IEnumerator KorDene()
        {
            float Saat() => _oyun != null ? _oyun.Saat : _yakala != null ? _yakala.Kalan : _kesif.Boy;
            IEnumerator Kor(string ad)
            {
                float v0 = _kaynak.Hiz; _sanal.IsaretYok = true;
                yield return new WaitForSeconds(3f); float v1 = _kaynak.Hiz;
                yield return new WaitForSeconds(2f); float s1 = Saat(); Vector2 y1 = _sanal.GercekKonum; Cek("kor_" + ad);
                yield return new WaitForSeconds(2f); float s2 = Saat(), yol = Vector2.Distance(y1, _sanal.GercekKonum); bool pist = _pistAgi != null && _pistAgi.gameObject.activeSelf;
                _sanal.IsaretYok = false; yield return new WaitForSeconds(0.3f); Cek("kor_" + ad + "_bulundu"); yield return new WaitForSeconds(2f);
                Debug.Log($"[HizliOyun] kor {ad}: hiz {v0:0.00}, 3 sn sonra {v1:0.00}, durunca sure {(Mathf.Abs(s2 - s1) < 0.001f ? "durdu" : "YURUDU")}, elle {yol * 100f:0} cm gitti, pist {(pist ? "GORUNUYOR" : "gizli")}, isaret gelince sure {(Mathf.Abs(Saat() - s2) > 0.01f ? "yurudu" : "DURUYOR")}, pist {(_pistAgi != null && _pistAgi.gameObject.activeSelf ? "var" : "yok")}");
            }
            HazirPist(Sekil); _kisi = _kayit.Bul("Deneme"); YarisBaslat();
            while (_oyun.Saat < 3f) yield return null;
            yield return Kor("yaris");
            _deneme = BotKarar;
            Gec(YakalaBaslat); yield return Ekranda(Ekran.Yakala); while (!_yakala.Basladi) yield return null;
            yield return new WaitForSeconds(3f); yield return Kor("safari");
            // çevrede hiç açık yer bilinmiyorsa da oyun sürer, yaratıklar robotun gideceği yolun üstünde çıkar
            Gec(YakalaBaslat); yield return Ekranda(Ekran.Yakala); _yakala.Acik = _ => false; while (!_yakala.Basladi) yield return null;
            float s0 = Saat(); yield return new WaitForSeconds(5f); Cek("kor_safari_kapali"); yield return null;
            Debug.Log($"[HizliOyun] safari acik yer yok: sure {(Saat() < s0 - 3f ? "yuruyor" : "DURDU")}, yaratik {(_av.Count > 0 ? "var" : "YOK")}");
            _deneme = BotKarar; KesifHazirla(0); Gec(() => KesifBaslat(true)); yield return Ekranda(Ekran.Kesif);
            while (_kesif.Durum != KesifDurumu.Surus || _kesif.Boy < 1f) yield return null;
            yield return Kor("kesif");
            yield return new WaitForSecondsRealtime(0.4f); Cik();
        }

        IEnumerator CikisDene()
        {
            BasmaTepkisi Bul(string ad) => System.Array.Find(FindObjectsByType<BasmaTepkisi>(FindObjectsSortMode.None), x => x.isActiveAndEnabled && x.GetComponentInChildren<UnityEngine.UI.Text>()?.text == ad);
            IEnumerator Cikar(Kumanda k, string ad, Ekran nereye)
            {
                float Saat() => _oyun != null ? _oyun.Saat : _yakala != null ? _yakala.Kalan : _kesif != null ? _kesif.Boy : 0f;
                Bul("AYARLAR").Bas(); yield return new WaitForSecondsRealtime(0.4f);
                float s0 = Saat(); Vector2 y0 = _kaynak.Konum; int ses = Ayarlar.SesDuzey; Cek("c_" + ad + "_ayar");
                yield return new WaitForSecondsRealtime(1f);
                bool durdu = Mathf.Abs(Saat() - s0) < 0.001f; float kaydi = Vector2.Distance(y0, _kaynak.Konum);
                Bul("SÜRÜŞ").Bas(); yield return new WaitForSecondsRealtime(0.2f); Cek("c_" + ad + "_surus"); yield return new WaitForSecondsRealtime(0.2f); Bul("GENEL").Bas(); yield return null; Bul("Kapalı")?.Bas(); yield return new WaitForSecondsRealtime(0.2f); Cek("c_" + ad + "_ses");
                int yeni = Ayarlar.SesDuzey; Ayarlar.SesSec(ses); _ayarSekme = 0; EkipCiz(); yield return null;
                Bul("DEVAM ET").Bas(); yield return new WaitForSecondsRealtime(1f);
                Debug.Log($"[HizliOyun] ayar {ad}: ekran {_ekran}, sure durdu {durdu}, robot {kaydi * 100f:0} cm kaydi, ses {ses}>{yeni}, devam edince sure {(Mathf.Abs(Saat() - s0) > 0.001f ? "yurudu" : "DURUYOR")}, ayar acik {_oyunAyar}");
                Bul("AYARLAR").Bas(); yield return new WaitForSecondsRealtime(0.3f); Bul("ANA MENÜ").Bas(); yield return Ekranda(nereye);
                Debug.Log($"[HizliOyun] ayar {ad}: ana menu dugmesi {_ekran}, robot hizi {_kaynak.Hiz:0.00}, ayar acik {_oyunAyar}");
                yield return new WaitForSecondsRealtime(0.4f);
            }
            HazirPist(Sekil); _kisi = _kayit.Bul("Deneme");
            YarisBaslat();
            while (_oyun.Saat < 3f) yield return null;
            float en = 0f; for (int i = 0; i < 30; i++) { _bakis.JiroDene(80f, true, 1f / 60f); _bakis.Guncelle(1f / 60f, Vector2.zero, true); en = Mathf.Max(en, _bakis.EkYaw); }
            Cek("c_jiro_yana"); yield return null;
            for (int i = 0; i < 30; i++) { _bakis.JiroDene(-80f, true, 1f / 60f); _bakis.Guncelle(1f / 60f, Vector2.zero, true); }
            for (int i = 0; i < 20; i++) _bakis.Guncelle(1f / 60f, Vector2.zero, true);
            Debug.Log($"[HizliOyun] jiroskop: telefon 40 derece dondu, bakis {en:0}, geri gelince {_bakis.EkYaw:0.0}");
            foreach (int a in new[] { 60, 170, -90 }) { _bakis.Ayarla(a); yield return null; Cek("c_bakis_" + a); yield return new WaitForSecondsRealtime(0.1f); }
            yield return Cikar(_hud.Kumanda, "yaris", Ekran.Ana);

            Gec(YakalaBaslat); yield return Ekranda(Ekran.Yakala);
            while (!_yakala.Basladi) yield return null;
            yield return new WaitForSeconds(1.5f);
            // elle bakış: 170 derece dön, ekranda av yokken bırak, kendiliğinden öne gelmeli. Hedefsiz top bakılan yöne gitmeli
            _deneme = () => default; _yakala.Acik = _ => false; _yakala.Avlar.Clear(); foreach (var g in _av) Destroy(g.gameObject); _av.Clear(); foreach (var t in _toplar) Destroy(t.gameObject); _toplar.Clear(); _yakala.OdaSiniri = null;
            _bakis.Ayarla(170f); yield return null; yield return null; _deneme = () => new Girdi { AtBasti = _toplar.Count == 0 };
            yield return null; yield return null; _deneme = () => default; yield return new WaitForSeconds(0.25f);
            float topAci = _toplar.Count > 0 ? Mathf.Abs(Mathf.DeltaAngle(kamera.transform.eulerAngles.y, Mathf.Atan2(_toplar[0].transform.position.x - kamera.transform.position.x, _toplar[0].transform.position.z - kamera.transform.position.z) * Mathf.Rad2Deg)) : -1f;
            float e1 = _bakis.EkYaw; Cek("c_safari_arka"); yield return new WaitForSeconds(1f); float e2 = _bakis.EkYaw; yield return new WaitForSeconds(6f);
            Debug.Log($"[HizliOyun] safari bakis: arkaya {e1:0}, 1 sn sonra {e2:0}, 7 sn sonra {_bakis.EkYaw:0}, top bakilan yonden {topAci:0} derece sapti");
            for (int i = 0; i < 120; i++) { _bakis.JiroDene(90f, false, 1f / 60f, true); _bakis.Guncelle(1f / 60f, Vector2.zero, false, true); }
            Debug.Log($"[HizliOyun] safari jiroskop: telefon 180 derece dondu, bakis {_bakis.EkYaw:0}");
            _yakala.Acik = null; _deneme = BotKarar; yield return new WaitForSeconds(1.5f); Cek("c_safari"); yield return Cikar(_yakalaEkran.Kumanda, "safari", Ekran.Ana);

            KesifHazirla(0); Gec(() => KesifBaslat(true)); yield return Ekranda(Ekran.Kesif);
            while (_kesif.Durum != KesifDurumu.Surus || _kesif.Boy < 1f) yield return null;
            Cek("c_kesif"); yield return Cikar(_kesifGorsel.Kumanda, "kesif", Ekran.Ana);
            HazirPist(Sekil); Gec(() => IsinmaBaslat(IsinmaBitti)); yield return Ekranda(Ekran.Yakala); yield return new WaitForSecondsRealtime(0.5f);
            yield return Cikar(_yakalaEkran.Kumanda, "isinma", Ekran.Ana);
            _ayarSekme = 2; EkipGoster(); yield return new WaitForSecondsRealtime(0.4f); Cek("c_ekip");
            yield return new WaitForSecondsRealtime(0.4f);
            Cik();
        }

        // ---------------------------------------------------------------- gamepad ile menüler (sanal kol)
        IEnumerator GamepadDene()
        {
            HazirPist(Sekil);
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;      // deneme penceresi arkada olabilir
            var g = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
            g.MakeCurrent();
            IEnumerator Bas(params UnityEngine.InputSystem.LowLevel.GamepadButton[] t)
            {
                var s = new UnityEngine.InputSystem.LowLevel.GamepadState();
                foreach (var b in t) s = s.WithButton(b);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(g, s);
                yield return new WaitForSecondsRealtime(t.Length > 1 ? 1.8f : 0.1f);
                UnityEngine.InputSystem.InputSystem.QueueStateEvent(g, new UnityEngine.InputSystem.LowLevel.GamepadState());
                yield return new WaitForSecondsRealtime(0.6f);
            }
            AnaGoster(); yield return new WaitForSecondsRealtime(1f);
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.Select, UnityEngine.InputSystem.LowLevel.GamepadButton.Start);
            yield return new WaitForSecondsRealtime(0.5f); Debug.Log("[HizliOyun] gamepad: ekip " + _ekran);
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown); yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown);
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight); Cek("gp0_ekip");
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.East); yield return new WaitForSecondsRealtime(0.5f);
            Debug.Log("[HizliOyun] gamepad: B sonrasi " + _ekran);
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight); Cek("gp1_ana");
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadRight); Cek("gp2_ana_sag");
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadLeft);
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.South); yield return new WaitForSecondsRealtime(0.6f);
            Debug.Log("[HizliOyun] gamepad: A sonrasi " + _ekran); Cek("gp3_ad");
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.DpadDown); Debug.Log("[HizliOyun] gamepad: asagi sonrasi " + _ekran + " " + Time.frameCount); Cek("gp4_ad_secim");
            yield return Bas(UnityEngine.InputSystem.LowLevel.GamepadButton.South); yield return new WaitForSecondsRealtime(0.6f);
            Debug.Log("[HizliOyun] gamepad: ikinci A sonrasi " + _ekran);
            yield return new WaitForSecondsRealtime(2f); Debug.Log($"[HizliOyun] gamepad: {_ekran}, oyuncu {_kisi?.ad}"); Cek("gp5_yaris");
            Cik();
        }

        /// <summary>Ayarların dört sekmesi, sıfırlama, oda ve uydurma ağ listesiyle Wi-Fi ekranı: robot gerekmez, yazılar taşıyor mu diye bakılır.</summary>
        IEnumerator AyarDene()
        {
            HazirPist(Sekil); _kisi = _kayit.Bul("Deneme"); _kayit.KisileriYaz(); _kayit.YakalaEkle("Deneme", 50, 2);
            for (_ayarSekme = 0; _ayarSekme < 4; _ayarSekme++) { EkipGoster(); yield return new WaitForSecondsRealtime(0.6f); Cek("m" + _ayarSekme); yield return new WaitForSecondsRealtime(0.3f); }
            // sıfırlama: ilk basış yalnız sorar, ikinci basış siler. Bu bilgisayarın gerçek ayarları sonda geri konur
            BasmaTepkisi Bul(string ad) => Array.Find(FindObjectsByType<BasmaTepkisi>(FindObjectsSortMode.None), x => x.isActiveAndEnabled && Array.Exists(x.GetComponentsInChildren<UnityEngine.UI.Text>(), t => t.text == Parca.Cevir(ad)));
            var eski = new Dictionary<string, int>(); foreach (string t in Ayarlar.TercihAdlari) if (PlayerPrefs.HasKey(t)) eski[t] = PlayerPrefs.GetInt(t);
            _ayarSekme = 3; EkipGoster(); yield return null;
            foreach (var (ad, soru) in new[] { ("Skorları sil", SilSoru), ("Oyuncuları sil", SilSoru), ("Her şeyi sıfırla", SifirSoru) })
            {
                string Say() => $"oyuncu {(_kayit.Varsa("Deneme") != null ? 1 : 0)}, skor {_kayit.YakalaSkorlari(5).Count}, pist {(_pist != null ? 1 : 0)}";
                string once = Say(); if (ad[0] == 'H') Ayarlar.ZorlukSec(Ayarlar.ZorlukModu.Zor);
                Bul(ad).Bas(); yield return new WaitForSecondsRealtime(0.3f); string sordu = Say(); Cek("r_" + ad.Substring(0, 3)); yield return new WaitForSecondsRealtime(0.2f);
                Bul(soru).Bas(); yield return new WaitForSecondsRealtime(0.3f);
                Debug.Log($"[HizliOyun] sifirla {ad}: once ({once}), sorunca ({sordu}), sonra ({Say()}), zorluk {Ayarlar.Zorluk}");
            }
            Cek("r_bitti"); yield return new WaitForSecondsRealtime(0.2f);
            foreach (string t in Ayarlar.TercihAdlari) if (eski.TryGetValue(t, out int v)) PlayerPrefs.SetInt(t, v); else PlayerPrefs.DeleteKey(t);
            PlayerPrefs.Save(); Ayarlar.DilDene(_tek.Contains("english"));
            AnaGoster(); yield return new WaitForSecondsRealtime(0.6f); Cek("r_ana"); yield return new WaitForSecondsRealtime(0.2f);
            var oyuncular = new List<OdaOyuncu> { new OdaOyuncu { id = 0, ad = "Zeynep", gercekRobot = true } };
            _ekranlar.Oda(true, OdaModu.Yaris, 0, true, oyuncular, "1 / 4", _ => { }, _ => { }, null, null); yield return new WaitForSecondsRealtime(0.5f); Cek("o0"); yield return new WaitForSecondsRealtime(0.2f);
            oyuncular.Add(new OdaOyuncu { id = 1, ad = "Muhammed A" });
            _ekranlar.Oda(true, OdaModu.Serbest, 1, true, oyuncular, "2 / 4", _ => { }, _ => { }, null, null); yield return new WaitForSecondsRealtime(0.5f); Cek("o1"); yield return new WaitForSecondsRealtime(0.2f);
            _ekranlar.Oda(false, OdaModu.Safari, 1, true, oyuncular, "2 / 4", null, null, null, null); yield return new WaitForSecondsRealtime(0.5f); Cek("o2"); yield return new WaitForSecondsRealtime(0.2f);
            _ayarSekme = 0;
            ARaki.Net.PanelStatus.Network Ag(string ad, int sinyal, bool kayitli) => new ARaki.Net.PanelStatus.Network { ssid = ad, sinyal = sinyal, kayitli = kayitli, guvenlik = "WPA2" };
            var st = new ARaki.Net.PanelStatus { mod = "istemci", ag = "Ev", frekans = 5180, aglar = new[] { Ag("Ev", 90, true), Ag("Telefon", 70, false) }, son_hata = "“Telefon” ağına bağlanılamadı. Şifreyi kontrol edip tekrar dene." };
            _ekranlar.Wifi(() => st, () => "", () => false, null, null, null);
            yield return new WaitForSecondsRealtime(0.6f); Cek("w0"); yield return new WaitForSecondsRealtime(0.3f);
            _ekranlar.WifiSec(1, "deneme123"); yield return new WaitForSecondsRealtime(0.6f); Cek("w1");
            yield return new WaitForSecondsRealtime(0.3f);
            _ekranlar.Baglan(() => "telefon", () => "Robot hazır, 6 işaret biliniyor", null, null, null, null); yield return new WaitForSecondsRealtime(0.5f); Cek("b0"); yield return new WaitForSecondsRealtime(0.3f);
            RobotAgiGoster(); _bagMesaj = "Robotun ağına girilemedi. Robot açık mı, şifre doğru mu?"; yield return new WaitForSecondsRealtime(0.5f); Cek("b1"); yield return new WaitForSecondsRealtime(0.3f);
            PaylasimGoster(); _ekranlar.FormYaz("Telefonum", "deneme123"); _bagMesaj = "Paylaşımı aç. Robot onu bir kez öğrendiyse kendisi bağlanır, öğrenmediyse önce robotun kendi ağına bağlan."; yield return new WaitForSecondsRealtime(0.5f); Cek("b2"); yield return new WaitForSecondsRealtime(0.3f);
            float ara = Time.realtimeSinceStartup; var bul = System.Threading.Tasks.Task.Run(() => AgdaBul("127.0.0.200")); while (!bul.IsCompleted) yield return null;
            Debug.Log($"[HizliOyun] agda robot arama: {bul.Result ?? "yok"}, {Time.realtimeSinceStartup - ara:0.0} sn, yerel ag {YerelAglar().Count}");
            Cik();
        }

        IEnumerator KurulumDene()
        {
            KesifHazirla(Sekil);
            EkipGoster();
            yield return new WaitForSecondsRealtime(0.5f); Cek("u0_menu");
            yield return new WaitForSecondsRealtime(0.3f);
            float bas = Time.time;
            Gec(() => KesifBaslat(false));
            yield return Ekranda(Ekran.Kesif);
            yield return new WaitForSecondsRealtime(1.3f); Cek("u1_sec");
            while (_ekran == Ekran.Kesif) yield return null;
            Debug.Log($"[HizliOyun] kurulum: pist {(_pist != null ? _pist.Boy : 0f):0.0} m, {Time.time - bas:0} sn");
            Gec(() => IsinmaBaslat(IsinmaBitti));
            yield return Ekranda(Ekran.Yakala);
            yield return new WaitForSeconds(4f); Cek("u1_isinma");
            while (_ekran == Ekran.Yakala) yield return null;
            yield return new WaitForSecondsRealtime(0.5f); Cek("u2_hazir");
            Debug.Log($"[HizliOyun] kurulum: isinma bitti, toplam {Time.time - bas:0} sn");
            yield return new WaitForSecondsRealtime(0.3f);
            Gec(DonusAyariBaslat);
            yield return Ekranda(Ekran.Ayar);
            yield return new WaitForSeconds(3f); Cek("u3_ayar");
            while (_ekran == Ekran.Ayar) yield return null;
            yield return new WaitForSecondsRealtime(0.5f); Cek("u4_ayar_bitti");
            yield return new WaitForSecondsRealtime(0.3f);
            AdSec(false);
            yield return AdGir("Jüri", null);
            yield return Ekranda(Ekran.Yaris);
            while (_oyun.Saat < 5f) yield return null;
            Cek("u5_yaris");
            yield return new WaitForSecondsRealtime(0.4f);
            Cik();
        }

        // ---------------------------------------------------------------- gerçek kayıtla: robot yok, motor kilitli
        /// <summary>Kaydın geçtiği yol mavi şerit olur, ilk güvenilir konumdan ileri 3 m'lik deneme pisti kurulur. Zemine oturma burada görülür.</summary>
        void KayitlaDeneme()
        {
            _klasor = Ayar.Ortam("KAYIT_YERI"); _tek = "";
            if (string.IsNullOrEmpty(_klasor)) _klasor = Path.Combine(Application.persistentDataPath, "kayit_denemesi");
            Directory.CreateDirectory(_klasor);
            _kayit = new Kayitlar(Path.Combine(_klasor, "kayit")); _kayit.PistSil(); PistSil();
            _deneme = () => default;
            StartCoroutine(KayitDene());
        }

        IEnumerator KayitDene()
        {
            AnaGoster();
            if (Ayar.Ortam("DENEME_ON") == "1")      // sahte robot önce oda turunu hızlı veriyor (sinyal -31), işaretler gerçekteki gibi öğrenilmiş başlansın
            {
                float bitti = 0f;
                while (_robot.Sinyal != -31) yield return null;
                while (bitti == 0f || Time.unscaledTime - bitti < 3.1f)
                {
                    if (bitti == 0f && _robot.Sinyal != -31) bitti = Time.unscaledTime;
                    if (Application.isBatchMode && Time.frameCount % 4 == 0) YanKameralar();      // derinlik o anki görüntüye baksın, yoksa haritaya sahte engel yazar
                    yield return null;
                }
            }
            float bas = Time.unscaledTime, log = 0f; int n = 0;
            while (!_kaynak.KonumVar) { if ((log += Time.unscaledDeltaTime) > 3f) { log = 0f; Debug.Log($"[HizliOyun] kayit: {_robot.Durum}"); Cek($"r_bekle{n++}"); } yield return null; }
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log($"[HizliOyun] kayit: konum geldi, {Time.unscaledTime - bas:0} sn");
            if (Ayar.Ortam("DENEME_WIFI") == "1")      // Wi-Fi ekranının görüntüsü
            {
                WifiGoster(); yield return new WaitForSecondsRealtime(4f); Cek("w0");
                _ekranlar.WifiSec(1, "deneme123"); yield return new WaitForSecondsRealtime(1f); Cek("w1");
                yield break;
            }
            if (Ayar.Ortam("DENEME_COKLU_EV") == "1") { yield return CokluKayittaEv(); yield break; }
            if (Ayar.Ortam("DENEME_SAFARI") == "1") { yield return SafariKayitta(); yield break; }
            if (Ayar.Ortam("DENEME_SERBEST") == "1") { yield return SerbestKayitta(); yield break; }
            if (Ayar.Ortam("DENEME_YARIS") == "1") { yield return YarisKayitta(); yield break; }
            KesifBaslat(false);
            yield return new WaitForSecondsRealtime(0.5f);
            var kareler = new List<float>(); float son = -9f; n = 0; bool kuruldu = false; string ek = ""; float haritaSon = 0f;
            string gercekPist = Ayar.Ortam("DENEME_PIST"); float pistSn = float.TryParse(Ayar.Ortam("DENEME_PIST_SN"), out float ps) ? ps : 46f;
            if (string.IsNullOrEmpty(gercekPist)) gercekPist = null;
            else Gorunurluk.Dokum = new System.IO.StreamWriter(gercekPist + ".dokum") { AutoFlush = true };
            bool kendiYolu = gercekPist != null && !File.Exists(gercekPist); var gidilen = new List<Vector2>(); float yolAra = 0f;
            while (Time.unscaledTime - bas < 600f)
            {
                kareler.Add(Time.unscaledDeltaTime);
                // pist dosyası yoksa: robotun bu kayıtta gerçekten dolaştığı ilk kapalı yol pist olur
                if (kendiYolu && !kuruldu && (gidilen.Count == 0 || Vector2.Distance(gidilen[gidilen.Count - 1], _kaynak.Konum) > 0.03f)) gidilen.Add(_kaynak.Konum);
                if (kendiYolu && !kuruldu && (yolAra += Time.unscaledDeltaTime) > 1f)
                {
                    yolAra = 0f;
                    for (int i = 0; i < gidilen.Count - 40 && !kuruldu; i += 5)
                    {
                        var p = PistCikarici.Cikar(gidilen.GetRange(i, gidilen.Count - i), out _);
                        if (p == null) continue;
                        kuruldu = true; PistKur(p, true);
                        File.WriteAllLines(gercekPist, System.Array.ConvertAll(p.Orta, o => System.FormattableString.Invariant($"{o.x:0.0000} {o.y:0.0000}")));
                        Debug.Log($"[HizliOyun] kayit: robotun kendi yolundan pist, {p.Boy:0.0} m, {Time.unscaledTime - bas:0}. sn");
                    }
                }
                if (Application.isBatchMode && Time.frameCount % 4 == 0) YanKameralar();      // yoksa derinlik eski görüntüye bakar, yol yanlış yerde solar
                if (!kendiYolu && !kuruldu && Time.unscaledTime - bas > pistSn && (gercekPist != null || _kaynak.Hiz > 0.25f)) { kuruldu = true; DenemePisti(gercekPist); }
                if (Gorunurluk.Dokum != null && Time.unscaledTime - haritaSon > 5f) { haritaSon = Time.unscaledTime; HaritaYaz(); }
                if (Time.unscaledTime - son > 2f)
                {
                    son = Time.unscaledTime; kareler.Sort();
                    Debug.Log($"[HizliOyun] kayit {Time.unscaledTime - bas:0} sn: {_robot.Durum}, konum {_kaynak.Konum.x:0.00} {_kaynak.Konum.y:0.00}, yaw {_kaynak.YawDerece:0}, yas {_kaynak.KonumYasi:0.00}, on {_kaynak.OnKapali}, poz {_kaynak.PozNo}, teker {_robot.SonTeker.x:0.00} {_robot.SonTeker.y:0.00}, kare p95 {kareler[(int)(kareler.Count * 0.95f)] * 1000f:0} ms, " + _akisOlcer.Yaz());
                    kareler.Clear(); Cek($"r{n++:00}{ek}");
                    if (Application.isBatchMode)      // sırayla: ön, sağ (merceklerin birleşme yeri), ön ham görüntü, sol
                    {
                        int s = n % 4;
                        _bakis.Ayarla(s == 1 ? 90f : s == 3 ? -90f : 0f);
                        Ayarlar.KameraDene(s == 2 ? Ayarlar.KameraModu.Ham : Ayarlar.KameraModu.NetDogal);
                        ek = s == 1 ? "_sag" : s == 2 ? "_ham" : s == 3 ? "_sol" : "";
                    }
                }
                yield return null;
            }
        }

        IEnumerator CokluKayittaEv()
        {
            float t0 = Time.unscaledTime;
            while ((_odaIsik == null || !_odaIsik.Canli) && Time.unscaledTime - t0 < 8f)
            {
                if (Application.isBatchMode && Time.frameCount % 2 == 0) YanKameralar();
                yield return null;
            }
            _kisi = _kayit.Bul("EvSahibi");
            List<IsaretYeri> ekIsaret = null;
            string pistJsonYol = Ayar.Ortam("DENEME_PIST_JSON");
            if (!string.IsNullOrEmpty(pistJsonYol) && File.Exists(pistJsonYol))
            {
                var pk = JsonUtility.FromJson<PistKaydi>(File.ReadAllText(pistJsonYol));
                var p = pk.kol != null && pk.kol.Count > 8 ? DuzPist.Kur(pk.kol) : new Pist(pk.noktalar.ToArray());
                PistKur(p, false);
                ekIsaret = pk.isaretler;
                Debug.Log($"[HizliOyun] kayitoda gercek pist yuklendi: {p.Id}, {p.Boy:0.0} m, isaret {ekIsaret?.Count ?? 0}");
            }
            else DenemePisti(null);
            OdaAcBas(OdaModu.Yaris, ekIsaret);
            t0 = Time.realtimeSinceStartup;
            while (_coklu.Oyuncular.Count < 2 && Time.realtimeSinceStartup - t0 < 25f)
            {
                if (Application.isBatchMode && Time.frameCount % 2 == 0) YanKameralar();
                yield return null;
            }
            if (_coklu.Oyuncular.Count < 2) { Debug.LogError("[HizliOyun] kayitoda ev: misafir gelmedi"); Cik(); yield break; }
            yield return new WaitForSecondsRealtime(1.5f);
            _coklu.OyunBaslat(4242, DunyaTuru.Sehir, 3);
            yield return Ekranda(Ekran.Yaris, 10f);
            _oyun.DenemeBasla();
            _coklu.GeriSayimBaslat();
            IEnumerator BekleCiz(float sn)
            {
                float b = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - b < sn)
                {
                    if (Application.isBatchMode) YanKameralar();
                    yield return null;
                }
            }
            for (int i = 0; i < 45; i++)
            {
                yield return BekleCiz(0.10f);
                Cek($"e_v{i:000}");
            }
            yield return BekleCiz(28.0f);
            Debug.Log($"[HizliOyun] kayitoda ev: tamam, canli={_odaIsik != null && _odaIsik.Canli}");
            Cik();
        }

        /// <summary>Gerçek görüntüde baştan sona yarış: çayır, rampa, son turun dünyası ve gezegen bitişi. AROBOT_DENEME_DUNYA=Sehir|Uzay|Deniz|Lav, DENEME_ARALIK kareler arası saniye, DENEME_ARABA garaj sırası.</summary>
        IEnumerator YarisKayitta()
        {
            UnityEngine.Random.InitState(7); float Say(string ad, float yok) => float.TryParse(Ayar.Ortam(ad), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float x) ? x : yok;
            _kisi = _kayit.Bul("Mert"); _kisi.yaris = 4; _kisi.takili = new Takili { araba = (int)Say("DENEME_ARABA", 0f), surucu = "Alien", iz = "duman" }; _tekDizilis = true; Ayarlar.GorusDene(Ayar.Ortam("DENEME_KOKPIT") == "1");
            string dosya = Ayar.Ortam("DENEME_PIST"); DenemePisti(File.Exists(dosya) ? dosya : null); var bot = new DenemeOyuncusu(DenemeOyuncusu.Tip.Iyi); _deneme = () => { var g = bot.Karar(_oyun, Time.deltaTime); g.Gaz = true; return g; };
            YarisBaslat(); yield return null; _oyun.DenemeBasla(); float bas = Time.time, son = -9f, aralik = Say("DENEME_ARALIK", 2.5f), sure = Say("DENEME_SN", 110f), gecis = -1f, bitis = -1f; int n = 0; var olay = new Dictionary<Olay, int>(); _oyun.Oldu += (o, _) => { olay.TryGetValue(o, out int k); olay[o] = k + 1; };
            while (_oyun != null && Time.time - bas < sure)
            {
                float g = Time.time - bas; HizYaz(_gezegen != null ? 3 : _son.Yas >= 0f ? 2 : _cayir.Alan > 1f ? 1 : 0); if (Application.isBatchMode && Time.frameCount % 4 == 0) YanKameralar();
                if (gecis < 0f && _son.Yas >= 0f) gecis = g; if (bitis < 0f && _oyun.Durum == YarisDurumu.Bitti) bitis = g;
                if (aralik < 100f && g - son > (_oyun.Durum == YarisDurumu.Bitti || gecis > 0f && g - gecis < 4f ? Mathf.Min(aralik, 0.9f) : aralik)) { son = g; Cek($"t{n++:000}_{g:00.0}"); }
                if (bitis > 0f && g - bitis > 11f) break;
                yield return null;
            }
            var l = new List<string>(); foreach (var kv in olay) l.Add(kv.Key + " x" + kv.Value);
            Debug.Log($"[HizliOyun] kayitta yaris: {_son?.Tur}, kare {n}, sira {_oyun?.Sira}, gecis {gecis:0.0} sn, bitis {bitis:0.0} sn, cayir {_cayir?.Alan:0.0} m2, yanip sonen {_cayir?.YanipSonen}, isaret {_kaynak.Isaretler.Count} | {string.Join(", ", l)}");
            string[] ad = { "bos", "cayir", "son dunya", "gezegen" };
            for (int i = 0; i < 4; i++) if (_hizlar[i] != null && _hizlar[i].Count > 20) { var k = _hizlar[i]; k.Sort(); var p = _gpular[i]; p.Sort(); Debug.Log($"[HizliOyun] hiz {ad[i]}: {k.Count} kare, ortanca {k[k.Count / 2]:0.0} ms, en kotu %10 {k[k.Count * 9 / 10]:0.0}, en kotu %1 {k[k.Count * 99 / 100]:0.0}, ekran karti ortanca {(p.Count > 0 ? p[p.Count / 2] : 0f):0.0}, %90 {(p.Count > 0 ? p[p.Count * 9 / 10] : 0f):0.0}"); }
            yield return new WaitForSecondsRealtime(0.3f); Cik();
        }

        readonly List<float>[] _hizlar = new List<float>[4], _gpular = new List<float>[4]; readonly FrameTiming[] _olcum = new FrameTiming[1];
        /// <summary>Kare süresi ve ekran kartı süresi, yarışın bölümlerine göre.</summary>
        void HizYaz(int bolum)
        {
            _hizlar[bolum] ??= new List<float>(); _gpular[bolum] ??= new List<float>(); _hizlar[bolum].Add(Time.unscaledDeltaTime * 1000f);
            FrameTimingManager.CaptureFrameTimings(); if (FrameTimingManager.GetLatestTimings(1, _olcum) > 0 && _olcum[0].gpuFrameTime > 0.0) _gpular[bolum].Add((float)_olcum[0].gpuFrameTime);
        }

        /// <summary>Gerçek görüntüde safari: bot her yöne dönüp avlar. Yaratık açık zeminde mi, dönünce çizimler yerinde mi buradan bakılır.</summary>
        IEnumerator SafariKayitta()
        {
            _kisi = _kayit.Bul("Avcı"); _kisi.takili.top = Arg("AROBOT_DENEME_TOP", "futbol"); _deneme = BotKarar; string dosya = Ayar.Ortam("DENEME_PIST"); DenemePisti(File.Exists(dosya) ? dosya : null); YakalaBaslat(); int n = 0; float son = 0f, bas = Time.unscaledTime; var gorulen = new HashSet<Av>(); int on = 0, yan = 0, arka = 0;
            while (_yakala != null && !_yakala.Bitti && Time.unscaledTime - bas < 90f)
            {
                if (Application.isBatchMode && Time.frameCount % 4 == 0) YanKameralar();
                foreach (var g in _av) if (g != null && gorulen.Add(g.Av)) { float d = Mathf.Abs(Mathf.DeltaAngle(_goz.Yaw, Mathf.Atan2(g.Av.Yer.x - _goz.Konum.x, g.Av.Yer.y - _goz.Konum.y) * Mathf.Rad2Deg)); if (d < 45f) on++; else if (d < 135f) yan++; else arka++; }
                if ((son += Time.unscaledDeltaTime) > 2.2f) { son = 0f; Cek($"s{n++:00}_{Mathf.RoundToInt(_bakis.EkYaw)}"); }
                yield return null;
            }
            Debug.Log($"[HizliOyun] kayitta safari: {_yakala?.Yakalananlar.Count} yaratik, cikis yeri on {on}, yan {yan}, arka {arka}, cevre karesi {_robot.CevreKare}, derinlik {midas.SaniyedeSonuc:0.0}/sn, son sure {midas.SonSureMs:0} ms, yol {_yakala?.Oto.S:0.0} m, isaretler {string.Join(" ", _kaynak.Isaretler.ConvertAll(i => i.id + (i.taze ? "*" : "")))}");
            yield return new WaitForSecondsRealtime(0.3f); Cik();
        }

        /// <summary>Gerçek görüntüde serbest sürüş: çimen yalnız açık zeminde mi, yanıp sönüyor mu, oyuncaklar nereye çıkıyor.</summary>
        IEnumerator SerbestKayitta()
        {
            _kisi = _kayit.Bul("Gezgin"); _kisi.takili.top = Arg("AROBOT_DENEME_TOP", "plaj"); _deneme = () => new Girdi { Gaz = true }; SerbestBaslat();
            float bas = Time.unscaledTime, son = 0f; int n = 0; long giz = 0, top = 0;
            while (_serbest != null && Time.unscaledTime - bas < 75f)
            {
                if (Application.isBatchMode && Time.frameCount % 4 == 0) YanKameralar();
                if (_park != null) { giz += _park.Cimen.YakinGizli(_goz.Konum, out int h); top += h; }
                if ((son += Time.unscaledDeltaTime) > 2.5f) { son = 0f; _bakis.Ayarla(n % 6 == 3 ? 85f : n % 6 == 5 ? -85f : 0f); yield return null; yield return null; Cek($"p{n++:00}"); }
                yield return null;
            }
            Debug.Log($"[HizliOyun] kayitta serbest: cimen {_park?.Cimen.Alan * 0.01f:0.0} m2, 2 m icinde gizli %{100f * giz / System.Math.Max(1, top):0.0}, yanip sonen hucre {_park?.Cimen.YanipSonen}, bitki {_park?.BitkiSayisi}, oyuncak {_park?.OyuncakSayisi}, suru {_park?.Suru}, para {_serbestPara}, derinlik {midas.SaniyedeSonuc:0.0}/sn");
            yield return new WaitForSecondsRealtime(0.3f); Cik();
        }

        /// <summary>Oda haritası (1 açık, 0 bilinmiyor, 2 duvar), pistin görünürlüğü dışarıda bununla denetlenir.</summary>
        void HaritaYaz()
        {
            var h = derinlik.Harita; var b = new byte[h.Nx * h.Nz];
            for (int i = 0; i < h.Nz; i++) for (int j = 0; j < h.Nx; j++)
                {
                    float x = h.X0 + (j + 0.5f) * h.HucreBoyutu, z = h.Z0 + (i + 0.5f) * h.HucreBoyutu;
                    b[i * h.Nx + j] = (byte)(h.HucreDurumu(x, z) == 1 ? 1 : h.KesinEngel(x, z) ? 2 : 0);
                }
            System.IO.File.WriteAllBytes(Ayar.Ortam("DENEME_PIST") + ".harita", b);
        }

        /// <param name="dosya">Turda gerçekten sürülen pist (satır başına x z), yoksa düz deneme pisti</param>
        void DenemePisti(string dosya)
        {
            if (dosya != null)
            {
                var n = new List<Vector2>(); var c = System.Globalization.CultureInfo.InvariantCulture;
                foreach (var s in System.IO.File.ReadAllLines(dosya)) { var q = s.Split(' '); n.Add(new Vector2(float.Parse(q[0], c), float.Parse(q[1], c))); }
                PistKur(new Pist(n.ToArray()), true);
                return;
            }
            // robotun önünde 3 m düz, 1,2 m enli kapalı pist
            Vector2 o = _kaynak.Konum; float a = _kaynak.YawDerece * Mathf.Deg2Rad;
            Vector2 ileri = new Vector2(Mathf.Sin(a), Mathf.Cos(a)), sag = new Vector2(ileri.y, -ileri.x);
            var p = PistCikarici.Cikar(Deneme.CizTuru(new[] { o, o + ileri * 3f, o + ileri * 3f + sag * 1.2f, o + sag * 1.2f }, false), out string hata);
            if (p == null) Debug.LogError("[HizliOyun] deneme pisti yok: " + hata); else PistKur(p, true);
        }
    }

    public sealed partial class YarisOyunu
    {
        /// <summary>Yalnız deneme: çizgiye giriş ve geri sayım atlanır.</summary>
        internal void DenemeBasla() { CizgiyeGirdi(); _geri = 0.05f; }
    }
}
