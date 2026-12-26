import ctypes
from ctypes import Structure, byref, c_void_p, POINTER
from ctypes import wintypes as wt
setupapi = ctypes.WinDLL('setupapi.dll', use_last_error=True)
class SPID(Structure):
    _fields_=[('cbSize',wt.DWORD),('guid',ctypes.c_byte*16),('Flags',wt.DWORD),('Reserved',c_void_p)]
setupapi.SetupDiGetClassDevsW.argtypes=[c_void_p,wt.LPCWSTR,wt.HANDLE,wt.DWORD]
setupapi.SetupDiGetClassDevsW.restype=wt.HANDLE
setupapi.SetupDiEnumDeviceInterfaces.argtypes=[wt.HANDLE,c_void_p,c_void_p,wt.DWORD,POINTER(SPID)]
h=setupapi.SetupDiGetClassDevsW(None,None,None,0x16)
print('handle',h,'err',ctypes.get_last_error())
count=0
i=0
while i<2000:
    d=SPID(); d.cbSize=ctypes.sizeof(SPID)
    if not setupapi.SetupDiEnumDeviceInterfaces(h,None,None,i,byref(d)):
        print('stopped at',i,'err',ctypes.get_last_error()); break
    count+=1; i+=1
print('interfaces found:',count)
