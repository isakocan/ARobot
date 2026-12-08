# Görsel pilot (Barghest) durumu

Görev: CLAUDE.md, `docs/oyun-kararlar.md` "2B mi 3B mi", `docs/oyun-arastirmalari.md` §5. Her adımda kullanıcıya sor, kısa yaz.

## Bitti
1. **Stil:** F seçildi (şimdilik): neredeyse düz siyah gövde, geriye savrulan alev biçimli katı tutamlar, çatlak kemik köpek kafatası maskesi, kor turuncu göz. Oyunda karanlık, duman, kor ışığı, kül efekti istenir (model opak, efektler sonradan). İstemler `istemler/`.
2. **4 açı:** `resimler/ham/{on,sag,arka,sol}.png` (Gemini, yeni sohbet). 4 açıda yele turuncuya döndü, çizgi film çizgisi var; kullanıcı itiraz etmedi.
3. **Arka plan:** `arka_plan_sil.py` (rembg `birefnet-general`) → `resimler/alfa/`. Temiz.

## 3B denemeleri
- HF ücretsiz Space'ler (`uc_boyut.py`): TRELLIS.2 iş başına 360 s GPU istiyor, Pixal3D GLB çıkarımı 240 s, ikisi de ücretsiz hesap sınırının üstünde (yalnız PRO). Pixal3D'nin üretim adımı ücretsiz hesapla geçti.
- Kaggle (T4/P100 16 GB) TRELLIS.2 için zayıf, seçilmedi.
- **Seçilen yol: Colab L4** (kullanıcının AI Pro planında ayda 200 hesaplama birimi).
  - Yol A: Google `colab-mcp` (Claude Code'a yerel ayarla eklendi, 7 Ara). **Bağlanamadı, ertelendi.** İki hata yamalandı (uv önbelleğindeki kopyada, `.orig` yedekli): 60 s zaman aşımı sunucuyu bozuyordu (GitHub issue 121/122), `port=0` IPv4/IPv6'ya farklı port veriyordu (sabit 47123 + sabit jeton `~/.config/colab-mcp-jeton`). Yama sonrası deneme yarıda bırakıldı. Safari'nin `ws://localhost`'u engelleme ihtimali denenmedi.
  - Yol B (yedek): `soundling/TRELLIS.2-Colab` not defteri + ngrok, Mac'ten `trellis_colab.py` ile iş gönder.
  - TRELLIS.2 için HF'de DINOv3 ViT-L erişim koşulu kabul edilmeli, Colab'da `HF_TOKEN` gerekir.
- 3/4 ön açı yeniden üretildi: `resimler/ham/capraz_on.png` (tek resimden 3B için ana girdi). Efekt dokuları `resimler/efekt/` (duman, kül, kor, göz parıltısı, saydam PNG, `efekt_alfa.py`).

## Sırada
3B üret (TRELLIS.2, gerekirse Pixal3D) → Blender ile ≤4.500 üçgen + doku pişirme (Mac'te Blender kurulu değil) → Mesh2Motion iskelet + bekle/yürü/kovala/ısır → `oda_15fps` kaydı üstünde gösterim (`tools/yon_testi/yerlestir.py`, konum orada yalnız M0'dan, kayıyor).
