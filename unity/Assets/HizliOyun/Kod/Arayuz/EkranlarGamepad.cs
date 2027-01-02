using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HizliOyun
{
    /// <summary>
    /// Menülerde gamepad: yön tuşu ya da sol çubuk düğmeler arasında gezer, A basar, B geri döner.
    /// Seçili düğmenin çevresi altın çizgiyle belirir. Fare kıpırdayınca seçim gizlenir.
    /// </summary>
    public sealed partial class Ekranlar
    {
        static readonly string[] OnDugme = { "BAŞLAT", "BAŞLA", "DEVAM", "YARIŞ", "TEKRAR" };
        readonly List<BasmaTepkisi> _gpListe = new List<BasmaTepkisi>();
        BasmaTepkisi _gpSecili;
        Outline _gpCizgi;
        bool _gpAktif, _gpTutuyor;
        float _gpTekrar;
        Vector2 _gpFare;

        static bool OnDugmeMi(string ad) { foreach (var o in OnDugme) if (ad == Parca.Cevir(o)) return true; return false; }
        static string DugmeAdi(BasmaTepkisi b) { var t = b.GetComponentInChildren<Text>(); return t != null ? t.text : ""; }
        static Vector2 Merkez(BasmaTepkisi b) => ((RectTransform)b.transform).position;

        static bool GeriMi(BasmaTepkisi x) { string s = DugmeAdi(x); return s == Parca.Cevir("GERİ") || s == Parca.Cevir("KAPAT") || s == Parca.Cevir("DEVAM ET"); }

        /// <summary>Android geri tuşu ve Esc: ekranda GERİ, KAPAT ya da DEVAM ET varsa ona basar.</summary>
        void GeriTusu()
        {
            var k = Keyboard.current;
            if (_acik == null || _tus != null || k == null || !k.escapeKey.wasPressedThisFrame) return;
            foreach (var t in _acik.GetComponentsInChildren<BasmaTepkisi>()) if (t.isActiveAndEnabled && GeriMi(t)) { t.Bas(); return; }
        }

        void GamepadGuncelle()
        {
            var fare = Pointer.current;
            if (fare != null)
            {
                var y = fare.position.ReadValue();
                if (fare.press.wasPressedThisFrame || (y - _gpFare).sqrMagnitude > 400f) { _gpFare = y; GpBirak(); }
            }
            var p = Gamepad.current;
            if (p == null || _acik == null) { GpBirak(); return; }

            Vector2 yon = p.dpad.ReadValue(), cubuk = p.leftStick.ReadValue();
            if (cubuk.magnitude > 0.55f) yon = cubuk;
            bool a = p.buttonSouth.wasPressedThisFrame, b = p.buttonEast.wasPressedThisFrame;
            bool hareket = false;
            if (yon.magnitude < 0.5f) { _gpTutuyor = false; _gpTekrar = 0f; }
            else if ((_gpTekrar -= Time.unscaledDeltaTime) <= 0f) { hareket = true; _gpTekrar = _gpTutuyor ? 0.13f : 0.35f; _gpTutuyor = true; }
            if (!hareket && !a && !b) { if (_gpSecili != null && !_gpSecili.isActiveAndEnabled) GpBirak(); return; }

            _gpListe.Clear();
            foreach (var t in _acik.GetComponentsInChildren<BasmaTepkisi>()) if (t.isActiveAndEnabled) _gpListe.Add(t);
            if (_gpListe.Count == 0)        // gösteri ekranı: herhangi bir basış oyuna döner
            {
                var sade = _acik.GetComponentInChildren<SadeBasma>();
                if (a && sade != null) sade.Basildi?.Invoke();
                return;
            }
            if (b) { _gpListe.Find(GeriMi)?.Bas(); return; }

            if (!_gpAktif || _gpSecili == null || !_gpListe.Contains(_gpSecili))
            {
                // ilk dokunuş seçimi gösterir. Ana düğme seçildiyse A onu hemen basar
                var on = _gpListe.Find(x => OnDugmeMi(DugmeAdi(x)));
                Sec(on ?? EnUstSol());
                _gpAktif = true;
                if (a && on != null) on.Bas();
                return;
            }
            if (a) { _gpSecili.Bas(); return; }

            Vector2 bas = Merkez(_gpSecili), n = yon.normalized; BasmaTepkisi en = null; float enSkor = float.MaxValue;
            foreach (var t in _gpListe)
            {
                if (t == _gpSecili) continue;
                var d = Merkez(t) - bas; float ileri = Vector2.Dot(d, n);
                if (ileri < 8f) continue;
                float skor = ileri + Mathf.Abs(d.x * n.y - d.y * n.x) * 2.5f;
                if (skor < enSkor) { enSkor = skor; en = t; }
            }
            if (en != null) { Sec(en); BasmaTepkisi.Ses?.Invoke(); }
        }

        BasmaTepkisi EnUstSol()
        {
            BasmaTepkisi en = null; float enSkor = float.MaxValue;
            foreach (var t in _gpListe) { var m = Merkez(t); float s = -m.y * 2f + m.x; if (s < enSkor) { enSkor = s; en = t; } }
            return en;
        }

        void Sec(BasmaTepkisi t)
        {
            if (_gpSecili != null) _gpSecili.Secili = false;
            if (_gpCizgi != null) Destroy(_gpCizgi);
            _gpSecili = t; t.Secili = true;
            _gpCizgi = t.gameObject.AddComponent<Outline>();
            _gpCizgi.effectColor = Ayarlar.Altin; _gpCizgi.effectDistance = new Vector2(5f, -5f);
        }

        void GpBirak()
        {
            if (!_gpAktif && _gpSecili == null) return;
            if (_gpSecili != null) _gpSecili.Secili = false;
            if (_gpCizgi != null) Destroy(_gpCizgi);
            _gpSecili = null; _gpCizgi = null; _gpAktif = false;
        }
    }
}
