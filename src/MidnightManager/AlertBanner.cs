using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>
    /// A strip above every window. It never takes focus, even when clicked, so it cannot interrupt typing or drop a
    /// full-screen game to the desktop. It fades out by itself, or a click hides it at once.
    /// </summary>
    sealed class AlertBanner : Form
    {
        const int ExTopMost = 0x8, ExToolWindow = 0x80, ExNoActivate = 0x08000000;
        const double FullOpacity = 0.96;
        static readonly TimeSpan FadeIn = TimeSpan.FromMilliseconds(150), FadeOut = TimeSpan.FromMilliseconds(600);

        readonly Timer fade = new Timer { Interval = 25 };
        readonly Font titleFont = Theme.Bold(21f), messageFont = Theme.Regular(11f);
        string title = "", message = "";
        Color color, ink;
        DateTime shownAt;
        TimeSpan hold;
        Rectangle area;

        public event Action<double, double> Moved;

        public static TimeSpan Length(TimeSpan hold) => FadeIn + hold + FadeOut;

        public AlertBanner(bool editing = false)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            Opacity = 0;
            Size = new Size((int)(560 * Theme.Scale), (int)(104 * Theme.Scale));
            fade.Tick += (s, e) => Animate();
            if (editing)
                new PreviewDrag(this, () => Bounds, () => area, (x, y) =>
                {
                    Location = Placement.Place(Size, area, x, y);
                    Moved?.Invoke(x, y);
                });
            else
                Click += (s, e) =>
                {
                    fade.Stop();
                    Hide();
                };
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= ExTopMost | ExToolWindow | ExNoActivate;
                return parameters;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
        }

        public void Flash(string title, string message, Color color, Color ink, TimeSpan hold, double x, double y)
        {
            this.hold = hold;
            Place(Screen.FromPoint(Cursor.Position), title, message, color, ink, x, y);
            shownAt = DateTime.Now;
            Opacity = 0.05;
            if (!Visible) Show();
            fade.Start();
        }

        public void ShowStill(Screen screen, string title, string message, Color color, Color ink, double x, double y)
        {
            Place(screen, title, message, color, ink, x, y);
            Opacity = FullOpacity;
            if (!Visible) Show();
        }

        void Place(Screen screen, string title, string message, Color color, Color ink, double x, double y)
        {
            this.title = title;
            this.message = message;
            this.color = color;
            this.ink = ink;
            area = screen.WorkingArea;
            Location = Placement.Place(Size, area, x, y);
            Invalidate();
        }

        void Animate()
        {
            var age = DateTime.Now - shownAt;
            if (age < FadeIn)
            {
                Opacity = FullOpacity * age.TotalMilliseconds / FadeIn.TotalMilliseconds;
                return;
            }
            var fading = age - FadeIn - hold;
            if (fading < TimeSpan.Zero)
            {
                Opacity = FullOpacity;
                return;
            }
            double left = FullOpacity * (1 - fading.TotalMilliseconds / FadeOut.TotalMilliseconds);
            if (left > 0.02)
            {
                Opacity = left;
                return;
            }
            fade.Stop();
            Hide();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(color))
                g.FillRectangle(fill, ClientRectangle);

            float h = Height, size = h * 0.54f;
            var icon = new RectangleF(h * 0.24f, (h - size) / 2, size, size);
            using (var tile = new SolidBrush(Color.FromArgb(50, Color.White)))
                MoonGlyph.Paint(g, icon, tile, MoonGlyph.Gold);

            int x = (int)(icon.Right + h * 0.2f), width = Width - x - (int)(h * 0.2f);
            var text = Theme.Faded(ink, color);
            TextRenderer.DrawText(g, title, titleFont, new Rectangle(x, (int)(h * 0.1f), width, (int)(h * 0.4f)), text,
                TextFormatFlags.Left | TextFormatFlags.Bottom | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            // TextBoxControl hides a partly visible last line, so the ellipsis lands on the last line that fits.
            TextRenderer.DrawText(g, message, messageFont, new Rectangle(x, (int)(h * 0.52f), width, (int)(h * 0.4f)), text,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis);
        }
    }
}
