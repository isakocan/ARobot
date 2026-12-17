using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>Tılsım madalyonunun durumları (yakınlık, kule güvenliği, saldırı, parazit).</summary>
    public enum TilsimDurum { Normal, Saklan, Tehlike, Parazit }

    /// <summary>Tılsım görünümünün saf hesapları. t = yaratığa yakınlık (TurOyunu.Tilsim01): 0 yok, 1 çok yakın.</summary>
    public static class TilsimGorunum
    {
        public static readonly Color Kehribar = new Color(1.0f, 0.50f, 0.12f);
        public static readonly Color Kizil = new Color(1.0f, 0.10f, 0.04f);
        public static readonly Color Turkuaz = new Color(0.22f, 0.80f, 0.62f);
        public static readonly Color SolukParazit = new Color(0.72f, 0.70f, 0.86f);

        static float Ara(float a, float b, float x) => Mathf.Clamp01((x - a) / (b - a));

        /// <summary>Camların ışık rengi: hep kehribar, çok yakında koyulaşır. Renk değişimi yalnız özel durumu anlatır.</summary>
        public static Color IsimaRengi(float t, TilsimDurum durum = TilsimDurum.Normal)
        {
            if (durum == TilsimDurum.Saklan) return Turkuaz;
            if (durum == TilsimDurum.Parazit) return SolukParazit;
            if (durum == TilsimDurum.Tehlike) return Kizil;
            return Color.Lerp(Kehribar, new Color(1f, 0.34f, 0.07f), Ara(0.75f, 1f, Mathf.Clamp01(t)));
        }

        /// <summary>Ortadaki göz hiç tamamen sönmez, yaklaştıkça parlar.</summary>
        public static float MercekGucu(float t) => Mathf.Lerp(0.22f, 1.5f, Ara(0.05f, 0.85f, t));

        /// <summary>İçten dışa üç dalga (0, 1, 2) yaklaştıkça sırayla yanar.</summary>
        public static float DalgaGucu(float t, int i) => Mathf.SmoothStep(0f, 1f, Ara(0.20f + 0.22f * i, 0.36f + 0.22f * i, t)) * (1f + 0.3f * Mathf.Clamp01(t));

        public static float HaleSiddeti(float t) => Mathf.Lerp(0.05f, 0.55f, Ara(0.15f, 1f, t));

        /// <summary>Zincirde titreme ancak orta yakınlıktan sonra başlar (0–1).</summary>
        public static float Titreme(float t) => Ara(0.45f, 1f, t);

        /// <summary>Gözden dışa yayılan zayıf yoklama dalgasının saniyedeki sayısı: yakınken sıklaşır.</summary>
        public static float YoklamaHizi(float t) => Mathf.Lerp(0.22f, 1.5f, Mathf.Clamp01(t));
    }

    /// <summary>
    /// Sol üst HUD'daki Tılsım: şirket yapımı eskimiş pirinç madalyon (tilsim_madalyon.glb). Ortada sinyal kulesi ve cam göz,
    /// çevresinde üç cam dalga var. Yaklaştıkça dalgalar içten dışa yanar, madalyon zincirinde sallanır ve titrer.
    /// RobotOnu.TilsimHudKur kurar, TilsimGuncelle sürer. Model: tools/gorsel_pilot/tilsim/pirinc/madalyon_yap.py
    /// </summary>
    public sealed class TilsimMadalyon : MonoBehaviour
    {
        /// <summary>HUD kamerasının gördüğü yarı yükseklik ve merkez (m). Disk merkezi orijindedir, yarıçapı 0,079.</summary>
        public const float KadrajYari = 0.13f, KadrajMerkezY = 0.010f, DiskYari = 0.079f;
        const float AskiY = 0.165f;          // zincirin kadraj dışındaki askı noktası
        const float HaleYari = 0.119f;

        static readonly int KanalId = Shader.PropertyToID("_Kanal");
        static readonly int RenkId = Shader.PropertyToID("_Renk");
        static readonly int YalimId = Shader.PropertyToID("_Yalim");
        static readonly int MetalId = Shader.PropertyToID("_Metal");
        static readonly int TaramaId = Shader.PropertyToID("_Tarama");
        static readonly int AkisId = Shader.PropertyToID("_Akis");

        Material _mat, _haleMat;
        Mesh _haleMesh;
        Transform _aski;
        float _yoklama, _sallanti, _hizYumusak, _hizOnce, _aci, _aciHiz, _tarama, _akis;
        Transform _hale;

        public static bool Hazir(StillhouseVarliklar v) => v != null && v.tilsimHudModel != null && v.tilsimMalzeme != null && v.tilsimEfekt != null;

        public static TilsimMadalyon Kur(Transform ebeveyn, int katman, StillhouseVarliklar v)
        {
            var go = new GameObject("TilsimMadalyon");
            go.transform.SetParent(ebeveyn, false);
            var tm = go.AddComponent<TilsimMadalyon>();
            tm.Insa(v);
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = katman;
            return tm;
        }

        void Insa(StillhouseVarliklar v)
        {
            _aski = new GameObject("Aski").transform;
            _aski.SetParent(transform, false);
            _aski.localPosition = new Vector3(0f, AskiY, 0f);

            var model = Instantiate(v.tilsimHudModel, _aski, false);
            model.name = "MadalyonModeli";
            model.transform.localPosition = new Vector3(0f, -AskiY, 0f);
            _mat = new Material(v.tilsimMalzeme);
            var sinir = new Bounds();
            bool ilk = true;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterial = _mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (ilk) { sinir = r.bounds; ilk = false; } else sinir.Encapsulate(r.bounds);
            }
            // Kabartma Blender'da +z'ye bakar. İçe aktarıcı hangi tarafa çevirdiyse ön yüz kameraya (-z) döndürülür
            if (transform.InverseTransformPoint(sinir.center).z > 0f) model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            _haleMat = new Material(v.tilsimEfekt) { renderQueue = 3000 };
            _haleMat.SetFloat("_Mod", 1f);
            _haleMat.SetFloat("_Gorunur", 1f);
            _haleMat.SetTexture("_BaseMap", StillhouseGorsel.Yuvarlak);
            _haleMesh = new Mesh { name = "TilsimHale" };
            _haleMesh.vertices = new[] { new Vector3(-HaleYari, -HaleYari, 0.02f), new Vector3(HaleYari, -HaleYari, 0.02f), new Vector3(HaleYari, HaleYari, 0.02f), new Vector3(-HaleYari, HaleYari, 0.02f) };
            _haleMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            _haleMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _haleMesh.RecalculateBounds();
            var h = new GameObject("Hale");
            _hale = h.transform;
            h.transform.SetParent(_aski, false);
            h.transform.localPosition = new Vector3(0f, -AskiY, 0f);
            h.AddComponent<MeshFilter>().sharedMesh = _haleMesh;
            var hr = h.AddComponent<MeshRenderer>();
            hr.sharedMaterial = _haleMat;
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hr.receiveShadows = false;
        }

        /// <summary>Her kare: t yakınlık (0–1), hiz01 robotun hızı (zincir hızlanıp yavaşladıkça sallanır), nabiz yeni bir dalga uyandığında 1'den 0'a iner.</summary>
        public void Guncelle(float t, float hiz01, TilsimDurum durum, float nabiz = 0f)
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float z = Time.unscaledTime;
            t = Mathf.Clamp01(t);
            float g = durum == TilsimDurum.Tehlike ? 1f : durum == TilsimDurum.Saklan ? 0.30f : t;

            // Işıklar: göz nefes alır, gözden dışa zayıf bir yoklama dalgası yayılır, yaklaştıkça dalgalar kalıcı yanar
            _yoklama = Mathf.Repeat(_yoklama + dt * TilsimGorunum.YoklamaHizi(g), 1f);
            float nefes = durum == TilsimDurum.Tehlike ? 0.78f + 0.22f * Mathf.Sin(z * 15f) : 0.90f + 0.10f * Mathf.Sin(z * Mathf.Lerp(1.4f, 5f, g));
            var kanal = new Vector4(TilsimGorunum.MercekGucu(g) * nefes, 0f, 0f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float u = (_yoklama - 0.06f - 0.13f * i) / 0.09f;
                kanal[i + 1] = TilsimGorunum.DalgaGucu(g, i) * nefes + Mathf.Exp(-u * u) * Mathf.Lerp(0.30f, 0.62f, g);
            }
            // Camların içinde dolaşan sinyal: uzakta ağır bir yoklama ışığı döner, yaklaştıkça hızlanır ve ikiye bölünür.
            // Hep aynı yöne döner, yön göstermez
            _tarama = Mathf.Repeat(_tarama + dt * Mathf.Lerp(1.15f, 5.2f, g), Mathf.PI * 2f);
            _akis = Mathf.Repeat(_akis + dt * Mathf.Lerp(0.9f, 5.5f, g), Mathf.PI * 2f);
            float taramaGuc = durum == TilsimDurum.Parazit ? 0f : durum == TilsimDurum.Saklan ? 0.18f : Mathf.Lerp(0.34f, 0.75f, g);
            _mat.SetVector(TaramaId, new Vector4(_tarama, taramaGuc, Mathf.SmoothStep(0f, 1f, (g - 0.55f) / 0.25f), 0f));
            _mat.SetVector(AkisId, new Vector4(_akis, Mathf.Lerp(0.16f, 0.34f, g), 0f, 0f));
            // Yeni dalga uyanınca bütün camlar bir an birlikte parlar
            float cakma = nabiz * nabiz;
            for (int i = 0; i < 3; i++) kanal[i + 1] += cakma * (0.55f - 0.10f * i);
            kanal.x += cakma * 0.6f;
            if (durum == TilsimDurum.Parazit)
            {
                // Bozuk floresan gibi düzensiz kırpışır
                float k = Mathf.PerlinNoise(z * 11f, 3.7f);
                kanal *= k > 0.42f ? 0.55f + 0.6f * k : 0.12f;
            }
            var renk = TilsimGorunum.IsimaRengi(t, durum);
            _mat.SetVector(KanalId, kanal);
            _mat.SetVector(RenkId, renk);
            _mat.SetFloat(MetalId, Mathf.Lerp(0.80f, 0.95f, g));
            _haleMat.SetVector(RenkId, renk * (TilsimGorunum.HaleSiddeti(g) * Mathf.Clamp01(kanal.x) * nefes + cakma * 0.30f));
            _hale.localScale = Vector3.one * (1f + 0.22f * Mathf.Sin(Mathf.Clamp01(1f - nabiz) * Mathf.PI) * (nabiz > 0f ? 1f : 0f));
            transform.localScale = Vector3.one * (1f + 0.045f * cakma);

            // Zincir: robotun hızlanması savurur, yaylanarak durulur. Yakında ince ve hızlı titrer
            _hizYumusak = Mathf.Lerp(_hizYumusak, hiz01, 1f - Mathf.Exp(-6f * dt));
            float ivme = (_hizYumusak - _hizOnce) / Mathf.Max(dt, 0.001f);
            _hizOnce = _hizYumusak;
            _aciHiz += (-46f * _aci - 2.6f * _aciHiz + Mathf.Clamp(ivme, -4f, 4f) * 26f) * dt;
            _aci = Mathf.Clamp(_aci + _aciHiz * dt, -9f, 9f);
            _sallanti += dt * (1.1f + hiz01 * 4.5f + g * 2.2f);
            float titre = TilsimGorunum.Titreme(g);
            float roll = _aci + Mathf.Sin(_sallanti) * (0.9f + hiz01 * 1.8f + g * 1.2f) + Mathf.Sin(z * 61f) * 0.8f * titre;
            float yaw = Mathf.Sin(_sallanti * 0.63f + 1f) * (6f + 9f * g) + Mathf.Sin(z * 47f) * 2.2f * titre;
            _aski.localRotation = Quaternion.Euler(0f, yaw, roll);
            _aski.localPosition = new Vector3(Mathf.Sin(z * 73f) * 0.0011f * titre, AskiY + Mathf.Cos(z * 67f) * 0.0009f * titre, 0f);
            _mat.SetFloat(YalimId, yaw / 15f * 0.75f + roll * 0.03f);
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            if (_haleMat != null) Destroy(_haleMat);
            if (_haleMesh != null) Destroy(_haleMesh);
        }
    }
}
