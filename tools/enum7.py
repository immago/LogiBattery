import ctypes, struct
from ctypes import Structure, byref, c_void_p, POINTER
from ctypes import wintypes as wt
setupapi = ctypes.WinDLL('setupapi.dll', use_last_error=True)
class GUID(Structure):
    _fields_=[('d1',wt.DWORD),('d2',wt.WORD),('d3',wt.WORD),('d4',wt.BYTE*8)]
class SPIDD(Structure):
    _fields_=[('cbSize',wt.DWORD),('DevInst',ctypes.c_byte*16),('Reserved',wt.DWORD)]
setupapi.SetupDiGetClassDevsW.argtypes=[POINTER(GUID),wt.LPCWSTR,wt.HANDLE,wt.DWORD]
setupapi.SetupDiGetClassDevsW.restype=wt.HANDLE
setupapi.SetupDiEnumDeviceInfo.argtypes=[wt.HANDLE,wt.DWORD,POINTER(SPIDD)]
g=GUID(0x4d1e55b2,0xf16f,0x11cf,(0x88,0xcb,0x00,0x11,0x11,0x00,0x00,0x30))
h=setupapi.SetupDiGetClassDevsW(byref(g),None,None,2)
print('handle',h)
i=0; n=0
while True:
    d=SPIDD(); d.cbSize=ctypes.sizeof(SPIDD)
    if not setupapi.SetupDiEnumDeviceInfo(h,i,byref(d)):
        print('stop',i,ctypes.get_last_error()); break
    n+=1; i+=1
print('devices:',n)
