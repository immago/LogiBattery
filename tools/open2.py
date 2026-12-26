import ctypes
from ctypes import wintypes as wt
k = ctypes.WinDLL('kernel32', use_last_error=True)
k.CreateFileW.argtypes=[wt.LPCWSTR, wt.DWORD, wt.DWORD, ctypes.c_void_p, wt.DWORD, wt.DWORD, wt.HANDLE]
k.CreateFileW.restype=wt.HANDLE
p = '\\\\?\\HID#VID_046D&PID_C539&MI_00#c&1e6770fc&0&0000#{4d1e55b2-f16f-11cf-88cb-001111000030}\\KBD'
for acc,name in [(0x80000000,'READ'),(0xC0000000,'R+W')]:
    h=k.CreateFileW(p, acc, 3, None, 3, 0x80, None)
    bad = h in (None, wt.HANDLE(-1).value)
    print(name, 'FAIL' if bad else 'OK', ctypes.get_last_error() if bad else '')
# also try without share flags and with FILE_FLAG_OVERLAPPED off
h=k.CreateFileW(p, 0x80000000, 0, None, 3, 0, None)
print('noshare', 'FAIL' if h in (None, wt.HANDLE(-1).value) else 'OK', ctypes.get_last_error())
