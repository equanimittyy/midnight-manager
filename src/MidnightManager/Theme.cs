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
        public static readonly Color Background = ColorTranslator.FromHtml("#0F0F0F");
        public static readonly Color Surface = ColorTranslator.FromHtml("#1A1A1A");
        public static readonly Color Raised = ColorTranslator.FromHtml("#272727");
        public static readonly Color Hover = ColorTranslator.FromHtml("#3A3A3A");
        public static readonly Color Line = ColorTranslator.FromHtml("#272727");
        public static readonly Color Track = ColorTranslator.FromHtml("#3F3F3F");
        public static readonly Color Text = ColorTranslator.FromHtml("#F1F1F1");
        public static readonly Color Muted = ColorTranslator.FromHtml("#AAAAAA");
        public static readonly Color Dim = ColorTranslator.FromHtml("#6E6E6E");
        public static readonly Color Accent = ColorTranslator.FromHtml("#F2C14E");
        public static readonly Color Violet = ColorTranslator.FromHtml("#7C5CFF");
        public static readonly Color Sky = ColorTranslator.FromHtml("#65B5F6");
        public static readonly Color Green = Color.FromArgb(52, 211, 153);
        public static readonly Color Amber = Color.FromArgb(251, 191, 36);
        public static readonly Color Orange = ColorTranslator.FromHtml("#FFA65C");
        public static readonly Color Red = ColorTranslator.FromHtml("#FF6B6B");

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

        public static void FillRound(Graphics g, RectangleF area, float radius, Color fill)
        {
            using (var path = Rounded(area, radius))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
        }

        public static void FillPill(Graphics g, RectangleF area, Color fill) => FillRound(g, area, area.Height / 2, fill);

        public static void CheckBox(Graphics g, Rectangle area, bool on, bool enabled, bool hot)
        {
            var smoothing = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float radius = area.Height * 0.25f;
            FillRound(g, area, radius, !enabled ? Raised : on ? Accent : hot ? Muted : Dim);
            if (on)
                using (var pen = new Pen(enabled ? Background : Dim, Math.Max(1.5f, area.Height * 0.14f)))
                    g.DrawLines(pen, new[]
                    {
                        new PointF(area.X + area.Width * 0.24f, area.Y + area.Height * 0.52f),
                        new PointF(area.X + area.Width * 0.42f, area.Y + area.Height * 0.70f),
                        new PointF(area.X + area.Width * 0.77f, area.Y + area.Height * 0.32f),
                    });
            else
                FillRound(g, RectangleF.Inflate(area, -1.5f, -1.5f), radius, enabled && hot ? Hover : Raised);
            g.SmoothingMode = smoothing;
        }

        public static void DrawTag(Graphics g, Rectangle area, string text, Color color, Font font)
        {
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            var size = TextRenderer.MeasureText(g, text, font, Size.Empty, flags);
            int height = Math.Min(area.Height, (int)(size.Height * 1.6f)), pad = (int)(size.Height * 0.7f);
            var tag = new Rectangle(area.Right - size.Width - 2 * pad, area.Y + (area.Height - height) / 2, size.Width + 2 * pad, height);
            FillPill(g, tag, color);
            TextRenderer.DrawText(g, text, font, tag, Background, flags | TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        const int DarkMode = 20, CaptionColor = 35;

        /// <summary>Dark title bar. Windows 10 ignores the attributes it does not know.</summary>
        public static void StyleWindow(IntPtr window)
        {
            int on = 1, caption = ColorTranslator.ToWin32(Background);
            DwmSetWindowAttribute(window, DarkMode, ref on, sizeof(int));
            DwmSetWindowAttribute(window, CaptionColor, ref caption, sizeof(int));
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        static extern int SetWindowTheme(IntPtr window, string appName, string idList);

        /// <summary>Windows before 10 version 1809 does not know the theme name and keeps light scroll bars.</summary>
        public static void DarkScrollBars(IntPtr window) => SetWindowTheme(window, "DarkMode_Explorer", null);
    }
}
