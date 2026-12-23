using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Oyunun dili. Kod ve içerik Türkçe yazılır, ekrana çizilirken tek yerden (Yaz, Tus, Yukseklik) İngilizceye çevrilir.
    /// Sözlük: Resources/dil_en.txt. "= Türkçe" satırını "> English" satırı izler, alt satır \n ile yazılır,
    /// değişen yerler {0}, {1} diye geçer: "= DOSYA #{0}" / "> FILE #{0}". Tek satırda bulunmayan uzun yazı satır satır çevrilir.
    /// AROBOT_DIL=en deneme için İngilizce açar, AROBOT_DIL_EKSIK=dosya.txt çevirisi olmayan yazıları dosyaya yazar.
    /// </summary>
    public static class Dil
    {
        const string Anahtar = "stillhouse_dil";
        static bool _okundu, _ingilizce;
        static Dictionary<string, string> _tam;
        static readonly List<(Regex kalip, string hedef)> _kalip = new List<(Regex, string)>();
        static readonly Dictionary<string, string> _bellek = new Dictionary<string, string>();
        static HashSet<string> _eksik;
        static string _eksikDosya;

        public static bool Ingilizce
        {
            get
            {
                if (!_okundu)
                {
                    _okundu = true;
                    string zorla = ARaki.AR.Ayar.Ortam("DIL");
                    // İlk açılışta cihazın dili ve bölgesi: ikisi de Türkçe değilse oyun İngilizce başlar
                    _ingilizce = !string.IsNullOrEmpty(zorla) ? zorla == "en" : PlayerPrefs.GetString(Anahtar, TurkceCihaz() ? "tr" : "en") == "en";
                }
                return _ingilizce;
            }
            set
            {
                _okundu = true;
                _ingilizce = value;
                _bellek.Clear();
                PlayerPrefs.SetString(Anahtar, value ? "en" : "tr");
                PlayerPrefs.Save();
            }
        }

        static bool TurkceCihaz()
        {
            if (Application.systemLanguage == SystemLanguage.Turkish) return true;
            try { return System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName == "TR"; } catch (Exception) { return false; }
        }

        static void Yukle()
        {
            _tam = new Dictionary<string, string>();
            _eksikDosya = ARaki.AR.Ayar.Ortam("DIL_EKSIK");
            if (!string.IsNullOrEmpty(_eksikDosya)) _eksik = new HashSet<string>();
            var dosya = Resources.Load<TextAsset>("dil_en");
            if (dosya == null) { Debug.LogWarning("[Dil] dil_en.txt bulunamadı"); return; }
            string tr = null;
            var kaliplar = new List<(string tr, string en)>();
            foreach (var ham in dosya.text.Replace("\r", "").Split('\n'))
            {
                if (ham.StartsWith("= ")) tr = ham.Substring(2).Replace("\\n", "\n");
                else if (ham.StartsWith("> ") && tr != null)
                {
                    string en = ham.Substring(2).Replace("\\n", "\n");
                    if (tr.Contains("{0}")) kaliplar.Add((tr, en));
                    else _tam[tr] = en;
                    tr = null;
                }
            }
            // Önce en belirgin (sabit yazısı en uzun) kalıp denenir
            kaliplar.Sort((a, b) => Regex.Replace(b.tr, "\\{\\d\\}", "").Length.CompareTo(Regex.Replace(a.tr, "\\{\\d\\}", "").Length));
            foreach (var (t, e) in kaliplar)
            {
                string k = Regex.Escape(t);
                for (int i = 0; i < 6; i++) k = k.Replace("\\{" + i + "}", "(?<a" + i + ">.*?)");
                _kalip.Add((new Regex("^" + k + "$", RegexOptions.Singleline | RegexOptions.CultureInvariant), e));
            }
        }

        static bool Harfli(string s) { foreach (char c in s) if (char.IsLetter(c)) return true; return false; }

        const char HazirIsareti = '\u2063';
        /// <summary>Çevirisi kurulurken yapılmış yazı (rapor, daktiloyla harf harf yazılan metin): ekranda yeniden çevrilmez.</summary>
        public static string Hazir(string s) => Ingilizce && !string.IsNullOrEmpty(s) ? HazirIsareti + s : s;

        /// <summary>Türkçe yazının ekrandaki karşılığı. Türkçe modda yazının kendisi döner.</summary>
        public static string Cevir(string s)
        {
            if (!Ingilizce || string.IsNullOrEmpty(s)) return s;
            if (s[0] == HazirIsareti) return s.Substring(1);
            if (_tam == null) Yukle();
            if (_tam.TryGetValue(s, out var tam)) return tam;
            if (_bellek.TryGetValue(s, out var once)) return once;
            string sonuc = Bul(s);
            if (_bellek.Count > 4000) _bellek.Clear();
            _bellek[s] = sonuc;
            return sonuc;
        }

        /// <summary>
        /// Cümleleri tek yazıda birleştirir. İngilizcede her cümle ayrı çevrilir, birleşmiş hâli yeniden çevrilmeye çalışılmaz.
        /// </summary>
        public static string Birlestir(params string[] cumle)
        {
            if (!Ingilizce) return string.Join(" ", cumle);
            var p = new string[cumle.Length];
            for (int i = 0; i < cumle.Length; i++) p[i] = Cevir(cumle[i]);
            string s = string.Join(" ", p);
            _bellek[s] = s;
            return s;
        }

        static string Bul(string s)
        {
            if (!Harfli(s)) return s;
            string t = s.Trim();
            if (t.Length != s.Length && t.Length > 0) return s.Substring(0, s.IndexOf(t, StringComparison.Ordinal)) + Cevir(t) + s.Substring(s.IndexOf(t, StringComparison.Ordinal) + t.Length);
            // Çok satırlı yazı satır satır çevrilir, önce tümü için kalıp aranır
            foreach (var (kalip, hedef) in _kalip)
            {
                var m = kalip.Match(s);
                if (!m.Success) continue;
                var sb = new StringBuilder(hedef);
                for (int i = 0; i < 6; i++)
                {
                    var g = m.Groups["a" + i];
                    if (g.Success) sb.Replace("{" + i + "}", Parca(g.Value));
                }
                return sb.ToString();
            }
            if (s.IndexOf('\n') >= 0)
            {
                var satir = s.Split('\n');
                for (int i = 0; i < satir.Length; i++) satir[i] = Cevir(satir[i]);
                return string.Join("\n", satir);
            }
            Eksik(s);
            return s;
        }

        /// <summary>Kalıbın içine giren parça da çevrilir (alet adı, adres gibi), sayı ve kısaltma olduğu gibi kalır.</summary>
        static string Parca(string p) => p.Length == 0 || !Harfli(p) ? p : Cevir(p);

        static void Eksik(string s)
        {
            if (_eksik == null || !_eksik.Add(s)) return;
            try { File.AppendAllText(_eksikDosya, "= " + s.Replace("\n", "\\n") + "\n> \n"); } catch (Exception) { }
        }
    }
}
