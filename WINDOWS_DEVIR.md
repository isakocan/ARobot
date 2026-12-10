# Windows Geçiş ve İkinci Beyin Kurulum Notu (Geçici)

> Bu dosya yalnızca Windows bilgisayara ilk geçişte kurulumu tek seferde yapmak için geçici olarak eklendi. Kurulum bitince silebilirsin.

## 1. İkinci Beyin (Beyin) kurulumu
- **GitHub reposu (özel):** `https://github.com/isakocan/ikincibeyin.git`
- **Hedef klasör:** `%USERPROFILE%\Documents\Beyin` (kısaca `~/Documents/Beyin`)
- **Kurulum adımları (ajanın yapacağı):**
  1. `git clone https://github.com/isakocan/ikincibeyin.git "%USERPROFILE%\Documents\Beyin"`
  2. `Documents\Beyin\.kendi\README.md` ve `Documents\Beyin\.kendi\beyin_kanca.py` dosyalarını oku (Windows yol/Python uyumluluğunu kontrol et, gerekirse `python` komutuyla test et).
  3. Kurulu istemcilere kanca komutunu (`python "%USERPROFILE%\Documents\Beyin\.kendi\beyin_kanca.py" --istemci <istemci> --olay <olay>`) ekle:
     - **Antigravity:** `~/.gemini/config/hooks.json` (`SessionStart` ve `PreInvocation`)
     - **Claude Code:** `~/.claude/settings.json` (`SessionStart`)
     - **Codex:** `~/.codex/hooks.json` (`SessionStart`)
  4. Kancayı elle bir kez çalıştırıp çıktı verdiğini doğrula.
  5. Kurulum bitince bu geçici `WINDOWS_DEVIR.md` dosyasını repodan silip commit/push et.

## 2. ARobot (Stillhouse) — `main` dalında hazır olanlar
`main` dalını çektiğinde şunların hepsi otomatik gelir:
- Tüm 3B yaratıklar ve kodlu animasyonlar (`tools/gorsel_pilot/iskelet/...`)
- 21 eşya ve alet 3B modeli (`tools/gorsel_pilot/modeller_kod/`)
- 50 ses efekti ve ofis müziği (`unity/Assets/_Project/Audio/Stillhouse/`)
- Sadeleştirilmiş telefon arayüzü tasarımları ve 15 şeffaf ikon (`unity/Assets/_Project/UI/Stillhouse/`)
- Oyun çekirdeği, ses/far kontrolcüleri, derinlik + açık zemin + yumuşak çözülme + çarpışma freni Unity betikleri ve shader'ları (`unity/Assets/_Project/Scripts/` ve `Shaders/`)

## 3. GitHub'da olmayan tek büyük dosya
- Ham oda kayıtları (`veri_setleri/datasets-v1/`) büyük olduğu için git'te değil. Gerekirse `ARobot` reposunun GitHub Releases bölümündeki `datasets-v1` paketinden (`oda_15fps_gt.tar.gz`) indirip `veri_setleri/datasets-v1/` içine aç.

## 4. Windows'ta sıradaki iş
1. `unity/` klasörünü Unity'de açıp ilk derleme hataları varsa temizle.
2. Hazır 3B modelleri, sesleri, arayüzü ve derinlik/far sistemini sahnede birleştirip kayıt üstünde test et.
3. Telefonda canlı konum ve derinlik üreten köprüyü (ArUco + ucuz odometri + MiDaS LiteRT) Android/Unity tarafına bağla.
