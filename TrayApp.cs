using System.Drawing;

namespace LogiBattery;

/// <summary>
/// Основное приложение: значок в трее, фоновый опрос заряда,
/// меню по щелчку и уведомления о низком заряде.
/// </summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly NotifyIcon _tray;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _levelItem;
    private readonly AppConfig _config;
    private readonly bool _debug;
    private readonly object _ioLock = new();
    private readonly MarshalingWindow _marshal;

    private DeviceLocation? _location;
    private IntPtr _deviceHandle = IntPtr.Zero;
    private int? _lastPercent;
    private int _failCount;
    private bool _notifiedLow;
    private CancellationTokenSource? _cts;
    private string _deviceName = "Logitech G703";

    public TrayApp(bool debug)
    {
        _debug = debug;
        _config = AppConfig.Load();
        _marshal = new MarshalingWindow();

        _levelItem = new ToolStripMenuItem("Заряд: …") { Enabled = false };
        var refreshItem = new ToolStripMenuItem("Обновить");
        refreshItem.Click += OnRefreshClick;
        var settingsItem = new ToolStripMenuItem("Настройки…");
        settingsItem.Click += (_, _) => OpenSettings();
        var exitItem = new ToolStripMenuItem("Выход");
        exitItem.Click += (_, _) => ExitThread();

        _menu = new ContextMenuStrip();
        _menu.Items.AddRange(new ToolStripItem[]
        {
            _levelItem,
            new ToolStripSeparator(),
            refreshItem,
            settingsItem,
            new ToolStripSeparator(),
            exitItem,
        });

        _tray = new NotifyIcon
        {
            Text = "LogiBattery",
            ContextMenuStrip = _menu,
            Visible = true,
            Icon = BatteryIcon.Render(null, false, false),
        };

        // Левый клик по значку тоже открывает меню (правое — через ContextMenuStrip).
        // Раньше здесь был фильтр сообщений, но он перехватывал клики и по окну
        // настроек (клик приходит дескриптору дочернего контрола, а не формы).
        _tray.MouseClick += OnTrayMouseClick;

        _cts = new CancellationTokenSource();
        _ = Task.Run(() => PollLoopAsync(_cts.Token));
    }

    /// <summary>Левый клик по значку в трее — показать меню.</summary>
    private void OnTrayMouseClick(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (_menu.Visible) return;
        _menu.Show(Cursor.Position);
    }

    // ---------------- Фоновый опрос ----------------

    private async Task PollLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Run(() => ReadBatteryOnce(), ct); }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { Log($"Ошибка опроса: {ex.Message}"); }

            int interval = Math.Clamp(_config.PollIntervalSeconds, 5, 3600);
            // Если устройство не найдено — пробуем снова раньше, чтобы подхватить мышь,
            // как только она проснётся/появится (иначе ждём весь интервал опроса).
            if (_location == null) interval = Math.Min(interval, 10);
            try { await Task.Delay(interval * 1000, ct); }
            catch (OperationCanceledException) { break; }
        }
    }

    private void OnRefreshClick(object? sender, EventArgs e)
    {
        _ = Task.Run(() =>
        {
            lock (_ioLock)
            {
                _failCount = 0;
                _location = null;
                CloseDevice();
                ReadBatteryOnceCore();
            }
        });
    }

    private void ReadBatteryOnce()
    {
        lock (_ioLock)
        {
            ReadBatteryOnceCore();
        }
    }

    private void ReadBatteryOnceCore()
    {
        // Нужен ли (пере)поиск устройства?
        if (_location == null || _failCount >= 3)
            EnsureLocation();

        if (_location == null)
        {
            SetUiState(connected: false, percent: null, charging: false);
            return;
        }

        if (_deviceHandle == IntPtr.Zero)
        {
            _deviceHandle = Hidpp.Open(_location.InterfacePath);
            if (_deviceHandle == IntPtr.Zero)
            {
                Log($"Не удалось открыть {_location.InterfacePath}");
                _failCount++;
                SetUiState(connected: false, percent: _lastPercent, charging: false);
                return;
            }
        }

        var result = Hidpp.ReadVerified(_deviceHandle, _location);
        if (result == null)
        {
            _failCount++;
            Log($"Чтение не удалось (подряд {_failCount})");
            if (_failCount >= 3)
            {
                CloseDevice();
                _location = null;
            }
            SetUiState(connected: _failCount < 3, percent: _lastPercent, charging: false);
            return;
        }

        _failCount = 0;

        // Во время зарядки напряжение из 0x1001 — это напряжение зарядки (~4.2 В),
        // а не батареи, поэтому вычисленный по нему процент недостоверен (всегда 100%).
        // Ловим флаг зарядки и показываем последний точный уровень, прочитанный вне зарядки.
        bool charging = result.Value.charging && result.Value.kind == BatteryKind.Voltage;
        int? display = charging ? _config.LastKnownPercent : result.Value.percent;
        if (!charging && _config.LastKnownPercent != result.Value.percent)
        {
            _config.LastKnownPercent = result.Value.percent;
            _config.Save();
        }
        _lastPercent = display ?? _lastPercent;
        SetUiState(connected: true, percent: display, charging: charging);
        if (!charging) CheckLowBattery(result.Value.percent);
    }

    private void EnsureLocation()
    {
        // Сначала пробуем запомненное положение.
        if (_config.Device != null)
        {
            var loc = _config.Device.ToLocation();
            Log($"Проба запомненного положения: {loc.InterfacePath}");
            IntPtr h = Hidpp.Open(loc.InterfacePath);
            if (h != IntPtr.Zero)
            {
                var ok = Hidpp.ReadVerified(h, loc);
                Hidpp.Close(h);
                if (ok != null)
                {
                    _location = loc;
                    _deviceName = loc.DeviceName ?? _deviceName;
                    Log($"Запомненное положение сработало: {ok.Value.percent}%");
                    return;
                }
            }
        }

        // Полный перебор. Транскрипт всегда пишем в probe.log — это помогает разбирать
        // случаи «устройство не найдено» без включения --debug.
        Log("Запускаю полное зондирование…");
        DiagLog("=== Запущено полное зондирование ===");
        var found = Hidpp.FindLocation(DiagLog);
        if (found != null)
        {
            _location = found;
            _deviceName = found.DeviceName ?? _deviceName;
            _config.Device = CachedDevice.FromLocation(found);
            _config.Save();
            Log($"Найдено: {Describe(found)}, устройство: {found.DeviceName ?? "?"}");
            DiagLog($"Итог: найдено {Describe(found)}");
        }
        else
        {
            _location = null;
            Log("Устройство не найдено.");
            DiagLog("Итог: устройство не найдено.");
        }
    }

    private static string Describe(DeviceLocation loc) =>
        $"индекс={loc.DeviceIndex}, фича=0x{loc.FeatureId:X4}, индекс фичи={loc.FeatureIndex}, " +
        $"тип={(loc.Kind == BatteryKind.Voltage ? "напряжение" : "проценты")}";

    // ---------------- UI ----------------

    private void SetUiState(bool connected, int? percent, bool charging)
    {
        void Apply()
        {
            try
            {
                var old = _tray.Icon;
                _tray.Icon = BatteryIcon.Render(percent, connected, charging);
                old?.Dispose();

                string tip;
                if (!connected) tip = $"{_deviceName} — нет связи";
                else if (charging) tip = $"{_deviceName}: на зарядке" + (percent != null ? $" (последний точный уровень {percent}%)" : "");
                else if (percent == null) tip = $"{_deviceName} — заряд неизвестен";
                else tip = $"{_deviceName}: {percent}%";
                _tray.Text = tip;

                _levelItem.Text = !connected ? "Устройство не найдено"
                    : charging ? (percent != null ? $"Заряд: {percent}% (на зарядке)" : "Заряд неизвестен (на зарядке)")
                    : percent != null ? $"Заряд: {percent}%"
                    : "Заряд: …";
            }
            catch { /* приложение закрывается */ }
        }

        try
        {
            _marshal.InvokeIfNeeded(Apply);
        }
        catch { Apply(); }
    }

    private void CheckLowBattery(int percent)
    {
        if (!_config.NotifyLowBattery) return;
        if (percent < _config.ThresholdPercent)
        {
            if (!_notifiedLow)
            {
                _notifiedLow = true;
                _tray.ShowBalloonTip(10000, "Низкий заряд мыши",
                    $"{_deviceName}: заряд {percent}% (меньше {_config.ThresholdPercent}%)." +
                    " Поставьте мышь на зарядку или замените батарейку.",
                    ToolTipIcon.Warning);
                Log($"Показано уведомление о низком заряде: {percent}%");
            }
        }
        else
        {
            _notifiedLow = false;
        }
    }

    private void OpenSettings()
    {
        using var form = new SettingsForm(_config);
        form.TestNotificationRequested += () =>
            _tray.ShowBalloonTip(5000, "LogiBattery",
                "Так выглядит уведомление о низком заряде.", ToolTipIcon.Info);
        form.ShowDialog();
    }

    private void CloseDevice()
    {
        if (_deviceHandle != IntPtr.Zero)
        {
            Hidpp.Close(_deviceHandle);
            _deviceHandle = IntPtr.Zero;
        }
    }

    private void Log(string message)
    {
        if (!_debug) return;
        try
        {
            Directory.CreateDirectory(AppConfig.Dir);
            File.AppendAllText(AppConfig.LogPath,
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
            var fi = new FileInfo(AppConfig.LogPath);
            if (fi.Length > 1_000_000)
            {
                string[] lines = File.ReadAllLines(AppConfig.LogPath);
                File.WriteAllLines(AppConfig.LogPath, lines.TakeLast(500));
            }
        }
        catch { /* лог не критичен */ }
    }

    /// <summary>Диагностический лог зондирования — пишется всегда (не только с --debug),
    /// чтобы файл probe.log можно было разобрать при «устройство не найдено».</summary>
    private void DiagLog(string message)
    {
        try
        {
            Directory.CreateDirectory(AppConfig.Dir);
            File.AppendAllText(AppConfig.ProbeLogPath,
                $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
            var fi = new FileInfo(AppConfig.ProbeLogPath);
            if (fi.Length > 500_000)
            {
                string[] lines = File.ReadAllLines(AppConfig.ProbeLogPath);
                File.WriteAllLines(AppConfig.ProbeLogPath, lines.TakeLast(2000));
            }
        }
        catch { /* лог не критичен */ }
    }

    protected override void ExitThreadCore()
    {
        _cts?.Cancel();
        CloseDevice();
        _tray.Visible = false;
        _tray.Dispose();
        _marshal.Dispose();
        base.ExitThreadCore();
    }

    /// <summary>Скрытое окно для маршалирования вызовов из фоновых потоков в UI-поток.</summary>
    private sealed class MarshalingWindow : IDisposable
    {
        private readonly Form _form;

        public MarshalingWindow()
        {
            _form = new Form
            {
                Text = "",
                ShowInTaskbar = false,
                Visible = false,
                FormBorderStyle = FormBorderStyle.None,
            };
            // Создаём дескриптор окна заранее.
            IntPtr handle = _form.Handle;
        }

        public IntPtr Handle => _form.IsHandleCreated ? _form.Handle : IntPtr.Zero;

        public void InvokeIfNeeded(Action action)
        {
            if (_form.IsDisposed) return;
            if (_form.InvokeRequired) _form.BeginInvoke(action);
            else action();
        }

        public void Dispose()
        {
            try
            {
                if (!_form.IsDisposed)
                {
                    _form.Close();
                    _form.Dispose();
                }
            }
            catch { /* игнорируем */ }
        }
    }
}