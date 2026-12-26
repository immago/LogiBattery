"""
HID++ probe for Logitech Lightspeed receiver (G703, VID 0x046D PID 0xC539).
Opens each Logitech HID child device of the receiver and tries several
HID++ 2.0 message / transport variants, printing raw responses.
Device interface paths are built from instance ids in hid_instances.txt.
"""
import ctypes
from ctypes import Structure, byref, c_void_p, POINTER
from ctypes import wintypes as wt
import time, os

hid = ctypes.WinDLL("hid.dll")
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)

class OVERLAPPED(Structure):
    _fields_ = [("Internal", c_void_p * 2), ("InternalHigh", c_void_p),
                ("Offset", wt.DWORD), ("OffsetHigh", wt.DWORD),
                ("Event", wt.HANDLE)]

class HIDD_ATTRIBUTES(Structure):
    _fields_ = [("cbSize", wt.DWORD), ("VendorID", wt.USHORT),
                ("ProductID", wt.USHORT), ("VersionNumber", wt.USHORT)]

kernel32.CreateFileW.argtypes = [wt.LPCWSTR, wt.DWORD, wt.DWORD, c_void_p, wt.DWORD, wt.DWORD, wt.HANDLE]
kernel32.CreateFileW.restype = wt.HANDLE
kernel32.CloseHandle.argtypes = [wt.HANDLE]
kernel32.ReadFile.argtypes = [wt.HANDLE, c_void_p, wt.DWORD, POINTER(wt.DWORD), POINTER(OVERLAPPED)]
kernel32.WriteFile.argtypes = [wt.HANDLE, c_void_p, wt.DWORD, POINTER(wt.DWORD), POINTER(OVERLAPPED)]
kernel32.WaitForSingleObject.argtypes = [wt.HANDLE, wt.DWORD]
kernel32.CreateEventW.argtypes = [c_void_p, wt.BOOL, wt.BOOL, wt.LPCWSTR]
kernel32.CreateEventW.restype = wt.HANDLE
kernel32.CancelIoEx.argtypes = [wt.HANDLE, POINTER(OVERLAPPED)]

hid.HidD_GetAttributes.argtypes = [wt.HANDLE, POINTER(HIDD_ATTRIBUTES)]
hid.HidD_SetFeature.argtypes = [wt.HANDLE, c_void_p, wt.ULONG]
hid.HidD_GetFeature.argtypes = [wt.HANDLE, c_void_p, wt.ULONG]

GENERIC_READ = 0x80000000
GENERIC_WRITE = 0x40000000
OPEN_EXISTING = 3
FILE_ATTRIBUTE_NORMAL = 0x80
FILE_FLAG_OVERLAPPED = 0x40000000
INVALID_HANDLE_VALUE = wt.HANDLE(-1).value
ERROR_IO_PENDING = 997

def hexs(b):
    return " ".join(f"{x:02X}" for x in b) if b else "(none)"

def open_dev(path):
    for access in (GENERIC_READ | GENERIC_WRITE, GENERIC_READ):
        h = kernel32.CreateFileW(path, access, 3, None,
                                 OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL | FILE_FLAG_OVERLAPPED, None)
        if h != INVALID_HANDLE_VALUE and h is not None:
            return h
    return None

def write_report(handle, report):
    ev = kernel32.CreateEventW(None, False, False, None)
    ov = OVERLAPPED()
    ov.Event = ev
    buf = (ctypes.c_ubyte * len(report))(*report)
    got = wt.DWORD()
    ok = kernel32.WriteFile(handle, buf, len(report), byref(got), byref(ov))
    if not ok:
        if ctypes.get_last_error() != ERROR_IO_PENDING:
            kernel32.CloseHandle(ev)
            return False
        kernel32.WaitForSingleObject(ev, 300)
    kernel32.CloseHandle(ev)
    return True

def read_report(handle, timeout_ms=300):
    ev = kernel32.CreateEventW(None, False, False, None)
    ov = OVERLAPPED()
    ov.Event = ev
    buf = (ctypes.c_ubyte * 64)()
    got = wt.DWORD()
    ok = kernel32.ReadFile(handle, buf, 64, byref(got), byref(ov))
    if not ok:
        if ctypes.get_last_error() != ERROR_IO_PENDING:
            kernel32.CloseHandle(ev)
            return None
        if kernel32.WaitForSingleObject(ev, timeout_ms) != 0:
            kernel32.CancelIoEx(handle, byref(ov))
            kernel32.WaitForSingleObject(ev, 200)
            kernel32.CloseHandle(ev)
            return None
    kernel32.CloseHandle(ev)
    n = got.value
    return bytes(buf[:n]) if n else b""

def set_feature(handle, report):
    buf = (ctypes.c_ubyte * len(report))(*report)
    return bool(hid.HidD_SetFeature(handle, buf, len(report)))

def get_feature(handle, report_id, size=64):
    buf = (ctypes.c_ubyte * size)()
    buf[0] = report_id
    if not hid.HidD_GetFeature(handle, buf, size):
        return None
    return bytes(buf)

def main():
    here = os.path.dirname(os.path.abspath(__file__))
    with open(os.path.join(here, "hid_instances.txt"), encoding="utf-8") as f:
        instances = [ln.strip() for ln in f if ln.strip() and ln.startswith("HID\\")]

    features = [0x1004, 0x1001, 0x1000, 0x1F20, 0x0005, 0x0003]
    idxs = [1, 2, 3, 0xFF]

    for inst in instances:
        path = "\\\\?\\" + inst.replace("\\", "#")
        h = open_dev(path)
        if not h:
            print(f"[open fail] {inst}")
            continue
        attr = HIDD_ATTRIBUTES()
        attr.cbSize = ctypes.sizeof(HIDD_ATTRIBUTES)
        hid.HidD_GetAttributes(h, byref(attr))
        print(f"\n=== {inst} (VID {attr.VendorID:04X} PID {attr.ProductID:04X}) ===")
        for fid in features:
            for idx in idxs:
                # Variant A: standard HID++2.0 (magic 0x10), SetFeature+GetFeature
                payload = bytes([0x10, idx, fid >> 8, fid & 0xFF, 0x00] + [0] * 14)
                req = bytes([0x11]) + payload
                if set_feature(h, req):
                    time.sleep(0.03)
                    resp = get_feature(h, 0x11)
                    if resp and any(resp[1:]):
                        print(f"A SetFeat/GetFeat fid={fid:04X} idx={idx:02X}: {hexs(resp)}")
                # Variant B: WriteFile + ReadFile, standard 2.0
                if write_report(h, req):
                    time.sleep(0.05)
                    resp = read_report(h)
                    if resp and any(resp):
                        print(f"B Write/Read    fid={fid:04X} idx={idx:02X}: {hexs(resp)}")
                # Variant C: no magic byte
                payloadC = bytes([idx, fid >> 8, fid & 0xFF, 0x00] + [0] * 15)
                reqC = bytes([0x11]) + payloadC
                if write_report(h, reqC):
                    time.sleep(0.05)
                    resp = read_report(h)
                    if resp and any(resp):
                        print(f"C Write/Read no-magic fid={fid:04X} idx={idx:02X}: {hexs(resp)}")
        kernel32.CloseHandle(h)

if __name__ == "__main__":
    main()