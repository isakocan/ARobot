using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Turda çekilen fotoğraflar raporla birlikte saklanır. Kareler küçük jpg olarak oyunun kendi klasöründe durur,
    /// rapor yalnız dosya adını tutar. En yeni 20 raporun fotoğrafları kalır.
    /// </summary>
    public static class FotoArsivi
    {
        const int SaklananRapor = 20;
        static string Klasor => Path.Combine(Application.persistentDataPath, Ilerleme.DenemeKaydi ? "fotograflar_ototur" : "fotograflar");
        static readonly Dictionary<string, Texture2D> _dokular = new Dictionary<string, Texture2D>();

        public static void Sakla(KayitliRapor r, List<TurOyunu.FotoKaydi> fotolar)
        {
            foreach (var f in fotolar)
            {
                if (f.Doku == null) continue;
                string ad = $"{DateTime.Now:yyyyMMdd_HHmmss}_{r.FotoDosya.Count + 1}.jpg";
                try
                {
                    Directory.CreateDirectory(Klasor);
                    File.WriteAllBytes(Path.Combine(Klasor, ad), f.Doku.EncodeToJPG(91));
                }
                catch (Exception e) { Debug.LogWarning("[Foto] yazılamadı: " + e.Message); continue; }
                r.FotoDosya.Add(ad);
                r.FotoNot.Add(f.Gecerli ? f.Baslik : "KADRAJ BOŞ");
            }
        }

        /// <summary>Raporun i. fotoğrafı (ilk istendiğinde okunur). Dosya silinmişse null.</summary>
        public static Texture2D Getir(KayitliRapor r, int i)
        {
            if (r?.FotoDosya == null || i < 0 || i >= r.FotoDosya.Count) return null;
            return Oku(r.FotoDosya[i]);
        }

        static Texture2D Oku(string ad)
        {
            string yol = Path.Combine(Klasor, ad);   // deneme kaydı ile gerçek kayıt ayrı klasördedir, önbellek tam yola göredir
            if (_dokular.TryGetValue(yol, out var d)) return d;
            Texture2D t = null;
            try
            {
                if (File.Exists(yol))
                {
                    t = new Texture2D(2, 2, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                    t.LoadImage(File.ReadAllBytes(yol));
                }
            }
            catch (Exception e) { Debug.LogWarning("[Foto] okunamadı: " + e.Message); }
            _dokular[yol] = t;
            return t;
        }

        static string KitapAdi(int tur) => "kitap_" + tur + ".jpg";

        /// <summary>Doğru teşhis edilen türün karesi Saha Kitabı'ndaki sayfasına yapıştırılır. Tür başına tek kare, yenisi eskisinin yerine geçer.</summary>
        public static void KitabaYapistir(int tur, List<TurOyunu.FotoKaydi> fotolar)
        {
            var f = fotolar.FindLast(x => x.Gecerli && x.Tehlike && x.Doku != null) ?? fotolar.FindLast(x => x.Gecerli && x.Doku != null);
            if (f == null) return;
            string yol = Path.Combine(Klasor, KitapAdi(tur));
            try
            {
                Directory.CreateDirectory(Klasor);
                File.WriteAllBytes(yol, f.Doku.EncodeToJPG(88));
            }
            catch (Exception e) { Debug.LogWarning("[Foto] kitaba yazılamadı: " + e.Message); return; }
            if (_dokular.TryGetValue(yol, out var eski) && eski != null) UnityEngine.Object.Destroy(eski);
            _dokular.Remove(yol);
        }

        public static Texture2D KitapFotosu(int tur) => Oku(KitapAdi(tur));

        /// <summary>İlerleme sıfırlanınca kitap da boşalır.</summary>
        public static void KitabiBosalt()
        {
            for (int t = 0; t < 10; t++)
            {
                string yol = Path.Combine(Klasor, KitapAdi(t));
                try { if (File.Exists(yol)) File.Delete(yol); } catch (Exception) { }
                if (_dokular.TryGetValue(yol, out var d) && d != null) UnityEngine.Object.Destroy(d);
                _dokular.Remove(yol);
            }
        }

        public static void EskileriSil(List<KayitliRapor> raporlar)
        {
            for (int i = SaklananRapor; i < raporlar.Count; i++)
            {
                var r = raporlar[i];
                if (r.FotoDosya == null || r.FotoDosya.Count == 0) continue;
                foreach (var ad in r.FotoDosya)
                {
                    string yol = Path.Combine(Klasor, ad);
                    try { File.Delete(yol); } catch (Exception) { }
                    if (_dokular.TryGetValue(yol, out var t) && t != null) UnityEngine.Object.Destroy(t);
                    _dokular.Remove(yol);
                }
                r.FotoDosya.Clear();
                r.FotoNot?.Clear();
            }
        }
    }
}
