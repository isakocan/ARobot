using System;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Bütün hisler buradan verilir: parçacık, ses, titreşim, robotun kornası ve farı. Başka hiçbir yer bunları başlatmaz. Kamerayı asla oynatmaz.</summary>
    public sealed class Efekt
    {
        public readonly Parcaciklar Parca;
        public readonly Ses Ses;
        readonly Varliklar _v;
        /// <summary>Gerçek robot bağlıysa dolu: korna ve far.</summary>
        public RobotSurus Robot;
        public string Korna = "";
        int _altinSira, _yakala; float _altinZaman;

        public Efekt(Varliklar v, Camera kam) { _v = v; Parca = Parcaciklar.Kur(v, kam); Ses = Ses.Kur(v); }

        /// <param name="deger">altında: dizide kaçıncı, bitişte: sıra</param>
        public void Ver(Olay o, Vector3 yer = default, float deger = 0f)
        {
            const int D = Parcaciklar.Daire, Y = Parcaciklar.YildizBicim;
            switch (o)
            {
                case Olay.Altin:
                    _altinSira = Time.time - _altinZaman < 1.2f ? Mathf.Min(_altinSira + 1, 8) : 0; _altinZaman = Time.time;
                    Parca.Sac(Y, 4, yer, Vector3.up * 0.35f, 0.3f, Ayarlar.Altin, 0.028f, 0.45f, 1.2f);
                    Ses.Cal("powerUp2", 0.45f, Mathf.Pow(1.06f, _altinSira)); Titre(15, 90); break;
                case Olay.Nitro: Ses.Cal("phaserUp5", 0.55f); Titre(60, 160); Robot?.Selektor(); break;
                case Olay.Roket: Ses.Cal("phaserUp5", 0.6f, 1.1f); Titre(60, 160); Robot?.Selektor(); break;
                case Olay.HizSeridi: Halka(yer, Ayarlar.Nitro, 14, 0.5f); Ses.Cal("phaserUp3", 0.5f); Titre(40, 130); break;
                case Olay.KivilcimDoldu: Parca.Sac(Y, 8, yer, Vector3.up * 0.3f, 0.35f, Ayarlar.Kivilcim, 0.026f, 0.45f, 1f); break;
                case Olay.KivilcimNitro: Ses.Cal("phaserUp3", 0.5f, 1.15f); Titre(40, 130); break;
                case Olay.Engel:
                    Parca.Sac(D, 10, yer + Vector3.up * 0.04f, Vector3.up * 0.1f, 0.35f, Color.white, 0.05f, 0.5f, 0f);
                    Parca.Sac(D, Ayarlar.EngelAltin, yer + Vector3.up * 0.08f, Vector3.up, 0.5f, Ayarlar.Altin, 0.045f, 0.9f, 3f);
                    Ses.Cal("impact", 0.8f); Ses.Cal("lowDown", 0.4f); Titre(120, 230); Robot?.Buzzer("EF_HASAR"); break;
                case Olay.Carpisma: Parca.Sac(Y, 8, yer + Vector3.up * 0.05f, Vector3.up * 0.4f, 0.5f, Color.white, 0.025f, 0.4f, 1.5f); Ses.Cal("impact", 0.35f, 1.4f); Titre(30, 120); break;
                case Olay.Gecti: Parca.Sac(Y, 8, yer + Vector3.up * 0.06f, Vector3.up * 0.4f, 0.45f, Ayarlar.Altin, 0.022f, 0.45f, 1.2f); Ses.Cal("twoTone2", 0.5f); Titre(30, 120); break;
                case Olay.Tik: Ses.Cal("tone1", 0.6f); Titre(30, 120); Robot?.Buzzer("EF_TIK"); break;
                case Olay.Basla: Ses.Cal("threeTone2", 0.7f); Titre(90, 200); Robot?.Buzzer("EF_ZIL"); break;
                case Olay.Tur: Ses.Cal("twoTone2", 0.5f, 1.2f); Titre(30, 120); break;
                case Olay.SonTur: Ses.Cal("jingles_HIT05", 0.7f); Titre(60, 160); break;
                case Olay.Bitis:
                    Parca.KonfetiSac(yer + Vector3.up * 0.15f, 40);
                    Ses.Cal(deger < 1.5f ? "jingles_STEEL10" : "jingles_PIZZA07", 0.8f); Titre(200, 220);
                    if (Robot != null) { for (int i = 0; i < 3; i++) Robot.Selektor(); Robot.Buzzer(Korna == "" ? "EF_ZIL" : Korna); }
                    break;
                case Olay.Dugme: Ses.Cal("click1", 0.6f); Titre(10, 80); break;
                case Olay.Isaret: Ses.Cal("twoTone2", 0.4f, 1.3f); Titre(20, 100); break;
                case Olay.PistHazir: Ses.Cal("jingles_HIT05", 0.7f); Titre(90, 200); break;
                case Olay.YaratikCikti: Halka(yer, Ayarlar.Yildiz, 10, 0.35f); Parca.Sac(D, 6, yer, Vector3.up * 0.25f, 0.2f, Color.white, 0.04f, 0.45f, 0f); Ses.Cal("pepSound" + UnityEngine.Random.Range(1, 6), 0.35f); break;
                case Olay.Atis: Ses.Cal("phaserUp3", 0.25f, 1.5f); Titre(12, 80); break;
                case Olay.Yakalandi:
                case Olay.Mukemmel:
                    bool m = o == Olay.Mukemmel;
                    Parca.Sac(Y, m ? 20 : 12, yer, Vector3.up * 0.4f, 0.5f, m ? Ayarlar.RakipRengi : Ayarlar.Altin, 0.035f, 0.6f, 1.2f);
                    Ses.Cal(m ? "powerUp11" : "powerUp7", 0.55f); Titre(m ? 90 : 60, 180);
                    if (++_yakala % 5 == 0) Robot?.Buzzer("EF_YAKALANDI");
                    break;
                case Olay.Kacti: Parca.Sac(D, 8, yer, Vector3.up * 0.15f, 0.3f, Color.white, 0.04f, 0.45f, 0f); Ses.Cal("phaserDown2", 0.4f); Titre(20, 90); break;
                case Olay.Odul: Ses.Cal("jingles_PIZZA07", 0.7f); Titre(90, 180); break;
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

        /// <summary>Tekerlerin arkasından çıkan iz. Sahibin taktığı ize göre değişir.</summary>
        public void Iz(Vector3 teker, Vector3 geri, string tur, bool nitro, float guc)
        {
            Color r = tur == "gokkusagi" ? Color.HSVToRGB(Mathf.Repeat(Time.time * 0.9f, 1f), 0.75f, 1f) : tur == "kalp" ? Ayarlar.Renk(0xFF5C8A) : tur == "yildiz" ? Ayarlar.Altin
                : tur == "konfeti" ? Parcaciklar.Konfeti[UnityEngine.Random.Range(0, Parcaciklar.Konfeti.Length)] : nitro ? (UnityEngine.Random.value < 0.5f ? Ayarlar.Nitro : Color.white) : Ayarlar.Yildiz;
            int b = tur == "yildiz" ? Parcaciklar.YildizBicim : tur == "kalp" ? Parcaciklar.KalpBicim : tur == "konfeti" ? Parcaciklar.KareBicim : Parcaciklar.Daire;
            bool ozel = tur != "duman" && tur != "";
            Parca.Sac(b, 1, teker, geri * (nitro ? 0.35f : 0.12f) + Vector3.up * (nitro ? 0.12f : 0.05f), nitro ? 0.08f : 0.04f, r, (ozel ? 0.024f : nitro ? 0.02f : 0.011f) * guc, ozel ? 0.55f : 0.32f, 0f);
        }

        public static void Titre(long ms, int siddet)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var act = up.GetStatic<AndroidJavaObject>("currentActivity");
                using var vib = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                if (vib == null) return;
                using var ve = new AndroidJavaClass("android.os.VibrationEffect");
                using var e = ve.CallStatic<AndroidJavaObject>("createOneShot", ms, siddet);
                vib.Call("vibrate", e);
            }
            catch (Exception) { }
#endif
        }
    }
}
