using UnityEngine;

namespace HizliOyun
{
    /// <summary>Oyunun sürdüğü şey: gerçek robot ya da sanal robot.</summary>
    public interface ISurusKaynagi
    {
        bool Hazir { get; }            // görüntü ve bağlantı var
        string Durum { get; }          // ekip için tek cümle
        bool KonumVar { get; }
        float KonumYasi { get; }
        Vector2 Konum { get; }         // x, z
        float YawDerece { get; }
        float Hiz { get; }
        bool OnKapali { get; }         // derinlik freni
        int PozNo { get; }             // her yeni pozda artar
        void Teker(float solMs, float sagMs);
        void Guncelle(float dt);
        void Durdur();
    }
}
