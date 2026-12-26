import ctypes
from ctypes import wintypes as wt
k = ctypes.WinDLL('kernel32', use_last_error=True)
k.CreateFileW.argtypes=[wt.LPCWSTR, wt.DWORD, wt.DWORD, ctypes.c_void_p, wt.DWORD, wt.DWORD, wt.HANDLE]
k.CreateFileW.restype=wt.HANDLE
G='{4d1e55b2-f16f-11cf-88cb-001111000030}'
cands=[
 r'\\?\HID#VID_046D&PID_C539&MI_00#c&1e6770fc&0&0000'+G+r'\KBD',
 r'\\?\HID#VID_046D&PID_C539&MI_02&COL02#C&2A7B2279&0&0001'+G,
 r'\\?\HID#VID_046D&PID_C539&MI_02&COL02#C&2A7B2279&0&0001',
 r'\\?\HID#VID_046D&PID_C539&MI_01&COL01#C&6A3E4B7&0&0001'+G,
 r'\\?\HID#VID_046D&PID_C539&MI_01&COL02#C&6A3E4B7&0&0001'+G,
]
for p in cands:
    h=k.CreateFileW(p, 0xC0000000, 3, None, 3, 0x80, None)
    err=ctypes.get_last_error()
    print(('OK ' if h not in (None,-1) and h!=wt.HANDLE(-1).value else f'FAIL {err}'), p)
