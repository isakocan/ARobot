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
            string ad = r.FotoDosya[i];
            if (_dokular.TryGetValue(ad, out var d)) return d;
            Texture2D t = null;
            string yol = Path.Combine(Klasor, ad);
            try
            {
                if (File.Exists(yol))
                {
                    t = new Texture2D(2, 2, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                    t.LoadImage(File.ReadAllBytes(yol));
                }
            }
            catch (Exception e) { Debug.LogWarning("[Foto] okunamadı: " + e.Message); }
            _dokular[ad] = t;
            return t;
        }

        public static void EskileriSil(List<KayitliRapor> raporlar)
        {
            for (int i = SaklananRapor; i < raporlar.Count; i++)
            {
                var r = raporlar[i];
                if (r.FotoDosya == null || r.FotoDosya.Count == 0) continue;
                foreach (var ad in r.FotoDosya)
                {
                    try { File.Delete(Path.Combine(Klasor, ad)); } catch (Exception) { }
                    if (_dokular.TryGetValue(ad, out var t) && t != null) UnityEngine.Object.Destroy(t);
                    _dokular.Remove(ad);
                }
                r.FotoDosya.Clear();
                r.FotoNot?.Clear();
            }
        }
    }
}
