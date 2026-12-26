using System.Drawing;

namespace LogiBattery;

/// <summary>
/// Окно настроек: автозапуск при старте системы и порог уведомления о низком заряде.
/// Все координаты заданы в «дизайнерских» пикселях при 96 DPI и умножаются на коэффициент
/// масштабирования экрана, поэтому окно корректно выглядит и при 100%, и при 200%.
/// </summary>
internal sealed class SettingsForm : Form
{
    private readonly AppConfig _config;
    private readonly float _s; // коэффициент масштабирования DPI

    private CheckBox _autoStartCheck = null!;
    private CheckBox _notifyCheck = null!;
    private NumericUpDown _threshold = null!;
    private NumericUpDown _interval = null!;
    private Button _testButton = null!;

    public event Action? TestNotificationRequested;

    public SettingsForm(AppConfig config)
    {
        _config = config;
        _s = GetScale();
        BuildUi();
        LoadValues();
    }

    /// <summary>Коэффициент масштабирования относительно 96 DPI.</summary>
    private static float GetScale()
    {
        try
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            float dpi = g.DpiY;
            if (dpi <= 0) dpi = 96f;
            return Math.Max(1f, dpi / 96f);
        }
        catch { return 1f; }
    }

    private Point P(int x, int y) => new((int)(x * _s), (int)(y * _s));
    private Size SZ(int w, int h) => new((int)(w * _s), (int)(h * _s));

    private void BuildUi()
    {
        // Не включаем автоматическое масштабирование WinForms — масштабируем вручную.
        AutoScaleMode = AutoScaleMode.None;

        Text = "LogiBattery — настройки";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = SZ(340, 220);
        Font = new Font("Segoe UI", 9F); // при 200% шрифт и так рисуется вдвое крупнее

        var grpStartup = new GroupBox
        {
            Text = "Автозапуск",
            Location = P(12, 8),
            Size = SZ(316, 56),
        };
        _autoStartCheck = new CheckBox
        {
            Text = "Запускать при старте системы",
            Location = P(12, 22),
            AutoSize = true,
        };
        grpStartup.Controls.Add(_autoStartCheck);

        var grpNotify = new GroupBox
        {
            Text = "Уведомление о низком заряде",
            Location = P(12, 70),
            Size = SZ(316, 84),
        };
        var notifyCheck = _notifyCheck = new CheckBox
        {
            Text = "Предупреждать, когда заряд ниже:",
            Location = P(12, 22),
            AutoSize = true,
        };
        _threshold = new NumericUpDown
        {
            Location = P(232, 20),
            Size = SZ(56, 24),
            Minimum = 1,
            Maximum = 99,
            TextAlign = HorizontalAlignment.Center,
        };
        var lblPercent = new Label
        {
            Text = "%",
            Location = P(292, 22),
            AutoSize = true,
        };
        _testButton = new Button
        {
            Text = "Проверить уведомление",
            Location = P(12, 50),
            Size = SZ(170, 26),
            UseVisualStyleBackColor = true,
        };
        _testButton.Click += (_, _) => TestNotificationRequested?.Invoke();
        grpNotify.Controls.AddRange(new Control[] { notifyCheck, _threshold, lblPercent, _testButton });

        var lblInterval = new Label
        {
            Text = "Интервал опроса, сек:",
            Location = P(14, 162),
            AutoSize = true,
        };
        _interval = new NumericUpDown
        {
            Location = P(150, 159),
            Size = SZ(60, 24),
            Minimum = 5,
            Maximum = 3600,
            TextAlign = HorizontalAlignment.Center,
        };

        var okButton = new Button
        {
            Text = "Сохранить",
            Location = P(150, 188),
            Size = SZ(84, 26),
            DialogResult = DialogResult.OK,
        };
        var cancelButton = new Button
        {
            Text = "Отмена",
            Location = P(240, 188),
            Size = SZ(84, 26),
            DialogResult = DialogResult.Cancel,
        };
        okButton.Click += (_, _) => SaveValues();

        AcceptButton = okButton;
        CancelButton = cancelButton;

        Controls.AddRange(new Control[] { grpStartup, grpNotify, lblInterval, _interval, okButton, cancelButton });
    }

    private void LoadValues()
    {
        _autoStartCheck.Checked = AppConfig.IsAutoStartEnabled();
        _notifyCheck.Checked = _config.NotifyLowBattery;
        _threshold.Value = Math.Clamp(_config.ThresholdPercent, 1, 99);
        _interval.Value = Math.Clamp(_config.PollIntervalSeconds, 5, 3600);
        _threshold.Enabled = _notifyCheck.Checked;
        _notifyCheck.CheckedChanged += (_, _) => _threshold.Enabled = _notifyCheck.Checked;
    }

    private void SaveValues()
    {
        _config.NotifyLowBattery = _notifyCheck.Checked;
        _config.ThresholdPercent = (int)_threshold.Value;
        _config.PollIntervalSeconds = (int)_interval.Value;
        _config.Save();
        AppConfig.SetAutoStart(_autoStartCheck.Checked);
    }
}