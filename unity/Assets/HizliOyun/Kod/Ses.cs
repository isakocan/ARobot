using UnityEngine;

namespace HizliOyun
{
    /// <summary>Telefondan çıkan bütün sesler: kısa ve 3B mekânsal efektler, Türkçe spiker, kement uğultusu, motor, patinaj ve ritim zarflı müzik.</summary>
    public sealed class Ses : MonoBehaviour
    {
        static readonly int RitimId = Shader.PropertyToID("_HizliRitim");

        Varliklar _v;
        AudioSource[] _kisa, _uzay;
        AudioSource _motor, _patinaj, _muzik, _spiker, _kement;
        int _sira, _uzaySira;
        float _motorGuc, _motorPerde = 0.7f, _patinajGuc, _muzikHedef, _muzikPerde = 1f;
        float _spikerSon = -99f, _kementGuc, _kementPerde = 1.45f, _ritim;
        readonly float[] _ornek = new float[128];

        public static Ses Kur(Varliklar v)
        {
            var s = new GameObject("Ses").AddComponent<Ses>();
            s._v = v;
            AudioSource K(bool dongu) { var a = s.gameObject.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 0f; a.loop = dongu; return a; }
            s._kisa = new AudioSource[10];
            for (int i = 0; i < s._kisa.Length; i++) s._kisa[i] = K(false);

            s._uzay = new AudioSource[4];
            for (int i = 0; i < s._uzay.Length; i++)
            {
                var go = new GameObject("UzaySes_" + i);
                go.transform.SetParent(s.transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.loop = false;
                a.spatialBlend = 0.85f;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.minDistance = 0.4f;
                a.maxDistance = 6.5f;
                s._uzay[i] = a;
            }

            s._motor = K(true);
            s._patinaj = K(true);
            s._muzik = K(true);
            s._spiker = K(false);
            s._kement = K(true);
            s._motor.clip = v.Ses("engine");
            s._patinaj.clip = v.Ses("skid");
            s._kement.clip = v.Ses("engine");
            s._motor.volume = s._patinaj.volume = s._muzik.volume = s._kement.volume = 0f;
            s._spiker.priority = 64;
            return s;
        }

        public void Cal(string ad, float guc = 0.7f, float perde = 1f, float sapma = 0f)
        {
            var k = _v.Ses(ad);
            if (k == null) { Debug.LogWarning("[HizliOyun] ses yok: " + ad); return; }
            _sira = (_sira + 1) % _kisa.Length;
            float p = sapma > 0f ? perde * (1f + Random.Range(-sapma, sapma)) : perde;
            _kisa[_sira].pitch = Mathf.Clamp(p, 0.4f, 3f);
            _kisa[_sira].PlayOneShot(k, guc);
        }

        /// <summary>3B dünya konumundan mekânsal ses çalar: etrafa bakmadan yaratık/olay yönü duyulur.</summary>
        public void Cal3B(string ad, Vector3 yer, float guc = 0.7f, float perde = 1f, float sapma = 0.06f)
        {
            var k = _v.Ses(ad);
            if (k == null) { Debug.LogWarning("[HizliOyun] ses yok: " + ad); return; }
            _uzaySira = (_uzaySira + 1) % _uzay.Length;
            var a = _uzay[_uzaySira];
            a.transform.position = yer;
            float p = sapma > 0f ? perde * (1f + Random.Range(-sapma, sapma)) : perde;
            a.pitch = Mathf.Clamp(p, 0.4f, 3f);
            a.PlayOneShot(k, guc);
        }

        /// <summary>Önceden üretilmiş Türkçe spiker repliğini müzik kısma (ducking) ile çalar.</summary>
        public void Anons(string ad, bool oncelikli = false, float bekleme = 3.2f)
        {
            if (!Ayarlar.SpikerAcik) return;
            if (!oncelikli && (_spiker.isPlaying || Time.unscaledTime - _spikerSon < bekleme)) return;
            var k = _v.Ses(ad);
            if (k == null) { Debug.LogWarning("[HizliOyun] anons yok: " + ad); return; }
            _spiker.Stop();
            _spiker.clip = k;
            _spiker.pitch = 1f;
            _spiker.volume = 0.92f;
            _spiker.Play();
            _spikerSon = Time.unscaledTime;
        }

        /// <summary>Kristal kement yaratığa kilitliyken yükselen enerji uğultusu.</summary>
        public void KementSes(bool aktif, float doluluk01)
        {
            _kementGuc = aktif ? Mathf.Lerp(0.08f, 0.16f, Mathf.Clamp01(doluluk01)) : 0f;
            _kementPerde = Mathf.Lerp(1.45f, 2.35f, Mathf.Clamp01(doluluk01));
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

            float muzikHedef = _muzikHedef * (_spiker.isPlaying ? 0.52f : 1f);
            Ak(_motor, _motorGuc, 0.8f);
            Ak(_patinaj, _patinajGuc, 0.8f);
            Ak(_kement, _kementGuc, 0.14f);
            Ak(_muzik, muzikHedef, _spiker.isPlaying ? 0.25f : 0.9f);

            _motor.pitch = Mathf.Lerp(_motor.pitch, _motorPerde, 1f - Mathf.Exp(-dt / 0.15f));
            _kement.pitch = Mathf.Lerp(_kement.pitch, _kementPerde, 1f - Mathf.Exp(-dt / 0.10f));
            _muzik.pitch = Mathf.MoveTowards(_muzik.pitch, _muzikPerde, dt * 0.2f);

            // Müzik ritim zarfı (_HizliRitim): pist ışıkları ve AR kenar parıltısı müziğin nabzıyla nefes alır
            float hedefRitim = 0f;
            if (_muzik.isPlaying && _muzik.volume > 0.02f)
            {
                _muzik.GetOutputData(_ornek, 0);
                float top = 0f;
                for (int i = 0; i < _ornek.Length; i++) top += _ornek[i] * _ornek[i];
                float rms = Mathf.Sqrt(top / _ornek.Length);
                hedefRitim = Mathf.Clamp01((rms - 0.04f) * 5.5f);
            }
            _ritim = hedefRitim > _ritim
                ? Mathf.Lerp(_ritim, hedefRitim, 1f - Mathf.Exp(-dt * 18f))
                : Mathf.MoveTowards(_ritim, hedefRitim, dt * 2.2f);
            Shader.SetGlobalFloat(RitimId, _ritim);
        }
    }
}
