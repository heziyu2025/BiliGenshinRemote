using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class MakeIcon
{
    static void Main()
    {
        int[] sizes =
        {
            16,
            20,
            24,
            32,
            40,
            48,
            64,
            128,
            256
        };
        using (var file = new BinaryWriter(File.Create("remote.ico")))
        {
            file.Write(0x10000);
            file.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            foreach (int n in sizes)
                using (var bm = new Bitmap(n, n))
                using (var g = Graphics.FromImage(bm))
                using (var stream = new MemoryStream())
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.ScaleTransform(n / 64f, n / 64f);
                    var outline = new GraphicsPath();
                    for (int i = 0; i < 4; i++)
                        outline.AddArc(i == 0 || i == 3 ? 2 : 32, i < 2 ? 2 : 32, 30, 30, 180 + 90 * i, 90);
                    outline.CloseFigure();
                    g.FillPath(new LinearGradientBrush(new Rectangle(0, 0, 64, 64), Color.FromArgb(31, 59, 102), Color.FromArgb(15, 25, 53), 60f), outline);
                    g.FillPolygon(Brushes.White, new Point[] { new Point(20, 16), new Point(20, 49), new Point(46, 33) });
                    g.FillPolygon(new SolidBrush(Color.FromArgb(255, 93, 148)), new Point[] { new Point(46, 7), new Point(49, 16), new Point(58, 19), new Point(49, 22), new Point(46, 31), new Point(43, 22), new Point(34, 19), new Point(43, 16) });
                    bm.Save(stream, ImageFormat.Png);
                    file.Write((byte)n);
                    file.Write((byte)n);
                    file.Write((short)0);
                    file.Write((short)1);
                    file.Write((short)32);
                    file.Write((int)stream.Length);
                    file.Write(offset);
                    long here = file.BaseStream.Position;
                    file.BaseStream.Position = offset;
                    file.Write(stream.ToArray());
                    offset += (int)stream.Length;
                    file.BaseStream.Position = here;
                }
        }
    }
}
