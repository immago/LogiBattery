using System.Drawing;

namespace LogiBattery;

/// <summary>
/// Окно калибровки кривой «напряжение → заряд»:
/// 1. показывает текущее напряжение батареи в милливольтах;
/// 2. позволяет ввести процент заряда для этого напряжения и добавить точку;
/// 3. показывает список сохранённых точек с возможностью удалить;
/// 4. кривая преобразования напряжения в проценты строится по этим точкам
///    (см. Hidpp.VoltageToPercent); если точек нет — используется встроенная кривая.
/// Координаты масштабируются вручную по DPI (как в SettingsForm).
/// </summary>
internal sealed class CalibrationForm : Form
{
    private readonly AppConfig _config;
    private readonly Func<int?> _readVoltage;
    private readonly float _s;

    private Label _mvValue = null!;
    private NumericUpDown _percent = null!;
    private ListBox _list = null!;
    private Label _hint = null!;
    private Button _addButton = null!;
    private Button _refreshButton = null!;
    private Button _deleteButton = null!;
    private int? _currentMv;

    public CalibrationForm(AppConfig config, Func<int?> readVoltage)
    {
        _config = config;
        _readVoltage = readVoltage;
        _s = GetScale();
        BuildUi();
        RefreshList();
        _ = RefreshVoltageAsync();
    }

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
        AutoScaleMode = AutoScaleMode.None;
        Text = Loc.CalibTitle;
        Icon = BatteryIcon.Render(100, true, true);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = SZ(360, 284);
        Font = new Font("Segoe UI", 9F);

        var lblMv = new Label
        {
            Text = Loc.CurrentVoltage,
            Location = P(12, 14),
            AutoSize = true,
        };
        _mvValue = new Label
        {
            Text = "…",
            Location = P(150, 14),
            AutoSize = true,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
        };
        _refreshButton = new Button
        {
            Text = Loc.Refresh,
            Location = P(240, 8),
            Size = SZ(108, 28),
            UseVisualStyleBackColor = true,
        };
        _refreshButton.Click += (_, _) => _ = RefreshVoltageAsync();

        var lblEnter = new Label
        {
            Text = Loc.EnterPercent,
            Location = P(12, 46),
            AutoSize = true,
        };
        _percent = new NumericUpDown
        {
            Location = P(190, 43),
            Size = SZ(60, 24),
            Minimum = 0,
            Maximum = 100,
            TextAlign = HorizontalAlignment.Center,
        };
        _addButton = new Button
        {
            Text = Loc.AddPoint,
            Location = P(256, 41),
            Size = SZ(92, 28),
            UseVisualStyleBackColor = true,
        };
        _addButton.Click += (_, _) => AddPoint();

        _list = new ListBox
        {
            Location = P(12, 76),
            Size = SZ(336, 140),
            IntegralHeight = false,
            HorizontalScrollbar = true,
        };

        _deleteButton = new Button
        {
            Text = Loc.DeleteSelected,
            Location = P(12, 224),
            Size = SZ(150, 28),
            UseVisualStyleBackColor = true,
            Enabled = false,
        };
        _deleteButton.Click += (_, _) => DeleteSelected();
        _list.SelectedIndexChanged += (_, _) => _deleteButton.Enabled = _list.SelectedIndex >= 0;

        var closeButton = new Button
        {
            Text = Loc.Close,
            Location = P(248, 224),
            Size = SZ(100, 28),
            UseVisualStyleBackColor = true,
        };
        closeButton.Click += (_, _) => Close();

        _hint = new Label
        {
            Text = "",
            Location = P(12, 258),
            AutoSize = true,
        };

        Controls.AddRange(new Control[]
        {
            lblMv, _mvValue, _refreshButton, lblEnter, _percent, _addButton,
            _list, _deleteButton, closeButton, _hint,
        });
    }

    private async Task RefreshVoltageAsync()
    {
        _refreshButton.Enabled = false;
        _addButton.Enabled = false;
        _mvValue.Text = Loc.Reading;
        try
        {
            int? mv = await Task.Run(_readVoltage);
            _currentMv = mv;
            _mvValue.Text = mv == null ? Loc.Unavailable : $"{mv} {Loc.Mv}";
        }
        finally
        {
            _refreshButton.Enabled = true;
            _addButton.Enabled = true;
        }
    }

    private void AddPoint()
    {
        if (_currentMv is not int mv)
        {
            MessageBox.Show(this, Loc.NoVoltageMsg, "LogiBattery",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _config.CalibPoints.Add(new CalibPoint { Millivolts = mv, Percent = (int)_percent.Value });
        _config.Save();
        RefreshList();
    }

    private void DeleteSelected()
    {
        if (_list.SelectedItem is CalibPoint p)
        {
            _config.CalibPoints.Remove(p);
            _config.Save();
            RefreshList();
        }
    }

    private void RefreshList()
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var p in _config.CalibPoints.OrderBy(p => p.Millivolts))
            _list.Items.Add(p);
        _list.EndUpdate();

        _hint.Text = _config.CalibPoints.Count switch
        {
            0 => Loc.NoPoints,
            1 => Loc.OnePoint,
            _ => Loc.PointsCount(_config.CalibPoints.Count),
        };
    }
}