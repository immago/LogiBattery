using System.Runtime.InteropServices;
using System.Text;

namespace LogiBattery;

internal enum BatteryKind { Percent, Voltage }

/// <summary>Рабочее положение устройства, найденное при зондировании.</summary>
internal sealed class DeviceLocation
{
    public string InterfacePath = "";
    public int DeviceIndex = 1;
    public int FeatureId;        // 0x1004 / 0x1001 / 0x1000
    public int FeatureIndex;     // индекс фичи в таблице устройства
    public int OutReportLen = 20;
    public int InReportLen = 20;
    public BatteryKind Kind;
    public string? DeviceName;
}

/// <summary>
/// Чтение заряда мыши Logitech по протоколу HID++ 2.0 через hid.dll/kernel32.
/// Транспорт: output report 0x11 через WriteFile (fallback HidD_SetOutputReport),
/// ответ — входной отчёт через ReadFile с отменой по таймауту (CancelIoEx)
/// и fallback HidD_GetInputReport. Длины буферов берутся из HidP_GetCaps.
/// Модель запроса подтверждена по официальной спецификации Logitech и по
/// рабочим реализациям для приёмников Lightspeed (PID C539).
/// </summary>
internal static class Hidpp
{
    private const ushort LogitechVid = 0x046D;
    private const byte ReportLong = 0x11;
    private const byte SwId = 0x0B;   // software id, эхо в ответе

    // Фичи батареи: (id, функция). 0x1004 читается функцией 0x01, остальные — 0x00.
    private static readonly (ushort Id, byte Func)[] BatteryFeatures =
    {
        (0x1004, 0x01),  // UnifiedBattery — процент сразу
        (0x1001, 0x00),  // BatteryVoltage — напряжение (мыши Lightspeed)
        (0x1000, 0x00),  // BatteryStatus — старый процент
    };

    private readonly record struct Caps(ushort UsagePage, int OutLen, int InLen);

    // ---------------- P/Invoke ----------------

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDD_ATTRIBUTES
    {
        public uint cbSize;
        public ushort VendorID;
        public ushort ProductID;
        public ushort VersionNumber;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct HIDP_CAPS
    {
        public ushort usage;
        public ushort usagePage;
        public ushort inputReportByteLength;
        public ushort outputReportByteLength;
        public ushort featureReportByteLength;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
        public ushort[] reserved;
        // Запас: реальный HIDP_CAPS больше; HidP_GetCaps может писать дальше.
        // Лишние поля не читаем, но не даём переполнить буфер структуры.
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 24)]
        public ushort[] padding;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GUID
    {
        public uint D1;
        public ushort D2;
        public ushort D3;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
        public byte[] D4;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SP_DEVICE_INTERFACE_DATA
    {
        public uint cbSize;
        public GUID InterfaceClassGuid;
        public uint Flags;
        // ULONG_PTR (8 байт на x64). cbSize обязан быть равен 32, иначе ошибка 1784.
        public ulong Reserved;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SP_DEVICE_INTERFACE_DETAIL_DATA
    {
        public uint cbSize;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 512)]
        public string DevicePath;
    }

    [DllImport("hid.dll")]
    private static extern bool HidD_GetAttributes(IntPtr hDevice, ref HIDD_ATTRIBUTES pa);

    [DllImport("hid.dll")]
    private static extern bool HidD_SetOutputReport(IntPtr hDevice, byte[] reportBuffer, uint reportBufferLength);

    [DllImport("hid.dll")]
    private static extern bool HidD_GetInputReport(IntPtr hDevice, byte[] reportBuffer, uint reportBufferLength);

    [DllImport("hid.dll")]
    private static extern bool HidD_GetPreparsedData(IntPtr hDevice, out IntPtr preparsedData);

    [DllImport("hid.dll")]
    private static extern bool HidD_FreePreparsedData(IntPtr preparsedData);

    [DllImport("hid.dll")]
    private static extern int HidP_GetCaps(IntPtr preparsedData, ref HIDP_CAPS caps);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateFileW(string lpFileName, uint dwDesiredAccess, uint dwShareMode,
        IntPtr lpSecurityAttributes, uint dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToWrite,
        out uint lpNumberOfBytesWritten, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadFile(IntPtr hFile, byte[] lpBuffer, uint nNumberOfBytesToRead,
        out uint lpNumberOfBytesRead, IntPtr lpOverlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CancelIoEx(IntPtr hFile, IntPtr lpOverlapped);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SetupDiGetClassDevs(ref Guid classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll")]
    private static extern bool SetupDiEnumDeviceInterfaces(IntPtr deviceInfoSet, IntPtr deviceInfoData,
        ref Guid interfaceClassGuid, uint memberIndex, ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData);

    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)]
    private static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr deviceInfoSet,
        ref SP_DEVICE_INTERFACE_DATA deviceInterfaceData, IntPtr deviceInterfaceDetailData,
        uint deviceInterfaceDetailDataSize, ref uint requiredSize, IntPtr deviceInfoData);

    [DllImport("setupapi.dll")]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);

    // ---------------- Обнаружение интерфейсов ----------------

    // Не readonly: передаётся по ref в P/Invoke.
    private static Guid GuidDevInterfaceHid = new("4d1e55b2-f16f-11cf-88cb-001111000030");

    /// <summary>Все пути HID-интерфейсов устройств Logitech.</summary>
    public static List<string> DiscoverInterfaces()
    {
        var paths = new List<string>();
        try { paths.AddRange(SetupDiEnumerate()); } catch { /* игнорируем */ }
        return paths
            .Where(p => p.Contains("VID_046D", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<string> SetupDiEnumerate()
    {
        IntPtr hSet = SetupDiGetClassDevs(ref GuidDevInterfaceHid, IntPtr.Zero, IntPtr.Zero, 0x12);
        if (hSet == IntPtr.Zero || hSet == new IntPtr(-1)) yield break;
        try
        {
            uint index = 0;
            while (true)
            {
                var data = new SP_DEVICE_INTERFACE_DATA
                {
                    cbSize = (uint)Marshal.SizeOf<SP_DEVICE_INTERFACE_DATA>()
                };
                if (!SetupDiEnumDeviceInterfaces(hSet, IntPtr.Zero, ref GuidDevInterfaceHid, index, ref data))
                    break;

                uint needed = 0;
                SetupDiGetDeviceInterfaceDetail(hSet, ref data, IntPtr.Zero, 0, ref needed, IntPtr.Zero);
                if (needed == 0) { index++; continue; }

                string? path = GetDetailPath(hSet, ref data, needed);
                if (path != null) yield return path;
                index++;
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(hSet);
        }
    }

    private static string? GetDetailPath(IntPtr hSet, ref SP_DEVICE_INTERFACE_DATA data, uint needed)
    {
        // Сначала стандартный размер структуры, затем вариант с cbSize=8 (особенность x64).
        foreach (uint cbSize in new uint[] { (uint)Marshal.SizeOf<SP_DEVICE_INTERFACE_DETAIL_DATA>(), 8 })
        {
            int bufSize = (int)Math.Max(needed, cbSize + 1024);
            IntPtr buf = Marshal.AllocHGlobal(bufSize);
            try
            {
                var detail = new SP_DEVICE_INTERFACE_DETAIL_DATA { cbSize = cbSize };
                Marshal.StructureToPtr(detail, buf, false);
                uint req = needed;
                if (SetupDiGetDeviceInterfaceDetail(hSet, ref data, buf, (uint)bufSize, ref req, IntPtr.Zero))
                {
                    var result = Marshal.PtrToStructure<SP_DEVICE_INTERFACE_DETAIL_DATA>(buf);
                    if (!string.IsNullOrEmpty(result.DevicePath)) return result.DevicePath;
                }
            }
            catch { /* пробуем следующий вариант */ }
            finally { Marshal.FreeHGlobal(buf); }
        }
        return null;
    }

    // ---------------- Открытие/закрытие/капсы ----------------

    public static IntPtr Open(string path)
    {
        // Синхронный дескриптор (flags=0): ReadFile блокируется, отменяем через CancelIoEx.
        foreach (uint access in new uint[] { 0xC0000000, 0x80000000 })
        {
            IntPtr h = CreateFileW(path, access, 3 /*SHARE_READ|WRITE*/, IntPtr.Zero, 3 /*OPEN_EXISTING*/,
                0, IntPtr.Zero);
            if (h != IntPtr.Zero && h != new IntPtr(-1)) return h;
        }
        return IntPtr.Zero;
    }

    public static bool IsLogitech(IntPtr h)
    {
        var a = new HIDD_ATTRIBUTES { cbSize = (uint)Marshal.SizeOf<HIDD_ATTRIBUTES>() };
        return HidD_GetAttributes(h, ref a) && a.VendorID == LogitechVid;
    }

    public static void Close(IntPtr h)
    {
        if (h != IntPtr.Zero) CloseHandle(h);
    }

    private static bool TryGetCaps(IntPtr h, out Caps caps)
    {
        caps = default;
        if (!HidD_GetPreparsedData(h, out IntPtr preparsed)) return false;
        try
        {
            var c = new HIDP_CAPS();
            if (HidP_GetCaps(preparsed, ref c) < 0) return false;
            int outLen = c.outputReportByteLength > 0 ? c.outputReportByteLength : 20;
            int inLen = c.inputReportByteLength > 0 ? c.inputReportByteLength : 20;
            caps = new Caps(c.usagePage, outLen, inLen);
            return true;
        }
        finally
        {
            HidD_FreePreparsedData(preparsed);
        }
    }

    // ---------------- Обмен сообщениями ----------------

    /// <summary>
    /// Отправка запроса HID++ и ожидание совпадающего ответа.
    /// Возвращает сырой ответ (данные начинаются с байта 4) или null.
    /// </summary>
    private static byte[]? Exchange(IntPtr h, Caps caps, byte devIdx, byte featIdx, byte func,
        byte[]? payload, int timeoutMs, Action<string>? log)
    {
        byte funcSw = (byte)((func << 4) | SwId);
        byte[] req = new byte[caps.OutLen];
        req[0] = ReportLong;
        req[1] = devIdx;
        req[2] = featIdx;
        req[3] = funcSw;
        if (payload != null)
            for (int i = 0; i < payload.Length && 4 + i < req.Length; i++) req[4 + i] = payload[i];

        log?.Invoke($"  TX dev={devIdx:X2} feat={featIdx:X2} fn={func:X}: {BitConverter.ToString(req, 0, Math.Min(req.Length, 20))}");

        // Запись: сначала output report через WriteFile, иначе — HidD_SetOutputReport.
        uint written;
        bool writeOk = WriteFile(h, req, (uint)req.Length, out written, IntPtr.Zero) && written == req.Length;
        if (!writeOk)
        {
            int werr = Marshal.GetLastWin32Error();
            log?.Invoke($"    WriteFile не удался (err={werr}), пробую SetOutputReport");
            if (!HidD_SetOutputReport(h, req, (uint)req.Length))
            {
                log?.Invoke($"    SetOutputReport не удался (err={Marshal.GetLastWin32Error()})");
                return null;
            }
        }

        // Чтение: блокирующий ReadFile с отменой по таймауту; unexpected-пакеты пропускаем.
        byte[] buf = new byte[caps.InLen > 0 ? caps.InLen : 20];
        int minRead = Math.Min(buf.Length, 20);
        long deadline = Environment.TickCount64 + timeoutMs;

        while (true)
        {
            int remaining = (int)(deadline - Environment.TickCount64);
            if (remaining <= 0) break;

            bool completed = false;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                Thread.Sleep(remaining);
                if (!completed) CancelIoEx(h, IntPtr.Zero);
            });

            bool readOk = ReadFile(h, buf, (uint)buf.Length, out uint read, IntPtr.Zero);
            completed = true;

            if (readOk && read >= minRead)
            {
                log?.Invoke($"  RX: {BitConverter.ToString(buf, 0, (int)read)}");
                if (IsExpected(buf, (int)read, devIdx, featIdx, funcSw)) return buf;
                // Не наш пакет (уведомление и т.п.) — ждём дальше, сбрасываем дедлайн.
                deadline = Environment.TickCount64 + timeoutMs;
            }
            else
            {
                break; // таймаут/отмена или слишком короткий пакет
            }
        }

        // Fallback: иногда ответ приходит через control-канал входных отчётов.
        if (HidD_GetInputReport(h, buf, (uint)buf.Length) && IsExpected(buf, buf.Length, devIdx, featIdx, funcSw))
        {
            log?.Invoke($"  RX (GetInputReport): {BitConverter.ToString(buf, 0, buf.Length)}");
            return buf;
        }

        log?.Invoke($"  нет совпадающего ответа (таймаут {timeoutMs} мс)");
        return null;
    }

    /// <summary>Совпадает ли пакет с ожидаемым ответом (успех или ошибка HID++).</summary>
    private static bool IsExpected(byte[] buf, int len, byte devIdx, byte featIdx, byte funcSw)
    {
        if (len < 4) return false;
        if (buf[0] != ReportLong || buf[1] != devIdx) return false;
        if (buf[2] == featIdx && buf[3] == funcSw) return true;              // успех
        if (len >= 6 && buf[2] == 0xFF && buf[3] == featIdx && buf[4] == funcSw) return true; // ошибка
        return false;
    }

    // ---------------- IRoot ----------------

    /// <summary>IRoot.GetFeature: ID фичи -> её индекс. 0 = нет ответа, -1 = ошибка/нет фичи.</summary>
    private static int QueryFeatureIndex(IntPtr h, Caps caps, byte devIdx, ushort featureId, Action<string>? log)
    {
        byte[]? r = Exchange(h, caps, devIdx, 0, 0x00,
            new byte[] { (byte)(featureId >> 8), (byte)(featureId & 0xFF) }, 1200, log);
        if (r == null) return 0;                                  // таймаут
        if (r[2] != 0x00 || (r[3] & 0xF0) != 0x00) return -1;    // ошибка или не то
        int index = r[4];
        return index > 0 ? index : -1;
    }

    // ---------------- Чтение батареи ----------------

    private static bool IsVoltageFeature(ushort fid) => fid is 0x1001 or 0x1F20;

    private static byte FuncForFeature(ushort fid) => fid == 0x1004 ? (byte)0x01 : (byte)0x00;

    /// <summary>Одиночное чтение батареи. Возвращает (сырое значение, тип, флаг зарядки):
    /// проценты 0–100 или милливольты. Флаг зарядки снимается с бита 7 байта 6 у 0x1001.</summary>
    private static (int raw, BatteryKind kind, bool charging)? ReadOnce(IntPtr h, DeviceLocation loc, Action<string>? log)
    {
        var caps = new Caps(0, loc.OutReportLen, loc.InReportLen);
        byte[]? r = Exchange(h, caps,
            (byte)loc.DeviceIndex, (byte)loc.FeatureIndex, FuncForFeature((ushort)loc.FeatureId), null, 1200, log);
        if (r == null) return null;
        if (r.Length < 7) return null;

        if (loc.FeatureId == 0x1004)
        {
            int soc = r[4];
            if (soc == 0)
            {
                // 0 = нет процентного поля, используем грубый уровень.
                byte level = r[5];
                soc = level switch { 8 => 100, 4 => 50, 2 => 15, _ => 5 };
            }
            return (Clamp(soc, 0, 100), BatteryKind.Percent, false);
        }
        if (IsVoltageFeature((ushort)loc.FeatureId))
        {
            int mv = (r[4] << 8) | r[5];
            if (mv < 3000 || mv > 4400) return null; // устройство спит/не в сети
            bool charging = (r[6] & 0x80) != 0;
            return (mv, BatteryKind.Voltage, charging);
        }
        if (loc.FeatureId == 0x1000)
        {
            return (Clamp(r[4], 0, 100), BatteryKind.Percent, false);
        }
        return null;
    }

    /// <summary>Полное чтение с двойной проверкой (два подряд совпадающих значения).
    /// calib — пользовательские точки калибровки кривой (null/пусто = встроенная кривая).</summary>
    public static (int percent, BatteryKind kind, bool charging, int rawMv)? ReadVerified(
        IntPtr h, DeviceLocation loc, Action<string>? log = null, IReadOnlyList<CalibPoint>? calib = null)
    {
        var a = ReadOnce(h, loc, log);
        if (a == null) return null;
        Thread.Sleep(200);
        var b = ReadOnce(h, loc, log);
        if (b == null) return null;

        if (a.Value.kind == BatteryKind.Percent)
        {
            if (Math.Abs(a.Value.raw - b.Value.raw) > 3) return null;
            return (a.Value.raw, BatteryKind.Percent, a.Value.charging, a.Value.raw);
        }
        else
        {
            if (Math.Abs(a.Value.raw - b.Value.raw) > 100) return null;
            return (VoltageToPercent(a.Value.raw, calib), BatteryKind.Voltage, a.Value.charging, a.Value.raw);
        }
    }

    /// <summary>Сырое напряжение батареи в милливольтах (для окна калибровки).</summary>
    public static int? ReadVoltageRaw(IntPtr h, DeviceLocation loc)
    {
        var r = ReadOnce(h, loc, null);
        if (r == null || r.Value.kind != BatteryKind.Voltage) return null;
        return r.Value.raw;
    }

    /// <summary>
    /// Кривая «напряжение → проценты». Если заданы пользовательские точки калибровки —
    /// кривая строится по ним (кусочно-линейная интерполяция, за границами — экстраполяция
    /// по соседнему участку с ограничением 0–100). Иначе — встроенная кривая.
    /// </summary>
    public static int VoltageToPercent(int mv, IReadOnlyList<CalibPoint>? calib = null)
    {
        if (calib is { Count: > 0 })
        {
            var pts = new List<CalibPoint>();
            foreach (var p in calib
                         .Where(p => p.Millivolts >= 0 && p.Percent >= 0 && p.Percent <= 100)
                         .OrderBy(p => p.Millivolts))
            {
                if (pts.Count > 0 && pts[^1].Millivolts == p.Millivolts) pts[^1] = p; // одна точка на напряжение
                else pts.Add(p);
            }

            if (pts.Count == 1) return pts[0].Percent;
            if (pts.Count > 1)
            {
                if (mv <= pts[0].Millivolts)
                {
                    double slope = (pts[1].Percent - pts[0].Percent) / (double)(pts[1].Millivolts - pts[0].Millivolts);
                    return Clamp((int)Math.Round(pts[0].Percent + (mv - pts[0].Millivolts) * slope), 0, pts[0].Percent);
                }
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    if (mv < pts[i + 1].Millivolts)
                        return Clamp(pts[i].Percent + (mv - pts[i].Millivolts) *
                                     (pts[i + 1].Percent - pts[i].Percent) /
                                     (pts[i + 1].Millivolts - pts[i].Millivolts), 0, 100);
                }
                int lastM = pts[^1].Millivolts, lastP = pts[^1].Percent;
                double slope2 = (lastP - pts[^2].Percent) / (double)(lastM - pts[^2].Millivolts);
                return Clamp((int)Math.Round(lastP + (mv - lastM) * slope2), lastP, 100);
            }
        }
        return DefaultVoltageToPercent(mv);
    }

    /// <summary>
    /// Поправка напряжения под током зарядки. Под током концевое напряжение выше
    /// напряжения холостого хода на I·R; в фазе Constant Voltage ток падает, и
    /// поправка стремится к нулю — чем ближе к 100 %, тем меньше дельта (замер:
    /// на зарядке у полной ~4218 мВ, сразу после отключения ~4205 мВ, дельта ~13 мВ).
    /// Линейно сходим от cfg.ChargingOffsetMv (ниже <see cref="ChargeTaperStartMv"/>)
    /// к cfg.ChargingOffsetMinMv (выше <see cref="ChargeTaperEndMv"/>).
    /// </summary>
    public const int ChargeTaperStartMv = 4100;
    public const int ChargeTaperEndMv = 4180;

    public static int ChargingOffset(int mv, AppConfig cfg)
    {
        if (mv >= ChargeTaperEndMv) return cfg.ChargingOffsetMinMv;
        if (mv <= ChargeTaperStartMv) return cfg.ChargingOffsetMv;
        double t = (double)(mv - ChargeTaperStartMv) / (ChargeTaperEndMv - ChargeTaperStartMv);
        return (int)Math.Round(cfg.ChargingOffsetMv + t * (cfg.ChargingOffsetMinMv - cfg.ChargingOffsetMv));
    }

    /// <summary>Встроенная кривая, откалиброванная по опорным показаниям устройства
    /// (сверка с Logitech G HUB): 4017 мВ ↔ 66 %. Монотонная, кусочно-линейная.</summary>
    private static int DefaultVoltageToPercent(int mv)
    {
        static int Lerp(int mv, int m0, int p0, int m1, int p1) =>
            p0 + (mv - m0) * (p1 - p0) / (m1 - m0);
        if (mv >= 4250) return 100;
        if (mv >= 4200) return Lerp(mv, 4200, 96, 4250, 100);
        if (mv >= 4150) return Lerp(mv, 4150, 88, 4200, 96);
        if (mv >= 4100) return Lerp(mv, 4100, 78, 4150, 88);
        if (mv >= 4050) return Lerp(mv, 4050, 72, 4100, 78);
        if (mv >= 4000) return Lerp(mv, 4000, 64, 4050, 72);  // 4017 → ~66
        if (mv >= 3950) return Lerp(mv, 3950, 57, 4000, 64);
        if (mv >= 3900) return Lerp(mv, 3900, 50, 3950, 57);
        if (mv >= 3850) return Lerp(mv, 3850, 43, 3900, 50);
        if (mv >= 3800) return Lerp(mv, 3800, 36, 3850, 43);
        if (mv >= 3700) return Lerp(mv, 3700, 26, 3800, 36);
        if (mv >= 3600) return Lerp(mv, 3600, 17, 3700, 26);
        if (mv >= 3500) return Lerp(mv, 3500, 9, 3600, 17);
        if (mv >= 3400) return Lerp(mv, 3400, 3, 3500, 9);
        return mv >= 3300 ? 1 : 0;
    }

    private static int Clamp(int v, int min, int max) => Math.Max(min, Math.Min(max, v));

    // ---------------- Зондирование ----------------

    /// <summary>
    /// Полный перебор: ищет интерфейс (контрольную точку HID++), индекс устройства,
    /// фичу батареи и читает заряд. Пишет всё в лог (если передан).
    /// </summary>
    public static DeviceLocation? FindLocation(Action<string>? log)
    {
        var interfaces = DiscoverInterfaces();
        log?.Invoke($"Найдено HID-интерфейсов Logitech: {interfaces.Count}");

        var deferred = new List<string>();

        // Проход 1: контрольные точки HID++ (usage page 0xFF00–0xFFFF).
        foreach (string path in interfaces)
        {
            IntPtr h = Open(path);
            if (h == IntPtr.Zero) { log?.Invoke($"  [{path}] — не удалось открыть"); continue; }
            if (!IsLogitech(h)) { Close(h); continue; }
            if (!TryGetCaps(h, out Caps caps)) { log?.Invoke($"  [{path}] — не удалось прочитать HID-капсы"); Close(h); continue; }

            log?.Invoke($"== Интерфейс: {path} (usagePage=0x{caps.UsagePage:X4}, out={caps.OutLen}, in={caps.InLen})");
            bool isControl = caps.UsagePage is >= 0xFF00 and <= 0xFFFF;
            if (!isControl)
            {
                Close(h);
                deferred.Add(path);
                continue;
            }

            DeviceLocation? found = ProbeOpenHandle(h, caps, path, log);
            Close(h);
            if (found != null) return found;
        }

        // Проход 2 (запасной): остальные интерфейсы Logitech.
        foreach (string path in deferred)
        {
            log?.Invoke($"-- Запасной интерфейс: {path}");
            IntPtr h = Open(path);
            if (h == IntPtr.Zero) continue;
            if (!IsLogitech(h)) { Close(h); continue; }
            if (!TryGetCaps(h, out Caps caps)) { Close(h); continue; }
            DeviceLocation? found = ProbeOpenHandle(h, caps, path, log);
            Close(h);
            if (found != null) return found;
        }

        return null;
    }

    private static DeviceLocation? ProbeOpenHandle(IntPtr h, Caps caps, string path, Action<string>? log)
    {
        // Каналы: сначала слоты приёмника 1–6 (где привязана мышь), затем 0 и корневой 0xFF.
        int[] channels = { 1, 2, 3, 4, 5, 6, 0, 0xFF };
        foreach (int devIdx in channels)
        {
            // Жив ли HID++ на этом индексе? (IRoot.GetProtocolVersion, featIdx 0, fn 1)
            byte[]? proto = Exchange(h, caps, (byte)devIdx, 0, 0x01, null, 1200, log);
            if (proto == null)
            {
                log?.Invoke($"  канал {devIdx}: нет ответа HID++");
                continue;
            }
            log?.Invoke($"  канал {devIdx}: устройство HID++ отвечает");

            foreach (var (fid, _) in BatteryFeatures)
            {
                int fidx = QueryFeatureIndex(h, caps, (byte)devIdx, fid, log);
                if (fidx <= 0)
                {
                    log?.Invoke($"    фича 0x{fid:X4}: не поддерживается");
                    continue;
                }
                log?.Invoke($"    фича 0x{fid:X4}: индекс={fidx}");

                var loc = new DeviceLocation
                {
                    InterfacePath = path,
                    DeviceIndex = devIdx,
                    FeatureId = fid,
                    FeatureIndex = fidx,
                    OutReportLen = caps.OutLen,
                    InReportLen = caps.InLen,
                    Kind = IsVoltageFeature(fid) ? BatteryKind.Voltage : BatteryKind.Percent,
                };

                var read = ReadVerified(h, loc, log);
                if (read != null)
                {
                    loc.DeviceName = ReadDeviceName(h, caps, (byte)devIdx);
                    log?.Invoke($"  >>> успех: {read.Value.percent}% [{read.Value.kind}]");
                    return loc;
                }
                log?.Invoke($"    фича 0x{fid:X4}: чтение не удалось");
            }
        }
        return null;
    }

    /// <summary>Попытка прочитать название устройства (фича 0x0005), для подписи. Не критично.</summary>
    private static string? ReadDeviceName(IntPtr h, Caps caps, byte devIdx)
    {
        try
        {
            int nameIdx = QueryFeatureIndex(h, caps, devIdx, 0x0005, null);
            if (nameIdx <= 0) return null;
            // DeviceName: функция 1 (getName), параметр — индекс имени.
            byte[]? r = Exchange(h, caps, devIdx, (byte)nameIdx, 0x01, new byte[] { 0 }, 800, null);
            if (r == null || r.Length < 6) return null;
            var sb = new StringBuilder();
            for (int i = 4; i < r.Length; i++)
            {
                char c = (char)r[i];
                if (c == '\0') break;
                if (c >= ' ' && c <= 126) sb.Append(c);
            }
            string name = sb.ToString().Trim();
            return name.Length >= 3 ? name : null;
        }
        catch { return null; }
    }
}