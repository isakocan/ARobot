# Görsel pilot durumu

Yaratık görsellerinden oyuna 3B yaratık hattı. Karar ve araştırma: `docs/oyun-kararlar.md` "Sanat yönü", `docs/oyun-arastirmalari.md` bölüm 5 ve 6.

## Bitti
- **Stil:** F (stilize karanlık fantastik, koyu kontur, cel gölge). Hepsi kendi Gemini konseptlerimizden üretilecek, hazır model yalnız yedek.
- **Görseller** (`resimler/<yaratik>/`): Barghest (`resimler/ham`, `resimler/alfa`), Karakoncolos, Kobold, Gremlin, Ifrit, Changeling, Lampad, Dullahan. Her birinde `ham/` gri fonlu, `alfa/` saydam 5 açı (capraz_on, on, sag, arka, sol). Dullahan'ın 3B girdisi `resimler/dullahan_parca/` (at, binici, baş ayrı), `resimler/dullahan/` yalnız tasarım referansı.
- **Kalan:** Kikimora ve Wisp, istemleri `istemler/6_ai_studio.md`.
- **Efekt dokuları:** `resimler/efekt/` (duman, kül, kor, göz parıltısı), `efekt_alfa.py`.
- Eski istem dosyaları silindi, git geçmişinde duruyor (son hâlleri commit e742f55).

## Araçlar
- `sayfa_bol.py <yaratik> [parça adları]`: tek resimdeki açıları böler, BiRefNet ile arka planı siler.
- `arka_plan_sil.py [yaratik]`: ayrı ayrı gelen resimlerin arka planını siler.
- `trellis_colab.py`: Colab'da çalışan TRELLIS.2 API'sine (soundling/TRELLIS.2-Colab + ngrok) iş gönderir.
- `uc_boyut.py`: HF Spaces istemcisi. Ücretsiz hesapta GPU süre sınırına takılıyor, kullanılmıyor.

## 3B üretim
- İlk deneme tek resimle (3/4 ön, `capraz_on`). Diğer açılar model arkası bozuk çıkarsa çok açılı üretim ve kontrol için.
- HF ücretsiz Space'ler süre sınırında takıldı. Seçenekler: TRELLIS.2 Colab L4 (24 GB ister, kullanıcının Colab AI Pro hesap birimi var), Pixal3D düşük VRAM modu T4'te (~10-12 GB, denenmedi).
- `colab-mcp` bağlanamadı, bırakıldı. Not defterini kullanıcı çalıştırır.
- TRELLIS.2 için HF'de DINOv3 ViT-L erişim koşulu kabul edilmeli, Colab'da `HF_TOKEN` gerekir.

## Sırada
Barghest 3B denemesi → Blender (Mac'te kurulu değil) ile ≤4.500 üçgen + doku pişirme → iskelet (insansı Mixamo, dört ayaklı Mesh2Motion) + bekle/yürü/kovala/ısır → `oda_15fps` kaydı üstünde gösterim (`tools/yon_testi/yerlestir.py`).
