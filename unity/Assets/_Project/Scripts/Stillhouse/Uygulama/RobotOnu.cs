using System.Collections.Generic;
using ARaki.AR;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Mario Kart tarzı 3B robot gövdesi + ön alet rafı + pirinç kanca:
    /// - 0 kaput: robotun ön burnu ekranın alt ~%16'sında görünür, 360° aşağı bakınca gerçek robotu örter.
    /// - 1 gizli: gövde kapalı (yalnız kancada alet varken kanca ucu görünür).
    /// - 2 kanca ucu: yalnız pirinç kanca ve seçili alet görünür.
    /// - Yüklü 3 alet robotun ön rafında 3B olarak durur, seçilen alet kanca ucuna geçer.
    /// </summary>
    public sealed class RobotOnu : MonoBehaviour
    {
        const float RobotEnM = 0.19f, KesM = 0.072f, KaputOran = 0.088f;

        Camera _kam;
        Transform _seviye, _robot, _kanca, _aletYeri;
        Transform[] _rafYerleri = new Transform[3];
        GameObject[] _rafModelleri = new GameObject[3];
        int[] _rafAnahtar = { -1, -1, -1 };

        GameObject _aletModeli;
        int _aletAnahtar = -1;
        int _mod = -1;
        float _sallanma;
        float _kamEgim;

        public int Mod => _mod;

        public void Kur(Camera kam, int mod)
        {
            _kam = kam;
            if (kam.nearClipPlane > 0.01f) kam.nearClipPlane = 0.01f;
            _kamEgim = kam.transform.localEulerAngles.x;
            _seviye = new GameObject("RobotOnu").transform;
            _seviye.SetParent(kam.transform, false);
            _seviye.localRotation = Quaternion.Euler(-_kamEgim, 0f, 0f);
            KaputKur();
            KancaKur();
            RafKur();
            ModAyarla(mod);
        }

        /// <summary>360° bakış açısına göre 3B robot gövdesini gerçek robotun ekseninde sabit tutar (aşağı bakınca 3B gövde görünür).</summary>
        public void BakisGuncelle(float bakisYaw, float bakisPitch)
        {
            if (_seviye == null || _kam == null) return;
            _seviye.localRotation = Quaternion.Euler(-_kamEgim - bakisPitch, -bakisYaw, 0f);
        }

        public void ModAyarla(int mod)
        {
            _mod = Mathf.Clamp(mod, 0, 2);
            if (_robot != null) _robot.gameObject.SetActive(_mod == 0);
            if (_kanca != null) _kanca.gameObject.SetActive(_mod == 2 || _aletModeli != null);
            for (int i = 0; i < 3; i++)
                if (_rafYerleri[i] != null) _rafYerleri[i].gameObject.SetActive(_mod == 0);
        }

        /// <summary>
        /// Yüklü 3 aleti 3B ön rafta gösterir, seçili aleti öne pirinç kancaya alır (Mario Kart etkileşimli gövde hissi).
        /// </summary>
        public void RafVeKancaGuncelle(Slot[] slotlar, int seciliSlot, float dolum, float tehlike)
        {
            if (_seviye == null || slotlar == null) return;
            var V = StillhouseGorsel.V;

            // 1) 3'lü ön raf (seçili olmayan dolu slotlar kaputun üstünde dizili durur)
            for (int i = 0; i < 3 && i < slotlar.Length; i++)
            {
                var s = slotlar[i];
                bool rafta = _mod == 0 && s.Dolu && i != seciliSlot;
                int anahtar = rafta ? ((s.Yakalama ? 100 : 0) + s.Alet) : -1;
                if (anahtar != _rafAnahtar[i])
                {
                    _rafAnahtar[i] = anahtar;
                    if (_rafModelleri[i] != null) Destroy(_rafModelleri[i]);
                    _rafModelleri[i] = null;
                    if (anahtar >= 0 && V != null)
                    {
                        var prefab = s.Yakalama ? V.yakalamaModelleri[s.Alet] : V.turAletiModelleri[s.Alet];
                        if (prefab != null)
                        {
                            _rafModelleri[i] = Instantiate(prefab, _rafYerleri[i], false);
                            Olcekle(_rafModelleri[i].transform, _rafYerleri[i], 0.036f, true);
                            Malzemele(_rafModelleri[i], 0.55f, false);
                        }
                    }
                }
            }

            // 2) Kanca ucundaki seçili alet (hem Tür hem Yakalama aleti seçilince kancada görünür!)
            bool kancaDolu = seciliSlot >= 0 && seciliSlot < slotlar.Length && slotlar[seciliSlot].Dolu;
            int kancaAnahtar = kancaDolu ? ((slotlar[seciliSlot].Yakalama ? 100 : 0) + slotlar[seciliSlot].Alet) : -1;
            if (kancaAnahtar != _aletAnahtar)
            {
                _aletAnahtar = kancaAnahtar;
                if (_aletModeli != null) Destroy(_aletModeli);
                _aletModeli = null;
                if (kancaDolu && V != null)
                {
                    var s = slotlar[seciliSlot];
                    var prefab = s.Yakalama ? V.yakalamaModelleri[s.Alet] : V.turAletiModelleri[s.Alet];
                    if (prefab != null)
                    {
                        _aletModeli = Instantiate(prefab, _aletYeri, false);
                        Olcekle(_aletModeli.transform, _aletYeri, s.Yakalama ? 0.062f : 0.056f, true);
                        Malzemele(_aletModeli, 0.20f, true);
                    }
                }
            }

            _aletYeri.gameObject.SetActive(_aletModeli != null);
            if (_kanca != null) _kanca.gameObject.SetActive(_mod == 2 || _aletModeli != null);
            if (_aletModeli != null)
            {
                _sallanma += Time.deltaTime * (1.8f + 10f * tehlike);
                float s = Mathf.Sin(_sallanma) * (2.2f + 9f * tehlike);
                _aletYeri.localRotation = Quaternion.Euler(s, 0f, s * 0.55f) * Quaternion.Euler(0f, Time.time * (14f + 22f * dolum), 0f);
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
            // Üstteki beyaz kamera kubbesini kesin kes ki yalnız şık koyu yeşil/pirinç ön kaput ve kanca görünsün
            kes = Mathf.Min(kes, kamH - 0.032f);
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
            // Çok alçak, zarif ön kaput kenarı (~%8-9 ekran yüksekliği) — 360° aşağı bakınca tam 3B şasi görünür
            robot.transform.localPosition += new Vector3(0f, -0.026f, ileri + 0.008f);

            // Kaput üst kapağı: gövde kesitinin içi boş görünmesin diye koyu zeytin-çelik kaput plakası + pirinç çıta
            var kapakMat = PirincMalzeme(V, new Color(0.16f, 0.19f, 0.18f));
            var kapak = StillhouseGorsel.Parca(PrimitiveType.Cube, tut, "KaputKapak",
                new Vector3(0f, kes - kamH - 0.024f, ileri + 0.002f), new Vector3(0.148f, 0.007f, 0.140f), kapakMat);
            kapak.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var cita = StillhouseGorsel.Parca(PrimitiveType.Cube, tut, "PirincCita",
                new Vector3(0f, kes - kamH - 0.019f, ileri + 0.070f), new Vector3(0.132f, 0.004f, 0.007f), PirincMalzeme(V));
            cita.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var tabanMat = PirincMalzeme(V, new Color(0.10f, 0.12f, 0.13f));
            var taban = StillhouseGorsel.Parca(PrimitiveType.Cylinder, tut, "AltOrtu",
                new Vector3(0f, -kamH + 0.006f, -0.02f), new Vector3(0.24f, 0.006f, 0.24f), tabanMat);
            taban.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            foreach (var r in rendler)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var eski = r.sharedMaterials;
                var yeni = new Material[eski.Length];
                for (int i = 0; i < eski.Length; i++)
                {
                    var m = new Material(V.hayalet) { name = eski[i] != null ? eski[i].name : "robot" };
                    Color col = new Color(0.24f, 0.27f, 0.26f, 1f);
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
                    m.SetColor("_ShadeColor", parlak ? col : col * 0.42f);
                    m.SetColor("_RimColor", pirinc ? new Color(0.95f, 0.78f, 0.42f, 1f) : parlak ? col : new Color(0.72f, 0.62f, 0.44f, 1f));
                    m.SetFloat("_RimPower", pirinc ? 2.0f : 3.0f);
                    m.SetFloat("_RimStrength", pirinc ? 0.90f : parlak ? 0.65f : 0.50f);
                    m.SetFloat("_KesYukseklik", kes);
                    m.SetFloat("_FenerEtkisi", parlak ? 0.05f : 0.22f);
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
            }
            _robot = tut;
            Debug.Log($"[RobotOnu] kaput: {kes * 100f:0} cm üstü kesik, {ileri * 100f:0} cm öne kaydırıldı");
        }

        void RafKur()
        {
            float kamH = CanliOnKamera.KameraYukseklik;
            float[] xs = { -0.072f, 0f, 0.072f };
            for (int i = 0; i < 3; i++)
            {
                var t = new GameObject("Raf_" + i).transform;
                t.SetParent(_seviye, false);
                t.localPosition = new Vector3(xs[i], -kamH + 0.014f, 0.265f);
                _rafYerleri[i] = t;
            }
        }

        /// <summary>Pirinç kanca: ekranın en alt ortasında zarif kol ve üzerinde belirgin biçimde duran seçili 3B alet.</summary>
        void KancaKur()
        {
            var V = StillhouseGorsel.V;
            _kanca = new GameObject("Kanca").transform;
            _kanca.SetParent(_seviye, false);
            float kamH = CanliOnKamera.KameraYukseklik;
            _kanca.localPosition = new Vector3(0f, -kamH + 0.018f, 0.275f);
            var pirinc = PirincMalzeme(V);
            var koyu = PirincMalzeme(V, new Color(0.18f, 0.16f, 0.14f));
            StillhouseGorsel.Parca(PrimitiveType.Cylinder, _kanca, "kol", new Vector3(0f, 0f, -0.044f), new Vector3(0.009f, 0.050f, 0.009f), pirinc).localRotation = Quaternion.Euler(90f, 0f, 0f);
            StillhouseGorsel.Parca(PrimitiveType.Cylinder, _kanca, "bilezik", new Vector3(0f, 0f, -0.008f), new Vector3(0.017f, 0.005f, 0.017f), koyu).localRotation = Quaternion.Euler(90f, 0f, 0f);
            var catal = new GameObject("catal").transform;
            catal.SetParent(_kanca, false);
            catal.localPosition = new Vector3(0f, 0f, 0.010f);
            for (int i = -1; i <= 1; i += 2)
            {
                var d = StillhouseGorsel.Parca(PrimitiveType.Cylinder, catal, "dis" + i, new Vector3(0.013f * i, -0.002f, 0.012f), new Vector3(0.005f, 0.015f, 0.005f), pirinc);
                d.localRotation = Quaternion.Euler(72f, 0f, -18f * i);
            }
            _aletYeri = new GameObject("AletYeri").transform;
            _aletYeri.SetParent(_kanca, false);
            // Seçili alet kancanın tam üstünde, dik ve belirgin biçimde durur
            _aletYeri.localPosition = new Vector3(0f, 0.004f, 0.022f);
            _aletYeri.gameObject.SetActive(false);
            foreach (var r in _kanca.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Material PirincMalzeme(StillhouseVarliklar V, Color? renk = null)
        {
            var m = new Material(V != null && V.hayalet != null ? V.hayalet : Shader.Find("ARaki/HayaletCozulme")) { name = "kanca" };
            m.SetColor("_BaseColor", renk ?? new Color(0.80f, 0.62f, 0.32f));
            m.SetFloat("_KesYukseklik", 10f);
            m.SetFloat("_FenerEtkisi", 0.4f);
            m.SetFloat("_RimStrength", 0.35f);
            return m;
        }

        static void Malzemele(GameObject go, float fener, bool parlakVurgu)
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
                    Color col = new Color(0.85f, 0.80f, 0.72f, 1f);
                    if (eski[i] != null)
                    {
                        foreach (var ad in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                            if (eski[i].HasProperty(ad) && eski[i].GetTexture(ad) != null) { m.SetTexture("_BaseMap", eski[i].GetTexture(ad)); break; }
                        foreach (var ad in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                            if (eski[i].HasProperty(ad)) { col = eski[i].GetColor(ad); break; }
                    }
                    m.SetColor("_BaseColor", parlakVurgu ? Color.Lerp(col, Color.white, 0.20f) : col);
                    m.SetColor("_ShadeColor", col * (parlakVurgu ? 0.65f : 0.45f));
                    m.SetColor("_RimColor", parlakVurgu ? new Color(1f, 0.84f, 0.48f, 1f) : new Color(0.8f, 0.7f, 0.5f, 1f));
                    m.SetFloat("_RimPower", parlakVurgu ? 2.0f : 3.0f);
                    m.SetFloat("_RimStrength", parlakVurgu ? 0.85f : 0.35f);
                    m.SetFloat("_KesYukseklik", 10f);
                    m.SetFloat("_FenerEtkisi", fener);
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
            }
        }

        static void Olcekle(Transform model, Transform cerceve, float boy, bool tabanOtur)
        {
            var rendler = model.GetComponentsInChildren<Renderer>(true);
            Sinirlar(cerceve, rendler, out var mn, out var mx);
            float b = Mathf.Max(mx.y - mn.y, Mathf.Max(mx.x - mn.x, mx.z - mn.z));
            if (b < 1e-5f) return;
            model.localScale *= boy / b;
            Sinirlar(cerceve, rendler, out mn, out mx);
            model.localPosition -= new Vector3((mn.x + mx.x) * 0.5f, tabanOtur ? mn.y : mx.y, (mn.z + mx.z) * 0.5f);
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
