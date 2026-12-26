"""Robot panelinin "bağlı ama veri akmıyor" bekçisini robotsuz sınar: python tools/ag_bekcisi_dene.py"""
import os, sys, types
if os.name == "nt":      # panel Linux için yazıldı, yalnız içe aktarılabilsin diye
    for ad in ("fcntl", "termios", "pwd", "grp"): sys.modules.setdefault(ad, types.ModuleType(ad))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "robot", "jetson", "robot_paneli"))
import robot_paneli as p

IYI, KOTU = "aa:aa:aa:aa:aa:aa", "bb:bb:bb:bb:bb:bb"
class Ag:
    """Sahte Wi-Fi: hangi noktadayız, hangileri veri akıtıyor."""
    def __init__(s): s.bssid, s.akan, s.profil, s.kilit, s.cagri = IYI, {IYI}, "okul", "", []
    def nmcli(s, *a, **k):
        s.cagri.append(a)
        if "modify" in a and "802-11-wireless.bssid" in a: s.kilit = a[a.index("802-11-wireless.bssid") + 1]
        if "up" in a: s.bssid = s.kilit or KOTU      # serbest bağlanınca güçlü ama kötü noktayı seçer
        return 0, ""
def kur():
    ag = Ag(); p._onbellek.clear(); p.D.mod, p.D.onay = "istemci", None; p.DOLASMA = p.DolasmaYoneticisi(); p.log = lambda *a: None
    p.nmcli = ag.nmcli; p.aktif_baglanti = lambda: ag.profil; p.ag_gecidi = lambda: "10.0.0.1"
    p.gecit_cevap_veriyor_mu = lambda _: ag.bssid in ag.akan
    p.link_bilgisi = lambda: {"bssid": ag.bssid, "ssid": "okul", "freq": 2462, "signal": -55}
    return ag, p.AkisBekcisi()
def yuru(b, t, n):
    son = []
    for _ in range(n): t += 2.5; son.append(b.tek_adim(t))
    return t, son
hata = 0
def bak(ad, kosul):
    global hata; hata += not kosul; print(("TAMAM  " if kosul else "HATA   ") + ad)

ag, b = kur(); t, s = yuru(b, 0, 20); bak("sağlam ağda hiç karışmaz", set(s) == {"akiyor"} and not ag.cagri)
ag.bssid = KOTU; t, s = yuru(b, t, 3); bak("ölü noktadan 3 yoklamada iyi noktaya döner", s[-1] == "kurtarildi" and ag.bssid == IYI)
bak("profil sonra kilitli kalmaz", ag.kilit == ""); bak("ölü nokta bir süre seçilmez", p.DOLASMA._bssid_engelli_mi(KOTU, t))
t, s = yuru(b, t, 5); bak("sonra yeniden akar", set(s) == {"akiyor"})
ag, b = kur(); t, _ = yuru(b, 0, 3); ag.akan.clear(); t, s = yuru(b, t, 2); ag.akan.add(IYI); t, s2 = yuru(b, t, 2); bak("iki kayıpta (kısa takılma) bağlantıyı koparmaz", not ag.cagri and s2 == ["akiyor"] * 2)
ag, b = kur(); ag.akan.clear(); t, s = yuru(b, 0, 20); bak("yoklamaya hiç cevap vermeyen ağa dokunmaz", set(s) == {"bilinmiyor"} and not ag.cagri)
ag, b = kur(); t, _ = yuru(b, 0, 3); ag.akan.clear(); t, s = yuru(b, t, 120); n = s.count("kurtarildi"); bak("ağ tümden ölünce aralığı açarak dener (300 sn'de %d)" % n, 3 <= n <= 6)
ag, b = kur(); t, _ = yuru(b, 0, 3); ag.bssid = KOTU; p.D.mod = "kurulum"; t, s = yuru(b, t, 10); bak("kurulum ağı açıkken karışmaz", set(s) == {"pasif"} and not ag.cagri)
ag, b = kur(); t, _ = yuru(b, 0, 3); ag.bssid = KOTU; p.D.kilit.acquire(); t, s = yuru(b, t, 10); p.D.kilit.release(); bak("başka ağ işi sürerken bekler", set(s) == {"pasif"} and not ag.cagri)
sys.exit(1 if hata else 0)
