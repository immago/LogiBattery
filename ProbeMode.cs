using System.Text;

namespace LogiBattery;

/// <summary>
/// Диагностический режим (--probe): перебирает все HID-интерфейсы Logitech,
/// ищет работающую комбинацию для чтения заряда и пишет всё в probe.log.
/// </summary>
internal static class ProbeMode
{
    public static void Run()
    {
        var lines = new StringBuilder();
        void Log(string s)
        {
            lines.AppendLine(s);
            Console.WriteLine(s);
        }

        Log($"LogiBattery probe — {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Log($"ОС: {Environment.OSVersion}, .NET {Environment.Version}");

        // 1. Список интерфейсов
        var interfaces = Hidpp.DiscoverInterfaces();
        Log($"HID-интерфейсов Logitech найдено: {interfaces.Count}");
        foreach (string p in interfaces)
        {
            IntPtr h = Hidpp.Open(p);
            Log($"  {(h != IntPtr.Zero ? "открыт   " : "НЕ открыт")} {p}");
            if (h != IntPtr.Zero) Hidpp.Close(h);
        }

        // 2. Полное зондирование
        var found = Hidpp.FindLocation(Log);

        int? percent = null;
        if (found != null)
        {
            Log($"РАБОТАЮЩАЯ КОМБИНАЦИЯ: {Describe(found)}");
            IntPtr h = Hidpp.Open(found.InterfacePath);
            if (h != IntPtr.Zero)
            {
                var read = Hidpp.ReadVerified(h, found);
                Hidpp.Close(h);
                if (read != null)
                {
                    percent = read.Value.percent;
                    Log($"Заряд: {percent}% ({(read.Value.kind == BatteryKind.Voltage ? "по напряжению" : "проценты")}" +
                        (read.Value.charging ? ", на зарядке" : "") + ")");
                }
                else
                {
                    Log("Комбинация найдена, но чтение не подтвердилось.");
                }
            }
        }
        else
        {
            Log("Ни одна комбинация не дала стабильных показаний.");
        }

        // 3. Сохраняем лог
        string logPath;
        try
        {
            Directory.CreateDirectory(AppConfig.Dir);
            logPath = Path.Combine(AppConfig.Dir, "probe.log");
            File.WriteAllText(logPath, lines.ToString());
        }
        catch
        {
            logPath = Path.Combine(AppConfig.Dir, "probe.log");
        }

        // 4. Итог
        string summary = found == null
            ? "Устройство не найдено.\n\nПопробуйте:\n" +
              "— разбудить мышь (подвигать/кликнуть) и запустить диагностику снова;\n" +
              "— убедиться, что приёмник Lightspeed вставлен;\n" +
              "— прислать файл probe.log для разбора."
            : percent == null
                ? $"Комбинация найдена, но заряд не прочитался.\nЛог: {logPath}"
                : $"Найдено устройство: {found.DeviceName ?? "Logitech"}\nЗаряд: {percent}%\n\nЛог: {logPath}";

        MessageBox.Show(summary, "LogiBattery — диагностика", MessageBoxButtons.OK,
            found != null && percent != null ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private static string Describe(DeviceLocation loc) =>
        $"путь={loc.InterfacePath}, devIdx={loc.DeviceIndex}, фича=0x{loc.FeatureId:X4}, " +
        $"индекс фичи={loc.FeatureIndex}, отчёты out={loc.OutReportLen}/in={loc.InReportLen}, " +
        $"тип={(loc.Kind == BatteryKind.Voltage ? "напряжение" : "проценты")}, имя={loc.DeviceName ?? "?"}";
}