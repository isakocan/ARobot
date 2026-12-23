using System.Collections.Generic;
using UnityEngine;

namespace ARaki.Stillhouse
{
    /// <summary>
    /// Robotun bu turda gerçekten geçtiği yerlerin ağı. Geçilen yer kesinlikle açık zemindir: yaratık oralara yakın
    /// belirmeyi yeğler, kuleler arası ışıklı iz ile Kapı'ya dönüş yolu da buradan çıkar. Nokta yalnız işaret ve
    /// kameradan gelen konumla eklenir, motor komutundan tahmin yapılmaz.
    /// </summary>
    public sealed class GecilenYol
    {
        const float Aralik = 0.14f, Bag = 0.24f, Sicrama = 0.55f;
        const int EnCok = 700;
        readonly List<Vector2> _p = new List<Vector2>(256);
        readonly List<List<int>> _komsu = new List<List<int>>(256);
        int _son = -1;

        public IReadOnlyList<Vector2> Noktalar => _p;

        public void Sifirla()
        {
            _p.Clear();
            _komsu.Clear();
            _son = -1;
        }

        public void Ekle(Vector2 yer)
        {
            if (_son >= 0 && (yer - _p[_son]).sqrMagnitude < Aralik * Aralik) return;
            int i = EnYakin(yer, 0.10f);
            if (i < 0)
            {
                if (_p.Count >= EnCok) return;
                _p.Add(yer);
                _komsu.Add(new List<int>(4));
                i = _p.Count - 1;
                for (int j = 0; j < i; j++)
                    if ((_p[j] - yer).sqrMagnitude < Bag * Bag) Bagla(i, j);
            }
            // Konum sıçradıysa (işaret düzeltmesi) iki nokta arasında yol sayılmaz
            if (_son >= 0 && _son != i && (_p[_son] - _p[i]).sqrMagnitude < Sicrama * Sicrama) Bagla(_son, i);
            _son = i;
        }

        void Bagla(int a, int b)
        {
            if (_komsu[a].Contains(b)) return;
            _komsu[a].Add(b);
            _komsu[b].Add(a);
        }

        int EnYakin(Vector2 c, float menzil)
        {
            int en = -1;
            float k = menzil * menzil;
            for (int i = 0; i < _p.Count; i++)
            {
                float d = (_p[i] - c).sqrMagnitude;
                if (d < k) { k = d; en = i; }
            }
            return en;
        }

        /// <summary>Verilen yerin, robotun geçtiği en yakın noktaya uzaklığı (hiç geçilmediyse 9).</summary>
        public float Uzaklik(Vector2 c)
        {
            float k = 81f;
            for (int i = 0; i < _p.Count; i++) k = Mathf.Min(k, (_p[i] - c).sqrMagnitude);
            return Mathf.Sqrt(k);
        }

        float[] _mesafe;
        int[] _once;
        bool[] _bitti;

        /// <summary>İki yer arasında robotun daha önce geçtiği en kısa yol. Yol bilinmiyorsa false.</summary>
        public bool YolBul(Vector2 bas, Vector2 son, List<Vector2> cikis, float enUzak = 0.9f)
        {
            cikis.Clear();
            int a = EnYakin(bas, enUzak), b = EnYakin(son, enUzak), n = _p.Count;
            if (a < 0 || b < 0) return false;
            if (_mesafe == null || _mesafe.Length < n) { _mesafe = new float[EnCok]; _once = new int[EnCok]; _bitti = new bool[EnCok]; }
            for (int i = 0; i < n; i++) { _mesafe[i] = float.MaxValue; _once[i] = -1; _bitti[i] = false; }
            _mesafe[a] = 0f;
            for (int adim = 0; adim < n; adim++)
            {
                int u = -1;
                float en = float.MaxValue;
                for (int i = 0; i < n; i++) if (!_bitti[i] && _mesafe[i] < en) { en = _mesafe[i]; u = i; }
                if (u < 0 || u == b) break;
                _bitti[u] = true;
                foreach (int v in _komsu[u])
                {
                    float d = en + Vector2.Distance(_p[u], _p[v]);
                    if (d < _mesafe[v]) { _mesafe[v] = d; _once[v] = u; }
                }
            }
            if (_mesafe[b] == float.MaxValue) return false;
            for (int i = b; i >= 0; i = _once[i]) cikis.Add(_p[i]);
            cikis.Reverse();
            // Zikzakı yumuşat: uçlar yerinde kalır, aradakiler komşularının ortalamasına yaklaşır
            for (int tur = 0; tur < 2; tur++)
                for (int i = 1; i < cikis.Count - 1; i++) cikis[i] = cikis[i] * 0.5f + (cikis[i - 1] + cikis[i + 1]) * 0.25f;
            return true;
        }
    }
}
