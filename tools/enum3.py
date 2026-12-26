import ctypes
from ctypes import Structure, byref, c_void_p, POINTER
from ctypes import wintypes as wt
setupapi = ctypes.WinDLL('setupapi.dll', use_last_error=True)
class GUID(Structure):
    _fields_=[('d1',wt.DWORD),('d2',wt.WORD),('d3',wt.WORD),('d4',wt.BYTE*8)]
class SPID(Structure):
    _fields_=[('cbSize',wt.DWORD),('guid',GUID),('Flags',wt.DWORD),('Reserved',c_void_p)]
setupapi.SetupDiGetClassDevsW.argtypes=[POINTER(GUID),wt.LPCWSTR,wt.HANDLE,wt.DWORD]
setupapi.SetupDiGetClassDevsW.restype=wt.HANDLE
setupapi.SetupDiEnumDeviceInterfaces.argtypes=[wt.HANDLE,c_void_p,POINTER(GUID),wt.DWORD,POINTER(SPID)]
names={
 'HID':GUID(0x4d1e55b2,0xf16f,0x11cf,(0x88,0xcb,0x00,0x11,0x11,0x00,0x00,0x30)),
 'USBDEV':GUID(0xa5dcbf10,0x6530,0x11cf,(0x88,0x4d,0x00,0xa0,0xc9,0x0f,0x57,0xe7)),
 'MOUSE':GUID(0x378de44c,0x5678,0x11cf,(0x88,0xfe,0x00,0xa0,0xc9,0x0f,0x57,0xe7)),
}
for name,g in names.items():
    h=setupapi.SetupDiGetClassDevsW(byref(g),None,None,6)
    d=SPID(); d.cbSize=ctypes.sizeof(SPID)
    r=setupapi.SetupDiEnumDeviceInterfaces(h,None,byref(g),0,byref(d))
    print(name, 'handle=',h, 'enum=',r, 'err=',ctypes.get_last_error())
