using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace MidnightManager
{
    /// <summary>
    /// The app mark: a pale crescent on a dark rounded tile, with an M over it. tools/make_icon.py draws app.ico
    /// from the same shapes and colours, so keep the two in step.
    /// </summary>
    static class MoonGlyph
    {
        public static readonly Color Tile = Color.FromArgb(27, 31, 34);
        public static readonly Color Gold = Color.FromArgb(234, 196, 108);
        static readonly Color Moon = Color.FromArgb(222, 240, 251);

        const float Corner = 0.26f;
        const float MoonX = 0.47f, MoonY = 0.53f, MoonRadius = 0.28f;
        const float BiteX = 0.60f, BiteY = 0.40f, BiteRadius = 0.24f;
        const float Gap = 0.02f;

        // Cinzel Bold "M" (SIL Open Font License) in tile units: a start point, then {x, y} lines and {cx, cy, x, y} quadratic curves.
        static readonly float[][] Letter =
        {
            new[] { 0.3460f, 0.3500f }, new[] { 0.3504f, 0.3500f }, new[] { 0.5029f, 0.6001f },
            new[] { 0.6486f, 0.3500f }, new[] { 0.6530f, 0.3500f }, new[] { 0.6947f, 0.6644f },
            new[] { 0.6972f, 0.6791f, 0.7075f, 0.6872f }, new[] { 0.7178f, 0.6953f, 0.7305f, 0.6953f }, new[] { 0.7384f, 0.6953f },
            new[] { 0.7384f, 0.7002f }, new[] { 0.5912f, 0.7002f }, new[] { 0.5912f, 0.6958f },
            new[] { 0.5986f, 0.6958f }, new[] { 0.6064f, 0.6958f, 0.6121f, 0.6892f }, new[] { 0.6177f, 0.6825f, 0.6177f, 0.6747f },
            new[] { 0.6177f, 0.6727f }, new[] { 0.5986f, 0.4971f }, new[] { 0.5069f, 0.6560f },
            new[] { 0.5022f, 0.6646f }, new[] { 0.4975f, 0.6732f, 0.4926f, 0.6857f }, new[] { 0.4877f, 0.6982f, 0.4877f, 0.7100f },
            new[] { 0.4828f, 0.7100f }, new[] { 0.3568f, 0.4981f }, new[] { 0.3377f, 0.6722f },
            new[] { 0.3377f, 0.6747f }, new[] { 0.3377f, 0.6825f, 0.3431f, 0.6892f }, new[] { 0.3484f, 0.6958f, 0.3568f, 0.6958f },
            new[] { 0.3646f, 0.6958f }, new[] { 0.3646f, 0.7002f }, new[] { 0.2616f, 0.7002f },
            new[] { 0.2616f, 0.6953f }, new[] { 0.2656f, 0.6953f }, new[] { 0.2695f, 0.6953f },
            new[] { 0.2827f, 0.6953f, 0.2930f, 0.6872f }, new[] { 0.3033f, 0.6791f, 0.3053f, 0.6644f }, new[] { 0.3460f, 0.3500f },
        };

        public static void Paint(Graphics g, RectangleF area, Brush tile, Color letter)
        {
            using (var shape = Theme.Rounded(area, area.Width * Corner))
                g.FillPath(tile, shape);

            // GDI+ cannot anti-alias a cut-out, so the mark is drawn at 4x and scaled down.
            int size = Math.Max(4, (int)Math.Ceiling(area.Width * 4));
            using (var mark = new Bitmap(size, size, PixelFormat.Format32bppPArgb))
            {
                using (var mg = Graphics.FromImage(mark))
                using (var moon = new SolidBrush(Moon))
                using (var clear = new SolidBrush(Color.Transparent))
                using (var gap = new Pen(Color.Transparent, 2 * Gap * size) { LineJoin = LineJoin.Round })
                using (var ink = new SolidBrush(letter))
                using (var outline = LetterPath(size))
                {
                    mg.FillEllipse(moon, Circle(size, MoonX, MoonY, MoonRadius));
                    mg.CompositingMode = CompositingMode.SourceCopy;
                    mg.FillEllipse(clear, Circle(size, BiteX, BiteY, BiteRadius));
                    // The gap is cut out of the moon rather than painted, so a translucent tile brush still shows through it.
                    mg.DrawPath(gap, outline);
                    mg.FillPath(ink, outline);
                }
                var oldMode = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(mark, area);
                g.InterpolationMode = oldMode;
            }
        }

        static RectangleF Circle(int size, float x, float y, float radius) =>
            new RectangleF((x - radius) * size, (y - radius) * size, 2 * radius * size, 2 * radius * size);

        static GraphicsPath LetterPath(int size)
        {
            var path = new GraphicsPath(FillMode.Winding);
            var at = new PointF(Letter[0][0] * size, Letter[0][1] * size);
            for (int i = 1; i < Letter.Length; i++)
            {
                var step = Letter[i];
                var to = new PointF(step[step.Length - 2] * size, step[step.Length - 1] * size);
                if (step.Length == 2)
                    path.AddLine(at, to);
                else
                {
                    // GDI+ draws only cubic curves; this cubic traces the quadratic exactly.
                    var control = new PointF(step[0] * size, step[1] * size);
                    path.AddBezier(at, Lerp(at, control, 2f / 3), Lerp(to, control, 2f / 3), to);
                }
                at = to;
            }
            path.CloseFigure();
            return path;
        }

        static PointF Lerp(PointF from, PointF to, float amount) =>
            new PointF(from.X + (to.X - from.X) * amount, from.Y + (to.Y - from.Y) * amount);

        public static Icon MakeIcon(int size, Color letter)
        {
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bitmap))
                using (var tile = new SolidBrush(Tile))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Paint(g, new RectangleF(0, 0, size - 1, size - 1), tile, letter);
                }
                return Icon.FromHandle(bitmap.GetHicon());
            }
        }
    }
}
