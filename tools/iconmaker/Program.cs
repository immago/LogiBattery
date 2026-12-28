using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Генератор assets\LogiBattery.ico: рисует «зелёную батарейку с молнией»
// в размерах 16–256 и собирает многоуровневый ICO (PNG-записи, Windows Vista+).

string outPath = args.Length > 0 ? args[0] : @"C:\Users\Theim\Develop\LogiBattery\assets\LogiBattery.ico";
int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };

var pngs = sizes.Select(RenderPng).ToList();

Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
using (var fs = File.Create(outPath))
using (var w = new BinaryWriter(fs))
{
    w.Write((ushort)0);      // reserved
    w.Write((ushort)1);      // type: icon
    w.Write((ushort)pngs.Count);

    int offset = 6 + 16 * pngs.Count;
    for (int i = 0; i < sizes.Length; i++)
    {
        byte dim = sizes[i] >= 256 ? (byte)0 : (byte)sizes[i]; // 0 == 256
        w.Write(dim);
        w.Write(dim);
        w.Write((byte)0);    // color count
        w.Write((byte)0);    // reserved
        w.Write((ushort)1);  // planes
        w.Write((ushort)32); // bit count
        w.Write((uint)pngs[i].Length);
        w.Write((uint)offset);
        offset += pngs[i].Length;
    }
    foreach (var p in pngs) w.Write(p);
}

Console.WriteLine($"Записан {outPath} ({new FileInfo(outPath).Length} байт, {sizes.Length} изображений)");

static byte[] RenderPng(int size)
{
    using var bmp = new Bitmap(size, size);
    using var g = Graphics.FromImage(bmp);
    g.SmoothingMode = SmoothingMode.AntiAlias;
    g.Clear(Color.Transparent);
    float scale = size / 16f;
    g.ScaleTransform(scale, scale);

    // Контур батарейки в логических координатах 16x16 (как в трее).
    var body = new RectangleF(1f, 4f, 12f, 8f);
    var cap = new RectangleF(13f, 6f, 2f, 4f);

    using (var fill = new SolidBrush(Color.FromArgb(60, 180, 90)))
        g.FillRectangle(fill, body.X + 1, body.Y + 1, 10, body.Height - 2);

    using (var border = new Pen(Color.FromArgb(215, 215, 215), 1f))
    {
        g.DrawRectangle(border, body);
        g.FillRectangle(border.Brush, cap);
    }

    using (var bolt = new SolidBrush(Color.White))
    {
        PointF[] pts = { new(7f, 4f), new(5f, 8f), new(7f, 8f), new(6f, 12f), new(10f, 7f), new(8f, 7f), new(9f, 4f) };
        g.FillPolygon(bolt, pts);
    }

    using var ms = new MemoryStream();
    bmp.Save(ms, ImageFormat.Png);
    return ms.ToArray();
}