using System;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Bütün hisler buradan verilir: parçacık, 3B mekânsal ses, Türkçe spiker, WCAG sınırlı flaş, titreşim, robotun kornası ve farı. Kamerayı asla oynatmaz.</summary>
    public sealed class Efekt
    {
        public readonly Parcaciklar Parca;
        public readonly Ses Ses;
        readonly Varliklar _v;
        /// <summary>Gerçek robot bağlıysa dolu: korna ve far.</summary>
        public RobotSurus Robot;
        public string Korna = "";
        int _altinSira, _yakala;
        float _altinZaman, _flasBakiye = 3f, _flasZaman;

        public Efekt(Varliklar v, Camera kam) { _v = v; Parca = Parcaciklar.Kur(v, kam); Ses = Ses.Kur(v); }

        /// <summary>WCAG 2.3.1: saniyede en çok 3 beyaz parlama.</summary>
        public bool FlasIzin()
        {
            float simdi = Time.unscaledTime;
            _flasBakiye = Mathf.Min(3f, _flasBakiye + (simdi - _flasZaman) * 3f);
            _flasZaman = simdi;
            if (_flasBakiye < 1f) return false;
            _flasBakiye -= 1f;
            return true;
        }

        public void Anons(string ad, bool oncelikli = false, float bekleme = 3.2f) => Ses.Anons(ad, oncelikli, bekleme);

        /// <summary>Elle korna çalındığında telefondan ve bağlıysa robottan ses verir.</summary>
        public void KornaCal()
        {
            Ses.Cal("korna", 0.72f, 1f, 0.03f);
            Titresim.Cal(Titresim.Tik);
            Robot?.Buzzer(Korna == "" ? "EF_ZIL" : Korna);
        }

        /// <param name="deger">altında: dizide kaçıncı, bitişte: sıra, yakalamada: seri</param>
        public void Ver(Olay o, Vector3 yer = default, float deger = 0f)
        {
            const int D = Parcaciklar.Daire, Y = Parcaciklar.YildizBicim;
            switch (o)
            {
                case Olay.Altin:
                    _altinSira = Time.time - _altinZaman < 1.2f ? Mathf.Min(_altinSira + 1, 8) : 0; _altinZaman = Time.time;
                    Parca.Sac(Y, 4 + (_altinSira >= 4 ? 2 : 0), yer, Vector3.up * 0.35f, 0.3f, Ayarlar.Altin, 0.028f, 0.45f, 1.2f);
                    Ses.Cal("powerUp2", 0.45f, Mathf.Pow(1.06f, _altinSira), 0.025f); Titresim.Cal(Titresim.Dokunus); break;
                case Olay.Nitro:
                    Ses.Cal("phaserUp5", 0.55f, 1f, 0.03f);
                    Ses.Cal("phaseJump2", 0.30f, 1.2f, 0.04f);
                    Titresim.Cal(Titresim.Nitro); Robot?.Selektor(); break;
                case Olay.Roket:
                    Halka(yer, Ayarlar.Altin, 16, 0.65f);
                    Ses.Cal("phaserUp5", 0.6f, 1.1f);
                    Ses.Cal("phaseJump2", 0.42f, 1.35f);
                    Ses.Cal("maskot_sevin", 0.34f, 1.08f, 0.08f);
                    Titresim.Cal(Titresim.Nitro); Robot?.Selektor(); break;
                case Olay.HizSeridi:
                    Halka(yer, Ayarlar.Nitro, 16, 0.55f);
                    Ses.Cal("phaserUp3", 0.5f, 1f, 0.03f);
                    Ses.Cal("highUp", 0.25f, 1.1f);
                    Titresim.Cal(Titresim.Serit); break;
                case Olay.KivilcimDoldu:
                    Parca.Sac(Y, 10, yer, Vector3.up * 0.32f, 0.38f, Ayarlar.Kivilcim, 0.026f, 0.45f, 1f);
                    Ses.Cal("twoTone2", 0.35f, 1.1f, 0.04f); Titresim.Cal(Titresim.Doldu); break;
                case Olay.SuperKivilcim:
                    Parca.Sac(Y, 16, yer, Vector3.up * 0.45f, 0.48f, Ayarlar.Renk(0xC65BFF), 0.032f, 0.58f, 0.8f);
                    Ses.Cal("twoTone2", 0.52f, 1.38f);
                    Ses.Cal("highUp", 0.32f, 1.25f);
                    Titresim.Cal(Titresim.Kivilcim); break;
                case Olay.KivilcimNitro:
                    Ses.Cal("phaserUp3", 0.55f, deger > 1.5f ? 1.32f : 1.15f);
                    Ses.Cal("phaseJump2", 0.32f, deger > 1.5f ? 1.4f : 1.2f);
                    Titresim.Cal(Titresim.Kivilcim); break;
                case Olay.RuzgarNitro:
                    Halka(yer, Ayarlar.Nitro, 14, 0.52f);
                    Ses.Cal("phaserUp5", 0.5f, 1.25f);
                    Ses.Cal("laser3", 0.24f, 1.3f, 0.05f);
                    Titresim.Cal(Titresim.Nitro); break;
                case Olay.HalkaKapi:
                    Halka(yer, Ayarlar.Altin, 18, 0.60f);
                    Parca.Sac(Y, 16, yer, Vector3.up * 0.48f, 0.50f, Ayarlar.Nitro, 0.032f, 0.60f, 1.0f);
                    Ses.Cal("powerUp10", 0.55f, 1.15f);
                    Ses.Cal("phaseJump2", 0.38f, 1.3f);
                    Ses.Cal("maskot_sevin", 0.34f, 1.02f, 0.10f);
                    Titresim.Cal(Titresim.Halka); break;
                case Olay.KuleSarj:
                    Halka(yer, Ayarlar.Nitro, 14, 0.55f);
                    Parca.Sac(Y, 14, yer, Vector3.up * 0.38f, 0.45f, Color.Lerp(Ayarlar.Nitro, Ayarlar.Altin, 0.35f), 0.030f, 0.55f, 0.6f);
                    Ses.Cal("kule_sarj", 0.65f, 1f, 0.04f);
                    Titresim.Cal(Titresim.Kule); break;
                case Olay.Sonar:
                    Halka(yer, Ayarlar.Nitro, 24, 1.25f);
                    Ses.Cal("phaserUp5", 0.6f, 0.9f);
                    Ses.Cal("laser3", 0.38f, 0.85f);
                    Titresim.Cal(Titresim.Kule); Robot?.Selektor(); break;
                case Olay.KalkanKirildi:
                    Halka(yer, Ayarlar.Nitro, 16, 0.72f);
                    Parca.Sac(Y, 20, yer, Vector3.up * 0.48f, 0.68f, Ayarlar.Nitro, 0.034f, 0.62f, 1.4f);
                    Ses.Cal3B("impact", yer, 0.60f, 1.55f, 0.05f);
                    Ses.Cal3B("laser6", yer, 0.48f, 1.15f, 0.05f);
                    Titresim.Cal(Titresim.Mukemmel); break;
                case Olay.Engel:
                    Parca.Sac(D, 12, yer + Vector3.up * 0.04f, Vector3.up * 0.1f, 0.35f, Color.white, 0.05f, 0.5f, 0f);
                    Parca.Sac(D, Ayarlar.EngelAltin, yer + Vector3.up * 0.08f, Vector3.up, 0.5f, Ayarlar.Altin, 0.045f, 0.9f, 3f);
                    Ses.Cal("impact", 0.8f, 1f, 0.05f); Ses.Cal("lowDown", 0.45f); Titresim.Cal(Titresim.Engel); Robot?.Buzzer("EF_HASAR"); break;
                case Olay.Carpisma:
                    Parca.Sac(Y, 8, yer + Vector3.up * 0.05f, Vector3.up * 0.4f, 0.5f, Color.white, 0.025f, 0.4f, 1.5f);
                    Ses.Cal("impact", 0.35f, 1.4f, 0.08f); Titresim.Cal(Titresim.Carpisma); break;
                case Olay.Gecti:
                    Parca.Sac(Y, 10, yer + Vector3.up * 0.06f, Vector3.up * 0.4f, 0.45f, Ayarlar.Altin, 0.024f, 0.45f, 1.2f);
                    Ses.Cal3B("twoTone2", yer, 0.52f, 1.05f, 0.04f);
                    Ses.Cal("maskot_sevin", 0.30f, 1.12f, 0.10f);
                    Titresim.Cal(Titresim.Gecti); break;
                case Olay.Tik: Ses.Cal("tone1", 0.6f); Titresim.Cal(Titresim.Tik); Robot?.Buzzer("EF_TIK"); break;
                case Olay.Basla: Ses.Cal("threeTone2", 0.7f); Titresim.Cal(Titresim.Basla); Robot?.Buzzer("EF_ZIL"); break;
                case Olay.Tur: Ses.Cal("twoTone2", 0.5f, 1.2f); Titresim.Cal(Titresim.Tur); break;
                case Olay.SonTur: Ses.Cal("jingles_HIT05", 0.7f); Ses.Cal("seyirci_cosku", 0.38f, 1f, 0.04f); Titresim.Cal(Titresim.Tur); break;
                case Olay.Bitis:
                    Parca.KonfetiSac(yer + Vector3.up * 0.15f, 48);
                    if (deger < 1.5f) { Ses.Cal("zafer_fanfar", 0.85f); Ses.Cal("seyirci_cosku", 0.48f); }
                    else Ses.Cal("jingles_PIZZA07", 0.8f);
                    Titresim.Cal(Titresim.Bitis);
                    if (Robot != null) { for (int i = 0; i < 3; i++) Robot.Selektor(); Robot.Buzzer(Korna == "" ? "EF_ZIL" : Korna); }
                    break;
                case Olay.Dugme: Ses.Cal("click1", 0.55f, 1f, 0.06f); Titresim.Cal(Titresim.Dokunus); break;
                case Olay.Isaret: Ses.Cal("switch14", 0.45f, 1.15f, 0.05f); Ses.Cal("twoTone2", 0.35f, 1.3f); Titresim.Cal(Titresim.Isaret); break;
                case Olay.PistHazir: Ses.Cal("jingles_HIT05", 0.7f); Titresim.Cal(Titresim.Hazir); break;
                case Olay.YaratikCikti:
                    Halka(yer, Ayarlar.Yildiz, 12, 0.40f);
                    Parca.Sac(D, 8, yer, Vector3.up * 0.25f, 0.22f, Color.white, 0.04f, 0.45f, 0f);
                    Ses.Cal3B("pepSound" + UnityEngine.Random.Range(1, 6), yer, 0.48f, 1f, 0.08f);
                    Ses.Cal3B("highUp", yer, 0.24f, 1.2f, 0.06f); Titresim.Cal(Titresim.Cikti);
                    break;
                case Olay.Atis: Ses.Cal("top_at", 0.55f, 1f, 0.06f); Titresim.Cal(Titresim.Atis); break;
                case Olay.Yakalandi:
                case Olay.Mukemmel:
                    bool m = o == Olay.Mukemmel;
                    int ekstra = Mathf.Clamp(Mathf.RoundToInt(deger), 0, 6) * 2;
                    Parca.Sac(Y, (m ? 20 : 12) + ekstra, yer, Vector3.up * 0.42f, 0.52f, m ? Ayarlar.RakipRengi : Ayarlar.Altin, 0.035f, 0.62f, 1.2f);
                    if (m)
                    {
                        Halka(yer, Ayarlar.Altin, 16, 0.60f);
                        Ses.Cal3B("powerUp11", yer, 0.62f, 1.05f, 0.04f);
                        Ses.Cal("jingles_SAX07", 0.42f, 1.05f);
                        Ses.Cal("maskot_sevin", 0.34f, 1.05f, 0.10f);
                    }
                    else
                    {
                        Ses.Cal3B("powerUp7", yer, 0.58f, 1f, 0.05f);
                    }
                    Titresim.Cal(m ? Titresim.Mukemmel : Titresim.Yakalandi);
                    if (++_yakala % 5 == 0) Robot?.Buzzer("EF_YAKALANDI");
                    break;
                case Olay.Kacti:
                    Parca.Sac(D, 8, yer, Vector3.up * 0.15f, 0.3f, Color.white, 0.04f, 0.45f, 0f);
                    Ses.Cal3B("phaserDown2", yer, 0.45f, 1f, 0.05f); Titresim.Cal(Titresim.Kacti); break;
                case Olay.Kutu:
                    Parca.KonfetiSac(yer, 14); Parca.Sac(Y, 12, yer, Vector3.up * 0.45f, 0.55f, Ayarlar.Altin, 0.030f, 0.6f, 1.2f);
                    Ses.Cal("powerUp10", 0.50f, 1.1f, 0.03f); Titresim.Cal(Titresim.Halka); break;
                case Olay.GucGeldi:
                    Halka(yer, deger == (int)GucTuru.Miknatis ? Ayarlar.Renk(0xFF4B55) : deger == (int)GucTuru.Kalkan ? Ayarlar.Nitro : Ayarlar.Altin, 16, 0.6f);
                    Ses.Cal("powerUp7", 0.55f, 1.15f); Ses.Cal("maskot_sevin", 0.30f, 1.1f, 0.08f); Titresim.Cal(Titresim.Hazir); Robot?.Selektor(); break;
                case Olay.TopAtildi: Ses.Cal("top_at", 0.6f, 1f, 0.05f); Titresim.Cal(Titresim.Atis); break;
                case Olay.RakipVuruldu:
                    Parca.Sac(Y, 18, yer + Vector3.up * 0.06f, Vector3.up * 0.5f, 0.6f, Ayarlar.Altin, 0.032f, 0.65f, 1.4f); Parca.Sac(D, 8, yer + Vector3.up * 0.04f, Vector3.up * 0.1f, 0.35f, Color.white, 0.045f, 0.5f, 0f);
                    Ses.Cal3B("impact", yer, 0.65f, 1.2f, 0.05f); Ses.Cal("powerUp11", 0.45f); Titresim.Cal(Titresim.Mukemmel); Robot?.Selektor(); break;
                case Olay.RakipKaydi:
                    Parca.Sac(D, 9, yer + Vector3.up * 0.04f, Vector3.up * 0.1f, 0.32f, Color.white, 0.045f, 0.5f, 0f); Ses.Cal3B("impact", yer, 0.5f, 1.1f, 0.06f); break;
                case Olay.KalkanKorudu:
                    Halka(yer, Ayarlar.Nitro, 18, 0.75f); Parca.Sac(Parcaciklar.BaloncukBicim, 14, yer + Vector3.up * 0.05f, Vector3.up * 0.35f, 0.5f, Ayarlar.Renk(0xA8EEFF), 0.034f, 0.8f, 0f);
                    Ses.Cal("impact", 0.45f, 1.5f, 0.04f); Ses.Cal("laser6", 0.40f, 1.2f); Titresim.Cal(Titresim.Mukemmel); Robot?.Selektor(); break;
                case Olay.YagmurAltin: Ver(Olay.Altin, yer); break;
                case Olay.Odul: Ses.Cal("jingles_PIZZA07", 0.7f); Titresim.Cal(Titresim.Hazir); break;
            }
        }

        void Halka(Vector3 yer, Color renk, int adet, float hiz)
        {
            for (int i = 0; i < adet; i++)
            {
                float a = i * Mathf.PI * 2f / adet;
                Parca.Sac(Parcaciklar.Daire, 1, yer, new Vector3(Mathf.Cos(a) * hiz, 0.03f, Mathf.Sin(a) * hiz), 0f, renk, 0.03f, 0.4f, 0f);
            }
        }

        /// <param name="i">rastgele sayı: çok renkli izlerde hangi renk</param>
        public static Color IzRengi(string tur, int i, bool nitro = false)
        {
            switch (tur)
            {
                case "gokkusagi": return Color.HSVToRGB(Mathf.Repeat(Time.time * 0.9f, 1f), 0.75f, 1f);
                case "kalp": return Ayarlar.Renk(0xFF5C8A);
                case "yildiz": return Ayarlar.Altin;
                case "konfeti": return Parcaciklar.Konfeti[i % Parcaciklar.Konfeti.Length];
                case "kar": return i % 3 == 0 ? Color.white : Ayarlar.Renk(0xBFE9FF);
                case "baloncuk": return i % 3 == 0 ? Ayarlar.Renk(0xFFC6EE) : i % 3 == 1 ? Ayarlar.Renk(0xA8EEFF) : Ayarlar.Renk(0xD8CCFF);
                case "simsek": return i % 2 == 0 ? Ayarlar.Renk(0xFFE94A) : Ayarlar.Renk(0x7FE3FF);
                case "nota": return Color.HSVToRGB((i % 5) / 5f, 0.6f, 1f);
                case "alev": return i % 3 == 0 ? Ayarlar.Renk(0xFFD23A) : i % 3 == 1 ? Ayarlar.Renk(0xFF8A1E) : Ayarlar.Renk(0xFF4A1C);
                default: return nitro ? (i % 2 == 0 ? Ayarlar.Nitro : Color.white) : Ayarlar.Yildiz;
            }
        }

        public static int IzBicimi(string tur) => tur == "yildiz" ? Parcaciklar.YildizBicim : tur == "kalp" ? Parcaciklar.KalpBicim : tur == "konfeti" ? Parcaciklar.KareBicim : tur == "kar" ? Parcaciklar.KarBicim
            : tur == "baloncuk" ? Parcaciklar.BaloncukBicim : tur == "simsek" ? Parcaciklar.SimsekBicim : tur == "nota" ? Parcaciklar.NotaBicim : Parcaciklar.Daire;

        /// <summary>Tekerlerin arkasından çıkan iz. Sahibin taktığı ize göre değişir.</summary>
        public void Iz(Vector3 teker, Vector3 geri, string tur, bool nitro, float guc)
        {
            Color r = IzRengi(tur, UnityEngine.Random.Range(0, 100), nitro);
            int b = IzBicimi(tur);
            bool ozel = tur != "duman" && tur != "";
            Parca.Sac(b, 1, teker, geri * (nitro ? 0.35f : 0.12f) + Vector3.up * (tur == "baloncuk" || tur == "nota" || tur == "alev" ? 0.26f : nitro ? 0.12f : 0.05f), nitro ? 0.08f : 0.04f, r, (ozel ? 0.024f : nitro ? 0.02f : 0.011f) * guc, ozel ? 0.55f : 0.32f, 0f);
        }
    }
}
