# Jetson tarafı

Bağlantı: bilgisayarda `ssh jetson` (kullanıcı `bs`, `jetson.local`, port 443; anahtar `~/.ssh/id_ed25519`).

## Tek seferlik kurulum

```bash
scp -r robot/jetson/kurulum.sh robot/jetson/robot_paneli jetson:~/kurulum/
ssh -t jetson 'sudo bash ~/kurulum/kurulum.sh'
```

Kurar: `python3-serial`, `v4l-utils`, `x11vnc`; `bs` → `dialout`; robot paneli (`robot-paneli`); monitörsüz 1920x1080 masaüstü; VNC (`uzak-masaustu`, yalnızca localhost). Gerekirse sonunda yeniden başlatır.
`arduino-cli` (1.5.1, `arduino:avr`) `~/.local/bin` içinde, sudo gerekmez.

## Robot paneli (`robot_paneli/`)

Arayüzü uygulamada (menü › ROBOT); robot tarafında yalnızca JSON API (`/api/*`) var, `http://<robot>/` kısa bir yönlendirme metni döner. İki işi var: Wi-Fi kurulumu ve güç.

- **Yalnız 2,4 GHz (karar, kullanıcı, 14 Ara):** robot hiçbir ağda 5 GHz kullanmaz, uzaklaşınca çekmiyor. 5 GHz yayınları listede görünmez.
- Açılışta kayıtlı ağlar denenir. Kayıtlı ağ görünüyor ama bağlanılamıyorsa (okulun noktaları açılışta "dolu" diye reddediyor) bir kez daha baştan denenir. 15 sn'de bağlanamazsa beklemeden kurulum ağı açılır, orada 45 sn kimse yoksa kayıtlı ağlar yine denenir. Kurulum ağı: `Robot-XXXX`. XXXX, Wi-Fi kartının MAC adresinin son 4 hanesi, şifre `/etc/robot/kurulum_agi.json`.
- Kurulum ağına giren cihazda tarayıcı kendiliğinden açılmaz (14 Ara), ağ uygulamadan seçilir.
- O ağa giren telefonda uygulama menü › ROBOT'tan ağ seçilip şifre yazılır; robot geçer ve o ağı en öncelikli yapar. Olmazsa kurulum ağını hata mesajıyla geri açar.
- Kurulum ağında 5 dk kimse yoksa kayıtlı ağlar yeniden denenir.
- Robot bir ağdayken "kurulum moduna al" ile başka ağa geçirilir.
- Giriş sayfası isteyen ağlarda (Yıldız EDUROAM, FortiGate) uygulamada "Ağ girişi" çıkar. Bilgiler `/etc/robot/ag_girisleri.json` içinde (yalnızca root); robot oturum düşünce kendisi yeniden girer.
- Bağlıyken panel internet durumunu anlık gösterir: var / giriş bekleniyor / yok, ne kadardır böyle olduğu, son 10 dakikanın renkli şeridi ve "geldi / gitti" listesi (ne kadar kesik kaldığıyla). İnternet varken 10 sn'de, yokken 3 sn'de bir kontrol edilir.
- **Kapatma:** pilin şalterini kapatmadan önce uygulamada menü › ROBOT'tan **Kapat**. Uygulama, robot cevap vermeyi bırakınca 15 sn daha bekleyip "Robot kapandı" der; güç ondan sonra kesilir.
- Günlük: `ssh jetson 'journalctl -u robot-paneli -n 50'`

## Sürüş köprüsü (`surus_koprusu/`)

Asıl sürüş uygulaması Unity'de (`unity/Assets/_Project/Scenes/RealRobot.unity`): köprünün **UDP 8081** kanalıyla konuşur (50 ms'de bir "istenen durum" paketi, robotu kendisi bulur: `{"t":"bul"}` yayınına köprü cevap verir). Görüntü şimdilik `/goruntu.mjpg`'den.

Yedek olarak tarayıcıda `http://<robot>:8080`: canlı 360° görüntü, vitesli sürüş, kokpit, yan aynalar, ışık/selektör/dörtlü, korna, motor sesi, melodiler. Kısayollar sayfada `?` düğmesinde. Nasıl çalıştığı ve sayıların gerekçesi: `docs/robot-teknik-notlar.md`; güncel durum ve sıradaki işler: `docs/guncel-durum.md`.

- `surus_koprusu.py`: Arduino (seri), kamera (GStreamer: JPEG + donanım H.264), web sunucusu.
- `websoket.py`: küçük WebSocket sunucusu. `/kontrol` sürüş komutları ve durum, `/goruntu-h264` görüntü.
- `surus.html`: sayfa. 360° düzeltme gölgelendiricide; lens ölçüleri `tools/lens_ayarla.py` ile kameranın karelerinden hesaplandı.
- Kamera takılış açısı sayfadaki ayarlardan düzeltilir, `~/.config/robot/kamera_ayari.json` içine kaydedilir.

Kullanıcı servisi, sudo gerekmez (bs otomatik giriş yaptığı için açılışta başlar):

```bash
scp -r robot/jetson/surus_koprusu jetson:~/robot/
ssh jetson 'mkdir -p ~/.config/systemd/user && cp ~/robot/surus_koprusu/surus-koprusu.service ~/.config/systemd/user/ && systemctl --user daemon-reload && systemctl --user enable --now surus-koprusu'
```

Günlük: `ssh jetson 'journalctl --user -u surus-koprusu -n 50'`

Arduino tarafı: `robot/arduino/robot_kontrol` (seri 115200). Jetson üzerinden yükleme:
`ssh jetson '~/.local/bin/arduino-cli compile --upload -p /dev/ttyACM0 --fqbn arduino:avr:uno ~/robot/arduino/robot_kontrol'`
(Yüklerken köprü servisi seri portu tutuyorsa önce `systemctl --user stop surus-koprusu`.)

## Jetson ekranı

Masaüstündeki **Jetson Ekranı** kısayolu (`tools/jetson_ekrani.ps1`): SSH tüneli açar, TigerVNC ile bağlanır.

Masaüstü arayüzü RAM ve işlemci yer; gerek yoksa kapatılabilir (`araclar/ekran_modu.sh`):

```bash
ssh -t jetson "sudo bash ~/robot/araclar/ekran_modu.sh terminal"   # arayüzsüz; köprü yine açılışta başlar
ssh -t jetson "sudo bash ~/robot/araclar/ekran_modu.sh masaustu"   # geri al (Jetson Ekranı için gerekli)
```

## Robotu bulma

Okul ağında `jetson.local` çalışmaz. `tools/robotu_bul.ps1` önce bu adı dener, olmazsa alt ağı tarayıp robotu panelinden tanır ve adresi `~/.ssh/config` içindeki `Host jetson` kaydına yazar (`HostKeyAlias` sayesinde anahtar doğrulaması bozulmaz). Jetson Ekranı da önce bunu çalıştırır.
