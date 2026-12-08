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
- `trellis_colab.ipynb`: Colab'da "Run all" ile çalışır. trellis.cpp (pwilkin, MIT, TRELLIS.2'nin C++ sürümü, izinsiz DINOv3 kopyası kullanır) + `ilintar/trellis2-gguf` q8 ağırlıkları. Her yaratık için tek resim (3/4) ve 4 açılı (ön/sağ/arka/sol) model, `--faces 4000 --atlas 1024`, sonuç `modeller.zip` olarak iner. Anahtar gerekmez. Açmak: `https://colab.research.google.com/github/isakocan/ARobot/blob/feat/derinlik-xfeat-mimari/tools/gorsel_pilot/trellis_colab.ipynb`

## 3B üretim
- İlk deneme tek resimle (3/4 ön, `capraz_on`). Diğer açılar model arkası bozuk çıkarsa çok açılı üretim ve kontrol için.
- Denenip bırakılanlar: HF ücretsiz Space'ler (GPU süre sınırı), `colab-mcp` (bağlanamadı), soundling/TRELLIS.2-Colab (Meta'nın DINOv3 onayını bekliyor, 9 Ara'da başvuruldu), Mac'te yerel çalıştırma (kullanıcı MacBook Air'i yormak istemiyor).
- trellis.cpp çok açılı girdiyi de destekliyor (`--view yol:açı`, 90 = nesnenin sağ yanı), 5 açılı resimler bu yüzden işe yarıyor.

## Sırada
Barghest 3B denemesi → Blender (Mac'te kurulu değil) ile ≤4.500 üçgen + doku pişirme → iskelet (insansı Mixamo, dört ayaklı Mesh2Motion) + bekle/yürü/kovala/ısır → `oda_15fps` kaydı üstünde gösterim (`tools/yon_testi/yerlestir.py`).
