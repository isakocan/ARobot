# Kaynaklar: varlıklar, repolar, skill'ler, araştırma

17 Ara 2026'da bakıldı. "İndirildi" yazanlar `varlik_indir.py` ile baştan sona denendi.

## Varlıklar

| Ne | Kaynak | Lisans | Durum |
|---|---|---|---|
| 21 sevimli yaratık (FBX + doku), 13'ünde 10 hareket (`Idle Walk Jump Dance Yes No HitRecieve Death Bite_*`), uçan 4'ünde `Flying`, 4'ünde yalnız `Idle` | [Quaternius, OpenGameArt](https://opengameart.org/content/textured-cute-monster-pack) | CC0 | indirildi, 10 MB |
| 4 kamyonet ve motosiklet, motor / patinaj / çarpma sesi | [Kenney Starter Kit Racing](https://github.com/KenneyNL/Starter-Kit-Racing) | model ve ses CC0, kod MIT | indirildi |
| 62 dijital, 51 arayüz sesi, 85 kısa fanfar | Kenney: [dijital](https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc), [arayüz](https://opengameart.org/content/51-ui-sound-effects-buttons-switches-and-clicks), [fanfar](https://opengameart.org/content/85-short-music-jingles) | CC0 | indirildi, dinlenmedi |
| Müzik: yarış 139 sn, yakala 47 sn, menü 144 sn | [Winning the Race](https://opengameart.org/content/winning-the-race), [Happy Adventure](https://opengameart.org/content/happy-adventure-loop), [Midnight Cruiser](https://opengameart.org/content/midnight-cruiser) | CC0 | indirildi, dinlenmedi |
| Kanit yazı tipi | [Google Fonts](https://github.com/google/fonts/tree/main/ofl/kanit) | OFL | indirildi, Türkçe harfleri denetlendi |
| Spiker sesi, Türkçe ve İngilizce 21'er replik | [ElevenLabs](https://elevenlabs.io) v4, "Adrian Vale" sesi, kullanıcı üretti | ücretsiz planda ticari kullanım yok, kaynak gösterilir | depoda |
| Top sesleri (`top_at`, `top_vur`, `top_sek`) | `dublaj_uret.py` kendisi üretir | bizim | depoda |

Müzik yedekleri (hepsi CC0): [Funky House](https://opengameart.org/content/funky-house), [The Rush](https://opengameart.org/content/the-rush), [Funked Up](https://opengameart.org/content/funked-up). Google Drive'daki asıl yaratık klasörü indirme sınırına takılıyor, OpenGameArt kopyası kullanıldı. "Pokémon" adı, top tasarımı ve sesleri kullanılmaz, yakalama topu kendi tasarımımız (turkuaz kristal, altın halkalar).

## Koda bakılacak repolar (kopyalamadan önce lisansına bak)

| Repo | Ne için |
|---|---|
| [KenneyNL/Starter-Kit-Racing](https://github.com/KenneyNL/Starter-Kit-Racing) `scripts/vehicle.gd` | Araba hissi: gövde yatması, ön teker, motor sesi perdesi, patinaj izi |
| [SebLague/Path-Creator](https://github.com/SebLague/Path-Creator) (MIT) | Yol ağı ve yay uzunluğu. Bizimki zaten eşit aralıklı nokta, eklemek gerekmez |
| [IronWarrior/UnityToonShader](https://github.com/IronWarrior/UnityToonShader) (Unlicense), [Cyanilux/URP_ShaderGraphCustomLighting](https://github.com/Cyanilux/URP_ShaderGraphCustomLighting) (MIT) | Toon gölgelendirme örneği |

## Skill'ler (metin olarak okunur, kurulması şart değil)

| Skill | Ne zaman aç |
|---|---|
| [Unity-Technologies/skills](https://github.com/Unity-Technologies/skills) `craft-game-floors`, `create-ui`, `validate-urp-render-graph` | 1. ve 4. aşama öncesi |
| [awesome-gamedev-agent-skills](https://github.com/gamedev-skills/awesome-gamedev-agent-skills) (Apache-2.0) `game-feel`, `game-ui-ux` | 4. aşama. His tablosundaki katmanlar buradan |
| [m4bwav/game-juice](https://github.com/m4bwav/game-juice) (MIT) | 4. aşama, denetim listesi |
| `frontend-design` (kurulu) | Arayüz ekranları öncesi |

## Araştırmadan tasarıma giren bulgular

- **Pisti sürerek çizmek çalışan bir yöntem.** Mario Kart Live'da pist, oyuncu kapılardan bir tur atınca oluşur, zamana karşı turda en iyi sürenin hayaleti çıkar ([Nintendo](https://en-americas-support.nintendo.com/app/answers/detail/a_id/53131/), [MarioWiki](https://www.mariowiki.com/MKL)).
- **Ondan alınan ders:** geniş boş zemin istemesi ve kontrolü elden alan etkiler eleştirilmiş ([GameSpot](https://www.gamespot.com/reviews/mario-kart-live-home-circuit-review-making-tracks/1900-6417584/), [Twinfinite](https://twinfinite.net/2020/10/mario-kart-live-home-circuit-review-living-room-racing/)). Bu yüzden silah ve rüzgâr yok, 2,4 × 1,8 m pist yetiyor.
- **Rakibin gizlice hızlanması fark edilirse oyuncu aldatılmış hisseder** ([gamedeveloper](https://gamedeveloper.com/design/rubber-banding-as-a-design-requirement)). Denge ±%6, son 5 m'de kapalı.
- **Stantta:** çekici gösteri ekranı, görünen skor tablosu, kendiliğinden başa dönme ([gamedeveloper](https://gamedeveloper.com/business/how-to-make-people-play-your-game-during-a-convention)).
- **Uzaktan sürüşte 170 ms üstü gecikme kontrolü bozuyor** ([arXiv 2409.09921](https://arxiv.org/pdf/2409.09921.pdf)). Bizde 152-163 ms. Bu yüzden yolu robot tutar, bakış ve gövde ekranda gecikmesiz tepki verir.
- **Kızaklı robotta dönüş zemine göre değişir, ölçerek ayarlamak olağan yol** ([ICRA 2019](https://amrl.cs.umass.edu/papers/icra2019_skid_steer_kinematics.pdf)).

### Akıcı görüntü ve hız hissi (17 Ara gece araması)

Aşağıdakiler yayımlanan sonuçlardır. Bizim ölçümümüz ayrı, 2. belgenin 8. bölümünde.

- **Bakışı robotun dönüşünden ayırmak mide bulantısını azaltıyor ve tercih ediliyor** ([arXiv 2201.02392](https://arxiv.org/pdf/2201.02392)). Gerçek 360° görüntüyle de denendi, 32-36 kişi, başlıkla ([arXiv 2509.26439](https://arxiv.org/pdf/2509.26439)). Bizde telefon ekranı var, etki daha küçük olabilir.
- **Uzaktan araçta son kareyi perspektifle kaydırıp gecikmeyi gizlemek** çalışan bir yöntem ([arXiv 2211.11918](https://arxiv.org/pdf/2211.11918)). Atlanan kareleri tahminle doldurma: [arXiv 2409.09921](https://arxiv.org/html/2409.09921v1). Aynı fikrin oyundaki hâli: [NVIDIA Latewarp](https://research.nvidia.com/sites/default/files/pubs/2020-07_Post-Render-Warp-with/HPG_2020_Latewarp_AuthorVersion_0.pdf).
- **Ekran sarsıntısı ve sallanan kamera rahatsız eder, kapatılabilmeli ya da hiç olmamalı** ([Xbox erişilebilirlik 117](https://learn.microsoft.com/en-us/gaming/accessibility/xbox-accessibility-guidelines/117)).
- **Hız hissini yol kenarından geçen şeylerin sıklığı, yerin akışından daha çok büyütüyor** ([Larish ve Flach 1990](https://corescholar.libraries.wright.edu/psychology/367)). Geniş görüş açısı hızı büyütür, güçlü bulanıklık tersine azaltır ([Holm vd. 2017](https://eudl.eu/doi/10.1007/978-3-319-55834-9_14)).
- **BattleKart** aynı fikri gerçek kartla yapıyor: yere yansıtılan pist, altın ve engel, 15 dakikalık oturumlar ([battlekart.com](https://www.battlekart.com)). Demek ki gerçek araç ve sanal pist birlikte eğlenceli bulunuyor.
