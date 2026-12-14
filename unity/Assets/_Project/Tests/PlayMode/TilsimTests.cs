using ARaki.Stillhouse;
using NUnit.Framework;
using UnityEngine;

namespace ARaki.Tests
{
    /// <summary>Tılsım madalyonunun görünüm hesapları (tarayıcı önizlemesiyle aynı eşikler) ve kenar verisi okuma.</summary>
    public class TilsimTests
    {
        [Test]
        public void Sakinken_mavi_alev_ve_parilti_var()
        {
            Assert.GreaterOrEqual(TilsimGorunum.AtesGorunur(0f), 0.6f);
            Assert.Greater(TilsimGorunum.AtesGucu(0f), 0.2f);
            Assert.AreEqual(0f, TilsimGorunum.KivilcimOrani(0f));
            Assert.AreEqual(1f, TilsimGorunum.Sakinlik(0f));
            Assert.Greater(TilsimGorunum.HaleSiddeti(0f), 0.3f);
            Assert.Greater(TilsimGorunum.ParlitiOrani(0f), 0.9f);
            var c = TilsimGorunum.IsimaRengi(0f);
            Assert.Greater(c.b, c.r);
        }

        [Test]
        public void Renk_maviden_turuncuya_oradan_kizila_ve_durumlara_gider()
        {
            var mavi = TilsimGorunum.IsimaRengi(0.15f);
            var turuncu = TilsimGorunum.IsimaRengi(0.58f);
            var kizil = TilsimGorunum.IsimaRengi(1f);
            Assert.Greater(mavi.b, mavi.r);
            Assert.Greater(turuncu.r, turuncu.b);
            Assert.Greater(turuncu.g, kizil.g);
            Assert.Greater(kizil.r, kizil.b);

            var saklan = TilsimGorunum.IsimaRengi(0f, TilsimDurum.Saklan);
            Assert.Greater(saklan.g, saklan.r);
            var parazit = TilsimGorunum.IsimaRengi(0f, TilsimDurum.Parazit);
            Assert.Greater(parazit.b, parazit.g);
            var tehlike = TilsimGorunum.IsimaRengi(0f, TilsimDurum.Tehlike);
            Assert.Greater(tehlike.r, tehlike.b);
        }

        [Test]
        public void Yaklastikca_ates_buyur_ve_tam_gorunur()
        {
            Assert.Less(TilsimGorunum.AtesGucu(0.4f), TilsimGorunum.AtesGucu(0.8f));
            Assert.AreEqual(1f, TilsimGorunum.AtesGorunur(0.5f));
            Assert.AreEqual(0f, TilsimGorunum.Sakinlik(0.5f));
        }

        [Test]
        public void Kivilcim_ve_kor_esiklerinde_baslar()
        {
            Assert.AreEqual(0f, TilsimGorunum.KivilcimOrani(0.5f));
            Assert.Greater(TilsimGorunum.KivilcimOrani(0.7f), 0f);
            Assert.AreEqual(0f, TilsimGorunum.KorOrani(0.8f));
            Assert.Greater(TilsimGorunum.KorOrani(0.95f), 0f);
        }

        [Test]
        public void Aralik_disi_yakinlik_sikistirilir()
        {
            Assert.AreEqual(TilsimGorunum.IsimaRengi(1f), TilsimGorunum.IsimaRengi(1.4f));
            Assert.AreEqual(TilsimGorunum.AtesGucu(0f), TilsimGorunum.AtesGucu(-0.3f));
            Assert.AreEqual(TilsimGorunum.HaleSiddeti(1f), TilsimGorunum.HaleSiddeti(2f));
        }

        [Test]
        public void Nabiz_hep_pozitif_ve_olculu()
        {
            for (float t = 0f; t <= 1f; t += 0.1f)
            for (float z = 0f; z < 10f; z += 0.37f)
            {
                float n = TilsimGorunum.Nabiz(t, z);
                Assert.Greater(n, 0.3f);
                Assert.Less(n, 1.2f);
            }
        }

        [Test]
        public void Kenar_verisi_okunur_bozugu_reddedilir()
        {
            var k = TilsimMadalyon.KenarOku("{\"noktalar_duz\":[0.1,0.2,0,1,0.3,0.4,1,0],\"hale_kutu\":[-0.15,-0.15,0.15,0.15]}");
            Assert.NotNull(k);
            Assert.AreEqual(8, k.noktalar_duz.Length);
            Assert.AreEqual(4, k.hale_kutu.Length);
            Assert.IsNull(TilsimMadalyon.KenarOku("{}"));
            Assert.IsNull(TilsimMadalyon.KenarOku(""));
            Assert.IsNull(TilsimMadalyon.KenarOku("{\"noktalar_duz\":[1,2,3],\"hale_kutu\":[0,0,1,1]}"));
        }

        [Test]
        public void Uretilen_kenar_dosyasi_gecerli()
        {
#if UNITY_EDITOR
            var dosya = UnityEditor.AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Art/Modeller/Esyalar/tilsim_madalyon_kenar.json");
            Assert.NotNull(dosya, "tilsim_madalyon_kenar.json Unity'ye girmemiş");
            var k = TilsimMadalyon.KenarOku(dosya.text);
            Assert.NotNull(k);
            Assert.AreEqual(96 * 4, k.noktalar_duz.Length);
#else
            Assert.Ignore("Yalnız editörde");
#endif
        }
    }
}
