using System.Drawing;

namespace LogiBattery;

/// <summary>
/// Окно настроек: автозапуск при старте системы, порог уведомления о низком заряде,
/// интервал опроса и язык интерфейса. Все координаты заданы в «дизайнерских»
/// пикселях при 96 DPI и умножаются на коэффициент масштабирования экрана.
/// </summary>
internal sealed class SettingsForm : Form
{
    private readonly AppConfig _config;
    private readonly Func<int?> _readVoltage;
    private readonly float _s; // коэффициент масштабирования DPI

    private CheckBox _autoStartCheck = null!;
    private CheckBox _notifyCheck = null!;
    private NumericUpDown _threshold = null!;
    private NumericUpDown _interval = null!;
    private ComboBox _langCombo = null!;
    private Button _testButton = null!;

    /// <summary>Срабатывает после сохранения смены языка интерфейса.</summary>
    public event Action? LanguageChanged;

    /// <summary>Пользователь нажал «Проверить уведомление».</summary>
    public event Action? TestNotificationRequested;

    public SettingsForm(AppConfig config, Func<int?> readVoltage)
    {
        _config = config;
        _readVoltage = readVoltage;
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

        Text = Loc.SettingsTitle;
        Icon = BatteryIcon.Render(100, true, true); // зелёная батарейка с молнией
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = SZ(340, 220);
        Font = new Font("Segoe UI", 9F); // при 200% шрифт и так рисуется вдвое крупнее

        var grpStartup = new GroupBox
        {
            Text = Loc.GroupStartup,
            Location = P(12, 8),
            Size = SZ(316, 56),
        };
        _autoStartCheck = new CheckBox
        {
            Text = Loc.AutoStartCheck,
            Location = P(12, 22),
            AutoSize = true,
        };
        grpStartup.Controls.Add(_autoStartCheck);

        var grpNotify = new GroupBox
        {
            Text = Loc.GroupNotify,
            Location = P(12, 70),
            Size = SZ(316, 84),
        };
        _notifyCheck = new CheckBox
        {
            Text = Loc.NotifyCheck,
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
            Text = Loc.TestButton,
            Location = P(12, 50),
            Size = SZ(170, 26),
            UseVisualStyleBackColor = true,
        };
        _testButton.Click += (_, _) => TestNotificationRequested?.Invoke();
        grpNotify.Controls.AddRange(new Control[] { _notifyCheck, _threshold, lblPercent, _testButton });

        var lblInterval = new Label
        {
            Text = Loc.IntervalLabel,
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

        var lblLanguage = new Label
        {
            Text = Loc.LanguageLabel,
            Location = P(216, 162),
            AutoSize = true,
        };
        _langCombo = new ComboBox
        {
            Location = P(262, 159),
            Size = SZ(66, 24),
            DropDownStyle = ComboBoxStyle.DropDownList,
        };
        _langCombo.Items.AddRange(new object[] { "Русский", "English" });

        var calibButton = new Button
        {
            Text = Loc.CalibButton,
            Location = P(12, 186),
            Size = SZ(120, 26),
            UseVisualStyleBackColor = true,
        };
        calibButton.Click += (_, _) =>
        {
            using var calib = new CalibrationForm(_config, _readVoltage);
            calib.ShowDialog(this);
        };

        var okButton = new Button
        {
            Text = Loc.SaveButton,
            Location = P(150, 188),
            Size = SZ(84, 26),
            DialogResult = DialogResult.OK,
        };
        var cancelButton = new Button
        {
            Text = Loc.CancelButton,
            Location = P(240, 188),
            Size = SZ(84, 26),
            DialogResult = DialogResult.Cancel,
        };
        okButton.Click += (_, _) => SaveValues();

        AcceptButton = okButton;
        CancelButton = cancelButton;

        Controls.AddRange(new Control[]
        {
            grpStartup, grpNotify, lblInterval, _interval, lblLanguage, _langCombo,
            calibButton, okButton, cancelButton,
        });
    }

    private void LoadValues()
    {
        _autoStartCheck.Checked = AppConfig.IsAutoStartEnabled();
        _notifyCheck.Checked = _config.NotifyLowBattery;
        _threshold.Value = Math.Clamp(_config.ThresholdPercent, 1, 99);
        _interval.Value = Math.Clamp(_config.PollIntervalSeconds, 5, 3600);
        _langCombo.SelectedIndex = _config.Language == "en" ? 1 : 0;
        _threshold.Enabled = _notifyCheck.Checked;
        _notifyCheck.CheckedChanged += (_, _) => _threshold.Enabled = _notifyCheck.Checked;
    }

    private void SaveValues()
    {
        _config.NotifyLowBattery = _notifyCheck.Checked;
        _config.ThresholdPercent = (int)_threshold.Value;
        _config.PollIntervalSeconds = (int)_interval.Value;
        string lang = _langCombo.SelectedIndex == 1 ? "en" : "ru";
        bool langChanged = lang != _config.Language;
        _config.Language = lang;
        _config.Save();
        AppConfig.SetAutoStart(_autoStartCheck.Checked);

        if (langChanged)
        {
            Loc.Lang = lang;
            LanguageChanged?.Invoke();
        }
    }
}