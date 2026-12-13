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

// Measured Ricoh Theta S lens & mount constants (teta_geometri.py)
constexpr int HAM_GEN = 1280;
constexpr int HAM_YUK = 720;
constexpr double LENS1[3] = { 322.42, 319.04, 180.87 };
constexpr double LENS2[3] = { 956.67, 320.15, 180.30 };
// Zemin dokusunun hareketinden olculdu (tools/konum_olcum/zemin_kalibre.py, 30 Kas ve 13 Ara kayitlari ayni sonucu verdi)
constexpr double H_KAM = 0.1815;
constexpr double EGIM_YAN = 2.05;
constexpr double EGIM_ILERI = 0.30;
constexpr double KENAR = 0.18;

// BEV & panoramic strip constants (hat.py)
constexpr double BEV_R = 0.90;
constexpr int BEV_N = 256;
constexpr double PX_M = BEV_N / (2.0 * BEV_R);
constexpr int PAN_GEN = 1024;
constexpr int PAN_YUK = 96;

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
                px[u] = static_cast<float>(L[0] + k[0] / n * th * L[2]);
                py[u] = static_cast<float>(L[1] - k[1] / n * th * L[2]);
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
    double odo_yaw_taban = 0.04;       // derece / kare
    double odo_yaw_oran = 0.10;
    double duran_yer = 0.0001;         // robot dururken (m / kare)
    double duran_yaw = 0.002;          // derece / kare
    double guven_bas = 0.07, guven_son = 0.28;   // m: belirsizlik bunun altindayken guven 1, ustundeyken 0
    double goster_hareketli = 0.30;    // gosterilen pozun suzgece yaklasma payi (kare basina)
    double goster_duran = 0.05;
    double min_kenar_px = 11.0;        // 400x300 yuzde isaret kenari
    double red = 40.0;                 // bundan buyuk normalize hata (chi2 / 8) islenmez
    double odo_olcek = 1.06;           // zemin eslemesi hareketi bu kadar kisa olcuyor (iki kayitta ayni)
    double satir_okuma = -0.35;        // kamera satirlari sirayla okur: donerken ust ve alt satir arasi gecikme (kare)
    double kor_sinir_kare = 1e9;       // isaretsizken zemin odometrisi surer (29 sn isaretsiz turda donuste ~12 cm hata)
} A;

constexpr int MAKS_ID = 8;
constexpr int ND = 5 + 4 * MAKS_ID;    // x, z, yaw, artik yan egim, artik ileri egim + isaret basina x, z, aci, y
using VecN = cv::Vec<double, ND>;
using MatN = cv::Matx<double, ND, ND>;

struct Tespit {
    int id = -1;
    cv::Vec3d yon[4];                  // robot ekseninde kose yonleri (birim)
    double tx = 0, ty = 0, tz = 0, aci = 0;     // en iyi PnP cozumu (robot ekseni)
    double aci2 = 0;                            // ayna cozum
    double kenar_px = 0, err = 0, mesafe = 0, merkez_uzak = 0;
    bool belirsiz = false;
};

struct IsaretDurum {
    bool var = false;
    int gozlem = 0;
    int aday = 0;                      // haritaya girmeden once ust uste gorulme
    int catisma = 0;                   // harita ile uyusmayan ust uste gozlem
    int aci_catisma = 0;
};

struct KonumMotoru {
    Mat3 lens2_don;
    double egim_yan_deg = EGIM_YAN;
    double egim_ileri_deg = EGIM_ILERI;
    Mat3 egim_m;
    std::vector<SanalKamera> yuzler;
    cv::aruco::ArucoDetector detector;
    cv::Mat nesne_pts;

    cv::Mat bev_m1, bev_m2, halka;
    cv::Mat pan_m1, pan_m2;

    cv::Mat prev_bev, prev_pan;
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

    // Son karenin ham bilgisi (olcum duzenegi icin)
    double son_dx = 0, son_dz = 0, son_dyaw = 0, son_yay = 0;
    std::vector<Tespit> son_tespit;

    KonumMotoru()
        : lens2_don(don_mat(-0.141, 0.984, 0.683)),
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
        P(3, 3) = P(4, 4) = std::pow(0.6 * DEG2RAD, 2);
        inited = false;
        gap_frames = 0;
        kayip_kare = 0;
        poz_guven = 0.0;
        gx = gz = gyaw = 0.0;
        prev_bev.release();
        prev_pan.release();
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

    void yuz_tespit(const cv::Mat& gri, const SanalKamera& yuz, std::vector<Tespit>& cikti) const {
        cv::Mat yuz_gri;
        cv::remap(gri, yuz_gri, yuz.m1, yuz.m2, cv::INTER_LINEAR, cv::BORDER_CONSTANT, cv::Scalar(0));
        std::vector<std::vector<cv::Point2f>> koseler;
        std::vector<int> idler;
        detector.detectMarkers(yuz_gri, koseler, idler);
        if (idler.empty()) return;
        cv::Mat Kc = (cv::Mat_<double>(3, 3) << yuz.f, 0.0, yuz.cx, 0.0, yuz.f, yuz.cy, 0.0, 0.0, 1.0);
        for (size_t idx = 0; idx < idler.size(); ++idx) {
            int iid = idler[idx];
            const auto& k = koseler[idx];
            if (iid < 0 || iid >= MAKS_ID || k.size() != 4) continue;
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
    double guncelle(const Tespit& t, double red_siniri, bool& islendi) {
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
        auto Si = (HPH + olcum_gurultusu(1.0)).inv(cv::DECOMP_CHOLESKY);
        double nis = r.dot(Si * r) / 8.0;
        if (!(nis < red_siniri)) return nis;
        // Beklenenden biraz buyuk hata: olcumun agirligi orantili azalir (bulanik kare, kismi ortulme)
        if (nis > 2.0) Si = (HPH + olcum_gurultusu(nis / 2.0)).inv(cv::DECOMP_CHOLESKY);
        cv::Matx<double, ND, 8> K = PHt * Si;
        X += K * r;
        X[2] = wrap_rad(X[2]);
        X[b + 2] = wrap_rad(X[b + 2]);
        P -= K * PHt.t();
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

    /// Yeni isareti (ya da yeri degismis olani) o anki pozdan haritaya koyar, belirsizligiyle birlikte.
    void isaret_ekle(const Tespit& t) {
        const int b = mi(t.id);
        double c = std::cos(X[2]), s = std::sin(X[2]);
        double wx = t.tx * c + t.tz * s, wz = -t.tx * s + t.tz * c;
        for (int k = 0; k < 4; ++k)
            for (int j = 0; j < ND; ++j) P(b + k, j) = P(j, b + k) = 0.0;
        X[b] = X[0] + wx;
        X[b + 1] = X[1] + wz;
        X[b + 2] = wrap_rad(X[2] + t.aci);
        X[b + 3] = std::max(0.05, std::min(1.6, H_KAM + t.ty));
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
        double d = std::max(t.mesafe, 0.3);
        double bx = wx / d, bz = wz / d;
        double sr = 0.04 + 0.05 * d * d, sl = 0.02 * d;
        for (int i = 0; i < 3; ++i) for (int j = 0; j < 3; ++j) P(b + i, b + j) = Pm(i, j);
        P(b, b) += sr * sr * bx * bx + sl * sl * bz * bz;
        P(b + 1, b + 1) += sr * sr * bz * bz + sl * sl * bx * bx;
        P(b, b + 1) += (sr * sr - sl * sl) * bx * bz;
        P(b + 1, b) = P(b, b + 1);
        P(b + 2, b + 2) += std::pow((t.belirsiz ? 35.0 : 20.0) * DEG2RAD, 2);
        P(b + 3, b + 3) = 0.10 * 0.10;
        isaret[t.id].var = true;
        isaret[t.id].gozlem = 1;
        isaret[t.id].catisma = isaret[t.id].aci_catisma = 0;
    }

    double yer_sigma(int id) const {
        const int b = mi(id);
        return std::sqrt(std::max(P(b, b), P(b + 1, b + 1)));
    }

    /// Disari verilecek kadar net mi? (kule buna gore belirir)
    bool isaret_net(int id) const {
        const int b = mi(id);
        return isaret[id].var && (id == 0 || (isaret[id].gozlem >= 5 && yer_sigma(id) < 0.12 && P(b + 2, b + 2) < std::pow(14.0 * DEG2RAD, 2)));
    }

    // ------------------------------------------------------------ odometri
    void ongor(double dx, double dz, double dy_deg, double guc, bool duruyor) {
        dx *= A.odo_olcek;
        dz *= A.odo_olcek;
        double d = std::hypot(dx, dz);
        bool sabit = duruyor && d < 0.006 && std::abs(dy_deg) < 0.35;
        double dy = dy_deg * DEG2RAD;
        double sp, sy;
        if (sabit) {
            dx = dz = dy = 0.0;
            sp = A.duran_yer;
            sy = A.duran_yaw * DEG2RAD;
        } else {
            sp = std::hypot(A.odo_yer_taban, A.odo_yer_oran * d);
            sy = std::hypot(A.odo_yaw_taban, A.odo_yaw_oran * dy_deg) * DEG2RAD;
            if (guc < 0.25) sp = std::max(sp, 0.03);          // zemin dokusu okunamadi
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
                poz_guven = 1.0;
            }
            if (!inited) return 0;
        }
        int uyumsuz = 0;
        const Tespit* yakin_uyumsuz = nullptr;
        std::vector<const Tespit*> yeni;
        for (const auto& t : gor) {
            auto& d = isaret[t.id];
            if (!d.var) { yeni.push_back(&t); continue; }
            bool ok;
            // Uzun kor bolumden sonra belirsizlik zaten buyur, sinir sabit kalabilir
            guncelle(t, A.red, ok);
            if (ok) {
                bilinen++;
                d.gozlem++;
                d.catisma = 0;
                if (min_d < 0.0 || t.mesafe < min_d) min_d = t.mesafe;
                // Uzaktan ayna cozumle girmis yuzey acisi: yakindan acik bicimde farkliysa yeniden ogren
                if (t.id != 0 && !t.belirsiz && t.mesafe < 1.8) {
                    double f = std::abs(wrap_rad(X[2] + t.aci - X[mi(t.id) + 2]));
                    d.aci_catisma = f > 30.0 * DEG2RAD ? d.aci_catisma + 1 : 0;
                    if (d.aci_catisma >= 5) {
                        const int b = mi(t.id);
                        X[b + 2] = wrap_rad(X[2] + t.aci);
                        for (int j = 0; j < ND; ++j) P(b + 2, j) = P(j, b + 2) = 0.0;
                        P(b + 2, b + 2) = std::pow(20.0 * DEG2RAD, 2);
                        d.aci_catisma = 0;
                    }
                }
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
                if (t.id != 0 && isaret[t.id].var && isaret[t.id].catisma >= 15) isaret_ekle(t);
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
        gap_frames = bilinen > 0 ? 0 : gap_frames + 1;

        // Yeni isaret: poz taze bir isaretle biliniyorken ve iki kare ust uste gorulunce
        bool poz_net = gap_frames <= 8 && std::sqrt(std::max(P(0, 0), P(1, 1))) < 0.15 && std::sqrt(P(2, 2)) < 6.0 * DEG2RAD;
        for (int i = 0; i < MAKS_ID; ++i) {
            const Tespit* t = nullptr;
            for (const auto* y : yeni) if (y->id == i) t = y;
            if (t == nullptr) { if (!isaret[i].var) isaret[i].aday = std::max(0, isaret[i].aday - 1); continue; }
            isaret[i].aday += 2;
            if (poz_net && isaret[i].aday >= 4) isaret_ekle(*t);
        }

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
        prev_bev.release();
        prev_pan.release();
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
        out_u = static_cast<float>(L[0] + k[0] / n * th * L[2]);
        out_v = static_cast<float>(L[1] - k[1] / n * th * L[2]);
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
    double donus_bul(const cv::Mat& a, const cv::Mat& b) const {
        constexpr int NS = 16, SW = PAN_GEN / NS, W = SW * 2;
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
        double s[NS], w[NS], ph[NS];
        int n = 0;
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
        if (n < 6) return kaba * 360.0 / PAN_GEN;
        cv::Vec3d x(0, 0, 0);
        std::vector<double> ww(w, w + n);
        for (int it = 0; it < 8; ++it) {
            cv::Matx33d N = cv::Matx33d::zeros();
            cv::Vec3d g(0, 0, 0);
            N(1, 1) = N(2, 2) = 0.02;
            N(0, 0) = 1e-9;
            for (int i = 0; i < n; ++i) {
                cv::Vec3d m(1.0, std::cos(ph[i]), std::sin(ph[i]));
                N += ww[i] * (m * m.t());
                g += ww[i] * s[i] * m;
            }
            x = N.inv() * g;
            for (int i = 0; i < n; ++i) {
                double e = s[i] - x[0] - x[1] * std::cos(ph[i]) - x[2] * std::sin(ph[i]);
                ww[i] = w[i] / ((1.0 + e * e / 0.36) * (1.0 + e * e / 0.36));
            }
        }
        return (kaba + x[0]) * 360.0 / PAN_GEN;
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
};

ARAKI_API void araki_sifirla() {
    std::lock_guard<std::mutex> k(g_kilit);
    motor().sifirla();
}

/// Olcum duzenegi icin ayar degistirme (oyun kullanmaz).
ARAKI_API void araki_ayar(int hangi, double deger) {
    std::lock_guard<std::mutex> k(g_kilit);
    double* d[] = { &A.kose_sigma, &A.ortak_sigma, &A.odo_yer_taban, &A.odo_yer_oran, &A.odo_yaw_taban, &A.odo_yaw_oran,
                    &A.duran_yer, &A.duran_yaw, &A.goster_hareketli, &A.goster_duran, &A.min_kenar_px, &A.kor_sinir_kare, &A.red, &A.odo_olcek, &A.satir_okuma, &A.guven_bas, &A.guven_son };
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
            i,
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
    for (const auto& t : m.son_tespit) {
        if (h->n >= 8) break;
        int i = h->n++;
        h->id[i] = t.id;
        h->tx[i] = static_cast<float>(t.tx); h->ty[i] = static_cast<float>(t.ty); h->tz[i] = static_cast<float>(t.tz);
        h->aci[i] = static_cast<float>(t.aci); h->aci2[i] = static_cast<float>(t.aci2);
        h->px[i] = static_cast<float>(t.kenar_px); h->err[i] = static_cast<float>(t.err);
        h->belirsiz[i] = t.belirsiz ? 1 : 0;
        for (int j = 0; j < 12; ++j) h->yon[i][j] = static_cast<float>(t.yon[j / 3][j % 3]);
    }
    h->fx = static_cast<float>(m.X[0]); h->fz = static_cast<float>(m.X[1]); h->fyaw = static_cast<float>(m.X[2] * RAD2DEG);
}

static void suzgec_ve_sonuc(KonumMotoru& m, ArakiPozSonuc* out) {
    double min_d = -1.0;
    int bilinen = m.adim_uygula(m.son_tespit, min_d);

    int maske = 0, harita_n = 0;
    for (const auto& t : m.son_tespit) maske |= 1 << t.id;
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
    // Olculen gercek kamera egimi: montaj degeri + suzgecin buldugu artik
    out->egim_yan_deg = static_cast<float>(m.egim_yan_deg + m.X[3] * RAD2DEG);
    out->egim_ileri_deg = static_cast<float>(m.egim_ileri_deg + m.X[4] * RAD2DEG);
    out->egim_kalibre = std::sqrt(std::max(m.P(3, 3), m.P(4, 4))) < 0.12 * DEG2RAD ? 1 : 0;
}

/// Olcum duzenegi: onceden cikarilmis odometri ve tespitlerle yalniz suzgeci calistirir (oyun kullanmaz).
ARAKI_API void araki_tekrar(const ArakiHam* h, int stationary, ArakiPozSonuc* out) {
    std::lock_guard<std::mutex> kl(g_kilit);
    auto& m = motor();
    m.son_dx = h->dx; m.son_dz = h->dz; m.son_dyaw = h->dyaw; m.son_yay = h->odo_yay;
    if (m.inited) m.ongor(h->dx, h->dz, h->dyaw, h->odo_yay, stationary != 0);
    m.son_tespit.clear();
    for (int i = 0; i < h->n; ++i) {
        Tespit t;
        t.id = h->id[i]; t.tx = h->tx[i]; t.ty = h->ty[i]; t.tz = h->tz[i]; t.aci = h->aci[i]; t.aci2 = h->aci2[i];
        t.kenar_px = h->px[i]; t.err = h->err[i]; t.belirsiz = h->belirsiz[i] != 0; t.mesafe = std::hypot(t.tx, t.tz);
        for (int j = 0; j < 12; ++j) t.yon[j / 3][j % 3] = h->yon[i][j];
        m.son_tespit.push_back(t);
    }
    suzgec_ve_sonuc(m, out);
}

ARAKI_API int araki_adim(const uint8_t* y_data, int w, int h, int stride, int stationary, ArakiPozSonuc* out) {
    if (!y_data || !out || w != HAM_GEN || h != HAM_YUK || stride < w) return 0;
    std::lock_guard<std::mutex> kl(g_kilit);
    auto t0 = std::chrono::steady_clock::now();
    auto& m = motor();
    cv::Mat gri(h, w, CV_8UC1, const_cast<uint8_t*>(y_data), static_cast<size_t>(stride));

    // 1) Goruntu odometrisi: 360 derece seritten donus, kusbakisi zeminden ilerleme
    cv::Mat cur_bev, cur_pan, ham;
    cv::remap(gri, ham, m.bev_m1, m.bev_m2, cv::INTER_LINEAR);
    KonumMotoru::dokula(ham, 5.0, cur_bev);
    cv::remap(gri, ham, m.pan_m1, m.pan_m2, cv::INTER_LINEAR);
    KonumMotoru::dokula(ham, 8.0, cur_pan);
    double dy = 0.0, dx_l = 0.0, dz_l = 0.0, guc = 0.0;
    if (!m.prev_bev.empty()) {
        dy = m.donus_bul(m.prev_pan, cur_pan);
        m.ilerleme_bul(m.prev_bev, cur_bev, dy, dx_l, dz_l, guc);
        if (guc < 0.25) dx_l = dz_l = 0.0;
        if (std::hypot(dx_l, dz_l) > 0.008 || std::abs(dy) > 1.0) m.bev_arka += 0.04 * (cur_bev - m.bev_arka);
    }
    m.prev_bev = cur_bev;
    m.prev_pan = cur_pan;
    m.son_dx = dx_l; m.son_dz = dz_l; m.son_dyaw = dy; m.son_yay = guc;
    if (m.inited) m.ongor(dx_l, dz_l, dy, guc, stationary != 0);

    // 2) Isaretler + suzgec
    m.tespit_et(gri, m.son_tespit);
    suzgec_ve_sonuc(m, out);
    out->islem_ms = std::chrono::duration<float, std::milli>(std::chrono::steady_clock::now() - t0).count();
    return 1;
}
