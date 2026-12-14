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
// Ufuk çizgisinin ekrandaki yüksekliği (0 alt, 1 üst). KayitOynatici kamera eğimi ve görüş açısından hesaplar.
float _ARakiUfuk;

// Fener sabitleri: arka plan ile nesne aynı değerleri kullanmalı
// Hüzme geniş ve kenarı belli olmayan tek bir ışık gibi düşer: gerçek LED farın lekesiyle yarışmaz
#define FENER_MERKEZ float2(0.50, 0.42)
#define FENER_YARICAP float2(0.46, 0.50)
#define FENER_RENK float3(1.06, 0.98, 0.88)
#define ORTAM_RENK float3(0.86, 0.96, 1.08)
// Proje doğrusal renk uzayında: 0,05 ekranda %25 gri görünüyordu (uzak bölgelerde gri perde). Bu değer ekranda ~%6.
#define SIS_RENK float3(0.004, 0.0045, 0.006)
// 14 Ara turu: gerçek LED far zaten aydınlatıyor, yapay hüzme sadece yumuşak kontrast desteği verir
#define FENER_GUCU 0.34
#define SIS_GUCU 0.80

// Ekrandaki konum (0-1) ve kameraya uzaklık (m) -> ışık çarpanı (rgb).
// Ortam parlaklığına (_ARakiKamUyum.x) göre dinamik ayarlanır: gündüz karartır, karanlıkta gerçek farı boğmaz.
float3 ARakiFenerIsik(float2 suv, float z)
{
    float poz = (_ARakiKamUyum.x > 0.01) ? _ARakiKamUyum.x : 0.85;
    float gunduz = saturate((poz - 0.50) / 0.70);

    float2 d = (suv - FENER_MERKEZ) / FENER_YARICAP;
    float r = length(d);
    float koni = exp(-1.25 * r * r);
    float vinyet = 1.0 - lerp(0.38, 0.56, gunduz) * smoothstep(0.62, 1.50, r);
    float mesafeIsik = pow(saturate((2.65 - z) / 2.15), 1.20);
    // Karanlık odada gerçek LED far ışığı yeterli; yalnız aydınlık/gündüz odada ortamı karartıp yumuşak far konisi verir
    float ortamTaban = lerp(0.24, 0.07, gunduz);
    float fenerGuc = lerp(0.10, 0.28, gunduz);
    float3 ortam = (ortamTaban + 0.06 * saturate((1.80 - z) / 1.50)) * ORTAM_RENK;
    float3 huzme = (fenerGuc * _ARakiFenerAcik * koni * (0.48 + 0.52 * mesafeIsik)) * FENER_RENK;
    return min(ortam + huzme, lerp(0.88, 0.54, gunduz)) * vinyet;
}

float ARakiSis(float z)
{
    float sisBas = (_ARakiSisAralik.x > 0.01) ? _ARakiSisAralik.x : 1.45;
    float sisBit = (_ARakiSisAralik.y > sisBas) ? _ARakiSisAralik.y : 2.55;
    return smoothstep(sisBas, sisBit, z) * SIS_GUCU;
}

// Arka plan ışığı için güvenilir uzaklık. Derinlik modeli yalnız ~2 m'ye kadar zeminde doğru (docs/2-ar-sabitlik.md),
// ufkun üstünde (duvar, tavan, uzak eşya) yanılıyor ve kareden kareye oynuyor: orada ışık "yakın" sanılıp gri lekeler
// çıkıyordu. Ufkun üstünde uzaklık yumuşakça "uzak" yönüne çekilir (yalnız uzaklaştırır, yakınlaştırmaz).
float ARakiArkaPlanZ(float2 suv, float z)
{
    float ufuk = (_ARakiUfuk > 0.01) ? _ARakiUfuk : 0.55;
    // Zemin için analitik düz-zemin mesafesiyle yumuşakça harmanla: yukarı-aşağı bakışta düz ufuk çizgisi oluşmaz
    float zZemin = clamp(0.28 / max(ufuk - suv.y, 0.14), 0.35, 2.8);
    float zKarisim = lerp(zZemin, z, 0.50);
    float w = smoothstep(ufuk - 0.35, ufuk + 0.35, suv.y);
    return lerp(zKarisim, max(zKarisim, 2.05), w * 0.65);
}

// Kamera görüntüsünün son rengi. Gerçek LED far yanınca görüntüde parlak, patlamış bir leke oluşuyor: parlak uç
// yumuşakça sıkıştırılır, böylece ekranda iki ayrı far değil, gerçek farın verdiği tek ışık görünür.
float3 ARakiKameraIsigi(float3 col, float2 suv, float z)
{
    float l = dot(col, float3(0.299, 0.587, 0.114));
    const float diz = 0.38;
    float lk = l > diz ? diz + (1.0 - diz) * 0.52 * (1.0 - exp(-(l - diz) / ((1.0 - diz) * 0.52))) : l;
    col *= lerp(1.0, lk / max(l, 1e-3), _ARakiFenerAcik);
    col *= ARakiFenerIsik(suv, z);
    return lerp(col, SIS_RENK, ARakiSis(z));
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
