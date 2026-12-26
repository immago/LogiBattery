using System.Drawing;
using System.Drawing.Drawing2D;

namespace LogiBattery;

/// <summary>Рисует значок батарейки для трея в зависимости от заряда и состояния связи.</summary>
internal static class BatteryIcon
{
    public static Icon Render(int? percent, bool connected, bool charging)
    {
        // Рисуем в координатах 16x16, но с масштабом 2x — чётко и в трее при 200%.
        const int scale = 2;
        var bmp = new Bitmap(16 * scale, 16 * scale);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            g.ScaleTransform(scale, scale);

            // Контур батарейки (горизонтальной)
            var body = new Rectangle(1, 4, 12, 8);
            var cap = new Rectangle(13, 6, 2, 4);

            Color fill;
            if (!connected) fill = Color.FromArgb(120, 120, 120);
            else if (percent == null) fill = Color.FromArgb(150, 150, 150);
            else if (percent.Value <= 15) fill = Color.FromArgb(220, 60, 50);   // красный
            else if (percent.Value <= 40) fill = Color.FromArgb(240, 170, 40);  // жёлтый
            else fill = Color.FromArgb(60, 180, 90);                            // зелёный

            using (var border = new Pen(Color.FromArgb(200, 200, 200), 1f))
            {
                g.DrawRectangle(border, body);
                g.FillRectangle(border.Brush, cap);
            }

            // Заполнение пропорционально заряду
            if (connected && percent != null)
            {
                int p = Math.Clamp(percent.Value, 0, 100);
                int fillWidth = (int)Math.Round(10.0 * p / 100.0);
                if (fillWidth > 0)
                {
                    using var brush = new SolidBrush(fill);
                    g.FillRectangle(brush, body.X + 1, body.Y + 1, fillWidth, body.Height - 2);
                }
            }

            // Индикатор зарядки (молния) поверх
            if (connected && charging)
            {
                using var bolt = new SolidBrush(Color.White);
                Point[] pts = {
                    new Point(7, 4), new Point(5, 8), new Point(7, 8),
                    new Point(6, 12), new Point(10, 7), new Point(8, 7), new Point(9, 4)
                };
                g.FillPolygon(bolt, pts);
            }
        }

        IntPtr hicon = bmp.GetHicon();
        try
        {
            using var tmp = Icon.FromHandle(hicon);
            return (Icon)tmp.Clone();
        }
        finally
        {
            DestroyIcon(hicon);
            bmp.Dispose();
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);
}