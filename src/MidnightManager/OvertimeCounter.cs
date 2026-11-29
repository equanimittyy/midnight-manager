using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MidnightManager
{
    /// <summary>
    /// A line of text in the top-right corner of the screen under the mouse pointer, above every window, for the whole
    /// nag window. It never takes focus and lets every click through, so it can stay on screen all night. The text has a
    /// dark outline, because there is no background behind it and a light window would hide light text.
    /// </summary>
    sealed class OvertimeCounter : Form
    {
        const int ExTopMost = 0x8, ExTransparent = 0x20, ExToolWindow = 0x80, ExNoActivate = 0x08000000;
        // Near black, so the antialiased edge of the dark outline blends into it without a light fringe.
        static readonly Color Key = Color.FromArgb(1, 2, 3);
        static readonly float FontPixels = 10 * 96 / 72f * Theme.Scale, Edge = FontPixels * 0.2f;
        static readonly int Pad = (int)Math.Ceiling(Edge);

        string text = "";
        Color color;
        GraphicsPath path = new GraphicsPath();

        public OvertimeCounter()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            // The key makes the window layered, and Windows lets clicks through only a layered window.
            BackColor = TransparencyKey = Key;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                parameters.ExStyle |= ExTopMost | ExTransparent | ExToolWindow | ExNoActivate;
                return parameters;
            }
        }

        public void Display(string text, Color color)
        {
            if (text != this.text)
            {
                this.text = text;
                path.Dispose();
                path = new GraphicsPath();
                using (var family = new FontFamily("Segoe UI Semibold"))
                    path.AddString(text, family, (int)FontStyle.Regular, FontPixels, PointF.Empty, StringFormat.GenericTypographic);
                Invalidate();
            }
            if (color != this.color)
            {
                this.color = color;
                Invalidate();
            }
            var bounds = path.GetBounds();
            int margin = (int)(12 * Theme.Scale);
            int width = (int)Math.Ceiling(bounds.Width) + 2 * Pad, height = (int)Math.Ceiling(bounds.Height) + 2 * Pad;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Bounds = new Rectangle(area.Right - margin - width, area.Top + margin, width, height);
            if (!Visible) Show();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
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
