using UnityEngine;

namespace ARaki.AR
{
    /// <summary>
    /// Son karede bir nesnenin önü açık mı kapalı mı. İki bağımsız kanıt kullanılır:
    /// 1) Zemin sınırı (ZeminSiniri): duvar dibi nesnenin yerinden önce geliyorsa nesne kapalıdır, zemin nesnenin
    ///    ayağına kadar kesintisiz görünüyorsa açıktır. Yakında en güvenilir kanıt budur.
    /// 2) Derinlik modeli: sınır görülmeyen sütunlarda 9 noktanın çoğunluğu.
    /// </summary>
    public sealed class CanliGorus
    {
        public float KapaliOran = 0.70f, AcikOran = 0.88f;
        float[] _derinlik, _sinir;
        bool[] _dik;
        int _w, _h;
        float _enBoy = 1f, _fov = 95f;
        Vector3 _konum;
        Quaternion _ters = Quaternion.identity;
        bool _sinirVar;

        /// <summary>Diziler kopyalanmaz, bir sonraki kareye kadar geçerli kalmalıdır.</summary>
        public void Kare(float[] derinlik, int w, int h, float[] sinir, bool[] dik, Vector3 konum, Quaternion donus, float enBoy, float yatayFov)
        {
            _derinlik = derinlik; _w = w; _h = h; _sinir = sinir; _dik = dik; _konum = konum; _ters = new Quaternion(-donus.x, -donus.y, -donus.z, donus.w);
            _enBoy = enBoy; _fov = yatayFov; _sinirVar = sinir != null && dik != null;
        }

        /// <summary>1 önü kapalı, -1 önü açık, 0 belirsiz ya da görüş dışında.</summary>
        public int Oy(Vector3 taban, float yariEn = 0.06f)
        {
            if (_derinlik == null) return 0;
            float t = Mathf.Tan(_fov * 0.5f * Mathf.Deg2Rad), fx = _w * 0.5f / t, fy = _h * 0.5f * _enBoy / t;
            int sinir = _sinirVar ? SinirOyu(taban, yariEn, fx) : 0;
            if (sinir != 0) return sinir;
            int kapali = 0, acik = 0;
            for (int h = 0; h < 3; h++)
            {
                Vector3 l = _ters * (new Vector3(taban.x, h == 0 ? 0.06f : h == 1 ? 0.12f : 0.20f, taban.z) - _konum);
                if (l.z < 0.30f) continue;
                int v = (int)(_h * 0.5f - l.y / l.z * fy);
                if (v < 2 || v > _h - 3) continue;
                for (int y = -1; y <= 1; y++)
                {
                    int u = (int)(_w * 0.5f + (l.x + y * 0.05f) / l.z * fx);
                    if (u < 2 || u > _w - 3) continue;
                    float d = _derinlik[v * _w + u];
                    if (d < l.z * KapaliOran) kapali++;
                    else if (d > l.z * AcikOran) acik++;
                }
            }
            return kapali >= 6 ? 1 : acik >= 6 ? -1 : 0;
        }

        int SinirOyu(Vector3 taban, float yariEn, float fx)
        {
            Vector3 l = _ters * (new Vector3(taban.x, 0f, taban.z) - _konum);
            if (l.z < 0.35f) return 0;
            int kapali = 0, acik = 0;
            for (int k = -1; k <= 1; k++)
            {
                int u = (int)(_w * 0.5f + (l.x + k * yariEn) / l.z * fx);
                if (u < 2 || u > _w - 3) continue;
                float s = _sinir[u];
                if (_dik[u] && s < l.z - Mathf.Max(0.09f, 0.08f * l.z)) kapali++;
                else if (!float.IsInfinity(s) && s > l.z + 0.05f) acik++;
            }
            return kapali >= 2 ? 1 : acik >= 2 ? -1 : 0;
        }
    }
}
