// Kare kare konum: ArUco koseleri + 360 derece goruntu odometrisi, tek bir suzgecte (docs/1-konum-harita.md).
//
// Robotun konumu ile isaretlerin ev haritasi AYNI suzgecte (EKF-SLAM) birlikte kestirilir:
//  - Olcum, isaretin 4 kosesinin kameradan gorunen yonudur (PnP acisi degil). Duran robotta yuzey acisi
//    belirsizligi konumu oynatamaz.
//  - Esik ve "su kadar kaydiysa duzelt" kurali yoktur: her olcum belirsizligi kadar agirlik alir. Robot dururken
//    surec gurultusu yok denecek kadar azdir, konum kendiliginden sabitlenir.
//  - Haritaya yeni giren isaret belirsiz baslar, goruldukce netlesir. Net olmayan isaret disari verilmez.
// Olcum ve ayar duzenegi: tools/konum_olcum (gercek kayitlarda once/sonra titreme).

#include <opencv2/core.hpp>
#include <opencv2/imgproc.hpp>
#include <opencv2/calib3d.hpp>
#include <opencv2/objdetect/aruco_detector.hpp>

#include <algorithm>
#include <chrono>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <map>
#include <mutex>
#include <vector>

#ifdef _WIN32
#define ARAKI_API extern "C" __declspec(dllexport)
#else
#define ARAKI_API extern "C" __attribute__((visibility("default")))
#endif

namespace {

constexpr double PI = 3.14159265358979323846;
constexpr double DEG2RAD = PI / 180.0;
constexpr double RAD2DEG = 180.0 / PI;

// Mercek: kose gozlemlerinin topluca cozumunden (tools/konum_olcum/altin.py, 14 Ara turu; 30 Kas ve 13 Ara kayitlarinda
// dogrulandi). r = f * th * (1 + k (th^2 - 1)). Eski duz r = f * th esitligi ortada %5 yaniltiyordu.
constexpr int HAM_GEN = 1280;
constexpr int HAM_YUK = 720;
constexpr double LENS1[4] = { 318.20, 316.51, 189.07, -0.0280 };
constexpr double LENS2[4] = { 960.28, 317.94, 190.24, -0.0256 };
constexpr double LENS2_DON[3] = { 0.949, -0.578, 0.639 };
// Isaret olceginde (kenar 18 cm sayilir): zemin dokusunun, isaretlerden bulunan hareketle ustuste geldigi yukseklik
// (tools/konum_olcum/zemin_olcek.py). 13 Ara 0.184, 14 Ara 0.187, 15 Ara 0.194 ve 0.190. Eski 0.1815 bulanik koselerle
// bulunmustu ve yerdeki esyayi robot 1 m ilerledikce 4-5 cm kaydiriyordu. C#'taki esleri: DerinlikGorunurlukSistemi,
// MidasDerinlik, OyunKaynagi. Egimler zemin_kalibre.py'den.
constexpr double H_KAM = 0.189;
constexpr double EGIM_YAN = 2.12;
constexpr double EGIM_ILERI = -0.36;
constexpr double KENAR = 0.18;

// BEV & panoramic strip constants (hat.py)
constexpr double BEV_R = 0.90;
constexpr int BEV_N = 256;
constexpr double PX_M = BEV_N / (2.0 * BEV_R);
constexpr int PAN_GEN = 1024;
constexpr int PAN_YUK = 96;
constexpr int HOR_YUK = 44;            // ufuk egim seridi: -6..+10 deg (~0.364 deg/px, ufuk merkezli)
constexpr double HOR_LAT_MIN = -6.0 * DEG2RAD;
constexpr double HOR_LAT_MAX = 10.0 * DEG2RAD;
constexpr double HOR_DEG_PX = (10.0 - (-6.0)) / HOR_YUK;

struct Mat3 {
    double m[3][3];
    cv::Vec3d mul(const cv::Vec3d& v) const {
        return cv::Vec3d(
            m[0][0] * v[0] + m[0][1] * v[1] + m[0][2] * v[2],
            m[1][0] * v[0] + m[1][1] * v[1] + m[1][2] * v[2],
            m[2][0] * v[0] + m[2][1] * v[1] + m[2][2] * v[2]);
    }
    Mat3 mul(const Mat3& o) const {
        Mat3 r{};
        for (int i = 0; i < 3; ++i)
            for (int j = 0; j < 3; ++j)
                r.m[i][j] = m[i][0] * o.m[0][j] + m[i][1] * o.m[1][j] + m[i][2] * o.m[2][j];
        return r;
    }
};

Mat3 don_mat(double rx_deg, double ry_deg, double rz_deg) {
    double cx = std::cos(rx_deg * DEG2RAD), sx = std::sin(rx_deg * DEG2RAD);
    double cy = std::cos(ry_deg * DEG2RAD), sy = std::sin(ry_deg * DEG2RAD);
    double cz = std::cos(rz_deg * DEG2RAD), sz = std::sin(rz_deg * DEG2RAD);
    Mat3 Rx{{{1, 0, 0}, {0, cx, -sx}, {0, sx, cx}}};
    Mat3 Ry{{{cy, 0, sy}, {0, 1, 0}, {-sy, 0, cy}}};
    Mat3 Rz{{{cz, -sz, 0}, {sz, cz, 0}, {0, 0, 1}}};
    return Rz.mul(Ry).mul(Rx);
}

double wrap_rad(double r) {
    while (r > PI) r -= 2.0 * PI;
    while (r < -PI) r += 2.0 * PI;
    return r;
}

double wrap_deg(double d) {
    double r = std::fmod(d + 180.0, 360.0);
    if (r < 0.0) r += 360.0;
    return r - 180.0;
}

double aci_fark_deg(double a, double b) {
    return wrap_deg(a - b);
}

struct Poz2 {
    double x = 0.0, z = 0.0, aci = 0.0;
    void uygula(double lx, double lz, double& ox, double& oz) const {
        double c = std::cos(aci), s = std::sin(aci);
        ox = x + lx * c + lz * s;
        oz = z - lx * s + lz * c;
    }
    Poz2 ters() const {
        double c = std::cos(aci), s = std::sin(aci);
        return { -(x * c - z * s), -(x * s + z * c), -aci };
    }
    Poz2 sonra(const Poz2& b) const {
        double nx, nz;
        uygula(b.x, b.z, nx, nz);
        return { nx, nz, wrap_rad(aci + b.aci) };
    }
};

struct SanalKamera {
    int gen, yuk;
    double f, cx, cy;
    Mat3 R;
    cv::Mat m1, m2;

    SanalKamera(double yaw_deg, double fov_deg, int w, int h, double egim_deg,
                const Mat3& egim_m, const Mat3& lens2_don)
        : gen(w), yuk(h) {
        f = (gen * 0.5) / std::tan((fov_deg * 0.5) * DEG2RAD);
        cx = gen * 0.5;
        cy = yuk * 0.5;

        double yr = yaw_deg * DEG2RAD;
        double pr = egim_deg * DEG2RAD;
        double sy = std::sin(yr), cy_ = std::cos(yr);
        double sp = std::sin(pr), cp = std::cos(pr);
        cv::Vec3d ileri(sy * cp, sp, cy_ * cp);
        cv::Vec3d sag(cy_, 0.0, -sy);
        cv::Vec3d asagi = ileri.cross(sag);
        if (asagi[1] > 0.0) asagi = -asagi;
        asagi /= cv::norm(asagi);
        for (int i = 0; i < 3; ++i) {
            R.m[i][0] = sag[i];
            R.m[i][1] = asagi[i];
            R.m[i][2] = ileri[i];
        }

        cv::Mat mx(yuk, gen, CV_32FC1), my(yuk, gen, CV_32FC1);
        for (int v = 0; v < yuk; ++v) {
            float* px = mx.ptr<float>(v);
            float* py = my.ptr<float>(v);
            double b = (v + 0.5 - cy) / f;
            for (int u = 0; u < gen; ++u) {
                double a = (u + 0.5 - cx) / f;
                cv::Vec3d isin = R.mul(cv::Vec3d(a, b, 1.0));
                isin /= std::max(cv::norm(isin), 1e-12);
                cv::Vec3d d = egim_m.mul(isin);
                cv::Vec3d c(-d[1], d[0], d[2]);
                bool on = c[2] >= 0.0;
                cv::Vec3d k = on ? c : lens2_don.mul(cv::Vec3d(-c[0], c[1], -c[2]));
                const double* L = on ? LENS1 : LENS2;
                double th = std::acos(std::max(-1.0, std::min(1.0, k[2])));
                double n = std::max(std::hypot(k[0], k[1]), 1e-12);
                double r = th * (1.0 + L[3] * (th * th - 1.0)) * L[2];
                px[u] = static_cast<float>(L[0] + k[0] / n * r);
                py[u] = static_cast<float>(L[1] - k[1] / n * r);
            }
        }
        cv::convertMaps(mx, my, m1, m2, CV_16SC2);
    }
};

// ---------------------------------------------------------------- ayarlar (tools/konum_olcum ile secildi)
struct Ayarlar {
    double kose_sigma = 0.0060;        // kose yonu gurultusu (rad)
    double ortak_sigma = 0.0030;       // ayni isaretin dort kosesinde ortak hata: mercek kalibrasyonu, bulaniklik (rad)
    double odo_yer_taban = 0.0040;     // m / kare
    double odo_yer_oran = 0.15;        // hareketin orani
    double odo_yaw_taban = 0.12;       // derece / kare
    double odo_yaw_oran = 0.12;
    double odo_yaw_yol = 10.0;         // ilerlerken yandaki esya paralaksindan dogan yon belirsizligi (derece / m)
    double duran_yer = 0.0001;         // robot dururken (m / kare)
    double duran_yaw = 0.002;          // derece / kare
    double guven_bas = 0.07, guven_son = 0.28;   // m: belirsizlik bunun altindayken guven 1, ustundeyken 0
    double goster_hareketli = 0.30;    // gosterilen pozun suzgece yaklasma payi (kare basina)
    double goster_duran = 0.05;
    double min_kenar_px = 11.0;        // 400x300 yuzde isaret kenari
    double kenar_kose = 1.0;           // koseler kenar dogrularindan (0: yalniz cornerSubPix)
    double red = 40.0;                 // bundan buyuk normalize hata (chi2 / 8) islenmez
    double odo_olcek = 1.04;           // zemin eslemesi hareketi bu kadar kisa olcuyor (17 Ara, iki turda 1,03 ve 1,05)
    double satir_okuma = -0.35;        // kamera satirlari sirayla okur: donerken ust ve alt satir arasi gecikme (kare)
    double ayni_bakis = 1.0;           // ayni yerden ust uste gorulen isaretin yeni bilgi sayilmama derecesi (0: hepsi yeni)
    double paralaks = 0.8;             // yandaki esyalarin tipik yakinligi (1/m)
    double egim_gezinme = 0.004;       // kamera elle oynayabilir: egim tahmini hep biraz aciktir (derece / kare)
    double egim_sigma = 0.20;          // tur basinda egimin belirsizligi (derece): kamera sabit, alti turda ayni deger cikti
    double sarsinti_olcek = 0.9;       // ufuktan olculen anlik sarsintinin isaretlerle uyusan payi
    double sarsinti_sonum = 0.95;      // olcum gelmezse sarsinti bu oranda soner (kare basina)
    double sarsinti_gurultu = 0.10;    // hareket ederken sarsintinin kare basina belirsizligi (derece)
    double sarsinti_olcum = 0.20;      // tek isaretin dikey yerinden okunan sarsintinin gurultusu (derece)
    double kor_sinir_kare = 1e9;       // isaretsizken zemin odometrisi surer (29 sn isaretsiz turda donuste ~12 cm hata)
} A;

// Suzgecteki isaret yerleri: 0-7 duz levha (0 Kapi), 8-13 iki yuzlu ayagin sol yuzu, 14-19 sag yuzu (kule 1..6).
// Basili numaralar: duz levha k, ayagin sol yuzu 10+k, sag yuzu 30+k. Her yuz suzgecte kendi yeriyle ogrenilir, oyun ikisini tek kule gorur.
// 17 ve 37 bilerek disarida: 36 bin karelik kayitta odadaki desenlerden 400 ve 76 kez yanlis okundular (secilenler toplam 2 kez).
constexpr int MAKS_ID = 20;
inline int yer_no(int id) { return id >= 0 && id <= 7 ? id : id >= 11 && id <= 16 ? id - 3 : id >= 31 && id <= 36 ? id - 17 : -1; }
inline int isaret_no(int yer) { return yer < 8 ? yer : yer < 14 ? yer + 3 : yer + 17; }
inline int kule_no(int yer) { return yer < 8 ? yer : yer < 14 ? yer - 7 : yer - 13; }
// Serbest baslangic (hizli oyun): Kapi sart degil, ilk yakin gorulen duz levha baslangic olur.
// Suzgec hep 0. yerden baslar, o levha ile 0 numara yalniz giriste ve cikista yer degistirir.
static int g_kok_istek = -2;    // -2: yalniz Kapi, -1: herhangi bir duz levha, k: basili k numarali levha
static int g_takas = -1;
inline int takas(int yer) { return g_takas <= 0 ? yer : yer == g_takas ? 0 : yer == 0 ? g_takas : yer; }
constexpr int ND = 5 + 4 * MAKS_ID;    // x, z, yaw, artik yan egim, artik ileri egim + isaret basina x, z, aci, y
using VecN = cv::Vec<double, ND>;
using MatN = cv::Matx<double, ND, ND>;

struct Tespit {
    int id = -1;                       // suzgecteki yer (yer_no), basili numara degil
    cv::Vec3d yon[4];                  // robot ekseninde kose yonleri (birim)
    double tx = 0, ty = 0, tz = 0, aci = 0;     // en iyi PnP cozumu (robot ekseni)
    double aci2 = 0;                            // ayna cozum
    double kenar_px = 0, err = 0, mesafe = 0, merkez_uzak = 0;
    bool belirsiz = false;
};

/// Henuz haritada olmayan bir isaretin, robot pozuyla birlikte saklanan gozlemi.
struct Gorus {
    double p[3];                       // robot pozu
    double ortak = 0;                  // o andaki poz belirsizligi (rad^2, isaretin tamamini birlikte kaydirir)
    double yon2 = 0, yer2 = 0;         // o andaki yon ve yer varyansi: kor yolda yalniz ilk gozlemden sonraki artisi onemlidir
    Tespit t;
    int n = 1;                         // ayni yerden kac kez
};

struct IsaretDurum {
    bool var = false;
    int gozlem = 0;
    int catisma = 0;                   // harita ile uyusmayan ust uste gozlem
    double taban = 0.0;                // haritaya girerken robotun kendi yer varyansi (kor yolda eklenen isaret robota gore yine nettir)
    // Ayni yerden kac kare ust uste goruldu: mercek ve baski hatasi her karede aynidir, tekrar yeni kanit degildir
    double bakis_x = 0, bakis_z = 0, bakis_yaw = 0;
    int bakis_n = 0;
    std::vector<Gorus> aday;           // haritaya girmeden once farkli yerlerden toplanan gozlemler
};

/// 360 derece seridin dilimlerinde olculen kaymalar.
struct Dilimler {
    static constexpr int NS = 16;
    double s[NS], w[NS], ph[NS];
    int n = 0, kaba = 0;
};

struct KonumMotoru {
    Mat3 lens2_don;
    double egim_yan_deg = EGIM_YAN;
    double egim_ileri_deg = EGIM_ILERI;
    Mat3 egim_m;
    std::vector<SanalKamera> yuzler;
    cv::aruco::ArucoDetector detector;
    cv::Mat nesne_pts;

    // Tur basindaki egim (montaj egimine gore artik, rad): onceki turda ogrenilen deger buradan verilir
    double bas_yan = 0.0, bas_ileri = 0.0;

    cv::Mat bev_m1, bev_m2, halka;
    cv::Mat pan_m1, pan_m2;
    cv::Mat hor_m1, hor_m2;

    cv::Mat prev_bev, prev_pan, prev_hor;
    cv::Mat bev_arka;                  // robotla birlikte giden goruntu (govde, anten, yansima)

    // Suzgec
    VecN X;
    MatN P;
    IsaretDurum isaret[MAKS_ID];
    bool inited = false;
    int gap_frames = 0;
    int kayip_kare = 0;                // isaret goruluyor ama hicbiri haritaya uymuyor
    double poz_guven = 0.0;
    // Gosterilen poz: suzgecle ayni odometriyle gider, aradaki farki yumusakca eritir
    double gx = 0.0, gz = 0.0, gyaw = 0.0;
    // Anlik sasi/hali egim sarsintisi: ufuk hareketiyle aninda izlenir, gorunen isaretlerin dikey yeriyle duzeltilir,
    // olcum yoksa sifira soner (EKF X[3..4]'u bozmaz). Yalniz ufukla izlemek hatayi 0,29, isaretle birlikte 0,13 derece birakti.
    double sarsinti_yan = 0.0, sarsinti_ileri = 0.0;
    double sars_p[3] = { 0.0, 0.0, 0.0 };   // belirsizlik (yan-yan, yan-ileri, ileri-ileri, rad^2)

    // Son karenin ham bilgisi (olcum duzenegi icin)
    double son_dx = 0, son_dz = 0, son_dyaw = 0, son_yay = 0;
    double son_droll = 0, son_dpitch = 0;
    std::vector<Tespit> son_tespit;

    KonumMotoru()
        : lens2_don(don_mat(LENS2_DON[0], LENS2_DON[1], LENS2_DON[2])),
          egim_m(don_mat(0.0, 0.0, EGIM_YAN).mul(don_mat(-EGIM_ILERI, 0.0, 0.0))),
          detector(cv::aruco::getPredefinedDictionary(cv::aruco::DICT_4X4_50), make_params()) {
        double h = KENAR * 0.5;
        nesne_pts = (cv::Mat_<double>(4, 3) <<
            -h,  h, 0.0,
             h,  h, 0.0,
             h, -h, 0.0,
            -h, -h, 0.0);

        lutlari_kur();
        sifirla();
    }

    static int mi(int id) { return 5 + 4 * id; }

    void sifirla() {
        X = VecN::all(0.0);
        P = MatN::zeros();
        for (auto& i : isaret) i = IsaretDurum{};
        // Kapi (ID 0) evin baslangicidir: konumu ve yonu sabit, yalniz yuksekligi olculur
        isaret[0].var = true;
        X[mi(0) + 3] = 0.30;
        P(mi(0) + 3, mi(0) + 3) = 0.30 * 0.30;
        X[3] = bas_yan;
        X[4] = bas_ileri;
        P(3, 3) = P(4, 4) = std::pow(A.egim_sigma * DEG2RAD, 2);
        inited = false;
        gap_frames = 0;
        kayip_kare = 0;
        poz_guven = 0.0;
        gx = gz = gyaw = 0.0;
        sarsinti_yan = sarsinti_ileri = 0.0;
        sars_p[0] = sars_p[2] = std::pow(0.2 * DEG2RAD, 2);
        sars_p[1] = 0.0;
        son_droll = son_dpitch = 0.0;
        prev_bev.release();
        prev_pan.release();
        prev_hor.release();
        bev_arka = cv::Mat::zeros(BEV_N, BEV_N, CV_32FC1);
        son_tespit.clear();
    }

    // ------------------------------------------------------------ tespit
    void tespit_et(const cv::Mat& gri, std::vector<Tespit>& cikti) const {
        std::vector<std::vector<Tespit>> yuz_sonuc(yuzler.size());
        // Yuzler birbirinden bagimsiz: ayni anda islenir
        cv::parallel_for_(cv::Range(0, static_cast<int>(yuzler.size())), [&](const cv::Range& ar) {
            for (int q = ar.start; q < ar.end; ++q) yuz_tespit(gri, yuzler[q], yuz_sonuc[q]);
        });
        std::map<int, Tespit> en_iyi;
        for (const auto& l : yuz_sonuc)
            for (const auto& t : l) {
                auto it = en_iyi.find(t.id);
                if (it == en_iyi.end() || t.merkez_uzak < it->second.merkez_uzak) en_iyi[t.id] = t;
            }
        cikti.clear();
        for (const auto& kv : en_iyi) cikti.push_back(kv.second);
        std::sort(cikti.begin(), cikti.end(), [](const Tespit& a, const Tespit& b) { return a.mesafe < b.mesafe; });
    }

    /// Koseler, isaretin dort kenarina oturtulan dogrularin kesisiminden bulunur. Kose noktasinin kendisi bulaniklikta
    /// iceri kayar (siyah karenin kosesi yuvarlanir): uzaktaki isaret kucuk, yani %3-5 daha uzak saniliyordu. Duz kenar ise
    /// bulanikliktan yerinden oynamaz (tools/isaret_uret/okunurluk.py olcek). Olmazsa eldeki koseler kalir.
    static bool kenardan_kose(const cv::Mat& g, std::vector<cv::Point2f>& k) {
        auto oku = [&](double x, double y) {
            int x0 = static_cast<int>(std::floor(x)), y0 = static_cast<int>(std::floor(y));
            if (x0 < 0 || y0 < 0 || x0 >= g.cols - 1 || y0 >= g.rows - 1) return -1.0;
            double fx = x - x0, fy = y - y0;
            const uchar* a = g.ptr<uchar>(y0) + x0;
            const uchar* c = g.ptr<uchar>(y0 + 1) + x0;
            return (a[0] * (1 - fx) + a[1] * fx) * (1 - fy) + (c[0] * (1 - fx) + c[1] * fx) * fy;
        };
        double ox = 0.25 * (k[0].x + k[1].x + k[2].x + k[3].x), oy = 0.25 * (k[0].y + k[1].y + k[2].y + k[3].y);
        double lp[4][2], ld[4][2];         // her kenarin dogrusu: bir nokta ve yon
        for (int j = 0; j < 4; ++j) {
            double px = k[j].x, py = k[j].y, dx = k[(j + 1) % 4].x - px, dy = k[(j + 1) % 4].y - py;
            double L = std::hypot(dx, dy);
            if (L < 6.0) return false;
            dx /= L; dy /= L;
            double nx = dy, ny = -dx;      // disariya bakan dikme
            if (nx * (px - ox) + ny * (py - oy) < 0.0) { nx = -nx; ny = -ny; }
            const int N = std::max(8, std::min(40, static_cast<int>(L)));
            const double pay = std::max(0.12, std::min(0.30, 2.0 / L));            // kose yakini kullanilmaz
            const double yari = std::max(1.25, std::min(2.5, L / 6.0 * 0.80));     // ic yanda siyah cerceveyi (kenarin altida biri) asmaz
            double a = 0.0, e = 0.0;       // dogrunun disariya kaymasi: a + e * s
            double ss[40], oo[40], ww[40];
            for (int tur = 0; tur < 3; ++tur) {
                int m = 0;
                for (int i = 0; i < N; ++i) {
                    double q = L * (pay + (1.0 - 2.0 * pay) * i / (N - 1)), o = a + e * q;
                    double bx = px + dx * q + nx * o, by = py + dy * q + ny * o;
                    double once = oku(bx - nx * yari, by - ny * yari), tg = 0.0, tx = 0.0;
                    bool disi = once < 0.0;
                    const int D = 10;
                    for (int z = 1; z <= D && !disi; ++z) {
                        double x = -yari + 2.0 * yari * z / D, simdi = oku(bx + nx * x, by + ny * x);
                        if (simdi < 0.0) { disi = true; break; }
                        double fark = simdi - once;
                        if (fark > 0.0) { tg += fark; tx += fark * (x - yari / D); }
                        once = simdi;
                    }
                    if (disi || tg < 14.0) continue;
                    ss[m] = q; oo[m] = o + tx / tg; ww[m] = tg; ++m;
                }
                if (m < 5) return false;
                double ya = 0.0, ye = 0.0;
                for (int gecis = 0; gecis < 2; ++gecis) {
                    double w = 0, x1 = 0, y1 = 0, xx = 0, xy = 0;
                    for (int i = 0; i < m; ++i) {
                        if (gecis && std::abs(oo[i] - ya - ye * ss[i]) > 0.6) continue;
                        w += ww[i]; x1 += ww[i] * ss[i]; y1 += ww[i] * oo[i]; xx += ww[i] * ss[i] * ss[i]; xy += ww[i] * ss[i] * oo[i];
                    }
                    double det = w * xx - x1 * x1;
                    if (w <= 0.0 || det < 1e-6 * w * w * L * L) return false;
                    ye = (w * xy - x1 * y1) / det;
                    ya = (y1 - ye * x1) / w;
                }
                a = ya; e = ye;
            }
            lp[j][0] = px + nx * a; lp[j][1] = py + ny * a;
            ld[j][0] = dx + nx * e; ld[j][1] = dy + ny * e;
        }
        cv::Point2f yeni[4];
        for (int j = 0; j < 4; ++j) {
            int o = (j + 3) % 4;           // j. kose: onceki kenar ile j. kenarin kesisimi
            double det = ld[o][0] * ld[j][1] - ld[o][1] * ld[j][0];
            if (std::abs(det) < 0.15) return false;
            double t = ((lp[j][0] - lp[o][0]) * ld[j][1] - (lp[j][1] - lp[o][1]) * ld[j][0]) / det;
            yeni[j] = cv::Point2f(static_cast<float>(lp[o][0] + t * ld[o][0]), static_cast<float>(lp[o][1] + t * ld[o][1]));
            if (std::hypot(yeni[j].x - k[j].x, yeni[j].y - k[j].y) > 2.0) return false;
        }
        for (int j = 0; j < 4; ++j) k[j] = yeni[j];
        return true;
    }

    void yuz_tespit(const cv::Mat& gri, const SanalKamera& yuz, std::vector<Tespit>& cikti) const {
        cv::Mat yuz_gri;
        cv::remap(gri, yuz_gri, yuz.m1, yuz.m2, cv::INTER_LINEAR, cv::BORDER_CONSTANT, cv::Scalar(0));
        std::vector<std::vector<cv::Point2f>> koseler;
        std::vector<int> idler;
        detector.detectMarkers(yuz_gri, koseler, idler);
        if (idler.empty()) return;
        cv::Mat Kc = (cv::Mat_<double>(3, 3) << yuz.f, 0.0, yuz.cx, 0.0, yuz.f, yuz.cy, 0.0, 0.0, 1.0);
        for (size_t idx = 0; idx < idler.size(); ++idx) {
            int iid = yer_no(idler[idx]);
            auto& k = koseler[idx];
            if (iid < 0 || k.size() != 4) continue;
            if (A.kenar_kose > 0.5) kenardan_kose(yuz_gri, k);
            Tespit t;
            t.id = iid;
            cv::Mat img_pts(4, 2, CV_64FC1);
            double mx_c = 0.0, my_c = 0.0;
            for (int j = 0; j < 4; ++j) {
                // Harita piksel merkezini (u + 0.5) kullanir, tespit tam sayi koordinat verir
                double u = k[j].x + 0.5, v = k[j].y + 0.5;
                img_pts.at<double>(j, 0) = u;
                img_pts.at<double>(j, 1) = v;
                mx_c += u * 0.25;
                my_c += v * 0.25;
                t.kenar_px += std::hypot(k[j].x - k[(j + 1) % 4].x, k[j].y - k[(j + 1) % 4].y) * 0.25;
                cv::Vec3d d = yuz.R.mul(cv::Vec3d((u - yuz.cx) / yuz.f, (v - yuz.cy) / yuz.f, 1.0));
                t.yon[j] = d / cv::norm(d);
            }
            if (t.kenar_px < A.min_kenar_px) continue;
            t.merkez_uzak = std::abs(mx_c - yuz.cx) + std::abs(my_c - yuz.cy);

            std::vector<cv::Mat> rvecs, tvecs;
            cv::Mat reproj_err;
            int nsol = 0;
            try {
                nsol = cv::solvePnPGeneric(nesne_pts, img_pts, Kc, cv::noArray(), rvecs, tvecs, false,
                                           cv::SOLVEPNP_IPPE_SQUARE, cv::noArray(), cv::noArray(), reproj_err);
            } catch (...) {
                continue;
            }
            double p1 = 1e9, p2 = 1e9;
            for (int s = 0; s < nsol; ++s) {
                double err = reproj_err.at<double>(s, 0);
                cv::Mat Rm;
                cv::Rodrigues(rvecs[s], Rm);
                cv::Vec3d nr = yuz.R.mul(cv::Vec3d(Rm.at<double>(0, 2), Rm.at<double>(1, 2), Rm.at<double>(2, 2)));
                double egim = std::asin(std::min(1.0, std::abs(nr[1]))) * RAD2DEG;
                if (err > 1.5 || egim > 35.0) continue;
                cv::Vec3d tr = yuz.R.mul(cv::Vec3d(tvecs[s].at<double>(0), tvecs[s].at<double>(1), tvecs[s].at<double>(2)));
                double nx = nr[0], nz = nr[2];
                if (nx * (-tr[0]) + nz * (-tr[2]) < 0.0) { nx = -nx; nz = -nz; }
                double puan = err + 0.1 * egim, ac = std::atan2(nx, nz);
                if (puan < p1) {
                    p2 = p1; t.aci2 = t.aci;
                    p1 = puan; t.aci = ac; t.err = err;
                    t.tx = tr[0]; t.ty = tr[1]; t.tz = tr[2];
                } else if (puan < p2) {
                    p2 = puan; t.aci2 = ac;
                }
            }
            if (p1 > 1e8) continue;
            if (p2 > 1e8) t.aci2 = t.aci;
            t.belirsiz = p2 < 1.3 * p1 + 0.1;
            t.mesafe = std::hypot(t.tx, t.tz);
            cikti.push_back(t);
        }
    }

    // ------------------------------------------------------------ olcum modeli
    /// Durum s icin isaretin 4 kosesinin beklenen yonu ile olculen yon arasindaki fark (8 sayi, radyan).
    static void artik(const double* p, const double* m, const double* egim, const Tespit& t, double* r) {
        static const double KO[4][2] = { { -0.5, 0.5 }, { 0.5, 0.5 }, { 0.5, -0.5 }, { -0.5, -0.5 } };
        double sx = -std::cos(m[2]), sz = std::sin(m[2]);       // isarete bakana gore sag
        double c = std::cos(p[2]), s = std::sin(p[2]);
        for (int j = 0; j < 4; ++j) {
            double wx = m[0] + KO[j][0] * KENAR * sx - p[0];
            double wz = m[1] + KO[j][0] * KENAR * sz - p[1];
            double wy = m[3] + KO[j][1] * KENAR - H_KAM;
            double rx = wx * c - wz * s, rz = wx * s + wz * c;
            double ex = rx - egim[0] * wy, ey = wy + egim[0] * rx + egim[1] * rz, ez = rz - egim[1] * wy;
            double n = std::sqrt(ex * ex + ey * ey + ez * ez);
            const cv::Vec3d& o = t.yon[j];
            double ce = std::hypot(o[0], o[2]);
            r[j] = wrap_rad(std::atan2(o[0], o[2]) - std::atan2(ex, ez)) * ce;
            r[4 + j] = std::asin(std::max(-1.0, std::min(1.0, o[1]))) - std::asin(std::max(-1.0, std::min(1.0, ey / n)));
        }
    }

    cv::Matx<double, 8, 8> olcum_gurultusu(double carpan) const {
        cv::Matx<double, 8, 8> R = cv::Matx<double, 8, 8>::zeros();
        for (int i = 0; i < 8; ++i)
            for (int j = 0; j < 8; ++j) {
                if ((i < 4) != (j < 4)) continue;
                R(i, j) = carpan * (A.ortak_sigma * A.ortak_sigma + (i == j ? A.kose_sigma * A.kose_sigma : 0.0));
            }
        return R;
    }

    /// Bir isaret gozlemini suzgece isler. Doner: normalize hata karesi (serbestlik basina), uyumsuzsa islemez.
    double guncelle(const Tespit& t, double red_siniri, bool& islendi, double carpan = 1.0) {
        islendi = false;
        const int b = mi(t.id);
        double r0[8], r1[8];
        artik(&X[0], &X[b], &X[3], t, r0);
        // Sayisal turev: yalniz 9 durum etkiler (poz 3, egim 2, isaret 4)
        int idx[9] = { 0, 1, 2, 3, 4, b, b + 1, b + 2, b + 3 };
        cv::Matx<double, 8, 9> H;
        for (int k = 0; k < 9; ++k) {
            VecN Y = X;
            Y[idx[k]] += 1e-5;
            artik(&Y[0], &Y[b], &Y[3], t, r1);
            for (int i = 0; i < 8; ++i) H(i, k) = -(r1[i] - r0[i]) / 1e-5;
        }
        // PHt (ND x 8) ve S (8 x 8)
        cv::Matx<double, ND, 8> PHt = cv::Matx<double, ND, 8>::zeros();
        for (int i = 0; i < ND; ++i)
            for (int k = 0; k < 9; ++k) {
                double pk = P(i, idx[k]);
                if (pk == 0.0) continue;
                for (int j = 0; j < 8; ++j) PHt(i, j) += pk * H(j, k);
            }
        cv::Matx<double, 8, 8> HPH = cv::Matx<double, 8, 8>::zeros();
        for (int i = 0; i < 8; ++i)
            for (int j = 0; j < 8; ++j)
                for (int k = 0; k < 9; ++k) HPH(i, j) += H(i, k) * PHt(idx[k], j);
        cv::Vec<double, 8> r(r0);
        auto Si = (HPH + olcum_gurultusu(carpan)).inv(cv::DECOMP_CHOLESKY);
        double nis = r.dot(Si * r) / 8.0;
        if (!(nis < red_siniri)) return nis;
        // Beklenenden biraz buyuk hata: olcumun agirligi orantili azalir (bulanik kare, kismi ortulme)
        if (nis > 2.0) Si = (HPH + olcum_gurultusu(carpan * nis / 2.0)).inv(cv::DECOMP_CHOLESKY);
        cv::Matx<double, ND, 8> K = PHt * Si;
        X += K * r;
        X[2] = wrap_rad(X[2]);
        X[b + 2] = wrap_rad(X[b + 2]);
        for (int i = 0; i < ND; ++i)          // P -= K * PHt' (buyuk gecici matris yigina konmadan)
            for (int j = 0; j < ND; ++j) {
                double v = 0.0;
                for (int k = 0; k < 8; ++k) v += K(i, k) * PHt(j, k);
                P(i, j) -= v;
            }
        for (int i = 0; i < ND; ++i)
            for (int j = 0; j < i; ++j) P(i, j) = P(j, i) = 0.5 * (P(i, j) + P(j, i));
        for (int i = 0; i < ND; ++i) if (P(i, i) < 0.0) P(i, i) = 0.0;
        islendi = true;
        return nis;
    }

    /// Tek isaretten robot pozu (PnP), X'e yazilir ve poz belirsizligi acilir. Harita korunur.
    void pozu_kur(const Tespit& t) {
        const int b = mi(t.id);
        double en = 1e18;
        cv::Vec3d sec;
        // Iki ayna cozumden koselere daha iyi oturani sec (yakinlastirarak)
        for (double ac : { t.aci, t.aci2 }) {
            double yaw = wrap_rad(X[b + 2] - ac);
            double c = std::cos(yaw), s = std::sin(yaw);
            cv::Vec3d p(X[b] - (t.tx * c + t.tz * s), X[b + 1] - (-t.tx * s + t.tz * c), yaw);
            double m[4] = { X[b], X[b + 1], X[b + 2], H_KAM + t.ty };
            double egim[2] = { X[3], X[4] }, r[8], r1[8];
            for (int it = 0; it < 8; ++it) {
                artik(&p[0], m, egim, t, r);
                cv::Matx<double, 8, 4> J;
                for (int k = 0; k < 4; ++k) {
                    cv::Vec3d q = p;
                    double m2[4] = { m[0], m[1], m[2], m[3] };
                    if (k < 3) q[k] += 1e-5; else m2[3] += 1e-5;
                    artik(&q[0], m2, egim, t, r1);
                    for (int i = 0; i < 8; ++i) J(i, k) = -(r1[i] - r[i]) / 1e-5;
                }
                cv::Vec<double, 8> rv(r);
                cv::Matx44d N = J.t() * J + cv::Matx44d::eye() * 1e-7;
                cv::Vec4d d = N.inv(cv::DECOMP_CHOLESKY) * (J.t() * rv);
                double boy = std::hypot(d[0], d[1]);
                double kis = boy > 0.3 ? 0.3 / boy : 1.0;
                for (int k = 0; k < 3; ++k) p[k] += kis * d[k];
                m[3] += kis * d[3];
            }
            artik(&p[0], m, egim, t, r);
            double h = 0.0;
            for (double q : r) h += q * q;
            if (h < en) { en = h; sec = p; }
        }
        for (int k = 0; k < 3; ++k) {
            X[k] = k == 2 ? wrap_rad(sec[k]) : sec[k];
            for (int j = 0; j < ND; ++j) P(k, j) = P(j, k) = 0.0;
        }
        P(0, 0) = P(1, 1) = 0.15 * 0.15;
        P(2, 2) = std::pow(8.0 * DEG2RAD, 2);
    }

    /// Yeni isareti, farkli yerlerden toplanan gozlemlerden cozulmus yeriyle (m: x z aci y, C: 4x4 belirsizlik) haritaya koyar.
    void isaret_ekle(int id, const double* m, const cv::Matx44d& C) {
        const int b = mi(id);
        double wx = m[0] - X[0], wz = m[1] - X[1];
        for (int k = 0; k < 4; ++k)
            for (int j = 0; j < ND; ++j) P(b + k, j) = P(j, b + k) = 0.0;
        for (int k = 0; k < 4; ++k) X[b + k] = k == 2 ? wrap_rad(m[k]) : m[k];
        // Poz belirsizligi isarete aynen tasinir (capraz terimlerle)
        cv::Matx33d G(1, 0, wz, 0, 1, -wx, 0, 0, 1);
        for (int j = 0; j < ND; ++j) {
            if (j >= b && j < b + 4) continue;
            for (int k = 0; k < 3; ++k) {
                double v = 0.0;
                for (int q = 0; q < 3; ++q) v += G(k, q) * P(q, j);
                P(b + k, j) = P(j, b + k) = v;
            }
        }
        cv::Matx33d Pp;
        for (int i = 0; i < 3; ++i) for (int j = 0; j < 3; ++j) Pp(i, j) = P(i, j);
        cv::Matx33d Pm = G * Pp * G.t();
        for (int i = 0; i < 4; ++i)
            for (int j = 0; j < 4; ++j) P(b + i, b + j) = C(i, j) + (i < 3 && j < 3 ? Pm(i, j) : 0.0);
        auto& d = isaret[id];
        d.var = true;
        d.gozlem = 5;
        d.catisma = 0;
        d.bakis_n = 0;
        d.taban = serbest() ? std::max(Pm(0, 0), Pm(1, 1)) : 0.0;
        d.aday.clear();
    }

    /// Hizli oyun (Kapi sart degil): robot yerinden emin degilken de yeni isaret ogrenilir, robot ona tutunur. Yoksa isaretler
    /// apacik gorunurken "goremiyorum" deyip kaliyordu (26 Ara telefon kaydi, 70 sn). Belirsizlik isarete capraz terimlerle tasinir,
    /// eski bir isaret yeniden gorulunce ikisi birlikte duzelir.
    static bool serbest() { return g_kok_istek != -2; }

    /// Bir baslangictan isaretin yerini gozlemlere oturtur. Doner: agirlikli ortalama normalize hata.
    double aday_coz(const std::vector<Gorus>& g, double* m, cv::Matx44d& C) const {
        const double s2 = A.kose_sigma * A.kose_sigma;
        double hata = 1e18, lam = 1e-4;
        for (int it = 0; it < 25; ++it) {
            cv::Matx44d N = cv::Matx44d::zeros();
            cv::Vec4d v(0, 0, 0, 0);
            double h = 0.0, w_top = 0.0, r[8], r1[8];
            for (const auto& q : g) {
                double w = 1.0 + std::log(static_cast<double>(q.n));
                artik(q.p, m, &X[3], q.t, r);
                // Beyazlatma: R = s2 I + c 11' (yatay ve dikey dortluler ayri). Ortak kayma az, bicim cok bilgi tasir
                double ky = 1.0 - std::sqrt(s2 / (s2 + 4.0 * (A.ortak_sigma * A.ortak_sigma + q.ortak)));
                double kd = 1.0 - std::sqrt(s2 / (s2 + 4.0 * A.ortak_sigma * A.ortak_sigma));
                auto beyaz = [&](double* v) {
                    double a1 = 0.25 * (v[0] + v[1] + v[2] + v[3]) * ky, a2 = 0.25 * (v[4] + v[5] + v[6] + v[7]) * kd;
                    for (int i = 0; i < 4; ++i) { v[i] -= a1; v[4 + i] -= a2; }
                };
                cv::Matx<double, 8, 4> J;
                for (int k = 0; k < 4; ++k) {
                    double m2[4] = { m[0], m[1], m[2], m[3] };
                    m2[k] += 1e-5;
                    artik(q.p, m2, &X[3], q.t, r1);
                    for (int i = 0; i < 8; ++i) r1[i] = -(r1[i] - r[i]) / 1e-5;
                    beyaz(r1);
                    for (int i = 0; i < 8; ++i) J(i, k) = r1[i];
                }
                beyaz(r);
                double e = 0.0;
                for (double z : r) e += z * z / s2 / 8.0;
                h += w * 4.0 * std::log1p(e / 4.0);
                w_top += w;
                double kw = w / (1.0 + e / 4.0);
                N += kw * (J.t() * J);
                v += kw * (J.t() * cv::Vec<double, 8>(r));
            }
            hata = h / std::max(w_top, 1e-9);
            cv::Matx44d N2 = N;
            for (int k = 0; k < 4; ++k) N2(k, k) *= 1.0 + lam;
            N2 += cv::Matx44d::eye() * 1e-9;
            cv::Vec4d d = N2.inv(cv::DECOMP_CHOLESKY) * v;
            double boy = std::hypot(d[0], d[1]), kis = std::min(1.0, std::min(0.4 / std::max(boy, 1e-9), 0.5 / std::max(std::abs(d[2]), 1e-9)));
            for (int k = 0; k < 4; ++k) m[k] += kis * d[k];
            if (boy < 1e-5 && std::abs(d[2]) < 1e-5) {
                C = (N * (1.0 / s2) + cv::Matx44d::eye() * 1e-3).inv(cv::DECOMP_CHOLESKY);
                break;
            }
            C = (N * (1.0 / s2) + cv::Matx44d::eye() * 1e-3).inv(cv::DECOMP_CHOLESKY);
        }
        m[2] = wrap_rad(m[2]);
        return hata;
    }

    /// Isaretin gozlemini biriktirir. Iki ayna yorumdan biri acikca ustun olunca ve yer netlesince haritaya koyar.
    /// Boylece kule bir kez, dogru yerde belirir. Belirsizken hic gosterilmez.
    void aday_isle(const Tespit& t) {
        auto& g = isaret[t.id].aday;
        double dx = g.empty() ? 1e9 : X[0] - g.back().p[0], dz = g.empty() ? 0 : X[1] - g.back().p[1];
        double da = g.empty() ? 0 : std::abs(wrap_rad(X[2] - g.back().p[2]));
        if (!g.empty() && std::hypot(dx, dz) < 0.03 && da < 4.0 * DEG2RAD) {
            if (++g.back().n > 400) g.back().n = 400;
            if (t.err < g.back().t.err) g.back().t = t;
        } else {
            if (g.size() >= 60) g.erase(g.begin());
            const double yon2 = P(2, 2), yer2 = std::max(P(0, 0), P(1, 1));
            if (serbest())      // aradaki yolda cok kayildiysa eski bakis artik ise yaramaz
                while (!g.empty() && (yon2 - g.front().yon2 > std::pow(6.0 * DEG2RAD, 2) || yer2 - g.front().yer2 > 0.15 * 0.15)) g.erase(g.begin());
            Gorus q;
            q.yon2 = yon2; q.yer2 = yer2;
            for (int k = 0; k < 3; ++k) q.p[k] = X[k];
            const double y0 = serbest() && !g.empty() ? g.front().yon2 : serbest() ? yon2 : 0.0, k0 = serbest() && !g.empty() ? g.front().yer2 : serbest() ? yer2 : 0.0;
            q.ortak = std::max(0.0, yon2 - y0) + std::max(0.0, yer2 - k0) / std::max(0.25, t.mesafe * t.mesafe);
            q.t = t;
            g.push_back(q);
        }
        int kare = 0;
        double en_yakin = 1e9;
        const Gorus* y = nullptr;
        for (const auto& q : g) {
            kare += q.n;
            if (q.t.mesafe < en_yakin) { en_yakin = q.t.mesafe; y = &q; }
        }
        if (kare < 4) return;
        double c = std::cos(y->p[2]), s = std::sin(y->p[2]);
        double wx = y->p[0] + y->t.tx * c + y->t.tz * s, wz = y->p[1] - y->t.tx * s + y->t.tz * c;
        double yuk = std::max(0.05, std::min(1.6, H_KAM + y->t.ty));
        // Baslangiclar: iki ayna cozum ve isaretin bakisa gore simetrigi
        double bak = std::atan2(y->p[0] - wx, y->p[1] - wz);
        double ilk[3] = { wrap_rad(y->p[2] + y->t.aci), wrap_rad(y->p[2] + y->t.aci2), 0.0 };
        ilk[2] = wrap_rad(2.0 * bak - ilk[0]);
        double en = 1e18, iki = 1e18, sec[4] = { 0, 0, 0, 0 };
        cv::Matx44d Cs = cv::Matx44d::eye();
        double ms[3][4], hs[3];
        cv::Matx44d cs[3];
        for (int k = 0; k < 3; ++k) {
            ms[k][0] = wx; ms[k][1] = wz; ms[k][2] = ilk[k]; ms[k][3] = yuk;
            hs[k] = aday_coz(g, ms[k], cs[k]);
            if (hs[k] < en) { en = hs[k]; for (int q = 0; q < 4; ++q) sec[q] = ms[k][q]; Cs = cs[k]; }
        }
        for (int k = 0; k < 3; ++k)
            if (std::abs(wrap_rad(ms[k][2] - sec[2])) > 8.0 * DEG2RAD) iki = std::min(iki, hs[k]);
        double ys = std::sqrt(std::max(Cs(0, 0), Cs(1, 1))), as = std::sqrt(Cs(2, 2));
        bool ayrik = iki > 1e17 || (iki > 1.8 * en + 0.4);
        bool uzak_tamam = (en < 4.0 && ayrik && ys < 0.06 && as < 7.0 * DEG2RAD);
        bool yakin_net = (en_yakin < 1.65 && kare >= 6 && en < 2.2 && ys < 0.10 && as < 14.0 * DEG2RAD && (iki > 1e17 || iki > 1.35 * en + 0.15));
        if (uzak_tamam || yakin_net) {
            // Gozlemlerdeki ortak hata payi (mercek, baski): belirsizlik oldugundan az gorunmesin
            double aciEk = uzak_tamam ? 2.0 * DEG2RAD : 4.0 * DEG2RAD;
            Cs(0, 0) += 0.02 * 0.02; Cs(1, 1) += 0.02 * 0.02; Cs(2, 2) += std::pow(aciEk, 2); Cs(3, 3) += 0.01 * 0.01;
            isaret_ekle(t.id, sec, Cs);
        }
    }

    double yer_sigma(int id) const {
        const int b = mi(id);
        return std::sqrt(std::max(P(b, b), P(b + 1, b + 1)));
    }

    /// Disari verilecek kadar net mi? (kule buna gore belirir)
    bool isaret_net(int id) const {
        const int b = mi(id);
        return isaret[id].var && (id == 0 || (std::sqrt(std::max(0.0, std::pow(yer_sigma(id), 2) - isaret[id].taban)) < 0.25));
    }

    /// Ayni yerden kacinci bakis: olcumun gurultusu bununla carpilir, toplam kanit logaritmik artar.
    double bakis_carpani(IsaretDurum& d) const {
        if (d.bakis_n == 0 || std::hypot(X[0] - d.bakis_x, X[1] - d.bakis_z) > 0.05 || std::abs(wrap_rad(X[2] - d.bakis_yaw)) > 4.0 * DEG2RAD) {
            d.bakis_x = X[0]; d.bakis_z = X[1]; d.bakis_yaw = X[2];
            d.bakis_n = 0;
        }
        return 1.0 + A.ayni_bakis * d.bakis_n++;
    }

    // ------------------------------------------------------------ sarsinti
    void sarsinti_ongor(double droll_deg, double dpitch_deg, double sonum, double q) {
        constexpr double MAKS_SARS = 2.0 * DEG2RAD;
        double g = A.sarsinti_olcek * DEG2RAD;
        sarsinti_yan = std::max(-MAKS_SARS, std::min(MAKS_SARS, sonum * (sarsinti_yan + g * droll_deg)));
        sarsinti_ileri = std::max(-MAKS_SARS, std::min(MAKS_SARS, sonum * (sarsinti_ileri + g * dpitch_deg)));
        for (double& p : sars_p) p *= sonum * sonum;
        sars_p[0] += q * q;
        sars_p[2] += q * q;
    }

    /// Haritadaki isaret, yavas egimle beklenenden ne kadar yukarida ya da asagida gorunuyor? Fark anlik sarsintidir.
    void sarsinti_duzelt(const Tespit& t) {
        double r[8];
        artik(&X[0], &X[mi(t.id)], &X[3], t, r);
        double v = 0.25 * (r[4] + r[5] + r[6] + r[7]);
        if (std::abs(v) > 3.0 * DEG2RAD) return;           // yanlis okuma
        double b = std::atan2(t.tx, t.tz), hy = std::sin(b), hi = std::cos(b);
        double py = sars_p[0] * hy + sars_p[1] * hi, pi = sars_p[1] * hy + sars_p[2] * hi;
        double s = hy * py + hi * pi + std::pow(A.sarsinti_olcum * DEG2RAD, 2);
        double fark = v - hy * sarsinti_yan - hi * sarsinti_ileri;
        sarsinti_yan += py / s * fark;
        sarsinti_ileri += pi / s * fark;
        sars_p[0] -= py * py / s;
        sars_p[1] -= py * pi / s;
        sars_p[2] -= pi * pi / s;
    }

    // ------------------------------------------------------------ odometri
    void ongor(double dx, double dz, double dy_deg, double droll_deg, double dpitch_deg, double guc, bool duruyor) {
        dx *= A.odo_olcek;
        dz *= A.odo_olcek;
        double d = std::hypot(dx, dz);
        bool sabit = duruyor && d < 0.0022 && std::abs(dy_deg) < 0.35
                     && std::abs(droll_deg) < 0.12 && std::abs(dpitch_deg) < 0.12;
        double dy = dy_deg * DEG2RAD;
        double sp, sy;
        if (sabit) {
            dx = dz = dy = 0.0;
            sp = A.duran_yer;
            sy = A.duran_yaw * DEG2RAD;
            sarsinti_ongor(0.0, 0.0, 0.97, 0.01 * DEG2RAD);
        } else {
            sp = std::hypot(A.odo_yer_taban, A.odo_yer_oran * d);
            sy = std::sqrt(A.odo_yaw_taban * A.odo_yaw_taban + std::pow(A.odo_yaw_oran * dy_deg, 2) + std::pow(A.odo_yaw_yol * d, 2)) * DEG2RAD;
            if (guc < 0.25) sp = std::max(sp, 0.03);          // zemin dokusu okunamadi
            sarsinti_ongor(droll_deg, dpitch_deg, A.sarsinti_sonum, A.sarsinti_gurultu * DEG2RAD);
        }
        if (gap_frames > A.kor_sinir_kare) dx = dz = 0.0;
        double ym = X[2] + 0.5 * dy, c = std::cos(ym), s = std::sin(ym);
        double wx = dx * c + dz * s, wz = -dx * s + dz * c;
        X[0] += wx;
        X[1] += wz;
        X[2] = wrap_rad(X[2] + dy);
        // F = I + [d(konum)/d(yaw)] : x' = x + wz*yaw, z' = z - wx*yaw
        for (int j = 0; j < ND; ++j) {
            P(0, j) += wz * P(2, j);
            P(1, j) += -wx * P(2, j);
        }
        for (int j = 0; j < ND; ++j) {
            P(j, 0) += wz * P(j, 2);
            P(j, 1) += -wx * P(j, 2);
        }
        P(0, 0) += sp * sp;
        P(1, 1) += sp * sp;
        P(2, 2) += sy * sy;
        P(3, 3) += std::pow(A.egim_gezinme * DEG2RAD, 2);
        P(4, 4) += std::pow(A.egim_gezinme * DEG2RAD, 2);

        double gm = gyaw + 0.5 * dy, gc = std::cos(gm), gs = std::sin(gm);
        gx += dx * gc + dz * gs;
        gz += -dx * gs + dz * gc;
        gyaw = wrap_rad(gyaw + dy);
        hareketli = !sabit;
    }
    bool hareketli = false;

    // ------------------------------------------------------------ kare
    int adim_uygula(std::vector<Tespit> gor, double& min_d) {
        // Kose yonlerini karenin orta satirinin anina tasi (robot donerken satirlar farkli anda okunur)
        if (hareketli && std::abs(son_dyaw) > 0.2)
            for (auto& t : gor)
                for (auto& y : t.yon) {
                    float u, v;
                    yon_piksel(y, u, v);
                    double a = son_dyaw * DEG2RAD * A.satir_okuma * (v - 320.0) / HAM_YUK, c = std::cos(a), q = std::sin(a);
                    y = cv::Vec3d(y[0] * c + y[2] * q, y[1], -y[0] * q + y[2] * c);
                }
        int bilinen = 0;
        min_d = -1.0;
        if (!inited) {
            for (const auto& t : gor) {
                // Ilk kilit yalniz Kapi'dan, yakin ve net gorulunce
                if (t.id != 0 || t.mesafe > 3.0) continue;
                X[mi(0) + 3] = H_KAM + t.ty;
                pozu_kur(t);
                inited = true;
                bool ok;
                guncelle(t, 1e9, ok);
                gx = X[0]; gz = X[1]; gyaw = X[2];
                sarsinti_yan = sarsinti_ileri = 0.0;
                poz_guven = 1.0;
            }
            if (!inited) return 0;
        }
        int uyumsuz = 0;
        const Tespit* yakin_uyumsuz = nullptr;
        std::vector<const Tespit*> yeni, islenen;
        for (const auto& t : gor) {
            auto& d = isaret[t.id];
            if (!d.var) { yeni.push_back(&t); continue; }
            bool ok;
            // Uzun kor bolumden sonra belirsizlik zaten buyur, sinir sabit kalabilir
            guncelle(t, A.red, ok, bakis_carpani(d));
            if (ok) {
                bilinen++;
                d.gozlem++;
                d.catisma = 0;
                if (min_d < 0.0 || t.mesafe < min_d) min_d = t.mesafe;
                islenen.push_back(&t);
            } else {
                d.catisma++;
                uyumsuz++;
                if (yakin_uyumsuz == nullptr) yakin_uyumsuz = &t;
            }
        }
        if (bilinen > 0) {
            kayip_kare = 0;
            // Digerleri uyusurken inatla uymayan isaret: kagidin yeri degismis, yeniden ogren
            for (const auto& t : gor)
                if (t.id != 0 && isaret[t.id].var && isaret[t.id].catisma >= 15) {
                    isaret[t.id] = IsaretDurum{};
                    const int b = mi(t.id);
                    for (int k = 0; k < 4; ++k) for (int j = 0; j < ND; ++j) P(b + k, j) = P(j, b + k) = 0.0;
                }
        } else if (uyumsuz > 0) {
            // Gorulen hicbir isaret uymuyor: robot elle tasinmis ya da odometri kaymis
            if (++kayip_kare >= 5 && isaret_net(yakin_uyumsuz->id)) {
                pozu_kur(*yakin_uyumsuz);
                bool ok;
                guncelle(*yakin_uyumsuz, 1e9, ok);
                kayip_kare = 0;
                bilinen = 1;
                min_d = yakin_uyumsuz->mesafe;
            }
        }
        // Kor yoldan sonra konum yerine otururken eski adaylarin bakis yerleri gecersiz kalir
        if (serbest() && bilinen > 0 && gap_frames > 20) for (auto& i : isaret) if (!i.var) i.aday.clear();
        gap_frames = bilinen > 0 ? 0 : gap_frames + 1;
        for (const auto* t : islenen) if (isaret_net(t->id)) sarsinti_duzelt(*t);

        // Yeni isaret: poz taze bir isaretle biliniyorken gozlemleri biriktirilir
        bool poz_net = std::sqrt(std::max(P(0, 0), P(1, 1))) < 0.15 && std::sqrt(P(2, 2)) < 6.0 * DEG2RAD;
        // Robot hizli donerken goruntu ezilir, bu kareler yer ogrenmeye katilmaz
        if ((poz_net || serbest()) && std::abs(son_dyaw) < 2.0)
            for (const auto* y : yeni) aday_isle(*y);

        // Gosterilen poz suzgece yumusakca yaklasir. Buyuk fark (yeniden kilit) daha hizli kapanir
        double ex = X[0] - gx, ez = X[1] - gz, ey = wrap_rad(X[2] - gyaw);
        double buyuk = std::max(std::hypot(ex, ez) / 0.25, std::abs(ey) / (12.0 * DEG2RAD));
        if (buyuk > 2.5) {
            gx = X[0]; gz = X[1]; gyaw = X[2];
        } else {
            double k = hareketli ? A.goster_hareketli : A.goster_duran;
            k = std::min(0.5, k * (1.0 + 2.0 * buyuk));
            gx += k * ex; gz += k * ez; gyaw = wrap_rad(gyaw + k * ey);
        }

        // Guven, suzgecin kendi belirsizliginden gelir: 1 m otedeki bir nesnenin ekranda ne kadar yanlis yerde
        // durabilecegi. Robot dururken artmaz, isaretsiz suruste yol aldikca yavasca dusen guven verir.
        double hedef = 1.0;
        if (gap_frames > 0) {
            double belirsiz = std::sqrt(std::max(P(0, 0), P(1, 1)) + P(2, 2));
            hedef = std::min(1.0, std::max(0.0, 1.0 - (belirsiz - A.guven_bas) / (A.guven_son - A.guven_bas)));
        }
        poz_guven += 0.25 * (hedef - poz_guven);
        return bilinen;
    }

    void lutlari_kur() {
        egim_m = don_mat(0.0, 0.0, egim_yan_deg).mul(don_mat(-egim_ileri_deg, 0.0, 0.0));
        yuzler.clear();
        for (int yaw_deg = 0; yaw_deg < 360; yaw_deg += 60)
            yuzler.emplace_back(yaw_deg, 80.0, 400, 300, 15.0, egim_m, lens2_don);
        build_bev_lut();
        build_pan_lut();
        build_hor_lut();
        prev_bev.release();
        prev_pan.release();
        prev_hor.release();
    }

    static cv::aruco::DetectorParameters make_params() {
        cv::aruco::DetectorParameters p;
        p.cornerRefinementMethod = cv::aruco::CORNER_REFINE_SUBPIX;
        p.errorCorrectionRate = 0.0;
        return p;
    }

    void yon_piksel(const cv::Vec3d& dir, float& out_u, float& out_v) const {
        cv::Vec3d d = egim_m.mul(dir);
        cv::Vec3d c(-d[1], d[0], d[2]);
        bool on = c[2] >= 0.0;
        cv::Vec3d k = on ? c : lens2_don.mul(cv::Vec3d(-c[0], c[1], -c[2]));
        const double* L = on ? LENS1 : LENS2;
        double th = std::acos(std::max(-1.0, std::min(1.0, k[2])));
        double n = std::max(std::hypot(k[0], k[1]), 1e-12);
        double r = th * (1.0 + L[3] * (th * th - 1.0)) * L[2];
        out_u = static_cast<float>(L[0] + k[0] / n * r);
        out_v = static_cast<float>(L[1] - k[1] / n * r);
    }

    void build_bev_lut() {
        cv::Mat mx(BEV_N, BEV_N, CV_32FC1), my(BEV_N, BEV_N, CV_32FC1);
        halka = cv::Mat::zeros(BEV_N, BEV_N, CV_32FC1);
        for (int v = 0; v < BEV_N; ++v) {
            double gz = BEV_R - (v + 0.5) / BEV_N * (2.0 * BEV_R);
            for (int u = 0; u < BEV_N; ++u) {
                double gx = (u + 0.5) / BEV_N * (2.0 * BEV_R) - BEV_R;
                cv::Vec3d pt(gx, -H_KAM, gz);
                pt /= std::max(cv::norm(pt), 1e-8);
                yon_piksel(pt, mx.at<float>(v, u), my.at<float>(v, u));
                double r = std::hypot(gx, gz);
                if (r > 0.24 && r < 0.80) halka.at<float>(v, u) = 1.0f;
            }
        }
        cv::GaussianBlur(halka, halka, cv::Size(), 3.0);
        cv::convertMaps(mx, my, bev_m1, bev_m2, CV_16SC2);
    }

    void build_pan_lut() {
        cv::Mat mx(PAN_YUK, PAN_GEN, CV_32FC1), my(PAN_YUK, PAN_GEN, CV_32FC1);
        double lat_min = 2.0 * DEG2RAD, lat_max = 38.0 * DEG2RAD;
        for (int v = 0; v < PAN_YUK; ++v) {
            double lat = lat_max - (v + 0.5) / PAN_YUK * (lat_max - lat_min);
            double cl = std::cos(lat), sl = std::sin(lat);
            for (int u = 0; u < PAN_GEN; ++u) {
                double lon = ((u + 0.5) / PAN_GEN - 0.5) * 2.0 * PI;
                cv::Vec3d pt(cl * std::sin(lon), sl, cl * std::cos(lon));
                yon_piksel(pt, mx.at<float>(v, u), my.at<float>(v, u));
            }
        }
        cv::convertMaps(mx, my, pan_m1, pan_m2, CV_16SC2);
    }

    void build_hor_lut() {
        cv::Mat mx(HOR_YUK, PAN_GEN, CV_32FC1), my(HOR_YUK, PAN_GEN, CV_32FC1);
        for (int v = 0; v < HOR_YUK; ++v) {
            double lat = HOR_LAT_MAX - (v + 0.5) / HOR_YUK * (HOR_LAT_MAX - HOR_LAT_MIN);
            double cl = std::cos(lat), sl = std::sin(lat);
            for (int u = 0; u < PAN_GEN; ++u) {
                double lon = ((u + 0.5) / PAN_GEN - 0.5) * 2.0 * PI;
                cv::Vec3d pt(cl * std::sin(lon), sl, cl * std::cos(lon));
                yon_piksel(pt, mx.at<float>(v, u), my.at<float>(v, u));
            }
        }
        cv::convertMaps(mx, my, hor_m1, hor_m2, CV_16SC2);
    }

    /// Yerel ortalamasi ve kontrasti esitlenmis goruntu: isik degisimi ve parlama etkisizlesir, doku kalir.
    static void dokula(const cv::Mat& kaynak, double s, cv::Mat& cikti) {
        cv::Mat f, b, v;
        kaynak.convertTo(f, CV_32F);
        cv::GaussianBlur(f, b, cv::Size(), s);
        cv::subtract(f, b, f);
        cv::multiply(f, f, v);
        cv::boxFilter(v, v, CV_32F, cv::Size(static_cast<int>(s * 4) | 1, static_cast<int>(s * 4) | 1));
        v += 8.0;
        cv::sqrt(v, v);
        cv::divide(f, v, cikti);
    }

    /// Donus: 360 derece seridin 16 diliminde ayri ayri kayma olculur. Ilerlerken yakindaki esyalar seridi
    /// saga ve sola kaydirir (paralaks), bu pay ilk harmonik olarak ayrilir. Geriye kalan ortak kayma donustur.
    double donus_bul(const cv::Mat& a, const cv::Mat& b, Dilimler& d) const {
        constexpr int NS = Dilimler::NS, SW = PAN_GEN / NS, W = SW * 2;
        cv::Mat fa, fb, c, t;
        cv::dft(a, fa, cv::DFT_ROWS | cv::DFT_COMPLEX_OUTPUT);
        cv::dft(b, fb, cv::DFT_ROWS | cv::DFT_COMPLEX_OUTPUT);
        cv::mulSpectrums(fa, fb, c, cv::DFT_ROWS, true);
        cv::reduce(c, t, 0, cv::REDUCE_SUM);
        cv::idft(t, c, cv::DFT_REAL_OUTPUT);
        const float* cp = c.ptr<float>(0);
        int kaba = 0;
        float en = -1e30f;
        for (int k = -120; k <= 120; ++k) {
            float v = cp[(k + PAN_GEN) % PAN_GEN];
            if (v > en) { en = v; kaba = k; }
        }
        double *s = d.s, *w = d.w, *ph = d.ph;
        int& n = d.n;
        n = 0;
        d.kaba = kaba;
        constexpr int K = 18;
        static const std::vector<float> han = [&] {
            std::vector<float> h(W);
            for (int i = 0; i < W; ++i) h[i] = static_cast<float>(0.5 - 0.5 * std::cos(2.0 * PI * i / (W - 1)));
            return h;
        }();
        for (int q = 0; q < NS; ++q) {
            cv::Mat pa(PAN_YUK / 2, W, CV_32F), pb(PAN_YUK / 2, 2 * K + W, CV_32F);
            for (int y = 0; y < PAN_YUK / 2; ++y) {
                const float *ra = a.ptr<float>(y * 2), *rb = b.ptr<float>(y * 2);
                float *da = pa.ptr<float>(y), *db = pb.ptr<float>(y);
                for (int i = 0; i < W; ++i) da[i] = ra[(i + q * SW - W / 2 + PAN_GEN) % PAN_GEN] * han[i];
                for (int i = 0; i < 2 * K + W; ++i) db[i] = rb[(i - K + q * SW - W / 2 - kaba + 2 * PAN_GEN) % PAN_GEN];
            }
            cv::Mat r;
            cv::matchTemplate(pb, pa, r, cv::TM_CCORR_NORMED);
            const float* rp = r.ptr<float>(0);
            int m = static_cast<int>(std::max_element(rp, rp + 2 * K + 1) - rp);
            if (m == 0 || m == 2 * K) continue;
            double l = rp[m - 1], c0 = rp[m], rr = rp[m + 1], pay = l - 2.0 * c0 + rr;
            s[n] = -(m - K + (std::abs(pay) > 1e-9 ? 0.5 * (l - rr) / pay : 0.0));
            w[n] = c0 > 0.0 ? c0 * c0 : 0.0;
            ph[n] = 2.0 * PI * q / NS - PI;
            ++n;
        }
        return donus_oturt(d, 0.0, 0.0);
    }

    /// Anlik kamera egimi (ileri/yan sarsinti): ufuk cevresindeki bagimsiz seritte (-4..+16.25 deg) 16 dilimin dikey
    /// kaymasindan ilk harmonik olarak olculur. Ufukta ileri hareketin dikey etkisi sifira yakindir; halida fren/kalkis/dalga
    /// sarsintisi ayni karede yakalanir. Cikti EKF isaretindedir: +dpitch = burun asagi, +droll = sag asagi.
    void egim_bul(const cv::Mat& a, const cv::Mat& b, double dyaw_deg, double& droll_deg, double& dpitch_deg) const {
        droll_deg = dpitch_deg = 0.0;
        constexpr int NS = Dilimler::NS, SW = PAN_GEN / NS, W = SW * 2;
        constexpr int KH = 8, KV = 6;
        const int kaba = static_cast<int>(std::lround(dyaw_deg * PAN_GEN / 360.0));

        double dv[NS]{}, w[NS]{}, ph[NS]{};
        bool ok[NS]{};
        cv::parallel_for_(cv::Range(0, NS), [&](const cv::Range& ar) {
            for (int q = ar.start; q < ar.end; ++q) {
                cv::Mat pa(HOR_YUK - 2 * KV, W, CV_32F), pb(HOR_YUK, 2 * KH + W, CV_32F);
                const int col_a0 = q * SW - W / 2;
                const int col_b0 = q * SW - W / 2 - kaba - KH;
                for (int y = 0; y < HOR_YUK - 2 * KV; ++y) {
                    const float* ra = a.ptr<float>(y + KV);
                    float* da = pa.ptr<float>(y);
                    for (int i = 0; i < W; ++i) da[i] = ra[(col_a0 + i + 2 * PAN_GEN) % PAN_GEN];
                }
                for (int y = 0; y < HOR_YUK; ++y) {
                    const float* rb = b.ptr<float>(y);
                    float* db = pb.ptr<float>(y);
                    for (int i = 0; i < 2 * KH + W; ++i) db[i] = rb[(col_b0 + i + 2 * PAN_GEN) % PAN_GEN];
                }
                cv::Mat r;
                cv::matchTemplate(pb, pa, r, cv::TM_CCORR_NORMED);
                double maxv = 0.0;
                cv::Point maxl;
                cv::minMaxLoc(r, nullptr, &maxv, nullptr, &maxl);
                if (maxv < 0.30 || maxl.y <= 0 || maxl.y >= 2 * KV || maxl.x <= 0 || maxl.x >= 2 * KH) continue;
                double l = r.at<float>(maxl.y - 1, maxl.x);
                double c0 = r.at<float>(maxl.y, maxl.x);
                double rr = r.at<float>(maxl.y + 1, maxl.x);
                double pay = l - 2.0 * c0 + rr;
                double sy = (maxl.y - KV) + (std::abs(pay) > 1e-9 ? std::max(-0.5, std::min(0.5, 0.5 * (l - rr) / pay)) : 0.0);
                dv[q] = sy * HOR_DEG_PX;
                w[q] = maxv * maxv;
                ph[q] = 2.0 * PI * q / NS - PI;
                ok[q] = true;
            }
        });

        int idx[NS], n = 0;
        for (int q = 0; q < NS; ++q) if (ok[q]) idx[n++] = q;
        if (n < 6) return;
        double ww[NS];
        for (int i = 0; i < n; ++i) ww[i] = w[idx[i]];
        cv::Vec3d x(0, 0, 0);
        for (int it = 0; it < 8; ++it) {
            cv::Matx33d N = cv::Matx33d::zeros();
            cv::Vec3d g(0, 0, 0);
            N(0, 0) = 1e-6; N(1, 1) = N(2, 2) = 1e-4;
            for (int i = 0; i < n; ++i) {
                int q = idx[i];
                cv::Vec3d m(1.0, std::cos(ph[q]), std::sin(ph[q]));
                N += ww[i] * (m * m.t());
                g += ww[i] * dv[q] * m;
            }
            x = N.inv() * g;
            for (int i = 0; i < n; ++i) {
                int q = idx[i];
                double e = dv[q] - x[0] - x[1] * std::cos(ph[q]) - x[2] * std::sin(ph[q]);
                double u = 1.0 + (e / 0.15) * (e / 0.15);
                ww[i] = w[q] / (u * u);
            }
        }
        // sy > 0: goruntu asagi kaydi (burun/sag yukari). EKF: +egim_ileri = burun asagi, +egim_yan = sag asagi.
        dpitch_deg = std::max(-2.5, std::min(2.5, -x[1]));
        droll_deg = std::max(-2.5, std::min(2.5, -x[2]));
    }

    /// Dilimlerden ortak donusu bulur. Robot ilerlerken yandaki yakin esyalar seridi kaydirir, gidis yonunde ve tam
    /// arkada bu kayma sifirdir: ilerleme (dx, dz) biliniyorsa o dilimler agir basar.
    double donus_oturt(const Dilimler& d, double dx, double dz) const {
        constexpr int NS = Dilimler::NS;
        const int n = d.n;
        if (n < 6) return d.kaba * 360.0 / PAN_GEN;
        const double yol = std::hypot(dx, dz), yon = std::atan2(dx, dz);
        double w[NS], ww[NS], sg[NS];
        for (int i = 0; i < n; ++i) {
            double p = yol * PAN_GEN / (2.0 * PI) * A.paralaks * std::sin(d.ph[i] - yon);   // beklenen paralaks (piksel)
            sg[i] = 0.36 + p * p;
            w[i] = d.w[i] * 0.36 / sg[i];
            ww[i] = w[i];
        }
        cv::Vec3d x(0, 0, 0);
        for (int it = 0; it < 10; ++it) {
            cv::Matx33d N = cv::Matx33d::zeros();
            cv::Vec3d g(0, 0, 0);
            N(1, 1) = N(2, 2) = 0.02;
            N(0, 0) = 1e-9;
            for (int i = 0; i < n; ++i) {
                cv::Vec3d m(1.0, std::cos(d.ph[i]), std::sin(d.ph[i]));
                N += ww[i] * (m * m.t());
                g += ww[i] * d.s[i] * m;
            }
            x = N.inv() * g;
            for (int i = 0; i < n; ++i) {
                double e = d.s[i] - x[0] - x[1] * std::cos(d.ph[i]) - x[2] * std::sin(d.ph[i]);
                double q = 1.0 + e * e / sg[i];
                ww[i] = w[i] / (q * q);
            }
        }
        return (d.kaba + x[0]) * 360.0 / PAN_GEN;
    }

    /// Ilerleme: zeminin kusbakisi dokusu, donus duzeltildikten sonra onceki kareyle butun olarak eslestirilir.
    /// Robotla birlikte giden govde, anten ve yansimalar arka plan ortalamasi olarak cikarilir.
    void ilerleme_bul(const cv::Mat& onceki, const cv::Mat& simdi, double dyaw_deg, double& dx, double& dz, double& guc) const {
        cv::Mat a, b, M = cv::getRotationMatrix2D(cv::Point2f(BEV_N * 0.5f - 0.5f, BEV_N * 0.5f - 0.5f), dyaw_deg, 1.0);
        cv::warpAffine(onceki - bev_arka, a, M, cv::Size(BEV_N, BEV_N));
        a = a.mul(halka);
        b = (simdi - bev_arka).mul(halka);
        double ea = cv::norm(a), eb = cv::norm(b);
        dx = dz = guc = 0.0;
        if (ea < 1e-3 || eb < 1e-3) return;
        cv::Mat fa, fb, c;
        cv::dft(a, fa);
        cv::dft(b, fb);
        cv::mulSpectrums(fb, fa, c, 0, true);
        cv::idft(c, c, cv::DFT_SCALE);
        constexpr int K = 48;          // en cok ~34 cm / kare
        double en = -1e30;
        int eu = 0, ev = 0;
        auto al = [&](int v, int u) { return static_cast<double>(c.at<float>((v + BEV_N) % BEV_N, (u + BEV_N) % BEV_N)); };
        for (int v = -K; v <= K; ++v)
            for (int u = -K; u <= K; ++u) {
                double q = al(v, u);
                if (q > en) { en = q; eu = u; ev = v; }
            }
        auto ince = [](double l, double m, double r) {
            double p = l - 2.0 * m + r;
            return std::abs(p) > 1e-9 ? std::max(-0.5, std::min(0.5, 0.5 * (l - r) / p)) : 0.0;
        };
        dx = -(eu + ince(al(ev, eu - 1), en, al(ev, eu + 1))) / PX_M;
        dz = (ev + ince(al(ev - 1, eu), en, al(ev + 1, eu))) / PX_M;
        guc = en / (ea * eb);
    }
};

KonumMotoru* g_motor = nullptr;
std::mutex g_kilit;

KonumMotoru& motor() {
    if (!g_motor) g_motor = new KonumMotoru();
    return *g_motor;
}

} // namespace

struct ArakiPozSonuc {
    float x;
    float z;
    float yaw_deg;
    int inited;
    int kapi_gorunuyor;
    int goren_bilinen;
    int goren_toplam;
    int gap_frames;
    int harita_sayisi;
    float min_mesafe;
    float islem_ms;
    int gorunen_maske;
    float poz_guven;
    float egim_yan_deg;
    float egim_ileri_deg;
    int egim_kalibre;
};

struct ArakiIsaret {
    int id;
    float x;
    float y;
    float z;
    float aci;
    int gozlem;
};

struct ArakiHam {
    float dx, dz, dyaw;
    int odo_n;
    float odo_yay;
    int n;
    int id[8];
    float tx[8], ty[8], tz[8], aci[8], aci2[8], px[8], err[8];
    float fx, fz, fyaw;                // suzgecin kendi pozu (gosterilen degil)
    float yon[8][12];                  // kose yonleri (robot ekseni)
    int belirsiz[8];
    float droll, dpitch;               // ufuktan olculen anlik egim (derece)
};

ARAKI_API void araki_sifirla() {
    std::lock_guard<std::mutex> k(g_kilit);
    motor().sifirla();
    g_takas = -1;
}

/// Baslangic levhasi. -2: yalniz Kapi (Stillhouse), -1: ilk yakin gorulen duz levha, 0-7: o levha (kayitli pist icin).
ARAKI_API void araki_kok_iste(int istek) {
    std::lock_guard<std::mutex> k(g_kilit);
    g_kok_istek = istek >= -1 && istek < 8 ? istek : -2;
    if (!motor().inited) g_takas = -1;
}

/// Baslangic yapilan levhanin basili numarasi, henuz yoksa -1.
ARAKI_API int araki_kok_oku() {
    std::lock_guard<std::mutex> k(g_kilit);
    return g_takas < 0 ? -1 : isaret_no(g_takas);
}

/// Onceki turda ogrenilen kamera egimi (derece, montaj dahil). Bir sonraki araki_sifirla ile gecerli olur.
ARAKI_API void araki_egim_baslat(float yan_deg, float ileri_deg) {
    std::lock_guard<std::mutex> k(g_kilit);
    auto& m = motor();
    m.bas_yan = (yan_deg - m.egim_yan_deg) * DEG2RAD;
    m.bas_ileri = (ileri_deg - m.egim_ileri_deg) * DEG2RAD;
}

/// Sarsintisiz, oturmus kamera egimi (derece, montaj dahil). Doner: kac derece belirsiz (kucukse ogrenilmis).
ARAKI_API float araki_egim_oku(float* yan_deg, float* ileri_deg) {
    std::lock_guard<std::mutex> k(g_kilit);
    auto& m = motor();
    if (yan_deg) *yan_deg = static_cast<float>(m.egim_yan_deg + m.X[3] * RAD2DEG);
    if (ileri_deg) *ileri_deg = static_cast<float>(m.egim_ileri_deg + m.X[4] * RAD2DEG);
    return static_cast<float>(std::sqrt(std::max(m.P(3, 3), m.P(4, 4))) * RAD2DEG);
}

/// Olcum duzenegi icin ayar degistirme (oyun kullanmaz).
ARAKI_API void araki_ayar(int hangi, double deger) {
    std::lock_guard<std::mutex> k(g_kilit);
    double* d[] = { &A.kose_sigma, &A.ortak_sigma, &A.odo_yer_taban, &A.odo_yer_oran, &A.odo_yaw_taban, &A.odo_yaw_oran,
                    &A.duran_yer, &A.duran_yaw, &A.goster_hareketli, &A.goster_duran, &A.min_kenar_px, &A.kor_sinir_kare, &A.red, &A.odo_olcek, &A.satir_okuma, &A.guven_bas, &A.guven_son, &A.ayni_bakis, &A.paralaks, &A.egim_gezinme, &A.odo_yaw_yol, &A.egim_sigma,
                    &A.sarsinti_olcek, &A.sarsinti_sonum, &A.sarsinti_gurultu, &A.sarsinti_olcum, &A.kenar_kose };
    if (hangi >= 0 && hangi < static_cast<int>(sizeof(d) / sizeof(d[0]))) *d[hangi] = deger;
}

/// Yalniz yeri yeterince netlesmis isaretler. gozlem: kac karede goruldu.
ARAKI_API int araki_harita_oku(ArakiIsaret* out_list, int max_n) {
    std::lock_guard<std::mutex> kl(g_kilit);
    auto& m = motor();
    int n = 0;
    for (int i = 0; i < MAKS_ID && n < max_n; ++i) {
        if (!m.isaret_net(i)) continue;
        const int b = KonumMotoru::mi(i);
        out_list[n++] = ArakiIsaret{
            isaret_no(takas(i)),
            static_cast<float>(m.X[b]),
            static_cast<float>(m.X[b + 3]),
            static_cast<float>(m.X[b + 1]),
            static_cast<float>(m.X[b + 2]),
            m.isaret[i].gozlem
        };
    }
    return n;
}

ARAKI_API void araki_ham_oku(ArakiHam* h) {
    std::lock_guard<std::mutex> kl(g_kilit);
    auto& m = motor();
    std::memset(h, 0, sizeof(*h));
    h->dx = static_cast<float>(m.son_dx); h->dz = static_cast<float>(m.son_dz); h->dyaw = static_cast<float>(m.son_dyaw);
    h->odo_yay = static_cast<float>(m.son_yay);
    h->droll = static_cast<float>(m.son_droll); h->dpitch = static_cast<float>(m.son_dpitch);
    for (const auto& t : m.son_tespit) {
        if (h->n >= 8) break;
        int i = h->n++;
        h->id[i] = isaret_no(takas(t.id));
        h->tx[i] = static_cast<float>(t.tx); h->ty[i] = static_cast<float>(t.ty); h->tz[i] = static_cast<float>(t.tz);
        h->aci[i] = static_cast<float>(t.aci); h->aci2[i] = static_cast<float>(t.aci2);
        h->px[i] = static_cast<float>(t.kenar_px); h->err[i] = static_cast<float>(t.err);
        h->belirsiz[i] = t.belirsiz ? 1 : 0;
        for (int j = 0; j < 12; ++j) h->yon[i][j] = static_cast<float>(t.yon[j / 3][j % 3]);
    }
    h->fx = static_cast<float>(m.X[0]); h->fz = static_cast<float>(m.X[1]); h->fyaw = static_cast<float>(m.X[2] * RAD2DEG);
}

/// Serbest baslangicta ilk kilitten once baslangic levhasini secer, sonra butun tespitleri suzgec yerine cevirir.
static void kok_takasi(KonumMotoru& m) {
    if (g_kok_istek == -2) return;
    if (!m.inited && g_takas < 0) {
        const Tespit* en = nullptr;
        for (const auto& t : m.son_tespit)
            if (t.id >= 0 && t.id < 8 && t.mesafe <= 3.0 && (g_kok_istek < 0 || t.id == g_kok_istek) && (!en || t.mesafe < en->mesafe)) en = &t;
        if (en) g_takas = en->id;      // 0 gorulduyse takas 0 olur, yani degisiklik yok
    }
    for (auto& t : m.son_tespit) t.id = takas(t.id);
}

static void suzgec_ve_sonuc(KonumMotoru& m, ArakiPozSonuc* out) {
    double min_d = -1.0;
    int bilinen = m.adim_uygula(m.son_tespit, min_d);

    int maske = 0, harita_n = 0;
    // Bit 0-7: o kulenin herhangi bir yuzu goruluyor. Bit 8-19: ayaktaki yuzun kendisi
    for (const auto& t : m.son_tespit) { int y = takas(t.id); maske |= (1 << kule_no(y)) | (1 << y); }
    for (int i = 0; i < MAKS_ID; ++i) if (m.isaret_net(i)) harita_n++;

    out->x = static_cast<float>(m.gx);
    out->z = static_cast<float>(m.gz);
    out->yaw_deg = static_cast<float>(m.gyaw * RAD2DEG);
    out->inited = m.inited ? 1 : 0;
    out->kapi_gorunuyor = maske & 1;
    out->goren_bilinen = bilinen;
    out->goren_toplam = static_cast<int>(m.son_tespit.size());
    out->gap_frames = m.gap_frames;
    out->harita_sayisi = harita_n;
    out->min_mesafe = static_cast<float>(min_d);
    out->gorunen_maske = maske;
    out->poz_guven = static_cast<float>(m.inited ? m.poz_guven : 0.0);
    // Olculen gercek kamera egimi: montaj + yavas EKF artigi + anlik sasi sarsintisi
    out->egim_yan_deg = static_cast<float>(m.egim_yan_deg + (m.X[3] + m.sarsinti_yan) * RAD2DEG);
    out->egim_ileri_deg = static_cast<float>(m.egim_ileri_deg + (m.X[4] + m.sarsinti_ileri) * RAD2DEG);
    out->egim_kalibre = (m.inited || std::sqrt(std::max(m.P(3, 3), m.P(4, 4))) < 0.25 * DEG2RAD) ? 1 : 0;
}

/// Olcum duzenegi: onceden cikarilmis odometri ve tespitlerle yalniz suzgeci calistirir (oyun kullanmaz).
ARAKI_API void araki_tekrar(const ArakiHam* h, int stationary, ArakiPozSonuc* out) {
    std::lock_guard<std::mutex> kl(g_kilit);
    auto& m = motor();
    m.son_dx = h->dx; m.son_dz = h->dz; m.son_dyaw = h->dyaw; m.son_yay = h->odo_yay;
    m.son_droll = h->droll; m.son_dpitch = h->dpitch;
    if (m.inited) m.ongor(h->dx, h->dz, h->dyaw, h->droll, h->dpitch, h->odo_yay, stationary != 0);
    m.son_tespit.clear();
    for (int i = 0; i < h->n; ++i) {
        Tespit t;
        t.id = yer_no(h->id[i]);
        if (t.id < 0) continue;
        t.tx = h->tx[i]; t.ty = h->ty[i]; t.tz = h->tz[i]; t.aci = h->aci[i]; t.aci2 = h->aci2[i];
        t.kenar_px = h->px[i]; t.err = h->err[i]; t.belirsiz = h->belirsiz[i] != 0; t.mesafe = std::hypot(t.tx, t.tz);
        for (int j = 0; j < 12; ++j) t.yon[j / 3][j % 3] = h->yon[i][j];
        m.son_tespit.push_back(t);
    }
    kok_takasi(m);
    suzgec_ve_sonuc(m, out);
}

ARAKI_API int araki_adim(const uint8_t* y_data, int w, int h, int stride, int stationary, ArakiPozSonuc* out) {
    if (!y_data || !out || w != HAM_GEN || h != HAM_YUK || stride < w) return 0;
    std::lock_guard<std::mutex> kl(g_kilit);
    auto t0 = std::chrono::steady_clock::now();
    auto& m = motor();
    cv::Mat gri(h, w, CV_8UC1, const_cast<uint8_t*>(y_data), static_cast<size_t>(stride));

    // 1) Goruntu odometrisi: 360 derece seritten donus, kusbakisi zeminden ilerleme, ufuktan anlik egim
    cv::Mat cur_bev, cur_pan, cur_hor, ham;
    cv::remap(gri, ham, m.bev_m1, m.bev_m2, cv::INTER_LINEAR);
    KonumMotoru::dokula(ham, 5.0, cur_bev);
    cv::remap(gri, ham, m.pan_m1, m.pan_m2, cv::INTER_LINEAR);
    KonumMotoru::dokula(ham, 8.0, cur_pan);
    cv::remap(gri, ham, m.hor_m1, m.hor_m2, cv::INTER_LINEAR);
    KonumMotoru::dokula(ham, 6.0, cur_hor);
    double dy = 0.0, dx_l = 0.0, dz_l = 0.0, guc = 0.0, dr_deg = 0.0, dp_deg = 0.0;
    if (!m.prev_bev.empty()) {
        Dilimler d;
        dy = m.donus_bul(m.prev_pan, cur_pan, d);
        m.ilerleme_bul(m.prev_bev, cur_bev, dy, dx_l, dz_l, guc);
        if (guc >= 0.25 && std::hypot(dx_l, dz_l) > 0.004) dy = m.donus_oturt(d, dx_l, dz_l);
        if (guc < 0.25) dx_l = dz_l = 0.0;
        if (std::abs(dy) < 3.5 && !m.prev_hor.empty()) m.egim_bul(m.prev_hor, cur_hor, dy, dr_deg, dp_deg);
        if (std::hypot(dx_l, dz_l) > 0.008 || std::abs(dy) > 1.0) m.bev_arka += 0.04 * (cur_bev - m.bev_arka);
    }
    m.prev_bev = cur_bev;
    m.prev_pan = cur_pan;
    m.prev_hor = cur_hor;
    m.son_dx = dx_l; m.son_dz = dz_l; m.son_dyaw = dy; m.son_yay = guc;
    m.son_droll = dr_deg; m.son_dpitch = dp_deg;
    if (m.inited) m.ongor(dx_l, dz_l, dy, dr_deg, dp_deg, guc, stationary != 0);

    // 2) Isaretler + suzgec
    m.tespit_et(gri, m.son_tespit);
    kok_takasi(m);
    suzgec_ve_sonuc(m, out);
    out->islem_ms = std::chrono::duration<float, std::milli>(std::chrono::steady_clock::now() - t0).count();
    return 1;
}
