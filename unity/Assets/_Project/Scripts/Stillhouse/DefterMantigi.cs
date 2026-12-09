using System;
using System.Collections.Generic;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Oyuncunun el ile işaretlediği Defter (otomatik işaretlemez).
    /// İşaretlere göre uymayan yaratıkların üstü çizilir, uyanlar yuvarlak içine alınır.
    /// 3 "Var" ya da 2 "Yok" tek yaratığı kesinleştirir.
    /// </summary>
    public sealed class DefterMantigi
    {
        readonly DefterIsareti[] isaretler = new DefterIsareti[5];

        public YaratikId? SeciliTeshis { get; private set; }
        public event Action Degisti;

        public DefterIsareti IsaretGetir(Enerji enerji) => isaretler[(int)enerji];

        public void IsaretVer(Enerji enerji, DefterIsareti isaret)
        {
            isaretler[(int)enerji] = isaret;
            Degisti?.Invoke();
        }

        /// <summary>Bos -> Var -> Yok -> Bos döngüsü (tek dokunuşla defter işaretleme).</summary>
        public DefterIsareti IsaretCevir(Enerji enerji)
        {
            int idx = (int)enerji;
            isaretler[idx] = (DefterIsareti)(((int)isaretler[idx] + 1) % 3);
            Degisti?.Invoke();
            return isaretler[idx];
        }

        public void TeshisSec(YaratikId? id)
        {
            SeciliTeshis = id;
            Degisti?.Invoke();
        }

        public void Sifirla()
        {
            Array.Clear(isaretler, 0, isaretler.Length);
            SeciliTeshis = null;
            Degisti?.Invoke();
        }

        public bool YaratikUyuyorMu(YaratikVerisi y)
        {
            for (int i = 0; i < 5; i++)
            {
                var e = (Enerji)i;
                if (isaretler[i] == DefterIsareti.Var && !y.EnerjiVarMi(e)) return false;
                if (isaretler[i] == DefterIsareti.Yok && y.EnerjiVarMi(e)) return false;
            }
            return true;
        }

        public List<YaratikVerisi> UyanYaratiklar()
        {
            var sonuc = new List<YaratikVerisi>(10);
            var hepsi = StillhouseKatalog.Hepsi;
            for (int i = 0; i < hepsi.Count; i++)
                if (YaratikUyuyorMu(hepsi[i])) sonuc.Add(hepsi[i]);
            return sonuc;
        }

        public bool TeshisDogruMu(YaratikId gercekTur) =>
            SeciliTeshis.HasValue && SeciliTeshis.Value == gercekTur;
    }
}
