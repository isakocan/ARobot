using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>Tılsım madalyonunun durum renkleri (Sakin/Yaklaşım/Saklan/Tehlike/Parazit).</summary>
    public enum TilsimDurum { Normal, Saklan, Tehlike, Parazit }

    /// <summary>
    /// Tılsım görünümünün saf hesapları. t = yaratığa yakınlık (TurOyunu.Tilsim01): 0 yaratık yok, 1 çok yakın.
    /// Değerler tarayıcı önizlemesiyle aynıdır: tools/gorsel_pilot/tilsim/onizleme.html
    /// </summary>
    public static class TilsimGorunum
    {
        // tools/gorsel_pilot/tilsim/cikti/renkler.json — konsept panellerinden ölçüldü (doğrusal renk)
        public static readonly Color SolukMavi = new Color(0.353f, 0.706f, 1.0f);
        public static readonly Color MaviMor = new Color(0.299f, 0.401f, 1.0f);
        public static readonly Color Turuncu = new Color(1.0f, 0.56f, 0.12f);
        public static readonly Color Kizil = new Color(1.0f, 0.171f, 0.066f);
        public static readonly Color Turkuaz = new Color(0.16f, 0.88f, 0.84f);
        public static readonly Color MorParazit = new Color(0.68f, 0.34f, 1.0f);
        static readonly Color SicakMavi = new Color(0.85f, 0.95f, 1.0f);    // mavi ateşin çekirdeği
        static readonly Color SicakKizil = new Color(1.0f, 0.82f, 0.42f);   // kızıl ateşin çekirdeği
        static readonly Color SicakTurkuaz = new Color(0.76f, 1.0f, 0.98f);
        static readonly Color SicakMor = new Color(0.96f, 0.92f, 1.0f);

        static float Ara(float a, float b, float x) => Mathf.Clamp01((x - a) / (b - a));

        /// <summary>Ateşin, halenin ve metale vuran ışığın rengi: duruma göre ya da sakin mavi → turuncu → kızıl.</summary>
        public static Color IsimaRengi(float t, TilsimDurum durum = TilsimDurum.Normal)
        {
            if (durum == TilsimDurum.Saklan) return Turkuaz;
            if (durum == TilsimDurum.Parazit) return MorParazit;
            if (durum == TilsimDurum.Tehlike) return Kizil;
            t = Mathf.Clamp01(t);
            if (t <= 0.25f) return SolukMavi;
            if (t <= 0.58f) return Color.Lerp(SolukMavi, Turuncu, Ara(0.25f, 0.58f, t));
            if (t <= 0.85f) return Color.Lerp(Turuncu, Kizil, Ara(0.58f, 0.85f, t));
            return Kizil;
        }

        public static Color SicakRenk(float t, TilsimDurum durum = TilsimDurum.Normal)
        {
            if (durum == TilsimDurum.Saklan) return SicakTurkuaz;
            if (durum == TilsimDurum.Parazit) return SicakMor;
            if (durum == TilsimDurum.Tehlike) return SicakKizil;
            return Color.Lerp(SicakMavi, SicakKizil, Ara(0.35f, 0.78f, Mathf.Clamp01(t)));
        }

        /// <summary>1: yaratık yok, sakin mavi alev. 0: güçlü tehlike/yaklaşım alevi.</summary>
        public static float Sakinlik(float t) => 1f - Ara(0.20f, 0.40f, t);
        public static float HaleSiddeti(float t) => 0.42f + 0.3f * Ara(0.18f, 1f, t);
        public static float YuzeyIsima(float t) => 0.08f + 0.14f * Ara(0.35f, 1f, t);
        public static float AtesGucu(float t) => Mathf.Lerp(0.28f, 1f, Mathf.Clamp01(t));
        public static float AtesGorunur(float t) => Mathf.Lerp(0.65f, 1f, Ara(0.15f, 0.45f, t));
        public static float IsikGucu(float t) => Mathf.Lerp(0.28f, 1f, Mathf.Clamp01(t));
        public static float KivilcimOrani(float t) => Ara(0.50f, 1f, t);
        public static float KorOrani(float t) => Ara(0.82f, 1f, t);
        public static float ParlitiOrani(float t) => 0.35f + 0.65f * Sakinlik(t);

        /// <summary>Işığın canlılığı: sakinken yavaş nefes, ateşte hızlı kıpırtı.</summary>
        public static float Nabiz(float t, float zaman)
        {
            float kipirti = 0.85f + 0.15f * Mathf.Sin(zaman * (4f + 10f * t)) + 0.05f * Mathf.Sin(zaman * 17.3f);
            float nefes = 0.7f + 0.3f * Mathf.Sin(zaman * 1.5f) + 0.05f * Mathf.Sin(zaman * 3.7f);
            float s = Sakinlik(t);
            return nefes * s + kipirti * (1f - s);
        }
    }

    /// <summary>
    /// Sol üst HUD'daki Tılsım madalyonu: konseptten üretilmiş kabartma gümüş madalyon (tilsim_madalyon.glb),
    /// arkasında hale ve yükselen ateş (ARaki/TilsimEfekt), kenarda parıltı/kıvılcım/kor parçacıkları.
    /// Madalyon hareketsizdir; yalnız ışık ve ateş kıpırdar. RobotOnu.TilsimHudKur kurar, TilsimGuncelle sürer.
    /// Model ve dokular: tools/gorsel_pilot/tilsim (Python) üretir. İsa için not: docs/tilsim-madalyon-isa.md
    /// </summary>
    public sealed class TilsimMadalyon : MonoBehaviour
    {
        [System.Serializable]
        public sealed class KenarVerisi
        {
            public float[] noktalar_duz;   // x, y, nx, ny tekrarı (glTF model koordinatı, metre)
            public float[] hale_kutu;      // x0, y0, x1, y1: hale ve ateş dörtgeninin kapladığı alan
        }

        // Ayar sayıları (İsa Unity'de beğenmezse buradan değiştirir)
        const float HaleZ = 0.014f, AtesZ = 0.010f, ParcacikZ = 0.004f;   // madalyonun arkası/önü (m)
        const float RenkliIsikGucu = 0.24f, RenkliIsikMenzil = 0.30f;
        static readonly Color KorRengi = new Color(1.0f, 0.45f, 0.10f);
        static readonly Color ParlitiRengi = new Color(0.75f, 0.9f, 1.0f);

        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int ModId = Shader.PropertyToID("_Mod");
        static readonly int RenkId = Shader.PropertyToID("_Renk");
        static readonly int SicakId = Shader.PropertyToID("_Sicak");
        static readonly int GucId = Shader.PropertyToID("_Guc");
        static readonly int GorunurId = Shader.PropertyToID("_Gorunur");
        static readonly int ZamanId = Shader.PropertyToID("_Zaman");
        static readonly int EmisyonId = Shader.PropertyToID("_EmissionColor");

        Material _madalyonMat, _haleMat, _atesMat;
        readonly System.Collections.Generic.List<Object> _kodlaYapilan = new System.Collections.Generic.List<Object>();   // yok olunca silinir
        ParticleSystem _parilti, _kivilcim, _kor;
        Light[] _renkliIsiklar;
        Vector2[] _nokta, _normal;   // yerel koordinatta kenar noktaları ve dışa bakan normaller
        float _onZ = 1f;             // madalyonun ön yüzü yerel +z mi (1) -z mi (-1)
        float _birikimParilti, _birikimKivilcim, _birikimKor;
        int _katman;

        /// <summary>Gerekli varlıkların hepsi sahne kurucusu tarafından bağlandı mı?</summary>
        public static bool Hazir(StillhouseVarliklar v) =>
            v != null && v.tilsimHudModel != null && v.tilsimMalzeme != null && v.tilsimEfekt != null &&
            v.tilsimHale != null && v.tilsimIsi != null && v.tilsimKenar != null &&
            KenarOku(v.tilsimKenar.text) != null;

        /// <summary>tilsim_madalyon_kenar.json okur; eksik ya da bozuksa null.</summary>
        public static KenarVerisi KenarOku(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            KenarVerisi k;
            try { k = JsonUtility.FromJson<KenarVerisi>(json); }
            catch (System.ArgumentException) { return null; }
            if (k == null || k.noktalar_duz == null || k.noktalar_duz.Length < 4 || k.noktalar_duz.Length % 4 != 0) return null;
            if (k.hale_kutu == null || k.hale_kutu.Length != 4) return null;
            return k;
        }

        public static TilsimMadalyon Kur(Transform ebeveyn, int katman, StillhouseVarliklar v)
        {
            var go = new GameObject("TilsimMadalyon");
            go.transform.SetParent(ebeveyn, false);
            var tm = go.AddComponent<TilsimMadalyon>();
            tm._katman = katman;
            tm.Insa(v);
            KatmanAyarla(go.transform, katman);
            return tm;
        }

        void Insa(StillhouseVarliklar v)
        {
            // 1) Madalyon modeli: GLB'nin kendi malzemesi yerine URP Lit (normal + ışıma + alfa kesimi)
            var model = Instantiate(v.tilsimHudModel, transform, false);
            model.name = "MadalyonModeli";
            _madalyonMat = new Material(v.tilsimMalzeme);
            _kodlaYapilan.Add(_madalyonMat);
            var sinir = new Bounds();
            bool ilk = true;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = _madalyonMat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (ilk) { sinir = r.bounds; ilk = false; } else sinir.Encapsulate(r.bounds);
            }

            // 2) Yön: kabartma ön yüz +z'de üretildi. İçe aktarıcı glTF'yi Unity'ye çevirirken bir ekseni aynalar
            //    (glTFast X'i). Kabartmanın hangi tarafta kaldığına bakıp efektleri aynı eksenle çeviririz.
            float merkezZ = ilk ? 1f : transform.InverseTransformPoint(sinir.center).z;
            _onZ = merkezZ >= 0f ? 1f : -1f;
            float xIsaret = _onZ > 0f ? -1f : 1f;

            var kenar = KenarOku(v.tilsimKenar.text);
            int n = kenar.noktalar_duz.Length / 4;
            _nokta = new Vector2[n];
            _normal = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var d = kenar.noktalar_duz;
                _nokta[i] = new Vector2(xIsaret * d[4 * i], d[4 * i + 1]);
                _normal[i] = new Vector2(xIsaret * d[4 * i + 2], d[4 * i + 3]);
            }
            var k = kenar.hale_kutu;

            // 3) Hale (arkada, yumuşak ışık) ve ateş (arkada, ısı haritası + gürültü)
            _haleMat = EfektMalzemesi(v.tilsimEfekt, 1f, v.tilsimHale, 3000);
            _atesMat = EfektMalzemesi(v.tilsimEfekt, 0f, v.tilsimIsi, 3001);
            Dortgen("Hale", k, xIsaret, -_onZ * HaleZ, _haleMat);
            Dortgen("Ates", k, xIsaret, -_onZ * AtesZ, _atesMat);

            // 4) Ateşin metale vuran yumuşak kenar ışığı (kabartmayı patlatmayacak mesafede)
            _renkliIsiklar = new Light[2];
            for (int i = 0; i < 2; i++)
            {
                var lg = new GameObject("RenkliIsik_" + i);
                lg.transform.SetParent(transform, false);
                lg.transform.localPosition = new Vector3(i == 0 ? -0.14f : 0.14f, 0.10f, _onZ * 0.12f);
                var l = lg.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = RenkliIsikMenzil;
                l.intensity = 0f;
                l.shadows = LightShadows.None;
                l.cullingMask = 1 << _katman;
                _renkliIsiklar[i] = l;
            }

            // 5) Parçacıklar: parıltı (yerinde yanıp söner), kıvılcım (≥0,55), kor (≥0,85)
            var yuvarlak = StillhouseGorsel.Yuvarlak;
            _parilti = Parcacik("Parilti", v.tilsimEfekt, yuvarlak, 0.009f, 0.9f, 12, true);
            _kivilcim = Parcacik("Kivilcim", v.tilsimEfekt, yuvarlak, 0.010f, 0.45f, 24, false);
            _kor = Parcacik("Kor", v.tilsimEfekt, yuvarlak, 0.016f, 1.1f, 24, false);

            // Ön yüz kameraya (yerel -z yönüne) baksın
            transform.localRotation = _onZ > 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
        }

        /// <summary>Her kare: t yakınlık (0–1), durum renk/enerji modu, aktif false ise efektler temizlenir.</summary>
        public void Guncelle(float t, bool aktif, TilsimDurum durum = TilsimDurum.Normal)
        {
            if (!aktif) { Temizle(); return; }
            t = Mathf.Clamp01(t);
            float tEf = durum == TilsimDurum.Tehlike ? Mathf.Max(t, 0.92f)
                      : durum == TilsimDurum.Saklan ? 0.25f
                      : durum == TilsimDurum.Parazit ? Mathf.Max(t, 0.65f)
                      : t;
            float zaman = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            var renk = TilsimGorunum.IsimaRengi(tEf, durum);
            float nabiz = TilsimGorunum.Nabiz(tEf, zaman);

            _madalyonMat.SetColor(EmisyonId, renk * (TilsimGorunum.YuzeyIsima(tEf) * nabiz * 0.45f));
            _haleMat.SetVector(RenkId, Dogrusal(renk) * (TilsimGorunum.HaleSiddeti(tEf) * nabiz * 0.72f));
            _atesMat.SetVector(RenkId, Dogrusal(renk));
            _atesMat.SetVector(SicakId, Dogrusal(TilsimGorunum.SicakRenk(tEf, durum)));
            _atesMat.SetFloat(GucId, TilsimGorunum.AtesGucu(tEf));
            _atesMat.SetFloat(GorunurId, TilsimGorunum.AtesGorunur(tEf));
            _atesMat.SetFloat(ZamanId, zaman);
            for (int i = 0; i < _renkliIsiklar.Length; i++)
            {
                _renkliIsiklar[i].color = renk;
                _renkliIsiklar[i].intensity = RenkliIsikGucu * TilsimGorunum.IsikGucu(tEf) * (nabiz + 0.1f * Mathf.Sin(zaman * 13f + i));
            }

            Yay(_kivilcim, ref _birikimKivilcim, TilsimGorunum.KivilcimOrani(tEf) * 18f * dt, 0.10f, Color.Lerp(renk, Color.white, 0.35f));
            Yay(_kor, ref _birikimKor, TilsimGorunum.KorOrani(tEf) * 14f * dt, 0.05f, durum == TilsimDurum.Parazit ? Color.white : KorRengi);
            Yay(_parilti, ref _birikimParilti, TilsimGorunum.ParlitiOrani(tEf) * 7f * dt, 0.002f, durum == TilsimDurum.Normal ? ParlitiRengi : Color.Lerp(renk, Color.white, 0.45f));
        }

        void Temizle()
        {
            if (_kivilcim != null) _kivilcim.Clear();
            if (_kor != null) _kor.Clear();
            if (_parilti != null) _parilti.Clear();
            _birikimParilti = _birikimKivilcim = _birikimKor = 0f;
        }

        void Yay(ParticleSystem ps, ref float birikim, float eklenen, float hiz, Color renk)
        {
            birikim += eklenen;
            while (birikim >= 1f)
            {
                birikim -= 1f;
                int i = Random.Range(0, _nokta.Length);
                var p = _nokta[i];
                var nr = _normal[i];
                var ep = new ParticleSystem.EmitParams
                {
                    position = new Vector3(p.x, p.y, _onZ * ParcacikZ),
                    velocity = new Vector3(nr.x * hiz * 0.6f + (Random.value - 0.5f) * hiz * 0.5f,
                                           nr.y * hiz * 0.3f + hiz * (0.6f + Random.value * 0.6f), 0f),
                    startColor = renk,
                    applyShapeToPosition = false,
                };
                ps.Emit(ep, 1);
            }
        }

        void OnDestroy()
        {
            foreach (var o in _kodlaYapilan) if (o != null) Destroy(o);
            _kodlaYapilan.Clear();
        }

        // --- Kurulum yardımcıları ---

        /// <summary>Doğrusal renk → SetColor/Light için (Linear projede Unity bunu yeniden doğrusala çevirir).</summary>
        static Color Dogrusal(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? c.gamma : c;

        Material EfektMalzemesi(Shader s, float mod, Texture doku, int sira)
        {
            var m = new Material(s) { renderQueue = sira };
            _kodlaYapilan.Add(m);
            m.SetFloat(ModId, mod);
            m.SetFloat(GorunurId, 1f);
            if (doku != null) m.SetTexture(BaseMapId, doku);
            m.SetVector(RenkId, Vector4.zero);
            return m;
        }

        void Dortgen(string ad, float[] k, float xIsaret, float z, Material m)
        {
            // glTF kutusu (x0,y0)-(x1,y1); uv (0,0) sol alt. x aynı eksen çevrimiyle Unity'ye taşınır.
            var mesh = new Mesh { name = "Tilsim" + ad };
            _kodlaYapilan.Add(mesh);
            mesh.vertices = new[]
            {
                new Vector3(xIsaret * k[0], k[1], z), new Vector3(xIsaret * k[2], k[1], z),
                new Vector3(xIsaret * k[2], k[3], z), new Vector3(xIsaret * k[0], k[3], z),
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            var go = new GameObject(ad);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        ParticleSystem Parcacik(string ad, Shader s, Texture doku, float boy, float omur, int azami, bool yanipSon)
        {
            var go = new GameObject(ad);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = true;
            main.startLifetime = omur;
            main.startSize = boy;
            main.startSpeed = 0f;
            main.maxParticles = azami;
            var em = ps.emission;
            em.enabled = false;            // üretim koddan: kenar noktalarından Emit
            var sh = ps.shape;
            sh.enabled = false;
            var renk = ps.colorOverLifetime;
            renk.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                yanipSon
                    ? new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) }
                    : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            renk.color = new ParticleSystem.MinMaxGradient(g);
            var pr = go.GetComponent<ParticleSystemRenderer>();
            var m = EfektMalzemesi(s, 1f, doku, 3002);
            m.SetVector(RenkId, Vector4.one);
            pr.sharedMaterial = m;
            pr.renderMode = ParticleSystemRenderMode.Billboard;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pr.receiveShadows = false;
            ps.Play();
            return ps;
        }

        static void KatmanAyarla(Transform t, int katman)
        {
            t.gameObject.layer = katman;
            for (int i = 0; i < t.childCount; i++) KatmanAyarla(t.GetChild(i), katman);
        }
    }
}
