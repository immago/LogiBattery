import ctypes
from ctypes import Structure, byref, c_void_p, POINTER
from ctypes import wintypes as wt
setupapi = ctypes.WinDLL('setupapi.dll', use_last_error=True)
class SPIDD(Structure):
    _fields_=[('cbSize',wt.DWORD),('DevInst',ctypes.c_byte*16),('Reserved',wt.DWORD)]
class SPID(Structure):
    _fields_=[('cbSize',wt.DWORD),('guid',ctypes.c_byte*16),('Flags',wt.DWORD),('Reserved',SPIDD)]
class SPDD(Structure):
    _fields_=[('cbSize',wt.DWORD),('path',wt.WCHAR*512)]
G=ctypes.create_string_buffer(bytes.fromhex('b2551e4d6ff111cf88cb001111000030'))
# GUID bytes little-endian: 4d1e55b2 f16f 11cf 88cb 001111000030
import struct
g=struct.pack('<IHH8s',0x4d1e55b2,0xf16f,0x11cf,b'\x88\xcb\x00\x11\x11\x00\x00\x30')
setupapi.SetupDiGetClassDevsW.argtypes=[c_void_p,wt.LPCWSTR,wt.HANDLE,wt.DWORD]
setupapi.SetupDiGetClassDevsW.restype=wt.HANDLE
setupapi.SetupDiEnumDeviceInterfaces.argtypes=[wt.HANDLE,c_void_p,c_void_p,wt.DWORD,POINTER(SPID)]
setupapi.SetupDiGetDeviceInterfaceDetailW.argtypes=[wt.HANDLE,POINTER(SPID),c_void_p,wt.DWORD,POINTER(wt.DWORD),c_void_p]
print('SPID size', ctypes.sizeof(SPID))
h=setupapi.SetupDiGetClassDevsW(g,None,None,6)
print('handle',h,'err',ctypes.get_last_error())
i=0; found=[]
while i<3000:
    d=SPID(); d.cbSize=ctypes.sizeof(SPID)
    if not setupapi.SetupDiEnumDeviceInterfaces(h,None,g,i,byref(d)):
        break
    need=wt.DWORD()
    setupapi.SetupDiGetDeviceInterfaceDetailW(h,byref(d),None,0,byref(need),None)
    buf=(ctypes.c_byte*max(need.value,8))()
    det=ctypes.cast(buf,POINTER(SPDD)).contents
    det.cbSize=ctypes.sizeof(SPDD)
    if setupapi.SetupDiGetDeviceInterfaceDetailW(h,byref(d),buf,need.value,byref(need),None):
        found.append(det.path)
    i+=1
print('total',len(found))
for p in found:
    if '046D' in p.upper(): print(p)
