namespace LogiBattery;

/// <summary>
/// Точка входа. Поддерживает ключи:
///   --probe  — диагностика: поиск устройства и чтение заряда с подробным логом;
///   --debug  — писать журнал обмена в %APPDATA%\LogiBattery\debug.log.
/// </summary>
internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        if (args.Contains("--probe", StringComparer.OrdinalIgnoreCase))
        {
            ProbeMode.Run();
            return;
        }

        bool debug = args.Contains("--debug", StringComparer.OrdinalIgnoreCase);
        ApplicationConfiguration.Initialize();
        Loc.Lang = AppConfig.Load().Language;

        using Mutex mutex = new(true, @"Local\LogiBattery_SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show(Loc.AlreadyRunning, "LogiBattery",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.Run(new TrayApp(debug));
    }
}