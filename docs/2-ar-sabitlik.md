# Parça 2 — AR'nin görüntüde sabit durması

Son güncelleme: 3 Aralık 2026. **Sıra henüz bu parçaya gelmedi.** 1. parça bitince ele alınacak.

Etiketler: **karar** · **çalışıyor** · **öneri** (araştırmadan geldi, karar değil) · **açık** · **bırakıldı**

## Amaç

Sanal nesne, robot dururken de hareket ederken de robotun videosunda olması gereken yerde durmalı. Telefonun kamerası kullanılmıyor. Ekranda robotun görüntüsü var ve nesneler o görüntüye çiziliyor.

## Alt adımlar

### 2.1 Unity kamerasını ön merceğe eşlemek
- **Bırakıldı:** eşdikdörtgen + skybox çizimi (iki mercek arası paralaks).
- **Öneri (Gemini):** AR kamerası ön merceğin optik merkezine sabitlenir, OpenCV → Unity eksen dönüşümü.
- **Açık:** ekranda nasıl bir görüntü gösterilecek (düzeltilmiş ön görüş, görüş açısı).

### 2.2 Görüntü ile pozu aynı kareye eşlemek
- **Çalışıyor:** Jetson karelere numara ekliyor.
- **Yazıldı, telefonda denenmedi:** AR kare-konum eşleme (Ara Rapor 2 dönemindeki kayıt).
- **Öneri (Gemini):** Android'de MediaCodec zaman damgasıyla kare numarasını taşımak, Unity'de 3-4 yuvalı halka tampon, AR dünyasını yalnız yeni kare geldiğinde çizmek.

### 2.3 Gecikme ve Wi-Fi'a uyum
- **Ölçülmedi:** uçtan uca görüntü gecikmesi, Wi-Fi menzili.
- **Çalışıyor:** komut gidip gelme 3 ms. H.264 ~3,5-4 Mbit/sn. Kopunca yeniden bağlanma, görüntü bekçisi.
- **Açık:** kare düşerse ya da poz geç gelirse ne yapılacak.

### 2.4 Hareket hâlinde sabitlik
- **Öneri (Gemini):** SE(2) EKF, durgunken titremeyi sıfırlama, ani düzeltmeleri birkaç yüz ms'de eritme, dönüş hızını ≤ 75-90 °/sn sınırlama (rolling shutter).
- **Açık:** ekranda kabul edilen kayma toleransı. **1. parçanın bitti ölçütü buna bağlı.**

### 2.5 Örtme (nesnenin eşya arkasında kalması)
- **Çalışıyor:** DAv2 derinliği (1 m'de ortanca hata 3,5 cm).
- **Yok:** Unity tarafı.
- **Öneri (Gemini):** derinliği metrik ölçeğe oturtmak, kenar koruyan büyütme, yumuşak geçiş.

### 2.6 Kayıttan oynatma test tezgâhı
- **Yok.** `datasets-v1` kayıtlarını Unity'de canlıymış gibi oynatmak, robot sürmeden test etmek için.

## Ayrıntı kaynağı
- `arsiv/ar-world-locked-mimari.md`: Gemini, 1-2 Ara (kare eşleme, kalibrasyon, filtre, örtme). Hepsi öneri.
