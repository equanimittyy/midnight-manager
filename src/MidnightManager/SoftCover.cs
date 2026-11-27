using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MidnightManager
{
    /// <summary>
    /// A tint over the whole screen with the text near the top. Unlike NagOverlay it never takes focus and
    /// lets every click through, so the user cannot close it and it fades out by itself. It is a per-pixel alpha
    /// layered window, because Form.Opacity would fade the text along with the tint.
    /// </summary>
    sealed class SoftCover : Form
    {
        const int ExTopMost = 0x8, ExTransparent = 0x20, ExToolWindow = 0x80, ExLayered = 0x80000, ExNoActivate = 0x08000000;
        const int UlwAlpha = 2;
        static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(150), Hold = TimeSpan.FromSeconds(8), FadeOut = TimeSpan.FromMilliseconds(600);

        readonly Timer fade = new Timer { Interval = 25 };
        DateTime shownAt;

        public static TimeSpan Length => FadeIn + Hold + FadeOut;

        public SoftCover()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            fade.Tick += (s, e) => Animate();
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= ExTopMost | ExTransparent | ExToolWindow | ExLayered | ExNoActivate;
                return parameters;
            }
        }

        public void Present(string title, string body, int opacity)
        {
            var screen = Screen.FromPoint(Cursor.Position);
            Bounds = screen.Bounds;
            using (var frame = Render(screen, title, body, opacity))
                SetFrame(frame);
            shownAt = DateTime.Now;
            if (!Visible) Show();
            fade.Start();
        }

        void Animate()
        {
            var age = DateTime.Now - shownAt;
            var fading = age - FadeIn - Hold;
            double amount = age < FadeIn ? age.TotalMilliseconds / FadeIn.TotalMilliseconds
                : fading < TimeSpan.Zero ? 1
                : 1 - fading.TotalMilliseconds / FadeOut.TotalMilliseconds;
            if (amount > 0)
            {
                SetAlpha((byte)(255 * Math.Min(1, amount)));
                return;
            }
            fade.Stop();
            Hide();
        }

        static Bitmap Render(Screen screen, string title, string body, int opacity)
        {
            var bounds = screen.Bounds;
            var frame = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(frame))
            {
                g.Clear(Color.FromArgb(opacity * 255 / 100, Theme.Background));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;

                // Below the banner, which sits at the top of the working area, so both can show at once.
                float top = screen.WorkingArea.Top - bounds.Top + 176 * Theme.Scale;
                float width = bounds.Width * 0.8f, left = (bounds.Width - width) / 2;
                top = Outlined(g, title, "Segoe UI Semibold", 30, Color.White, new RectangleF(left, top, width, bounds.Height));
                Outlined(g, body, "Segoe UI", 15, Theme.Text, new RectangleF(left, top + 10 * Theme.Scale, width, bounds.Height));
            }
            return frame;
        }

        /// <summary>
        /// Draws centred text with a dark outline, because a light tint does not darken a bright window enough for plain
        /// white text. Returns the bottom of the text.
        /// </summary>
        static float Outlined(Graphics g, string text, string family, float points, Color color, RectangleF area)
        {
            float size = points * 96 / 72 * Theme.Scale;
            using (var font = new FontFamily(family))
            using (var format = new StringFormat { Alignment = StringAlignment.Center })
            using (var path = new GraphicsPath())
            using (var edge = new Pen(Color.FromArgb(170, 0, 0, 0), size * 0.14f) { LineJoin = LineJoin.Round })
            using (var fill = new SolidBrush(color))
            {
                path.AddString(text, font, (int)FontStyle.Regular, size, area, format);
                g.DrawPath(edge, path);
                g.FillPath(fill, path);
                return path.PointCount > 0 ? path.GetBounds().Bottom : area.Top;
            }
        }

        void SetFrame(Bitmap frame)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero), memoryDc = CreateCompatibleDC(screenDc);
            IntPtr bitmap = frame.GetHbitmap(Color.FromArgb(0)), old = SelectObject(memoryDc, bitmap);
            try
            {
                var position = new Point32 { X = Left, Y = Top };
                var size = new Size32 { Width = frame.Width, Height = frame.Height };
                var origin = new Point32();
                var blend = new BlendFunction { SourceConstantAlpha = 0, AlphaFormat = 1 };
                UpdateLayeredWindow(Handle, screenDc, ref position, ref size, memoryDc, ref origin, 0, ref blend, UlwAlpha);
            }
            finally
            {
                SelectObject(memoryDc, old);
                DeleteObject(bitmap);
                DeleteDC(memoryDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        // Without a source DC, Windows keeps the last frame and changes only its overall alpha, so a fade step copies no pixels.
        void SetAlpha(byte alpha)
        {
            var blend = new BlendFunction { SourceConstantAlpha = alpha, AlphaFormat = 1 };
            UpdateLayeredWindowAlpha(Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref blend, UlwAlpha);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Point32 { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        struct Size32 { public int Width, Height; }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct BlendFunction { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll")]
        static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screenDc, ref Point32 position, ref Size32 size, IntPtr sourceDc,
            ref Point32 sourceOrigin, int colorKey, ref BlendFunction blend, int flags);

        [DllImport("user32.dll", EntryPoint = "UpdateLayeredWindow")]
        static extern bool UpdateLayeredWindowAlpha(IntPtr window, IntPtr screenDc, IntPtr position, IntPtr size, IntPtr sourceDc,
            IntPtr sourceOrigin, int colorKey, ref BlendFunction blend, int flags);

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr gdiObject);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr gdiObject);
    }
}
