using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>
    /// A tint over the whole screen with a block of text. Unlike NagOverlay it never takes focus and lets every click
    /// through, so the user cannot close it and it fades out by itself. It is a per-pixel alpha layered window, because
    /// Form.Opacity would fade the text along with the tint.
    /// </summary>
    sealed class SoftCover : Form
    {
        const int ExTopMost = 0x8, ExTransparent = 0x20, ExToolWindow = 0x80, ExLayered = 0x80000, ExNoActivate = 0x08000000;
        const int UlwAlpha = 2;
        const float TitlePoints = 30, BodyPoints = 15;
        static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(150), Hold = TimeSpan.FromSeconds(8), FadeOut = TimeSpan.FromMilliseconds(600);

        readonly Timer fade = new Timer { Interval = 25 };
        readonly bool editing;
        DateTime shownAt;
        string title = "", body = "";
        Color ink;
        int opacity;
        double x, y;
        Rectangle block;

        public event Action<double, double> Moved;

        public static TimeSpan Length => FadeIn + Hold + FadeOut;

        public SoftCover(bool editing = false)
        {
            this.editing = editing;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            fade.Tick += (s, e) => Animate();
            if (editing)
                new PreviewDrag(this, () => RectangleToScreen(block), () => Bounds, (x, y) =>
                {
                    (this.x, this.y) = (x, y);
                    Draw(255);
                    Moved?.Invoke(x, y);
                });
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= ExTopMost | ExToolWindow | ExLayered | ExNoActivate | (editing ? 0 : ExTransparent);
                return parameters;
            }
        }

        public void Present(string title, string body, Color ink, int opacity, double x, double y)
        {
            Fill(Screen.FromPoint(Cursor.Position), title, body, ink, opacity, x, y);
            Draw(0);
            shownAt = DateTime.Now;
            if (!Visible) Show();
            fade.Start();
        }

        public void ShowStill(Screen screen, string title, string body, Color ink, int opacity, double x, double y)
        {
            Fill(screen, title, body, ink, opacity, x, y);
            Draw(255);
            if (!Visible) Show();
        }

        void Fill(Screen screen, string title, string body, Color ink, int opacity, double x, double y)
        {
            (this.title, this.body, this.ink, this.opacity, this.x, this.y) = (title, body, ink, opacity, x, y);
            Bounds = screen.Bounds;
        }

        void Draw(byte alpha)
        {
            using (var frame = Render())
                SetFrame(frame, alpha);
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

        Bitmap Render()
        {
            var frame = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(frame))
            using (var titlePath = TextPath(title, "Segoe UI Semibold", TitlePoints, 0))
            using (var bodyPath = TextPath(body, "Segoe UI", BodyPoints, titlePath.GetBounds().Bottom + 10 * Theme.Scale))
            using (var shift = new Matrix())
            {
                g.Clear(Color.FromArgb(opacity * 255 / 100, Theme.Background));
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAlias;

                // A text with no glyph outlines, such as emoji, gives an empty path, whose bounds would pull the block to the corner.
                var text = new[] { titlePath, bodyPath }.Where(path => path.PointCount > 0).Select(path => path.GetBounds())
                    .DefaultIfEmpty().Aggregate(RectangleF.Union);
                int margin = (int)(12 * Theme.Scale);
                var size = new Size((int)Math.Ceiling(text.Width) + 2 * margin, (int)Math.Ceiling(text.Height) + 2 * margin);
                block = new Rectangle(Placement.Place(size, ClientRectangle, x, y), size);
                shift.Translate(block.X + margin - text.X, block.Y + margin - text.Y);
                titlePath.Transform(shift);
                bodyPath.Transform(shift);

                // The faint fill also gives the block pixels above zero alpha, which a layered window needs to take a click.
                if (editing)
                    using (var fill = new SolidBrush(Color.FromArgb(24, Color.White)))
                    using (var edge = new Pen(Color.FromArgb(160, Color.White), Theme.Scale) { DashStyle = DashStyle.Dash })
                    {
                        g.FillRectangle(fill, block);
                        g.DrawRectangle(edge, block.X, block.Y, block.Width - 1, block.Height - 1);
                    }
                DrawText(g, titlePath, bodyPath);
            }
            return frame;
        }

        /// <summary>The text fades as one layer, because a translucent fill would show the outline under its inner edge.</summary>
        void DrawText(Graphics g, GraphicsPath titlePath, GraphicsPath bodyPath)
        {
            using (var layer = new Bitmap(block.Width, block.Height, PixelFormat.Format32bppArgb))
            using (var fade = new ImageAttributes())
            {
                using (var layerGraphics = Graphics.FromImage(layer))
                {
                    layerGraphics.SmoothingMode = SmoothingMode.AntiAlias;
                    layerGraphics.TranslateTransform(-block.X, -block.Y);
                    var solid = Color.FromArgb(255, ink);
                    Outlined(layerGraphics, titlePath, TitlePoints, solid);
                    Outlined(layerGraphics, bodyPath, BodyPoints, solid);
                }
                fade.SetColorMatrix(new ColorMatrix { Matrix33 = ink.A / 255f });
                g.DrawImage(layer, block, 0, 0, block.Width, block.Height, GraphicsUnit.Pixel, fade);
            }
        }

        GraphicsPath TextPath(string text, string family, float points, float top)
        {
            var path = new GraphicsPath();
            using (var font = new FontFamily(family))
            using (var format = new StringFormat { Alignment = StringAlignment.Center })
                path.AddString(text, font, (int)FontStyle.Regular, Pixels(points), new RectangleF(0, top, Width * 0.8f, Height), format);
            return path;
        }

        /// <summary>A dark outline, because a light tint does not darken a bright window enough for plain white text.</summary>
        static void Outlined(Graphics g, GraphicsPath path, float points, Color color)
        {
            using (var edge = new Pen(Color.FromArgb(170, 0, 0, 0), Pixels(points) * 0.14f) { LineJoin = LineJoin.Round })
            using (var fill = new SolidBrush(color))
            {
                g.DrawPath(edge, path);
                g.FillPath(fill, path);
            }
        }

        static float Pixels(float points) => points * 96 / 72 * Theme.Scale;

        void SetFrame(Bitmap frame, byte alpha)
        {
            IntPtr screenDc = GetDC(IntPtr.Zero), memoryDc = CreateCompatibleDC(screenDc);
            IntPtr bitmap = frame.GetHbitmap(Color.FromArgb(0)), old = SelectObject(memoryDc, bitmap);
            try
            {
                var position = new Point32 { X = Left, Y = Top };
                var size = new Size32 { Width = frame.Width, Height = frame.Height };
                var origin = new Point32();
                var blend = new BlendFunction { SourceConstantAlpha = alpha, AlphaFormat = 1 };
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
