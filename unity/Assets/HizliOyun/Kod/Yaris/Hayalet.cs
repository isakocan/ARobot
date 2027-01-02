using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Oyuncunun taktıkları. Hayaletle birlikte saklanır, başkası da görür.</summary>
    [Serializable]
    public sealed class Takili
    {
        public int araba;
        public string surucu = "Cactus", iz = "duman", sapka = "", korna = "", neon = "", top = "voleybol";
        public Takili Kopya() => (Takili)MemberwiseClone();
    }

    /// <summary>Bitmiş bir yarışın kaydı. Pist üzerindeki yer tutulur, dünya konumu değil: hayalet hep pistin üstünde kalır.</summary>
    [Serializable]
    public sealed class Kosu
    {
        public int kural, turSayisi, altin;
        public string pist, ad, tarih;
        public float sure;
        public Takili takili = new Takili();
        public List<float> turSuresi = new List<float>(), t = new List<float>(), s = new List<float>(), d = new List<float>();
        public List<int> b = new List<int>();      // 1 nitro, 2 takla, 4 kıvılcım
    }

    /// <summary>Kaydı yarış saatine göre oynatan yarışçı. Çarpışmaz.</summary>
    public sealed class Hayalet : Yarisci
    {
        public readonly Kosu Kayit;
        int _i;
        public float Hiz { get; private set; }
        public int Bit { get; private set; }

        public Hayalet(Kosu k, string ad) { Kayit = k; Ad = ad; S = k.s[0]; D = k.d[0]; }

        public void Guncelle(float saat)
        {
            var t = Kayit.t;
            while (_i + 2 < t.Count && t[_i + 1] <= saat) _i++;
            float ara = Mathf.Max(1e-3f, t[_i + 1] - t[_i]), u = Mathf.Clamp01((saat - t[_i]) / ara);
            S = Mathf.Lerp(Kayit.s[_i], Kayit.s[_i + 1], u);
            D = Mathf.Lerp(Kayit.d[_i], Kayit.d[_i + 1], u);
            Hiz = saat < Kayit.sure ? Mathf.Max(0f, Kayit.s[_i + 1] - Kayit.s[_i]) / ara : 0f;
            Bit = saat < Kayit.sure ? Kayit.b[_i] : 0;
            if (saat >= Kayit.sure) BitisSuresi = Kayit.sure;
        }

        /// <summary>Hayalet verilen yere hangi anda gelmişti.</summary>
        public float AnBul(float s)
        {
            int a = 0, b = Kayit.s.Count - 1;
            if (s >= Kayit.s[b]) return Kayit.sure;
            while (b - a > 1) { int o = (a + b) / 2; if (Kayit.s[o] <= s) a = o; else b = o; }
            return Mathf.Lerp(Kayit.t[a], Kayit.t[b], Mathf.Clamp01((s - Kayit.s[a]) / Mathf.Max(1e-4f, Kayit.s[b] - Kayit.s[a])));
        }
    }
}
