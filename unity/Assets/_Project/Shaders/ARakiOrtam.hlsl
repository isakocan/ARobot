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

// Far ayarı (DerinlikGorunurlukSistemi.FarAyarla): x hüzme genişliği, y parlaklık, z menzil (1 = standart far).
// Marketteki güçlü far bu üç değeri büyütür, titreme de parlaklığa yansır.
float4 _ARakiFarAyar;

// Far robota sabittir, bakışla dönmez. Bakış kamerasının eksenleri, robotun düz ileri bakan kamerasına göre (FarYonu.cs).
// x.w ve y.w: ekranın yatay ve dikey yarı açıklığı (tan). 0 ise bakış düz sayılır.
float4 _ARakiFarX, _ARakiFarY, _ARakiFarZ;

// Ekrandaki noktanın, robot düz ileri bakarken ekranda düşeceği yer. Işın robotun arkasına gidiyorsa hüzmeden çok uzak.
float2 ARakiFarEkrani(float2 suv)
{
    if (_ARakiFarY.w < 0.01) return suv;
    float2 yari = float2(_ARakiFarX.w, _ARakiFarY.w);
    float2 k = (suv * 2.0 - 1.0) * yari;
    float3 p = _ARakiFarX.xyz * k.x + _ARakiFarY.xyz * k.y + _ARakiFarZ.xyz;
    return p.z > 0.05 ? p.xy / p.z / yari * 0.5 + 0.5 : float2(9.0, 9.0);
}

// Far merkezi: arka plan ile nesne aynı değeri kullanmalı
#define FENER_MERKEZ float2(0.50, 0.40)
#define ORTAM_RENK float3(0.80, 0.95, 1.15)
// Proje doğrusal renk uzayında: 0,05 ekranda %25 gri görünüyordu (uzak bölgelerde gri perde). Bu değer ekranda ~%6.
#define SIS_RENK float3(0.004, 0.0045, 0.006)
#define SIS_GUCU 0.45

// Farın aydınlattığı yer (0-1). Ortası 1'dir: orada kamera görüntüsü olduğu gibi görünür, üstüne parlaklık ya da renk
// eklenmez (karar, kullanıcı 16 Ara). Kenara doğru yumuşakça söner, uzakta gücü azalır.
float ARakiFenerMaske(float2 suv, float z)
{
    float3 far = (_ARakiFarAyar.x > 0.01) ? _ARakiFarAyar.xyz : float3(1.0, 1.0, 1.0);
    float2 d = (ARakiFarEkrani(suv) - FENER_MERKEZ) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.08) / far.x;
    float r = length(d);
    float a = saturate((r - 0.32) / 0.68);
    float govde = pow(max(1.0 - a * a * (3.0 - 2.0 * a), 0.0), 2.6);   // göze eşit adımlarla söner, keskin daire kenarı kalmaz
    float sacilim = 0.10 * exp(-r * r / 0.40);
    float mesafe = saturate(1.10 / (1.0 + pow(max(z, 0.05) / (2.7 * far.z), 3.0)));
    return saturate(max(govde, sacilim) * mesafe * min(far.y, 1.0));
}

// Evin gecesi (EvGecesi.cs): x şimşek, y geçen arabanın far gücü, z ekrandaki yatay yeri, w yarı genişliği.
// Yalnız karanlığı kaldırır: sonuç hiçbir yerde kameranın kendi görüntüsünü geçmez.
float4 _ARakiEvIsigi;
float ARakiEvIsigi(float2 suv)
{
    float ufuk = (_ARakiUfuk > 0.01) ? _ARakiUfuk : 0.55;
    // Far pencereden duvara vurur: hafif eğik, yumuşak kenarlı, ortasında pencere kayıtlarının gölgesi
    float d = (suv.x - _ARakiEvIsigi.z) / max(_ARakiEvIsigi.w, 0.02) + (suv.y - ufuk) * 0.8;
    float en = (1.0 - smoothstep(0.65, 1.0, abs(d))) * (1.0 - 0.70 * exp(-d * d * 90.0));
    float boy = smoothstep(ufuk - 0.05, ufuk + 0.06, suv.y) * (1.0 - smoothstep(ufuk + 0.34, ufuk + 0.50, suv.y));
    float kayit = (suv.y - ufuk - 0.22) * 22.0;
    boy *= 1.0 - 0.70 * exp(-kayit * kayit);
    return saturate(_ARakiEvIsigi.x + _ARakiEvIsigi.y * en * boy);
}

// Ekrandaki konum (0-1) ve kameraya uzaklık (m) -> ışık çarpanı (rgb). Hiçbir yerde 1'i geçmez.
// Oda farsız oynanamayacak kadar karanlık. Robotun gerçek LED'i görüntünün tamamını aydınlattığı için far açıkken
// dairenin dışı iyice kısılır.
float3 ARakiFenerIsik(float2 suv, float z)
{
    float poz = (_ARakiKamUyum.x > 0.01) ? _ARakiKamUyum.x : 0.85;
    float gunduz = saturate((poz - 0.50) / 0.70);
    float3 ortam = (lerp(0.050, 0.028, gunduz) * (1.0 - 0.62 * _ARakiFenerAcik) * (0.45 + 0.55 * saturate((1.90 - z) / 1.50))) * ORTAM_RENK;
    float3 isik = lerp(ortam, float3(1.0, 1.0, 1.0), ARakiFenerMaske(suv, z) * _ARakiFenerAcik);
    float3 ev = (_ARakiEvIsigi.x > 0.01) ? float3(0.86, 0.93, 1.00) : float3(1.00, 0.93, 0.80);   // şimşek soğuk, araba sıcak
    return lerp(isik, max(isik, ev), ARakiEvIsigi(suv));
}

float ARakiSis(float z)
{
    float sisBas = (_ARakiSisAralik.x > 0.01) ? _ARakiSisAralik.x : 1.45;
    float sisBit = (_ARakiSisAralik.y > sisBas) ? _ARakiSisAralik.y : 2.90;
    // Güçlü far sisi de deler
    float itme = (_ARakiFarAyar.z > 0.01) ? lerp(1.0, _ARakiFarAyar.z, _ARakiFenerAcik) : 1.0;
    // Şimşek sisin arkasını da bir an gösterir
    return smoothstep(sisBas * itme, sisBit * itme, z) * SIS_GUCU * (1.0 - 0.85 * saturate(_ARakiEvIsigi.x + 0.3 * _ARakiEvIsigi.y));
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

// Kamera görüntüsünün son rengi: far dairesinin içinde kameranın kendi görüntüsü, dışında karanlık ve sis.
float3 ARakiKameraIsigi(float3 col, float2 suv, float z)
{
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
