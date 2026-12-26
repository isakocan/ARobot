using UnityEngine;

namespace HizliOyun
{
    /// <summary>
    /// Oyuncunun arabasının pistteki yan yeri, yarışta ve safaride aynı. Çubuk şeridi kaydırır, ekrandaki araba o an o şeride geçer,
    /// robot arkasından kendi hızıyla aynı şeride gelir. Araba robotun önünde gittiği için bu, robotun birazdan geçeceği gerçek yerdir (robotun yeri tahmin edilmez).
    /// Robot şeritten belirgin ayrıysa (piste yeni giriyorsa) araba robotun gerçek yanındadır.
    /// </summary>
    public sealed class SeritTutus
    {
        float _robot, _hiz, _istek;
        /// <summary>Robotun tutacağı yan yer, metre, sağa artı.</summary>
        public float Serit { get; private set; }
        /// <summary>Arabanın pistteki yan yeri.</summary>
        public float D { get; private set; }
        /// <summary>Arabanın yana kayma hızı, m/sn: araba ancak gerçekten yana giderken o yana döner.</summary>
        public float YanHiz => _hiz;

        public void Sifirla(float yan = 0f) { Serit = _istek = 0f; _robot = yan; _hiz = 0f; D = Hedef; }
        /// <summary>Düz pistte geri dönünce sağ ile sol yer değişir.</summary>
        public void Cevir() { Serit = -Serit; _istek = -_istek; D = -D; _robot = -_robot; _hiz = 0f; }
        /// <summary>Her yeni pozda: robotun ölçülen yan yeri.</summary>
        public void Poz(float yan) => _robot = Mathf.Lerp(_robot, yan, 0.5f);

        /// <summary>Çubuk robotu gerçekten yana götürür, bırakınca bulunduğu şeritte kalır, yoldan çıkamaz. Araba dururken yana kaymaz.</summary>
        public void Kaydir(float cubuk, float hiz, float dt)
        {
            float yol = Mathf.Clamp01(0.2f + hiz / 0.25f) * dt;
            if (Mathf.Abs(cubuk) > 0.05f)
            {
                // araba çubuğa hemen uyar, robot aynı şeride kendi yumuşak hızıyla gelir. Robottan çok ayrılamaz, istek birikmez
                float i = _istek + cubuk * Ayarlar.CubukHiz * yol;
                i = Mathf.Clamp(i, Mathf.Min(_istek, _robot - Ayarlar.SeritOnde), Mathf.Max(_istek, _robot + Ayarlar.SeritOnde));
                _istek = Mathf.Clamp(i, -Ayarlar.SeritEnCok, Ayarlar.SeritEnCok);
            }
            Serit = Mathf.MoveTowards(Serit, _istek, Ayarlar.SeritHiz * yol);
        }

        float Hedef { get { float f = _robot - Serit; return _istek + f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.24f, 0.45f, Mathf.Abs(f))); } }

        public void Guncelle(float dt) { if (dt > 0f) D = Mathf.SmoothDamp(D, Hedef, ref _hiz, 0.09f, 0.8f, dt); }
    }
}
