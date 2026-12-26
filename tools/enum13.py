import ctypes, struct
from ctypes import byref, create_unicode_buffer, create_string_buffer, POINTER, c_void_p
from ctypes import wintypes as wt
cm = ctypes.WinDLL('cfgmgr32.dll')
g = create_string_buffer(struct.pack('<IHH8s',0x4d1e55b2,0xf16f,0x11cf,b'\x88\xcb\x00\x11\x11\x00\x00\x30'))
dn=wt.ULONG()
cm.CM_Locate_DevNodeW.argtypes=[POINTER(wt.ULONG),wt.LPCWSTR,wt.ULONG]
cm.CM_Get_Device_IDW.argtypes=[wt.ULONG,wt.LPWSTR,wt.ULONG,wt.ULONG]
cm.CM_Get_Device_Interface_ListW.argtypes=[POINTER(ctypes.c_char),wt.ULONG,wt.LPWSTR,wt.ULONG,wt.ULONG]
has_next = hasattr(cm,'CM_Get_Next_DevNodeW')
print('has_next',has_next)
if has_next:
    cm.CM_Get_Next_DevNodeW.argtypes=[wt.ULONG,POINTER(wt.ULONG),wt.ULONG]
r=cm.CM_Locate_DevNodeW(byref(dn),None,0)
print('locate',hex(r & 0xFFFFFFFF))
nodes=[]
cur=dn
while cur and r==0:
    idbuf=create_unicode_buffer(256)
    cm.CM_Get_Device_IDW(cur,idbuf,256,0)
    nodes.append((cur,idbuf.value))
    if has_next:
        nxt=wt.ULONG()
        r=cm.CM_Get_Next_DevNodeW(cur,byref(nxt),0)
        cur=nxt.value if r==0 else 0
    else:
        break
print('nodes',len(nodes))
for dn,idv in nodes:
    if '046D' in idv.upper():
        buf=create_unicode_buffer(1024)
        rr=cm.CM_Get_Device_Interface_ListW(g,dn,buf,1024,0)
        if rr==0 and buf.value:
            for p in buf.value.split('\x00'):
                if p: print(idv,'->',p)
