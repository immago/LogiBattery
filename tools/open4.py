import ctypes
from ctypes import wintypes as wt
k = ctypes.WinDLL('kernel32', use_last_error=True)
k.CreateFileW.argtypes=[wt.LPCWSTR, wt.DWORD, wt.DWORD, ctypes.c_void_p, wt.DWORD, wt.DWORD, wt.HANDLE]
k.CreateFileW.restype=wt.HANDLE
INVALID = wt.HANDLE(-1).value
for p,acc in [(r'C:\Windows\win.ini',0x80000000), (r'\\?\C:\Windows\win.ini',0x80000000), (r'\\?\HID#VID_046D&PID_C539&MI_00#c&1e6770fc&0&0000',0x80000000)]:
    h=k.CreateFileW(p, acc, 3, None, 3, 0, None)
    bad = h in (None, INVALID)
    print(('FAIL '+str(ctypes.get_last_error())) if bad else 'OK', repr(p))
