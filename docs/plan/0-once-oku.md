# Kalan işler: iş emri (önce bunu oku)

17 Ara 2026'da yazıldı. Düşünme ve karar işi bitti, burada yazanları sırayla uygula. Tasarımı yeniden tartışma, yeni özellik ekleme. Durum belgesi değildir, bütün kutular işaretlenince `docs/plan/` silinir (geçmişi git'te kalır).

**Şu anki hâl:** Kullanıcının 16 Ara'daki uzun isteklerinin hepsi ve altı geliştirme **kodda**. C# denetimi temiz, İngilizce sözlükte eksik yok, konum motoru gerçek kayıtlarda ölçüldü ve iki platform için derlendi. 17 Ara 17:31 deneme derlemesi hatasız, `tur` denemesi hatasız bitti. O denemenin görüntülerine yalnız kabaca bakıldı, çıkan kusurlar kodda düzeltildi ama **yeniden derlenmedi** (aşağıdaki kusur listesi). İlk işin yeniden derlemek. Yani kalan iş: bakmak, ayarlamak, düzeltmek, derlemek, belgelemek. Yeni özellik yazmak yok.

## Sıra

| Dosya | İş |
|---|---|
| [`1-derle-ve-dene.md`](1-derle-ve-dene.md) | Derleme, toplu deneme, kusur listesi, toplu düzeltme |
| [`2-gelistirmeler.md`](2-gelistirmeler.md) | Altı geliştirmenin iyi ve kötü hâlinin tarifi (1. adımın görüntülerine bakarken yanında dursun) |
| [`3-son-derleme-ve-kurulum.md`](3-son-derleme-ve-kurulum.md) | İkinci deneme, son derleme, telefon, kanıt görüntüleri |
| [`4-belgeler-ve-kapanis.md`](4-belgeler-ve-kapanis.md) | Belgeler, Beyin, kapanış mesajı |
| [`5-robotla-denenecekler.md`](5-robotla-denenecekler.md) | Yalnız kullanıcı robot başındayken. Kendin başlatma |

Deneme koşuları dakikalar sürer. Onlar arkada koşarken biten koşunun görüntülerine bak, sonra belgeleri (4. dosya) yazmaya başla, boş bekleme.

## Nasıl çalışılır

1. Bir kutu bitince işaretle, commit ve push et. Dal: `claude/antigravity-test-issues-c5a7e6`. `main`'e asla.
2. **Görüntüyü açıp bakmadan "oldu" deme.** Her görüntünün yanında iyi ve kötü hâlin tarifi var, ona göre karar ver.
3. Aynı kusura en çok üç tur uğraş. Olmuyorsa o parçayı kapat (nasıl kapatılacağı yazılı), aşağıdaki "Çözülemeyenler"e bir satır yaz ve geç.
4. Planda olmayan ufak bir karar gerekirse en sade olanı seç, "Verilen küçük kararlar"a yaz. Kullanıcıya yalnız şunlar sorulur: robotu hareket ettirmek, kalıcı silmek, para ya da hesap isteyen bir şey.
5. Düzeltmeleri topla. Her kusur için ayrı derleme yapma. Hedef toplam iki ya da üç Windows derlemesi ve bir Android derlemesi.
6. Kullanıcıya mesaj Türkçe, kısa, jargonsuz, **noktalı virgülsüz**. Uzun sessizlikte bir iki cümle bilgi yaz. Kod, dosya adı, parametre dökümü yazma.

## Değişmez kurallar

- Robotu hareket ettiren her başlatma için kullanıcının o anki açık onayı gerekir. Bu planda robot hiç hareket etmez.
- Robotun yeri motor komutundan asla tahmin edilmez. Robot Wi-Fi'da hep 2,4 GHz kullanır.
- Telefona yüklemeden önce haber ver, kilit ekranını o açacak.
- Depo herkese açık. Kullanıcının odası görünen hiçbir görüntü commit edilmez (`build/` zaten git dışı), ona `SendUserFile` ile gönderilir.
- `veri_setleri/`, `scratch_realsense/`, `tools/canli_panel/ego_mask.npy` ve şifreler commit edilmez. Çıplak `git stash` yok.
- Yalnız kendi başlattığın programı kapat. Kullanıcının açık oyununu kapatma.
- Oyun kararlarıyla (`docs/oyun-kararlar.md`) çelişen bir şey ekleme. En sık çarpılanlar: ara sahne yok, sırrı açık söyleyen yazı yok, sürerken müzik yok, arkadan gelen tehlike için ekranda ok ya da uyarı yok (yalnız ses ve titreşim), alet tepkisini yazıyla ya da buzzer'la söylemek yok, bölgeyi bedava ele vermek yok, donanım uyarısı yalnız telefondan kuru dijital ses, kol bağlıyken titreşim yalnız kolda.

## Çalışma yeri ve komutlar

Klasör `C:/Users/PC/Desktop/ARobot/.claude/worktrees/antigravity-test-issues-c5a7e6`. Her kabuk komutuna bu klasöre mutlak `cd` ile başla. Kod `unity/Assets/_Project/Scripts/Stillhouse/Uygulama/` altında (aşağıda `U/`).

| İş | Komut | Süre |
|---|---|---|
| C# hatası var mı | `bash tools/oyun_deneme/hizli_kontrol.sh` (yalnız "kontrol bitti" yazarsa temiz, Android için sonuna `android`) | 10 sn |
| İngilizcesi eksik yazı var mı | `PYTHONIOENCODING=utf8 python tools/oyun_deneme/dil_kontrol.py` | 2 sn |
| Deneme derlemesi | `bash tools/oyun_deneme/derle.sh windows deneme` | 2 dk |
| Bütün ekranlar | `pwsh -NoProfile -File tools/oyun_deneme/oyna.ps1 -mod tur -sure 240` | 1,5 dk |
| Öğretici | `... -mod egitim -sure 480` | 6-8 dk |
| Türlere özel huylar | `... -mod huylar -sure 420` | 4 dk |
| On yaratığın kovalaması | `... -mod yaratik -sure 660` | 8 dk |
| Telefon düzeni, İngilizce | yukarıdakilere `-telefon` ya da `-dil en` | |
| Gerçek tur kaydı | `pwsh -NoProfile -File tools/oyun_deneme/tekrar.ps1 -kayit C:\Users\PC\Desktop\ARobot\veri_setleri\turlar\2026-12-15_22-49-15 -sure 110` | 2 dk |
| Görüntüleri tek resme dizme | `python tools/oyun_deneme/kolaj.py <klasör> <çıktı.png> <en> <sütun> ad1 ad2 ...` | |
| Android | `bash tools/oyun_deneme/derle.sh android` | 5-9 dk |

Çıktılar `build/deneme_cikti/<mod>[_telefon][_en]/`, kayıt tekrarı `build/deneme_cikti/tekrar/ekran/*.jpg`. 2 dakikayı aşan komutu arka planda başlat, ilk dakikada günlüğüne bak.

## Bilinen tuzaklar

- İki Unity işi aynı anda çalışmaz. Oyun denemesi ile derleme aynı anda olabilir ama denenen klasöre derleme yapılmaz.
- Her derlemeden sonra: `git checkout -- unity/ProjectSettings/ProjectSettings.asset` (`androidUseSwappy: 0` ve `vulkanEnableSetSRGBWrite: 1` birlikte kalmalı).
- Derleme şu dosyaları yeniden yazar, **commit edilmez:** `Stillhouse.unity`, `ARaki_URP.asset`, `ARaki_URP_Mobile.asset`, `UniversalRenderPipelineGlobalSettings.asset`, `RobotFirmware.txt`, `EditorBuildSettings.asset`, `GraphicsSettings.asset`, `ShaderGraphSettings.asset`.
- Çok uzun tek komut Windows'ta reddedilir. Uzun betiği dosyaya yazıp çalıştır. Python çıktısında Türkçe için `PYTHONIOENCODING=utf8`.
- Dosyaların satır sonu karışık (CRLF ve LF). Düzenlerken dosyanınkini koru, `git diff --stat` beklenmedik biçimde bütün dosyayı gösteriyorsa satır sonu bozulmuştur.
- Arayüz IMGUI'dir ve yalnız `Repaint` olayında çizer. Çizim yardımcıları: `Kutu, Cerceve, Daire, Halka, Yaz, Yukseklik, YaziEni, Tus, Tik, Kaydir`. Sanal ekran 1080 satırdır (16:9'da W 1920, telefonda W 2400).
- Ekrana yazılan her yeni Türkçe yazı `Resources/dil_en.txt`'ye eklenir: `= Türkçe` satırı, altında `> English`. Değişen sayılar `{0}`, `{1}`.
- Gerçek odadaki karanlık `Shaders/ARakiOrtam.hlsl`'de, simülasyon evininki `SimulasyonEv.FarGuncelle`'dedir. Birini değiştirince öbürüne de bak.
- Deneme ayarları ortam değişkenidir: `AROBOT_<AD>`, kodda `Ayar.Ortam("AD")`.

## Commit

```bash
git add -- <değiştirdiğin dosyalar ve yeni .meta'lar>
git commit -m "<Türkçe kısa açıklama>" -m "Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>"
git push
```

## İlerleme

- [ ] 1.1 Yeniden derleme hatasız (ilk derleme 17 Ara 17:31 hatasızdı, sonra küçük düzeltmeler yapıldı)
- [ ] 1.2 Toplu deneme koşuldu, görüntülere bakıldı, kusur listesi çıktı
- [ ] 1.3 Kusurlar toplu düzeltildi
- [ ] 2.1 Evin gecesi iyi görünüyor (ya da kapatıldı)
- [ ] 2.2 Ofis panosu
- [ ] 2.3 Kitaba yapışan fotoğraf
- [ ] 2.4 Kadraj ücreti
- [ ] 2.5 Ofisin günlük hâli
- [ ] 2.6 Saha kaseti
- [ ] 3.1 İkinci derleme ve deneme
- [ ] 3.2 Son düzeltmeler, son Windows derlemesi, kısayoldaki sürüm yenilendi
- [ ] 3.3 Android derlendi (telefon bağlıysa kuruldu)
- [ ] 3.4 Kanıt görüntüleri kullanıcıya gönderildi
- [ ] 4.1 Belgeler
- [ ] 4.2 Beyin ve kapanış

## Kusur listesi

(1.2'de devam ettir: görüntü adı, ne yanlış, düzeltildi mi)

17 Ara ilk `tur` denemesinden:

- `14_rapor_fisi`, `14b_rapor_kaset`, `15_kitap_fotografi` siyahtı. Oyun hatası değil, 0,75 sn'lik ekran kapanış geçişi bitmeden görüntü alınmış. Denemeye bekleme kondu, yeni derlemede bak. **Bu üç ekran henüz hiç görülmedi.**
- `11d_simsek`: simülasyonda şimşek neredeyse görünmüyor. Oda ışığı çarpanı 2,6 → 7 yapıldı (`SimulasyonEv.EvIsigi`), görülmedi. Gerçek odadaki gücü ayrı, `SimsekCak` belirler.
- `11e_araba_1`: ışık solda çok silik. Güç 28 → 70 yapıldı, görülmedi.
- Far maskesinde telefonda siyah nokta çıkarabilecek bir hesap (negatif sayının kuvveti) kapatıldı.
- `04_ofis_3b`: "Bilgisayar" etiketi panonun ortasını ve bir çizimi örtüyor. **Düzeltilmedi.** Etiketi monitörün camına indir ya da panoyu sola, posterle saat arasına kaydır.
- `11c_cam_catlagi`: "Ifrit koridorda belirdi" yazıyor ama Ifrit görünmüyor. **Nedeni bilinmiyor.** `11b_foto_baskisi`'nda görünüyor mu bak, orada da yoksa `OtoYaratikGoster` yerine gerçek turdaki belirmeyi incele.

## Verilen küçük kararlar

## Çözülemeyenler
