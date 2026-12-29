using System.Runtime.InteropServices;

// Сканирование HID++-фич устройства Logitech: какие фичи существуют и что они
// возвращают (в т.ч. во время зарядки). Нужен, чтобы найти корректный источник
// процента заряда, когда 0x1001 (напряжение) врёт из-за зарядки.

string path = @"\\?\hid#vid_046d&pid_c539&mi_02&col02#c&2a7b2279&0&0001#{4d1e55b2-f16f-11cf-88cb-001111000030}";
IntPtr h = CreateFileW(path, 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
if (h == new IntPtr(-1) || h == IntPtr.Zero)
{
    Console.WriteLine($"Не удалось открыть: {Marshal.GetLastWin32Error()}");
    return;
}
Console.WriteLine("Открыт.");

const byte dev = 1;
const int Len = 20;

byte[] Tx(byte[] payload)
{
    byte[] buf = new byte[Len];
    Array.Copy(payload, buf, payload.Length);
    if (!WriteFile(h, buf, (uint)Len, out _, IntPtr.Zero))
    {
        Console.WriteLine($"  WriteFile err={Marshal.GetLastWin32Error()}");
        return Array.Empty<byte>();
    }
    var task = Task.Run(() =>
    {
        byte[] r = new byte[Len];
        bool ok = ReadFile(h, r, (uint)Len, out _, IntPtr.Zero);
        return ok ? r : null;
    });
    if (task.Wait(1500))
        return task.Result ?? Array.Empty<byte>();
    CancelIoEx(h, IntPtr.Zero);
    try { task.Wait(500); } catch { /* игнорируем */ }
    return Array.Empty<byte>();
}

string Hex(byte[] r) => r.Length == 0 ? "(нет ответа)" : string.Join("-", r.Take(8).Select(b => b.ToString("X2")));

byte[] resp = Array.Empty<byte>();
for (int attempt = 1; attempt <= 8 && resp.Length == 0; attempt++)
{
    resp = Tx(new byte[] { 0x11, dev, 0x00, 0x1B });
    if (resp.Length == 0) Console.WriteLine($"попытка {attempt}: нет ответа (мышь спит?), ждём…");
}
Console.WriteLine($"GetProtocolVersion: {Hex(resp)}");
if (resp.Length == 0) { CloseHandle(h); Console.WriteLine("Мышь не ответила — подвигайте/кликните и повторите."); return; }

// Прямое чтение батареи: найти индекс фичи 0x1001 и прочитать напряжение.
var fq = Tx(new byte[] { 0x11, dev, 0x00, 0x0B, 0x10, 0x01, 0, 0 });
byte bidx = fq.Length > 4 ? fq[4] : (byte)0;
Console.WriteLine($"0x1001 индекс: {bidx}");
if (bidx != 0)
{
    var br = Tx(new byte[] { 0x11, dev, bidx, 0x0B, 0, 0 });
    if (br.Length >= 7)
    {
        int mv = (br[4] << 8) | br[5];
        bool ch = (br[6] & 0x80) != 0;
        Console.WriteLine($"Батарея: {mv} мВ, на зарядке: {ch}, полные байты: {Hex(br)}");
    }
    else Console.WriteLine($"Батарея: странный ответ {Hex(br)}");
}

CloseHandle(h);
Console.WriteLine("Готово.");

[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
static extern IntPtr CreateFileW(string name, uint access, uint share, IntPtr sec, uint disp, uint flags, IntPtr tmpl);

[DllImport("kernel32.dll", SetLastError = true)]
static extern bool WriteFile(IntPtr hFile, byte[] buf, uint nBytes, out uint written, IntPtr overlapped);

[DllImport("kernel32.dll", SetLastError = true)]
static extern bool ReadFile(IntPtr hFile, byte[] buf, uint nBytes, out uint read, IntPtr overlapped);

[DllImport("kernel32.dll", SetLastError = true)]
static extern bool CancelIoEx(IntPtr h, IntPtr o);

[DllImport("kernel32.dll")]
static extern bool CloseHandle(IntPtr h);