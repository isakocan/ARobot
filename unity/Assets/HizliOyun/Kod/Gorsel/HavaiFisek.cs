using System;
using System.Collections.Generic;
using UnityEngine;

namespace HizliOyun
{
    /// <summary>Oyuncunun baktığı yerde yerden kalkıp patlayan küçük havai fişekler. Beyaz parlama ve kamera sarsıntısı yoktur.</summary>
    public sealed class HavaiFisek
    {
        struct Roket { public Vector3 yer, hedef; public float bekle, yas, sure, iz; public Color renk; public bool kalkti; }
        static readonly Color[] Renkler = { Ayarlar.Renk(0xFF4B7A), Ayarlar.Altin, Ayarlar.Renk(0x29C7FF), Ayarlar.Renk(0x7BE04A), Ayarlar.Renk(0xB06BFF), Ayarlar.Renk(0xFF8A2A) };
        readonly Efekt _e; readonly Camera _kam;
        readonly List<Roket> _r = new List<Roket>();
        int _renk;

        public HavaiFisek(Efekt e, Camera kam) { _e = e; _kam = kam; }

        public void At(int adet, float ara = 0.24f)
        {
            var ileri = _kam.transform.forward; ileri.y = 0f; ileri.Normalize(); var sag = new Vector3(ileri.z, 0f, -ileri.x);
            for (int i = 0; i < adet; i++)
            {
                float u = UnityEngine.Random.Range(1.6f, 2.5f), yan = (i % 2 == 0 ? -1f : 1f) * UnityEngine.Random.Range(0.12f, 0.62f) * u;
                var yer = _kam.transform.position + ileri * u + sag * yan; yer.y = 0.02f;
                _r.Add(new Roket { yer = yer, hedef = yer + new Vector3(UnityEngine.Random.Range(-0.08f, 0.08f), UnityEngine.Random.Range(0.30f, 0.42f) * u, 0f), bekle = i * ara, sure = UnityEngine.Random.Range(0.42f, 0.55f), renk = Renkler[_renk++ % Renkler.Length] });
            }
        }

        public void Sil() => _r.Clear();

        public void Guncelle(float dt)
        {
            for (int i = _r.Count - 1; i >= 0; i--)
            {
                var r = _r[i];
                if ((r.bekle -= dt) > 0f) { _r[i] = r; continue; }
                if (!r.kalkti) { r.kalkti = true; _e.Ses.Cal3B("phaseJump2", r.yer, 0.22f, 1.5f, 0.12f); }
                r.yas += dt; float u = Mathf.Clamp01(r.yas / r.sure), y = 1f - (1f - u) * (1f - u);
                var p = Vector3.Lerp(r.yer, r.hedef, y);
                if ((r.iz -= dt) <= 0f) { r.iz = 0.02f; _e.Parca.Sac(Parcaciklar.Daire, 1, p, Vector3.down * 0.12f, 0.03f, Ayarlar.Altin, 0.022f, 0.35f, 0f); }
                if (u < 1f) { _r[i] = r; continue; }
                _r.RemoveAt(i);
                const int n = 30;
                for (int k = 0; k < n; k++)      // eşit dağılan küre
                {
                    float h = 1f - 2f * (k + 0.5f) / n, a = k * 2.39996f, c = Mathf.Sqrt(1f - h * h);
                    _e.Parca.Sac(k % 3 == 0 ? Parcaciklar.YildizBicim : Parcaciklar.Daire, 1, p, new Vector3(c * Mathf.Cos(a), h, c * Mathf.Sin(a)) * 0.85f, 0.10f, k % 5 == 0 ? Color.white : r.renk, 0.040f, 0.95f, 0.45f);
                }
                _e.Ses.Cal3B("impact", p, 0.22f, 0.62f, 0.15f); Titresim.Cal(Titresim.Dokunus);
            }
        }
    }
}
