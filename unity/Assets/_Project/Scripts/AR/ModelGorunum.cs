using System.Collections.Generic;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// glTF'ten gelen bir yaratık ya da eşya modelini oyuna hazırlar:
    /// - Boyunu gerçek metreye ölçekler, tabanını zemine oturtur.
    /// - Malzemeleri ARaki/HayaletCozulme'ye çevirir (dokusu korunur), böylece eşya arkasında yumuşakça erir.
    /// - Altına temas gölgesi koyar, DerinlikliARObjesi ekler.
    /// - Animasyonları çalar: çoğunlukla bekleme, arada bir başka hareket. İskeletsizse (Wisp) havada süzülür.
    /// - Görüş alanına ilk girişinde ve sonra arada bir kendi sesini yönlü (3B) çalar.
    /// </summary>
    public sealed class ModelGorunum : MonoBehaviour
    {
        [SerializeField] float boyM = 0.25f;
        [SerializeField] float havadaM;
        [SerializeField] bool kamerayaDon = true;
        [SerializeField] AudioClip ses;
        [SerializeField] float sesAraligiSn = 9f;

        static readonly string[] BeklemeAdlari = { "Idle", "idle", "Breath", "Hover", "Float", "Stand" };

        Animation _anim;
        readonly List<string> _klipler = new List<string>();
        string _bekleme;
        float _sonrakiHareket;
        float _sonrakiSes;
        AudioSource _kaynak;
        Transform _model;
        float _tabanY;
        bool _goruldu;

        public void Ayarla(float boy, float havada, AudioClip klip, bool kamerayaDon = true)
        {
            boyM = boy;
            havadaM = havada;
            ses = klip;
            kamerayaDon = kamerayaDon;
        }

        void Start()
        {
            _model = transform.childCount > 0 ? transform.GetChild(0) : transform;
            Olcekle();
            MalzemeleriCevir();
            GolgeEkle();
            if (GetComponent<DerinlikliARObjesi>() == null) gameObject.AddComponent<DerinlikliARObjesi>();
            AnimasyonHazirla();
            if (ses != null)
            {
                _kaynak = gameObject.AddComponent<AudioSource>();
                _kaynak.playOnAwake = false;
                _kaynak.spatialBlend = 1f;
                _kaynak.rolloffMode = AudioRolloffMode.Linear;
                _kaynak.minDistance = 0.4f;
                _kaynak.maxDistance = 4f;
            }
        }

        void Olcekle()
        {
            var rs = _model.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            float olcek = boyM / Mathf.Max(b.size.y, 1e-4f);
            _model.localScale *= olcek;
            // ölçek sonrası taban ve merkez: modeli kök noktasının tam üstüne oturt
            b.center = transform.position + (b.center - transform.position) * olcek;
            b.extents *= olcek;
            _model.position += new Vector3(transform.position.x - b.center.x, transform.position.y - b.min.y + havadaM,
                                           transform.position.z - b.center.z);
            _tabanY = _model.localPosition.y;
        }

        void MalzemeleriCevir()
        {
            var sh = Shader.Find("ARaki/HayaletCozulme");
            if (sh == null) return;
            foreach (var r in _model.GetComponentsInChildren<Renderer>(true))
            {
                var eski = r.sharedMaterials;
                var yeni = new Material[eski.Length];
                for (int i = 0; i < eski.Length; i++)
                {
                    var m = new Material(sh) { name = (eski[i] != null ? eski[i].name : "m") + "_hayalet" };
                    if (eski[i] != null)
                    {
                        Texture t = null;
                        foreach (var ad in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                            if (eski[i].HasProperty(ad) && (t = eski[i].GetTexture(ad)) != null) break;
                        if (t != null) m.SetTexture("_BaseMap", t);
                        foreach (var ad in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                            if (eski[i].HasProperty(ad)) { m.SetColor("_BaseColor", eski[i].GetColor(ad)); break; }
                    }
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
        }

        void GolgeEkle()
        {
            var sh = Shader.Find("ARaki/TemasGolgesi");
            if (sh == null || havadaM > 0.3f) return;
            var g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(g.GetComponent<Collider>());
            g.name = "TemasGolgesi";
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0f, 0.004f, 0f);
            g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float cap = boyM * 1.1f;
            g.transform.localScale = new Vector3(cap, cap, 1f);
            g.GetComponent<Renderer>().sharedMaterial = new Material(sh);
        }

        void AnimasyonHazirla()
        {
            _anim = GetComponentInChildren<Animation>(true);
            if (_anim == null) return;
            foreach (AnimationState s in _anim)
            {
                _klipler.Add(s.name);
                s.wrapMode = WrapMode.Loop;
            }
            foreach (var ad in BeklemeAdlari)
                if (_klipler.Contains(ad)) { _bekleme = ad; break; }
            if (_bekleme == null && _klipler.Count > 0) _bekleme = _klipler[0];
            if (_bekleme != null) _anim.Play(_bekleme);
            _anim.cullingType = AnimationCullingType.AlwaysAnimate;
            _sonrakiHareket = Time.time + Random.Range(3f, 7f);
        }

        void Update()
        {
            var kam = Camera.main;
            if (kam != null && kamerayaDon)
            {
                Vector3 yon = kam.transform.position - transform.position;
                yon.y = 0f;
                if (yon.sqrMagnitude > 1e-4f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(yon), 1f - Mathf.Exp(-2f * Time.deltaTime));
            }

            if (_anim == null)
            {
                // İskeletsiz model (Wisp): yavaş süzülme ve dönme
                var p = _model.localPosition;
                p.y = _tabanY + 0.025f * Mathf.Sin(Time.time * 1.7f);
                _model.localPosition = p;
                _model.Rotate(0f, 25f * Time.deltaTime, 0f, Space.Self);
            }
            else if (_klipler.Count > 1 && Time.time > _sonrakiHareket)
            {
                string ad = _klipler[Random.Range(0, _klipler.Count)];
                if (ad != _bekleme)
                {
                    _anim.CrossFade(ad, 0.25f);
                    _anim.CrossFadeQueued(_bekleme, 0.3f, QueueMode.CompleteOthers);
                }
                _sonrakiHareket = Time.time + Random.Range(5f, 9f);
            }

            if (_kaynak != null && kam != null)
            {
                Vector3 v = kam.WorldToViewportPoint(transform.position + Vector3.up * boyM * 0.5f);
                bool gorusde = v.z > 0.1f && v.z < 2.2f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f;
                if (gorusde && (!_goruldu || Time.time > _sonrakiSes))
                {
                    _kaynak.PlayOneShot(ses, 0.9f);
                    _goruldu = true;
                    _sonrakiSes = Time.time + sesAraligiSn;
                }
            }
        }
    }
}
