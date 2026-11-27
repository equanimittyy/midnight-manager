using System;
using System.Drawing;
using System.Windows.Forms;

namespace MidnightManager
{
    /// <summary>
    /// The top rung of the nag ladder: a dark cover over the whole screen, above every window, that cannot
    /// be dismissed for a few seconds. One click always ends it after that, so it never locks the user out.
    /// </summary>
    sealed class NagOverlay : Form
    {
        const int LockSeconds = 8;

        readonly Label title = new Label { ForeColor = Color.White, Font = Theme.Bold(40f), TextAlign = ContentAlignment.BottomCenter };
        readonly Label message = new Label { ForeColor = Theme.Text, Font = Theme.Regular(16f), TextAlign = ContentAlignment.TopCenter };
        readonly FlatButton dismiss = new FlatButton { Primary = true, Font = Theme.Bold(11f) };
        readonly Timer countdown = new Timer { Interval = 1000 };
        int secondsLeft;

        public NagOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            BackColor = Theme.Background;
            Opacity = 0.94;
            Controls.Add(title);
            Controls.Add(message);
            Controls.Add(dismiss);
            dismiss.Click += (s, e) => { if (secondsLeft == 0) Close(); };
            countdown.Tick += (s, e) => Count();
        }

        public void Present(string headline, string body, Color background)
        {
            BackColor = background;
            Bounds = Screen.FromPoint(Cursor.Position).Bounds;
            title.Text = headline;
            message.Text = body;

            int width = Width, middle = Height / 2;
            title.SetBounds(0, middle - (int)(150 * Theme.Scale), width, (int)(110 * Theme.Scale));
            message.SetBounds(0, middle - (int)(30 * Theme.Scale), width, (int)(80 * Theme.Scale));
            int buttonWidth = (int)(280 * Theme.Scale), buttonHeight = (int)(48 * Theme.Scale);
            dismiss.SetBounds((width - buttonWidth) / 2, middle + (int)(70 * Theme.Scale), buttonWidth, buttonHeight);

            secondsLeft = LockSeconds + 1;
            Count();
            countdown.Start();
            Show();
            Activate();
        }

        void Count()
        {
            secondsLeft = Math.Max(0, secondsLeft - 1);
            dismiss.Enabled = secondsLeft == 0;
            dismiss.Text = secondsLeft == 0 ? "Fine. I'm going to bed." : "Wait " + secondsLeft + " s";
            if (secondsLeft == 0) countdown.Stop();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && secondsLeft > 0) e.Cancel = true;
            base.OnFormClosing(e);
        }
    }
}
