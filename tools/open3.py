import ctypes, struct
from ctypes import byref, create_unicode_buffer, create_string_buffer, POINTER
from ctypes import wintypes as wt
cm = ctypes.WinDLL('cfgmgr32.dll')
k = ctypes.WinDLL('kernel32', use_last_error=True)
k.CreateFileW.argtypes=[wt.LPCWSTR, wt.DWORD, wt.DWORD, ctypes.c_void_p, wt.DWORD, wt.DWORD, wt.HANDLE]
k.CreateFileW.restype=wt.HANDLE
cm.CM_Get_Device_Interface_ListW.argtypes=[POINTER(ctypes.c_char),wt.LPCWSTR,wt.LPWSTR,wt.ULONG,wt.ULONG]
g=struct.pack('<IHH8s',0xa5dcbf10,0x6530,0x11cf,b'\x88\x4d\x00\xa0\xc9\x0f\x57\xe7')
buf=create_unicode_buffer(65536)
r=cm.CM_Get_Device_Interface_ListW(g,None,buf,65536,0)
paths=[p for p in buf.value.split('\x00') if p]
print('usb interfaces:',len(paths))
ok=fail=0
errs={}
for p in paths[:40]:
    h=k.CreateFileW(p, 0xC0000000, 3, None, 3, 0x40000000, None)
    if h not in (None, wt.HANDLE(-1).value): ok+=1; k.CloseHandle(h)
    else:
        e=ctypes.get_last_error(); fail+=1; errs[e]=errs.get(e,0)+1
print('open ok:',ok,'fail:',fail,'errors:',errs)
