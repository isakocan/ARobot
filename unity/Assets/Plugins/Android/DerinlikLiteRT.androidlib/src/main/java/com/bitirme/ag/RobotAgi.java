package com.bitirme.ag;

import android.content.Context;
import android.content.Intent;
import android.net.ConnectivityManager;
import android.net.LinkProperties;
import android.net.Network;
import android.net.NetworkCapabilities;
import android.net.NetworkRequest;
import android.net.wifi.WifiNetworkSpecifier;
import android.os.Build;
import android.os.PatternMatcher;
import android.util.Log;

import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InterfaceAddress;
import java.net.NetworkInterface;
import java.util.Collections;
import java.util.HashSet;
import java.util.Set;

/**
 * Robota giden yol. Robotun kendi ağında internet yoktur, Android o ağdayken paketleri mobil veriye yollar ve robot
 * bulunamaz: uygulama Wi-Fi ağına bağlanır (bindProcessToNetwork). Telefon internetini paylaşıyorsa robot telefonun
 * kendi ağındadır, o zaman bağ çözülür.
 */
public final class RobotAgi {
    private static final String ETIKET = "RobotAgi";
    private static ConnectivityManager cm;
    private static ConnectivityManager.NetworkCallback istek;
    private static Network wifi, robot;
    private static boolean paylasim;
    private static volatile String durum = "";

    private RobotAgi() { }

    public static synchronized void basla(Context c) {
        if (cm != null) return;
        cm = (ConnectivityManager) c.getApplicationContext().getSystemService(Context.CONNECTIVITY_SERVICE);
        NetworkRequest r = new NetworkRequest.Builder().addTransportType(NetworkCapabilities.TRANSPORT_WIFI)
                .removeCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET).build();
        cm.registerNetworkCallback(r, new ConnectivityManager.NetworkCallback() {
            @Override public void onAvailable(Network n) { synchronized (RobotAgi.class) { wifi = n; sec(); } }
            @Override public void onLost(Network n) { synchronized (RobotAgi.class) { if (n.equals(wifi)) wifi = null; sec(); } }
        });
    }

    private static void sec() {
        Network hedef = paylasim ? null : robot != null ? robot : wifi;
        boolean oldu = cm.bindProcessToNetwork(hedef);
        Log.i(ETIKET, "yol: " + (paylasim ? "paylasim" : robot != null ? "robotun agi" : wifi != null ? "wifi" : "serbest") + " " + oldu);
    }

    /** Robot telefonun internet paylaşımında aranıyor ya da bulundu. */
    public static synchronized void paylasim(boolean acik) { if (cm != null && paylasim != acik) { paylasim = acik; sec(); } }

    /** Telefonu robotun kendi ağına sokar. Android bir kez onay sorar. ad boşsa Robot- ile başlayan ağlar aranır. */
    public static synchronized void katil(String ad, String sifre) {
        birak();
        if (Build.VERSION.SDK_INT < 29) { durum = "elle"; return; }
        try {
            WifiNetworkSpecifier.Builder b = new WifiNetworkSpecifier.Builder().setWpa2Passphrase(sifre);
            if (ad == null || ad.isEmpty()) b.setSsidPattern(new PatternMatcher("Robot-", PatternMatcher.PATTERN_PREFIX)); else b.setSsid(ad);
            NetworkRequest r = new NetworkRequest.Builder().addTransportType(NetworkCapabilities.TRANSPORT_WIFI)
                    .removeCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET).setNetworkSpecifier(b.build()).build();
            durum = "bekliyor";
            istek = new ConnectivityManager.NetworkCallback() {
                @Override public void onAvailable(Network n) { synchronized (RobotAgi.class) { if (istek != this) return; robot = n; paylasim = false; sec(); durum = "bagli"; } }
                @Override public void onUnavailable() { synchronized (RobotAgi.class) { if (istek != this) return; istek = null; durum = "olmadi"; } }
                @Override public void onLost(Network n) { synchronized (RobotAgi.class) { if (istek != this || !n.equals(robot)) return; robot = null; sec(); durum = "koptu"; } }
            };
            cm.requestNetwork(r, istek, 60000);
        } catch (Exception e) {
            Log.w(ETIKET, "katilamadi: " + e);
            istek = null; durum = "olmadi";
        }
    }

    /** Robotun ağından çıkar, telefon kendi Wi-Fi'ına döner. */
    public static synchronized void birak() {
        if (istek != null) try { cm.unregisterNetworkCallback(istek); } catch (Exception e) { Log.w(ETIKET, "birak: " + e); }
        istek = null; robot = null; durum = "";
        if (cm != null) sec();
    }

    /** "", bekliyor, bagli, olmadi, koptu, elle */
    public static String durum() { return durum; }

    /** Yerel ağlar, satır satır: ip|1 paylaşım ağıysa. Mobil veri ve VPN yazılmaz. */
    @SuppressWarnings("deprecation")
    public static String yerelAglar() {
        StringBuilder s = new StringBuilder();
        try {
            Set<String> dis = new HashSet<>(), wifiler = new HashSet<>();
            for (Network n : cm.getAllNetworks()) {
                NetworkCapabilities k = cm.getNetworkCapabilities(n); LinkProperties l = cm.getLinkProperties(n);
                if (k == null || l == null || l.getInterfaceName() == null) continue;
                if (k.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) && !k.hasTransport(NetworkCapabilities.TRANSPORT_VPN)) wifiler.add(l.getInterfaceName());
                else dis.add(l.getInterfaceName());
            }
            for (NetworkInterface a : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                String ad = a.getName();
                if (a.isLoopback() || !a.isUp() || dis.contains(ad) || ad.contains("rmnet") || ad.startsWith("ccmni") || ad.startsWith("pdp") || ad.startsWith("tun") || ad.startsWith("dummy")) continue;
                for (InterfaceAddress ia : a.getInterfaceAddresses()) {
                    InetAddress ip = ia.getAddress();
                    if (ip instanceof Inet4Address && ip.isSiteLocalAddress()) s.append(ip.getHostAddress()).append('|').append(wifiler.contains(ad) ? 0 : 1).append('\n');
                }
            }
        } catch (Exception e) { Log.w(ETIKET, "aglar: " + e); }
        return s.toString();
    }

    /** İnternet paylaşımı ayarını açar, olmazsa bağlantı ayarlarını. */
    public static void paylasimAyari(Context c) {
        for (String ad : new String[] { "com.android.settings.WIFI_TETHER_SETTINGS", "android.settings.TETHER_SETTINGS", "android.settings.WIRELESS_SETTINGS" }) {
            try { c.startActivity(new Intent(ad).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)); return; }
            catch (Exception e) { Log.w(ETIKET, ad + ": " + e); }
        }
    }
}
