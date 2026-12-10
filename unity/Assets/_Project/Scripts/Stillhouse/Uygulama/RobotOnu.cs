using System.Collections.Generic;
using ARaki.AR;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Ekranın altındaki robot önü. Üç seçenek (Robot standında ve MENÜ'de değiştirilir):
    /// 0 kaput: robotun burnu alttan ~%19 (araba kaputu gibi), 1 gizli: hiçbir şey çizilmez,
    /// 2 kanca ucu: yalnız pirinç kanca ve uçtaki alet görünür. Kancada yakalama aleti hazırsa üç seçenekte de görünür.
    /// Robot modeli kameraya bağlıdır, zemine paralel durur. Gövde kapağının üstü kesilir (anten ve kubbe görüşü kapatmasın).
    /// </summary>
    public sealed class RobotOnu : MonoBehaviour
    {
        const float RobotEnM = 0.20f, KesM = 0.10f, KaputOran = 0.19f;

        Camera _kam;
        Transform _seviye, _robot, _kanca, _aletYeri;
        GameObject _aletModeli;
        int _aletId = -1;
        int _mod = -1;
        float _sallanma;

        public int Mod => _mod;

        public void Kur(Camera kam, int mod)
        {
            _kam = kam;
            if (kam.nearClipPlane > 0.01f) kam.nearClipPlane = 0.01f;
            _seviye = new GameObject("RobotOnu").transform;
            _seviye.SetParent(kam.transform, false);
            _seviye.localRotation = Quaternion.Euler(-kam.transform.localEulerAngles.x, 0f, 0f);
            KaputKur();
            KancaKur();
            ModAyarla(mod);
        }

        public void ModAyarla(int mod)
        {
            _mod = Mathf.Clamp(mod, 0, 2);
            if (_robot != null) _robot.gameObject.SetActive(_mod == 0);
            if (_kanca != null) _kanca.gameObject.SetActive(_mod == 2);
        }

        /// <summary>Kancadaki yakalama aleti (-1: yok). Hazırlanınca kanca ucunda sallanır.</summary>
        public void KancadakiAlet(int yakalamaAleti, float dolum, float tehlike)
        {
            if (_seviye == null) return;
            if (yakalamaAleti != _aletId)
            {
                _aletId = yakalamaAleti;
                if (_aletModeli != null) Destroy(_aletModeli);
                _aletModeli = null;
                var V = StillhouseGorsel.V;
                if (yakalamaAleti >= 0 && V != null && V.yakalamaModelleri[yakalamaAleti] != null)
                {
                    _aletModeli = Instantiate(V.yakalamaModelleri[yakalamaAleti], _aletYeri, false);
                    Olcekle(_aletModeli.transform, _aletYeri, 0.055f);
                    Malzemele(_aletModeli, 0.5f, false);
                }
            }
            _aletYeri.gameObject.SetActive(_aletModeli != null);
            // Kanca ucu her modda aletle birlikte görünür; gizli modda yalnız alet hazırken
            if (_kanca != null) _kanca.gameObject.SetActive(_mod == 2 || _aletModeli != null);
            if (_aletModeli != null)
            {
                _sallanma += Time.deltaTime * (2f + 10f * tehlike);
                float s = Mathf.Sin(_sallanma) * (3f + 9f * tehlike);
                _aletYeri.localRotation = Quaternion.Euler(s, 0f, s * 0.6f) * Quaternion.Euler(0f, Time.time * 20f * dolum, 0f);
            }
        }

        void KaputKur()
        {
            var V = StillhouseGorsel.V;
            if (V == null || V.robotModel == null) return;
            float kamH = _kam.transform.position.y > 0.05f ? _kam.transform.position.y : CanliOnKamera.KameraYukseklik;
            var tut = new GameObject("Kaput").transform;
            tut.SetParent(_seviye, false);
            var robot = Instantiate(V.robotModel, tut, false);
            var rendler = robot.GetComponentsInChildren<Renderer>(true);
            Sinirlar(_seviye, rendler, out var mn, out var mx);
            if (mx.x - mn.x < 1e-4f) return;
            robot.transform.localScale *= RobotEnM / (mx.x - mn.x);
            Sinirlar(_seviye, rendler, out mn, out mx);
            robot.transform.localPosition += new Vector3(-(mn.x + mx.x) * 0.5f, -kamH - mn.y, -(mn.z + mx.z) * 0.5f);

            float kes = KesM;
            foreach (var r in rendler)
            {
                var me = Agi(r);
                if (me == null) continue;
                var mats = r.sharedMaterials;
                for (int i = 0; i < me.subMeshCount && i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].name.Contains("Govde")) continue;
                    var b = me.GetSubMesh(i).bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        var k = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                        kes = Mathf.Max(kes, _seviye.InverseTransformPoint(r.transform.TransformPoint(k)).y + kamH + 0.001f);
                    }
                }
            }
            kes = Mathf.Min(kes, kamH - 0.01f);
            var koseler = new List<Vector3>();
            foreach (var r in rendler)
            {
                var me = Agi(r);
                if (me == null) continue;
                var vs = me.vertices;
                for (int sm = 0; sm < me.subMeshCount; sm++)
                {
                    foreach (int i in me.GetIndices(sm))
                    {
                        var p = _seviye.InverseTransformPoint(r.transform.TransformPoint(vs[i]));
                        if (p.y + kamH <= kes) koseler.Add(p);
                    }
                }
            }
            // Kamera henüz yerinde değilse ekran oranı yanlış ölçülür: kamera yerel uzayında ölç
            float EnUst(float kay)
            {
                float u = 0f;
                foreach (var p in koseler)
                {
                    var v = _kam.WorldToViewportPoint(_seviye.TransformPoint(p + new Vector3(0f, 0f, kay)));
                    if (v.z > 0f) u = Mathf.Max(u, v.y);
                }
                return u;
            }
            float ileri = 0f;
            float yon = EnUst(0f) < KaputOran ? 0.005f : -0.005f;
            for (int adim = 0; adim < 80; adim++)
            {
                float u = EnUst(ileri + yon);
                if (yon > 0f ? u > KaputOran : u < KaputOran) break;
                ileri += yon;
            }
            // Burnun, pirinç detayların ve ön farın görünmesi için hafifçe öne ve aşağı oturt
            robot.transform.localPosition += new Vector3(0f, -0.012f, ileri + 0.055f);
            foreach (var r in rendler)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var eski = r.sharedMaterials;
                var yeni = new Material[eski.Length];
                for (int i = 0; i < eski.Length; i++)
                {
                    var m = new Material(V.hayalet) { name = eski[i] != null ? eski[i].name : "robot" };
                    Color col = new Color(0.22f, 0.24f, 0.23f, 1f);
                    if (eski[i] != null)
                    {
                        foreach (var ad in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                            if (eski[i].HasProperty(ad) && eski[i].GetTexture(ad) != null) { m.SetTexture("_BaseMap", eski[i].GetTexture(ad)); break; }
                        foreach (var ad in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                            if (eski[i].HasProperty(ad)) { col = eski[i].GetColor(ad); break; }
                    }
                    string mnAd = eski[i] != null ? eski[i].name : "";
                    bool pirinc = mnAd.Contains("Pirinc");
                    bool parlak = mnAd.Contains("Far") || mnAd.Contains("Led");
                    m.SetColor("_BaseColor", col);
                    m.SetColor("_ShadeColor", parlak ? col : col * 0.38f);
                    m.SetColor("_RimColor", pirinc ? new Color(0.95f, 0.78f, 0.42f, 1f) : parlak ? col : new Color(0.65f, 0.56f, 0.40f, 1f));
                    m.SetFloat("_RimPower", pirinc ? 2.2f : 3.2f);
                    m.SetFloat("_RimStrength", pirinc ? 0.85f : parlak ? 0.6f : 0.45f);
                    m.SetFloat("_KesYukseklik", kes + 0.015f);
                    m.SetFloat("_FenerEtkisi", parlak ? 0.05f : 0.18f);
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
            }
            _robot = tut;
            Debug.Log($"[RobotOnu] kaput: {kes * 100f:0} cm üstü kesik, {ileri * 100f:0} cm öne kaydırıldı");
        }

        /// <summary>Pirinç kanca: ekranın alt ortasından öne uzanan kol ve uçta aleti tutan çatal.</summary>
        void KancaKur()
        {
            var V = StillhouseGorsel.V;
            _kanca = new GameObject("Kanca").transform;
            _kanca.SetParent(_seviye, false);
            float kamH = CanliOnKamera.KameraYukseklik;
            // Kameranın altında, alt kenarda görünecek kadar önde
            _kanca.localPosition = new Vector3(0f, -kamH + 0.035f, 0.17f);
            var pirinc = PirincMalzeme(V);
            var koyu = PirincMalzeme(V, new Color(0.18f, 0.16f, 0.14f));
            StillhouseGorsel.Parca(PrimitiveType.Cylinder, _kanca, "kol", new Vector3(0f, 0f, -0.05f), new Vector3(0.012f, 0.06f, 0.012f), pirinc).localRotation = Quaternion.Euler(90f, 0f, 0f);
            StillhouseGorsel.Parca(PrimitiveType.Cylinder, _kanca, "bilezik", new Vector3(0f, 0f, -0.012f), new Vector3(0.022f, 0.006f, 0.022f), koyu).localRotation = Quaternion.Euler(90f, 0f, 0f);
            var catal = new GameObject("catal").transform;
            catal.SetParent(_kanca, false);
            catal.localPosition = new Vector3(0f, 0f, 0.012f);
            for (int i = -1; i <= 1; i += 2)
            {
                var d = StillhouseGorsel.Parca(PrimitiveType.Cylinder, catal, "dis" + i, new Vector3(0.014f * i, -0.004f, 0.012f), new Vector3(0.006f, 0.016f, 0.006f), pirinc);
                d.localRotation = Quaternion.Euler(70f, 0f, -18f * i);
            }
            _aletYeri = new GameObject("AletYeri").transform;
            _aletYeri.SetParent(_kanca, false);
            _aletYeri.localPosition = new Vector3(0f, -0.03f, 0.03f);
            _aletYeri.gameObject.SetActive(false);
            foreach (var r in _kanca.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material PirincMalzeme(StillhouseVarliklar V, Color? renk = null)
        {
            var m = new Material(V != null && V.hayalet != null ? V.hayalet : Shader.Find("ARaki/HayaletCozulme")) { name = "kanca" };
            m.SetColor("_BaseColor", renk ?? new Color(0.78f, 0.6f, 0.3f));
            m.SetFloat("_KesYukseklik", 10f);
            m.SetFloat("_FenerEtkisi", 0.4f);
            m.SetFloat("_RimStrength", 0.35f);
            return m;
        }

        static void Malzemele(GameObject go, float fener, bool golge)
        {
            var V = StillhouseGorsel.V;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var eski = r.sharedMaterials;
                var yeni = new Material[eski.Length];
                for (int i = 0; i < eski.Length; i++)
                {
                    var m = new Material(V.hayalet) { name = "kanca_alet" };
                    if (eski[i] != null)
                    {
                        foreach (var ad in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                            if (eski[i].HasProperty(ad) && eski[i].GetTexture(ad) != null) { m.SetTexture("_BaseMap", eski[i].GetTexture(ad)); break; }
                        foreach (var ad in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                            if (eski[i].HasProperty(ad)) { m.SetColor("_BaseColor", eski[i].GetColor(ad)); break; }
                    }
                    m.SetFloat("_KesYukseklik", 10f);
                    m.SetFloat("_FenerEtkisi", fener);
                    m.SetFloat("_RimStrength", 0.3f);
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
            }
        }

        static void Olcekle(Transform model, Transform cerceve, float boy)
        {
            var rendler = model.GetComponentsInChildren<Renderer>(true);
            Sinirlar(cerceve, rendler, out var mn, out var mx);
            float b = Mathf.Max(mx.y - mn.y, Mathf.Max(mx.x - mn.x, mx.z - mn.z));
            if (b < 1e-5f) return;
            model.localScale *= boy / b;
            Sinirlar(cerceve, rendler, out mn, out mx);
            model.localPosition -= new Vector3((mn.x + mx.x) * 0.5f, mx.y, (mn.z + mx.z) * 0.5f);
        }

        static Mesh Agi(Renderer r) => r is SkinnedMeshRenderer smr ? smr.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null);

        static void Sinirlar(Transform cerceve, Renderer[] rendler, out Vector3 mn, out Vector3 mx)
        {
            mn = Vector3.one * float.MaxValue;
            mx = Vector3.one * float.MinValue;
            foreach (var r in rendler)
            {
                var m = Agi(r);
                if (m == null) continue;
                foreach (var v in m.vertices)
                {
                    var p = cerceve.InverseTransformPoint(r.transform.TransformPoint(v));
                    mn = Vector3.Min(mn, p);
                    mx = Vector3.Max(mx, p);
                }
            }
        }
    }
}
