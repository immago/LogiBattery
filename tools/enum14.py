import ctypes, struct
from ctypes import byref, create_unicode_buffer, create_string_buffer, POINTER, c_void_p
from ctypes import wintypes as wt
cm = ctypes.WinDLL('cfgmgr32.dll')
g = create_string_buffer(struct.pack('<IHH8s',0x4d1e55b2,0xf16f,0x11cf,b'\x88\xcb\x00\x11\x11\x00\x00\x30'))
cm.CM_Locate_DevNodeW.argtypes=[POINTER(wt.ULONG),wt.LPCWSTR,wt.ULONG]
cm.CM_Get_Device_Interface_ListW.argtypes=[POINTER(ctypes.c_char),wt.ULONG,wt.LPWSTR,wt.ULONG,wt.ULONG]
instances=[ln.strip() for ln in open(r'C:\Users\Theim\Develop\LogiBattery\tools\hid_instances.txt',encoding='utf-8') if ln.strip()]
for inst in instances:
    dn=wt.ULONG()
    r=cm.CM_Locate_DevNodeW(byref(dn),inst,0x1)  # CM_LOCATE_DEVNODE_NORMAL=1? actually 0
    if r!=0:
        r=cm.CM_Locate_DevNodeW(byref(dn),inst,0)
    if r!=0:
        print(inst,'locate fail',hex(r & 0xFFFFFFFF)); continue
    buf=create_unicode_buffer(1024)
    rr=cm.CM_Get_Device_Interface_ListW(g,dn,buf,1024,0)
    if rr==0 and buf.value:
        for p in buf.value.split('\x00'):
            if p: print(inst,'->',p)
    else:
        print(inst,'no interface',hex(rr & 0xFFFFFFFF))
