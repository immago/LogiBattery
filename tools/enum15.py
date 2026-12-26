import ctypes, struct
from ctypes import byref, create_unicode_buffer, create_string_buffer, POINTER
from ctypes import wintypes as wt
cm = ctypes.WinDLL('cfgmgr32.dll')
g = create_string_buffer(struct.pack('<IHH8s',0x4d1e55b2,0xf16f,0x11cf,b'\x88\xcb\x00\x11\x11\x00\x00\x30'))
cm.CM_Get_Device_Interface_ListW.argtypes=[POINTER(ctypes.c_char),wt.LPCWSTR,wt.LPWSTR,wt.ULONG,wt.ULONG]
for flags in (0,1,2,4,8,0x10):
    buf=create_unicode_buffer(8192)
    rr=cm.CM_Get_Device_Interface_ListW(g,None,buf,8192,flags)
    paths=[p for p in buf.value.split('\x00') if p] if rr==0 else []
    print('flags',flags,'res',hex(rr & 0xFFFFFFFF),'paths',len(paths))
    if rr==0:
        for p in paths:
            if '046D' in p.upper(): print('   ',p)
