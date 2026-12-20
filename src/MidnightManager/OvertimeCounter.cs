using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>
    /// One or two lines of text on the screen under the mouse pointer, above every window, for the whole nag window. It never
    /// takes focus and lets every click through, so it can stay on screen all night. The text has a dark outline,
    /// because there is no background behind it and a light window would hide light text.
    /// </summary>
    sealed class OvertimeCounter : Form
    {
        const int ExTopMost = 0x8, ExTransparent = 0x20, ExToolWindow = 0x80, ExNoActivate = 0x08000000;
        // Near black, so the antialiased edge of the dark outline blends into it without a light fringe.
        static readonly Color Key = Color.FromArgb(1, 2, 3);
        static readonly float FontPixels = 12 * 96 / 72f * Theme.Scale, Edge = FontPixels * 0.2f;
        static readonly int Pad = (int)Math.Ceiling(Edge);
        static readonly StringFormat Lines = new StringFormat(StringFormat.GenericTypographic) { Alignment = StringAlignment.Center };

        readonly bool editing;
        string text = "";
        Color color;
        GraphicsPath path = new GraphicsPath();
        Rectangle area;

        public event Action<double, double> Moved;

        public OvertimeCounter(bool editing = false)
        {
            this.editing = editing;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            if (editing)
            {
                // A colour-keyed window lets a click through every pixel of the key colour, so the preview has a solid fill to drag.
                BackColor = Theme.Background;
                new PreviewDrag(this, () => Bounds, () => area, (x, y) =>
                {
                    Location = Placement.Place(Size, area, x, y);
                    Moved?.Invoke(x, y);
                });
            }
            else
            {
                // The key makes the window layered, and Windows lets clicks through only a layered window.
                BackColor = TransparencyKey = Key;
            }
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= ExTopMost | ExToolWindow | ExNoActivate | (editing ? 0 : ExTransparent);
                return parameters;
            }
        }

        public void Display(Screen screen, string text, Color color, int opacity, double x, double y)
        {
            if (text != this.text)
            {
                this.text = text;
                path.Dispose();
                path = new GraphicsPath();
                using (var family = new FontFamily("Segoe UI Semibold"))
                    path.AddString(text, family, (int)FontStyle.Regular, FontPixels, PointF.Empty, Lines);
                Invalidate();
            }
            if (color != this.color)
            {
                this.color = color;
                Invalidate();
            }
            Opacity = opacity / 100.0;
            var bounds = path.GetBounds();
            int margin = (int)(12 * Theme.Scale);
            var size = new Size((int)Math.Ceiling(bounds.Width) + 2 * Pad, (int)Math.Ceiling(bounds.Height) + 2 * Pad);
            area = Rectangle.Inflate(screen.WorkingArea, -margin, -margin);
            Bounds = new Rectangle(Placement.Place(size, area, x, y), size);
            if (!Visible) Show();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            if (editing)
                using (var edge = new Pen(Theme.Muted, Theme.Scale) { DashStyle = DashStyle.Dash })
                    g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
            var bounds = path.GetBounds();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TranslateTransform(Pad - bounds.X, Pad - bounds.Y);
            using (var edge = new Pen(Color.Black, Edge) { LineJoin = LineJoin.Round })
            using (var fill = new SolidBrush(color))
            {
                g.DrawPath(edge, path);
                g.FillPath(fill, path);
            }
        }
    }
}
