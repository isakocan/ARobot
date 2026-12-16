# Tılsım madalyonu

Son güncelleme: 16 Aralık 2026. 14 Aralık'taki gümüş, ateşli madalyonun yerine geçti.

## Görünüş
Şirketin saha operatörlerine verdiği eskimiş pirinç rozet, robotun önünde zincirle asılı durur. Koyu mineli yüzünde ofis afişindeki sinyal kulesi, ortasında dikey gözbebekli cam bir göz var. Çerçevedeki beş perçin beş enerjiyi anlatır.

| Durum | Görünen |
|---|---|
| Uzak, sakin | Göz hafif kehribar, dalgalar sönük |
| Yaklaştıkça | Üç cam dalga içten dışa sırayla yanar |
| Çok yakın | Üç dalga da yanar, madalyon titrer |
| Tehlike | Kızıl |
| Saklanırken | Turkuaz |
| Parazit | Solgun, kırpışan ışık |

Robot hızlanınca ve dönünce zincirinde sallanır.

## Dosyalar
| Dosya | Ne |
|---|---|
| `tools/gorsel_pilot/tilsim/pirinc/madalyon_yap.py` | Modeli ve dokuları Blender ile baştan üretir |
| `unity/Assets/_Project/Art/Modeller/Esyalar/tilsim_madalyon.*` | Model, malzeme, renk dokusu ve ışıma dokusu (göz ile üç dalga ayrı kanalda) |
| `unity/Assets/_Project/Shaders/StillhouseTilsimMadalyon.shader` | Dört ışığı ayrı ayrı açıp kısan malzeme |
| `unity/Assets/_Project/Scripts/Stillhouse/Uygulama/TilsimMadalyon.cs` | Renk, sallanma ve titreme |
| `unity/Assets/_Project/Tests/PlayMode/TilsimTests.cs` | Testler |

## Yeniden üretme
`blender -b -P tools/gorsel_pilot/tilsim/pirinc/madalyon_yap.py`, ardından sahne kurucusuyla derleme. Bütün hâlleri görmek için `pwsh -File tools/oyun_deneme/oyna.ps1 -mod huylar` (`madalyon_*.png`).

Eski gümüş sürümün üretim dosyaları `tools/gorsel_pilot/tilsim/` içinde durur, oyunda kullanılmaz.
