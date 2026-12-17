using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    // Eğitim kartı ve vurguları, tur açılışı (tüplü ekran geçişi, dosya kartı), cam çatlağı, bulunan eşyalar dolabı,
    // olaydan gelen titreşim ve eğitimi baştan sona oynayan deneme sürücüsü
    public sealed partial class StillhouseUygulama
    {
        // ------------------------------------------------------------ iş dosyası ve posta görselleri
        readonly Dictionary<string, Texture2D> _gorseller = new Dictionary<string, Texture2D>();
        Texture2D Gorsel(string ad)
        {
            if (!_gorseller.TryGetValue(ad, out var t)) _gorseller[ad] = t = Resources.Load<Texture2D>("Gorsel/" + ad);
            return t;
        }

        static Color Soldur(Color c, float a) => new Color(c.r, c.g, c.b, c.a * a);
        static Rect Genislet(Rect r, float p) => new Rect(r.x - p, r.y - p, r.width + p * 2f, r.height + p * 2f);

        // ------------------------------------------------------------ titreşim: olayın gücüne göre
        void Titret(float agir, float ince, float sure)
        {
            OyunGirdisi.Titret(agir, ince, sure);
            if (OyunGirdisi.Bagli) return;   // karar: kol bağlıyken yalnız kol titrer
            TelefonTitret((long)Mathf.Clamp(sure * 1000f, 10f, 320f), Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(agir, ince * 0.75f) * 255f), 1, 255));
        }

        static void TelefonTitret(long ms, int siddet)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                using var vib = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vib == null) return;
                using var ver = new AndroidJavaClass("android.os.Build$VERSION");
                if (ver.GetStatic<int>("SDK_INT") < 26) { vib.Call("vibrate", ms); return; }
                using var ve = new AndroidJavaClass("android.os.VibrationEffect");
                using var efekt = ve.CallStatic<AndroidJavaObject>("createOneShot", ms, siddet);
                vib.Call("vibrate", efekt);
            }
            catch (Exception) { }
#endif
        }

        // ------------------------------------------------------------ saha eğitimi
        float _egCizgi;                  // üstteki ilerleme çizgisinin yumuşak değeri
        bool _egKitapGordu;
        bool _egHesapAcik;
        float _egHesapBas;
        int _egNet, _egDonmeseydi;
        List<(string ad, int tutar)> _egHesap;

        bool Vurgula(EgitimVurgu v) => tur.EgitimAktif && tur.Vurgu == v && _katman == Katman.Yok;

        /// <summary>Eğitimde dokunulacak yer: nabız atan kehribar çerçeve ve dışarı yayılan ince halka.</summary>
        void VurguCiz(Rect r, float yaricap)
        {
            float n = 0.60f + 0.40f * Mathf.Sin(Time.unscaledTime * 5.2f);
            float t = Mathf.Repeat(Time.unscaledTime, 1.2f) / 1.2f;
            Cerceve(Genislet(r, 3f), Soldur(Kehribar, n), yaricap + 3f, 3.2f);
            float p = 5f + 17f * t;
            Cerceve(Genislet(r, p), Soldur(Kehribar, (1f - t) * 0.55f), yaricap + p, 2f);
        }

        float EgitimKartAlt => 18f + (MobilGorunum ? 150f : 114f);

        /// <summary>Üst ortadaki eğitim kartı: beş bölümün ilerlemesi ve o an yapılacak tek iş.</summary>
        void EgitimKartiCiz()
        {
            bool mobil = MobilGorunum;
            float en = Mathf.Min(mobil ? 1060f : 860f, W - (mobil ? 960f : 780f));
            var k = new Rect((W - en) * 0.5f, 18f, en, EgitimKartAlt - 18f);
            float yeni = Mathf.Clamp01(1f - (Time.unscaledTime - tur.GorevDegisimZamani) / 0.55f);   // yeni cümle gelince kart bir an parlar
            Kutu(k, new Color(0.03f, 0.04f, 0.05f, 0.93f), 16f);
            Cerceve(k, Color.Lerp(PirincSoluk, Kehribar, 0.35f + 0.65f * yeni), 16f, 1.8f + 1.6f * yeni);

            int bolum = tur.EgitimBolumu, adet = TurOyunu.EgitimBolumleri.Length;
            float hedef = bolum + tur.EgitimBolumOrani;
            _egCizgi = hedef < _egCizgi - 0.5f ? hedef : Mathf.Lerp(_egCizgi, hedef, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            float ara = 8f, pen = (en - 48f - ara * (adet - 1)) / adet, ph = mobil ? 6f : 4f;
            for (int i = 0; i < adet; i++)
            {
                var p = new Rect(k.x + 24f + i * (pen + ara), k.y + 14f, pen, ph);
                Kutu(p, new Color(1f, 1f, 1f, 0.13f), ph * 0.5f);
                float d = Mathf.Clamp01(_egCizgi - i);
                if (d > 0.01f) Kutu(new Rect(p.x, p.y, p.width * d, ph), i < bolum ? Pirinc : Kehribar, ph * 0.5f);
            }
            float by = k.y + (mobil ? 26f : 24f);
            Yaz(new Rect(k.x + 24f, by, en - 48f, mobil ? 32f : 22f), $"{bolum + 1}/{adet}  ·  {Dil.Cevir(TurOyunu.EgitimBolumleri[bolum])}", mobil ? 18 : 14, Kehribar, TextAnchor.MiddleCenter, _mono);
            float ty = by + (mobil ? 32f : 22f);
            Yaz(new Rect(k.x + 24f, ty, en - 48f, k.yMax - ty - 8f), tur.Gorev, mobil ? 24 : 23, Color.Lerp(Metin, Color.white, yeni), TextAnchor.MiddleCenter, _govde, true);
        }

        /// <summary>Defter ya da Kapı açıkken yapılacak iş altta kalır, sayfayı örtmez.</summary>
        void EgitimSeridiCiz()
        {
            if (!tur.EgitimAktif || string.IsNullOrEmpty(tur.Gorev)) return;
            bool mobil = MobilGorunum;
            float en = Mathf.Min(mobil ? 1700f : 1240f, W - 200f), h = mobil ? 66f : 54f;
            var r = new Rect((W - en) * 0.5f, H - h - (mobil ? 8f : 22f), en, h);
            Kutu(r, new Color(0.03f, 0.04f, 0.05f, 0.95f), h * 0.5f);
            Cerceve(r, Kehribar, h * 0.5f, 2f);
            Yaz(new Rect(r.x + 30f, r.y, r.width - 60f, r.height), tur.Gorev, 23, Metin, TextAnchor.MiddleCenter, _govde);
        }

        void EgitimHesabiniAc()
        {
            _egHesap = tur.EgitimHesabi(out _egNet, out _egDonmeseydi);
            _egHesapAcik = true;
            _egHesapBas = Time.unscaledTime;
            _katman = Katman.EgitimSonu;
            ses?.RaporDamgaCal();
            ses?.TelsizSoyle("egitimson_1");
        }

        /// <summary>Eğitimin sonu: aynı iş gerçekte ne kazandırır, robot dönmeseydi ne olurdu.</summary>
        void EgitimSonuKatmani()
        {
            bool mobil = MobilGorunum;
            float t = Time.unscaledTime - _egHesapBas;
            Kutu(new Rect(-40f, -40f, W + 80f, H + 80f), new Color(0.02f, 0.03f, 0.04f, 0.84f * Mathf.Clamp01(t / 0.3f)));
            float en = mobil ? 1240f : 900f, satir = mobil ? 62f : 46f;
            float boy = (mobil ? 560f : 432f) + _egHesap.Count * satir;
            var k = new Rect((W - en) * 0.5f, (H - boy) * 0.5f + 40f * Mathf.Pow(1f - Mathf.Clamp01(t / 0.4f), 3f), en, boy);
            Kutu(new Rect(k.x + 8f, k.y + 12f, k.width, k.height), new Color(0f, 0f, 0f, 0.35f), 10f);
            Kutu(k, Kagit, 8f);
            float x = k.x + 54f, w = k.width - 108f, y = k.y + (mobil ? 34f : 32f);
            Yaz(new Rect(x, y, w, mobil ? 38f : 26f), "SAHA EĞİTİMİ  ·  ÖRNEK HESAP", 18, MurekkepSoluk, TextAnchor.MiddleLeft, _mono);
            y += mobil ? 40f : 28f;
            Yaz(new Rect(x, y, w, mobil ? 66f : 56f), "Varlık teslim edildi.", 42, Murekkep, TextAnchor.MiddleLeft, _baslik);
            y += mobil ? 78f : 68f;
            Kutu(new Rect(x, y, w, 1.8f), MurekkepCizgi);
            y += 10f;
            for (int i = 0; i < _egHesap.Count; i++)
            {
                float a = Mathf.Clamp01((t - 0.45f - i * 0.28f) / 0.22f);
                var (ad, tutar) = _egHesap[i];
                Yaz(new Rect(x, y, w * 0.7f, satir), ad, 25, Soldur(Murekkep, a), TextAnchor.MiddleLeft, _govde);
                Yaz(new Rect(x + w * 0.7f, y, w * 0.3f, satir), (tutar > 0 ? "+" : "") + tutar + " SK", 25, Soldur(tutar > 0 ? new Color(0.14f, 0.42f, 0.24f) : MurekkepKirmizi, a), TextAnchor.MiddleRight, _mono);
                y += satir;
            }
            float son = Mathf.Clamp01((t - 0.55f - _egHesap.Count * 0.28f) / 0.3f);
            y += 8f;
            Kutu(new Rect(x, y, w, 1.8f), MurekkepCizgi);
            y += 8f;
            float nb = mobil ? 72f : 58f;
            Yaz(new Rect(x, y, w * 0.6f, nb), "Hesabına geçecek", 30, Soldur(Murekkep, son), TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(x + w * 0.6f, y, w * 0.4f, nb), $"+{_egNet} SK", 36, Soldur(new Color(0.14f, 0.42f, 0.24f), son), TextAnchor.MiddleRight, _mono);
            y += nb;
            Yaz(new Rect(x, y, w * 0.7f, satir), "Robot içeride kalsaydı", 23, Soldur(MurekkepKirmizi, son), TextAnchor.MiddleLeft, _govde);
            Yaz(new Rect(x + w * 0.7f, y, w * 0.3f, satir), _egDonmeseydi + " SK", 25, Soldur(MurekkepKirmizi, son), TextAnchor.MiddleRight, _mono);
            y += satir + 12f;
            Yaz(new Rect(x, y, w, mobil ? 86f : 64f), "Kazandığın krediyle Market'ten robotunu ve aletlerini geliştirirsin.", 23, Soldur(MurekkepSoluk, son), TextAnchor.UpperLeft, _govde, true);
            float bw = mobil ? 440f : 320f, bh = mobil ? 84f : 66f;
            if (Tus(new Rect(k.xMax - 54f - bw, k.yMax - bh - 34f, bw, bh), "MASAYA DÖN  ›", true, true, 26)) _katman = Katman.Yok;   // Update eğitimi kapatır
        }

        // ------------------------------------------------------------ tüplü ekran geçişi ve dosya kartı
        float _crtBas = -9f, _dosyaBas = -9f;
        bool _crtAcilis;
        int _dosyaHarf;

        void CrtBaslat(bool acilis)
        {
            _crtAcilis = acilis;
            _crtBas = Time.unscaledTime;
            ses?.EkranAcilisCal(acilis);
        }

        void SahaAcilisi(TurAyari ayar)
        {
            CrtBaslat(true);
            _dosyaBas = ayar.SahaEgitimi || ayar.KuleKurulum ? -9f : Time.unscaledTime + 0.55f;
            _dosyaHarf = 0;
        }

        /// <summary>Saha kamerası eski tüplü ekran gibi açılır: ince çizgi yukarı ve aşağı genişler. Kapanırken noktaya iner.</summary>
        void CrtGecisi()
        {
            float t = Time.unscaledTime - _crtBas;
            if (t < 0f || t > 0.75f) return;
            float orta = H * 0.5f;
            var isik = new Color(0.84f, 0.97f, 0.91f);
            if (_crtAcilis)
            {
                float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.13f) / 0.36f)), c = Mathf.Clamp01(t / 0.13f);
                if (a >= 1f) return;
                float yari = a * (orta + 40f);
                Kutu(new Rect(-40f, -40f, W + 80f, orta - yari + 40f), Color.black);
                Kutu(new Rect(-40f, orta + yari, W + 80f, orta - yari + 40f), Color.black);
                Kutu(new Rect(-40f, orta - yari, W + 80f, yari * 2f), Soldur(isik, (1f - a) * 0.22f));
                float en = W * c * c;
                Kutu(new Rect((W - en) * 0.5f, orta - yari - 2f, en, 4f), Soldur(isik, 1f - a));
                Kutu(new Rect((W - en) * 0.5f, orta + yari - 2f, en, 4f), Soldur(isik, 1f - a));
            }
            else
            {
                Kutu(new Rect(-40f, -40f, W + 80f, H + 80f), new Color(0f, 0f, 0f, 1f - Mathf.Clamp01((t - 0.45f) / 0.30f)));
                float c = Mathf.Clamp01(t / 0.30f), en = W * Mathf.Pow(1f - c, 2.2f) + 6f;
                Kutu(new Rect((W - en) * 0.5f, orta - 2.5f, en, 5f), Soldur(isik, 1f - Mathf.Clamp01((t - 0.30f) / 0.13f)), 2.5f);
            }
        }

        /// <summary>Tur başında birkaç saniye: dosya numarası ve adres daktilo gibi yazılır, sonra silinir.</summary>
        void DosyaKartiCiz()
        {
            float t = Time.unscaledTime - _dosyaBas;
            const float Sure = 4.4f;
            if (_dosyaBas < 0f || t < 0f || t > Sure) return;
            var d = tur.Ayar?.Dosya;
            string ust = Dil.Cevir(d != null ? $"DOSYA #{d.IsNo:00}" : "ÖZEL ÇAĞRI"), ad = d != null ? d.Adres : Dil.Cevir("Ana Kule"), alt = d != null ? Dil.Cevir(d.Musteri) : "";
            int n = Mathf.FloorToInt(t * 27f), toplam = ust.Length + ad.Length + alt.Length;
            if (n > _dosyaHarf)
            {
                if (n <= toplam && n % 3 == 0) ses?.DaktiloTusCal();
                _dosyaHarf = n;
            }
            bool mobil = MobilGorunum;
            float a = Mathf.Clamp01((Sure - t) / 0.6f), x = _solBosluk + 34f, y = mobil ? 250f : 300f;
            float en = mobil ? 1000f : 780f, boy = mobil ? 216f : 174f;
            GUI.DrawTexture(new Rect(0f, y, en, boy), _gradyanYatay, ScaleMode.StretchToFill, true, 0f, new Color(0.02f, 0.03f, 0.035f, 0.80f * a * Mathf.Clamp01(t / 0.25f)), 0f, 0f);
            Kutu(new Rect(x - 18f, y + 22f, 3f, boy - 44f), Soldur(Kehribar, a), 1.5f);
            string Parca(string s, int once) => Dil.Hazir(s.Substring(0, Mathf.Clamp(n - once, 0, s.Length)));
            Yaz(new Rect(x, y + 20f, en - 120f, mobil ? 42f : 32f), Parca(ust, 0), 21, Soldur(Kehribar, a), TextAnchor.MiddleLeft, _mono);
            Yaz(new Rect(x, y + (mobil ? 64f : 52f), en - 120f, mobil ? 78f : 66f), Parca(ad, ust.Length), 52, Soldur(Metin, a), TextAnchor.MiddleLeft, _baslik);
            Yaz(new Rect(x, y + (mobil ? 148f : 120f), en - 120f, mobil ? 44f : 34f), Parca(alt, ust.Length + ad.Length), 22, Soldur(Soluk, a), TextAnchor.MiddleLeft, _govde);
        }

        // ------------------------------------------------------------ darbede çatlayan kamera camı
        Texture2D _catlak;
        int _catlakTohum = -1;

        /// <summary>Vurulan yerden dağılan ince çizgiler ve aralarını bağlayan kırık halkalar. Her darbede başka yerde, başka biçimde.</summary>
        static Texture2D CatlakYap(int tohum)
        {
            const int N = 512;
            var z = new System.Random(tohum * 7919 + 17);
            float R(float a, float b) => a + (float)z.NextDouble() * (b - a);
            var a = new float[N * N];
            void Cizgi(Vector2 p, Vector2 q, float kal, float guc)
            {
                float ust = kal + 1.2f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.x, q.x) - ust)), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(p.x, q.x) + ust));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(p.y, q.y) - ust)), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(p.y, q.y) + ust));
                var d = q - p;
                float L = Mathf.Max(0.001f, d.sqrMagnitude);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var c = new Vector2(x + 0.5f, y + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(c - p, d) / L);
                        float g = Mathf.Clamp01(kal + 0.6f - (c - (p + d * t)).magnitude) * guc;
                        if (g > a[y * N + x]) a[y * N + x] = g;
                    }
            }
            var m = new Vector2(N * 0.5f, N * 0.5f);
            const int Isin = 13, Adim = 7;
            var nokta = new Vector2[Isin, Adim + 1];
            for (int i = 0; i < Isin; i++)
            {
                float yon = (i + R(-0.30f, 0.30f)) * Mathf.PI * 2f / Isin, uzak = N * R(0.26f, 0.49f);
                for (int j = 0; j <= Adim; j++)
                {
                    float r = uzak * Mathf.Pow(j / (float)Adim, 1.35f);
                    yon += R(-0.055f, 0.055f);
                    nokta[i, j] = m + new Vector2(Mathf.Cos(yon), Mathf.Sin(yon)) * r;
                    if (j > 0) Cizgi(nokta[i, j - 1], nokta[i, j], Mathf.Lerp(1.5f, 0.35f, j / (float)Adim), Mathf.Lerp(1f, 0.45f, j / (float)Adim));
                }
            }
            for (int i = 0; i < Isin; i++)
                for (int j = 2; j < Adim; j++)
                    if (R(0f, 1f) < (j < 4 ? 0.62f : 0.26f))
                        Cizgi(nokta[i, j], nokta[(i + 1) % Isin, Mathf.Clamp(j + (R(0f, 1f) < 0.3f ? 1 : 0), 0, Adim)], 0.45f, 0.62f);
            var t2 = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "CamCatlagi" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // Vuruş noktası ufalanmış cam gibi buğulu
                    float u = (new Vector2(x, y) - m).magnitude / (N * 0.5f);
                    float b = Mathf.Max(a[y * N + x], Mathf.Clamp01(1f - u / 0.055f) * 0.75f * R(0.6f, 1f));
                    px[y * N + x] = new Color(1f, 1f, 1f, b);
                }
            t2.SetPixels32(px);
            t2.Apply();
            return t2;
        }

        void CatlakCiz()
        {
            if (tur.CamCatlak01 < 0.01f) return;
            if (_catlak == null || _catlakTohum != tur.CamCatlakTohumu)
            {
                if (_catlak != null) Destroy(_catlak);
                _catlakTohum = tur.CamCatlakTohumu;
                _catlak = CatlakYap(_catlakTohum);
            }
            var z = new System.Random(_catlakTohum * 31 + 5);
            float x = W * ((z.Next(2) == 0 ? 0.24f : 0.66f) + (float)z.NextDouble() * 0.10f), y = H * (0.28f + (float)z.NextDouble() * 0.26f), b = H * (0.78f + (float)z.NextDouble() * 0.25f);
            var r = new Rect(x - b * 0.5f, y - b * 0.5f, b, b);
            // Koyu kenar camın kalınlığını verir: açık zeminde de görünür
            GUI.DrawTexture(new Rect(r.x + 2.5f, r.y + 3f, b, b), _catlak, ScaleMode.StretchToFill, true, 0f, new Color(0f, 0f, 0f, 0.55f * tur.CamCatlak01), 0f, 0f);
            GUI.DrawTexture(r, _catlak, ScaleMode.StretchToFill, true, 0f, new Color(0.90f, 0.96f, 1f, 0.80f * tur.CamCatlak01), 0f, 0f);
        }

        // ------------------------------------------------------------ bulunan eşyalar dolabı
        bool _raporEsya;

        void EsyaDolabi(Rect r)
        {
            var v = Ilerleme.V;
            const float Ara = 16f;
            float en = (r.width - Ara * 2f) / 3f, boy = (r.height - Ara * 2f) / 3f;
            for (int i = 0; i < Esyalar.Hepsi.Length; i++)
            {
                var c = new Rect(r.x + (i % 3) * (en + Ara), r.y + (i / 3) * (boy + Ara), en, boy);
                if (!v.Esyalar.Contains(i))
                {
                    Kutu(c, new Color(1f, 1f, 1f, 0.028f), 12f);
                    Cerceve(c, new Color(1f, 1f, 1f, 0.07f), 12f, 1.4f);
                    continue;
                }
                bool gitti = Esyalar.IadeEdildi(i);
                var e = Esyalar.Hepsi[i];
                Kutu(c, new Color(0.93f, 0.90f, 0.84f, gitti ? 0.62f : 0.97f), 10f);
                float b = boy - 24f;
                Ikon(new Rect(c.x + 12f, c.y + 12f, b, b), Gorsel("esya_" + i), new Color(1f, 1f, 1f, gitti ? 0.28f : 1f));
                float tx = c.x + b + 26f, tw = c.xMax - tx - 16f;
                Yaz(new Rect(tx, c.y + 14f, tw, 40f), e.ad, 27, gitti ? MurekkepSoluk : Murekkep, TextAnchor.MiddleLeft, _baslik);
                if (gitti)
                {
                    var d = new Rect(tx, c.y + boy * 0.42f, Mathf.Min(tw, 300f), 58f);
                    var esk = GUI.matrix;
                    GUIUtility.RotateAroundPivot(-5f, d.center * _s);
                    var dc = new Color(0.65f, 0.16f, 0.12f, 0.78f);
                    Cerceve(d, dc, 6f, 3f);
                    Yaz(Genislet(d, -6f), "SAHİBİNE GÖNDERİLDİ", 19, dc, TextAnchor.MiddleCenter, _mono);
                    GUI.matrix = esk;
                }
                else Yaz(new Rect(tx, c.y + 58f, tw, boy - 70f), e.not, 21, MurekkepSoluk, TextAnchor.UpperLeft, _kitapFont, true);
            }
        }

        // ------------------------------------------------------------ eğitimi baştan sona oynayan deneme (AROBOT_SHOT_MOD=egitim)
        Vector2 DenemeYonel(Vector2 hedef, float ileri)
        {
            var d = hedef - _simKaynak.Konum;
            float aci = Mathf.DeltaAngle(_simKaynak.Yaw, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg), m = Mathf.Abs(aci);
            return new Vector2(Mathf.Clamp(aci / 35f, -1f, 1f), m < 22f ? ileri : m < 55f ? ileri * 0.2f : 0f);
        }

        IEnumerator EgitimDenemesi(string klasor, Func<string, int, IEnumerator> Cek)
        {
            OfiseGec();
            yield return new WaitForSeconds(1f);
            SahaEgitimiBaslat(Ekran.Ofis);
            float bas = Time.time, adimBas = Time.time;
            var adim = (EgitimAdimi)(-1);
            bool cekildi = false, defterCekildi = false, portalCekildi = false;
            int deneme = 0;
            while (tur.EgitimAktif && !_egHesapAcik && Time.time - bas < 480f)
            {
                var simdi = tur.EgitimAdim;
                if (simdi != adim)
                {
                    if ((int)adim >= 0) Debug.Log($"[Egitim] {adim} {Time.time - adimBas:0.0} sn");
                    adim = simdi;
                    adimBas = Time.time;
                    cekildi = defterCekildi = portalCekildi = false;
                    deneme = 0;
                }
                float s = Time.time - adimBas;
                var p = _simKaynak.Konum;
                Vector2? joy = null;
                _demoBas = false;
                if (!cekildi && s > (adim == EgitimAdimi.Foto || adim == EgitimAdimi.Cik ? 0.7f : 1.4f))
                {
                    cekildi = true;
                    _demoJoy = Vector2.zero;
                    yield return Cek($"eg{(int)adim:00}_{adim}", 1);
                    continue;
                }
                // Yol varsa ışıkları izler
                var yol = tur.YolNoktalari;
                if (tur.EgitimHedefi.HasValue && yol.Count > 1 && _katman == Katman.Yok)
                {
                    var h = yol[yol.Count - 1];
                    for (int i = 1; i < yol.Count; i++) if (Vector2.Distance(p, yol[i]) > 0.35f) { h = yol[i]; break; }
                    joy = DenemeYonel(h, 0.9f);
                }
                YerAleti Yerde(TurAleti a) => tur.Yerdekiler.Find(y => !y.Dustu && y.Tur == a);
                void Izle(YerAleti y)
                {
                    if (y == null) return;
                    var yp = new Vector2(y.Konum.x, y.Konum.z);
                    float d = Vector2.Distance(p, yp);
                    if (d < 1.15f) { var g = DenemeYonel(yp, 0f); joy = new Vector2(g.x * 0.6f, -0.6f); }
                    else if (d > 2.0f) joy = DenemeYonel(yp, 0.6f);
                    else joy = DenemeYonel(yp, 0f);
                }
                IEnumerator DefterdeIsaretle(Action yap)
                {
                    _katman = Katman.Defter;
                    _defterSekme = 0;
                    yield return new WaitForSeconds(0.6f);
                    if (!defterCekildi) { defterCekildi = true; yield return Cek($"eg{(int)adim:00}_{adim}_defter", 1); }
                    yap();
                    yield return new WaitForSeconds(0.8f);
                    _katman = Katman.Yok;
                    yield return new WaitForSeconds(0.3f);
                }
                switch (adim)
                {
                    case EgitimAdimi.Far: if (s > 2.2f && !tur.Robot.FarAcik) tur.FarDegistir(); break;
                    case EgitimAdimi.Sur: joy = new Vector2(0f, 0.8f); break;
                    case EgitimAdimi.Bak:
                        if (s < 2.5f) _simKaynak.BakisYaw = Mathf.Min(70f, s * 40f);
                        else _bakisMerkezle = true;
                        break;
                    case EgitimAdimi.Mum:
                        if (s > 2f && s > 2f + deneme * 2f) { deneme++; tur.SlotKullan(Mathf.Max(0, _seciliSlot)); }
                        break;
                    case EgitimAdimi.Izle: Izle(Yerde(TurAleti.Mum)); break;
                    case EgitimAdimi.Foto:
                        if (tur.Aktor != null && tur.Aktor.Gorunur)
                        {
                            joy = DenemeYonel(tur.Aktor.Konum2, 0f);
                            if (s > 1.2f && tur.Aktor.EkranIcinde && s > 1.2f + deneme * 1.5f) { deneme++; tur.FotografCek(); }
                        }
                        break;
                    case EgitimAdimi.Isi: if (s > 2f) yield return DefterdeIsaretle(() => tur.DefterIsaret(Enerji.Isi)); break;
                    case EgitimAdimi.Ses: if (s > 2f) yield return DefterdeIsaretle(() => tur.DefterIsaret(Enerji.Ses)); break;
                    case EgitimAdimi.Teshis:
                        if (s > 2f) yield return DefterdeIsaretle(() => tur.Teshis(YaratikId.Karakoncolos));
                        break;
                    case EgitimAdimi.Portal:
                        if (tur.BaglamTusu == "KAPI" && _katman == Katman.Yok)
                        {
                            _demoJoy = Vector2.zero;
                            _katman = Katman.Kapi;
                            yield return new WaitForSeconds(0.6f);
                            if (!portalCekildi) { portalCekildi = true; yield return Cek("eg09_Portal_kapi", 1); }
                            _portalSlot[0] = Slot.Tur(TurAleti.Diyapazon);
                            _portalSlot[1] = Slot.Yak(YakalamaAleti.Termos);
                            _portalSlot[2] = default;
                            yield return new WaitForSeconds(0.6f);
                            PortaliAc();
                        }
                        break;
                    case EgitimAdimi.Diyapazon:
                        if (Yerde(TurAleti.Diyapazon) != null) Izle(Yerde(TurAleti.Diyapazon));
                        else if (!tur.EgitimHedefi.HasValue && s > 2f + deneme * 2f) { deneme++; tur.SlotKullan(Mathf.Max(0, _seciliSlot)); }
                        break;
                    case EgitimAdimi.Topla:
                        if (tur.BaglamTusu == "AL") tur.BaglamTusunaBas();
                        else if (Yerde(TurAleti.Diyapazon) is YerAleti dy) joy = DenemeYonel(new Vector2(dy.Konum.x, dy.Konum.z), 0.6f);
                        break;
                    case EgitimAdimi.Saklan: if (tur.BaglamTusu == "SAKLAN") { joy = null; tur.BaglamTusunaBas(); } break;
                    case EgitimAdimi.Cik: if (s > 4f && tur.BaglamTusu == "ÇIK") tur.BaglamTusunaBas(); break;
                    case EgitimAdimi.Yakala:
                    {
                        var dusen = tur.Yerdekiler.Find(y => y.Dustu);
                        if (dusen != null) { if (tur.BaglamTusu == "AL") tur.BaglamTusunaBas(); else joy = DenemeYonel(new Vector2(dusen.Konum.x, dusen.Konum.z), 0.6f); break; }
                        if (tur.Aktor == null || !tur.Aktor.Gorunur) break;
                        float d = Vector2.Distance(p, tur.Aktor.Konum2);
                        if (tur.YakalamaDurum != YakalamaDurumu.Aktif) joy = DenemeYonel(tur.Aktor.Konum2, d > 1.1f ? 0.5f : 0f);
                        _demoBas = d < 1.6f && tur.YakalamaDurum != YakalamaDurumu.KapatmaPenceresi && tur.YakalamaSoguma <= 0f;
                        if (tur.YakalamaDolum > 0.45f && !portalCekildi) { portalCekildi = true; yield return Cek("eg17_Yakala_doluyor", 1); }
                        break;
                    }
                    case EgitimAdimi.Don:
                        if (tur.BaglamTusu == "KAPI" && _katman == Katman.Yok)
                        {
                            _demoJoy = Vector2.zero;
                            _katman = Katman.Kapi;
                            yield return new WaitForSeconds(0.6f);
                            yield return Cek("eg18_Don_kapi", 1);
                            _portalSlotHazir = false;
                            _katman = Katman.Yok;
                            TuruBitir();
                        }
                        break;
                }
                _demoJoy = joy ?? Vector2.zero;
                yield return null;
            }
            _demoJoy = null;
            _demoBas = false;
            Debug.Log($"[Egitim] {adim} {Time.time - adimBas:0.0} sn · toplam {Time.time - bas:0} sn · bitti={_egHesapAcik}");
            yield return new WaitForSeconds(3.2f);
            yield return Cek("eg19_hesap", 1);
            _katman = Katman.Yok;
            yield return new WaitForSeconds(1.2f);
            yield return Cek("eg20_ofis", 1);
            Application.Quit();
        }
    }
}
