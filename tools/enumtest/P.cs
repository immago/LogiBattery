using System.Runtime.InteropServices;
class P {
  [StructLayout(LayoutKind.Sequential)] struct GUID { public uint D1; public ushort D2, D3; [MarshalAs(UnmanagedType.ByValArray, SizeConst=8)] public byte[] D4; }
  [StructLayout(LayoutKind.Sequential)] struct SPIDD { public int cbSize; public GUID DevInst; public int Reserved; }
  [DllImport("setupapi.dll", CharSet=CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref GUID g, string? e, IntPtr h, int f);
  [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInfo(IntPtr h, int i, ref SPIDD d);
  static void Main() {
    var g = new GUID { D1=0x4d1e55b2, D2=0xf16f, D3=0x11cf, D4=new byte[]{0x88,0xcb,0,0x11,0x11,0,0,0x30} };
    IntPtr h = SetupDiGetClassDevs(ref g, null, IntPtr.Zero, 2);
    Console.WriteLine($"handle={h} err={Marshal.GetLastWin32Error()}");
    int i=0, n=0;
    while (true) {
      var d = new SPIDD { cbSize = Marshal.SizeOf<SPIDD>() };
      if (!SetupDiEnumDeviceInfo(h, i, ref d)) { Console.WriteLine($"stop at {i}"); break; }
      n++; i++;
    }
    Console.WriteLine($"devices={n}");
  }
}
