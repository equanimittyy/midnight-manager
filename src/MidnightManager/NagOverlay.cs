using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>
    /// A dark cover over the whole screen, above every window, that cannot be dismissed for a few seconds. A free cover
    /// then ends with one click, or by itself, so it never locks out a user who is asleep or away. A cover with penalty
    /// words ends only when the user types them, or when <see cref="Release"/> lets it go because nags stopped. It takes
    /// focus from the app in front, because an exclusive full-screen game stays above every window until it loses focus.
    /// </summary>
    sealed class NagOverlay : Form
    {
        const int LockSeconds = 8, OpenSeconds = 10;
        const int ExNoActivate = 0x08000000;
        // Painted rather than in labels, so the text wraps exactly as it was measured for the block.
        const TextFormatFlags TextFlags = TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

        readonly Font titleFont = Theme.Bold(40f), messageFont = Theme.Regular(16f);
        readonly FlatButton dismiss = new FlatButton { Primary = true, Font = Theme.Bold(11f) };
        readonly Timer countdown = new Timer { Interval = 1000 };
        readonly bool editing;
        string title = "", message = "", penalty = "";
        TypingDialog typing;
        TaskSwitchGuard guard;
        Color ink;
        double x, y;
        Rectangle block, titleArea, messageArea;
        int secondsLeft, openSecondsLeft;

        public event Action<double, double> Moved;
        public event Action Typed;

        public bool Holding => penalty.Length > 0;

        public NagOverlay(bool editing = false)
        {
            this.editing = editing;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Theme.Background;
            Controls.Add(dismiss);
            dismiss.Click += (s, e) => { if (secondsLeft == 0) Dismiss(); };
            countdown.Tick += (s, e) => Count();
            if (editing)
                new PreviewDrag(this, () => RectangleToScreen(block), () => Bounds, (x, y) =>
                {
                    (this.x, this.y) = (x, y);
                    Arrange();
                    Moved?.Invoke(x, y);
                });
        }

        protected override bool ShowWithoutActivation => editing;

        protected override CreateParams CreateParams
        {
            get
            {
                var parameters = base.CreateParams;
                if (editing) parameters.ExStyle |= ExNoActivate;
                return parameters;
            }
        }

        public void Present(string headline, string body, Color ink, int opacity, double x, double y, string penalty)
        {
            this.penalty = penalty;
            Fill(Screen.FromPoint(Cursor.Position), headline, body, ink, opacity, x, y);
            secondsLeft = LockSeconds + 1;
            openSecondsLeft = OpenSeconds;
            Count();
            countdown.Start();
            Show();
            TakeFocus();
            if (guard == null) guard = new TaskSwitchGuard();
        }

        // Windows refuses focus to a background app, but not to a thread that shares the input queue of the window in front.
        void TakeFocus()
        {
            uint own = GetCurrentThreadId(), front = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
            bool attached = AttachThreadInput(own, front, true);
            Activate();
            if (attached) AttachThreadInput(own, front, false);
        }

        /// <summary>The button stays locked, so the preview shows the cover as it first appears, and a disabled button lets the drag through.</summary>
        public void ShowStill(Screen screen, string headline, string body, Color ink, int opacity, double x, double y)
        {
            Fill(screen, headline, body, ink, opacity, x, y);
            secondsLeft = LockSeconds + 1;
            Count();
            if (!Visible) Show();
        }

        void Fill(Screen screen, string headline, string body, Color ink, int opacity, double x, double y)
        {
            (title, message, this.ink, this.x, this.y) = (headline, body, ink, x, y);
            Opacity = opacity / 100.0;
            Bounds = screen.Bounds;
            Arrange();
        }

        void Arrange()
        {
            var wrap = new Size(Width * 4 / 5, Height);
            var titleSize = TextRenderer.MeasureText(title, titleFont, wrap, TextFlags);
            var messageSize = TextRenderer.MeasureText(message, messageFont, wrap, TextFlags);
            int margin = (int)(12 * Theme.Scale), gap = (int)(8 * Theme.Scale), buttonGap = (int)(40 * Theme.Scale);
            int buttonWidth = (int)(280 * Theme.Scale), buttonHeight = (int)(48 * Theme.Scale);
            int width = Math.Max(buttonWidth, Math.Max(titleSize.Width, messageSize.Width));
            var size = new Size(width + 2 * margin, titleSize.Height + gap + messageSize.Height + buttonGap + buttonHeight + 2 * margin);
            block = new Rectangle(Placement.Place(size, ClientRectangle, x, y), size);

            titleArea = new Rectangle(block.X + margin, block.Y + margin, width, titleSize.Height);
            messageArea = new Rectangle(titleArea.X, titleArea.Bottom + gap, width, messageSize.Height);
            dismiss.SetBounds(block.X + (block.Width - buttonWidth) / 2, messageArea.Bottom + buttonGap, buttonWidth, buttonHeight);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var text = Theme.Faded(ink, BackColor);
            TextRenderer.DrawText(e.Graphics, title, titleFont, titleArea, text, TextFlags);
            TextRenderer.DrawText(e.Graphics, message, messageFont, messageArea, text, TextFlags);
            if (editing)
                using (var edge = new Pen(Theme.Muted, Theme.Scale) { DashStyle = DashStyle.Dash })
                    e.Graphics.DrawRectangle(edge, block.X, block.Y, block.Width - 1, block.Height - 1);
        }

        void Count()
        {
            if (secondsLeft == 0)
            {
                if (!Holding && --openSecondsLeft == 0) Close();
                return;
            }
            secondsLeft--;
            dismiss.Enabled = secondsLeft == 0;
            dismiss.Text = secondsLeft > 0 ? "Wait " + secondsLeft + " s" : Holding ? "Type " + PauseLock.WordsText(PauseLock.WordCount(penalty)) + " to close" : "Close";
        }

        void Dismiss()
        {
            if (Holding)
            {
                using (typing = new TypingDialog("Close nag", "To close this nag, type these words exactly.", penalty))
                    if (typing.ShowDialog(this) == DialogResult.OK)
                    {
                        penalty = "";
                        Typed?.Invoke();
                    }
                typing = null;
                if (Holding) return;
            }
            Close();
        }

        public void Release()
        {
            penalty = "";
            secondsLeft = 0;
            // End the dialog first, so the cover never closes under its own modal loop.
            if (typing != null) typing.DialogResult = DialogResult.Cancel;
            else Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && (secondsLeft > 0 || Holding)) e.Cancel = true;
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            countdown.Stop();
            guard?.Dispose();
            base.OnFormClosed(e);
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint thread, uint targetThread, bool attach);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    }
}
