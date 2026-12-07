# Telefon ölçümleri (S21+, 2026-12-07)

benchmark_model ile, telefon USB bağlı, şarjda. Değerler medyan.

| Model / işlem | Arka uç | Süre |
|---|---|---|
| MiDaS-V2 256² FP16 | GPU | 24,4 ms |
| MiDaS-V2 256² INT8 | GPU | 25,3 ms |
| DA-V2 Small 252² | GPU (CL ve GL) | açılmıyor (düğüm 820 hatası) |
| DA-V2 Small 518² (AI Hub) | GPU | açılmıyor, CPU'ya düşünce ~2,4 sn |
| DA-V2 Small 252² | CPU 4 çekirdek | 158 ms |

Örtme son işlemleri, TFLite GPU vekil ölçümü (`sonislem_tflite.py`). Aynı giriş-çıkışlı boş modelin süresi (CPU↔GPU kopyası) çıkarıldı:

| İşlem | Toplam | Kopya tabanı | Net |
|---|---|---|---|
| Fast Guided Filter (s=2, r=4) | 6,4 ms | 3,4 ms | ~3,0 ms |
| JBU 5×5 derinlik kapılı | 32,2 ms | 3,4 ms | ~29 ms |
| Örtme + EMA + histerezis | 12,0 ms | 7,4 ms | ~4,5 ms |
| JBU + örtme zinciri | 41,6 ms | 9,9 ms | ~32 ms |

TFLite her küçük işlemi ayrı GPU geçişi yapıyor (JBU ~125 geçiş). Unity'de bunlar tek shader geçişi olacağı için bu değerler üst sınırdır. Gerçeğe yakın değer için `shader_olcum.html` (WebGL2 shader) hazır, Mac'te çalıştı, telefonda henüz çalıştırılamadı (ekran kilitliydi).

Telefonda shader ölçümü:
```
python3 tools/telefon_olcum/sunucu.py
adb reverse tcp:8767 tcp:8767
adb shell am start -a android.intent.action.VIEW -d "http://localhost:8767/shader_olcum.html?ad=s21" com.android.chrome
```
Sonuç `cikti/sonuc_s21.json` dosyasına yazılır.
