# 3. İkinci deneme, son derleme, kurulum

## 3.1 İkinci derleme ve deneme

Önce `hizli_kontrol.sh`, `hizli_kontrol.sh android` ve `dil_kontrol.py` temiz olmalı. Sonra deneme derlemesi ve şu koşular, sırayla: `tur`, `tur -telefon`, `tur -dil en`, `egitim`, kayıt tekrarı (`-ortam Sokak` ve `-ortam Firtina`). `huylar` ve `yaratik` yalnız o kodlara dokunulduysa yeniden koşulur.

Bakılacaklar:

1. Kusur listesindeki her maddenin düzeldiği görüntü. Madde düzelmeden işaretlenmez.
2. Altı geliştirmenin kendi görüntüleri (`11d`, `11e`, `04`, `15`, `14b`), `2-gelistirmeler.md`'deki iyi hâl tarifiyle.
3. **Birlikte nasıl durduğu.** Bir turda her şey üst üste gelmemeli. Kayıt tekrarının görüntülerine baştan sona hızlıca bak: ekranda aynı anda ikiden çok efekt varsa en az önemlisini kıs. Öncelik sırası: varlık > yakalama > kule bağlanması > evin gecesi > sis ve toz.
4. `oyun.log`: `Exception` 0, `poz_sicrama` 0.

## 3.2 Son düzeltmeler ve kullanıcının kısayolu

Kusurları topla, düzelt, üçüncü ve son deneme derlemesini yap, yalnız düzelen yerleri kısaca yeniden gör.

Sonra kullanıcının masaüstündeki kısayolun açtığı sürümü yenile (`C:\Users\PC\Desktop\ARobot\Stillhouse_PC_Ac.bat`, önce `build/Stillhouse_yeni`'yi deneyip `build/Stillhouse`'a düşer. Dosyanın içine bakıp hangisini açtığını doğrula):

```bash
tasklist | grep -i stillhouse     # kullanıcının oyunu açıksa build/Stillhouse'a dokunma
mkdir -p build/Stillhouse_yeni && cp -r build/deneme/Stillhouse/. build/Stillhouse_yeni/
cp -r build/deneme/Stillhouse/. build/Stillhouse/     # yalnız oyun kapalıysa
```

Kopyadan sonra iki klasörde `Stillhouse_Data/Managed` ya da `GameAssembly` tarihinin yeni olduğuna bak.

## 3.3 Android

`bash tools/oyun_deneme/derle.sh android` (arka planda, 5-9 dk). Beklenen: `build/Stillhouse.apk`, tarih yeni, `Build Finished, Result: Success`. Derlemeden sonra `ProjectSettings.asset`'i geri al.

Telefon bağlı mı: `adb.exe devices` (yol: `/c/Program Files/Unity/Hub/Editor/6000.3.26f1/Editor/Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe`).

- **Bağlı değilse** yalnız kapanış mesajında "telefonu bağlarsan kurarım" de.
- **Bağlıysa** önce kullanıcıya haber ver ve kilidi açmasını iste, sonra `adb install -r build/Stillhouse.apk`. Telefonda yalnız robotsuz şeyler denenir: açılış, ofis, simülasyonda bir dakika, ısı ve akıcılık.

## 3.4 Kanıt

Kullanıcı başka cihazdan da izleyebilir, o yüzden görüntüleri `SendUserFile` ile gönder. En çok dört kolaj, her biri 1600 piksel enini geçmesin:

1. **Oyunun içi:** kayıt tekrarından far, yaratık, kule bağlanması, araba ışığı (gerçek oda göründüğü için yalnız kullanıcıya, depoya asla).
2. **Ofis:** pano, market 8 parça, iş dosyası, posta, kitap.
3. **Telefon:** tur ekranı, defter, rapor.
4. **İngilizce:** üç dört ekran.

Yanına her görüntünün ne gösterdiğini bir satırla yaz.

## İstek listesi: hangisi neyle kanıtlanır

Kullanıcının 16 Ara mesajındaki her madde. Kapanıştan önce tek tek geç, kanıtı olmayan maddeyi "denenmedi" diye söyle.

| # | İstek | Kanıt |
|---|---|---|
| 1 | Yaratık duvarda, kapıda gibi görünmesin | Kayıt tekrarı |
| 2 | Far daha geniş, yapay parlaklık yok | Kayıt tekrarı, `11_tur_yeni_hud` |
| 3 | Gövde onarımı pahalansın, para dengesi, robot içeride kalınca ceza | `14_rapor_fisi`, değerler `4-belgeler-ve-kapanis.md`'de |
| 4 | Gamepad ile seçili yer belirgin, kullanım kolay | Kodda. Gerçek kolla kullanıcı dener |
| 5 | Telefon ekranında boyutlar | `tur -telefon` |
| 6 | Oyun kaç dakika süreceğini söylemesin | `07c`, `07d` |
| 7 | Öğretici uzun, açıklayıcı, adında "1 dakika" yok | `egitim` |
| 8 | Ekipman geliştirmede tam 8, arkadan eşya görünmesin | `06b_ofis_ekipman` |
| 9 | Eşya bir an yanlış yerde görünmesin | Kayıt tekrarı |
| 10 | Fotoğraf kalitesi | `11b_foto_baskisi`, `14_rapor_fisi` |
| 11 | Hissiyat: ses, titreşim, buzzer, efekt, AR nesneleri | Kayıt tekrarı, `huylar`. Titreşim ve gerçek buzzer robotla |
| 12 | Madalyonun sinyal bölgesi daha canlı | `huylar/madalyon_*` |
| 13 | Kuleye bağlanma hissi, haritada açılan yol | Kayıt tekrarı, `egitim` |
| 14 | Daha rastgele ve çeşitli: iş dosyası, posta, rica, ev sesleri, bulunan eşyalar | `05b`, `07c`-`07f`, `11d`, `11e` |
| 15 | Wiki'ye uygun, oyuna renk katan geliştirmeler | `2-gelistirmeler.md`'deki altı iş |
| 16 | İngilizce | `tur -dil en` |
| 17 | İşaretlerin konsepte uygun tasarımı ve katlanan ayak | `docs/isaretler/onizleme.png`. Baskısı kullanıcıda |
| 18 | Ses ve dublaj için yapay zekâ | Merkez telsizi, iki dilde. Kulakla kullanıcı dinler |
