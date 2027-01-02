using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    public enum EngelTur { Koni, Benzin, Lastik, Yengec }

    /// <summary>
    /// Yolun sürprizleri: dört tür engel, her turda bir rampa ve tepesinde bir yıldız (kullanıcı, 27 Ara: "5 güç ne lan, oyun basit olsun").
    /// Rampa oyunda uçurur, robot yerde aynı hızla gider. Yıldız beş saniye parlatır: çarpma yok, altınlar kendiliğinden gelir, robot bir kademe hızlanır.
    /// </summary>
    public sealed partial class YarisOyunu
    {
        /// <summary>i numaralı engelin türü.</summary>
        public EngelTur[] Turler { get; private set; }
        System.Random _sans;

        /// <summary>Yengeç yolu yan yan geçer, ötekiler yerinde durur.</summary>
        public float EngelD(int i)
        {
            if (Turler[i] != EngelTur.Yengec) return Engeller[i].d;
            float p = Mathf.Repeat(_zaman / Ayarlar.YengecSure + i * 0.37f, 1f), u = p < 0.5f ? Mathf.InverseLerp(0.06f, 0.44f, p) : 1f - Mathf.InverseLerp(0.56f, 0.94f, p);
            return Mathf.Lerp(-Ayarlar.YengecYan, Ayarlar.YengecYan, Mathf.SmoothStep(0f, 1f, u));
        }
        /// <summary>Yengeç şu an yürüyor mu.</summary>
        public bool EngelYuruyor(int i) { float p = Mathf.Repeat(_zaman / Ayarlar.YengecSure + i * 0.37f, 1f); return p > 0.06f && p < 0.44f || p > 0.56f && p < 0.94f; }

        void SurprizDiz(int tohum)
        {
            var r = _sans = new System.Random(unchecked((int)Convert.ToUInt32(Pist.Id, 16) ^ tohum * 104729 ^ 77));
            Turler = new EngelTur[Engeller.Length];
            var torba = new List<EngelTur>();
            for (int i = 0; i < Turler.Length; i++)
            {
                if (torba.Count == 0) for (int k = 0; k < 4; k++) torba.Insert(r.Next(torba.Count + 1), (EngelTur)k);      // her yarışta hepsi görülür, sırası değişir
                Turler[i] = torba[0]; torba.RemoveAt(0);
            }
            if (Pist.Duz == null) Rampa = RampaYeri(Pist.Boy * 0.30f, Pist.Boy * 0.62f);
        }

        // ---------------------------------------------------------------- rampa ve yıldız
        public const float RampaBoy = 0.30f, RampaYuk = 0.082f, UcusBoy = 0.34f, UcusSure = 1.05f, YildizSure = 5f, YildizIleri = 0.17f;
        /// <summary>Rampanın tur içindeki yeri. Düz pistte rampa yoktur (−1).</summary>
        public float Rampa { get; private set; } = -1f;
        /// <summary>Yıldızın kalan süresi.</summary>
        public float Yildiz { get; private set; }
        float _ucus = -1f; int _kalkisTur = -1, _yildizTur = -1;
        /// <summary>Oyuncu havadaysa uçuşun neresinde (0..1), yerdeyse eksi.</summary>
        public float UcusT => _ucus < 0f ? -1f : _ucus / UcusSure;

        /// <summary>Verilen aralıkta en düz ve en boş yer.</summary>
        float RampaYeri(float bas, float son)
        {
            float iyi = bas, en = float.MaxValue;
            for (float s = bas; s < son; s += 0.1f)
            {
                float e = 0f; for (float x = -0.4f; x < 1f; x += 0.1f) e += Mathf.Abs(Mathf.DeltaAngle(Pist.YawS(s + x), Pist.YawS(s + x + 0.1f)));
                foreach (var l in new[] { Engeller, Seritler }) foreach (var o in l) { float f = Mathf.Repeat(o.s - s + 1f, Pist.Boy) - 1f; if (f > -0.45f && f < 0.75f) e += 60f; }
                if (e < en) { en = e; iyi = s; }
            }
            return iyi;
        }

        /// <summary>Uçuşun t anındaki (0..1) yüksekliği.</summary>
        public static float UcusYuk(float t) => Mathf.Lerp(RampaYuk, 0f, t) + 4f * 0.150f * t * (1f - t);

        /// <summary>Rampanın ve uçuş yolunun s'deki yüksekliği: altınlar da yayın üstünde durur.</summary>
        public float RampaYuksek(float s)
        {
            if (Rampa < 0f) return 0f;
            float x = Mathf.Repeat(s - Rampa, Pist.Boy); if (x < RampaBoy) return RampaYuk * x / RampaBoy;
            float t = (x - RampaBoy) / UcusBoy; return t < 1f ? UcusYuk(t) : 0f;
        }

        /// <summary>tur (0'dan başlar) içindeki yıldızın yarış yolundaki yeri.</summary>
        public float YildizS(int tur) => tur * Pist.Boy + Rampa + RampaBoy + YildizIleri;
        public bool YildizVar(int tur) => Rampa >= 0f && tur > _yildizTur && tur < TurSayisi;
        /// <summary>Araba rampada ya da havada: engele çarpmaz.</summary>
        bool Havada => Rampa >= 0f && (_ucus >= 0f || Mathf.Repeat(Oyuncu.S - Rampa, Pist.Boy) < RampaBoy);

        /// <summary>Gökten ya da devden gelen altın. S yarış yolu (turlar dâhil), Yas eksiyken daha düşmemiştir.</summary>
        public sealed class EkAltin { public float S, D, Yas; public bool Alindi; }
        public readonly List<EkAltin> Yagmur = new List<EkAltin>();
        /// <summary>Dünyanın yıldızı (helikopter, uçan daire, dev) yola altın atar.</summary>
        public void AltinAt(float s, int yan, float bekle) { if (Durum == YarisDurumu.Yaris && s < Toplam - 0.2f) Yagmur.Add(new EkAltin { S = s, D = yan * Ayarlar.SeritYan, Yas = -bekle }); }

        void SurprizGuncelle(float dt)
        {
            Yildiz = Mathf.Max(0f, Yildiz - dt);
            if (Rampa >= 0f)
            {
                if (_ucus >= 0f && (_ucus += dt) >= UcusSure) { _ucus = -1f; Oldu?.Invoke(Olay.Inis, 0f); }
                int k = Mathf.FloorToInt((Oyuncu.S - Rampa - RampaBoy) / Pist.Boy);
                if (k > _kalkisTur) { _kalkisTur = k; if (Oyuncu.S < k * Pist.Boy + Rampa + RampaBoy + 0.3f) { _ucus = 0f; Oldu?.Invoke(Olay.Kalkis, k); } }
                if (k > _yildizTur && Oyuncu.S >= YildizS(k) - 0.03f) { _yildizTur = k; Yildiz = YildizSure; Oldu?.Invoke(Olay.Yildiz, k); }
            }
            for (int i = Yagmur.Count - 1; i >= 0; i--)
            {
                var a = Yagmur[i]; a.Yas += dt; float f = a.S - Oyuncu.S;
                if (a.Alindi || f < -0.45f) { Yagmur.RemoveAt(i); continue; }
                if (a.Yas < 0.3f || f > AltinOn || f < -Ayarlar.AltinYari || Yildiz <= 0f && Mathf.Abs(a.D - Oyuncu.D) > Ayarlar.AltinYana) continue;
                a.Alindi = true; AltinAl(Ayarlar.NitroAltin * 0.5f); Oldu?.Invoke(Olay.YagmurAltin, i);
            }
        }

        /// <summary>Altın ne kadar önden alınır: yıldız bütün şeritlerden çeker.</summary>
        float AltinOn => Yildiz > 0f ? 0.24f : Ayarlar.AltinYari;
        void AltinAl(float nitro) { Altin++; ToplananAltin++; AltinHizi = Mathf.Min(1f, AltinHizi + 1f / Ayarlar.AltinDolu); Depo = Mathf.Min(1f, Depo + nitro); }

        internal void RakipKaydi(int engel) => Oldu?.Invoke(Olay.RakipKaydi, engel);
    }
}
