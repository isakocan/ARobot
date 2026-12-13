// Native 15 FPS same-frame ArUco (temporal IPPE) + 360° Phase-Corr / BEV LK odometry plugin
// Faithful C++ port of tools/hareketli_nesne/hat.py (docs/1-konum-harita.md & docs/2-ar-sabitlik.md)

#include <opencv2/core.hpp>
#include <opencv2/imgproc.hpp>
#include <opencv2/calib3d.hpp>
#include <opencv2/video/tracking.hpp>
#include <opencv2/objdetect/aruco_detector.hpp>

#include <algorithm>
#include <chrono>
#include <cmath>
#include <cstdint>
#include <cstring>
#include <map>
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
constexpr double H_KAM = 0.1721;
constexpr double KENAR = 0.18;

// BEV & panoramic strip constants (hat.py)
constexpr double BEV_R = 1.15;
constexpr int BEV_N = 230;
constexpr double PX_M = BEV_N / (2.0 * BEV_R);
constexpr int PAN_GEN = 512;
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

struct HaritaKayit {
    int id = 0;
    double x = 0.0, y = 0.12, z = 0.0, aci = 0.0;
    int gozlem = 0;
    double agirlik = 0.0;
    bool guvenli_kilit = false;
};

struct CiftMesafe {
    double toplam = 0.0;
    int adet = 0;
};

struct HamGozlem {
    int id;
    double x, y, z, aci, mesafe, kenar_px, err;
    bool belirsiz;
    double merkez_uzak;
};

struct KonumMotoru {
    Mat3 lens2_don;
    double egim_yan_deg = 2.46;
    double egim_ileri_deg = 0.73;
    bool egim_kalibre = false;
    std::vector<double> egim_yan_ornek;
    std::vector<double> egim_ileri_ornek;
    Mat3 egim_m;
    std::vector<SanalKamera> yuzler;
    cv::aruco::ArucoDetector detector;
    cv::Mat nesne_pts;

    cv::Mat bev_m1, bev_m2, halka;
    cv::Mat pan_m1, pan_m2;
    cv::Mat hanning_y;

    cv::Mat prev_bev, prev_pan;
    cv::Mat bev_statik;
    int n_har = 0;

    std::map<int, HaritaKayit> harita;
    std::map<std::pair<int, int>, CiftMesafe> cift_mesafe;
    double x = 0.0, z = 0.0, yaw = 0.0;
    double poz_guven = 0.0;
    bool inited = false;
    int gap_frames = 0;

    KonumMotoru()
        : lens2_don(don_mat(-0.141, 0.984, 0.683)),
          egim_m(don_mat(0.0, 0.0, 2.46).mul(don_mat(-0.73, 0.0, 0.0))),
          detector(cv::aruco::getPredefinedDictionary(cv::aruco::DICT_4X4_50), make_params()) {
        double h = KENAR * 0.5;
        nesne_pts = (cv::Mat_<double>(4, 3) <<
            -h,  h, 0.0,
             h,  h, 0.0,
             h, -h, 0.0,
            -h, -h, 0.0);

        hanning_y = cv::Mat(PAN_YUK, 1, CV_32FC1);
        for (int y = 0; y < PAN_YUK; ++y)
            hanning_y.at<float>(y, 0) = static_cast<float>(0.5 - 0.5 * std::cos(2.0 * PI * y / (PAN_YUK - 1)));

        lutlari_kur();
        sifirla();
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
        halka = cv::Mat::zeros(BEV_N, BEV_N, CV_8UC1);
        for (int v = 0; v < BEV_N; ++v) {
            double gz = BEV_R - (v + 0.5) / BEV_N * (2.0 * BEV_R);
            for (int u = 0; u < BEV_N; ++u) {
                double gx = (u + 0.5) / BEV_N * (2.0 * BEV_R) - BEV_R;
                cv::Vec3d pt(gx, -H_KAM, gz);
                pt /= std::max(cv::norm(pt), 1e-8);
                yon_piksel(pt, mx.at<float>(v, u), my.at<float>(v, u));
                double r = std::hypot(gx, gz);
                if (r >= 0.32 && r <= 1.05) halka.at<uint8_t>(v, u) = 255;
            }
        }
        cv::convertMaps(mx, my, bev_m1, bev_m2, CV_16SC2);
    }

    void build_pan_lut() {
        cv::Mat mx(PAN_YUK, PAN_GEN, CV_32FC1), my(PAN_YUK, PAN_GEN, CV_32FC1);
        double lat_min = 5.0 * DEG2RAD, lat_max = 45.0 * DEG2RAD;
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

    void sifirla() {
        harita.clear();
        harita[0] = HaritaKayit{ 0, 0.0, 0.12, 0.0, 0.0, 100, 100.0, true };
        cift_mesafe.clear();
        x = z = yaw = 0.0;
        poz_guven = 0.0;
        inited = false;
        gap_frames = 0;
        egim_kalibre = false;
        egim_yan_ornek.clear();
        egim_ileri_ornek.clear();
        if (std::abs(egim_yan_deg - 2.46) > 0.01 || std::abs(egim_ileri_deg - 0.73) > 0.01) {
            egim_yan_deg = 2.46;
            egim_ileri_deg = 0.73;
            lutlari_kur();
        } else {
            prev_bev.release();
            prev_pan.release();
        }
        bev_statik = cv::Mat::zeros(BEV_N, BEV_N, CV_32FC1);
        n_har = 0;
    }

    double yaw_phase_corr(const cv::Mat& a8, const cv::Mat& b8) const {
        cv::Mat a, b;
        a8.convertTo(a, CV_32F);
        b8.convertTo(b, CV_32F);
        a -= cv::mean(a)[0];
        b -= cv::mean(b)[0];
        for (int y = 0; y < PAN_YUK; ++y) {
            float w = hanning_y.at<float>(y, 0);
            a.row(y) *= w;
            b.row(y) *= w;
        }
        cv::Mat fa, fb, R, cc;
        cv::dft(a, fa, cv::DFT_COMPLEX_OUTPUT);
        cv::dft(b, fb, cv::DFT_COMPLEX_OUTPUT);
        cv::mulSpectrums(fa, fb, R, 0, true);
        // Normalize cross-power spectrum
        for (int y = 0; y < R.rows; ++y) {
            cv::Vec2f* row = R.ptr<cv::Vec2f>(y);
            for (int c = 0; c < R.cols; ++c) {
                float mag = std::hypot(row[c][0], row[c][1]) + 1e-6f;
                row[c][0] /= mag;
                row[c][1] /= mag;
            }
        }
        cv::idft(R, cc, cv::DFT_REAL_OUTPUT | cv::DFT_SCALE);
        std::vector<float> best_r(PAN_GEN, -1e9f);
        int rows_check[7] = { 0, 1, 2, 3, PAN_YUK - 3, PAN_YUK - 2, PAN_YUK - 1 };
        for (int ri : rows_check) {
            const float* rp = cc.ptr<float>(ri);
            for (int c = 0; c < PAN_GEN; ++c)
                if (rp[c] > best_r[c]) best_r[c] = rp[c];
        }
        int idx = static_cast<int>(std::max_element(best_r.begin(), best_r.end()) - best_r.begin());
        float lv = best_r[(idx - 1 + PAN_GEN) % PAN_GEN];
        float cv_ = best_r[idx];
        float rv = best_r[(idx + 1) % PAN_GEN];
        double denom = lv - 2.0 * cv_ + rv;
        double sub = std::abs(denom) > 1e-9 ? std::max(-0.5, std::min(0.5, 0.5 * (lv - rv) / denom)) : 0.0;
        double shift = idx + sub;
        if (shift > PAN_GEN * 0.5) shift -= PAN_GEN;
        return shift * (360.0 / PAN_GEN);
    }

    static double median_val(std::vector<double> v) {
        if (v.empty()) return 0.0;
        size_t m = v.size() / 2;
        std::nth_element(v.begin(), v.begin() + m, v.end());
        return v[m];
    }

    void bev_trans_given_yaw(const cv::Mat& ba, const cv::Mat& bb, const cv::Mat& mask,
                             double dyaw_deg, double& dx_out, double& dz_out) const {
        dx_out = dz_out = 0.0;
        std::vector<cv::Point2f> pts;
        cv::goodFeaturesToTrack(ba, pts, 280, 0.008, 5.0, mask);
        if (pts.size() < 12) return;

        std::vector<cv::Point2f> q, p_back;
        std::vector<uint8_t> st, st_b;
        std::vector<float> err, err_b;
        cv::calcOpticalFlowPyrLK(ba, bb, pts, q, st, err, cv::Size(21, 21), 3);

        std::vector<cv::Point2f> ok_p, ok_q;
        ok_p.reserve(pts.size());
        ok_q.reserve(pts.size());
        for (size_t i = 0; i < pts.size(); ++i) {
            if (st[i] == 1 && err[i] < 18.0f) {
                ok_p.push_back(pts[i]);
                ok_q.push_back(q[i]);
            }
        }
        if (ok_p.size() < 10) return;

        cv::calcOpticalFlowPyrLK(bb, ba, ok_q, p_back, st_b, err_b, cv::Size(21, 21), 3);
        double cx = BEV_N * 0.5 - 0.5, cy = BEV_N * 0.5 - 0.5;
        double th = dyaw_deg * DEG2RAD;
        double ct = std::cos(th), st_ = std::sin(th);

        std::vector<double> du, dv, du_nb, dv_nb;
        for (size_t i = 0; i < ok_p.size(); ++i) {
            if (st_b[i] != 1) continue;
            double fb = std::hypot(ok_p[i].x - p_back[i].x, ok_p[i].y - p_back[i].y);
            if (fb >= 1.0) continue;
            double u0 = ok_p[i].x - cx, v0 = ok_p[i].y - cy;
            double ddu = (ok_q[i].x - cx) - (u0 * ct + v0 * st_);
            double ddv = (ok_q[i].y - cy) - (-u0 * st_ + v0 * ct);
            du.push_back(ddu);
            dv.push_back(ddv);
            if (std::hypot(ok_q[i].x - ok_p[i].x, ok_q[i].y - ok_p[i].y) > 0.6) {
                du_nb.push_back(ddu);
                dv_nb.push_back(ddv);
            }
        }
        if (du.size() < 10) return;
        const auto& u_use = (std::abs(dyaw_deg) > 1.5 && du_nb.size() >= 10) ? du_nb : du;
        const auto& v_use = (std::abs(dyaw_deg) > 1.5 && dv_nb.size() >= 10) ? dv_nb : dv;
        double med_u = median_val(u_use), med_v = median_val(v_use);
        std::vector<double> iu, iv;
        for (size_t i = 0; i < u_use.size(); ++i) {
            if (std::hypot(u_use[i] - med_u, v_use[i] - med_v) < 1.8) {
                iu.push_back(u_use[i]);
                iv.push_back(v_use[i]);
            }
        }
        if (iu.size() < 8) return;
        dx_out = -median_val(iu) / PX_M;
        dz_out = median_val(iv) / PX_M;
    }
};

KonumMotoru* g_motor = nullptr;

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

ARAKI_API void araki_sifirla() {
    motor().sifirla();
}

ARAKI_API int araki_harita_oku(ArakiIsaret* out_list, int max_n) {
    auto& m = motor();
    int n = 0;
    for (const auto& kv : m.harita) {
        if (n >= max_n) break;
        const auto& k = kv.second;
        out_list[n++] = ArakiIsaret{
            k.id,
            static_cast<float>(k.x),
            static_cast<float>(k.y),
            static_cast<float>(k.z),
            static_cast<float>(k.aci),
            k.gozlem
        };
    }
    return n;
}

ARAKI_API int araki_adim(const uint8_t* y_data, int w, int h, int stride, int stationary, ArakiPozSonuc* out) {
    if (!y_data || !out || w != HAM_GEN || h != HAM_YUK || stride < w) return 0;
    auto t0 = std::chrono::steady_clock::now();
    auto& m = motor();

    cv::Mat gri(h, w, CV_8UC1, const_cast<uint8_t*>(y_data), static_cast<size_t>(stride));

    // 1) Cheap CPU Odometry (360° phase correlation yaw + BEV Lucas-Kanade translation)
    cv::Mat cur_bev, cur_pan;
    cv::remap(gri, cur_bev, m.bev_m1, m.bev_m2, cv::INTER_LINEAR);
    cv::remap(gri, cur_pan, m.pan_m1, m.pan_m2, cv::INTER_LINEAR);

    double dy = 0.0, dx_l = 0.0, dz_l = 0.0;
    if (!m.prev_bev.empty()) {
        cv::Mat mask = m.halka.clone();
        if (m.n_har >= 8) {
            for (int r = 0; r < BEV_N; ++r) {
                const float* sp = m.bev_statik.ptr<float>(r);
                uint8_t* mp = mask.ptr<uint8_t>(r);
                for (int c = 0; c < BEV_N; ++c)
                    if (sp[c] > 0.78f) mp[c] = 0;
            }
        }
        dy = m.yaw_phase_corr(m.prev_pan, cur_pan);
        if (std::abs(dy) > 45.0) dy = 0.0;
        m.bev_trans_given_yaw(m.prev_bev, cur_bev, mask, dy, dx_l, dz_l);
        double ad = std::hypot(dx_l, dz_l);
        if (ad > 0.008 && ad < 0.30 && std::abs(dy) < 4.0 && m.n_har < 20) {
            m.n_har++;
            float al = 1.0f / m.n_har;
            for (int r = 0; r < BEV_N; ++r) {
                const uint8_t* c1 = cur_bev.ptr<uint8_t>(r);
                const uint8_t* c0 = m.prev_bev.ptr<uint8_t>(r);
                float* sp = m.bev_statik.ptr<float>(r);
                for (int c = 0; c < BEV_N; ++c) {
                    float st_v = std::abs(static_cast<int>(c1[c]) - static_cast<int>(c0[c])) < 3 ? 1.0f : 0.0f;
                    sp[c] = (1.0f - al) * sp[c] + al * st_v;
                }
            }
        }
    }
    m.prev_bev = cur_bev;
    m.prev_pan = cur_pan;

    double ad = std::hypot(dx_l, dz_l);
    if (m.inited) {
        if (!(stationary && std::abs(dy) < 0.4 && ad < 0.008)) {
            // docs/1-konum-harita.md: odometri yalnız 0,2-2,0 sn (<=30 kare) kör boşlukta (x, z) taşır;
            // >2 sn kör bölgede sürüklenmeyi önlemek için (x, z) dondurulur, yalnız 360° yaw sürer.
            if (m.gap_frames <= 30 && ad > 0.005 && ad < 0.42) {
                double ym = (m.yaw + 0.5 * dy) * DEG2RAD;
                m.x += dx_l * std::cos(ym) + dz_l * std::sin(ym);
                m.z += -dx_l * std::sin(ym) + dz_l * std::cos(ym);
            }
            m.yaw = wrap_deg(m.yaw + dy);
        }
    }

    // 2) 15 FPS ArUco on 6 virtual faces (NO blur gate!) + Auto-Tilt from ID 0
    struct BilinenAday {
        int id;
        double dist, tx, tz, kenar_px, err, merkez_uzak;
        bool belirsiz;
        double rx_ippe, rz_ippe, yaw_ippe;
        bool ippe_var;
    };
    std::map<int, BilinenAday> bilinen_sonuc;
    std::map<int, HamGozlem> ham_sonuc;
    int kapi_gor = 0;

    cv::Mat yuz_gri;
    for (const auto& yuz : m.yuzler) {
        cv::remap(gri, yuz_gri, yuz.m1, yuz.m2, cv::INTER_LINEAR, cv::BORDER_CONSTANT, cv::Scalar(0));
        std::vector<std::vector<cv::Point2f>> koseler;
        std::vector<int> idler;
        m.detector.detectMarkers(yuz_gri, koseler, idler);
        if (idler.empty()) continue;

        cv::Mat Kc = (cv::Mat_<double>(3, 3) << yuz.f, 0.0, yuz.cx, 0.0, yuz.f, yuz.cy, 0.0, 0.0, 1.0);
        for (size_t idx = 0; idx < idler.size(); ++idx) {
            int iid = idler[idx];
            if (iid < 0 || iid > 7) continue;
            const auto& k = koseler[idx];
            if (k.size() != 4) continue;

            cv::Mat img_pts(4, 2, CV_64FC1);
            double mx_c = 0.0, my_c = 0.0, kenar_px = 0.0;
            for (int j = 0; j < 4; ++j) {
                img_pts.at<double>(j, 0) = k[j].x;
                img_pts.at<double>(j, 1) = k[j].y;
                mx_c += k[j].x * 0.25;
                my_c += k[j].y * 0.25;
                kenar_px += std::hypot(k[j].x - k[(j + 1) % 4].x, k[j].y - k[(j + 1) % 4].y) * 0.25;
            }
            if (kenar_px < 14.0) continue;
            double merkez_uzak = std::abs(mx_c - yuz.cx) + std::abs(my_c - yuz.cy);

            std::vector<cv::Mat> rvecs, tvecs;
            cv::Mat reproj_err;
            int nsol = 0;
            try {
                nsol = cv::solvePnPGeneric(m.nesne_pts, img_pts, Kc, cv::noArray(),
                                           rvecs, tvecs, false, cv::SOLVEPNP_IPPE_SQUARE,
                                           cv::noArray(), cv::noArray(), reproj_err);
            } catch (...) {
                continue;
            }
            if (nsol <= 0) continue;

            struct Sol {
                double puan, err, dist, tr_x, tr_y, tr_z, aci;
                cv::Vec3d up_rob;
            };
            std::vector<Sol> valid;
            for (int s = 0; s < nsol; ++s) {
                double err = reproj_err.at<double>(s, 0);
                cv::Mat Rm;
                cv::Rodrigues(rvecs[s], Rm);
                cv::Vec3d t(tvecs[s].at<double>(0), tvecs[s].at<double>(1), tvecs[s].at<double>(2));
                cv::Vec3d nk(Rm.at<double>(0, 2), Rm.at<double>(1, 2), Rm.at<double>(2, 2));
                cv::Vec3d nr = yuz.R.mul(nk);
                double egim = std::asin(std::min(1.0, std::abs(nr[1]))) * RAD2DEG;
                if (err > 1.2 || egim > 32.0) continue;

                cv::Vec3d tr = yuz.R.mul(t);
                double nx = nr[0], nz = nr[2];
                double nn = std::hypot(nx, nz);
                if (nn < 1e-6) continue;
                nx /= nn; nz /= nn;
                if (nx * (-tr[0]) + nz * (-tr[2]) < 0.0) { nx = -nx; nz = -nz; }
                double dist = std::hypot(tr[0], tr[2]);
                double aci = std::atan2(nx, nz);
                cv::Vec3d uk(Rm.at<double>(0, 1), Rm.at<double>(1, 1), Rm.at<double>(2, 1));
                cv::Vec3d ur = yuz.R.mul(uk);
                if (ur[1] < 0.0) ur = -ur;
                valid.push_back(Sol{ err + 0.1 * egim, err, dist, tr[0], tr[1], tr[2], aci, ur });
            }
            if (valid.empty()) continue;
            std::sort(valid.begin(), valid.end(), [](const Sol& a, const Sol& b) { return a.puan < b.puan; });

            if (iid == 0) {
                kapi_gor = 1;
                // Otomatik dinamik kamera eğim kalibrasyonu (CLAUDE.md & 1-konum-harita.md):
                // Kapı (ID 0) dikey duvar işareti üzerinden kameranın gerçek yan/ileri eğimini ölç.
                if (!m.egim_kalibre && valid[0].dist <= 2.0 && kenar_px >= 24.0 && valid[0].err <= 0.55) {
                    cv::Vec3d up_raw = m.egim_m.mul(valid[0].up_rob);
                    double un = cv::norm(up_raw);
                    if (un > 1e-6) {
                        up_raw /= un;
                        double r_deg = std::atan2(-up_raw[0], up_raw[1]) * RAD2DEG;
                        double p_deg = std::asin(std::max(-1.0, std::min(1.0, -up_raw[2]))) * RAD2DEG;
                        if (std::abs(r_deg) <= 10.0 && std::abs(p_deg) <= 10.0) {
                            m.egim_yan_ornek.push_back(r_deg);
                            m.egim_ileri_ornek.push_back(p_deg);
                        }
                    }
                }
            }

            bool belirsiz = valid.size() > 1 && valid[1].puan < 1.3 * valid[0].puan + 0.1;
            const Sol& best_ham = valid[0];
            auto it_h = ham_sonuc.find(iid);
            if (it_h == ham_sonuc.end() || merkez_uzak < it_h->second.merkez_uzak) {
                ham_sonuc[iid] = HamGozlem{
                    iid, best_ham.tr_x, best_ham.tr_y, best_ham.tr_z,
                    best_ham.aci, best_ham.dist, kenar_px, best_ham.err, belirsiz, merkez_uzak
                };
            }

            // Known marker in map
            auto it_m = m.harita.find(iid);
            if (it_m != m.harita.end()) {
                const auto& mk = it_m->second;
                Poz2 m_ev{ mk.x, mk.z, mk.aci };
                int chosen_i = 0;
                double best_df = 1e9;
                double chosen_rx = 0, chosen_rz = 0, chosen_yaw = 0;
                for (size_t s = 0; s < valid.size(); ++s) {
                    Poz2 m_rob{ valid[s].tr_x, valid[s].tr_z, valid[s].aci };
                    Poz2 r_ev = m_ev.sonra(m_rob.ters());
                    double yd = wrap_deg(r_ev.aci * RAD2DEG);
                    if (!m.inited || valid.size() == 1) {
                        chosen_i = static_cast<int>(s);
                        chosen_rx = r_ev.x; chosen_rz = r_ev.z; chosen_yaw = yd;
                        break;
                    }
                    double dp_m = std::hypot(r_ev.x - m.x, r_ev.z - m.z);
                    double df = dp_m * 45.0 + std::abs(aci_fark_deg(yd, m.yaw));
                    if (df < best_df) {
                        best_df = df;
                        chosen_i = static_cast<int>(s);
                        chosen_rx = r_ev.x; chosen_rz = r_ev.z; chosen_yaw = yd;
                    }
                }
                auto it_b = bilinen_sonuc.find(iid);
                if (it_b == bilinen_sonuc.end() || merkez_uzak < it_b->second.merkez_uzak) {
                    bilinen_sonuc[iid] = BilinenAday{
                        iid, valid[0].dist, valid[0].tr_x, valid[0].tr_z, kenar_px, valid[0].err, merkez_uzak,
                        belirsiz, chosen_rx, chosen_rz, chosen_yaw, true
                    };
                }
            }
        }
    }

    // 2.5) 15 yakın ve keskin Kapı örneği toplanınca dinamik kamera eğimini tek sefer kilitle
    if (!m.egim_kalibre && m.egim_yan_ornek.size() >= 15) {
        double med_r = KonumMotoru::median_val(m.egim_yan_ornek);
        double med_p = KonumMotoru::median_val(m.egim_ileri_ornek);
        m.egim_kalibre = true;
        bool degisti = false;
        if (std::abs(med_r - m.egim_yan_deg) > 0.65) { m.egim_yan_deg = med_r; degisti = true; }
        // Tek küçük ArUco'da ileri/geri eğim ±1.2° gürültülüdür; yalnız kamera gerçekten 1.8°+ kaydıysa güncelle
        if (std::abs(med_p - m.egim_ileri_deg) > 1.8) { m.egim_ileri_deg = med_p; degisti = true; }
        if (degisti) {
            m.lutlari_kur();
            m.harita[0].gozlem = 100;
        }
    }

    // 2.6) Ortak karede görülen tüm işaret çiftlerinin saf tvec mesafesini kaydet (sıfır PnP açı hatası!)
    if (ham_sonuc.size() >= 2) {
        std::vector<const HamGozlem*> hlist;
        for (const auto& kv : ham_sonuc)
            if (kv.second.mesafe <= 2.5 && kv.second.kenar_px >= 18.0) hlist.push_back(&kv.second);
        for (size_t i = 0; i < hlist.size(); ++i) {
            for (size_t j = i + 1; j < hlist.size(); ++j) {
                int a = std::min(hlist[i]->id, hlist[j]->id);
                int b = std::max(hlist[i]->id, hlist[j]->id);
                double d12 = std::hypot(hlist[i]->x - hlist[j]->x, hlist[i]->z - hlist[j]->z);
                if (d12 < 0.20 || d12 > 12.0) continue;
                auto& cm = m.cift_mesafe[{a, b}];
                if (cm.adet < 3 || std::abs(d12 - (cm.toplam / cm.adet)) < 0.25) {
                    cm.toplam += d12;
                    cm.adet++;
                }
            }
        }
    }

    // 3) 2B Procrustes (2+ işaret: sıfır rvec hatası!) + Tek İşaret Yön/Mesafe Kilidi + Yumuşak Sıçrama Eritme
    std::vector<BilinenAday> good;
    double max_d = m.inited ? 2.35 : 2.8;
    for (const auto& kv : bilinen_sonuc)
        if (kv.second.dist <= max_d && kv.second.kenar_px >= 18.0) good.push_back(kv.second);

    double min_d = -1.0;
    for (const auto& a : good)
        if (min_d < 0.0 || a.dist < min_d) min_d = a.dist;

    if (!good.empty()) {
        if (!m.inited) {
            // İlk kilit: Kapı (ID 0) veya en yakın bilinen işaretin IPPE pozu
            const BilinenAday* init_a = &good[0];
            for (const auto& a : good)
                if (a.id == 0 || (init_a->id != 0 && a.dist < init_a->dist)) init_a = &a;
            m.x = init_a->rx_ippe;
            m.z = init_a->rz_ippe;
            m.yaw = init_a->yaw_ippe;
            m.inited = true;
            m.poz_guven = 1.0;
        } else if (good.size() >= 2) {
            // 2+ bilinen işaret: saf (tx, tz) <-> (mx, mz) 2B Procrustes (Kabsch) — PnP yüzey açısına SIFIR bağımlılık!
            double w_sum = 0.0, cmx = 0.0, cmz = 0.0, wmx = 0.0, wmz = 0.0;
            std::vector<double> ws(good.size());
            for (size_t i = 0; i < good.size(); ++i) {
                const auto& mk = m.harita[good[i].id];
                double wi = 1.0 / (good[i].dist * good[i].dist + 0.1);
                ws[i] = wi;
                w_sum += wi;
                cmx += good[i].tx * wi; cmz += good[i].tz * wi;
                wmx += mk.x * wi;       wmz += mk.z * wi;
            }
            cmx /= w_sum; cmz /= w_sum; wmx /= w_sum; wmz /= w_sum;
            double C = 0.0, S = 0.0;
            for (size_t i = 0; i < good.size(); ++i) {
                const auto& mk = m.harita[good[i].id];
                double wn = ws[i] / w_sum;
                double dcx = good[i].tx - cmx, dcz = good[i].tz - cmz;
                double dwx = mk.x - wmx,       dwz = mk.z - wmz;
                C += wn * (dwx * dcx + dwz * dcz);
                S += wn * (dwx * dcz - dwz * dcx);
            }
            double ryaw_rad = std::atan2(S, C);
            double cy = std::cos(ryaw_rad), sy = std::sin(ryaw_rad);
            double rx = wmx - (cmx * cy + cmz * sy);
            double rz = wmz - (-cmx * sy + cmz * cy);
            double ryaw = wrap_deg(ryaw_rad * RAD2DEG);

            double rms_sq = 0.0;
            for (size_t i = 0; i < good.size(); ++i) {
                const auto& mk = m.harita[good[i].id];
                double px = rx + good[i].tx * cy + good[i].tz * sy;
                double pz = rz - good[i].tx * sy + good[i].tz * cy;
                rms_sq += (px - mk.x) * (px - mk.x) + (pz - mk.z) * (pz - mk.z);
            }
            double rms = std::sqrt(rms_sq / good.size());
            double jump_cm = std::hypot(rx - m.x, rz - m.z) * 100.0;
            double dyaw_err = std::abs(aci_fark_deg(ryaw, m.yaw));

            if (rms < 0.22 && (m.gap_frames > 10 || (jump_cm < 45.0 && dyaw_err < 28.0))) {
                // Dururken tam kilit (ZUPT, 0 titreme); hareketliyken küçük gürültüyü süzen yumuşak kazanç
                double kp = 0.0, ky = 0.0;
                if (m.gap_frames > 30) {
                    kp = 0.45; ky = 0.45;
                } else if (stationary) {
                    if (jump_cm >= 4.5) kp = 0.08;
                    if (dyaw_err >= 2.2) ky = 0.08;
                } else {
                    kp = (jump_cm < 2.0) ? 0.08 : (jump_cm < 6.0 ? 0.16 : (rms < 0.08 ? 0.26 : 0.16));
                    ky = (dyaw_err < 0.5) ? 0.06 : (dyaw_err < 3.0 ? 0.14 : (rms < 0.08 ? 0.24 : 0.15));
                }
                double dx_step = kp * (rx - m.x);
                double dz_step = kp * (rz - m.z);
                double dy_step = ky * aci_fark_deg(ryaw, m.yaw);
                // ~0,2 sn yumuşak sıçrama eritme (uzun kör boşluk dönüşünde hızlı kilit)
                double max_step = (m.gap_frames > 30) ? 0.25 : ((m.gap_frames > 20) ? 0.09 : 0.05);
                double sn = std::hypot(dx_step, dz_step);
                if (sn > max_step) { dx_step *= max_step / sn; dz_step *= max_step / sn; }
                double max_dy = (m.gap_frames > 30) ? 12.0 : 3.5;
                dy_step = std::max(-max_dy, std::min(max_dy, dy_step));
                m.x += dx_step;
                m.z += dz_step;
                m.yaw = wrap_deg(m.yaw + dy_step);
            }
        } else {
            // Tek bilinen işaret: 360° Faz Korelasyonu yaw + temiz (tx, tz) yön/mesafe kilidi!
            // Uzak tek işaretin titrek yüzey açısının konumu 40 cm savurmasını tamamen engeller.
            const auto& a = good[0];
            const auto& mk = m.harita[a.id];
            if (!stationary && a.dist <= 1.55 && a.kenar_px >= 24.0 && !a.belirsiz && a.ippe_var) {
                double df = std::abs(aci_fark_deg(a.yaw_ippe, m.yaw));
                if (df > 0.6 && df < 12.0) {
                    double ky = (a.id == 0) ? 0.06 : 0.025;
                    double dy_step = std::max(-2.5, std::min(2.5, ky * aci_fark_deg(a.yaw_ippe, m.yaw)));
                    m.yaw = wrap_deg(m.yaw + dy_step);
                }
            }
            double yr = m.yaw * DEG2RAD;
            double cy = std::cos(yr), sy = std::sin(yr);
            double rx_bear = mk.x - (a.tx * cy + a.tz * sy);
            double rz_bear = mk.z - (-a.tx * sy + a.tz * cy);
            double jump_cm = std::hypot(rx_bear - m.x, rz_bear - m.z) * 100.0;
            if (m.gap_frames > 10 || jump_cm < 35.0) {
                double kp = 0.0;
                if (m.gap_frames > 30) kp = 0.42;
                else if (stationary) kp = (jump_cm < 5.0) ? 0.0 : 0.08;
                else if (jump_cm < 2.0) kp = 0.07;
                else if (a.dist <= 1.60) kp = 0.18;
                else if (a.dist <= 2.20) kp = 0.12;
                else kp = 0.06;
                double dx_step = kp * (rx_bear - m.x);
                double dz_step = kp * (rz_bear - m.z);
                double max_step = (m.gap_frames > 30) ? 0.25 : ((m.gap_frames > 20) ? 0.09 : 0.045);
                double sn = std::hypot(dx_step, dz_step);
                if (sn > max_step) { dx_step *= max_step / sn; dz_step *= max_step / sn; }
                m.x += dx_step;
                m.z += dz_step;
            }
        }
        m.gap_frames = 0;
    } else {
        m.gap_frames++;
    }

    // 3.5) Gerçek konum sinyal güveni (0..1): kule sayısı, mesafe ve kör boşluk süresine göre
    double hedef_guven = 0.0;
    if (m.inited) {
        if (good.size() >= 2) {
            hedef_guven = 1.0;
        } else if (good.size() == 1) {
            if (min_d <= 1.80) hedef_guven = 1.0;
            else if (min_d <= 2.80) hedef_guven = 1.0 - 0.22 * ((min_d - 1.80) / 1.0);
            else hedef_guven = 0.72;
        } else {
            double gap_s = m.gap_frames / 15.0;
            if (gap_s <= 1.0) hedef_guven = 0.90 - 0.25 * gap_s;
            else if (gap_s <= 2.0) hedef_guven = 0.65 - 0.45 * (gap_s - 1.0);
            else if (gap_s <= 2.5) hedef_guven = 0.20 * (1.0 - (gap_s - 2.0) / 0.5);
            else hedef_guven = 0.0;
        }
    }
    m.poz_guven = m.inited ? (m.poz_guven + 0.22 * (hedef_guven - m.poz_guven)) : 0.0;

    // 4) Sıfır-drift ortak görüş kuralı + yüksek güvenli harita düzeltme + çift-mesafe gevşetme:
    if (m.inited && !good.empty()) {
        auto it0 = ham_sonuc.find(0);
        if (it0 != ham_sonuc.end() && it0->second.mesafe <= 2.5 && it0->second.kenar_px >= 18.0) {
            auto& hk0 = m.harita[0];
            double my0 = std::max(0.08, std::min(0.90, H_KAM + it0->second.y));
            if (hk0.gozlem == 100) { hk0.y = my0; hk0.gozlem = 101; }
            else if (hk0.gozlem > 100 && hk0.gozlem < 115) {
                hk0.gozlem++;
                double a = 1.0 / (hk0.gozlem - 100);
                hk0.y += (my0 - hk0.y) * a;
            }
        }
        bool kapi_var = false;
        for (const auto& a : good) if (a.id == 0 && a.dist <= 2.4) kapi_var = true;
        double poz_w = (good.size() >= 2 || kapi_var) ? 4.0 : 0.5;
        bool yuksek_guven = (poz_w >= 4.0);

        double yr = m.yaw * DEG2RAD;
        double ct = std::cos(yr), st = std::sin(yr);
        for (const auto& kv : ham_sonuc) {
            const auto& g = kv.second;
            // Uzak/bulanık (>2.25 m veya <20 px) işaretleri haritaya alma; yaklaşınca net kilitlensin
            if (g.id <= 0 || g.id > 7 || g.mesafe > 2.25 || g.kenar_px < 20.0) continue;
            double mx = m.x + (g.x * ct + g.z * st);
            double my = std::max(0.08, std::min(0.90, H_KAM + g.y));
            double mz = m.z + (-g.x * st + g.z * ct);
            double ma = wrap_rad(yr + g.aci);
            double w_obs = poz_w / (g.mesafe * g.mesafe + 0.2);

            auto it = m.harita.find(g.id);
            if (it == m.harita.end()) {
                m.harita[g.id] = HaritaKayit{ g.id, mx, my, mz, ma, 1, w_obs, yuksek_guven };
            } else {
                auto& hk = it->second;
                double d_old = std::hypot(mx - hk.x, mz - hk.z);
                if (!hk.guvenli_kilit && yuksek_guven) {
                    // Düşük güvenle tek kuleden tahmin edilen konum, Kapı/çift kule görünce temiz değere çekilir
                    hk.x = mx; hk.y = my; hk.z = mz; hk.aci = ma;
                    hk.gozlem = std::max(hk.gozlem, 2);
                    hk.agirlik = w_obs;
                    hk.guvenli_kilit = true;
                } else if (d_old < 0.35 && hk.agirlik < 120.0) {
                    double nw = hk.agirlik + w_obs;
                    double al = w_obs / nw;
                    hk.x += (mx - hk.x) * al;
                    hk.y += (my - hk.y) * al;
                    hk.z += (mz - hk.z) * al;
                    if (!g.belirsiz) hk.aci = wrap_rad(hk.aci + wrap_rad(ma - hk.aci) * al);
                    hk.agirlik = nw;
                    hk.gozlem = std::min(99, hk.gozlem + 1);
                }
            }
        }

        // Çevrimiçi 2B yay gevşetme (<0.02 ms): tüm kuleler arası mesafeyi ölçülen gerçek tvec mesafesine kilitle
        if (m.harita.size() >= 3 && m.cift_mesafe.size() >= 2) {
            for (int iter = 0; iter < 6; ++iter) {
                for (const auto& kv : m.cift_mesafe) {
                    if (kv.second.adet < 3) continue;
                    int a = kv.first.first, b = kv.first.second;
                    auto ia = m.harita.find(a), ib = m.harita.find(b);
                    if (ia == m.harita.end() || ib == m.harita.end()) continue;
                    double d_hedef = kv.second.toplam / kv.second.adet;
                    double dx_ab = ib->second.x - ia->second.x;
                    double dz_ab = ib->second.z - ia->second.z;
                    double d_cur = std::hypot(dx_ab, dz_ab);
                    if (d_cur < 0.05) continue;
                    double err_d = d_cur - d_hedef;
                    double ux = dx_ab / d_cur, uz = dz_ab / d_cur;
                    double wa = (a == 0) ? 0.0 : (1.0 / (ia->second.agirlik + 1.0));
                    double wb = (b == 0) ? 0.0 : (1.0 / (ib->second.agirlik + 1.0));
                    double wt = wa + wb;
                    if (wt < 1e-9) continue;
                    double step = 0.15 * err_d;
                    ia->second.x += step * (wa / wt) * ux;
                    ia->second.z += step * (wa / wt) * uz;
                    ib->second.x -= step * (wb / wt) * ux;
                    ib->second.z -= step * (wb / wt) * uz;
                }
            }
        }
    }

    auto t1 = std::chrono::steady_clock::now();
    float ms = std::chrono::duration<float, std::milli>(t1 - t0).count();

    int maske = 0;
    for (const auto& kv : ham_sonuc)
        if (kv.first >= 0 && kv.first <= 7) maske |= (1 << kv.first);

    out->x = static_cast<float>(m.x);
    out->z = static_cast<float>(m.z);
    out->yaw_deg = static_cast<float>(m.yaw);
    out->inited = m.inited ? 1 : 0;
    out->kapi_gorunuyor = kapi_gor;
    out->goren_bilinen = static_cast<int>(good.size());
    out->goren_toplam = static_cast<int>(ham_sonuc.size());
    out->gap_frames = m.gap_frames;
    out->harita_sayisi = static_cast<int>(m.harita.size());
    out->min_mesafe = static_cast<float>(min_d);
    out->islem_ms = ms;
    out->gorunen_maske = maske;
    out->poz_guven = static_cast<float>(m.poz_guven);
    out->egim_yan_deg = static_cast<float>(m.egim_yan_deg);
    out->egim_ileri_deg = static_cast<float>(m.egim_ileri_deg);
    out->egim_kalibre = m.egim_kalibre ? 1 : 0;
    return 1;
}
