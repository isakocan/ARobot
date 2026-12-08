# Adım 2c: Diğer 9 yaratık (konsept + 4 açı)

**Her yaratık için yeni sohbet.** Aynı sohbette farklı yaratıklar birbirine karışıyor, aynı yaratığın açıları ise aynı sohbette tutarlı kalıyor.

Bir sohbetin akışı:
1. Barghest'in 3/4 resmini (`resimler/ham/capraz_on.png`) ekle, BAŞLANGIÇ metnini yapıştır, sonuna o yaratığın satırını koy. Çıkan resim 3/4 konsept.
2. Konsepti beğenirsen aynı sohbette sırayla ÖN, SAĞ, ARKA, SOL mesajlarını gönder.

Renkler baskın enerjiden değil folklordan seçildi (renk baskın enerjiyi ele vermesin diye).

## BAŞLANGIÇ metni (ilk mesaj)

```
The attached image is the style reference for the creatures of my dark-fantasy game. Design a NEW creature in exactly this art style. Only the style is shared: the new creature must not resemble the reference creature in shape, anatomy or face.

Style: stylized dark-fantasy game art, clean dark outlines, soft painted cel shading, matte, bold readable silhouette, a mostly dark body with one strong accent colour and one pale contrasting element. Eerie and unsettling, not cute, not chibi, not anime.

Presentation exactly like the reference: flat mid-grey background (#808080), no floor, no shadow, soft even light, fully opaque crisp silhouette (any flame, light, smoke, hair or cloth is drawn as solid stylized shapes, never transparent), whole body in frame with a margin, true three-quarter front view at the creature's chest height, neutral standing pose with limbs apart. Square image.

The creature:
```

Stil kayarsa (çizgiler kaybolur, fon değişir) şunu ekle: `Keep the art style and grey presentation of the attached reference image.`

## 4 açı (konsept beğenilince, aynı sohbet)

**Ön**
```
I like this design. Now I need a turnaround of this exact creature for a 3D modeler. Keep everything identical: same face, silhouette, proportions, colours, and the same neutral pose with limbs apart. Rules for every view from now on: plain flat mid-grey background (#808080), no floor, no shadow, soft even light, no glow on the background, no smoke or particles, fully opaque crisp silhouette, whole body centered with a margin. Camera at the creature's chest height with a long lens, almost orthographic, no perspective distortion. Square image.

This image: FRONT view, the creature facing straight at the camera.
```

**Sağ**
```
Same creature, same pose, same rules. Only change the view: exact side profile showing its RIGHT side, its front pointing to the LEFT edge of the image.
```

**Arka**
```
Same creature, same pose, same rules. Only change the view: seen from directly BEHIND, its back toward the camera.
```

**Sol**
```
Same creature, same pose, same rules. Only change the view: exact side profile showing its LEFT side, its front pointing to the RIGHT edge of the image.
```

**Tek resimde 5 açı (4 mesaj yerine).** Gelen resmi `resimler/<yaratik>/sayfa/sayfa.png` olarak kaydet, `sayfa_bol.py <yaratik>` açılara böler ve arka planı siler.
```
I like this design. Now make a turnaround sheet of this exact creature for a 3D modeler, in ONE wide 21:9 image at the highest resolution: five full-body views side by side with wide empty gaps between them (no view touching or overlapping another, ears and tails included), all at the same scale, feet on the same horizontal line, same neutral pose. From left to right: three-quarter front, front, exact right side profile (facing left), back, exact left side profile (facing right). Keep everything identical to the design. Flat mid-grey background (#808080), no floor, no shadow, soft even light, no smoke or particles, fully opaque crisp silhouettes. No text, no labels, no frames, no dividing lines. Camera at chest height with a long lens, almost orthographic.
```

## Yaratık satırları

**1. Karakoncolos** (Türk, zemheri gecesi, soğuk)
```
Karakoncolos, a creature of the coldest winter nights in Turkish folklore. A hunched, tall, gaunt humanoid covered in long matted charcoal-grey fur, with frost-white tips and small icicles hanging from the fur. Very long thin arms with long bony fingers, small sunken pale icy-blue eyes in a dark furry face, a wide thin mouth. Accent colour: icy pale blue frost. Pale element: frost-white fur tips.
```

**2. Kobold** (Alman ev ruhu, parlak şeylere bayılır)
```
Kobold, a small mischievous house spirit from German folklore. A short, wiry, big-eared creature with leathery dark brown-grey skin, a long pointed nose, large glinting yellow eyes and a sly grin. It wears scavenged shiny trinkets tied to its body with string: cobalt-blue metal shards, buttons, a bent spoon, coins. Accent colour: cobalt blue. Pale element: the glinting silver trinkets.
```

**3. Gremlin** (makine bozan)
```
Gremlin, the small machine-wrecking creature from WWII airmen's tales. A lean, crouching creature with large bat-like ears, hairless leathery grey-green skin, a wide grin full of needle teeth, long clawed fingers. Copper wires are wrapped around its arms and tail, and it carries a bent bolt. Accent colour: copper orange-brown. Pale element: bright white teeth and eyes.
```

**4. Ifrit** (ateşten doğmuş, gururlu, ruhsal)
```
Ifrit, a proud and powerful being born of fire, from Arabian folklore (no religious symbols). A tall, broad-shouldered figure: the upper body is dark cracked obsidian-like stone with glowing molten orange-red cracks, arms crossed proudly, a stern face with burning eyes. Below the waist it has no legs, its body narrows into a solid column of stylized dark-red and orange flame shapes. Accent colour: molten orange-red. Pale element: white-hot eyes.
```

**6. Changeling** (perilerin bıraktığı sahte kopya)
```
Changeling, the false copy that the fae leave behind, from Celtic folklore. A thin, small, uncanny humanoid with too-long limbs and fingers, pale porcelain-like skin with fine cracks, a face that looks almost human but slightly wrong (eyes a little too far apart, a fixed small smile). It wears tattered dark moss-green rags. A faint iridescent sheen like a prism edge runs along its outline. Accent colour: moss green. Pale element: porcelain skin.
```

**7. Lampad** (Hekate'nin meşale taşıyan perisi, ruhsal)
```
Lampad, a torch-bearing nymph of the underworld goddess Hecate, from Greek mythology. A slender, graceful female figure in a long flowing dark robe, her face hidden behind a thin dark veil. She holds a long torch high with a bright golden flame. The hem of the robe ends in ragged solid shapes as if fading into darkness. Accent colour: warm gold. Pale element: pale hands and the veil's edge.
```

**8. Dullahan** (başsız atlı, sesle avlanır, ruhsal, soğuk)
```
Dullahan, the headless rider of Irish folklore. A headless horseman in dark tattered armour and cloak riding a gaunt black horse. The rider holds his own severed head under one arm: a pale, grinning head with cold glowing eyes. A faint cold teal glow comes from the rider's neck. The horse and rider stand still. Accent colour: cold teal glow. Pale element: the pale severed head.
```

**9. Kikimora** (gece ip eğiren, göğse çöken ev ruhu, ruhsal)
```
Kikimora, a night house spirit from Slavic folklore that spins thread and sits on sleepers' chests. A small, thin, hunched figure with a bird-like face and a long beak-like nose, long tangled grey hair full of knotted threads, very long spindly fingers holding a spindle. It wears a ragged dark grey-purple dress. Red thread is tangled around its hands and hair. Accent colour: thread red. Pale element: pale grey face and hands.
```

**10. Wisp** (bataklık ışığı, ruhsal, soğuk)
```
Wisp, the marsh light of European folklore that lures travellers. A small floating creature: a pale cold blue-green glowing orb as its core, held inside a cage of thin dark twisted bog roots and reeds shaped vaguely like a lantern, with a few short root tendrils hanging below. No face, but two faint darker spots in the light suggest eyes. It floats above the ground. Accent colour: cold blue-green light. Pale element: the glowing core.
```
