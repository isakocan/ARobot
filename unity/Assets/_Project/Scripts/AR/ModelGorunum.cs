using System.Collections.Generic;
using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// glTF'ten gelen bir yaratık ya da eşya modelini oyuna hazırlar:
    /// - Boyunu gerçek metreye ölçekler, tabanını zemine oturtur.
    /// - Malzemeleri ARaki/HayaletCozulme'ye çevirir (dokusu korunur), böylece eşya arkasında yumuşakça erir.
    /// - Altına temas gölgesi koyar, DerinlikliARObjesi ekler.
    /// - Animasyonları çalar: dururken bekleme ve arada bir başka hareket, yolda giderken yürüme.
    /// - Yürürken ayak kaymaz: yürüme klibinin doğal adım hızı başta ölçülür, klip yolun hızına göre hızlanır/yavaşlar.
    ///   Klip yaratığı kendisi ileri taşıyorsa (kök hareketi) kök kemiği yerinde tutulur, yolu yalnız sahne sürer.
    /// - Havada duranlar (İfrit, Wisp) hafifçe süzülür, gölgeleri yerde kalır.
    /// - Görüş alanına ilk girişinde ve sonra arada bir kendi sesini yönlü (3B) çalar.
    /// </summary>
    public sealed class ModelGorunum : MonoBehaviour
    {
        [SerializeField] float boyM = 0.25f;
        [SerializeField] float havadaM;
        [SerializeField] AudioClip ses;
        [SerializeField] float sesAraligiSn = 9f;
        [SerializeField, Range(0f, 1f)] float saydamlik = 1f;
        [SerializeField] string yuruKlibi;

        static readonly string[] BeklemeAdlari = { "Idle", "idle", "Breath", "Hover", "Float", "Stand" };
        static readonly string[] YerDegistirenler = { "Walk", "Run", "Trot", "Sneak", "Glide", "Jump", "Pounce", "Rear", "Gallop", "Fly" };
        static readonly string[] Disari = { "Struggle" }; // yakalanma hareketi: bu sahnede çalınmaz

        Animation _anim;
        readonly List<string> _klipler = new List<string>();
        string _bekleme;
        float _sonrakiHareket;
        float _sonrakiSes;
        AudioSource _kaynak;
        Transform _model;
        float _tabanY;
        Transform[] _kemikler;
        float _tabanaKemik;
        bool _goruldu;

        // Yürüme / koşma + prosedürel üst gövde/kol hareketi (A-pose sertliğini giderir)
        float _hedefHiz;
        bool _kosuyor;
        bool _yuruyor;
        string _aktifKlip;
        float _dogalHiz;          // klibin 1x hızda ayağın yere göre geri gittiği hız (m/sn)
        Transform _kokKemik, _solKol, _sagKol, _omurga, _bas;
        float _salinimFaz;
        Vector3 _kokSabit;        // kök kemiğin yaratık köküne göre bekleme duruşundaki yeri
        bool _kokKilit;
        float _durmaBas;

        /// <summary>Sahne bileşeni atar: derlemeye girmesi için shader'lar sahnede başvurulu olmalı.</summary>
        public static Shader HayaletShader, GolgeShader;

        /// <summary>Ortak aile gölgesi gibi ek 3B katmanlarda çift temas gölgesini ve çift derinlik bileşenini önler.</summary>
        public bool Golgesiz { get; set; }
        public bool Derinliksiz { get; set; }

        public float DogalHiz => _dogalHiz;
        public bool KokKilitli => _kokKilit;

        public void Ayarla(float boy, float havada, AudioClip klip, float saydam = 1f, string yuru = null)
        {
            boyM = boy;
            havadaM = havada;
            ses = klip;
            saydamlik = saydam;
            yuruKlibi = yuru;
        }

        /// <summary>Yolun o anki hızı (m/sn). 0 ise durur ve bekleme hareketi oynar.</summary>
        public void HareketAyarla(float hizMs, bool kos = false)
        {
            _hedefHiz = hizMs;
            _kosuyor = kos;
        }

        // Tek seferlik hareket (vuruş, direniş): sürerken yürüme/bekleme seçimi karışmaz
        float _ozelBitis = -1f;
        string _ozelKlip;
        bool _direniyor;
        bool OzelSuruyor => _ozelKlip != null;

        /// <summary>Verilen klibi tam bu sürede bir kez oynatır. Klip yoksa hiçbir şey yapmaz.</summary>
        public void KlipOynat(string ad, float sure)
        {
            if (_anim == null || string.IsNullOrEmpty(ad) || _anim[ad] == null || !_anim.gameObject.activeInHierarchy) return;
            var st = _anim[ad];
            st.time = 0f;
            st.speed = st.length / Mathf.Max(sure, 0.1f);
            _anim.CrossFade(ad, 0.08f);
            _ozelKlip = ad;
            _ozelBitis = Time.time + sure;
        }

        /// <summary>Yakalama kilidindeyken çırpınma hareketi döner.</summary>
        public void DirenisAyarla(bool acik)
        {
            if (_direniyor == acik) return;
            _direniyor = acik;
            if (acik) KlipOynat("Struggle", 1.1f);
            else if (_ozelKlip == "Struggle") _ozelBitis = 0f;
        }

        void Start()
        {
            _model = transform.childCount > 0 ? transform.GetChild(0) : transform;
            // Önce bekleme duruşu uygulanır, zemine oturtma o duruştaki gerçek ayaklara göre yapılır
            AnimasyonHazirla();
            Olcekle();
            YurumeOlc();
            MalzemeleriCevir();
            UstGovdeKemikleriniBul();
            if (!Golgesiz) GolgeEkle();
            if (!Derinliksiz && GetComponent<DerinlikliARObjesi>() == null) gameObject.AddComponent<DerinlikliARObjesi>();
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

        /// <summary>
        /// Bekleme duruşundaki gerçek köşe noktalarından (iskeletli modelde BakeMesh) boyu ölçer ve ölçekler.
        /// En alt nokta zemine (kök yüksekliğine) oturur. Yere basan kısmın (en alttaki 1,5 cm) ortası kök noktasının
        /// tam üstüne gelir: gölge ayakların altında kalır, kuyruk ya da gövde ayakları dönme noktasından kaydırmaz.
        /// </summary>
        void Olcekle()
        {
            // Bekleme animasyonu boyunca 8 anda örnekle, ortanca duruşa göre oturt (tek ana göre oturtunca
            // animasyonun başka anlarında ayaklar birkaç cm gömülüyor ya da kalkıyordu)
            AnimationState bekleme = _anim != null && _bekleme != null ? _anim[_bekleme] : null;
            int ornek = bekleme != null && bekleme.length > 0f ? 8 : 1;
            var altlar = new List<float>(); var ustler = new List<float>();
            var ayakX = new List<float>(); var ayakZ = new List<float>();
            for (int k = 0; k < ornek; k++)
            {
                if (bekleme != null)
                {
                    bekleme.time = bekleme.length * k / ornek;
                    _anim.Sample();
                }
                var noktalar = DunyaNoktalari();
                if (noktalar.Count == 0) return;
                float a = float.MaxValue, u = float.MinValue;
                foreach (var p in noktalar) { a = Mathf.Min(a, p.y); u = Mathf.Max(u, p.y); }
                // Yere basan bölgenin ortası: en alttaki %6'lık bant (ölçekten bağımsız)
                float bant = (u - a) * 0.06f;
                Vector3 ay = Vector3.zero;
                int n = 0;
                foreach (var p in noktalar)
                    if (p.y <= a + bant) { ay += p; n++; }
                ay /= Mathf.Max(n, 1);
                altlar.Add(a); ustler.Add(u); ayakX.Add(ay.x); ayakZ.Add(ay.z);
            }
            if (bekleme != null)
            {
                bekleme.time = 0f;
                _anim.Sample();
            }
            float altY = Ortanca(altlar), ustY = Ortanca(ustler);
            Vector3 ayak = new Vector3(Ortanca(ayakX), altY, Ortanca(ayakZ));
            float olcek = boyM / Mathf.Max(ustY - altY, 1e-4f);
            Vector3 kok = transform.position;
            _model.localScale *= olcek;
            // ölçek kök etrafında: dünya noktası p -> kok + (p - kok) * olcek
            Vector3 ayakS = kok + (ayak - kok) * olcek;
            float altS = kok.y + (altY - kok.y) * olcek;
            _model.position += new Vector3(kok.x - ayakS.x, kok.y - altS + havadaM, kok.z - ayakS.z);
            _tabanY = _model.localPosition.y;
            if (_anim != null && havadaM <= 0f) AyakKilidiHazirla();
        }

        /// <summary>
        /// Yürüme klibinin doğal hızını ölçer: klip 32 anda örneklenir, her anda en alçak kemik (yere basan ayak)
        /// bulunur, ardışık iki anda aynı ayak basıyorsa yaratığa göre yatay hızı alınır, ortancası doğal hızdır.
        /// Klip kökü ileri taşıyorsa (kök hareketi) kökün yolu da ölçülür, büyük olanı alınır ve kök sabitlenir.
        /// </summary>
        void YurumeOlc()
        {
            if (_anim == null || string.IsNullOrEmpty(yuruKlibi) || _anim[yuruKlibi] == null) return;
            var set = new HashSet<Transform>();
            foreach (var smr in _model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var b in smr.bones) if (b != null) set.Add(b);
            if (set.Count == 0) return;
            foreach (var b in set)
                if (b.parent == null || !set.Contains(b.parent)) { _kokKemik = b; break; }
            var st = _anim[yuruKlibi];
            float L = Mathf.Max(st.length, 0.1f);
            const int N = 32;
            var kemikler = new List<Transform>(set);
            var onceki = new Vector3[kemikler.Count];
            int oncekiAlt = -1;
            var hizlar = new List<float>();
            Vector3 kok0 = Vector3.zero, kokSon = Vector3.zero;
            _anim.Stop();
            st.enabled = true;
            st.weight = 1f;
            for (int k = 0; k <= N; k++)
            {
                st.time = L * k / N;
                _anim.Sample();
                int alt = -1;
                float altY = float.MaxValue;
                for (int j = 0; j < kemikler.Count; j++)
                {
                    var lp = transform.InverseTransformPoint(kemikler[j].position);
                    if (k > 0 && j == oncekiAlt)
                    {
                        // önceki anda basan ayak hâlâ yere yakınsa (2 cm) onun yatay hızı
                        if (lp.y < onceki[j].y + 0.015f) // ayak hâlâ yerde (kalkmaya başlamadı)
                        {
                            var d = lp - onceki[j];
                            hizlar.Add(new Vector2(d.x, d.z).magnitude / (L / N));
                        }
                    }
                    onceki[j] = lp;
                    if (lp.y < altY) { altY = lp.y; alt = j; }
                }
                oncekiAlt = alt;
                if (_kokKemik != null)
                {
                    var kp = transform.InverseTransformPoint(_kokKemik.position);
                    if (k == 0) kok0 = kp;
                    if (k == N) kokSon = kp;
                }
            }
            st.enabled = false;
            hizlar.Sort();
            float ayakHiz = hizlar.Count > 0 ? hizlar[hizlar.Count / 2] : 0f;
            float kokHiz = new Vector2(kokSon.x - kok0.x, kokSon.z - kok0.z).magnitude / L;
            _dogalHiz = Mathf.Max(ayakHiz, kokHiz);
            _kokKilit = kokHiz > 0.02f;
            // bekleme duruşuna dön, kök kemiğin bekleme yerini sakla
            if (_bekleme != null) { _anim.Play(_bekleme); _anim[_bekleme].time = 0f; _anim.Sample(); }
            if (_kokKemik != null) _kokSabit = transform.InverseTransformPoint(_kokKemik.position);
            Debug.Log($"[ModelGorunum] {name}: '{yuruKlibi}' doğal hız {_dogalHiz:0.00} m/sn (ayak {ayakHiz:0.00}, kök {kokHiz:0.00}), kök kilidi {(_kokKilit ? "açık" : "yok")}");
        }

        /// <summary>
        /// Kodla üretilmiş animasyonların her biri ayakları farklı yükseklikte bırakıyor (ölçüm: Gremlin 9 cm gömülüyor,
        /// Ifrit 16 cm kalkıyordu). Her karede animasyondan sonra en alçak kemiğe bakılır, model taban zemine değecek
        /// kadar yukarı/aşağı kaydırılır. Kemik sayısı az olduğu için telefonda maliyeti yok denecek kadar küçük.
        /// </summary>
        void AyakKilidiHazirla()
        {
            var set = new HashSet<Transform>();
            foreach (var smr in _model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var b in smr.bones) if (b != null) set.Add(b);
            if (set.Count == 0) return;
            var kemikler = new Transform[set.Count];
            set.CopyTo(kemikler);
            float kemikAlt = float.MaxValue;
            foreach (var b in kemikler) kemikAlt = Mathf.Min(kemikAlt, b.position.y);
            float koseAlt = float.MaxValue;
            foreach (var p in DunyaNoktalari()) koseAlt = Mathf.Min(koseAlt, p.y);
            float fark = kemikAlt - koseAlt; // en alçak kemik ile taban (ayak altı) arası, bekleme duruşunda
            // Köşe ya da kemik bulunamadıysa (veya saçma bir fark çıktıysa) kilit kurulmaz
            if (float.IsNaN(fark) || float.IsInfinity(fark) || fark < -0.05f || fark > boyM) return;
            _tabanaKemik = fark;
            _kemikler = kemikler;
        }

        void UstGovdeKemikleriniBul()
        {
            if (_model == null) return;
            foreach (var tr in _model.GetComponentsInChildren<Transform>(true))
            {
                string ad = tr.name;
                if (_solKol == null && (ad == "LeftUpperArm" || ad == "upper_arm_l")) _solKol = tr;
                else if (_sagKol == null && (ad == "RightUpperArm" || ad == "upper_arm_r")) _sagKol = tr;
                else if (_omurga == null && (ad == "Spine" || ad == "Chest")) _omurga = tr;
                else if (_bas == null && ad == "Head") _bas = tr;
            }
        }

        bool _donuk;
        /// <summary>Taş kesilme: hareket olduğu karede durur, kaldırılınca kaldığı yerden sürer.</summary>
        public bool Donuk
        {
            set
            {
                if (_donuk == value) return;
                _donuk = value;
                if (_anim != null) _anim.enabled = !value;
            }
        }

        void LateUpdate()
        {
            if (_donuk) return;
            // İnsansı modellerin GLB Walk/Run kliplerinde kollar A-pose sabit kalıyorsa doğal sallanma ve öne eğilme ekle
            // Yalnız model aktif ve Animation çalıyorken uygula — aksi hâlde *= her karede birikip kemikleri büker!
            if (_model != null && _model.gameObject.activeInHierarchy && _anim != null && _anim.isPlaying
                && (_solKol != null || _sagKol != null || _omurga != null))
            {
                float dt = Time.deltaTime;
                float hizOran = Mathf.Clamp01(_hedefHiz / 0.25f);
                _salinimFaz += dt * (_yuruyor ? (_kosuyor ? 10.5f : 6.8f) : 2.1f);
                float sal = Mathf.Sin(_salinimFaz);
                float kolSallanma = _yuruyor ? (_kosuyor ? 32f : 20f) * hizOran : 3.5f;
                // A-pose'tan doğal aşağı/öne kapanma + bacaklara zıt ritmik kol salınımı
                if (_solKol != null) _solKol.localRotation *= Quaternion.Euler(sal * kolSallanma, 0f, -18f - (_kosuyor ? 8f : 0f));
                if (_sagKol != null) _sagKol.localRotation *= Quaternion.Euler(-sal * kolSallanma, 0f, 18f + (_kosuyor ? 8f : 0f));
                if (_omurga != null) _omurga.localRotation *= Quaternion.Euler(_yuruyor ? (_kosuyor ? 14f : 7f) : 2.5f * sal, sal * (_yuruyor ? 5f : 1.5f), 0f);
                if (_bas != null) _bas.localRotation *= Quaternion.Euler(0f, -sal * (_yuruyor ? 4f : 3f), Mathf.Sin(_salinimFaz * 0.5f) * 5f);
            }
            // Klip kökü kendisi ileri taşıyorsa: kök kemiği yatayda bekleme yerinde tut (yolu sahne sürer)
            if (_kokKemik != null && ((_kokKilit && _yuruyor) || OzelSuruyor))
            {
                var lp = transform.InverseTransformPoint(_kokKemik.position);
                lp.x = _kokSabit.x;
                lp.z = _kokSabit.z;
                _kokKemik.position = transform.TransformPoint(lp);
            }
            if (havadaM > 0f)
            {
                // Havada duran yaratık: yavaş ve küçük süzülme (iskeletsizse kendi ekseninde de döner)
                var hp = _model.localPosition;
                hp.y = _tabanY + 0.012f * Mathf.Sin(Time.time * 1.6f) + 0.006f * Mathf.Sin(Time.time * 2.7f + 1f);
                _model.localPosition = hp;
                if (_anim == null) _model.Rotate(0f, 25f * Time.deltaTime, 0f, Space.Self);
                return;
            }
            if (_kemikler == null) return;
            float simdiki = _model.localPosition.y - _tabanY;
            float kemikAlt = float.MaxValue;
            foreach (var b in _kemikler) kemikAlt = Mathf.Min(kemikAlt, b.position.y);
            float duzeltmesiz = kemikAlt - simdiki;
            float yeni = transform.position.y + _tabanaKemik - duzeltmesiz;
            if (float.IsNaN(yeni) || Mathf.Abs(yeni) > boyM) return; // anlamsız düzeltme: bu karede dokunma
            var p = _model.localPosition;
            p.y = _tabanY + yeni;
            _model.localPosition = p;
        }

        /// <summary>Ölçüm: o anki duruşta en alt noktanın zeminden yüksekliği (cm) ve yere basan bölgenin köke yatay uzaklığı (cm).</summary>
        public string AnimasyonDurumu
        {
            get
            {
                if (_anim == null) return "animasyon yok";
                string oynayan = "-";
                float agir = 0f;
                foreach (AnimationState st in _anim)
                    if (st.enabled && st.weight > agir) { agir = st.weight; oynayan = st.name + (st.speed != 1f ? $" x{st.speed:0.00}" : ""); }
                return $"oynayan {oynayan}, hedef hız {_hedefHiz:0.00} m/sn";
            }
        }

        public Vector2 TabanOlcCm()
        {
            if (_model == null) return Vector2.zero;
            var noktalar = DunyaNoktalari();
            if (noktalar.Count == 0) return Vector2.zero;
            float alt = float.MaxValue;
            foreach (var p in noktalar) alt = Mathf.Min(alt, p.y);
            Vector3 ayak = Vector3.zero;
            int n = 0;
            foreach (var p in noktalar) if (p.y <= alt + 0.015f) { ayak += p; n++; }
            ayak /= Mathf.Max(n, 1);
            var k = transform.position;
            return new Vector2((alt - k.y - havadaM) * 100f, new Vector2(ayak.x - k.x, ayak.z - k.z).magnitude * 100f);
        }

        static float Ortanca(List<float> l)
        {
            l.Sort();
            return l[l.Count / 2];
        }

        List<Vector3> DunyaNoktalari()
        {
            var liste = new List<Vector3>(4096);
            var gecici = new Mesh();
            foreach (var r in _model.GetComponentsInChildren<Renderer>(true))
            {
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    // BakeMesh: o anki animasyon duruşu, konum ve dönüş uygulanmamış, ölçek uygulanmış
                    smr.BakeMesh(gecici, true);
                    var t = smr.transform;
                    foreach (var v in gecici.vertices) liste.Add(t.position + t.rotation * v);
                }
                else if (r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    var t = r.transform;
                    foreach (var v in mf.sharedMesh.vertices) liste.Add(t.TransformPoint(v));
                }
            }
            Destroy(gecici);
            return liste;
        }

        void MalzemeleriCevir()
        {
            var sh = HayaletShader != null ? HayaletShader : Shader.Find("ARaki/HayaletCozulme");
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
                    m.SetFloat("_GovdeAlfa", saydamlik);
                    yeni[i] = m;
                }
                r.sharedMaterials = yeni;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
            }
        }

        void GolgeEkle()
        {
            var sh = GolgeShader != null ? GolgeShader : Shader.Find("ARaki/TemasGolgesi");
            if (sh == null || havadaM > 0.3f) return;
            var g = Ilkel.Yap(PrimitiveType.Quad, "TemasGolgesi");
            g.transform.SetParent(transform, false);
            g.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            g.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            float cap = boyM * 0.92f;
            g.transform.localScale = new Vector3(cap, cap, 1f);
            g.GetComponent<Renderer>().sharedMaterial = new Material(sh);
        }

        void AnimasyonHazirla()
        {
            _anim = _model != null ? _model.GetComponentInChildren<Animation>(true) : GetComponentInChildren<Animation>(true);
            if (_anim == null) return;
            foreach (AnimationState s in _anim)
            {
                s.wrapMode = WrapMode.Loop;
                // Yerinde duran yaratıkta yer değiştiren hareketler zeminde kayma gibi görünür: arada çalınmaz
                bool yerDegistirir = false;
                foreach (var y in YerDegistirenler)
                    if (s.name.IndexOf(y, System.StringComparison.OrdinalIgnoreCase) >= 0) { yerDegistirir = true; break; }
                bool disari = System.Array.IndexOf(Disari, s.name) >= 0;
                if (!disari && (!yerDegistirir || System.Array.IndexOf(BeklemeAdlari, s.name) >= 0)) _klipler.Add(s.name);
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
            // Yaratık yerinde sabit durur, kameraya dönmez (sürekli dönmek zeminde kayma gibi görünüyordu).
            // Yönü konulduğu anda verilir (KayitSahnesiDuzeni.Olustur).
            if (_donuk) return;
            var kam = Camera.main;

            if (_anim != null && _ozelKlip != null && _anim.gameObject.activeInHierarchy)
            {
                if (Time.time < _ozelBitis) { }
                else if (_direniyor) { _anim["Struggle"].time = 0f; _ozelBitis = Time.time + 1.1f; }
                else
                {
                    if (_anim[_ozelKlip] != null) _anim[_ozelKlip].speed = 1f;
                    _ozelKlip = null;
                    _aktifKlip = null;
                    _yuruyor = true;   // bir sonraki karede yürüme ya da bekleme taze seçilsin
                }
            }
            else if (_anim != null && _anim.gameObject.activeInHierarchy)
            {
                string seciliYuru = _kosuyor && _anim["Run"] != null ? "Run" : yuruKlibi;
                bool yuru = !string.IsNullOrEmpty(seciliYuru) && _anim[seciliYuru] != null && _hedefHiz > 0.02f;
                if (yuru)
                {
                    var st = _anim[seciliYuru];
                    if (!_yuruyor || _aktifKlip != seciliYuru || !_anim.IsPlaying(seciliYuru))
                    {
                        _anim.CrossFade(seciliYuru, 0.16f);
                        _aktifKlip = seciliYuru;
                    }
                    // ayak kaymasın: klip hızı = yol hızı / klibin doğal hızı (yerinde klipte doğal hız 0 ise 1.15x canlı adım)
                    st.speed = _dogalHiz > 0.01f ? Mathf.Clamp(_hedefHiz / _dogalHiz, 0.35f, 3f) : (_kosuyor ? 1.35f : 1.10f);
                    _yuruyor = true;
                }
                else
                {
                    if (_yuruyor || (!_anim.isPlaying && _bekleme != null))
                    {
                        if (_bekleme != null) { _anim.CrossFade(_bekleme, 0.22f); _aktifKlip = _bekleme; }
                        _durmaBas = Time.time;
                        _sonrakiHareket = Time.time + Random.Range(0.8f, 1.6f);
                    }
                    _yuruyor = false;
                    if (_klipler.Count > 1 && Time.time > _sonrakiHareket)
                    {
                        string ad = _klipler[Random.Range(0, _klipler.Count)];
                        if (ad != _bekleme && !_anim.IsPlaying(ad))
                        {
                            _anim.CrossFade(ad, 0.25f);
                            _anim.CrossFadeQueued(_bekleme, 0.3f, QueueMode.CompleteOthers);
                            _aktifKlip = ad;
                        }
                        _sonrakiHareket = Time.time + Random.Range(4f, 7f);
                    }
                }
            }
            else if (_anim != null)
            {
                // Model örtülüyken pasifse, açıldığı karede yürüme/koşma/bekleme animasyonu taze başlasın
                _yuruyor = false;
                _aktifKlip = null;
                _ozelKlip = null;
                _direniyor = false;
            }

            if (_kaynak != null && kam != null)
            {
                Vector3 v = kam.WorldToViewportPoint(transform.position + Vector3.up * boyM * 0.5f);
                var obje = GetComponent<DerinlikliARObjesi>();
                bool gorusde = v.z > 0.1f && v.z < 2.2f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f
                               && (obje == null || obje.MevcutGorunurluk > 0.5f);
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
