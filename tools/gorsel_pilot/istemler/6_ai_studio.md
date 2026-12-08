# Adım 2e: Kalan 2 yaratık, Google AI Studio (Kikimora, Wisp)

Gemini uygulamasının ve Antigravity'nin hakkı bitince Google AI Studio (aistudio.google.com) ile devam. Görsel modeli seç (Nano Banana Pro / Gemini 3 Pro Image). Sağ paneldeki ayarlarda en-boy oranı **21:9** (yoksa 16:9) ve çözünürlük en yüksek (2K ya da 4K) olsun.

Ne istiyoruz: her yaratık için tek resimde 5 açı (3/4 ön, ön, sağ, arka, sol), gri fon. 3B üretimin ilk denemesi 3/4 ön görünümle yapılacak, diğer açılar model arkası bozuk çıkarsa çok açılı üretim ve kontrol için yedek. İki yaratık da tek parça, ayrı parça gerekmiyor.

Akış:
1. Yeni sohbet aç.
2. Stil referansı olarak Barghest'in 3/4 resmini ekle: `tools/gorsel_pilot/resimler/ham/capraz_on.png`.
3. Aşağıdaki istemi yapıştır, gönder. İkinci yaratık için aynı sohbette ikinci istemi gönder (istemler tam, kendi başına yeterli).
4. Çıkan resmi indir, Claude'a at. Claude `sayfa_bol.py <yaratik>` ile açılara böler, arka planı siler.

## Kikimora

```
The attached image is the style reference for the creatures of my dark-fantasy mobile game. Create a turnaround sheet of a NEW creature in exactly this art style, for a 3D modeler. Only the style is shared: the new creature must not resemble the reference creature in shape, anatomy or face.

The creature: Kikimora, a night house spirit from Slavic folklore that spins thread and sits on sleepers' chests. A small, thin, hunched figure with a bird-like face and a long beak-like nose, long tangled grey hair full of knotted threads, very long spindly fingers holding a spindle in one hand. It wears a ragged dark grey-purple dress. Red thread is tangled around its hands and hair. Accent colour: thread red. Pale element: pale grey face and hands.

Style: stylized dark-fantasy game art, clean dark outlines, soft painted cel shading, matte, bold readable silhouette, a mostly dark body with one strong accent colour and one pale contrasting element. Eerie and unsettling, not cute, not chibi, not anime.

Layout: ONE wide image. Five full-body views of the same creature side by side with wide empty gaps between them (no view touching or overlapping another, hair, thread and dress included), all at the same scale, feet on the same horizontal line, same neutral standing pose with arms held slightly away from the body. From left to right: three-quarter front, front, exact right side profile (facing left), back, exact left side profile (facing right). Every view shows the identical design, the spindle always in the same hand.

Presentation: flat mid-grey background (#808080), no floor, no shadow, soft even light, no glow on the background, no smoke or particles, fully opaque crisp silhouettes (hair, thread and cloth drawn as solid stylized shapes, never transparent). No text, no labels, no frames, no dividing lines. Camera at chest height with a long lens, almost orthographic. Highest resolution.
```

## Wisp

```
The attached image is the style reference for the creatures of my dark-fantasy mobile game. Create a turnaround sheet of a NEW creature in exactly this art style, for a 3D modeler. Only the style is shared: the new creature must not resemble the reference creature in shape, anatomy or face.

The creature: Wisp, the marsh light of European folklore that lures travellers. A small floating creature: a pale cold blue-green glowing orb as its core, held inside a cage of thin dark twisted bog roots and reeds shaped vaguely like a lantern, with a few short root tendrils hanging below. No face, but two faint darker spots in the light suggest eyes. It floats above the ground. Accent colour: cold blue-green light. Pale element: the glowing core.

Style: stylized dark-fantasy game art, clean dark outlines, soft painted cel shading, matte, bold readable silhouette, mostly dark roots with one strong accent colour and one pale contrasting element. Eerie and unsettling, not cute, not chibi, not anime.

Layout: ONE wide image. Five views of the same creature side by side with wide empty gaps between them (no view touching or overlapping another, tendrils included), all at the same scale and the same height. From left to right: three-quarter front, front, exact right side (facing left), back, exact left side (facing right). Every view shows the identical design.

Presentation: flat mid-grey background (#808080), no floor, no shadow, soft even light, no glow or halo on the background, no smoke or particles, fully opaque crisp silhouettes (the glow of the core is drawn as a solid bright shape, never a transparent halo). No text, no labels, no frames, no dividing lines. Camera at the creature's height with a long lens, almost orthographic. Highest resolution.
```
