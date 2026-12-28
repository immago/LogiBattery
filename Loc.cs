namespace LogiBattery;

/// <summary>
/// Локализация интерфейса: русский (по умолчанию) и английский.
/// Язык выбирается в настройках (AppConfig.Language) и применяется сразу.
/// </summary>
internal static class Loc
{
    public static string Lang { get; set; } = "ru";

    private static bool En => Lang == "en";

    public static string T(string ru, string en) => En ? en : ru;

    // ---------------- трей ----------------

    public static string MenuRefresh => T("Обновить", "Refresh");
    public static string MenuSettings => T("Настройки…", "Settings…");
    public static string MenuExit => T("Выход", "Exit");
    public static string DeviceNotFound => T("Устройство не найдено", "Device not found");
    public static string ChargeDots => T("Заряд: …", "Charge: …");
    public static string ChargeLevel(int p) => T($"Заряд: {p}%", $"Charge: {p}%");
    public static string ChargeLevelCharging(int p) => T($"Заряд: {p}% (на зарядке)", $"Charge: {p}% (charging)");
    public static string ChargeUnknownCharging => T("Заряд неизвестен (на зарядке)", "Charge unknown (charging)");
    public static string TipNoConn(string dev) => T($"{dev} — нет связи", $"{dev} — no connection");
    public static string TipNormal(string dev, int p) => $"{dev}: {p}%";
    public static string TipUnknown(string dev) => T($"{dev} — заряд неизвестен", $"{dev} — charge unknown");
    public static string TipCharging(string dev) => T($"{dev}: на зарядке", $"{dev}: charging");
    public static string TipChargingWithLevel(string dev, int p) =>
        T($"{dev}: на зарядке (последний точный уровень {p}%)", $"{dev}: charging (last accurate level {p}%)");
    public static string LowTitle => T("Низкий заряд мыши", "Low mouse battery");
    public static string LowBody(string dev, int p, int thr) =>
        T($"{dev}: заряд {p}% (меньше {thr}%). Поставьте мышь на зарядку.",
          $"{dev}: charge {p}% (below {thr}%). Put the mouse on the charger.");
    public static string TestNotifyBody => T("Так выглядит уведомление о низком заряде.",
                                             "This is what the low battery notification looks like.");

    // ---------------- настройки ----------------

    public static string SettingsTitle => T("LogiBattery — настройки", "LogiBattery — settings");
    public static string GroupStartup => T("Автозапуск", "Startup");
    public static string AutoStartCheck => T("Запускать при старте системы", "Run at system startup");
    public static string GroupNotify => T("Уведомление о низком заряде", "Low battery notification");
    public static string NotifyCheck => T("Предупреждать, когда заряд ниже:", "Warn when charge is below:");
    public static string TestButton => T("Проверить уведомление", "Test notification");
    public static string IntervalLabel => T("Интервал опроса, сек:", "Poll interval, sec:");
    public static string LanguageLabel => T("Язык:", "Language:");
    public static string CalibButton => T("Калибровка…", "Calibration…");
    public static string SaveButton => T("Сохранить", "Save");
    public static string CancelButton => T("Отмена", "Cancel");

    // ---------------- калибровка ----------------

    public static string CalibTitle => T("LogiBattery — калибровка кривой", "LogiBattery — curve calibration");
    public static string CurrentVoltage => T("Текущее напряжение:", "Current voltage:");
    public static string Refresh => T("Обновить", "Refresh");
    public static string Reading => T("чтение…", "reading…");
    public static string Unavailable => T("недоступно", "unavailable");
    public static string EnterPercent => T("Заряд при этом напряжении, %:", "Charge at this voltage, %:");
    public static string AddPoint => T("Добавить точку", "Add point");
    public static string DeleteSelected => T("Удалить выбранную", "Delete selected");
    public static string Close => T("Закрыть", "Close");
    public static string Mv => T("мВ", "mV");
    public static string PointText(int mv, int p) => T($"{mv} мВ → {p} %", $"{mv} mV → {p} %");
    public static string NoPoints => T("Точек нет — используется встроенная кривая.",
                                       "No points — the built-in curve is used.");
    public static string OnePoint => T("Одна точка — для полноценной кривой добавьте минимум две.",
                                       "One point — add at least two for a full curve.");
    public static string PointsCount(int n) => T($"Точек: {n}. Кривая строится по ним.",
                                                 $"{n} points — the curve is built from them.");
    public static string NoVoltageMsg =>
        T("Текущее напряжение не получено. Нажмите «Обновить» (мышь должна быть включена).",
          "Current voltage is not available. Press \"Refresh\" (the mouse should be on).");

    // ---------------- прочее ----------------

    public static string AlreadyRunning => T("LogiBattery уже запущен (значок в трее).",
                                             "LogiBattery is already running (see the tray icon).");

    public static string ProbeNotFound =>
        T("Устройство не найдено.\n\nПопробуйте:\n" +
          "— разбудить мышь (подвигать/кликнуть) и запустить диагностику снова;\n" +
          "— убедиться, что приёмник Lightspeed вставлен;\n" +
          "— прислать файл probe.log для разбора.",
          "Device not found.\n\nTry:\n" +
          "— wake the mouse (move/click) and run the diagnostics again;\n" +
          "— make sure the Lightspeed receiver is plugged in;\n" +
          "— send the probe.log file for analysis.");

    public static string ProbeComboNoRead(string logPath) =>
        T($"Комбинация найдена, но заряд не прочитался.\nЛог: {logPath}",
          $"Combination found, but the charge was not read.\nLog: {logPath}");

    public static string ProbeFound(string dev, int percent, string logPath) =>
        T($"Найдено устройство: {dev}\nЗаряд: {percent}%\n\nЛог: {logPath}",
          $"Device found: {dev}\nCharge: {percent}%\n\nLog: {logPath}");
}