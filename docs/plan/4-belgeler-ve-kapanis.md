# 4. Belgeler ve kapanış

Kural: içerik ekleme, eskiyeni düzelt. Kısa yaz, aynı şeyi iki belgeye yazma. `oyun-wiki.md` oyuncunun okuduğu kitaptır: ince anlatım, sırrı açık söyleyen cümle yok.

## 4.1 Hangi belgede ne değişecek

### `docs/guncel-durum.md`
- **DEVİR bölümü:** Plan bitince bölüm silinir (belgenin kendi kuralı). Yerine üç satır: en yeni iş hangi dalda, sırada gerçek robotla tur (`plan/5-robotla-denenecekler.md`'nin içeriği buraya taşınır), açık kalanlar.
- "Son güncelleme" tarihi, "Şu an" başlığının tarihi ve biten maddeler (`13 Ara` kalmış).
- Dallar tablosuna `claude/antigravity-test-issues-c5a7e6`. "En son: İngilizce dil seçeneği" maddesi bitti.
- Donanım tablosundaki "Mercek yerden 18,15 cm" → "18,9 cm (işaret ölçeğinde, 17 Ara)".

### `docs/1-konum-harita.md`
- Kamera yüksekliği 18,15 → 18,9 cm (işaret ölçeğinde) ve nedeni (aşağıdaki ölçüm).
- 1.3 işaretler: iki yüzlü ayak ve numaralar, yeni köşe bulma yöntemi.

### `docs/2-ar-sabitlik.md`: yeni **2.7 İşaret ölçeği ve zemin** (koddaki yorumlar bu numaraya atıf yapıyor)
Yazılacak ölçüm:

| | Eski | Yeni |
|---|---|---|
| Uzaktaki işaret ne kadar uzak sanılıyordu (yapay görüntü, 2,8 m) | %5,7 fazla | %1'den az |
| İşaretten ölçülen yol / zeminden ölçülen yol (15 Ara 22:49, 9214 kare) | 1,13, uzakta 1,20 | 1,03, uzaklıktan bağımsız |
| Zeminin örtüştüğü kamera yüksekliği (aynı tur) | 19,1 cm, motorda 18,15 yazılıydı | 18,98 cm, motorda 18,9 yazılı |
| Yapay odada tur, düz levhalar: konum hatası orta / %95 | 11,8 / 15,2 cm | 2,4 / 5,0 cm |
| Aynı tur: yön hatası, harita ölçeği | 0,56°, 0,941 | 0,19°, 0,987 |
| Aynı tur, iki yüzlü ayaklar: konum orta / %95, ölçek | 14,1 / 24,5 cm, 0,929 | 3,1 / 3,8 cm, 0,985 |

Neden: bulanık işaretin köşesi içeri çekiliyordu (uzaktaki işaret daha uzak sanılıyordu) ve kamera yüksekliği işaret ölçeğine göre eksikti. Sonuç: yerdeki eşya robot 1 m ilerleyince 4-5 cm kayıyordu, hesapla ~1 cm'ye indi. **Gerçek robotla doğrulanmadı.** Ölçme yolu: `tools/konum_olcum/zemin_olcek.py`, `tools/isaret_uret/okunurluk.py olcek`.
- Örtme: kayıtta duvar arkasındaki nesnenin yanlışlıkla görünmesi %81 → ~%12, açıktakinin yanlışlıkla gizlenmesi %1,5 → ~%4.

### `docs/oyun-kararlar.md`
Yeni sistemleri ilgili bölümlerine birer satırla ekle, çelişen eski sayıları düzelt. Kullanıcı bunları "denge önemli, sen ayarla" diyerek istedi, o yüzden **çalışıyor/deneniyor** etiketiyle yaz, karar diye yazma:
fiyatlar ve sigorta, iş dosyası (evin hâli, ruh hâli, rica), bulunan eşyalar, gündelik postalar, his katmanı (hangi olay hangi üç kanaldan duyulur), merkez telsizi ve dublaj, İngilizce, saha eğitimi, ilk vardiyada Ifrit, 8 ekipman, güçlü far, gamepad düzeni, işaret levhaları, altı geliştirme.

### `docs/oyun-wiki.md` ve oyundaki kopyaları
`unity/Assets/_Project/Data/oyun_wiki.txt` bunun birebir kopyasıdır, İngilizcesi `Resources/oyun_wiki_en.txt`. Üçü birlikte değişir.
- Bölüm 2: kuleler düz levha ya da iki yüzlü katlanan ayak olabilir.
- Bölüm 3: para (yalnız oyuncunun bileceği kadarı), yakından ve ortadan çekilen kare biraz daha değerli.
- Bölüm 5 ya da 6: "Evin kendi sesleri kanıt değildir" ve iş dosyasında yazan ev hâlinin bir aleti yanıltabileceği.

### Öbürleri
- `docs/revize-notlari.md`: 16 Ara istekleri için kısa B8 bölümü (istek, nerede, denendi mi). C ve D bölümleri eski, düzelt. B4'teki **geliştirici modu** hâlâ açık iştir, silme.
- `docs/telefon-arayuzu.md`: bugünkü ekranı anlatmıyor (çember menü kalktı, pirinç madalyon, sağ kenar tuşları, dosya kartı, polaroid geldi). Kısaca yenile.
- `docs/kumanda-isa.md`: dal adı ve yeni özellikler (LB/RB her ekranda sekme, seçili tuşun çerçevesi, harf ipuçları).
- `docs/oyun-arastirmalari.md` bölüm 7: yapılan fikirler işaretlenir, bırakılanlar gerekçesiyle kalır (`2-gelistirmeler.md`'nin son bölümü).
- `docs/isaretler/`: kısa `README.md`: nasıl basılır, nasıl katlanır, hangi numara nerede.
- `CLAUDE.md` özeti: mercek yüksekliği (~18 cm yazıyor, "işaret ölçeğinde 18,9 cm"), işaretlerin iki yüzlü ayağı, İngilizce.
- Kaynak gösterilecekler (`docs/oyun-arastirmalari.md` lisans bölümü): yazı tipleri League Gothic ve Barlow Condensed (SIL OFL), Türkçe telsiz sesi Piper `tr_TR-dfki` (CC BY-NC-SA 4.0, ticari kullanılamaz), İngilizce telsiz sesi `en_GB-northern_english_male` (CC BY-SA 4.0).

## Değerler (koddan doğrulandı, 17 Ara)

**Para (SK):** başlangıç 120, en düşük bakiye -100. Teşhis 110, eğitim işi 75, temiz tespit 30, varlık teslimi 130, son iş 220. Fotoğraf 20, tehlike anında 35 (makro lensle 35 ve 60). Portal 25, Taşma'dan sonra ücretsiz. Tuz 4, mum 8, ampul 12, diyapazon 20, prizma 25 (geri getirilmezse ödenir). Gövde onarımı 25 / 60 / 110. Robot kaybında sigorta primi 110, her kayıpta +30 (en çok 200), ilk beş işte yarısı, ayrıca takılı parçaların %25'i. Sağ dönüş primi bir basamak düşürür.
**Market:** batarya 120, sessiz tekerlek 90, güçlü far 80, tampon 110, kapak 140, makro lens 100, tuz kesesi 60, anten 130.
**İlerleme:** seviye başına 100 TP, yakalama 2. seviyede, Taşma 6. seviyede, son iş 9. seviyede.
**İş dosyası:** evin hâli %30 sakin, öbür beşi %14'er. Yanılan alet: fırtına ampul, cereyan mum, tren diyapazon, gevşek döşeme tuz, sokak prizma. Rica %65, 15-35 SK. İlk iş sade. Robotun altında eşya gelme olasılığı ~%28, dokuz çeşit, iade 20 SK.
**Ev sesleri:** tur başına iki, varlık ortadayken çalmaz. Merkezin hattında tuhaf söz %38.
**İşaret numaraları:** düz levha 0 (Kapı) ve 1-7. İki yüzlü ayak: sol yüz 11-16, sağ yüz 31-36, ikisi de 1-6 numaralı kuleyi gösterir. 17 ve 37 bilerek yok (gerçek odalarda 400 ve 76 kez yanlış okundu). Yüzler 105° açıyla durur. Her iki uzaklık ve açının ortalamasında okunma: boş A4 %70, tasarımlı levha %71, ayak %86.

## 4.2 Beyin ve kapanış

1. `C:\Users\PC\Documents\Beyin\🔮 850-Companion\Beyin Yazma Kuralları.md`'yi oku. Sonra: Nerede Kaldık satırını güncelle (oyun: plan bitti, sırada robotla tur), dosya haritasındaki yeni araçların yerinde olduğuna bak. Benzer kural varsa birleştir. Dosyaları komutta adıyla ekleyip gönder, `.obsidian/graph.json`'a dokunma.
2. Tekrarlanan iş için skill: agy ile görsel üretme (`.claude/skills/agy-gorsel/SKILL.md`, 30 satırı geçmesin). İçeriği: agy'nin yolu, tek atış komutu, istemde "use the image tool exactly once", çıktının `~/.gemini/antigravity-cli/brain/<konuşma>/` altından alınması, kota bitince ne yapılacağı (`agy usage`), izin atlama bayrağının kullanılmaması. agy'nin haftalık Gemini hakkı 20 Ara 00:53'te yenileniyor. O zaman yapılacak tek görsel: oyunun açılış görseli (isteğe bağlı, kullanıcıya sor).
3. `docs/plan/` içinde kalan her kutu işaretliyse klasörü sil (`git rm -r docs/plan`), `5-robotla-denenecekler.md`'nin içeriği `guncel-durum.md`'ye taşınmış olsun. Commit, push.
4. Son bir `/code-review`'a gerek yok. `git status` temiz mi bak (derlemenin yazdığı sekiz dosya hariç).

**Kapanış mesajı:** En çok 15 satır. Sırası: oyun hazır mı, nereden açılır, yapılanlar madde madde birer cümle, **denenmeyenler açıkça**, kullanıcıdan istenenler (işaretin karesini ölçmesi, yeni işaretleri basması, robotla tur). Ardından kolajlar.
