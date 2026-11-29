using System;
using System.Drawing;
using System.Windows.Forms;

namespace MidnightManager
{
    /// <summary>
    /// A small badge in the top-right corner of the screen under the mouse pointer, above every window, for the whole
    /// nag window. It never takes focus and lets every click through, so it can stay on screen all night.
    /// </summary>
    sealed class OvertimeCounter : Form
    {
        const int ExTopMost = 0x8, ExTransparent = 0x20, ExToolWindow = 0x80, ExNoActivate = 0x08000000;
        const TextFormatFlags Flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

        readonly Font font = Theme.Bold(13f);
        string text = "";
        Color color;

        public OvertimeCounter()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            BackColor = Theme.Background;
            // Form.Opacity makes the window layered, and Windows lets clicks through only a layered window.
            Opacity = 0.88;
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

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
        }

        public void Display(string text, Color color)
        {
            if (text != this.text || color != this.color)
            {
                this.text = text;
                this.color = color;
                Invalidate();
            }
            var size = TextRenderer.MeasureText(text, font, Size.Empty, Flags);
            int padX = (int)(16 * Theme.Scale), padY = (int)(8 * Theme.Scale), margin = (int)(12 * Theme.Scale);
            int width = size.Width + 2 * padX, height = size.Height + 2 * padY;
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Bounds = new Rectangle(area.Right - margin - width, area.Top + margin, width, height);
            if (!Visible) Show();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            TextRenderer.DrawText(e.Graphics, text, font, ClientRectangle, color,
                Flags | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
