using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Robotsuz ve misafir sürüşler için sıcak, güneşli, tek parça birleştirilmiş 3B salon.
    /// Tüm mimari ve mobilyalar tek Yapi ağında (~16 malzeme) çizilir, canlı gölge ve ağ fotoğrafı gerektirmez.
    /// </summary>
    public static class SanalOda
    {
        sealed class Temizleyici : MonoBehaviour
        {
            public readonly List<Object> Cop = new List<Object>();
            void OnDestroy()
            {
                foreach (var o in Cop) if (o != null) Destroy(o);
                Cop.Clear();
            }
        }

        public static Rect Olcu(Vector2 orta, Vector2 pistYarim, List<IsaretYeri> isaretler = null)
        {
            var y = new Vector2(Mathf.Max(2.8f, pistYarim.x + 1.15f), Mathf.Max(2.3f, pistYarim.y + 1.15f));
            Vector2 mn = orta - y, mx = orta + y;
            if (isaretler != null)
            {
                foreach (var isr in isaretler)
                {
                    mn.x = Mathf.Min(mn.x, isr.x - 0.18f);
                    mx.x = Mathf.Max(mx.x, isr.x + 0.18f);
                    mn.y = Mathf.Min(mn.y, isr.z - 0.18f);
                    mx.y = Mathf.Max(mx.y, isr.z + 0.18f);
                }
            }
            return Rect.MinMaxRect(mn.x, mn.y, mx.x, mx.y);
        }

        /// <summary>Sanal odadaki 4 duvar işaretinin dünyadaki konumları ve odaya bakan normal açıları (radyan).</summary>
        public static List<IsaretYeri> IsaretYerleri(Vector2 orta, Vector2 pistYarim)
        {
            var ic = Olcu(orta, pistYarim);
            float x = ic.width * 0.5f, z = ic.height * 0.5f;
            return new List<IsaretYeri>
            {
                new IsaretYeri { id = 0, x = orta.x - 0.8f, y = 0.20f, z = orta.y + z - 0.03f, aci = Mathf.PI, taze = true },
                new IsaretYeri { id = 1, x = orta.x + x - 0.03f, y = 0.20f, z = orta.y - 0.6f, aci = -Mathf.PI * 0.5f, taze = true },
                new IsaretYeri { id = 2, x = orta.x + 0.6f, y = 0.20f, z = orta.y - z + 0.03f, aci = 0f, taze = true },
                new IsaretYeri { id = 3, x = orta.x - x + 0.03f, y = 0.20f, z = orta.y - 0.3f, aci = Mathf.PI * 0.5f, taze = true },
            };
        }

        public static Transform Kur(Varliklar v, Vector2 orta, Vector2 pistYarim, Pist pist = null, List<IsaretYeri> isaretler = null)
        {
            var ic = Olcu(orta, pistYarim, isaretler);
            Vector2 c = ic.center;
            float hx = ic.width * 0.5f, hz = ic.height * 0.5f;
            float W = ic.width, D = ic.height;
            const float Tavan = 2.65f;

            var k = new GameObject("SanalOda").transform;
            k.position = new Vector3(c.x, 0f, c.y);
            var cop = k.gameObject.AddComponent<Temizleyici>().Cop;

            // --- Zemin: sıcak meşe parke + yumuşak dokuma kilim (pist ve çimenin altında) ---
            var parkeTex = ParkeDokusu();
            cop.Add(parkeTex);
            var zemin = PistAgi.Parca(k, PrimitiveType.Cube, v, Color.white, parkeTex, new Vector3(0f, -0.056f, 0f), new Vector3(W + 0.2f, 0.1f, D + 0.2f));
            var zm = zemin.GetComponent<Renderer>().sharedMaterial;
            Sade(zm);
            zm.renderQueue = 1985;
            zm.SetTextureScale("_BaseMap", new Vector2(W / 1.15f, D / 1.15f));
            cop.Add(zm);

            var kilimTex = KilimDokusu();
            cop.Add(kilimTex);
            float kw = Mathf.Min(W * 0.62f, 4.4f), kd = Mathf.Min(D * 0.56f, 3.2f);
            var kilim = PistAgi.Parca(k, PrimitiveType.Quad, v, Color.white, kilimTex, new Vector3(0f, -0.003f, 0f), new Vector3(kw, kd, 1f));
            kilim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var km = kilim.GetComponent<Renderer>().sharedMaterial;
            Sade(km);
            km.renderQueue = 1990;
            cop.Add(km);

            // --- Ortak malzemeler (tüm oda ve mobilyalar tek Yapi ağında birleşir) ---
            Material Mat(int hex, float yansi = 0.08f, float isik = 0f)
            {
                var m = DunyaOrtak.Boya(Ayarlar.Renk(hex), yansi, isik);
                cop.Add(m);
                return m;
            }

            var mDuvarA = Mat(0xEDE6DA, 0.04f);
            var mDuvarB = Mat(0xE3DBCE, 0.04f);
            var mTavan = Mat(0xF6F3EE, 0.03f, 0.06f);
            var mBeyaz = Mat(0xF4F1EC, 0.10f);
            var mMese = Mat(0xA47A50, 0.18f);
            var mCeviz = Mat(0x6D4D33, 0.22f);
            var mMetal = Mat(0x2D3139, 0.55f);
            var mKoltuk = Mat(0x466875, 0.06f);
            var mBerjer = Mat(0xC67B5A, 0.06f);
            var mHardal = Mat(0xE5AA3B, 0.05f);
            var mToprak = Mat(0xB86246, 0.12f);
            var mPerde = Mat(0xDFD5C5, 0.04f);
            var mYaprakA = Mat(0x447B4B, 0.06f);
            var mYaprakB = Mat(0x60A05E, 0.08f);
            var mCam = Mat(0xCFE7FC, 0.35f, 0.72f);
            var mLamba = Mat(0xFFF1CF, 0.05f, 0.88f);
            var mTv = Mat(0x161B24, 0.78f, 0.04f);
            var mKitap = new[] { Mat(0x2F4B73, 0.08f), Mat(0xC86446, 0.08f), Mat(0x5E8B6A, 0.08f), Mat(0xE5AA3B, 0.08f), Mat(0xEFEAE1, 0.08f) };

            var y = new Yapi();
            var kup = DunyaOrtak.Kup;
            var top = DunyaOrtak.Top;

            void Kutu(Material m, Vector3 pos, Vector3 scl, Quaternion rot) => y.Ekle(kup, m, pos, scl, rot);
            void K(Material m, Vector3 pos, Vector3 scl, float yaw = 0f) => Kutu(m, pos, scl, Quaternion.Euler(0f, yaw, 0f));

            // --- Duvarlar, süpürgelik, kartonpiyer ve tavan ışıkları ---
            foreach (int s in new[] { -1, 1 })
            {
                K(mDuvarA, new Vector3(0f, Tavan * 0.5f, s * (hz + 0.06f)), new Vector3(W + 0.24f, Tavan, 0.12f));
                K(mDuvarB, new Vector3(s * (hx + 0.06f), Tavan * 0.5f, 0f), new Vector3(0.12f, Tavan, D + 0.24f));
                // Süpürgelik (alt)
                K(mBeyaz, new Vector3(0f, 0.05f, s * (hz - 0.012f)), new Vector3(W, 0.10f, 0.024f));
                K(mBeyaz, new Vector3(s * (hx - 0.012f), 0.05f, 0f), new Vector3(0.024f, 0.10f, D));
                // Kartonpiyer (üst)
                K(mBeyaz, new Vector3(0f, Tavan - 0.045f, s * (hz - 0.02f)), new Vector3(W, 0.09f, 0.04f));
                K(mBeyaz, new Vector3(s * (hx - 0.02f), Tavan - 0.045f, 0f), new Vector3(0.04f, 0.09f, D));
            }
            K(mTavan, new Vector3(0f, Tavan + 0.06f, 0f), new Vector3(W + 0.3f, 0.12f, D + 0.3f));
            foreach (int s in new[] { -1, 1 })
            {
                float lx = W > 4.6f ? s * W * 0.22f : 0f;
                if (lx == 0f && s == -1) continue;
                K(mMetal, new Vector3(lx, Tavan - 0.015f, 0f), new Vector3(0.14f, 0.03f, Mathf.Min(D * 0.5f, 2.2f)));
                K(mLamba, new Vector3(lx, Tavan - 0.032f, 0f), new Vector3(0.09f, 0.012f, Mathf.Min(D * 0.5f, 2.2f) - 0.08f));
            }

            // --- Pencereler (en uzun kuzey/güney duvarında 2 ferah gün ışığı penceresi + perdeler) ---
            float penZ = hz - 0.015f;
            float[] penXs = W >= 5.2f ? new[] { -W * 0.24f, W * 0.24f } : new[] { 0f };
            foreach (float px in penXs)
            {
                const float pw = 1.45f, ph = 1.32f, py = 1.48f;
                K(mCam, new Vector3(px, py, penZ), new Vector3(pw, ph, 0.02f));
                // Beyaz çerçeve + doğrama
                K(mBeyaz, new Vector3(px, py + ph * 0.5f, penZ - 0.015f), new Vector3(pw + 0.10f, 0.06f, 0.045f));
                K(mBeyaz, new Vector3(px, py - ph * 0.5f, penZ - 0.025f), new Vector3(pw + 0.14f, 0.05f, 0.09f));
                K(mBeyaz, new Vector3(px - pw * 0.5f, py, penZ - 0.015f), new Vector3(0.06f, ph, 0.045f));
                K(mBeyaz, new Vector3(px + pw * 0.5f, py, penZ - 0.015f), new Vector3(0.06f, ph, 0.045f));
                K(mBeyaz, new Vector3(px, py, penZ - 0.012f), new Vector3(0.038f, ph, 0.03f));
                K(mBeyaz, new Vector3(px, py + 0.08f, penZ - 0.012f), new Vector3(pw, 0.032f, 0.03f));
                // Perdeler + korniş
                K(mMetal, new Vector3(px, py + ph * 0.5f + 0.14f, penZ - 0.09f), new Vector3(pw + 0.62f, 0.025f, 0.025f));
                foreach (int side in new[] { -1, 1 })
                {
                    float cx = px + side * (pw * 0.5f + 0.17f);
                    K(mPerde, new Vector3(cx, (py + ph * 0.5f + 0.12f) * 0.5f, penZ - 0.10f), new Vector3(0.28f, py + ph * 0.5f + 0.06f, 0.09f));
                    K(mPerde, new Vector3(cx - side * 0.09f, (py + ph * 0.5f + 0.12f) * 0.5f, penZ - 0.13f), new Vector3(0.09f, py + ph * 0.5f + 0.06f, 0.06f));
                }
            }

            // --- Minimalist tablolar (yüksekte, yer işaretleriyle hiç çakışmaz) ---
            void Tablo(Vector3 pos, float yaw, float tw, float th, Material ic1, Material ic2)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                var f = q * Vector3.forward;
                Kutu(mCeviz, pos, new Vector3(tw + 0.05f, th + 0.05f, 0.03f), q);
                Kutu(mBeyaz, pos + f * 0.012f, new Vector3(tw, th, 0.018f), q);
                Kutu(ic1, pos + f * 0.02f + q * new Vector3(-tw * 0.14f, th * 0.08f, 0f), new Vector3(tw * 0.42f, th * 0.52f, 0.01f), q);
                Kutu(ic2, pos + f * 0.022f + q * new Vector3(tw * 0.18f, -th * 0.14f, 0f), new Vector3(tw * 0.34f, th * 0.36f, 0.01f), q);
            }
            Tablo(new Vector3(0f, 1.56f, -hz + 0.018f), 0f, 1.05f, 0.68f, mBerjer, mHardal);
            Tablo(new Vector3(-hx + 0.018f, 1.54f, 0.35f), 90f, 0.72f, 0.88f, mKoltuk, mToprak);
            Tablo(new Vector3(hx - 0.018f, 1.54f, -0.35f), -90f, 0.78f, 0.60f, mYaprakA, mHardal);

            // --- Çarpışma kontrolü: mobilyalar piste ve işaretlere taşmaz ---
            bool Musait(Vector2 pLocal, float r)
            {
                if (Mathf.Abs(pLocal.x) > hx - r * 0.6f || Mathf.Abs(pLocal.y) > hz - r * 0.6f) return false;
                Vector2 pw = c + pLocal;
                if (pist != null)
                {
                    float min2 = (r + 0.42f) * (r + 0.42f);
                    for (int i = 0; i < pist.Orta.Length; i += 2)
                        if ((pist.Orta[i] - pw).sqrMagnitude < min2) return false;
                }
                if (isaretler != null)
                {
                    float min2 = (r + 0.45f) * (r + 0.45f);
                    foreach (var isr in isaretler)
                        if ((new Vector2(isr.x, isr.z) - pw).sqrMagnitude < min2) return false;
                }
                return true;
            }

            void Bitki(Vector3 pos, float olcek, Material saksiMat)
            {
                float h = 0.32f * olcek;
                K(saksiMat, pos + new Vector3(0f, h * 0.5f, 0f), new Vector3(0.28f, h, 0.28f) * (olcek > 1f ? 1.05f : 1f));
                K(mCeviz, pos + new Vector3(0f, h + 0.28f * olcek, 0f), new Vector3(0.036f, 0.62f * olcek, 0.036f));
                y.Ekle(top, mYaprakA, pos + new Vector3(0f, h + 0.60f * olcek, 0f), Vector3.one * (0.44f * olcek));
                y.Ekle(top, mYaprakB, pos + new Vector3(0.14f * olcek, h + 0.72f * olcek, 0.08f * olcek), Vector3.one * (0.34f * olcek));
                y.Ekle(top, mYaprakB, pos + new Vector3(-0.15f * olcek, h + 0.50f * olcek, -0.10f * olcek), Vector3.one * (0.30f * olcek));
                y.Ekle(top, mYaprakA, pos + new Vector3(-0.04f * olcek, h + 0.86f * olcek, -0.05f * olcek), Vector3.one * (0.28f * olcek));
            }

            void Koltuk3(Vector3 pos, float yaw)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                void P(Material m, Vector3 loc, Vector3 scl) => Kutu(m, pos + q * loc, scl, q);
                // Meşe ayaklar
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                    P(mMese, new Vector3(a * 0.86f, 0.07f, b * 0.30f), new Vector3(0.06f, 0.14f, 0.06f));
                // Gövde + minderler + sırt + kolçaklar
                P(mMese, new Vector3(0f, 0.16f, 0f), new Vector3(1.90f, 0.05f, 0.78f));
                P(mKoltuk, new Vector3(0f, 0.30f, 0.02f), new Vector3(1.72f, 0.24f, 0.70f));
                P(mKoltuk, new Vector3(0f, 0.58f, -0.28f), new Vector3(1.88f, 0.50f, 0.16f));
                foreach (int a in new[] { -1, 1 }) P(mKoltuk, new Vector3(a * 0.89f, 0.44f, 0f), new Vector3(0.14f, 0.34f, 0.76f));
                // Sırt yastıkları + renkli kırlentler
                foreach (int a in new[] { -1, 0, 1 }) P(mKoltuk, new Vector3(a * 0.55f, 0.58f, -0.15f), new Vector3(0.51f, 0.34f, 0.13f));
                Kutu(mHardal, pos + q * new Vector3(-0.62f, 0.53f, -0.02f), new Vector3(0.28f, 0.26f, 0.09f), q * Quaternion.Euler(-14f, 18f, 10f));
                Kutu(mBerjer, pos + q * new Vector3(0.62f, 0.53f, -0.02f), new Vector3(0.28f, 0.26f, 0.09f), q * Quaternion.Euler(-14f, -16f, -8f));
            }

            void Berjer(Vector3 pos, float yaw)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                void P(Material m, Vector3 loc, Vector3 scl) => Kutu(m, pos + q * loc, scl, q);
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                    P(mMese, new Vector3(a * 0.30f, 0.08f, b * 0.28f), new Vector3(0.05f, 0.16f, 0.05f));
                P(mBerjer, new Vector3(0f, 0.28f, 0.02f), new Vector3(0.72f, 0.22f, 0.68f));
                P(mBerjer, new Vector3(0f, 0.58f, -0.25f), new Vector3(0.74f, 0.48f, 0.16f));
                foreach (int a in new[] { -1, 1 }) P(mBerjer, new Vector3(a * 0.34f, 0.44f, 0.02f), new Vector3(0.11f, 0.28f, 0.64f));
                Kutu(mHardal, pos + q * new Vector3(0f, 0.50f, -0.08f), new Vector3(0.32f, 0.24f, 0.08f), q * Quaternion.Euler(-12f, 0f, 4f));
            }

            void Sehpa(Vector3 pos, float yaw)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                void P(Material m, Vector3 loc, Vector3 scl) => Kutu(m, pos + q * loc, scl, q);
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                    P(mMetal, new Vector3(a * 0.42f, 0.18f, b * 0.20f), new Vector3(0.03f, 0.36f, 0.03f));
                P(mMese, new Vector3(0f, 0.38f, 0f), new Vector3(0.98f, 0.045f, 0.52f));
                P(mKitap[0], new Vector3(-0.20f, 0.42f, 0.04f), new Vector3(0.24f, 0.032f, 0.17f));
                Kutu(mKitap[3], pos + q * new Vector3(-0.18f, 0.45f, 0.03f), new Vector3(0.20f, 0.028f, 0.15f), q * Quaternion.Euler(0f, 14f, 0f));
                y.Ekle(top, mBeyaz, pos + q * new Vector3(0.22f, 0.445f, -0.05f), new Vector3(0.09f, 0.095f, 0.09f));
            }

            void TvUnitesi(Vector3 pos, float yaw)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                void P(Material m, Vector3 loc, Vector3 scl) => Kutu(m, pos + q * loc, scl, q);
                foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                    P(mCeviz, new Vector3(a * 0.72f, 0.07f, b * 0.16f), new Vector3(0.05f, 0.14f, 0.05f));
                P(mMese, new Vector3(0f, 0.32f, 0f), new Vector3(1.66f, 0.36f, 0.42f));
                foreach (int a in new[] { -1, 0, 1 }) P(mBeyaz, new Vector3(a * 0.52f, 0.32f, 0.212f), new Vector3(0.49f, 0.30f, 0.02f));
                // TV ayak + ince çerçeve + parlak ekran
                P(mMetal, new Vector3(0f, 0.52f, -0.04f), new Vector3(0.42f, 0.025f, 0.20f));
                P(mMetal, new Vector3(0f, 0.58f, -0.06f), new Vector3(0.08f, 0.12f, 0.04f));
                P(mMetal, new Vector3(0f, 0.96f, -0.06f), new Vector3(1.30f, 0.76f, 0.04f));
                P(mTv, new Vector3(0f, 0.96f, -0.036f), new Vector3(1.24f, 0.70f, 0.015f));
            }

            void Kitaplik(Vector3 pos, float yaw)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                void P(Material m, Vector3 loc, Vector3 scl) => Kutu(m, pos + q * loc, scl, q);
                foreach (int a in new[] { -1, 1 }) P(mMese, new Vector3(a * 0.44f, 0.92f, 0f), new Vector3(0.04f, 1.84f, 0.32f));
                P(mCeviz, new Vector3(0f, 0.92f, -0.15f), new Vector3(0.88f, 1.82f, 0.02f));
                float[] rafY = { 0.08f, 0.48f, 0.88f, 1.28f, 1.68f, 1.84f };
                foreach (float ry in rafY) P(mMese, new Vector3(0f, ry, 0f), new Vector3(0.92f, 0.035f, 0.32f));
                for (int r = 1; r < 5; r++)
                {
                    float bx = -0.34f;
                    for (int b = 0; b < 5; b++)
                    {
                        float bw = 0.06f + ((r + b) % 3) * 0.018f;
                        float bh = 0.22f + ((r * 3 + b) % 3) * 0.045f;
                        P(mKitap[(r + b) % mKitap.Length], new Vector3(bx + bw * 0.5f, rafY[r] + 0.018f + bh * 0.5f, 0.02f), new Vector3(bw, bh, 0.20f));
                        bx += bw + 0.012f;
                    }
                    if (r == 2 || r == 4) y.Ekle(top, r == 2 ? mToprak : mBeyaz, pos + q * new Vector3(0.26f, rafY[r] + 0.12f, 0.01f), new Vector3(0.14f, 0.20f, 0.14f));
                }
            }

            void Lambader(Vector3 pos)
            {
                K(mMetal, pos + new Vector3(0f, 0.02f, 0f), new Vector3(0.30f, 0.04f, 0.30f));
                K(mMetal, pos + new Vector3(0f, 0.82f, 0f), new Vector3(0.028f, 1.60f, 0.028f));
                K(mLamba, pos + new Vector3(0f, 1.62f, 0f), new Vector3(0.34f, 0.30f, 0.34f));
            }

            // --- Mobilyaları duvar diplerinde güvenli yerlere yerleştir (gerekirse duvar boyunca kaydır) ---
            bool YerBul(Vector2[] adaylar, float r, out Vector2 sonuc)
            {
                foreach (var a in adaylar) if (Musait(a, r)) { sonuc = a; return true; }
                sonuc = default; return false;
            }

            if (YerBul(new[] { new Vector2(0f, hz - 0.52f), new Vector2(-1.0f, hz - 0.52f), new Vector2(1.0f, hz - 0.52f) }, 0.45f, out var koltukYeri))
            {
                Koltuk3(new Vector3(koltukYeri.x, 0f, koltukYeri.y), 180f);
                var sehpaYeri = koltukYeri + new Vector2(0f, -0.80f);
                if (Musait(sehpaYeri, 0.34f)) Sehpa(new Vector3(sehpaYeri.x, 0f, sehpaYeri.y), 0f);
            }

            if (YerBul(new[] { new Vector2(0f, -hz + 0.30f), new Vector2(1.1f, -hz + 0.30f), new Vector2(-1.1f, -hz + 0.30f) }, 0.40f, out var tvYeri))
                TvUnitesi(new Vector3(tvYeri.x, 0f, tvYeri.y), 0f);

            if (YerBul(new[] { new Vector2(-hx + 0.26f, hz * 0.42f), new Vector2(-hx + 0.26f, -hz * 0.25f) }, 0.32f, out var kitaplikYeri))
                Kitaplik(new Vector3(kitaplikYeri.x, 0f, kitaplikYeri.y), 90f);

            if (YerBul(new[] { new Vector2(hx - 0.54f, hz * 0.28f), new Vector2(hx - 0.54f, -hz * 0.28f) }, 0.36f, out var berjerYeri))
                Berjer(new Vector3(berjerYeri.x, 0f, berjerYeri.y), -118f);

            if (YerBul(new[] { new Vector2(hx - 0.42f, hz - 0.42f), new Vector2(-hx + 0.42f, hz - 0.42f) }, 0.22f, out var lambaYeri))
                Lambader(new Vector3(lambaYeri.x, 0f, lambaYeri.y));

            // 4 köşeye / boş duvar kenarlarına saksı bitkileri
            var bitkiYerleri = new[]
            {
                (new Vector2(-hx + 0.42f, hz - 0.42f), 1.15f, mToprak),
                (new Vector2(hx - 0.44f, -hz + 0.42f), 1.05f, mBeyaz),
                (new Vector2(-hx + 0.42f, -hz + 0.42f), 0.92f, mToprak),
                (new Vector2(hx - 0.42f, hz - 1.25f), 0.85f, mBeyaz)
            };
            foreach (var (bp, bo, bm) in bitkiYerleri)
                if (Musait(bp, 0.28f)) Bitki(new Vector3(bp.x, 0f, bp.y), bo, bm);

            y.Bitir("Salon", k);
            return k;
        }

        static void Sade(Material m)
        {
            m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            m.SetFloat("_Doygunluk", 1f);
            m.SetFloat("_KenarGucu", 0f);
        }

        static Texture2D ParkeDokusu()
        {
            const int B = 256;
            var t = new Texture2D(B, B, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var px = new Color32[B * B];
            var r = new System.Random(17);
            const int Serit = 8;
            int sh = B / Serit;
            var ton = new float[Serit];
            var kay = new int[Serit];
            for (int i = 0; i < Serit; i++) { ton[i] = 0.88f + (float)r.NextDouble() * 0.22f; kay[i] = r.Next(B); }
            for (int y = 0; y < B; y++)
            {
                int si = y / sh;
                int ly = y % sh;
                float derzY = ly == 0 || ly == 1 ? 0.68f : 1f;
                for (int x = 0; x < B; x++)
                {
                    int ex = (x + kay[si]) % B;
                    float derzX = ex < 2 ? 0.72f : 1f;
                    float damar = 0.94f + 0.06f * Mathf.Sin((y + Mathf.Sin(ex * 0.06f) * 3f) * 0.65f);
                    float k = ton[si] * derzY * derzX * damar;
                    byte R = (byte)Mathf.Clamp(Mathf.RoundToInt(196 * k), 0, 255);
                    byte G = (byte)Mathf.Clamp(Mathf.RoundToInt(156 * k), 0, 255);
                    byte Bl = (byte)Mathf.Clamp(Mathf.RoundToInt(114 * k), 0, 255);
                    px[y * B + x] = new Color32(R, G, Bl, 255);
                }
            }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        static Texture2D KilimDokusu()
        {
            const int B = 128;
            var t = new Texture2D(B, B, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var px = new Color32[B * B];
            var r = new System.Random(29);
            for (int y = 0; y < B; y++)
            {
                for (int x = 0; x < B; x++)
                {
                    bool kenar = x < 6 || x >= B - 6 || y < 6 || y >= B - 6;
                    bool serit = (x >= 10 && x < 13) || (x >= B - 13 && x < B - 10) || (y >= 10 && y < 13) || (y >= B - 13 && y < B - 10);
                    float dokuma = 0.95f + 0.05f * (((x + y) & 1) == 0 ? 1f : -0.6f) + ((float)r.NextDouble() - 0.5f) * 0.03f;
                    Color c = kenar ? new Color(0.76f, 0.70f, 0.62f) : serit ? new Color(0.32f, 0.45f, 0.50f) : new Color(0.88f, 0.84f, 0.77f);
                    px[y * B + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(c.r * dokuma * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(c.g * dokuma * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(c.b * dokuma * 255f), 0, 255), 255);
                }
            }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
