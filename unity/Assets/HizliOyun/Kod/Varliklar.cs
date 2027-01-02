using System;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Sahnedeki tek varlık listesi. SahneKurucu doldurur, derlemeye yalnız buradakiler girer.</summary>
    public sealed class Varliklar : MonoBehaviour
    {
        [Serializable]
        public sealed class YaratikVarligi
        {
            public string ad;
            public GameObject model;
            public Texture2D doku;
            public AnimationClip[] klipler = Array.Empty<AnimationClip>();

            /// <summary>Klip adları "MonsterArmature|Idle" biçimindedir. Yoksa Idle, o da yoksa ilk klip.</summary>
            public AnimationClip Klip(string kisa)
            {
                foreach (var k in klipler) if (k != null && k.name.EndsWith("|" + kisa, StringComparison.Ordinal)) return k;
                return kisa != "Idle" ? Klip("Idle") : klipler.Length > 0 ? klipler[0] : null;
            }
        }

        public YaratikVarligi[] yaratiklar = Array.Empty<YaratikVarligi>();
        public GameObject[] araclar = Array.Empty<GameObject>();   // kırmızı, yeşil, mor, sarı, motosiklet
        public Texture2D aracDokusu;
        public Texture2D[] aracBoyalari = Array.Empty<Texture2D>();   // colormap-<ad>, tools/hizli_oyun/araba_renkleri.py
        public AudioClip[] sesler = Array.Empty<AudioClip>();
        public AudioClip muzikYaris, muzikYakala, muzikMenu;
        public Font buyukYazi, kucukYazi;
        public Shader toon, pist, parcacik, cizgi, temasGolgesi, hayalet, arka, ciftMercek, cimen, cimenYaprak;
        public Shader dunyaIsik, dunyaBoya, dunyaBina, dunyaHale, dunyaZemin, dunyaGecit, dunyaAlev, dunyaAyna, dunyaGezegen;
        public GameObject[] govdeler = Array.Empty<GameObject>();   // üstü açık arabalar: spor, buggy, formula, klasik (tools/hizli_oyun/araba)
        public GameObject kokpit;
        public GameObject[] park = Array.Empty<GameObject>();   // serbest sürüşün bitkileri ve oyuncakları, tools/hizli_oyun/park/modelle.py
        public Texture2D parkDokusu;

        public YaratikVarligi Yaratik(string ad) => Array.Find(yaratiklar, y => y.ad == ad);
        public AudioClip Ses(string ad) => Array.Find(sesler, s => s != null && s.name == ad);

        /// <summary>Modeli kurar ve bütün malzemelerini Toon yapar.</summary>
        public GameObject Kur(GameObject model, Texture2D doku, Transform ust)
        {
            var g = Instantiate(model, ust);
            var m = new Material(toon);
            m.SetTexture("_BaseMap", doku);
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            {
                var dizi = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < dizi.Length; i++) dizi[i] = m;
                r.sharedMaterials = dizi;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return g;
        }
    }
}
