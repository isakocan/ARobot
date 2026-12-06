# Parça 3 — Oyun

Son güncelleme: 6 Aralık 2026.

> **Güncel tasarım:** [`oyun-wiki.md`](oyun-wiki.md) — hikâye, 15 yaratık, ipucu matrisi, aletler, kontratlar, ekonomi, oda şovu. Oynanabilir prototip: [`tools/oyun_sim/salon.html`](../tools/oyun_sim/salon.html). Aşağıdaki 3 Ara kayıtları tarihçe olarak duruyor; çelişen yer wiki'nin "Açık sorular" bölümünde.

Etiketler: **karar** · **deneniyor** · **öneri** (araştırmadan geldi, karar değil) · **açık** · **bırakıldı**

## Şu ana kadar kayda geçenler

- **Deneniyor:** hayaletli ev teması. Gerçek oda aydınlık kalır, telefonda yapay karanlık ve fener.
- **Kayıtlı (3 Ara):** fener ve UV ışığı yazılımsal, ekranda çizilir. Robottaki LED oyun mekaniği değil, yalnız ambiyans. Şu an robotta röleye bağlı tek LED var, RGB LED takılı değil. Buzzer var.
- **Bırakıldı:** yarış modu (sıkıcı bulundu). Unity'deki eski oyun (Ev teması, bulgular, Gölge, TENHA adı) geçersiz, kodda duruyor.
- **İlham:** Mario Kart Live, Pokémon GO.

Bunların dışında **karar yok.** Hayaletlerin nasıl görüneceği, nasıl davranacağı ve neye benzeyeceği açık.

## Alt adımlar (hepsi açık)

- 3.1 Kurgu ve kurallar (döngü, kazanma ve kaybetme)
- 3.2 Karakterler (hayaletler: görünüş, davranış)
- 3.3 Arayüz ve kontrol (kokpit, jiroskop kullanımı)
- 3.4 Asset ve shader (karanlık, fener, efektler)
- 3.5 Ses, buzzer ve LED

## Öneri havuzu (Gemini, 2 Ara, karar değil)

`arsiv/oyun-tasarimi-taslak.md` içinde:
- 5 hayalet türü ve her birine özel yakalama
- 4-7 kule istasyon rolü
- Hikâye çerçevesi, tur değiştiriciler, yükseltmeler
- Karanlık ve fener shader'ı, kokpit yerleşimi, renk paleti
- CC0 asset kaynakları (KayKit, Kenney, Quaternius, Poly Haven), ses kaynakları

Bu öneriler, 3. parçaya gelindiğinde tek tek gözden geçirilip seçilecek ya da atılacak. Örneğin "RGB flaşla sersemlet" gibi LED'e dayanan maddeler yukarıdaki 3 Ara kaydıyla çelişiyor.
