# 5. Robot başında denenecekler

Bunlar kullanıcı olmadan yapılamaz. Kendin başlatma. Robotu hareket ettiren her başlatma için o anki açık onay gerekir, kullanıcı "hazırım" yazmadan deneme başlamaz. Pil 15,0 V altına inmeden durulur.

## Önce: işaretin gerçek boyu (cetvelle, 1 dakika)

Evdeki işaretlerden birinin **siyah karesinin bir kenarını** cetvelle ölç.

- **18,0 cm ise** bir şey yapma.
- **Değilse** yazıcı sayfaya sığdırmak için küçültmüştür. Oyun bugün kendi içinde tutarlı çalışır, ama yeni levhalar tam ölçüde basılınca ölçek değişir. O zaman kamera yüksekliği `0,189 × (ölçülen cm / 18)` olur. Birlikte değişen yerler: `native/araki_konum/araki_konum.cpp` `H_KAM` (iki platform için yeniden derlenir), `AR/DerinlikGorunurlukSistemi.cs`, `AR/MidasDerinlik.cs`, `OyunKaynagi.cs` (0.189 geçen satırlar), `tools/konum_olcum/{altin,altin_puan,titreme}.py`, `tools/isaret_uret/okunurluk.py`.
- Eski ve yeni boydaki işaretler aynı turda **karıştırılmaz**.

Kullanıcının daha önce ölçtüğü mercek yüksekliği ~17 cm idi, işaret ölçeğinde 18,9 çıkıyor. Siyah kare ~16-17 cm çıkarsa ikisi birbirini doğrular.

## Yeni işaretleri basmak

`docs/isaretler/levhalar.pdf` (8 sayfa, düz levhalar) ve `ayakli_kule.pdf` (13 sayfa, iki yüzlü ayaklar ve kurma yönergesi). Yazdırırken **ölçek %100 / gerçek boyut**, "sığdır" kapalı. Siyah karenin kenarı 18,0 cm çıkmalı. Ayaklar 200 gr ve üstü kâğıtla durur. Önce bir ayak basılıp denenir.

## Robotla tur (sırayla)

1. **Hareketsiz:** Robot açık, 2,4 GHz ağda. Görüntü geliyor mu, işaretler kilitleniyor mu, far tuşu gerçek LED'i yakıyor mu, fotoğrafta LED patlıyor mu. Yeni buzzer sesleri Arduino'da mı (kule bağlanınca ve yakalanınca kısa ezgi).
2. **Kayma sınavı:** Önündeki açık zemine mum koy, 1 m geri gel, sonra üstüne doğru sür. Mum yerdeki aynı noktada kalmalı. Eskiden 1 m'de 4-5 cm kayıyordu, beklenen ~1 cm.
3. **Kule:** Yanına gidince ışık kuleye akıyor, halka tırmanıyor, LED üç kez kırpıyor, buzzer çalıyor.
4. **Tam bir iş:** Dosyayı oku, kuleleri gez, iki üç ölçüm, teşhis, yakalama, eve dönüş. Dikkat: yaratık duvarda ya da mobilyanın önünde görünüyor mu, nerede olduğunu ve saatini not et (tur kendiliğinden kaydedilir).
5. **Gamepad:** Ofiste, defterde, portalda seçili yer hemen görülüyor mu, LB/RB sekme değiştiriyor mu, titreşim yalnız kolda mı.
6. **Kulakla:** Telsiz sesi anlaşılıyor mu (Türkçe ve İngilizce), ev sesleri varlığın sesini bastırıyor mu, gök gürültüsü ve tren fazla mı.
7. **Telefon:** 10 dakikalık tur sonunda ısı, akıcılık, yazıların okunması.

Tur bitince: `python tools/oyun_deneme/tur_ozeti.py <kayıt klasörü>` ve `python tools/konum_olcum/zemin_olcek.py <kayıt klasörü> <motor çıktısı>` ile sayıya dök.

## Sonuca göre

| Görülen | Bakılacak yer |
|---|---|
| Mum robot yaklaşınca hep aynı yöne kayıyor | Kamera yüksekliği (yukarıdaki ölçü), `zemin_olcek.py` yeni turla yeniden |
| Yaratık duvarda görünüyor | O anın görüntüsü ve `durum.csv`, `docs/2-ar-sabitlik.md` 2.6 |
| Eşya bir an kayboluyor | `DerinlikGorunurlukSistemi` örtme eşikleri, aynı bölüm |
| Işıklar ya da sis göze batıyor | `TurHissi.cs` ve `EvGecesi.cs` güçleri, hepsini birden %25 kıs |
| Telefon ısınıyor | Önce saha kasetini telefonda kapat, sonra derinlik hızını düşür |
