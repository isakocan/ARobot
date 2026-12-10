// Kamera görüntüsü ile AR nesnelerinin aynı ışıkta ve aynı "kamera dokusunda" görünmesi için ortak kod.
// ARaki/FenerKaranlik (kamera görüntüsü) ve ARaki/HayaletCozulme (yaratık, eşya, robot) ikisi de bunu kullanır:
// fener konisi, karanlık, vinyet ve sis iki tarafta da aynı formülle hesaplanır, nesne arka plandan ayrı ışık almaz.
// Kamera uyumu değerleri her karede KameraUyumu.cs tarafından o anki kamera görüntüsünden ölçülüp gönderilir.
#ifndef ARAKI_ORTAM_INCLUDED
#define ARAKI_ORTAM_INCLUDED

float _ARakiFenerAcik;
float4 _ARakiSisAralik;
// Kamera uyumu (KameraUyumu.cs): x pozlama, y doygunluk, z kumlanma, w doku bulanıklığı (mip kayması)
float4 _ARakiKamUyum;
// Kamera beyaz dengesi (rgb, ortalama 1)
float4 _ARakiKamTon;
float _ARakiKareNo;

// Fener sabitleri: arka plan ile nesne aynı değerleri kullanmalı
#define FENER_MERKEZ float2(0.50, 0.44)
#define FENER_YARICAP float2(0.42, 0.46)
#define FENER_RENK float3(1.06, 0.98, 0.88)
#define ORTAM_RENK float3(0.86, 0.96, 1.08)
#define SIS_RENK float3(0.05, 0.06, 0.08)
#define FENER_GUCU 0.96
#define SIS_GUCU 0.80

// Ekrandaki konum (0-1) ve kameraya uzaklık (m) -> ışık çarpanı (rgb). Karanlık ortam + fener hüzmesi + vinyet.
float3 ARakiFenerIsik(float2 suv, float z)
{
    float2 d = (suv - FENER_MERKEZ) / FENER_YARICAP;
    float r = length(d);
    float koni = 1.0 - smoothstep(0.18, 1.05, r);
    float vinyet = 1.0 - 0.55 * smoothstep(0.50, 1.30, r);
    float mesafeIsik = pow(saturate((2.45 - z) / 1.95), 1.35);
    // Fenerin aydınlatmadığı yer: önceki 0,14-0,28 yerine 0,06-0,13 (daha karanlık)
    float3 ortam = (0.06 + 0.07 * saturate((1.70 - z) / 1.40)) * ORTAM_RENK;
    float3 huzme = (FENER_GUCU * _ARakiFenerAcik * koni * (0.24 + 0.76 * mesafeIsik)) * FENER_RENK;
    return min(ortam + huzme, 1.18) * vinyet;
}

float ARakiSis(float z)
{
    float sisBas = (_ARakiSisAralik.x > 0.01) ? _ARakiSisAralik.x : 1.45;
    float sisBit = (_ARakiSisAralik.y > sisBas) ? _ARakiSisAralik.y : 2.55;
    return smoothstep(sisBas, sisBit, z) * SIS_GUCU;
}

// Nesnenin "temiz" rengini kameranın o anki görüntüsüne uydurur: pozlama, doygunluk, beyaz dengesi.
float3 ARakiKameraRengi(float3 c)
{
    float poz = (_ARakiKamUyum.x > 0.01) ? _ARakiKamUyum.x : 1.0;
    float doy = (_ARakiKamUyum.y > 0.01) ? _ARakiKamUyum.y : 1.0;
    float3 ton = (_ARakiKamTon.r + _ARakiKamTon.g + _ARakiKamTon.b > 0.1) ? _ARakiKamTon.rgb : float3(1, 1, 1);
    c *= poz;
    float l = dot(c, float3(0.299, 0.587, 0.114));
    c = lerp(l.xxx, c, doy);
    return c * ton;
}

// Kamera sensörü kumlanması: ekran pikseline ve kareye göre değişen, kameranınki kadar güçlü gürültü
float ARakiKum(float2 pikselKonum)
{
    float2 p = floor(pikselKonum) + frac(_ARakiKareNo * 0.6180339) * 97.0;
    float h = frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453);
    return (h - 0.5) * 2.0 * _ARakiKamUyum.z;
}

#endif
