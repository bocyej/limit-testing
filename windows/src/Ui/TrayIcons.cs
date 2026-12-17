using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LimitTesting;

static class TrayIcons
{
    public static Icon Robot(bool lightTaskbar, out IntPtr handle)
    {
        var size = System.Windows.Forms.SystemInformation.SmallIconSize.Width;
        using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.ScaleTransform(size / 18f, size / 18f);
            var color = lightTaskbar ? Color.FromArgb(255, 28, 28, 30) : Color.White;
            var outline = lightTaskbar ? Color.FromArgb(153, 255, 255, 255) : Color.FromArgb(115, 0, 0, 0);
            using (var outlinePen = RoundPen(outline, 3.5f))
            {
                Draw(graphics, outlinePen);
            }
            using (var pen = RoundPen(color, 1.9f))
            {
                Draw(graphics, pen);
            }
        }
        handle = bitmap.GetHicon();
        return Icon.FromHandle(handle);
    }

    private static Pen RoundPen(Color color, float width) => new(color, width)
    {
        StartCap = LineCap.Round,
        EndCap = LineCap.Round,
        LineJoin = LineJoin.Round
    };

    private static void Draw(Graphics graphics, Pen pen)
    {
        graphics.DrawLine(pen, 6.5f, 4.5f, 6.5f, 1.6f);
        graphics.DrawLine(pen, 11.5f, 4.5f, 11.5f, 1.6f);

        var saved = graphics.Save();
        graphics.SetClip(new RectangleF(0, 0, 18, 7.1f));
        graphics.SetClip(new RectangleF(0, 10.9f, 18, 7.1f), CombineMode.Union);
        using (var head = Rounded(new RectangleF(3.5f, 4.5f, 11, 11), 2.5f))
        {
            graphics.DrawPath(pen, head);
        }
        graphics.Restore(saved);

        using (var goggle = Rounded(new RectangleF(1.5f, 7.1f, 15, 3.8f), 1f))
        {
            graphics.DrawPath(pen, goggle);
        }
        graphics.DrawLine(pen, 7f, 13.2f, 11f, 13.2f);
    }

    private static GraphicsPath Rounded(RectangleF rect, float radius)
    {
        var diameter = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
        path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
        path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }
}
