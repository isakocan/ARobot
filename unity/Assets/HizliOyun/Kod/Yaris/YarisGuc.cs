using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    public enum EngelTur { Koni, Benzin, Lastik, Yengec }
    public enum GucTuru { Yok, Miknatis, Kalkan, Turbo, Top, Yagmur }

    /// <summary>
    /// Yarışın sürprizleri (kullanıcı, 27 Ara: "daha fazla mevzu, rastgelelik, etkileşim olsun"): dört tür engel ve sürpriz kutuları.
    /// Kutudan çıkan güç kendiliğinden çalışır, öğrenilecek yeni düğme yoktur. Turbo robotu ancak var olan hız sınırına kadar hızlandırır.
    /// </summary>
    public sealed partial class YarisOyunu
    {
        /// <summary>i numaralı engelin türü.</summary>
        public EngelTur[] Turler { get; private set; }
        public (float s, float d)[] Kutular { get; private set; }
        int[] _kutuTur;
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
            // Kutular yolu üç şeritte kaplar (hangi şeritte olursan ol birini alırsın). Engelden, altından ve hız şeridinden en uzak yerlere konur
            var sira = new List<float>(); int adet = Mathf.Clamp(Mathf.FloorToInt(Pist.Boy / 5.5f), 1, 4);
            for (int n = 0; n < adet; n++)
            {
                float iyi = 0f, puan = -1f;
                for (float s = 1.5f; s < Pist.Boy - 0.5f; s += 0.1f)
                {
                    if (Pist.Duz != null && (Pist.Duz.Parca(s) % 2 == 1 || Pist.Duz.UcaYakin(s))) continue;
                    float u = 9f;
                    foreach (var e in Engeller) u = Mathf.Min(u, Halka(e.s, s) - 0.1f);
                    foreach (var e in Seritler) u = Mathf.Min(u, Halka(e.s, s) - 0.15f);
                    foreach (var a in Altinlar) u = Mathf.Min(u, Halka(a.s, s) + 0.1f);
                    if (u < 0.22f) continue;
                    foreach (float q in sira) if (Halka(q, s) < Pist.Boy / (adet + 1f)) u = -9f;
                    u = Mathf.Min(u, 0.55f) + 0.35f * (float)r.NextDouble();
                    if (u > puan) { puan = u; iyi = s; }
                }
                if (puan > 0f) sira.Add(iyi);
            }
            var l = new List<(float, float)>();
            foreach (float s in sira) for (int y = -1; y <= 1; y++) l.Add((s, y * Ayarlar.SeritYan));
            Kutular = l.ToArray(); _kutuTur = Dolu(Kutular.Length);
        }

        float Halka(float a, float b) { float u = Mathf.Repeat(a - b, Pist.Boy); return Mathf.Min(u, Pist.Boy - u); }

        public bool KutuVar(int i) { int k = KopyaTur(Kutular[i].s, Oyuncu.S - 0.3f); return _kutuTur[i] < k && k * Pist.Boy + Kutular[i].s < Toplam - 1f; }

        // ---------------------------------------------------------------- güç
        /// <summary>Kutu açıldı, simgeler dönüyor: kalan süre.</summary>
        public float Cekilis { get; private set; }
        public GucTuru GucTur { get; private set; }
        public float GucKalan { get; private set; }
        public float GucSure { get; private set; } = 1f;
        public bool KalkanAcik => GucTur == GucTuru.Kalkan;
        public bool MiknatisAcik => GucTur == GucTuru.Miknatis;
        GucTuru _onceki; float _topVaris = -1f; int _topHedef = -1;

        /// <summary>Altın yağmurunun yere düşen altınları. S yarış yolu (turlar dâhil).</summary>
        public sealed class EkAltin { public float S, D, Yas; public bool Alindi; }
        public readonly List<EkAltin> Yagmur = new List<EkAltin>();

        int TopHedefi()
        {
            int iyi = -1; float e = 6f;
            for (int i = 0; i < Rakipler.Length; i++)
            {
                float f = Rakipler[i].S - Oyuncu.S; if (Rakipler[i].Bitirdi || Rakipler[i].Takla > 0f || f < 0.15f) continue;      // önündeki en yakın rakip, hayaletlere değmez
                if (f < e) { e = f; iyi = i; }
            }
            return iyi;
        }

        void GucCek()
        {
            var l = new List<GucTuru> { GucTuru.Miknatis, GucTuru.Miknatis, GucTuru.Kalkan, GucTuru.Kalkan, GucTuru.Turbo, GucTuru.Turbo, GucTuru.Yagmur, GucTuru.Yagmur };
            if (TopHedefi() >= 0) for (int i = 0; i < 4; i++) l.Add(GucTuru.Top);      // geride kalana daha çok top çıkar, yarış kopmaz
            l.RemoveAll(x => x == _onceki);
            GucVer(l[_sans.Next(l.Count)]);
        }

        /// <summary>Gücü başlatır (denemede doğrudan çağrılır).</summary>
        public void GucVer(GucTuru g)
        {
            if (g == GucTuru.Top && TopHedefi() < 0) g = GucTuru.Turbo;
            _onceki = GucTur = g; GucSure = g == GucTuru.Kalkan ? 15f : g == GucTuru.Miknatis ? 7f : g == GucTuru.Turbo ? Ayarlar.SeritNitro : g == GucTuru.Yagmur ? 5f : 1.2f; GucKalan = GucSure;
            if (g == GucTuru.Turbo) { _bedava = Mathf.Max(_bedava, Ayarlar.SeritNitro); _serit = Ayarlar.SeritNitro; Depo = 1f; }
            else if (g == GucTuru.Top) { _topHedef = TopHedefi(); _topVaris = Ayarlar.TopUcus; Oldu?.Invoke(Olay.TopAtildi, _topHedef); }
            else if (g == GucTuru.Yagmur)
            {
                Yagmur.Clear();
                for (int k = 0; k < 9; k++)
                {
                    int bos = _sans.Next(3) - 1; float s = Oyuncu.S + 0.8f + k * 0.20f; if (s > Toplam - 0.2f) break;
                    for (int y = -1; y <= 1; y++) if (y != bos) Yagmur.Add(new EkAltin { S = s, D = y * Ayarlar.SeritYan, Yas = -k * 0.09f });
                }
            }
            Oldu?.Invoke(Olay.GucGeldi, (int)g);
        }

        void GucGuncelle(float dt)
        {
            if (Cekilis > 0f && (Cekilis -= dt) <= 0f) { Cekilis = 0f; GucCek(); }
            if (GucTur != GucTuru.Yok && (GucKalan -= dt) <= 0f) { GucTur = GucTuru.Yok; GucKalan = 0f; }
            if (_topVaris > 0f && (_topVaris -= dt) <= 0f && _topHedef >= 0) { Rakipler[_topHedef].Takla = Ayarlar.EngelSure; Oldu?.Invoke(Olay.RakipVuruldu, _topHedef); }
            for (int i = 0; i < Kutular.Length; i++)
            {
                var (s, d) = Kutular[i]; int k = Mathf.RoundToInt((Oyuncu.S - s) / Pist.Boy);
                if (_kutuTur[i] >= k || !KutuVar(i) || Mathf.Abs(k * Pist.Boy + s - Oyuncu.S) > 0.09f || Mathf.Abs(d - Oyuncu.D) > 0.085f) continue;
                _kutuTur[i] = k; Cekilis = Ayarlar.CekilisSure; Oldu?.Invoke(Olay.Kutu, i); break;
            }
            for (int i = Yagmur.Count - 1; i >= 0; i--)
            {
                var a = Yagmur[i]; a.Yas += dt; float f = a.S - Oyuncu.S;
                if (a.Alindi || f < -0.45f) { Yagmur.RemoveAt(i); continue; }
                if (a.Yas < 0.3f || f > Ayarlar.AltinYari || f < -Ayarlar.AltinYari || Mathf.Abs(a.D - Oyuncu.D) > Ayarlar.AltinYana) continue;
                a.Alindi = true; AltinAl(Ayarlar.NitroAltin * 0.5f); Oldu?.Invoke(Olay.YagmurAltin, i);
            }
        }

        void AltinAl(float nitro) { Altin++; ToplananAltin++; AltinHizi = Mathf.Min(1f, AltinHizi + 1f / Ayarlar.AltinDolu); Depo = Mathf.Min(1f, Depo + nitro); }

        internal void RakipKaydi(int engel) => Oldu?.Invoke(Olay.RakipKaydi, engel);
    }
}
