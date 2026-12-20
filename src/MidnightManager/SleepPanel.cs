using System;
using System.Drawing;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>
    /// The only alert of the Relentless tier: a countdown to sleep, which can offer extra time instead. It takes focus once,
    /// so it shows over an exclusive full-screen game, but it blocks nothing, so the user can switch back and save. Only
    /// the countdown, "Get time", or <see cref="Release"/> closes it, because any other close would skip the sleep.
    /// </summary>
    sealed class SleepPanel : Form
    {
        public const int CountdownSeconds = 60;

        readonly Label title, countdownText, message;
        readonly Stepper minutes;
        readonly FlatButton take;
        readonly Timer clock = new Timer { Interval = 1000 };
        int secondsLeft;
        bool done;

        public event Action<int> Taken;
        public event Action Expired;

        public bool Test { get; private set; }

        public SleepPanel()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Midnight Manager";
            Font = Theme.Regular(9.5f);
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;

            title = new Label { Font = Theme.Bold(13f), Bounds = new Rectangle(24, 20, 432, 28) };
            countdownText = new Label { Font = Theme.Bold(22f), ForeColor = Theme.TierColor(NagTier.Relentless), Bounds = new Rectangle(24, 52, 432, 50) };
            message = new Label { ForeColor = Theme.Muted, Bounds = new Rectangle(24, 108, 432, 40) };
            minutes = new Stepper
            {
                Bounds = new Rectangle(24, 160, 140, 30), Font = Theme.Bold(9.5f), Minimum = 1, Maximum = SleepDeadline.MostMinutes,
                Format = value => value + " min", Parse = Stepping.ParseMinutes,
            };
            take = new FlatButton { Text = "Get time", Primary = true, Font = Theme.Bold(10f), Bounds = new Rectangle(176, 158, 120, 34) };
            take.Click += (s, e) =>
            {
                int chosen = minutes.Value;
                Finish(Test ? null : (Action)(() => Taken?.Invoke(chosen)));
            };
            Controls.AddRange(new Control[] { title, countdownText, message, minutes, take });
            clock.Tick += (s, e) => Count();

            ClientSize = new Size(480, 214);
            ResumeLayout(false);
            PerformLayout();
        }

        public void Present(bool test, int offersLeft)
        {
            Test = test;
            title.Text = "It's " + TimeWindow.Format((int)DateTime.Now.TimeOfDay.TotalMinutes) + ". Time to sleep.";
            message.Text = (test ? "Test: the PC will not sleep. " : "")
                + (offersLeft == 0 ? "Save your work. No extra time is left tonight."
                : offersLeft == 1 ? "Save your work, or take extra time to finish up. This is the last extra time tonight."
                : "Save your work, or take extra time to finish up. You can take extra time twice tonight.");
            minutes.Visible = take.Visible = offersLeft > 0;
            minutes.Value = SleepDeadline.DefaultMinutes;
            secondsLeft = CountdownSeconds;
            ShowCountdown();
            clock.Start();
            Show();
            Foreground.Take(this);
        }

        public void Release() => Finish(null);

        void Count()
        {
            if (--secondsLeft > 0) ShowCountdown();
            else Finish(Test ? null : Expired);
        }

        void ShowCountdown() => countdownText.Text = "The PC sleeps in " + secondsLeft / 60 + ":" + (secondsLeft % 60).ToString("00");

        // Closes before the action, so a panel never waits on the screen through the sleep.
        void Finish(Action then)
        {
            done = true;
            clock.Stop();
            Close();
            then?.Invoke();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var edge = new Pen(Theme.TierColor(NagTier.Relentless), 2 * Theme.Scale))
                e.Graphics.DrawRectangle(edge, 1, 1, ClientSize.Width - 2, ClientSize.Height - 2);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Form.Close reports UserClosing too, so the flag tells the panel's own close from Alt+F4.
            if (!done && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            base.OnFormClosing(e);
        }
    }
}
