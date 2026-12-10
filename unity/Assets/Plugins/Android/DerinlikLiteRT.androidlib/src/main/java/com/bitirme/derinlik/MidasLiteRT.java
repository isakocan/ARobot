package com.bitirme.derinlik;

import android.content.Context;
import android.content.res.AssetFileDescriptor;
import android.util.Log;

import java.io.ByteArrayOutputStream;
import java.io.FileInputStream;
import java.io.InputStream;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.FloatBuffer;
import java.nio.channels.FileChannel;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;

import org.tensorflow.lite.Interpreter;
import org.tensorflow.lite.gpu.GpuDelegate;
import org.tensorflow.lite.gpu.GpuDelegateFactory;
import org.tensorflow.lite.nnapi.NnApiDelegate;

/**
 * MiDaS-V2 small 256 (isl-org/MiDaS v2_1 model_opt.tflite) telefonda LiteRT ile.
 * tools/telefon_olcum/SONUC.md: S21+ GPU 24,4 ms (benchmark_model). Aynı yol: LiteRT + GPU vekili, FP16 hassasiyet.
 *
 * Unity ana iş parçacığını hiç bekletmez: gonder() kareyi kopyalayıp hemen döner, çıkarım tek bir arka plan
 * iş parçacığında çalışır (GPU vekili oluşturulduğu iş parçacığında kullanılmalı). Önceki kare bitmediyse
 * gonder() false döner ve o kare atlanır. Sonuç hazırMi() / sonucAl() ile alınır.
 * Giriş: 256x256 RGB bayt (satır üstten alta). ImageNet ortalama/sapma ile normalize edilir: PC'de Mac kaydındaki
 * MiDaS çıktısıyla korelasyon 0,9994 (yalnız /255 ile 0,982). Çıkış: 256x256 ters göreli derinlik.
 * Model dosya yolu ya da "asset:ad" (StreamingAssets, APK içinde sıkıştırılmamış, bellek eşlemeli açılır).
 */
public final class MidasLiteRT {
    private static final String ETIKET = "MidasLiteRT";
    private static final int M = 256;

    private final ExecutorService is = Executors.newSingleThreadExecutor();
    private final byte[] bekleyen = new byte[M * M * 3];
    private final float[] cikti = new float[M * M];
    private Interpreter yorumlayici;
    private GpuDelegate gpu;
    private NnApiDelegate nnapi;
    // Unity'nin belleğini doğrudan kullanan tamponlar (kopyasız): Unity girişe normalize edilmiş float yazar,
    // model sonucu doğrudan Unity'nin okuduğu belleğe yazar. Unity tarafında her karede çöp oluşmaz.
    private ByteBuffer ortakGiris;
    private ByteBuffer ortakCikis;
    private ByteBuffer giris;
    private ByteBuffer cikisTampon;
    private volatile boolean hazirlandi;
    private volatile boolean mesgul;
    private volatile boolean sonucVar;
    private volatile String arkaUc = "yükleniyor";
    private volatile String hata = "";
    private volatile float sonSureMs;

    /**
     * tercih: "gpu" (GPU vekili OpenCL, sürekli hız tercihi), "gpu-tek" (tek cevap hızı tercihi, benchmark_model
     * varsayılanı), "gpu-gl" (GPU vekili OpenGL), "cpu" (XNNPACK, esCpu iş parçacığı), "nnapi" (Android sinir ağı
     * arayüzü, telefonun NPU'su varsa onu kullanır). GPU/NNAPI açılmazsa CPU'ya düşer.
     */
    public MidasLiteRT(final Context baglam, final String modelYolu, final String tercih, final int esCpu) {
        is.execute(new Runnable() {
            @Override
            public void run() {
                yukle(baglam, modelYolu, tercih, esCpu);
            }
        });
    }

    private static ByteBuffer modelOku(Context baglam, String yol) throws Exception {
        if (!yol.startsWith("asset:")) {
            try (FileInputStream f = new FileInputStream(yol); FileChannel c = f.getChannel()) {
                return c.map(FileChannel.MapMode.READ_ONLY, 0, c.size());
            }
        }
        String ad = yol.substring(6);
        try {
            AssetFileDescriptor fd = baglam.getAssets().openFd(ad);
            try (FileInputStream f = fd.createInputStream(); FileChannel c = f.getChannel()) {
                return c.map(FileChannel.MapMode.READ_ONLY, fd.getStartOffset(), fd.getDeclaredLength());
            }
        } catch (java.io.FileNotFoundException sikistirilmis) {
            // APK içinde sıkıştırılmışsa bellek eşlenemez: belleğe oku
            try (InputStream g = baglam.getAssets().open(ad)) {
                ByteArrayOutputStream b = new ByteArrayOutputStream(70 << 20);
                byte[] t = new byte[1 << 20];
                int n;
                while ((n = g.read(t)) > 0) b.write(t, 0, n);
                byte[] d = b.toByteArray();
                ByteBuffer bb = ByteBuffer.allocateDirect(d.length).order(ByteOrder.nativeOrder());
                bb.put(d).rewind();
                return bb;
            }
        }
    }

    private void yukle(Context baglam, String modelYolu, String tercih, int esCpu) {
        ByteBuffer model;
        try {
            model = modelOku(baglam, modelYolu);
        } catch (Exception e) {
            hata = "model okunamadı: " + e;
            arkaUc = "yok";
            Log.e(ETIKET, hata);
            return;
        }
        try {
            if ("cpu".equals(tercih)) {
                yorumlayici = new Interpreter(model, new Interpreter.Options().setNumThreads(esCpu).setUseXNNPACK(true));
                arkaUc = "CPU x" + esCpu;
            } else if ("nnapi".equals(tercih)) {
                NnApiDelegate.Options no = new NnApiDelegate.Options()
                        .setAllowFp16(true)
                        .setExecutionPreference(NnApiDelegate.Options.EXECUTION_PREFERENCE_SUSTAINED_SPEED)
                        .setUseNnapiCpu(false);
                nnapi = new NnApiDelegate(no);
                yorumlayici = new Interpreter(model, new Interpreter.Options().addDelegate(nnapi).setNumThreads(2));
                arkaUc = "NNAPI";
            } else {
                GpuDelegateFactory.Options o = new GpuDelegateFactory.Options()
                        .setPrecisionLossAllowed(true)
                        .setInferencePreference("gpu-tek".equals(tercih)
                                ? GpuDelegateFactory.Options.INFERENCE_PREFERENCE_FAST_SINGLE_ANSWER
                                : GpuDelegateFactory.Options.INFERENCE_PREFERENCE_SUSTAINED_SPEED);
                if ("gpu-gl".equals(tercih)) o.setForceBackend(GpuDelegateFactory.Options.GpuBackend.OPENGL);
                gpu = new GpuDelegate(o);
                yorumlayici = new Interpreter(model, new Interpreter.Options().addDelegate(gpu));
                arkaUc = "gpu-gl".equals(tercih) ? "GPU GL" : "gpu-tek".equals(tercih) ? "GPU tek" : "GPU";
            }
        } catch (Throwable e) {
            Log.w(ETIKET, tercih + " açılmadı, CPU: " + e);
            hata = tercih + " açılmadı: " + e;
            if (gpu != null) { gpu.close(); gpu = null; }
            if (nnapi != null) { nnapi.close(); nnapi = null; }
            try {
                yorumlayici = new Interpreter(model, new Interpreter.Options().setNumThreads(4).setUseXNNPACK(true));
                arkaUc = "CPU x4 (yedek)";
            } catch (Throwable e2) {
                hata = "yorumlayıcı açılmadı: " + e2;
                arkaUc = "yok";
                Log.e(ETIKET, hata);
                return;
            }
        }
        giris = ByteBuffer.allocateDirect(M * M * 3 * 4).order(ByteOrder.nativeOrder());
        cikisTampon = ByteBuffer.allocateDirect(M * M * 4).order(ByteOrder.nativeOrder());
        hazirlandi = true;
        Log.i(ETIKET, "hazır, arka uç " + arkaUc);
    }

    /** Unity'nin ortak tamponları: giriş 256x256x3 float (normalize edilmiş, satır üstten alta), çıkış 256x256 float. */
    public void tamponlar(ByteBuffer g, ByteBuffer c) {
        ortakGiris = g.order(ByteOrder.nativeOrder());
        ortakCikis = c.order(ByteOrder.nativeOrder());
    }

    /** Ortak giriş tamponundaki kareyi arka planda çalıştırır, sonuç ortak çıkışa yazılır. Meşgulse false. */
    public boolean gonderOrtak() {
        if (!hazirlandi || mesgul || ortakGiris == null || ortakCikis == null) return false;
        mesgul = true;
        is.execute(new Runnable() {
            @Override
            public void run() {
                try {
                    long t0 = System.nanoTime();
                    ortakGiris.rewind();
                    ortakCikis.rewind();
                    yorumlayici.run(ortakGiris, ortakCikis);
                    sonSureMs = (System.nanoTime() - t0) / 1e6f;
                    sonucVar = true;
                } catch (Throwable e) {
                    hata = "çıkarım hatası: " + e;
                    Log.e(ETIKET, hata);
                } finally {
                    mesgul = false;
                }
            }
        });
        return true;
    }

    /** Kareyi kopyalar ve arka planda çalıştırır. Model hazır değilse ya da önceki kare sürüyorsa false. */
    public boolean gonder(byte[] rgb256) {
        if (!hazirlandi || mesgul || rgb256 == null || rgb256.length != bekleyen.length) return false;
        System.arraycopy(rgb256, 0, bekleyen, 0, bekleyen.length);
        mesgul = true;
        is.execute(new Runnable() {
            @Override
            public void run() {
                calistir();
            }
        });
        return true;
    }

    private void calistir() {
        try {
            long t0 = System.nanoTime();
            giris.rewind();
            FloatBuffer fb = giris.asFloatBuffer();
            for (int i = 0; i < bekleyen.length; i += 3) {
                fb.put(((bekleyen[i] & 0xFF) / 255f - 0.485f) / 0.229f);
                fb.put(((bekleyen[i + 1] & 0xFF) / 255f - 0.456f) / 0.224f);
                fb.put(((bekleyen[i + 2] & 0xFF) / 255f - 0.406f) / 0.225f);
            }
            cikisTampon.rewind();
            yorumlayici.run(giris, cikisTampon);
            cikisTampon.rewind();
            synchronized (cikti) {
                cikisTampon.asFloatBuffer().get(cikti);
            }
            sonSureMs = (System.nanoTime() - t0) / 1e6f;
            sonucVar = true;
        } catch (Throwable e) {
            hata = "çıkarım hatası: " + e;
            Log.e(ETIKET, hata);
        } finally {
            mesgul = false;
        }
    }

    public boolean hazirMi() {
        return sonucVar;
    }

    /** Ortak çıkış tamponu okundu: bayrağı indir. */
    public void alindi() {
        sonucVar = false;
    }

    /** Son sonucu verir (256x256, satır üstten alta) ve "sonuç var" bayrağını indirir. */
    public float[] sonucAl() {
        synchronized (cikti) {
            sonucVar = false;
            return cikti.clone();
        }
    }

    public boolean modelHazir() {
        return hazirlandi;
    }

    public boolean mesgulMu() {
        return mesgul;
    }

    public float sonSureMs() {
        return sonSureMs;
    }

    public String arkaUc() {
        return arkaUc;
    }

    public String hata() {
        return hata;
    }

    public void kapat() {
        is.execute(new Runnable() {
            @Override
            public void run() {
                if (yorumlayici != null) yorumlayici.close();
                if (gpu != null) gpu.close();
                if (nnapi != null) nnapi.close();
                nnapi = null;
                yorumlayici = null;
                gpu = null;
                hazirlandi = false;
            }
        });
        is.shutdown();
    }
}
