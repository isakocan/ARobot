"""Programı kullanıcının ekranına hiç çıkmayan ayrı bir Windows masaüstünde, düşük öncelikle çalıştırır ve bitmesini bekler.

  python tools/gorunmez.py Unity.exe -batchmode ...
Unity açılırken kısa bir pencere gösterip kullanıcıyı bölüyordu (27 Ara 2026). Bu betik kapanırsa başlattığı program da kapanır.
"""
import ctypes, subprocess, sys
from ctypes import wintypes as w

k, u = ctypes.WinDLL("kernel32", use_last_error=True), ctypes.WinDLL("user32", use_last_error=True)
P = ctypes.c_void_p


class Baslangic(ctypes.Structure):
    _fields_ = [("cb", w.DWORD), ("a", w.LPWSTR), ("masaustu", w.LPWSTR), ("baslik", w.LPWSTR)] + [(f"d{i}", w.DWORD) for i in range(8)] + [("goster", w.WORD), ("e", w.WORD), ("f", P), ("g", P), ("h", P), ("i", P)]


class Surec(ctypes.Structure):
    _fields_ = [("surec", w.HANDLE), ("is_", w.HANDLE), ("pid", w.DWORD), ("tid", w.DWORD)]


class Sinir(ctypes.Structure):      # JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    _fields_ = [("a", ctypes.c_int64 * 2), ("bayrak", w.DWORD), ("b", ctypes.c_size_t * 2), ("c", w.DWORD), ("d", ctypes.c_size_t), ("e", w.DWORD * 2), ("f", ctypes.c_uint64 * 6), ("g", ctypes.c_size_t * 4)]


u.CreateDesktopW.restype = w.HANDLE; u.CreateDesktopW.argtypes = [w.LPCWSTR, P, P, w.DWORD, w.DWORD, P]
k.CreateJobObjectW.restype = w.HANDLE; k.CreateJobObjectW.argtypes = [P, w.LPCWSTR]
k.SetInformationJobObject.argtypes = [w.HANDLE, ctypes.c_int, P, w.DWORD]
k.AssignProcessToJobObject.argtypes = [w.HANDLE, w.HANDLE]
k.CreateProcessW.argtypes = [w.LPCWSTR, w.LPWSTR, P, P, w.BOOL, w.DWORD, P, w.LPCWSTR, P, P]
k.ResumeThread.argtypes = [w.HANDLE]; k.WaitForSingleObject.argtypes = [w.HANDLE, w.DWORD]; k.GetExitCodeProcess.argtypes = [w.HANDLE, P]

masa = u.CreateDesktopW("GorunmezDerleme", None, None, 0, 0x10000000, None)      # GENERIC_ALL
if not masa: sys.exit(f"masaustu acilamadi {ctypes.get_last_error()}")
gorev = k.CreateJobObjectW(None, None); s = Sinir(); s.bayrak = 0x2000      # KILL_ON_JOB_CLOSE
if not k.SetInformationJobObject(gorev, 9, ctypes.byref(s), ctypes.sizeof(s)): sys.exit(f"gorev kurulamadi {ctypes.get_last_error()}")
b = Baslangic(); b.cb = ctypes.sizeof(b); b.masaustu = "GorunmezDerleme"; p = Surec()
komut = ctypes.create_unicode_buffer(subprocess.list2cmdline(sys.argv[1:]))
# CREATE_SUSPENDED | BELOW_NORMAL_PRIORITY_CLASS | CREATE_NO_WINDOW
if not k.CreateProcessW(None, komut, None, None, False, 0x4 | 0x4000 | 0x08000000, None, None, ctypes.byref(b), ctypes.byref(p)): sys.exit(f"baslatilamadi {ctypes.get_last_error()}")
k.AssignProcessToJobObject(gorev, p.surec); k.ResumeThread(p.is_)
while k.WaitForSingleObject(p.surec, 500) == 0x102: pass
kod = w.DWORD(); k.GetExitCodeProcess(p.surec, ctypes.byref(kod)); sys.exit(kod.value & 0xFF)
