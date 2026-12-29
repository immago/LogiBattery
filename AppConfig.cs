using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace LogiBattery;

/// <summary>Запомненное рабочее положение устройства (результат зондирования).</summary>
internal sealed class CachedDevice
{
    public string InterfacePath { get; set; } = "";
    public int DeviceIndex { get; set; } = 1;
    public int FeatureId { get; set; }
    public int FeatureIndex { get; set; }
    public int OutReportLen { get; set; } = 20;
    public int InReportLen { get; set; } = 20;
    public string Kind { get; set; } = "P";        // P = проценты, V = напряжение
    public string? DeviceName { get; set; }

    public DeviceLocation ToLocation() => new()
    {
        InterfacePath = InterfacePath,
        DeviceIndex = DeviceIndex,
        FeatureId = FeatureId,
        FeatureIndex = FeatureIndex,
        OutReportLen = OutReportLen > 0 ? OutReportLen : 20,
        InReportLen = InReportLen > 0 ? InReportLen : 20,
        Kind = Kind == "V" ? BatteryKind.Voltage : BatteryKind.Percent,
        DeviceName = DeviceName,
    };

    public static CachedDevice FromLocation(DeviceLocation loc) => new()
    {
        InterfacePath = loc.InterfacePath,
        DeviceIndex = loc.DeviceIndex,
        FeatureId = loc.FeatureId,
        FeatureIndex = loc.FeatureIndex,
        OutReportLen = loc.OutReportLen,
        InReportLen = loc.InReportLen,
        Kind = loc.Kind == BatteryKind.Voltage ? "V" : "P",
        DeviceName = loc.DeviceName,
    };
}

/// <summary>Одна точка калибровки «напряжение → заряд»: пользователь сверил
/// измеренное напряжение с реальным процентом (например, по данным G HUB).</summary>
internal sealed class CalibPoint
{
    public int Millivolts { get; set; }
    public int Percent { get; set; }

    public override string ToString() => Loc.PointText(Millivolts, Percent);
}

/// <summary>Настройки и состояние приложения. Хранятся в %APPDATA%\LogiBattery\config.json.</summary>
internal sealed class AppConfig
{
    public int ThresholdPercent { get; set; } = 15;
    public bool NotifyLowBattery { get; set; } = true;
    public int PollIntervalSeconds { get; set; } = 60;
    public CachedDevice? Device { get; set; }

    /// <summary>Язык интерфейса: "ru" (по умолчанию) или "en".</summary>
    public string Language { get; set; } = "ru";

    /// <summary>Поправка (мВ), вычитаемая из живого напряжения во время активной зарядки:
    /// под током зарядки концевое напряжение батареи выше напряжения холостого хода,
    /// поэтому кривая напряжения холостого хода завысила бы процент. Максимум поправки
    /// при среднем заряде; у полной зарядки поправка сходится к ChargingOffsetMinMv
    /// (см. Hidpp.ChargingOffset).</summary>
    public int ChargingOffsetMv { get; set; } = 120;

    /// <summary>Минимальная поправка заряда у верхнего предела напряжения (~100 %), мВ.</summary>
    public int ChargingOffsetMinMv { get; set; } = 10;

    /// <summary>Точки калибровки кривой «напряжение → проценты». Если список пуст,
    /// используется встроенная кривая; иначе кривая строится по этим точкам.</summary>
    public List<CalibPoint> CalibPoints { get; set; } = new();

    [JsonIgnore]
    public static string Dir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LogiBattery");

    [JsonIgnore]
    public static string ConfigPath => Path.Combine(Dir, "config.json");

    [JsonIgnore]
    public static string LogPath => Path.Combine(Dir, "debug.log");

    [JsonIgnore]
    public static string ProbeLogPath => Path.Combine(Dir, "probe.log");

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                string json = File.ReadAllText(ConfigPath);
                var cfg = JsonSerializer.Deserialize<AppConfig>(json);
                if (cfg != null) return cfg;
            }
        }
        catch { /* повреждённый конфиг — начинаем с настроек по умолчанию */ }
        return new AppConfig();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var options = new JsonSerializerOptions { WriteIndented = true };
            File.WriteAllText(ConfigPath, JsonSerializer.Serialize(this, options));
        }
        catch { /* не критично */ }
    }

    // ---------- Автозапуск (ключ Run текущего пользователя, права админа не нужны) ----------

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValueName = "LogiBattery";

    public static bool IsAutoStartEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath);
            return key?.GetValue(RunValueName) != null;
        }
        catch { return false; }
    }

    public static void SetAutoStart(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
            if (key == null) return;
            if (enabled)
            {
                string exe = Environment.ProcessPath ?? "";
                if (exe.Length > 0) key.SetValue(RunValueName, $"\"{exe}\"");
            }
            else
            {
                if (key.GetValue(RunValueName) != null) key.DeleteValue(RunValueName);
            }
        }
        catch { /* без прав не получится — молча пропускаем */ }
    }
}