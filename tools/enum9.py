import ctypes, struct
from ctypes import byref, create_string_buffer, POINTER
from ctypes import wintypes as wt
cm = ctypes.WinDLL('cfgmgr32.dll')
g = create_string_buffer(struct.pack('<IHH8s',0x4d1e55b2,0xf16f,0x11cf,b'\x88\xcb\x00\x11\x11\x00\x00\x30'))
cm.CM_Get_Device_Interface_List_SizeW.argtypes=[POINTER(wt.ULONG),POINTER(ctypes.c_char),wt.LPCWSTR,wt.ULONG]
cm.CM_Get_Device_Interface_ListW.argtypes=[POINTER(ctypes.c_char),wt.LPCWSTR,wt.LPWSTR,wt.ULONG,wt.ULONG]
size=wt.ULONG()
r=cm.CM_Get_Device_Interface_List_SizeW(byref(size),g,None,0)
print('size res',hex(r & 0xFFFFFFFF),'size',size.value)
if r==0 and size.value>1:
    buf=create_string_buffer(size.value*2)
    r=cm.CM_Get_Device_Interface_ListW(g,None,buf,size.value,0)
    print('list res',hex(r & 0xFFFFFFFF))
    s=buf.value.decode('utf-16-le') if buf.value else ''
    paths=[p for p in s.split('\x00') if p]
    print('count',len(paths))
    for p in paths:
        if '046D' in p.upper(): print(p)
