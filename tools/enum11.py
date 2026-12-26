import ctypes, struct
from ctypes import byref, create_unicode_buffer, create_string_buffer, POINTER
from ctypes import wintypes as wt
cm = ctypes.WinDLL('cfgmgr32.dll')
g = create_string_buffer(struct.pack('<IHH8s',0x4d1e55b2,0xf16f,0x11cf,b'\x88\xcb\x00\x11\x11\x00\x00\x30'))
cm.CM_Get_Device_Interface_ListW.argtypes=[POINTER(ctypes.c_char),wt.LPCWSTR,wt.LPWSTR,wt.ULONG,wt.ULONG]
buf=create_unicode_buffer(4096)
r=cm.CM_Get_Device_Interface_ListW(g,None,buf,4096,0)
raw=buf.value
print('res',hex(r & 0xFFFFFFFF),'len',len(raw))
parts=raw.split('\x00')
print('parts',len(parts))
for p in parts:
    if p: print(repr(p))
