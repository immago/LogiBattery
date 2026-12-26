import ctypes
from ctypes import Structure, byref, c_void_p, POINTER
from ctypes import wintypes as wt
setupapi = ctypes.WinDLL('setupapi.dll', use_last_error=True)
class GUID(Structure):
    _fields_=[('d1',wt.DWORD),('d2',wt.WORD),('d3',wt.WORD),('d4',wt.BYTE*8)]
class SPID(Structure):
    _fields_=[('cbSize',wt.DWORD),('guid',GUID),('Flags',wt.DWORD),('Reserved',c_void_p)]
class SPDD(Structure):
    _fields_=[('cbSize',wt.DWORD),('path',wt.WCHAR*512)]
G=GUID(0x4d1e55b2,0xf16f,0x11cf,(0x88,0xcb,0x00,0x11,0x11,0x00,0x00,0x30))
setupapi.SetupDiGetClassDevsW.argtypes=[POINTER(GUID),wt.LPCWSTR,wt.HANDLE,wt.DWORD]
setupapi.SetupDiGetClassDevsW.restype=wt.HANDLE
setupapi.SetupDiEnumDeviceInterfaces.argtypes=[wt.HANDLE,c_void_p,POINTER(GUID),wt.DWORD,POINTER(SPID)]
setupapi.SetupDiGetDeviceInterfaceDetailW.argtypes=[wt.HANDLE,POINTER(SPID),c_void_p,wt.DWORD,POINTER(wt.DWORD),c_void_p]
h=setupapi.SetupDiGetClassDevsW(byref(G),None,None,6)
print('handle',h)
i=0
while True:
    d=SPID(); d.cbSize=ctypes.sizeof(SPID)
    if not setupapi.SetupDiEnumDeviceInterfaces(h,None,byref(G),i,byref(d)): break
    need=wt.DWORD()
    setupapi.SetupDiGetDeviceInterfaceDetailW(h,byref(d),None,0,byref(need),None)
    buf=(ctypes.c_byte*need.value)()
    for cs in (8, ctypes.sizeof(SPDD)):
        det=ctypes.cast(buf,POINTER(SPDD)).contents
        det.cbSize=cs
        if setupapi.SetupDiGetDeviceInterfaceDetailW(h,byref(d),buf,need.value,byref(need),None):
            print(f'cbSize={cs}:', det.path)
            break
        else:
            print(f'cbSize={cs}: FAIL err={ctypes.get_last_error()}')
    i+=1
