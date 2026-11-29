using System;
using System.Drawing;

namespace MidnightManager.Core
{
    /// <summary>
    /// A position is two fractions of the free space around a block: 0 is flush left or top, 1 is flush right or bottom.
    /// So a block stays fully on the screen on any monitor and for any length of text.
    /// </summary>
    public static class Placement
    {
        public static Point Place(Size block, Rectangle area, double x, double y) =>
            new Point(area.Left + Offset(area.Width - block.Width, x), area.Top + Offset(area.Height - block.Height, y));

        public static (double X, double Y) Locate(Point location, Size block, Rectangle area) =>
            (Fraction(location.X - area.Left, area.Width - block.Width), Fraction(location.Y - area.Top, area.Height - block.Height));

        static int Offset(int free, double fraction) => (int)Math.Round(Math.Max(0, free) * fraction);

        static double Fraction(int offset, int free) => Math.Max(0, Math.Min(1, (double)offset / Math.Max(1, free)));
    }
}
