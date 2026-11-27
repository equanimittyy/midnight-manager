using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace MidnightManager
{
    /// <summary>
    /// The app mark: a white crescent on a rounded gradient tile. tools/make_icon.py draws app.ico
    /// from the same proportions, so keep the two in step.
    /// </summary>
    static class MoonGlyph
    {
        const float Corner = 0.26f;
        const float MoonX = 0.47f, MoonY = 0.53f, MoonRadius = 0.28f;
        const float BiteX = 0.60f, BiteY = 0.40f, BiteRadius = 0.24f;

        public static void Paint(Graphics g, RectangleF area, Brush tile)
        {
            using (var shape = Theme.Rounded(area, area.Width * Corner))
                g.FillPath(tile, shape);

            // GDI+ cannot anti-alias a cut-out, so the crescent is drawn at 4x and scaled down.
            int size = Math.Max(4, (int)Math.Ceiling(area.Width * 4));
            using (var moon = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
            {
                using (var mg = Graphics.FromImage(moon))
                using (var clear = new SolidBrush(Color.Transparent))
                {
                    mg.FillEllipse(Brushes.White, Circle(size, MoonX, MoonY, MoonRadius));
                    mg.CompositingMode = CompositingMode.SourceCopy;
                    mg.FillEllipse(clear, Circle(size, BiteX, BiteY, BiteRadius));
                }
                var oldMode = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(moon, area);
                g.InterpolationMode = oldMode;
            }
        }

        static RectangleF Circle(int size, float x, float y, float radius) =>
            new RectangleF((x - radius) * size, (y - radius) * size, 2 * radius * size, 2 * radius * size);

        public static Icon MakeIcon(int size, Color from, Color to)
        {
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bitmap))
                using (var tile = new LinearGradientBrush(new RectangleF(0, 0, size, size), from, to, 45f))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Paint(g, new RectangleF(0, 0, size - 1, size - 1), tile);
                }
                return Icon.FromHandle(bitmap.GetHicon());
            }
        }
    }
}
