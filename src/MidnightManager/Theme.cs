using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    static class Theme
    {
        public static readonly Color Background = Color.FromArgb(7, 11, 19);
        public static readonly Color Card = Color.FromArgb(13, 19, 30);
        public static readonly Color Line = Color.FromArgb(30, 40, 55);
        public static readonly Color Field = Color.FromArgb(20, 28, 42);
        public static readonly Color FieldHover = Color.FromArgb(30, 41, 58);
        public static readonly Color Text = Color.FromArgb(232, 237, 243);
        public static readonly Color Muted = Color.FromArgb(138, 150, 167);
        public static readonly Color Dim = Color.FromArgb(86, 98, 115);
        public static readonly Color Accent = Color.FromArgb(192, 204, 218);
        public static readonly Color Violet = Color.FromArgb(168, 85, 247);
        public static readonly Color Sky = Color.FromArgb(56, 189, 248);
        public static readonly Color Green = Color.FromArgb(52, 211, 153);
        public static readonly Color Amber = Color.FromArgb(251, 191, 36);
        public static readonly Color Orange = Color.FromArgb(251, 146, 60);
        public static readonly Color Red = Color.FromArgb(248, 113, 113);

        static float scale;

        /// <summary>Screen pixels per 96-DPI pixel, for drawing that WinForms auto-scaling does not cover.</summary>
        public static float Scale
        {
            get
            {
                if (scale == 0)
                    using (var g = Graphics.FromHwnd(IntPtr.Zero))
                        scale = g.DpiX / 96f;
                return scale;
            }
        }

        public static Font Regular(float points) => new Font("Segoe UI", points);
        public static Font Bold(float points) => new Font("Segoe UI Semibold", points);

        public static Color Blend(Color from, Color to, float amount) => Color.FromArgb(
            (int)(from.R + (to.R - from.R) * amount),
            (int)(from.G + (to.G - from.G) * amount),
            (int)(from.B + (to.B - from.B) * amount));

        /// <summary>GDI text ignores alpha, so text on a solid background fades by blending into that background.</summary>
        public static Color Faded(Color ink, Color background) => Blend(background, ink, ink.A / 255f);

        public static Color WithAlpha(Color color, int alpha) => Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), color);

        public static Color TierColor(NagTier tier)
        {
            switch (tier)
            {
                case NagTier.Gentle: return Sky;
                case NagTier.Firm: return Violet;
                case NagTier.Harsh: return Orange;
                default: return Red;
            }
        }

        public static GraphicsPath Rounded(RectangleF area, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Min(2 * radius, Math.Min(area.Width, area.Height));
            if (d <= 0)
            {
                path.AddRectangle(area);
                return path;
            }
            path.AddArc(area.Left, area.Top, d, d, 180, 90);
            path.AddArc(area.Right - d, area.Top, d, d, 270, 90);
            path.AddArc(area.Right - d, area.Bottom - d, d, d, 0, 90);
            path.AddArc(area.Left, area.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void DrawPill(Graphics g, Rectangle area, string text, Color color, Font font)
        {
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            var size = TextRenderer.MeasureText(g, text, font, Size.Empty, flags);
            int height = Math.Min(area.Height, (int)(size.Height * 1.75f));
            int dot = (int)(size.Height * 0.42f), pad = (int)(size.Height * 0.7f), gap = (int)(size.Height * 0.4f);
            int width = pad + dot + gap + size.Width + pad;
            var pill = new Rectangle(area.Right - width - 1, area.Y + (area.Height - height) / 2, width, height);

            using (var shape = Rounded(pill, height / 2f))
            using (var fill = new SolidBrush(Blend(Card, color, 0.15f)))
            using (var edge = new Pen(Blend(Card, color, 0.45f)))
            {
                g.FillPath(fill, shape);
                g.DrawPath(edge, shape);
            }
            using (var brush = new SolidBrush(color))
                g.FillEllipse(brush, pill.X + pad, pill.Y + (height - dot) / 2f, dot, dot);
            TextRenderer.DrawText(g, text, font, new Rectangle(pill.X + pad + dot + gap, pill.Y, size.Width + 2, height), color,
                flags | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        const int DarkMode = 20, CornerPreference = 33, CaptionColor = 35;

        /// <summary>Dark title bar and rounded corners. Windows 10 ignores the attributes it does not know.</summary>
        public static void StyleWindow(IntPtr window)
        {
            int on = 1, round = 2, caption = ColorTranslator.ToWin32(Background);
            DwmSetWindowAttribute(window, DarkMode, ref on, sizeof(int));
            DwmSetWindowAttribute(window, CornerPreference, ref round, sizeof(int));
            DwmSetWindowAttribute(window, CaptionColor, ref caption, sizeof(int));
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr window, string appName, string idList);

        /// <summary>Windows before 10 version 1809 does not know the theme name and keeps light scroll bars.</summary>
        public static void DarkScrollBars(IntPtr window) => SetWindowTheme(window, "DarkMode_Explorer", null);
    }
}
