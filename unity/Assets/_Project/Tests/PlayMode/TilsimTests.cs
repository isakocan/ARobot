using ARaki.Stillhouse;
using NUnit.Framework;

namespace ARaki.Tests
{
    /// <summary>Tılsım madalyonunun görünüm hesapları: göz ve üç dalga yaklaştıkça sırayla yanar.</summary>
    public class TilsimTests
    {
        [Test]
        public void Sakinken_goz_soluk_dalgalar_sonuk_ve_titreme_yok()
        {
            Assert.Greater(TilsimGorunum.MercekGucu(0f), 0.1f);
            Assert.Less(TilsimGorunum.MercekGucu(0f), 0.4f);
            for (int i = 0; i < 3; i++) Assert.AreEqual(0f, TilsimGorunum.DalgaGucu(0f, i));
            Assert.AreEqual(0f, TilsimGorunum.Titreme(0.3f));
        }

        [Test]
        public void Dalgalar_icten_disa_sirayla_yanar()
        {
            Assert.Greater(TilsimGorunum.DalgaGucu(0.38f, 0), 0.9f);
            Assert.Less(TilsimGorunum.DalgaGucu(0.38f, 1), 0.1f);
            Assert.Greater(TilsimGorunum.DalgaGucu(0.60f, 1), 0.9f);
            Assert.Less(TilsimGorunum.DalgaGucu(0.60f, 2), 0.1f);
            Assert.Greater(TilsimGorunum.DalgaGucu(0.85f, 2), 0.9f);
        }

        [Test]
        public void Renk_kehribar_kalir_yalniz_ozel_durumda_degisir()
        {
            foreach (float t in new[] { 0f, 0.5f, 1f })
            {
                var c = TilsimGorunum.IsimaRengi(t);
                Assert.Greater(c.r, c.g);
                Assert.Greater(c.g, c.b);
            }
            var saklan = TilsimGorunum.IsimaRengi(0f, TilsimDurum.Saklan);
            Assert.Greater(saklan.g, saklan.r);
            Assert.Less(TilsimGorunum.IsimaRengi(0f, TilsimDurum.Tehlike).g, 0.2f);
        }

        [Test]
        public void Yaklastikca_parlar_titrer_ve_sinirlar_disinda_bozulmaz()
        {
            Assert.Less(TilsimGorunum.MercekGucu(0.3f), TilsimGorunum.MercekGucu(0.8f));
            Assert.Less(TilsimGorunum.HaleSiddeti(0.3f), TilsimGorunum.HaleSiddeti(0.9f));
            Assert.Greater(TilsimGorunum.Titreme(0.9f), TilsimGorunum.Titreme(0.6f));
            Assert.AreEqual(TilsimGorunum.MercekGucu(1f), TilsimGorunum.MercekGucu(1.4f));
            Assert.AreEqual(TilsimGorunum.IsimaRengi(1f), TilsimGorunum.IsimaRengi(1.4f));
        }
    }
}
