using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace HizliOyun
{
    /// <summary>
    /// Ekrandaki yazıların İngilizcesi. Kod Türkçe yazar, bütün yazılar Parca.Yazi ve Parca.Yaz'dan geçerken burada çevrilir.
    /// Yeni bir yazı eklenince karşılığı buraya da eklenir. Denemede karşılığı olmayanlar günlüğe düşer (Eksik).
    /// </summary>
    public static class Dil
    {
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        static readonly Dictionary<string, string> S = new Dictionary<string, string>
        {
            // ana ekran, ad, sonuç
            { "MİNİ PİST", "MINI PIST" }, { "AYARLAR", "SETTINGS" }, { "PİST KUR", "NEW TRACK" }, { "Odayı turla, pistin yerden yükselsin", "Drive around, your track rises up" },
            { "SAFARI", "SAFARI" }, { "TR", "TR" }, { "EN", "EN" }, { "Topu at, yakaladığın sürücün olsun", "Throw the ball, catch your new driver" }, { "GARAJ", "GARAGE" }, { "YARIŞ", "RACE" }, { "Rakipleri ve pist rekorunu geç", "Beat the rivals and the record" },
            { "EN HIZLILAR", "FASTEST" }, { "Henüz kimse yarışmadı. İlk sen ol.", "No one has raced yet. Be the first." }, { "ADIN NE?", "YOUR NAME?" }, { "Sürücünü seç", "Choose your driver" },
            { "BAŞLA", "START" }, { "BAŞLAT", "START" }, { "GERİ", "BACK" }, { "BİRLİKTE OYNA", "PLAY TOGETHER" }, { "Boş yer", "Free spot" }, { "Arkadaşın aynı Wi-Fi'da\noyunu açıp KATIL'a bassın", "Your friend opens the game\non this Wi-Fi and taps JOIN" }, { "ODA AÇ", "HOST ROOM" }, { "KATIL", "JOIN" }, { "ODAYA KATIL", "JOIN ROOM" }, { "ÇOKLU YARIŞ", "MULTIPLAYER" }, { "ÇOKLU SAFARI", "MULTIPLAYER SAFARI" }, { "ÇOKLU SERBEST", "MULTIPLAYER FREE DRIVE" }, { "ÇAYIR", "MEADOW" }, { "ŞEHİR", "CITY" }, { "UZAY", "SPACE" }, { "DENİZ", "SEA" }, { "LAV", "LAVA" }, { "YARIŞI BAŞLAT", "START RACE" }, { "Gerçek robot", "Real robot" }, { "Sanal araba", "Virtual car" }, { "Başlaması bekleniyor", "Waiting for host" }, { "Oyuncu bekleniyor", "Waiting for player" }, { "Odaya bağlanılıyor", "Joining room" }, { "Oda kapandı", "Room closed" }, { "Odaya bağlanılamadı", "Could not join room" }, { "Oda açılamadı", "Could not host room" }, { "Robot başka cihazda", "Robot in use" }, { "Oda dolu", "Room is full" }, { "Yarış sürüyor", "Race in progress" }, { "Adın", "Your name" }, { "Yeni oyuncu", "New player" }, { "DEVAM", "CONTINUE" }, { "TEKRAR", "AGAIN" }, { "SIRADAKİ", "NEXT" }, { "KAPAT", "CLOSE" },
            { "Pist rekoru senin", "You hold the track record" }, { "Herkesi geçtin", "You beat everyone" }, { "Bir daha dene, yetişirsin", "Try again, you can catch up" },
            { "Süre", "Time" }, { "En iyi tur", "Best lap" }, { "yok", "none" }, { "Altın", "Coins" }, { "Para", "Money" }, { "kayıt", "ghost" }, { "Sen", "You" }, { "OYNAMAK İÇİN DOKUN", "TOUCH TO PLAY" },
            { "BU SEFER OLMADI", "NOT THIS TIME" }, { "Etrafa bak, halka küçülünce topu at.", "Look around, throw when the ring shrinks." }, { "EN İYİLER", "BEST" }, { "ÖDÜLÜNÜ SEÇ", "CHOOSE YOUR PRIZE" }, { "SENİN OLDU", "IT'S YOURS" },
            // garaj
            { "ARABA", "CAR" }, { "SÜRÜCÜ", "DRIVER" }, { "İZ", "TRAIL" }, { "NEON", "NEON" }, { "ŞAPKA", "HAT" }, { "TOP", "BALL" }, { "Voleybol", "Volleyball" }, { "Futbol", "Football" }, { "Basketbol", "Basketball" }, { "Tenis", "Tennis" }, { "Plaj Topu", "Beach ball" }, { "Karpuz", "Watermelon" }, { "Bilardo", "Eight ball" }, { "Gezegen", "Planet" }, { "Disko", "Disco" }, { "Lav", "Lava" }, { "KORNA", "HORN" },
            { "Kırmızı", "Red" }, { "Yeşil", "Green" }, { "Mor", "Purple" }, { "Sarı", "Yellow" }, { "Motosiklet", "Motorcycle" }, { "Pembe", "Pink" }, { "Buz", "Ice" }, { "Gece", "Night" }, { "Gece Motoru", "Night Bike" }, { "Altın Araba", "Golden Car" }, { "Neonsuz", "No neon" }, { "Mavi", "Blue" },
            { "Baloncuk", "Bubbles" }, { "Kar", "Snow" }, { "Nota", "Music" }, { "Şimşek", "Lightning" }, { "Alev", "Flame" }, { "Kovboy", "Cowboy" }, { "Silindir", "Top hat" }, { "Viking", "Viking" }, { "Sihirbaz", "Wizard" }, { "Hale", "Halo" },
            { "Penguen", "Penguin" }, { "Yarasa", "Bat" }, { "Geyik", "Deer" }, { "Fidan", "Sapling" }, { "Kurukafa", "Skull" }, { "Hortlak", "Ghost" }, { "Ahtapot", "Octopus" },
            { "Duman", "Smoke" }, { "Yıldız", "Star" }, { "Kalp", "Heart" }, { "Konfeti", "Confetti" }, { "Gökkuşağı", "Rainbow" },
            { "Şapkasız", "No hat" }, { "Koni", "Cone" }, { "Parti", "Party" }, { "Pervane", "Propeller" }, { "Taç", "Crown" },
            { "Düz korna", "Plain horn" }, { "Ezgi 1", "Tune 1" }, { "Ezgi 2", "Tune 2" }, { "Ezgi 3", "Tune 3" }, { "Fiesta", "Fiesta" }, { "YOK", "NONE" }, { "BİP", "BEEP" }, { "DO RE", "DO RE" }, { "Mİ FA", "MI FA" }, { "SOL LA", "SOL LA" }, { "TA TA", "TA TA" },
            { "Safaride\nyakala", "Catch it\nin Safari" }, { "Rekor kır", "Break the record" }, { "Takıldı", "Equipped" }, { "Önce yakalaman gerek", "You need to catch it first" }, { "Pist rekoru sahibine", "For the record holder" }, { "Senin oldu", "It's yours" },
            // yaratıklar ve rakipler
            { "Panda", "Panda" }, { "Kaktüs", "Cactus" }, { "Mantar", "Mushroom" }, { "Domuzcuk", "Piglet" }, { "Tavuk", "Chicken" }, { "Yengeç", "Crab" }, { "Uzaylı", "Alien" }, { "Yeşil Cin", "Green Imp" }, { "Arı", "Bee" },
            { "Uzun Uzaylı", "Tall Alien" }, { "Tekgöz", "Cyclops" }, { "Kızıl Cin", "Red Imp" }, { "Yeti", "Yeti" }, { "Altın Ejder", "Golden Dragon" }, { "Turbo", "Turbo" }, { "Fıstık", "Peanut" },
            // sürüş
            { "GAZ", "GO" }, { "NİTRO", "NITRO" }, { "TOP AT", "THROW" }, { "BASILI TUT", "HOLD" }, { "SAĞA SOLA KAYDIR", "SLIDE LEFT AND RIGHT" }, { "◄ İLERİ DÖN", "◄ LOOK AHEAD" }, { "İLERİ DÖN ►", "LOOK AHEAD ►" }, { "İLERİ DÖN ▼", "LOOK AHEAD ▼" },
            { "BAŞLA!", "GO!" }, { "HAZIR MISIN?", "READY?" }, { "ROKET KALKIŞ!", "ROCKET START!" }, { "SÜPER DRİFT!", "SUPER DRIFT!" }, { "SÜPER TURBO!", "SUPER TURBO!" }, { "KIVILCIM!", "SPARK!" }, { "+NİTRO ŞARJ!", "+NITRO!" },
            { "SON TUR", "FINAL LAP" }, { "KAZANDIN!", "YOU WIN!" }, { "BİTTİ!", "FINISH!" }, { "DEVAM ET", "RESUME" }, { "ANA MENÜ", "MAIN MENU" },
            { "HALKA KÜÇÜLÜNCE TOPU AT", "THROW WHEN THE RING SHRINKS" }, { "Robotu bir işarete çevir", "Turn the robot to a marker" }, { "SON 15 SANİYE!", "15 SECONDS LEFT!" }, { "ALTIN EJDER SAHADA!", "GOLDEN DRAGON IS HERE!" }, { "KALKAN KIRILDI!", "SHIELD BROKEN!" }, { "AŞIRI YÜK!", "OVERLOAD!" },
            { "BİR DAHA!", "ONE MORE!" }, { "KAÇTI", "ESCAPED" }, { "ERKEN ATTIN", "TOO EARLY" }, { "SÜRE DOLDU", "TIME'S UP" },
            // keşif
            { "BURADAN BAŞLA", "START HERE" }, { "BAŞTAN", "RESTART" }, { "Baştan", "Restart" }, { "PİST HAZIR", "TRACK READY" }, { "Robotu başlamak istediğin yere sür", "Drive to your starting spot" }, { "Düz pist! Aynı yoldan kapıya dön", "Straight track! Drive back to the gate" },
            { "Altın kapıya dön, pist açılsın!", "Return to the golden gate!" }, { "Odada bir tur at, kapıya dön", "Drive a lap and return to the gate" }, { "Başladığın yere dön", "Return to where you started" }, { "Pist çok kısa", "Track is too short" }, { "Pist çok uzun", "Track is too long" },
            { "Yol çok dar, biraz daha açık geç", "Too narrow, take a wider path" }, { "İşarete çok yakın, biraz açıktan geç", "Too close to a marker, take a wider path" }, { "İşarete çok yakınsın, biraz açıl", "Too close to a marker, steer away" }, { "Yol çok uzadı, kapıya dön", "Too long, return to the gate" },
            // serbest sürüş
            { "SERBEST", "FREE DRIVE" }, { "Odada bir tur at, pistin çıksın", "Drive a lap, your track appears" }, { "Topu at, yakaladığın senin olsun", "Throw the ball, keep your catch" }, { "Gez, odan parka dönsün", "Turn your room into a park" }, { "BİTİR", "FINISH" },
            { "Yere dokun, orada çiçek açsın", "Tap the floor to grow flowers" }, { "HEPSİ PATLADI!", "ALL POPPED!" }, { "STRIKE!", "STRIKE!" }, { "GOL!", "GOAL!" }, { "HOPPA!", "WHEEE!" }, { "HEPSİNİ TOPLADIN!", "GOT THEM ALL!" }, { "ARKADAŞIN OLDU!", "NEW FRIEND!" }, { "SÜRÜ TAMAM! +200", "HERD COMPLETE! +200" },
            // sürpriz kutuları ve başlangıca giriş
            { "MIKNATIS!", "MAGNET!" }, { "KALKAN!", "SHIELD!" }, { "TURBO!", "TURBO!" }, { "TOP ATILDI!", "BALL AWAY!" }, { "ALTIN YAĞMURU!", "COIN RAIN!" }, { "TAM İSABET!", "DIRECT HIT!" }, { "KALKAN KORUDU!", "SHIELD SAVED YOU!" }, { "HAVAİ FİŞEK!", "FIREWORKS!" }, { "ALTIN PATLAMASI!", "COIN BLAST!" }, { "DANS ZAMANI!", "DANCE TIME!" }, { "BALONLAR!", "BALLOONS!" }, { "GAZ'ı basılı tut, robot çizgiye giriyor", "Hold GO, the robot is lining up" }, { "Önün kapalı, robotun önünü aç", "Path blocked, clear the way" },
            // robot durumu
            { "Robot bağlantısı zayıf", "Weak robot connection" }, { "Önün kapalı, yana dön", "Path blocked, turn aside" }, { "Önün kapalı, robotu çevir", "Path blocked, turn the robot" }, { "Önün kapalı", "Path blocked" }, { "İşaret aranıyor", "Looking for a marker" }, { "İşaret aranıyor, gazla çevir", "Looking for a marker, hold GO to turn" },
            { "İşaret bulundu", "Marker found" }, { "Oyun durdu. Robotu bir işarete çevir", "Paused. Turn the robot towards a marker" }, { "Titreşim", "Vibration" }, { "Kayıt (görüntü ve komutlar)", "Recording (video and controls)" }, { "İşaretleri göremiyorum, birine yaklaş", "No markers in sight, move closer to one" }, { "Robot aranıyor", "Looking for the robot" }, { "Robot sinyali zayıf", "Weak robot signal" }, { "Robot bağlı, kamera açılıyor", "Robot connected, camera starting" },
            { "Robot bağlı, bir işarete bakmalı", "Robot connected, it must see a marker" }, { "Gaza bas, çubukla bir işarete çevir", "Hold GO and steer towards a marker" }, { "Robot bulunamadı: aynı Wi-Fi'da mı, açık mı? tekrar aranacak", "Robot not found. Is it on, on the same Wi-Fi? Will retry" },
            // ayarlar
            { "GENEL", "GENERAL" }, { "SÜRÜŞ", "DRIVING" }, { "ROBOT", "ROBOT" }, { "SIFIRLA", "RESET" }, { "Dil", "Language" }, { "Türkçe", "Türkçe" }, { "English", "English" }, { "Kamera görüntüsü", "Camera picture" }, { "Doğal", "Natural" }, { "Parmakla bakma hızı", "Swipe look speed" },
            { "Oyuncuları sil", "Delete the players" }, { "Ayarları sıfırla", "Reset the settings" }, { "Her şeyi sıfırla", "Reset everything" }, { "Emin misin? Sıfırlamak için yeniden bas", "Are you sure? Press again to reset" }, { "Oyuncular silindi.", "Players deleted." }, { "Ayarlar ilk hâline döndü.", "Settings are back to default." }, { "Her şey sıfırlandı.", "Everything was reset." },
            { "Yarış süreleri, kayıtlı rakipler ve safari skorları silinir.", "Race times, ghosts and safari scores will be deleted." }, { "Oyuncu adları, paraları ve aldıkları eşyalar silinir. Skorlar kalır.", "Player names, coins and items will be deleted. Scores stay." }, { "Çizdiğin pist silinir, oynamak için yenisini çizersin.", "Your track will be deleted, you draw a new one to play." }, { "Ses, görüntü, zorluk ve sürüş ayarları ilk hâline döner.", "Sound, picture, difficulty and driving settings go back to default." }, { "Skorlar, oyuncular, pist ve ayarlar sıfırlanır. Robot bağlantısı kalır.", "Scores, players, track and settings will be reset. The robot connection stays." }, { "Silinen geri gelmez. Basınca önce sorar.", "Deleted things cannot be restored. It asks first." },
            { "Ses", "Sound" }, { "Müzik", "Music" }, { "Kısık", "Low" }, { "ROBOT VE PİST", "ROBOT AND TRACK" }, { "Jiroskop", "Gyroscope" }, { "Jiroskop Hassasiyeti", "Gyroscope sensitivity" }, { "Jiroskop Yönü", "Gyroscope direction" }, { "Dokunma Hızı", "Touch speed" }, { "Kamera Filtresi", "Camera filter" },
            { "Spiker Seslendirmesi", "Announcer" }, { "Zorluk", "Difficulty" }, { "Pist Teması", "Track theme" }, { "Doğal Net", "Natural" }, { "Canlı", "Vivid" }, { "Ham", "Raw" }, { "Kolay", "Easy" }, { "Orta", "Medium" }, { "Zor", "Hard" },
            { "Yavaş", "Slow" }, { "Hızlı", "Fast" }, { "En hızlı", "Fastest" }, { "Telefon hareketi", "Phone motion" }, { "Etrafa bak", "Look around" }, { "Direksiyon", "Steering" }, { "Görüş", "View" }, { "Araba önde", "Car in front" }, { "Direksiyon başında", "Driver seat" }, { "TELEFONU SAĞA SOLA ÇEVİR", "TILT THE PHONE LEFT AND RIGHT" }, { "YILDIZ!", "STAR!" }, { "Çevirme hızı", "Turning speed" }, { "Çevirme yönü", "Turning direction" }, { "Kaydırma hızı", "Swipe speed" }, { "Spiker", "Announcer" }, { "Görüntü", "Picture" }, { "Net", "Clear" }, { "Oyunu kaydet", "Record the game" }, { "Pist görünümü", "Track look" }, { "Pisti sil", "Delete the track" }, { "Pisti kontrol et", "Check the track" }, { "Robotun dönüşünü ayarla", "Tune robot turning" }, { "Skorları sil", "Delete the scores" }, { "Yaratığa yaklaş, sana katılsın", "Drive up to a creature, it joins you" }, { "ARKADAŞLAR", "FRIENDS" }, { "Ters", "Inverted" }, { "Normal", "Normal" }, { "Açık", "On" }, { "Kapalı", "Off" }, { "Gece Neon", "Night neon" }, { "Gündüz", "Day" },
            { "Robot", "Robot" }, { "Gerçek", "Real" }, { "Sanal", "Virtual" }, { "Robota bağlan", "Connect to the robot" }, { "Pisti yeniden çiz", "Redraw the track" }, { "Pisti çiz", "Draw the track" }, { "Pisti ve işaretleri sıfırla", "Reset track and markers" },
            { "Emin misin? Silmek için yeniden bas", "Are you sure? Press again to delete" }, { "Isınma turu ve işaret denetimi", "Warm-up lap and marker check" }, { "Dönüş ayarı (40 sn, 1,5 m boş yer)", "Turn calibration (40 s, 1.5 m free space)" }, { "Skorları ve hayaletleri sil", "Delete scores and ghosts" },
            { "Pist ve işaretler silindi. Yeni pist çizebilirsin.", "Track and markers deleted. You can draw a new one." }, { "Skorlar silindi.", "Scores deleted." }, { "Pist yok.", "No track." }, { "Pist hazır.", "Track ready." }, { "Sanal robot. Gerçek robot aranmıyor.", "Virtual robot. Not looking for the real one." },
            { "Dönüş ayarı olmadı, robot yeterince dönmedi. Eski değer kaldı.", "Calibration failed, the robot did not turn enough. Old value kept." }, { "Dönüş ayarı olmadı, ölçüm tutarsız. Eski değer kaldı.", "Calibration failed, inconsistent readings. Old value kept." },
            { "Robotu kapat", "Shut down the robot" }, { "Emin misin? Kapatmak için yeniden bas", "Are you sure? Press again to shut down" }, { "Robota kapan deniyor", "Telling the robot to shut down" },
            { "Robot kapanıyor. 10 saniye sonra şalteri kapatabilirsin.", "The robot is shutting down. You can switch it off in 10 seconds." },
            // bağlanma
            { "ROBOTA BAĞLAN", "CONNECT TO THE ROBOT" }, { "ROBOTUN KENDİ AĞI", "ROBOT'S OWN NETWORK" }, { "TELEFONUN İNTERNETİ", "PHONE HOTSPOT" }, { "EV WI-FI'I", "HOME WI-FI" },
            { "İnternet gerekmez, her yerde çalışır", "No internet needed, works anywhere" }, { "Telefonun Wi-Fi'ı kapalıyken", "When the phone's Wi-Fi is off" }, { "İkisi de aynı Wi-Fi'da", "Both on the same Wi-Fi" },
            { "Robot kendi Wi-Fi'ını açar, sen ona bağlanırsın. İnternet gerekmez.", "The robot opens its own Wi-Fi and you join it. No internet needed." }, { "İnternet paylaşımının adını ve şifresini yaz. Paylaşım 2,4 GHz olmalı. Bir kez yeter.", "Type your hotspot name and password. It must be 2.4 GHz. Only needed once." },
            { "Robotun ağ şifresi", "Robot network password" }, { "Paylaşım şifresi", "Hotspot password" }, { "Paylaşımın adı", "Hotspot name" }, { "GÖSTER", "SHOW" }, { "GİZLE", "HIDE" }, { "ADI YAZ", "TYPE THE NAME" },
            { "Robotun ağındasın, sürebilirsin.", "You are on the robot's network, ready to drive." }, { "Robot kendi ağını açıyor", "The robot is opening its network" }, { "Robotun ağı aranıyor", "Looking for the robot's network" }, { "Robotun ağı koptu.", "Lost the robot's network." },
            { "Bu bilgisayarı Robot- ile başlayan ağa bağla, oyun robotu kendisi bulur.", "Connect this computer to the network starting with Robot-, the game finds the robot." }, { "Telefonun Wi-Fi ayarından Robot- ile başlayan ağa bağlan, oyun robotu kendisi bulur.", "In the phone's Wi-Fi settings join the network starting with Robot-, the game finds the robot." },
            { "Robotun ağına girilemedi. Robot açık mı, şifre doğru mu?", "Could not join the robot's network. Is it on, is the password right?" }, { "Robot telefonunun internetinde, sürebilirsin.", "The robot is on your hotspot, ready to drive." }, { "Robota öğretiliyor", "Teaching the robot" },
            { "Paylaşımı aç. Robot onu bir kez öğrendiyse kendisi bağlanır, öğrenmediyse önce robotun kendi ağına bağlan.", "Turn on the hotspot. If the robot already knows it, it joins by itself. If not, join the robot's own network first." },
            { "Şimdi internet paylaşımını aç. Robot bir dakika içinde bağlanır.", "Now turn on the hotspot. The robot joins within a minute." }, { "Önce robotun kendi ağına bağlan, sonra ev Wi-Fi'ını seç.", "Join the robot's own network first, then choose the home Wi-Fi." },
            // Wi-Fi
            { "ROBOTUN WI-FI'I", "ROBOT WI-FI" }, { "AĞLARI TARA", "SCAN NETWORKS" }, { "TARANIYOR", "SCANNING" }, { "Wi-Fi şifresi", "Wi-Fi password" }, { "BAĞLAN", "CONNECT" }, { "Bağlı", "Connected" }, { "Kayıtlı", "Saved" }, { "Şifre", "Password" }, { "|Şifre", "|Password" },
            { "EMİN MİSİN? YENİDEN BAS", "SURE? PRESS AGAIN" }, { "ŞİFRE EN AZ 8 HARF", "MIN 8 CHARACTERS" }, { "Robot yakında Wi-Fi görmüyor. AĞLARI TARA'ya bas.", "The robot sees no Wi-Fi nearby. Press SCAN NETWORKS." }, { "Robotun ağ bilgisi okunuyor", "Reading the robot's network" }, { "Bir ağ seç", "Choose a network" },
            { "Robot seçtiğin ağa geçer. Bu cihazı da aynı ağa bağla, oyun robotu kendisi bulur.", "The robot joins the network you choose. Connect this device to it too, the game finds the robot." }, { "Bu ağ kullanıcı adı istiyor. Ev ya da telefon ağı seç.", "This network needs a user name. Choose a home or phone network." },
            { "Şifreyi yaz, sonra BAĞLAN'a bas.", "Type the password, then press CONNECT." }, { "Bu ağ şifre istemiyor. BAĞLAN'a bas.", "This network has no password. Press CONNECT." }, { "Robot bağlı değil.", "Robot not connected." }, { "Robot paneline ulaşılamadı.", "Could not reach the robot." }, { "Robot panelinin cevabı okunamadı.", "Could not read the robot's reply." },
            { "Robot bulunamadı.", "Robot not found." }, { "Ağ adı boş.", "Network name is empty." }, { "Wi-Fi şifresi 8-63 karakter olmalı.", "The Wi-Fi password must be 8-63 characters." }, { "Robot şu an başka bir ağ işlemi yapıyor.", "The robot is busy with another network task." }, { "Zaten bir ağa bağlanılıyor.", "Already connecting to a network." }, { "Robot yalnızca 2,4 GHz kullanır.", "The robot only uses 2.4 GHz." },
        };

        /// <summary>İçinde sayı ya da ad olan yazılar. Parçalar sözlükte varsa onlar da çevrilir.</summary>
        static readonly (Regex k, string y)[] Kalip =
        {
            K(@"(\d+\. )?(?:Misafir|MİSAFİR) (\d+)", "{0}Guest {1}"), K(@"KATIL · (.+)", "JOIN · {0}"), K(@"ODAYA KATIL · (.+)", "JOIN ROOM · {0}"), K(@"(.+) YAKALADI!", "{0} CAUGHT IT!"), K(@"(\d+) / (\d+)", "{0} / {1}"), K(@"TUR (\d+) / (\d+)", "LAP {0} / {1}"), K(@"TUR (\d+)", "LAP {0}"), K(@"(.+) ([\d.,]+) sn önde", "{0} {1} s ahead"), K(@"(.+) ([\d.,]+) sn geride", "{0} {1} s behind"), K(@"(.+) GEÇİLDİ", "{0} PASSED"),
            K(@"(\d+) paran var", "You have {0} coins"), K(@"(\d+) LOBUT", "{0} PINS"), K(@"\+(\d+) PARA", "+{0} MONEY"), K(@"(\d+) YARATIK", "{0} CAUGHT"), K(@"HEPSİ SENİN, \+(\d+) PARA", "ALL YOURS, +{0} MONEY"), K(@"Tekrar hoş geldin\. (\d+) paran var\.", "Welcome back. You have {0} money."), K(@"(\d+) para eksik", "{0} more money needed"), K(@"MÜKEMMEL \+(\d+)", "PERFECT +{0}"), K(@"(.+) · 2 TOP", "{0} · 2 HITS"),
            K(@"Pisti çiziyorsun, ([\d.,]+) m", "Drawing the track, {0} m"), K(@"İşaret (\d+) bulundu", "Marker {0} found"), K(@"Robot bağlı, (\d+) numaralı işarete bakmalı", "Robot connected, it must see marker {0}"), K(@"Gaza bas, çubukla (\d+) numaralı işarete çevir", "Hold GO and steer towards marker {0}"), K(@"Robot hazır, (\d+) işaret biliniyor", "Robot ready, {0} markers known"),
            K(@"Başlangıç çizgisine (\d+) m", "{0} m to the start line"), K(@"Isınma turu, GAZ'ı basılı tut\. %(\d+)", "Warm-up lap, hold GO. {0}%"), K(@"Dönüş ayarı, GAZ'ı basılı tut\. %(\d+)", "Turn calibration, hold GO. {0}%"), K(@"(.+)\. Pil 15,0 V altındaysa değiştir\.", "{0}. Replace the battery below 15.0 V."), K(@"Pist ([\d.,]+) m, (\d+) tur\.", "Track {0} m, {1} laps."),
            K(@"İşaret (\d+) (\d+) cm yerinden oynamış\. Pisti yeniden çiz\.", "Marker {0} moved by {1} cm. Redraw the track."), K(@"Pist hazır\. (\d+) işaret yerinde\.", "Track ready. {0} markers in place."), K(@"Dönüş ayarı tamam \((.+)\)\.", "Turn calibration done ({0})."), K(@"Dönüş ayarı tamam \((.+)\)\. Sağ ve sol %(\d+) farklı, zemine ve lastiklere bak\.", "Turn calibration done ({0}). Left and right differ by {1}%, check the floor and tires."),
            K(@"x([\d.,]+)", "x{0}"), K(@"%(\d+)", "{0}%"), K(@"Robot kendi kurulum ağında \((.*)\)\. Soldan bir ağ seç\.", "The robot is on its own setup network ({0}). Choose a network on the left."), K(@"Robot '(.*)' ağına bağlanıyor", "Robot is connecting to '{0}'"), K(@"Robot '(.*)' ağında", "Robot is on '{0}'"), K(@"Robot '(.*)' ağında, 2,4 GHz", "Robot is on '{0}', 2.4 GHz"),
            K(@"Robot '(.*)' ağında, 5 GHz\. .*", "Robot is on '{0}', 5 GHz. 2.4 GHz reaches farther, choose a 2.4 GHz network"), K(@"Robot '(.*)' ağına geçiyor", "Robot is switching to '{0}'"), K(@"Robot '(.*)' ağına geçiyor\. .*", "Robot is switching to '{0}'. Connect this device to '{0}' too, the game finds the robot."),
            K(@"“(.*)” ağına bağlanılamadı\. .*", "Could not connect to “{0}”. Check the password and try again."), K(@"“(.*)” ağında .*", "Nobody could reach the robot on “{0}”, it went back to the previous network."), K(@"Bağlanılamadı: (.*)", "Could not connect: {0}"), K(@"(.+), sürmeye devam et", "{0}, keep driving"), K(@"([^:]+): (.+)", "{0}: {1}"),
        };
        static readonly Regex Virgul = new Regex(@"(?<=\d),(?=\d)"), Oldun = new Regex(@"^(\d+)\. OLDUN$"), SiraliAd = new Regex(@"^\d+\. ");
        static readonly Dictionary<string, string> Onbellek = new Dictionary<string, string>();
        /// <summary>Denemede doluysa karşılığı bulunmayan yazılar burada toplanır.</summary>
        public static HashSet<string> Eksik;

        static Dil()
        {
            // yaratık, rakip ve eşya adları ekranda büyük harfle de yazılır
            foreach (var ad in new List<string>(S.Keys)) { string b = ad.ToUpper(Tr); if (!S.ContainsKey(b)) S[b] = S[ad].ToUpperInvariant(); }
        }

        static (Regex, string) K(string kalip, string yazi) => (new Regex("^" + kalip + "$"), yazi);

        public static string Cevir(string s)
        {
            if (!Ayarlar.Ingilizce || string.IsNullOrEmpty(s)) return s;
            if (S.TryGetValue(s, out var y) || Onbellek.TryGetValue(s, out y)) return y;
            if (Onbellek.Count > 400) Onbellek.Clear();      // saat ve sayaç yazıları birikmesin
            return Onbellek[s] = s.IndexOf('\n') >= 0 ? string.Join("\n", Array.ConvertAll(s.Split('\n'), Cevir)) : Bul(s);
        }

        static string Parcasi(string s) => S.TryGetValue(s, out var y) ? y : Virgul.Replace(s, ".");

        static string Bul(string s)
        {
            bool harf = false; foreach (char c in s) harf |= char.IsLetter(c);
            if (!harf) return s[0] == '%' ? s.Substring(1) + "%" : Virgul.Replace(s, ".");
            var o = Oldun.Match(s);
            if (o.Success) { string n = o.Groups[1].Value; return n + (n == "1" ? "ST" : n == "2" ? "ND" : n == "3" ? "RD" : "TH") + " PLACE"; }
            foreach (var (k, y) in Kalip)
            {
                var m = k.Match(s); if (!m.Success) continue;
                var p = new object[m.Groups.Count - 1];
                for (int i = 0; i < p.Length; i++) p[i] = Parcasi(m.Groups[i + 1].Value);
                return string.Format(CultureInfo.InvariantCulture, y, p);
            }
            if (!SiraliAd.IsMatch(s)) Eksik?.Add(s);
            return s;      // oyuncu adı gibi çevrilmeyecek yazılar
        }
    }
}
