# Stillhouse Arayüz ve Wi-Fi Revize Notları

Son güncelleme: 11 Aralık 2026

## 1. Giriş ekranı ve genel tasarım
- Karmaşık buton yığını ve uzun açıklama metinleri kalkacak. İlk bakışta sade, modern, atmosferik ve "vay be" dedirten temiz tasarım.
- Yeni, keskin ve özgün Stillhouse logosu/amblemi (kule + sinyal).
- Ana ekranda kafa karıştıran teknik isimler (`ADRES GİR`, `TELEFON WI-FI`, `ROBOT WI-FI`) yok. Her ekranda tek ana eylem; ikincil işler (Wi-Fi değiştir, odayı sıfırla, robotu kapat) sağ üstteki tek ayar ikonunda toplanacak.

## 2. Sıfırdan Wi-Fi kurulum akışı (tüm senaryolar)
1. **İlk açılış / kayıtlı ağ yok:** Robot 20 sn içinde kayıtlı ağ bulamazsa kendi Wi-Fi'ını (`Robot-XXXX`) yayar (Jetson tarafında bu mekanizma doğrulanacak). Uygulama kullanıcıya sadece 2 kısa görsel adım ve tek `Wi-Fi Listesini Aç` tuşu gösterir.
2. **Robot ağına bağlanınca:** Uygulama doğrudan robotun gördüğü Wi-Fi ağlarını temiz bir listede gösterir.
3. **Çoklu kaydetme + sonra bağlan:** Kullanıcı istediği ağı seçer, şifresini girip **Kaydet** der (birden fazla ağı peş peşe kaydedebilir; bunun için Jetson `robot_paneli.py` içine ağdan kopmadan kaydeden `/api/kaydet` eklenecek).
4. **Onaylı bağlanma:** Kayıtlı ağ seçiliyken **Bağlan** tuşu çıkar. Basınca "Bu Wi-Fi'a bağlanmak istiyor musun?" onay penceresi açılır. Onaylayınca robot kendi ağını kapatır ve o ağa geçer; uygulama kullanıcıya telefonunu da aynı ağa geçirmesini söyler, dönünce otomatik bağlanır.
5. **Sonraki açılışlar:** Robot kayıtlı ağlardan hangisini görürse otomatik bağlanır, bir daha kendi Wi-Fi'ını yaymaz. Uygulama doğrudan `OYUNA GİR` ekranıyla açılır.
6. **Uç durumlar:**
   - Telefon Wi-Fi kapalıysa: tek uyarı ve `Wi-Fi'ı Aç`.
   - Şifre yanlışsa: robot kendi ağına döner, ilgili ağın altında tek satır hata gösterir.
   - Yeni ortama gidilirse: 20 sn sonra robot kendi ağını açar, kurulum ekranı kendiliğinden gelir.
   - Kayıtlı ağlar ve `eduroam` girişi asla silinmez.

## 3. Önceki revize listesi (açık / planlı)
- **3B ofis:** İlk sürümde 2B menü; onaylanınca 3B ofis masası/odası eklenecek.
- **Ucuz görsel odometri:** ArUco boşluklarını 15 fps kamera akışıyla doldurma (motor tahmini kesinlikle yok).
- **Arduino yönetimi:** Sabit davranışların unutulmaması için Arduino/Jetson ses senkronu sadeleştirilecek.
