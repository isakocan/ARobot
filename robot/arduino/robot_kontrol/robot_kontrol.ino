// Robot kontrol: Arduino Uno + Pololu Dual VNH5019 shield.
// Jetson'dan seri port (115200) ile satır satır komut alır:
//
//   M <sol> <sag>   motorlar, -255..255 (artı = ileri). 300 ms yenilenmezse motorlar durur.
//   S               motorları hemen durdur
//   L <0|1>         LED (pin 3 rölesi)
//   F               selektör: ışığı iki kez yakıp söndürür, eski hâline döner
//   H <0|1>         dörtlüler: ışık kapatılana kadar yanıp söner (L komutu da kapatır)
//   R <0|1>         ikinci röle (pin 5, şimdilik boşta)
//   K <ms> [ses]    korna, ms boyunca; ses: 0 düz (varsayılan), 1 kalın, 2 tiz, 3 titrek iki ton,
//                   4 dü-düt (kesik iki öttürme); 5 ve üstü ezgili kornalar (basınca bir kez çalar):
//                   5 havalı (basılı tuttukça; tır kornası gibi iki ton); 6 ve üstü ezgili (basınca bir kez):
//                   6 La Cucaracha, 7 Dixie, 8 Baba, 9 Ta-ta-ra-ta-ta (KORNA_EZGI)
//   B <hz> <ms>     tek ton bip
//   C <n>           n. melodiyi çal (1..MELODI_SAYISI), C 0 = sustur
//   X <n>           kısa ses efekti (EFEKTLER; EF_ sabitleri): vites, foto, kayıt, kapanış...
//   Z <0|1>         kendiliğinden çalan efektler (açılış, bağlandı, koptu); varsayılan kapalı. Alarm hep açık.
//   E <0|1>         motor sesi (hıza göre perdesi değişen uğultu)
//   V <0|1>         geri vites bipi (iki motor da geri giderken)
//   ?               durum satırını hemen gönder
//   N               nabız: köprü, bağlı bir sürücü (uygulama / sayfa) varken 250 ms'de bir gönderir
//
// Saniyede 10 kez durum satırı gönderir:
//   D <sol> <sag> <solmA> <sagmA> <ariza> <led> <melodi> <dortlu> <motorSesi> <geriBip> <sikisma>
//   sol/sag: o anki motor değeri, mA: motor akımı, ariza: 1 = sürücü arıza bildiriyor,
//   melodi: çalan melodinin numarası (0 = yok), sikisma: akım koruması devrede (1 sol, 2 sağ, 3 ikisi),
//   diğerleri 0/1
//
// Korumalar: komut 300 ms gelmezse motorlar durur; bağlantı (nabız) 1,5 sn gelmezse sesler susar, ışık söner,
// sürerken koptuysa dörtlüler yanar (bağlantı gelince ya da 1 dk sonra söner); bir motorun akımı
// o sırada uygulanan PWM'e göre hesaplanan sınırı (akimSiniriMa) 800 ms aşarsa (teker sıkıştı) iki motor 1,5 sn durdurulur.
//
// Hiçbir yerde delay() yok: loop() her turda saate bakıp sırası gelen işi yapar,
// böylece motor, LED, buzzer ve seri port birbirini bekletmez.
//
// Tek buzzer var; aynı anda birden çok ses istenirse öncelik:
//   bip > korna > efekt > melodi > geri vites bipi > motor sesi
// Kendiliğinden çalan efektler: açılışta "açılış", ilk sürücü bağlanınca / bağlantı geri gelince "bağlandı",
// bağlantı kopunca "koptu", akım koruması devreye girince "alarm".

// --- Pinler (VNH5019 shield düzeni; test edildi) ---
const uint8_t SOL_A = 2, SOL_B = 4, SOL_PWM = 9, SOL_ARIZA = 6, SOL_AKIM = A0;   // Motor 1 = sol
const uint8_t SAG_A = 7, SAG_B = 8, SAG_PWM = 10, SAG_ARIZA = 12, SAG_AKIM = A1; // Motor 2 = sag
const uint8_t LED_ROLE = 3, YEDEK_ROLE = 5, BUZZER = 11;

// Test sonuçları: ileri için B pini açılır; röleler LOW'da çeker.
const bool SOL_TERS = true, SAG_TERS = true;
const bool ROLE_ACIK = LOW;

const unsigned long KOMUT_ZAMAN_ASIMI = 300;  // ms
// Bu kadar hiç satır (nabız dahil) gelmezse bağlantı kopmuş sayılır: sesler susar (motor sesi, melodi,
// korna), ışık söner; robot son birkaç saniyede gidiyorduysa dörtlüler kendiliğinden yanar.
const unsigned long BAGLANTI_ZAMAN_ASIMI = 1500;  // ms
const unsigned long OTO_DORTLU_SURE = 60000;      // ms; kendiliğinden yanan dörtlü en çok bu kadar yanar
// Akım koruması. Sıkışma (stall) akımı PWM ile artar: 14 Kasım 2026'da sol taraf (2 motor) tekerler tutularak
// ölçüldü: PWM 90 → ~1000 mA, PWM 150 → ~1950 mA; doğrusal uyum stall_mA ≈ 15,8*PWM - 425 (PWM 255 → ~3600 mA, tahmin).
// Boşta/halıda normal akım 20-160 mA, kısa tepeler ~560 mA. Sınır = max(AKIM_ALT_SINIR_MA, 0,75 * stall_mA(PWM)).
const long AKIM_ALT_SINIR_MA = 600;
const unsigned long AKIM_SURE = 800;              // ms; kalkıştaki kısa tepe sayılmasın
const unsigned long AKIM_BEKLEME = 1500;          // ms; koruma devreye girince motorlar bu kadar durur
const unsigned long AKIM_ARALIGI = 20;            // ms; akım bu sıklıkla okunur
const unsigned long RAMPA_ADIMI_MS = 5;
const int HIZLANMA_ADIMI = 4;                  // 0 → 255 yaklaşık 320 ms (dişliler ve pil için yumuşak kalkış)
const int YAVASLAMA_ADIMI = 9;                 // 255 → 0 yaklaşık 140 ms (durmak hızlı olsun)
const uint8_t YON_BEKLEME = 16;                // adım (×5 ms = 80 ms): yön değişirken sıfırda frenli bekle
const int OLU_BOLGE = 50;                      // bunun altındaki PWM motoru döndürmüyor; 1..255 → 50..255
const unsigned long DURUM_ARALIGI = 100;       // ms
const int PWM_UST = 400;                       // Timer1 20 kHz için tepe değeri
const unsigned long SELEKTOR_ADIMI = 110;      // ms; röle mekanik, daha hızlı çevrilmez
const unsigned long DORTLU_ADIMI = 500;        // ms; dakikada 60 yanıp sönme (arabalarda 60-120)

// Ses
// Korna sesleri. Tek buzzer aynı anda iki ton çalamaz; düz tek ton kare dalga olduğu için zaten
// pürüzlüdür ve kornaya en çok benzeyendir. 3 numara eski sesimiz: iki ton 4 ms'de bir değişir.
const uint16_t KORNA_HZ[] = { 440, 330, 660 };
const uint16_t DUDUT_HZ = 740;                       // 4: dü-düt (170 ms öt, 60 ms sus, 170 ms öt, 120 ms sus)
const uint16_t KORNA_HZ_1 = 420, KORNA_HZ_2 = 500;
const uint16_t HAVALI_ALT = 330, HAVALI_HZ_1 = 466, HAVALI_HZ_2 = 554;   // 5: havalı korna
const unsigned long HAVALI_GIRIS = 60, HAVALI_ADIMI = 3;            // ms
const unsigned long KORNA_ADIMI = 4;                // ms
const uint16_t GERI_BIP_HZ = 1100;
const unsigned long GERI_BIP_YARIM = 450;            // ms çalar, ms susar
const uint16_t MOTOR_ROLANTI_HZ = 38;                // duruyorken
const uint16_t MOTOR_EN_YUKSEK_HZ = 140;             // tam güçte
const unsigned long MOTOR_TITRESIM = 30;             // ms; perde hafifçe oynar, düz vızıltı gibi durmaz

int hedefSol = 0, hedefSag = 0;   // istenen
int simdiSol = 0, simdiSag = 0;   // rampalı, motora giden
uint8_t bekleSol = 0, bekleSag = 0;  // yön değişiminde sıfırda kalan adım
bool ledAcik = false;
uint8_t selektorKalan = 0;        // kalan yak/söndür adımı
bool dortlu = false, dortluYanik = false;
bool motorSesi = false, geriBip = false;
unsigned long sonSatir = 0;      // herhangi bir komutun (nabız dahil) geldiği son an
unsigned long sonHareket = 0;    // sıfırdan farklı motor komutunun geldiği son an
bool otoDortlu = false;          // dörtlüyü bağlantı kopunca biz yaktık
unsigned long otoDortluBaslangic = 0;
unsigned long sonAkim = 0, akimSolBaslangic = 0, akimSagBaslangic = 0, korumaBitis = 0;
uint8_t sikisma = 0;             // 1 sol, 2 sağ
unsigned long sonKomut = 0, sonRampa = 0, sonDurum = 0, selektorZamani = 0, dortluZamani = 0;
unsigned long bipBitis = 0, kornaBitis = 0, geriBaslangic = 0;
uint16_t bipHz = 0;
uint8_t kornaSesi = 0;
unsigned long kornaBaslangic = 0;
char satir[32];
uint8_t uzunluk = 0;

// ------------------------------------------------------------ melodiler
// {frekans Hz, süre ms} çiftleri; frekans 0 = sus, {0, 0} = son.
// Buzzer (piezo) kalın seslerde kısık kaldığı için bazı ezgiler bir oktav yukarı taşındı.

const uint16_t N_E4 = 330, N_G4 = 392, N_GS4 = 415, N_A4 = 440, N_AS4 = 466, N_B4 = 494,
               N_C5 = 523, N_CS5 = 554, N_D5 = 587, N_DS5 = 622, N_E5 = 659, N_F5 = 698, N_FS5 = 740,
               N_G5 = 784, N_GS5 = 831, N_A5 = 880, N_AS5 = 932, N_B5 = 988,
               N_C6 = 1047, N_CS6 = 1109, N_D6 = 1175, N_DS6 = 1245, N_E6 = 1319, N_F6 = 1397,
               N_FS6 = 1480, N_G6 = 1568;


const uint16_t M_TETRIS[] PROGMEM = {        // Korobeiniki (Rus halk şarkısı, Tetris)
  N_E5, 400, N_B4, 200, N_C5, 200, N_D5, 400, N_C5, 200, N_B4, 200,
  N_A4, 400, N_A4, 200, N_C5, 200, N_E5, 400, N_D5, 200, N_C5, 200,
  N_B4, 600, N_C5, 200, N_D5, 400, N_E5, 400, N_C5, 400, N_A4, 400, N_A4, 400, 0, 400,
  0, 200, N_D5, 400, N_F5, 200, N_A5, 400, N_G5, 200, N_F5, 200,
  N_E5, 600, N_C5, 200, N_E5, 400, N_D5, 200, N_C5, 200,
  N_B4, 400, N_B4, 200, N_C5, 200, N_D5, 400, N_E5, 400, N_C5, 400, N_A4, 400, N_A4, 400, 0, 0 };

const uint16_t M_MARIO[] PROGMEM = {         // Super Mario Bros. ana tema (başı)
  N_E5, 150, N_E5, 150, 0, 150, N_E5, 150, 0, 150, N_C5, 150, N_E5, 300, N_G5, 300, 0, 300, N_G4, 300, 0, 300,
  N_C5, 450, N_G4, 150, 0, 300, N_E4, 450, N_A4, 300, N_B4, 300, N_AS4, 150, N_A4, 300,
  N_G4, 200, N_E5, 200, N_G5, 200, N_A5, 300, N_F5, 150, N_G5, 150, 0, 150, N_E5, 300, N_C5, 150, N_D5, 150, N_B4, 450, 0, 0 };

const uint16_t M_IMPARATORLUK[] PROGMEM = {  // Star Wars, İmparatorluk Marşı (bir oktav yukarı)
  N_G5, 500, N_G5, 500, N_G5, 500, N_DS5, 350, N_AS5, 150, N_G5, 500, N_DS5, 350, N_AS5, 150, N_G5, 1000,
  N_D6, 500, N_D6, 500, N_D6, 500, N_DS6, 350, N_AS5, 150, N_FS5, 500, N_DS5, 350, N_AS5, 150, N_G5, 1000,
  N_G6, 500, N_G5, 350, N_G5, 150, N_G6, 500, N_FS6, 350, N_F6, 150, N_E6, 125, N_DS6, 125, N_E6, 250, 0, 250,
  N_GS5, 250, N_CS6, 500, N_C6, 350, N_B5, 150, N_AS5, 125, N_A5, 125, N_AS5, 250, 0, 250,
  N_DS5, 250, N_FS5, 500, N_DS5, 350, N_G5, 150, N_AS5, 500, N_G5, 350, N_AS5, 150, N_D6, 1000, 0, 0 };

const uint16_t M_GOT[] PROGMEM = {           // Game of Thrones ana tema (bir oktav yukarı)
  N_G5, 450, N_C5, 450, N_DS5, 225, N_F5, 225, N_G5, 450, N_C5, 450, N_DS5, 225, N_F5, 225,
  N_G5, 450, N_C5, 450, N_E5, 225, N_F5, 225, N_G5, 450, N_C5, 450, N_E5, 225, N_F5, 225,
  N_G5, 1350, N_C5, 1350, N_DS5, 225, N_F5, 225, N_G5, 900, N_C5, 900, N_DS5, 225, N_F5, 225, N_D5, 1800,
  N_F5, 1350, N_AS4, 1350, N_DS5, 225, N_D5, 225, N_F5, 900, N_AS4, 900, N_DS5, 225, N_D5, 225, N_C5, 1800, 0, 0 };

const uint16_t M_NOKIA[] PROGMEM = {         // Gran Vals (Tárrega), Nokia zil sesi
  N_E6, 120, N_D6, 120, N_FS5, 240, N_GS5, 240, N_CS6, 120, N_B5, 120, N_D5, 240, N_E5, 240,
  N_B5, 120, N_A5, 120, N_CS5, 240, N_E5, 240, N_A5, 600, 0, 0 };

const uint16_t M_GOREV[] PROGMEM = {         // Görevimiz Tehlike (Mission: Impossible), 5/4
  N_G5, 420, 0, 30, N_G5, 420, 0, 30, N_AS5, 300, N_C6, 300, N_G5, 420, 0, 30, N_G5, 420, 0, 30, N_F5, 300, N_FS5, 300,
  N_G5, 420, 0, 30, N_G5, 420, 0, 30, N_AS5, 300, N_C6, 300, N_G5, 420, 0, 30, N_G5, 420, 0, 30, N_F5, 300, N_FS5, 300,
  N_AS5, 110, N_G5, 110, N_D5, 1280, N_AS5, 110, N_G5, 110, N_CS5, 1280,
  N_AS5, 110, N_G5, 110, N_C5, 1280, N_AS4, 150, N_C5, 900, 0, 0 };

const uint16_t M_SIREN[] PROGMEM = {
  650, 300, 950, 300, 650, 300, 950, 300, 650, 300, 950, 300, 650, 300, 950, 300, 0, 0 };

// Oyun ve film müzikleri: tools/melodi_cevir.py ile hazır nota dökümlerinden üretildi
#include "sarkilar.h"
#include "sarkilar_ek.h"

// Numara = listedeki sıra (1'den). Satır sonundaki "// grup|ad" yorumlarını Unity uygulaması ve robotsuz
// deneme okuyup şarkı menüsünü kurar; şarkı eklerken yorumunu da yaz.
const uint16_t *const MELODILER[] = {
  M_MEGALOVANIA,   // Oyun|Megalovania (Undertale)
  M_MARIO,         // Oyun|Süper Mario
  M_TETRIS,        // Oyun|Tetris
  M_IMPARATORLUK,  // Film / dizi|İmparatorluk Marşı
  M_GOT,           // Film / dizi|Game of Thrones
  M_HEDWIG,        // Film / dizi|Hedwig (Harry Potter)
  M_PEMBE_PANTER,  // Film / dizi|Pembe Panter
  M_KORSAN,        // Film / dizi|He's a Pirate (Karayip Korsanları)
  M_GOREV,         // Film / dizi|Görevimiz Tehlike
  M_TAKEONME,      // Pop|Take On Me
  M_RICK,          // Pop|Never Gonna Give You Up
  M_NOKIA,         // Pop|Nokia
  M_SIREN,         // Efekt|Siren
};
const uint8_t MELODI_SAYISI = sizeof(MELODILER) / sizeof(MELODILER[0]);

// Kısa ses efektleri (şarkı listesinde görünmez). Biçim melodilerle aynı: hz, ms çiftleri; hz 0 = sessizlik.
// Piezo kalın seste cılız, çok kısa seste anlaşılmaz: efektler 500-2200 Hz'te, kayan tonlar 12 ms'lik adımlarla.
// tools/efekt_tasarim.py ile üretildi.
const uint16_t E_ACILIS[] PROGMEM = { 784, 110, 988, 110, 1175, 110, 1175, 12, 1213, 12, 1253, 12, 1294, 12, 1336, 12, 1379, 12, 1424, 12, 1471, 12, 1519, 12, 1568, 12, 1568, 260, 0, 0 };
const uint16_t E_BAGLANDI[] PROGMEM = { 700, 12, 746, 12, 794, 12, 846, 12, 901, 12, 959, 12, 1022, 12, 1088, 12, 1159, 12, 1234, 12, 1315, 12, 1400, 12, 0, 50, 1400, 120, 0, 0 };
const uint16_t E_KOPTU[] PROGMEM = { 1400, 12, 1353, 12, 1308, 12, 1264, 12, 1221, 12, 1180, 12, 1141, 12, 1102, 12, 1065, 12, 1030, 12, 995, 12, 962, 12, 929, 12, 898, 12, 868, 12, 839, 12, 811, 12, 783, 12, 757, 12, 732, 12, 707, 12, 683, 12, 660, 12, 638, 12, 617, 12, 596, 12, 576, 12, 557, 12, 538, 12, 520, 12, 0, 30, 520, 160, 0, 0 };
const uint16_t E_KAPANIS[] PROGMEM = { 1568, 140, 1175, 140, 988, 140, 988, 12, 954, 12, 922, 12, 890, 12, 860, 12, 831, 12, 803, 12, 775, 12, 749, 12, 723, 12, 699, 12, 675, 12, 652, 12, 630, 12, 608, 12, 587, 12, 567, 12, 548, 12, 529, 12, 511, 12, 494, 12, 0, 0 };
const uint16_t E_VITES[] PROGMEM = { 392, 18, 262, 34, 0, 0 };
const uint16_t E_ALARM[] PROGMEM = { 1760, 140, 1175, 140, 1760, 140, 1175, 140, 1760, 140, 1175, 140, 0, 0 };
const uint16_t E_FOTO[] PROGMEM = { 2489, 35, 0, 45, 1865, 70, 0, 0 };
const uint16_t E_KAYIT_BASLA[] PROGMEM = { 988, 110, 0, 25, 1480, 170, 0, 0 };
const uint16_t E_KAYIT_BITTI[] PROGMEM = { 1480, 110, 0, 25, 988, 170, 0, 0 };
const uint16_t E_CUCARACHA[] PROGMEM = { 784, 120, 0, 25, 784, 120, 0, 25, 784, 120, 0, 25, 1047, 260, 0, 30, 1319, 360, 0, 120, 784, 120, 0, 25, 784, 120, 0, 25, 784, 120, 0, 25, 1047, 260, 0, 30, 1319, 360, 0, 120, 0, 0 };
const uint16_t E_DIXIE[] PROGMEM = { 784, 160, 659, 80, 523, 280, 0, 20, 523, 130, 0, 15, 523, 80, 587, 80, 659, 80, 698, 80, 784, 260, 0, 20, 784, 260, 0, 20, 784, 160, 659, 420, 0, 0 };
const uint16_t E_BABA[] PROGMEM = { 784, 180, 1047, 180, 1245, 180, 1175, 180, 1047, 520, 1245, 180, 1047, 180, 1175, 180, 1047, 180, 831, 180, 932, 180, 784, 800, 0, 0 };
const uint16_t E_TRAS[] PROGMEM = { 1047, 260, 0, 20, 784, 120, 0, 15, 784, 120, 880, 260, 0, 20, 784, 260, 0, 280, 988, 260, 0, 20, 1047, 300, 0, 0 };
// Stillhouse oyun sesleri (telsiz cızırtısı, Barghest uluması, Taşma alarmı, Lampad ezgileri...). Oyunda telsiz robotun buzzer'ıdır.
const uint16_t E_TELSIZ[] PROGMEM = { 1563, 10, 1408, 8, 748, 8, 1348, 8, 0, 8, 1076, 18, 0, 10, 785, 18, 721, 8, 1057, 8, 2081, 18, 0, 8, 0, 14, 0, 8, 0, 10, 1111, 10, 0, 8, 0, 10, 1616, 18, 0, 18, 1640, 14, 0, 10, 767, 14, 0, 14, 0, 14, 2147, 8, 841, 18, 0, 10, 0, 8, 0, 14, 1596, 14, 0, 18, 0, 14, 1570, 8, 0, 0 };
const uint16_t E_ULUMA[] PROGMEM = { 520, 12, 528, 12, 536, 12, 544, 12, 553, 12, 561, 12, 570, 12, 579, 12, 588, 12, 597, 12, 607, 12, 616, 12, 626, 12, 635, 12, 645, 12, 655, 12, 666, 12, 676, 12, 687, 12, 697, 12, 708, 12, 719, 12, 730, 12, 742, 12, 753, 12, 765, 12, 777, 12, 789, 12, 801, 12, 814, 12, 827, 12, 840, 12, 853, 12, 866, 12, 880, 12, 880, 12, 877, 12, 874, 12, 872, 12, 869, 12, 867, 12, 864, 12, 862, 12, 859, 12, 857, 12, 854, 12, 851, 12, 849, 12, 846, 12, 844, 12, 842, 12, 839, 12, 837, 12, 834, 12, 832, 12, 829, 12, 827, 12, 824, 12, 822, 12, 820, 12, 820, 12, 814, 12, 809, 12, 803, 12, 798, 12, 793, 12, 787, 12, 782, 12, 777, 12, 772, 12, 766, 12, 761, 12, 756, 12, 751, 12, 746, 12, 741, 12, 736, 12, 731, 12, 726, 12, 722, 12, 717, 12, 712, 12, 707, 12, 703, 12, 698, 12, 693, 12, 689, 12, 684, 12, 679, 12, 675, 12, 670, 12, 666, 12, 661, 12, 657, 12, 653, 12, 648, 12, 644, 12, 640, 12, 635, 12, 631, 12, 627, 12, 623, 12, 619, 12, 614, 12, 610, 12, 606, 12, 602, 12, 598, 12, 594, 12, 590, 12, 586, 12, 582, 12, 579, 12, 575, 12, 571, 12, 567, 12, 563, 12, 560, 12, 0, 0 };
const uint16_t E_TASMA[] PROGMEM = { 600, 12, 623, 12, 647, 12, 672, 12, 698, 12, 725, 12, 753, 12, 782, 12, 812, 12, 843, 12, 876, 12, 910, 12, 945, 12, 981, 12, 1019, 12, 1059, 12, 1099, 12, 1142, 12, 1186, 12, 1232, 12, 1279, 12, 1329, 12, 1380, 12, 1434, 12, 1489, 12, 1546, 12, 1606, 12, 1668, 12, 1733, 12, 1800, 12, 0, 60, 600, 12, 623, 12, 647, 12, 672, 12, 698, 12, 725, 12, 753, 12, 782, 12, 812, 12, 843, 12, 876, 12, 910, 12, 945, 12, 981, 12, 1019, 12, 1059, 12, 1099, 12, 1142, 12, 1186, 12, 1232, 12, 1279, 12, 1329, 12, 1380, 12, 1434, 12, 1489, 12, 1546, 12, 1606, 12, 1668, 12, 1733, 12, 1800, 12, 0, 60, 600, 12, 623, 12, 647, 12, 672, 12, 698, 12, 725, 12, 753, 12, 782, 12, 812, 12, 843, 12, 876, 12, 910, 12, 945, 12, 981, 12, 1019, 12, 1059, 12, 1099, 12, 1142, 12, 1186, 12, 1232, 12, 1279, 12, 1329, 12, 1380, 12, 1434, 12, 1489, 12, 1546, 12, 1606, 12, 1668, 12, 1733, 12, 1800, 12, 0, 60, 0, 0 };
const uint16_t E_HASAR[] PROGMEM = { 1900, 30, 0, 20, 1400, 12, 1320, 12, 1246, 12, 1175, 12, 1108, 12, 1046, 12, 987, 12, 931, 12, 878, 12, 828, 12, 781, 12, 737, 12, 695, 12, 656, 12, 619, 12, 584, 12, 551, 12, 520, 12, 0, 40, 500, 90, 0, 0 };
const uint16_t E_PORTAL[] PROGMEM = { 700, 12, 724, 12, 749, 12, 776, 12, 803, 12, 831, 12, 860, 12, 890, 12, 922, 12, 954, 12, 987, 12, 1022, 12, 1058, 12, 1095, 12, 1133, 12, 1173, 12, 1214, 12, 1257, 12, 1301, 12, 1346, 12, 1394, 12, 1442, 12, 1493, 12, 1545, 12, 1600, 12, 0, 30, 1100, 12, 1136, 12, 1173, 12, 1212, 12, 1251, 12, 1293, 12, 1335, 12, 1379, 12, 1424, 12, 1471, 12, 1519, 12, 1569, 12, 1621, 12, 1674, 12, 1729, 12, 1786, 12, 1845, 12, 1905, 12, 1968, 12, 2033, 12, 2100, 12, 2100, 120, 0, 0 };
const uint16_t E_YAKALANDI[] PROGMEM = { 1047, 110, 0, 20, 1319, 110, 0, 20, 1568, 110, 0, 20, 2093, 320, 0, 0 };
const uint16_t E_ZIL[] PROGMEM = { 1760, 60, 0, 30, 1760, 40, 0, 0 };
const uint16_t E_CAGRI[] PROGMEM = { 740, 260, 0, 60, 587, 420, 0, 0 };
const uint16_t E_NAL[] PROGMEM = { 520, 22, 0, 90, 480, 22, 0, 330, 520, 22, 0, 90, 480, 22, 0, 330, 520, 22, 0, 90, 480, 22, 0, 330, 520, 22, 0, 90, 480, 22, 0, 330, 0, 0 };
const uint16_t E_TIK[] PROGMEM = { 1800, 10, 0, 140, 2000, 10, 0, 140, 1800, 10, 0, 140, 2000, 10, 0, 140, 1800, 10, 0, 140, 2000, 10, 0, 140, 1800, 10, 0, 140, 2000, 10, 0, 140, 0, 0 };
const uint16_t E_EZGI1[] PROGMEM = { 1047, 220, 1175, 220, 1319, 220, 1568, 440, 0, 0 };
const uint16_t E_EZGI2[] PROGMEM = { 1319, 220, 1175, 220, 988, 220, 880, 440, 0, 0 };
const uint16_t E_EZGI3[] PROGMEM = { 880, 220, 1319, 220, 1175, 220, 1760, 440, 0, 0 };
const uint16_t E_EMIS[] PROGMEM = { 1500, 12, 1472, 12, 1444, 12, 1418, 12, 1391, 12, 1366, 12, 1340, 12, 1315, 12, 1291, 12, 1267, 12, 1244, 12, 1221, 12, 1198, 12, 1176, 12, 1154, 12, 1133, 12, 1112, 12, 1091, 12, 1071, 12, 1051, 12, 1031, 12, 1012, 12, 994, 12, 975, 12, 957, 12, 939, 12, 922, 12, 905, 12, 888, 12, 872, 12, 855, 12, 840, 12, 824, 12, 809, 12, 794, 12, 779, 12, 765, 12, 750, 12, 737, 12, 723, 12, 709, 12, 696, 12, 683, 12, 671, 12, 658, 12, 646, 12, 634, 12, 622, 12, 611, 12, 600, 12, 0, 40, 1200, 12, 1174, 12, 1148, 12, 1123, 12, 1099, 12, 1075, 12, 1052, 12, 1029, 12, 1007, 12, 985, 12, 964, 12, 943, 12, 922, 12, 902, 12, 883, 12, 864, 12, 845, 12, 827, 12, 809, 12, 791, 12, 774, 12, 757, 12, 741, 12, 725, 12, 709, 12, 694, 12, 679, 12, 664, 12, 650, 12, 636, 12, 622, 12, 608, 12, 595, 12, 582, 12, 570, 12, 557, 12, 545, 12, 533, 12, 522, 12, 511, 12, 500, 12, 0, 0 };
const uint16_t *const EFEKTLER[] = {
  E_ACILIS, E_BAGLANDI, E_KOPTU, E_KAPANIS, E_VITES, E_ALARM, E_FOTO, E_KAYIT_BASLA, E_KAYIT_BITTI, E_CUCARACHA,
  E_DIXIE, E_BABA, E_TRAS,
  E_TELSIZ, E_ULUMA, E_TASMA, E_HASAR, E_PORTAL, E_YAKALANDI, E_ZIL,
  E_CAGRI, E_NAL, E_TIK, E_EZGI1, E_EZGI2, E_EZGI3, E_EMIS,
};
const uint8_t EF_ACILIS = 1, EF_BAGLANDI = 2, EF_KOPTU = 3, EF_KAPANIS = 4, EF_VITES = 5, EF_ALARM = 6,
              EF_FOTO = 7, EF_KAYIT_BASLA = 8, EF_KAYIT_BITTI = 9, EF_CUCARACHA = 10,
              EF_DIXIE = 11, EF_BABA = 12, EF_TRAS = 13,
              EF_TELSIZ = 14, EF_ULUMA = 15, EF_TASMA = 16, EF_HASAR = 17, EF_PORTAL = 18, EF_YAKALANDI = 19, EF_ZIL = 20, EF_CAGRI = 21, EF_NAL = 22, EF_TIK = 23, EF_EZGI1 = 24, EF_EZGI2 = 25, EF_EZGI3 = 26, EF_EMIS = 27;
// ezgili kornalar: korna sesi 5, 6, ... sırasıyla bu efektleri bir kez çalar
const uint8_t KORNA_EZGI[] = { EF_CUCARACHA, EF_DIXIE, EF_BABA, EF_TRAS };
const uint8_t KORNA_BASILI = 6;   // 0-5 basılı tuttukça öter, sonrası ezgi
const uint8_t KORNA_SESI_SAYISI = KORNA_BASILI + sizeof(KORNA_EZGI);
const uint8_t EFEKT_SAYISI = sizeof(EFEKTLER) / sizeof(EFEKTLER[0]);

const uint16_t *efekt = 0;        // çalan efekt, 0 = yok
bool otoEfekt = true;             // açılış / bağlandı / koptu sesleri (uygulamadaki "Efekt sesleri" ayarı; varsayılan açık)
uint16_t efektSira = 0, efektHz = 0;
unsigned long efektBitis = 0;

void efektAdim(unsigned long simdi) {
  uint16_t hz = pgm_read_word(efekt + efektSira * 2), ms = pgm_read_word(efekt + efektSira * 2 + 1);
  if (ms == 0) { efekt = 0; efektHz = 0; return; }
  efektSira++;
  efektBitis = simdi + ms;
  efektHz = hz;
}

void efektCal(uint8_t n) {
  efekt = 0;
  efektHz = 0;
  if (n < 1 || n > EFEKT_SAYISI) return;
  efekt = EFEKTLER[n - 1];
  efektSira = 0;
  efektAdim(millis());
}

void efektIlerlet(unsigned long simdi) {
  if (efekt && (long)(simdi - efektBitis) >= 0) efektAdim(simdi);
}

uint8_t melodi = 0;               // çalan melodi (1..), 0 = yok
uint16_t notaSirasi = 0;
uint16_t melodiHz = 0;            // melodinin şu an istediği ses (0 = sessizlik)
unsigned long notaBitis = 0, sesBitis = 0;

// Sırası gelen notayı başlatır; melodi bittiyse susar.
void notaBaslat(unsigned long simdi) {
  const uint16_t *m = MELODILER[melodi - 1] + notaSirasi * 2;
  uint16_t hz = pgm_read_word(m), ms = pgm_read_word(m + 1);
  if (ms == 0) { melodi = 0; melodiHz = 0; return; }
  notaSirasi++;
  notaBitis = simdi + ms;
  // aynı nota art arda gelince ayrı duyulsun diye sonunda kısa bir sessizlik
  sesBitis = simdi + (ms > 60 ? ms - 20 : ms);
  melodiHz = hz;
}

void melodiCal(uint8_t n) {
  melodi = 0;
  melodiHz = 0;
  if (n < 1 || n > MELODI_SAYISI) return;
  melodi = n;
  notaSirasi = 0;
  notaBaslat(millis());
}

void melodiIlerlet(unsigned long simdi) {
  if (!melodi) return;
  if (sesBitis && (long)(simdi - sesBitis) >= 0) { melodiHz = 0; sesBitis = 0; }
  if ((long)(simdi - notaBitis) >= 0) notaBaslat(simdi);
}

// ------------------------------------------------------------ ses (tek buzzer, öncelikli)

uint16_t calanHz = 0;

void sesYaz(uint16_t hz) {
  if (hz == calanHz) return;      // aynı sesi yeniden başlatma
  calanHz = hz;
  if (hz) tone(BUZZER, hz); else noTone(BUZZER);
}

void sesGuncelle(unsigned long simdi) {
  bool geriGidiyor = hedefSol < 0 && hedefSag < 0;
  if (!geriGidiyor) geriBaslangic = 0;
  else if (!geriBaslangic) geriBaslangic = simdi;

  uint16_t hz = 0;
  if (bipBitis && (long)(simdi - bipBitis) < 0) {
    hz = bipHz;
  } else if (kornaBitis && (long)(simdi - kornaBitis) < 0 && kornaSesi < KORNA_BASILI) {
    if (kornaSesi == 5) {
      // havalı: basınçla yükselen kısa giriş, sonra iki ton 3 ms'de bir değişir (akor gibi hırıltılı duyulur)
      unsigned long t = simdi - kornaBaslangic;
      hz = t < HAVALI_GIRIS ? HAVALI_ALT + t * (HAVALI_HZ_1 - HAVALI_ALT) / HAVALI_GIRIS
                            : (simdi / HAVALI_ADIMI) % 2 ? HAVALI_HZ_1 : HAVALI_HZ_2;
    } else if (kornaSesi == 4) {
      unsigned long t = (simdi - kornaBaslangic) % 520;
      hz = t < 170 || (t >= 230 && t < 400) ? DUDUT_HZ : 0;
    } else hz = kornaSesi < 3 ? KORNA_HZ[kornaSesi] : (simdi / KORNA_ADIMI) % 2 ? KORNA_HZ_1 : KORNA_HZ_2;
  } else if (efekt) {
    hz = efektHz;
  } else if (melodi) {
    hz = melodiHz;
  } else if (geriBip && geriGidiyor) {
    hz = (simdi - geriBaslangic) % (2 * GERI_BIP_YARIM) < GERI_BIP_YARIM ? GERI_BIP_HZ : 0;
  } else if (motorSesi) {
    int hiz = max(abs(simdiSol), abs(simdiSag));
    hz = MOTOR_ROLANTI_HZ + (long)hiz * (MOTOR_EN_YUKSEK_HZ - MOTOR_ROLANTI_HZ) / 255;
    if ((simdi / MOTOR_TITRESIM) % 2) hz += hz / 16;
  }
  sesYaz(hz);
}

// ------------------------------------------------------------ ışık

void ledYaz(bool acik) { digitalWrite(LED_ROLE, acik ? ROLE_ACIK : !ROLE_ACIK); }

void dortluIlerlet(unsigned long simdi) {
  if (!dortlu || simdi - dortluZamani < DORTLU_ADIMI) return;
  dortluZamani = simdi;
  dortluYanik = !dortluYanik;
  ledYaz(dortluYanik);
}

void dortluAyarla(bool acik) {
  dortlu = acik;
  selektorKalan = 0;
  if (acik) { dortluYanik = false; dortluZamani = millis() - DORTLU_ADIMI; }
  else ledYaz(ledAcik);   // kapanınca ışık eski hâline döner
}

void selektorIlerlet(unsigned long simdi) {
  if (!selektorKalan || simdi - selektorZamani < SELEKTOR_ADIMI) return;
  selektorZamani = simdi;
  selektorKalan--;
  // tek adımlarda ters, çift adımlarda asıl hâl: son adımda ışık eski hâline döner
  ledYaz(selektorKalan % 2 ? !ledAcik : ledAcik);
}

// ------------------------------------------------------------ motor

void pwmKur() {
  // Timer1: pin 9 (OC1A) ve 10 (OC1B), faz doğru PWM, 16 MHz / (2 * 400) = 20 kHz
  TCCR1A = _BV(COM1A1) | _BV(COM1B1);
  TCCR1B = _BV(WGM13) | _BV(CS10);
  ICR1 = PWM_UST;
  OCR1A = 0;
  OCR1B = 0;
}

void motorYaz(uint8_t a, uint8_t b, volatile uint16_t &ocr, int deger, bool ters) {
  if (ters) deger = -deger;
  if (deger > 0)      { digitalWrite(a, HIGH); digitalWrite(b, LOW); }
  else if (deger < 0) { digitalWrite(a, LOW);  digitalWrite(b, HIGH); }
  else                { digitalWrite(a, LOW);  digitalWrite(b, LOW); }  // fren
  // Ölü bölgeyi atla: küçük komutlar da tekerleği döndürsün
  long guc = deger ? OLU_BOLGE + (long)abs(deger) * (255 - OLU_BOLGE) / 255 : 0;
  ocr = (uint16_t)(guc * PWM_UST / 255);
}

int yaklas(int simdi, int hedef, uint8_t &bekle) {
  // Sıfıra doğru (yavaşlama ya da yön değiştirme) hızlı, sıfırdan uzağa (hızlanma) yavaş
  bool yavasliyor = (simdi > 0 && hedef < simdi) || (simdi < 0 && hedef > simdi);
  int adim = yavasliyor ? YAVASLAMA_ADIMI : HIZLANMA_ADIMI;
  bool yonDegisiyor = yavasliyor && ((simdi > 0 && hedef < 0) || (simdi < 0 && hedef > 0));
  if (yonDegisiyor) hedef = 0;   // yön değişirken önce sıfırda dur
  // Hızlı ileri-geri (ör. W/S'ye art arda basmak): sıfırda frenleyip tekerin durmasını bekle, sonra ters
  // yöne geç. Dönmekte olan motora ters gerilim vermek akımı ve dişlilere gelen darbeyi büyütür.
  if (simdi == 0 && bekle) { bekle--; return 0; }
  int yeni = simdi < hedef ? min(simdi + adim, hedef) : simdi > hedef ? max(simdi - adim, hedef) : simdi;
  if (yonDegisiyor && yeni == 0) bekle = YON_BEKLEME;
  return yeni;
}

void motorlariDurdur() {
  hedefSol = hedefSag = simdiSol = simdiSag = 0;
  motorYaz(SOL_A, SOL_B, OCR1A, 0, SOL_TERS);
  motorYaz(SAG_A, SAG_B, OCR1B, 0, SAG_TERS);
}

// O an uygulanan PWM'e (ölü bölge sonrası, 0..255) göre sıkışma sayılacak akım sınırı (mA); bkz. AKIM_ALT_SINIR_MA
long akimSiniriMa(int deger) {
  if (!deger) return AKIM_ALT_SINIR_MA;
  long pwm = OLU_BOLGE + (long)abs(deger) * (255 - OLU_BOLGE) / 255;   // motorYaz ile aynı eşleme
  long sinir = (158L * pwm - 4250) * 3 / 40;                          // 0,75 * (15,8*pwm - 425)
  return max(sinir, AKIM_ALT_SINIR_MA);
}

long akimMa(uint8_t pin) {
  // VNH5019 akım çıkışı ~140 mV/A; 5 V / 1024 adım → adım başına ~34 mA
  return (long)analogRead(pin) * 5000L / 1024 * 1000 / 140;
}

// ------------------------------------------------------------ komutlar

void durumGonder() {
  bool ariza = digitalRead(SOL_ARIZA) == LOW || digitalRead(SAG_ARIZA) == LOW;
  Serial.print(F("D "));
  Serial.print(simdiSol); Serial.print(' ');
  Serial.print(simdiSag); Serial.print(' ');
  Serial.print(akimMa(SOL_AKIM)); Serial.print(' ');
  Serial.print(akimMa(SAG_AKIM)); Serial.print(' ');
  Serial.print(ariza ? 1 : 0); Serial.print(' ');
  Serial.print(ledAcik ? 1 : 0); Serial.print(' ');
  Serial.print(melodi); Serial.print(' ');
  Serial.print(dortlu ? 1 : 0); Serial.print(' ');
  Serial.print(motorSesi ? 1 : 0); Serial.print(' ');
  Serial.print(geriBip ? 1 : 0); Serial.print(' ');
  Serial.println(sikisma);
}

// Teker sıkışınca motor çok akım çeker ve ısınır: akım AKIM_SURE boyunca PWM'e bağlı sınırın üstündeyse iki motoru
// AKIM_BEKLEME kadar durdur. Bu sürede gelen hareket komutları sıfır sayılır.
void akimKoru(unsigned long simdi) {
  if (korumaBitis && (long)(simdi - korumaBitis) >= 0) { korumaBitis = 0; sikisma = 0; }
  if (simdi - sonAkim < AKIM_ARALIGI) return;
  sonAkim = simdi;
  bool solYuksek = simdiSol && akimMa(SOL_AKIM) > akimSiniriMa(simdiSol);
  bool sagYuksek = simdiSag && akimMa(SAG_AKIM) > akimSiniriMa(simdiSag);
  if (!solYuksek) akimSolBaslangic = 0; else if (!akimSolBaslangic) akimSolBaslangic = simdi;
  if (!sagYuksek) akimSagBaslangic = 0; else if (!akimSagBaslangic) akimSagBaslangic = simdi;
  uint8_t s = (akimSolBaslangic && simdi - akimSolBaslangic > AKIM_SURE ? 1 : 0) |
              (akimSagBaslangic && simdi - akimSagBaslangic > AKIM_SURE ? 2 : 0);
  if (s) {
    sikisma = s;
    korumaBitis = simdi + AKIM_BEKLEME;
    akimSolBaslangic = akimSagBaslangic = 0;
    hedefSol = hedefSag = 0;
    efektCal(EF_ALARM);
  }
}

void komutuIsle(char *k) {
  long a = 0, b = 0;
  int n = sscanf(k + 1, "%ld %ld", &a, &b);
  unsigned long simdi = millis();
  sonSatir = simdi;
  switch (k[0]) {
    case 'M':
      if (n == 2) {
        hedefSol = constrain(a, -255, 255);
        hedefSag = constrain(b, -255, 255);
        if (korumaBitis) hedefSol = hedefSag = 0;   // akım koruması sürüyor
        if (a || b) sonHareket = simdi;
        sonKomut = simdi;
      }
      break;
    case 'S':
      motorlariDurdur();
      break;
    case 'L':
      if (n >= 1) { ledAcik = a; dortluAyarla(false); otoDortlu = false; }
      break;
    case 'F':
      if (!selektorKalan && !dortlu) { selektorKalan = 4; selektorZamani = simdi - SELEKTOR_ADIMI; }
      break;
    case 'H':
      if (n >= 1) { dortluAyarla(a); otoDortlu = false; }
      break;
    case 'R':
      if (n >= 1) digitalWrite(YEDEK_ROLE, a ? ROLE_ACIK : !ROLE_ACIK);
      break;
    case 'K':
      if (n >= 1 && a > 0) {
        bool yeni = !kornaBitis || (long)(simdi - kornaBitis) >= 0;   // basılı tutarken gelen yenileme değil
        kornaBitis = simdi + constrain(a, 1, 2000);
        kornaSesi = n == 2 ? constrain(b, 0, KORNA_SESI_SAYISI - 1) : 0;
        if (yeni) {
          kornaBaslangic = simdi;
          if (kornaSesi >= KORNA_BASILI) efektCal(KORNA_EZGI[kornaSesi - KORNA_BASILI]);
        }
      }
      break;
    case 'B':
      if (n == 2 && a > 0 && b > 0) {
        bipHz = constrain(a, 31, 10000);
        bipBitis = simdi + constrain(b, 1, 5000);
      }
      break;
    case 'C':
      if (n >= 1) melodiCal(a);
      break;
    case 'X':
      if (n >= 1) efektCal(a);
      break;
    case 'Z':
      if (n >= 1) otoEfekt = a;
      break;
    case 'E':
      if (n >= 1) motorSesi = a;
      break;
    case 'V':
      if (n >= 1) geriBip = a;
      break;
    case '?':
      durumGonder();
      break;
    case 'N':
      break;   // yalnızca sonSatir güncellenir
  }
}

void seriOku() {
  while (Serial.available()) {
    char ch = Serial.read();
    if (ch == '\r') continue;
    if (ch == '\n') {
      satir[uzunluk] = 0;
      if (uzunluk) komutuIsle(satir);
      uzunluk = 0;
    } else if (uzunluk < sizeof(satir) - 1) {
      satir[uzunluk++] = ch;
    }
  }
}

// ------------------------------------------------------------ ana döngü

void setup() {
  // Röleler kapalı başlasın (LOW'da çektikleri için önce HIGH yaz)
  digitalWrite(LED_ROLE, !ROLE_ACIK);
  digitalWrite(YEDEK_ROLE, !ROLE_ACIK);
  pinMode(LED_ROLE, OUTPUT);
  pinMode(YEDEK_ROLE, OUTPUT);

  pinMode(SOL_A, OUTPUT); pinMode(SOL_B, OUTPUT); pinMode(SOL_PWM, OUTPUT);
  pinMode(SAG_A, OUTPUT); pinMode(SAG_B, OUTPUT); pinMode(SAG_PWM, OUTPUT);
  pinMode(SOL_ARIZA, INPUT); pinMode(SAG_ARIZA, INPUT);  // shield'de çekme direnci var
  pwmKur();
  motorlariDurdur();

  Serial.begin(115200);
  Serial.println(F("HAZIR robot_kontrol"));
  if (otoEfekt) efektCal(EF_ACILIS);
}

void loop() {
  seriOku();
  unsigned long simdi = millis();

  // Güvenlik: komut kesilirse dur
  if ((hedefSol || hedefSag) && simdi - sonKomut > KOMUT_ZAMAN_ASIMI) {
    hedefSol = hedefSag = 0;
  }
  // Güvenlik: bağlantı (nabız) kesilirse sesler sussun, ışık sönsün (pil boşa gitmesin, robot sahipsiz kalmasın)
  bool kopuk = simdi - sonSatir > BAGLANTI_ZAMAN_ASIMI;
  if (kopuk && (motorSesi || melodi || kornaBitis || bipBitis)) {
    motorSesi = false;
    melodi = 0;
    melodiHz = 0;
    kornaBitis = bipBitis = 0;
  }
  if (kopuk && sonSatir && ledAcik) {
    ledAcik = false;
    selektorKalan = 0;
    if (!dortlu) ledYaz(false);   // dörtlü yanıyorsa sönünce ışık kapalı kalır
  }
  // Bağlantı sesi: ilk sürücü bağlanınca / bağlantı geri gelince "bağlandı", kopunca "koptu"
  static bool bagliydi = false;
  bool bagli = sonSatir && !kopuk;
  if (bagli != bagliydi) {
    bagliydi = bagli;
    if (otoEfekt) efektCal(bagli ? EF_BAGLANDI : EF_KOPTU);
  }
  // Sürerken bağlantı koparsa dörtlüler yanar; bağlantı gelince (ya da 1 dk sonra) söner
  if (kopuk && !otoDortlu && !dortlu && sonHareket && simdi - sonHareket < BAGLANTI_ZAMAN_ASIMI + 2000) {
    dortluAyarla(true);
    otoDortlu = true;
    otoDortluBaslangic = simdi;
  }
  if (otoDortlu && (!kopuk || simdi - otoDortluBaslangic > OTO_DORTLU_SURE)) {
    otoDortlu = false;
    dortluAyarla(false);
  }
  akimKoru(simdi);

  if (simdi - sonRampa >= RAMPA_ADIMI_MS) {
    sonRampa = simdi;
    simdiSol = yaklas(simdiSol, hedefSol, bekleSol);
    simdiSag = yaklas(simdiSag, hedefSag, bekleSag);
    motorYaz(SOL_A, SOL_B, OCR1A, simdiSol, SOL_TERS);
    motorYaz(SAG_A, SAG_B, OCR1B, simdiSag, SAG_TERS);
  }

  melodiIlerlet(simdi);
  efektIlerlet(simdi);
  sesGuncelle(simdi);
  selektorIlerlet(simdi);
  dortluIlerlet(simdi);

  if (simdi - sonDurum >= DURUM_ARALIGI) {
    sonDurum = simdi;
    durumGonder();
  }
}
