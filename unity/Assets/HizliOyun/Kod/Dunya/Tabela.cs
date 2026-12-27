using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Duvardaki işaretlerin üstüne gelen viraj tabelası: okları gidiş yönünü gösterir, son turda yeni dünyanın ışıklı tabelasına döner.
    /// Pist yokken (keşif ve serbest sürüş) ok yerine yıldız vardır.
    /// </summary>
    public sealed class Tabela
    {
        const float En = 0.42f, Boy = 0.40f;
        sealed class Levha { public int Id; public bool Son, Var; public Transform t; public Vector2 q; public float aci, yas, bekle; }
        readonly Varliklar _v; readonly Transform _kok; readonly List<Levha> _l = new List<Levha>();
        readonly Material _pano, _cer, _altin; Material _pano2, _cer2, _kanat2; readonly Material[] _ok2 = new Material[3]; Mesh _yildiz;
        Pist _p; Func<Vector2, bool> _gecti;

        public Tabela(Varliklar v)
        {
            _v = v; _kok = new GameObject("Tabelalar").transform; var kirmizi = new Color(0.90f, 0.13f, 0.09f);
            _pano = DunyaOrtak.Boya(new Color(0.93f, 0.93f, 0.90f), 0.05f, 0.12f); _cer = DunyaOrtak.Boya(kirmizi, 0.05f, 0.18f); _altin = DunyaOrtak.Boya(new Color(1f, 0.72f, 0.10f), 0.10f, 0.25f);
        }

        public void Goster(bool goster) { if (_kok.gameObject.activeSelf != goster) _kok.gameObject.SetActive(goster); }

        /// <summary>Tabelalar, dünya değişimi onlara ulaştıkça bu renklere döner. gecti null: hepsi çayır tabelası.</summary>
        public void SonDunya(Color c1, Color c2, Func<Vector2, bool> gecti)
        {
            _gecti = gecti; if (gecti == null) { for (int i = _l.Count - 1; i >= 0; i--) if (_l[i].Son) Kaldir(i); return; }
            if (_pano2 == null) { _pano2 = DunyaOrtak.Boya(new Color(0.03f, 0.035f, 0.05f), 0.45f); _cer2 = DunyaOrtak.Boya(c1, 0f, 1.4f); _kanat2 = DunyaOrtak.Boya(c1, 0f, 0.8f); for (int i = 0; i < 3; i++) _ok2[i] = DunyaOrtak.Boya(c2, 0f, 1f); }
            _cer2.SetColor("_Renk", c1); _kanat2.SetColor("_Renk", Color.Lerp(new Color(0.03f, 0.03f, 0.05f), c1, 0.45f)); foreach (var m in _ok2) m.SetColor("_Renk", c2);
        }

        void Kaldir(int i) { var f = _l[i].t.GetComponentInChildren<MeshFilter>(); if (f != null) UnityEngine.Object.Destroy(f.sharedMesh); UnityEngine.Object.Destroy(_l[i].t.gameObject); _l.RemoveAt(i); }

        public void Guncelle(List<IsaretYeri> isaretler, Pist pist, float dt)
        {
            if (pist != _p) { _p = pist; for (int i = _l.Count - 1; i >= 0; i--) Kaldir(i); }
            foreach (var l in _l) l.Var = false;
            foreach (var isr in isaretler)
            {
                var n = new Vector2(Mathf.Sin(isr.aci), Mathf.Cos(isr.aci)); var yer = new Vector2(isr.x, isr.z); bool son = _gecti != null && _gecti(yer);
                Koy(isr, false, yer + n * 0.035f, dt, son); if (son) Koy(isr, true, yer + n * 0.047f, dt, false);
            }
            for (int i = _l.Count - 1; i >= 0; i--) if (!_l[i].Var) Kaldir(i);
            if (_pano2 != null) for (int i = 0; i < 3; i++) _ok2[i].SetFloat("_Isik", 0.25f + 1.35f * Mathf.Pow(Mathf.Clamp01(Mathf.Sin((Time.time * 1.6f - i * 0.22f) * 6.283f)), 1.5f));      // oklar sırayla yanar
        }

        void Koy(IsaretYeri isr, bool son, Vector2 hedef, float dt, bool gidiyor)
        {
            Levha l = null; foreach (var x in _l) if (x.Id == isr.id && x.Son == son) l = x; float aci = isr.aci * Mathf.Rad2Deg;
            if (gidiyor && (l == null || (l.bekle += dt) > 0.8f)) return;      // yenisi önünde yükselince eskisi kalkar
            if (l == null) { l = new Levha { Id = isr.id, Son = son, q = hedef, aci = aci, t = Kur(isr, son, hedef) }; _l.Add(l); }
            l.Var = true; l.yas += dt; float a = 1f - Mathf.Exp(-dt * 3f);
            // ölçülen yer titreyebilir: küçük oynamaya uymaz, gerçek düzeltmeye yumuşak gelir
            if ((hedef - l.q).sqrMagnitude > 0.008f * 0.008f) l.q = Vector2.Lerp(l.q, hedef, a); if (Mathf.Abs(Mathf.DeltaAngle(l.aci, aci)) > 1.5f) l.aci = Mathf.LerpAngle(l.aci, aci, a);
            float k = DunyaOrtak.Tasan(l.yas / 0.75f), xz = Mathf.Clamp01(l.yas / 0.18f);
            l.t.SetPositionAndRotation(new Vector3(l.q.x, 0f, l.q.y), Quaternion.Euler(0f, l.aci, 0f)); l.t.localScale = new Vector3(xz, Mathf.Max(0.001f, k), xz);
        }

        Transform Kur(IsaretYeri isr, bool son, Vector2 q)
        {
            var t = new GameObject("Tabela_" + isr.id).transform; t.SetParent(_kok, false); var y = new Yapi(); var kup = DunyaOrtak.Kup;
            Material pano = son ? _pano2 : _pano, cer = son ? _cer2 : _cer, kanat = son ? _kanat2 : _cer; float y0 = Mathf.Clamp(isr.y, 0.235f, 0.55f), yon = 1f;
            if (_p != null) { float yaw = _p.YawS(_p.EnYakin(q) * _p.Adim) * Mathf.Deg2Rad; yon = Vector3.Dot(Quaternion.Euler(0f, isr.aci * Mathf.Rad2Deg, 0f) * Vector3.right, new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw))) > 0f ? 1f : -1f; }
            void P(Material m, float x, float yy, float z, float a, float b, float c, float don = 0f) => y.Ekle(kup, m, new Vector3(x, yy, z), new Vector3(a, b, c), Quaternion.Euler(0f, 0f, don));
            P(pano, 0f, y0, 0f, En, Boy, 0.016f);
            for (int k = -1; k <= 1; k += 2)
            {
                var kd = Quaternion.Euler(0f, k * 52f, 0f); var ky = new Vector3(k * (En * 0.5f + 0.031f), y0, -0.040f); y.Ekle(kup, kanat, ky, new Vector3(0.108f, Boy + 0.010f, 0.016f), kd);
                if (_p != null) for (int j = -1; j <= 1; j += 2) y.Ekle(kup, son ? _ok2[1] : pano, ky + Vector3.up * (j * 0.034f), new Vector3(0.022f, 0.100f, 0.024f), kd * Quaternion.Euler(0f, 0f, yon * j * 38f));
                P(cer, 0f, y0 + k * Boy * 0.5f, 0f, En + 0.012f, 0.010f, 0.022f); P(cer, k * En * 0.5f, y0, 0f, 0.010f, Boy, 0.022f);
                if (y0 > 0.27f) P(cer, k * En * 0.36f, (y0 - Boy * 0.5f) * 0.5f, 0.006f, 0.014f, y0 - Boy * 0.5f, 0.014f);
            }
            if (_p != null) for (int i = 0; i < 3; i++) for (int k = -1; k <= 1; k += 2) P(son ? _ok2[i] : cer, yon * (-0.095f + i * 0.095f), y0 + k * 0.052f, 0f, 0.030f, 0.155f, 0.024f, yon * k * 38f);
            else y.Ekle(_yildiz != null ? _yildiz : _yildiz = DunyaOrtak.Yildiz(), _altin, new Vector3(0f, y0 - 0.006f, 0.004f), new Vector3(0.27f, 0.27f, 0.11f));
            y.Bitir("Levha", t); Bicim.Golge(_v, t, 0.46f, 0.16f); return t;
        }
    }
}
