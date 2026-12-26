import ctypes
from ctypes import byref, c_void_p, POINTER, create_string_buffer
from ctypes import wintypes as wt
import struct
cm = ctypes.WinDLL('cfgmgr32.dll')
g = create_string_buffer(struct.pack('<IHH8s',0x4d1e55b2,0xf16f,0x11cf,b'\x88\xcb\x00\x11\x11\x00\x00\x30'))
cm.CM_Get_Device_Interface_List_Size_A.argtypes=[POINTER(wt.ULONG),c_void_p,wt.LPCSTR,wt.ULONG]
cm.CM_Get_Device_Interface_List_A.argtypes=[c_void_p,wt.LPCSTR,ctypes.c_char_p,wt.ULONG,wt.ULONG]
size=wt.ULONG()
r=cm.CM_Get_Device_Interface_List_Size_A(byref(size),g,None,0x1)  # CM_LISTIF_FLAG_NO_DEVNODES? use 1
print('size res',r,'size',size.value)
buf=create_string_buffer(size.value if size.value>1 else 4096)
r=cm.CM_Get_Device_Interface_List_A(g,None,buf,size.value,1)
print('list res',r)
if r==0:
    paths=[]
    b=buf.raw
    i=0
    while i < len(b):
        end=b.find(b'\x00',i)
        if end==i: break
        paths.append(b[i:end].decode('mbcs'))
        i=end+1
    print('count',len(paths))
    for p in paths:
        if '046D' in p.upper(): print(p)
