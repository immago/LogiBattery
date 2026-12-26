import ctypes, struct
from ctypes import Structure, byref, c_void_p, POINTER
from ctypes import wintypes as wt
setupapi = ctypes.WinDLL('setupapi.dll', use_last_error=True)
class SPIDD(Structure):
    _fields_=[('cbSize',wt.DWORD),('DevInst',ctypes.c_byte*16),('Reserved',wt.DWORD)]
class SPID(Structure):
    _fields_=[('cbSize',wt.DWORD),('guid',ctypes.c_byte*16),('Flags',wt.DWORD),('Reserved',SPIDD)]
g=struct.pack('<IHH8s',0x4d1e55b2,0xf16f,0x11cf,b'\x88\xcb\x00\x11\x11\x00\x00\x30')
setupapi.SetupDiGetClassDevsW.argtypes=[c_void_p,wt.LPCWSTR,wt.HANDLE,wt.DWORD]
setupapi.SetupDiGetClassDevsW.restype=wt.HANDLE
setupapi.SetupDiEnumDeviceInterfaces.argtypes=[wt.HANDLE,c_void_p,c_void_p,wt.DWORD,POINTER(SPID)]
h=setupapi.SetupDiGetClassDevsW(g,None,None,6)
d=SPID(); d.cbSize=ctypes.sizeof(SPID)
ctypes.set_last_error(0)
r=setupapi.SetupDiEnumDeviceInterfaces(h,None,g,0,byref(d))
print('r=',r,'err=',ctypes.get_last_error())
