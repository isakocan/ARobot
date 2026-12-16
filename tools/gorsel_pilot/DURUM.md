# Görsel pilot durumu

Yaratık görsellerinden oyuna 3B yaratık hattı. Karar ve araştırma: `docs/oyun-kararlar.md` "Sanat yönü", `docs/oyun-arastirmalari.md` bölüm 5 ve 6.

## Bitti
- **Stil:** F (stilize karanlık fantastik, koyu kontur, cel gölge). Hepsi kendi Gemini konseptlerimizden üretilecek, hazır model yalnız yedek.
- **Görseller** (`resimler/<yaratik>/`): 10 yaratığın hepsi: Barghest (`resimler/ham`, `resimler/alfa`), Karakoncolos, Kobold, Gremlin, Ifrit, Changeling, Lampad, Dullahan, Kikimora, Wisp. Her birinde `ham/` gri fonlu, `alfa/` saydam 5 açı (capraz_on, on, sag, arka, sol). Dullahan'ın 3B girdisi `resimler/dullahan_parca/` (at, binici, baş ayrı), `resimler/dullahan/` yalnız tasarım referansı.
- Kikimora'nın sağ yan açısında iğ görünmüyor (diğer açılarda var), 3B girdi olarak 3/4 kullanılacağı için bırakıldı.
- **Efekt dokuları:** `resimler/efekt/` (duman, kül, kor, göz parıltısı), `efekt_alfa.py`.
- Eski istem dosyaları silindi, git geçmişinde duruyor (son hâlleri commit e742f55, `istemler/` klasörü artık yok).

## Araçlar
- `sayfa_bol.py <yaratik> [parça adları]`: tek resimdeki açıları böler, BiRefNet ile arka planı siler.
- `arka_plan_sil.py [yaratik]`: ayrı ayrı gelen resimlerin arka planını siler.
- `zemin_kes.py <ad>`: TRELLIS'in bazı eşyaların altına ürettiği düz plakayı keser (termos, tuz yapıldı).
- `kaggle/`: 3B üretim hattı, Kaggle API ile (hesap `sakoan`, token `~/.kaggle/access_token`). Üç iş: `derle` (trellis.cpp'yi CUDA 13 ile bir kez derler, T4), `agirlik` (`ilintar/trellis2-gguf` q8 ağırlıklarını bir kez indirip saklar, GPU'suz), `uret` (ikisini hazır alır, 2 T4'te paralel GLB üretir, `--res 1024 --faces 4000 --atlas 1024`). Üretimi başlatmak: `uret/uret.py` içinde `ISLER` listesini düzenle, `.venv/bin/kaggle kernels push -p kaggle/uret`. Sonuçları indirmek: `bash kaggle/indir.sh`. Parçalı (her 8 iş bitince indirir, çökmede yalnız o parça gider): `bash kaggle/parcali.sh [N]`.
- `iskelet/insansi_iskelet.py` (A-pozlu insansıya otomatik iskelet + ağırlık), `iskelet/insansi_hareket.py` (insansı kodla hareket), `iskelet/iskelet_aktar.py` (dört ayaklıya iskelet aktarma), `iskelet/hareket_kod.py` (dört ayaklı kodla hareket). Kullanımları dosyaların ilk satırlarında.
- `modeller/`: üretilen GLB'ler ve kayıtları. `bak.html` galeri (launch.json'da `model-bak`, localhost:8770/bak.html).

## 3B üretim
- Barghest tek resimden (3/4) ve 4 açıdan üretildi. Tek resimli konsepte daha yakın çıktı (kafatası dişli, yele parlak), 4 açılıda kafatası yumuşadı. Tek resim 8,7 dk, 4 açı 17 dk (T4). Kullanıcı tek resmi seçti (9 Ara), `modeller/barghest.glb`, ~3.700 üçgen, 1024 doku. İkisinde de konseptteki turuncu parlak gözler yok.
- Denenip bırakılanlar: HF ücretsiz Space'ler (GPU süre sınırı), `colab-mcp` (bağlanamadı), Colab (derleme sırasında GPU boşta diye oturum düştü), soundling/TRELLIS.2-Colab (DINOv3 onayı bekliyor), Mac'te yerel çalıştırma (MacBook Air yorulmasın), trellis.cpp v0.8.1 hazır sürümü (`--faces`/`--view` yok, kaynaktan derleniyor).

- Dullahan: parçalar `dullahan_birlestir.py` ile önizleme için birleştirildi (`modeller/dullahan_birlesik.glb`). Kullanıcı (9 Ara): baş oyunda **kucağında** tutulmalı, saçından sarkıtılmamalı. Binici ayakta üretildiği için bu iskelet aşamasında yapılacak: binici ata oturtulur, kolu bükülüp baş kucağa alınır, baş el kemiğine bağlanır.
- Sabun köpüğü yerine diyapazon (9 Ara, `docs/oyun-kararlar.md`). Alet sayfasındaki köpük makinesi kullanılmıyor, diyapazon sonraki toplu sayfada.

## Sırada (9 Ara gece, devir notu)
Bu bölüm başka bir ajanın (Antigravity) işi devralabilmesi için yazıldı. Kurallar: dal `feat/derinlik-xfeat-mimari`, main'e push yok, `docs/2-ar-sabitlik.md` ve `docs/oyun-wiki.md` dosyalarına dokunma. MacBook Air ısınıyor: Blender'ı hep `taskpolicy -c background` ile ve yalnız Workbench ile çalıştır, Cycles/Eevee yok, ağır iş Kaggle'a.

**Hazır olanlar**
- Kodla iskelet + kodla hareket: Barghest ve at (`iskelet/m2m_cikti/barghest_yatay_kod.glb`, `dullahan_at_kod.glb`), Gremlin, Karakoncolos, Lampad, Kikimora, binici (`iskelet/insansi_cikti/<ad>_kod.glb` ve `_onizleme.mp4`).
- v2 eşyalar Kaggle'dan iyi çıktı: `modeller/{kupa,saat,posta_kutusu,bitki,mum}_v2.glb`. Ifrit v2 de çıktı (`modeller/ifrit_v2.glb`).
- Yumak (iplik makarası) TRELLIS'te iki kez levha çıktı (1056 voksel), kodla yapıldı: `kodla_makara.py` -> `modeller/yumak_kod.glb`.

**Yapılacaklar**
1. ~~Kobold ve Changeling~~: **Bitti** (`iskelet/insansi_cikti/{kobold,changeling}_kod.glb` ve `_onizleme.mp4`).
2. ~~Ifrit v2~~: **Bitti** (`iskelet/ifrit_hareket.py` -> açık kollu + eğri alev kuyruklu iskelet, `insansi_cikti/ifrit_v2_kod.glb`, `_onizleme.mp4`, `ifrit_v2_acilar.png`).
3. ~~Dullahan~~: **Bitti** (`hareket_kod.py` at profiline `Rear` eklendi -> `m2m_cikti/dullahan_at_kod.glb`, `at_kod_onizleme.mp4`; binici + at + kucakta baş birleşik animasyonlu sahne `iskelet/dullahan_monte.py` -> `insansi_cikti/dullahan_binmis.glb` ve `_onizleme.mp4`).
4. ~~Eşyalar~~: **Bitti** (21 oyun aleti, eşyası ve ek parça — 16 ana eşya `iskelet/kodla_esyalar.py` + 5 ek parça `iskelet/kodla_ek_parcalar.py`: Tılsım, Termometre, Kırbaç, İğ, Saha Robotu -> `modeller_kod/*.glb`, `esya_galeri.png`, `ek_parcalar.png`). `kaggle/uret/uret.py` kuyruğu temiz, Kaggle'da bekleyen model kalmadı.
5. **Unity (sıradaki adım, Windows oyun PC'sinde yapılacak):** `feat/derinlik-xfeat-mimari` dalını çekip GLB'leri `unity/` projesine aktar, Humanoid eşlemesini, animasyon oynatımını ve efektleri (Ifrit alev/parlama, Lampad meşale ışığı) test et. MacBook Air'de Unity derlemesi yapılmayacak.

**Kaggle nasıl kullanılır**
- Hesap `sakoan`, token `~/.kaggle/access_token` (kullanıcıda, sohbete yazılmaz). Komutlar `tools/gorsel_pilot` içinden, `.venv/bin/kaggle`.
- Girdi resmi GitHub'dan ham URL ile okunur, yani resim önce commit ve push edilmeli. Saydam PNG `resimler/<klasor>/alfa/` altında.
- `kaggle/uret/uret.py` içinde `ISLER` listesine `(ad, "klasor/alfa/x.png", tohum)` ekle, sonra `bash kaggle/parcali.sh 8`. Sıraya alır, bitince `modeller/<ad>.glb` ve `.log` iner. Sırada (QUEUED) saatlerce bekleyebilir, iptal edip yeniden göndermek hızlandırmaz.
- Kontrol: `grep 'res32 =' modeller/<ad>.log`. 1056 çıktıysa model düz levhadır, resim 3/4 ve yukarıdan yeniden çizilir ya da eşya kodla yapılır. Görsel kontrol: `.venv/bin/python model_onizle.py <ad> ...` -> `modeller/onizleme.jpg`.
- Altında düz plaka kalırsa `.venv/bin/python zemin_kes.py <ad>`.

## İskelet (Mixamo), 9 Ara
- Girdi: `iskelet/mixamo_hazirla.py <adlar>` -> `iskelet/mixamo_girdi/<ad>.zip`. Kopuk kırıntıları siler, OBJ'yi dikişsiz yazar (konumlar ortak, UV ayrı), boy 1 birim (170 yapınca Mixamo kamerası kırpıyor).
- Rig "Unknown error while generating motion" verirse neden çoğunlukla nokta yeri: dirsek ve bilek gerçekten dirsekte ve bilekte olmalı.
- Çıktı: Mixamo'dan FBX Binary, T-pose, `iskelet/mixamo_cikti/<ad>.fbx` (57-65 kemik, doku gömülü). Hazır: kobold, changeling.
- Noktalar aşağı kayıyorsa tarayıcı penceresi dar: yükleme penceresini geniş görünümde (1280x800) aç.
- Çömelik, kambur ya da kuyruklu modeller (Gremlin, Karakoncolos) riglenmedi, dik A-pozuyla yeniden çizildi (`resimler/apoz/`).
- Animasyonlar yaratık başına indirilmez: Unity Humanoid ile Mixamo ve Quaternius UAL klipleri her insansıya uyar.

## İskelet (Mesh2Motion, dört ayaklılar), 9 Ara
- app.mesh2motion.org/create. Model kutuya tıklanıp seçilir (sürükle-bırak çalışmadı). Şablon: Barghest tilki (%70), at Horse.
- Noktalar yalnız yandan, kabaca konur. "Mesh volume" derinliği kendi seçtiği için kuyruk ve bacak noktaları yana kayar, kuyruk bacağı sürükler.
- Bunu `iskelet/m2m_duzelt.py` düzeltir: orta çizgi kemiklerini x=0'a, sağ-sol çiftlerini simetriğe alır, dikişleri kaynaştırıp Blender otomatik ağırlığıyla yeniden bağlar. Sonra `iskelet/m2m_fbx.py` ile Unity FBX'i.
- Animasyon kutuları JS ile değil gerçek tıklamayla seçilir. İndirme GLB.
- Hazır: `iskelet/m2m_cikti/barghest` (11 animasyon), `dullahan_at` (14 animasyon). `*_ham.glb` Mesh2Motion'ın ham çıktısı.
- Barghest'in kuyruğu modelde bacağa yapışık, kalkık kuyruk için yeniden çizildi (`resimler/barghest_kuyruk/`, yatay ve kalkık), Kaggle'da üretilecek.

## 3B'ye uygun görsel (dersler, 9 Ara)
Raporun hattı değişmez değil, karşılaşılan sorunlara göre güncellenir.
- **Önden düz çizilen eşya levha çıkıyor.** Kupa, saat, mum, bitki, posta kutusu ve Ifrit'in A-pozu tohumdan bağımsız tam 1056 voksellik düz levhaya kilitlendi. Resim boyutu sebep değil (388 px ayna iyi çıktı). İyi çıkanlar (masa, sandalye, dosya dolabı) 3/4 ve üstten. Eski istemlerdeki "göğüs hizası, neredeyse ortografik kamera" eşyada hacmi saklıyor. Eşya 3/4 açıdan, ~30° yukarıdan, üst yüzü görünür çizilir.
- **Yerde gölge zemin plakası yapıyor.** Gölgesiz, zeminsiz çizilir, kalan plakayı `zemin_kes.py` keser.
- **Bacağa değen kuyruk bacağa kaynıyor** (Barghest). Kuyruk, kanat ve kollar gövdeden ve bacaklardan boşlukla ayrı çizilir.
- **Alev, duman, parlama modelde iyi durmuyor.** Ifrit'in alevli alt gövdesi levhaya döndü. Alev ve ışık Unity efekti olur, modelde yalnız katı biçim ve dokudaki kor rengi kalır.
- **İskelet için A-pozu** (Mixamo çömelik ve kuyruklu modelde başarısız). Dört ayaklıda bacaklar ayrık, yandan bakınca dört bacak da görünür.
- **Sert yüzeyli eşya ve aletler kodla üretilir (karar 9 Ara).** Kupa, saat, mum, diyapazon, meşale, fanus, termos, ayna, leyden, gramofon, prizma, ampul, tuz, posta kutusu, bitki ve yumak `iskelet/kodla_esyalar.py` ile Blender Python'da düşük poligonlu GLB olarak üretiliyor (`modeller_kod/`). Kaggle GPU bütçesi yalnız zor organik yaratıklara ayrılır.
- **Tüm yaratık animasyonları kodla hazır (9 Ara):** Gremlin, Karakoncolos, Lampad, Kikimora, Dullahan (at + binici + binmiş hâli `dullahan_binmis.glb`), Barghest, Kobold, Changeling ve Ifrit (Wisp iskeletsiz). Kaggle'dan `ifrit_v2.glb` (açık kollu, kor çatlaklı katı kuyruklu) da indi.

## Animasyon kodla (karar 9 Ara)
Hazır animasyon kullanılmıyor, hepsi `iskelet/hareket_kod.py` tarzında Blender Python ile yazılıyor (IK ile yere basan ayaklar, sinüs döngüleri). Hazır araçlar (Mesh2Motion, Mixamo) yalnız iskelet için. At: bekle, yürü, tırıs, dörtnal hazır (`m2m_cikti/dullahan_at_kod.glb`).
Wikiden çıkan hareket listesi (öneri, onay bekliyor). Hepsinde ortak: bekle, yürü, koş ya da kaç, yakalanınca çırpınma.
- Karakoncolos: ağır yürüyüş, kolları açıp yol kesme, soğuk nefes üfleme, robotu kendine çekme.
- Kobold: çok hızlı koşu, çömelip tuz eşeleme, kıkırdama, merakla baş eğme, gözü kamaşıp kaçma.
- Gremlin: makineyi koklama, robota atlama, pençeyle kurcalama, ilgisini kaybedip uzaklaşma.
- Ifrit: süzülme, öfkeyle büyüyüp parlama, itme saldırısı, meydan okuma.
- Barghest: kovalama koşusu, hırlama, koklayarak iz sürme, üstüne atılma.
- Changeling: sinsi yürüyüş, arkadan saldırı, aynada donma.
- Lampad: meşale havada süzülme, el sallayıp çağırma, şarkı söyleme.
- Dullahan: at (bekle, yürü, tırıs, dörtnal, şaha kalkma), binici (eyerde oturma, baş kucakta (16 Ara düzeltildi: `dullahan_monte.py` içinde `KUCAK_*` hedefleri), kırbaç şaklatma, sese dönme).
- Kikimora: sinsi yaklaşma, olduğu yerde donma, parmakla tıkırdatma, ip eğirme.
- Wisp: iskeletsiz, Unity'de kodla süzülme ve kaçış.
