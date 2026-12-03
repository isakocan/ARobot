"""Canlı paneldeki işleme hattının (tools/canli_panel/sunucu.py) fonksiyonlarını ağ/iş parçacığı başlatmadan yükler.

sunucu.py modül yüklenirken robota bağlanan CanliMotor'u kurduğu için doğrudan import edilemez.
Burada dosyanın sürüş/sunucu öncesindeki kısmı (geometri, zemin, harita, kuşbakışı, gövde maskesi) çalıştırılır.
"""
import os
import sys

BURASI = os.path.dirname(os.path.abspath(__file__))
KOK = os.path.abspath(os.path.join(BURASI, "..", ".."))
SUNUCU = os.path.join(KOK, "tools", "canli_panel", "sunucu.py")
sys.path.insert(0, os.path.join(KOK, "robot", "jetson", "surus_koprusu"))

with open(SUNUCU, encoding="utf-8") as f:
    _kaynak = f.read()
_kaynak = _kaynak[:_kaynak.index("class UdpSurucu")]

h = {"__file__": SUNUCU, "__name__": "hat"}
exec(compile(_kaynak, SUNUCU, "exec"), h)
# Öğrenilen gövde maskesi canlı panelin dosyasına yazılmasın
h["EGO_MASK_DOSYA"] = os.path.join(BURASI, "cikti", "ego_mask.npy")


class _Ad:
    def __init__(self, d):
        self.__dict__.update(d)


hat = _Ad(h)
