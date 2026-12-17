using UnityEngine;

namespace HizliOyun
{
    /// <summary>Telefondan çıkan bütün sesler: kısa sesler, motor, patinaj ve müzik.</summary>
    public sealed class Ses : MonoBehaviour
    {
        Varliklar _v;
        AudioSource[] _kisa;
        AudioSource _motor, _patinaj, _muzik;
        int _sira;
        float _motorGuc, _motorPerde = 0.7f, _patinajGuc, _muzikHedef, _muzikPerde = 1f;

        public static Ses Kur(Varliklar v)
        {
            var s = new GameObject("Ses").AddComponent<Ses>();
            s._v = v;
            AudioSource K(bool dongu) { var a = s.gameObject.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0f; a.loop = dongu; return a; }
            s._kisa = new AudioSource[8];
            for (int i = 0; i < 8; i++) s._kisa[i] = K(false);
            s._motor = K(true); s._patinaj = K(true); s._muzik = K(true);
            s._motor.clip = v.Ses("engine"); s._patinaj.clip = v.Ses("skid");
            s._motor.volume = s._patinaj.volume = s._muzik.volume = 0f;
            return s;
        }

        public void Cal(string ad, float guc = 0.7f, float perde = 1f)
        {
            var k = _v.Ses(ad);
            if (k == null) { Debug.LogWarning("[HizliOyun] ses yok: " + ad); return; }
            _sira = (_sira + 1) % _kisa.Length;
            _kisa[_sira].pitch = perde;
            _kisa[_sira].PlayOneShot(k, guc);
        }

        /// <param name="hiz">0 dur, 1 tam hız</param>
        public void Motor(bool acik, float hiz, bool nitro, float patinaj)
        {
            _motorGuc = acik ? Ayarlar.MotorSes : 0f;
            _motorPerde = nitro ? 2f : Mathf.Lerp(0.7f, 1.5f, hiz);
            _patinajGuc = acik ? patinaj * 0.18f : 0f;
        }

        public void Muzik(AudioClip k, float guc, float perde = 1f)
        {
            if (_muzik.clip != k) { _muzik.clip = k; _muzik.volume = 0f; _muzik.Play(); }
            _muzikHedef = guc; _muzikPerde = perde;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            void Ak(AudioSource a, float guc, float sure)
            {
                a.volume = Mathf.MoveTowards(a.volume, guc, dt / sure);
                if (a.volume > 0.001f && !a.isPlaying && a.clip != null) a.Play();
                else if (a.volume <= 0.001f && a.isPlaying && a != _muzik) a.Stop();
            }
            Ak(_motor, _motorGuc, 0.8f); Ak(_patinaj, _patinajGuc, 0.8f); Ak(_muzik, _muzikHedef, 2f);
            _motor.pitch = Mathf.Lerp(_motor.pitch, _motorPerde, 1f - Mathf.Exp(-dt / 0.15f));
            _muzik.pitch = Mathf.MoveTowards(_muzik.pitch, _muzikPerde, dt * 0.2f);
        }
    }
}
