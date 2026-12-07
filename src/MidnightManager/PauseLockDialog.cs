using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>
    /// Asks the user to retype the lock text before nags pause. The part typed correctly turns green and the first typo
    /// turns red, so a long text stays possible to finish. Paste is off, so the text must be typed.
    /// </summary>
    sealed class PauseLockDialog : Form
    {
        const int SetRedraw = 0x000B;

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        readonly string target;
        readonly RichTextBox shown;
        readonly TextBox typed;
        readonly Label progress;
        readonly FlatButton pause;

        public PauseLockDialog(string text, string until)
        {
            target = PauseLock.Normalize(text);
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Pause nags";
            Font = Theme.Regular(9.5f);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            TopMost = true;
            KeyPreview = true;

            Controls.Add(new Label { Text = "To pause nags " + until + ", type this text exactly.", Bounds = new Rectangle(18, 16, 484, 20) });

            var frame = new Panel { BackColor = Theme.Field, Padding = new Padding(8), Bounds = new Rectangle(18, 44, 484, 150) };
            shown = new RichTextBox
            {
                ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Theme.Field, ForeColor = Theme.Muted,
                Font = Theme.Regular(10.5f), ScrollBars = RichTextBoxScrollBars.Vertical, TabStop = false, Dock = DockStyle.Fill, Text = target,
            };
            frame.Controls.Add(shown);
            Controls.Add(frame);

            typed = new TextBox
            {
                Multiline = true, ScrollBars = ScrollBars.Vertical, ShortcutsEnabled = false,
                BackColor = Theme.Field, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.Regular(10.5f), Bounds = new Rectangle(18, 206, 484, 150),
            };
            typed.TextChanged += (s, e) => Check();
            Controls.Add(typed);
            // A click on the shown text would otherwise take the focus from the box to type in.
            shown.GotFocus += (s, e) => typed.Focus();

            progress = new Label { ForeColor = Theme.Muted, Bounds = new Rectangle(18, 364, 484, 20) };
            Controls.Add(progress);

            var cancel = new FlatButton { Text = "Cancel", Bounds = new Rectangle(272, 394, 110, 36) };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            pause = new FlatButton { Text = "Pause nags", Primary = true, Font = Theme.Bold(10f), Enabled = false, Bounds = new Rectangle(392, 394, 110, 36) };
            pause.Click += (s, e) => DialogResult = DialogResult.OK;
            Controls.Add(cancel);
            Controls.Add(pause);

            ClientSize = new Size(520, 448);
            ResumeLayout(false);
            PerformLayout();
        }

        void Check()
        {
            int matched = PauseLock.Matched(target, typed.Text), length = PauseLock.Normalize(typed.Text).Length;
            bool typo = matched < length;

            SendMessage(shown.Handle, SetRedraw, IntPtr.Zero, IntPtr.Zero);
            shown.SelectAll();
            shown.SelectionColor = Theme.Muted;
            shown.SelectionBackColor = Theme.Field;
            shown.Select(0, matched);
            shown.SelectionColor = Theme.Green;
            if (typo && matched < target.Length)
            {
                shown.Select(matched, 1);
                shown.SelectionColor = Color.White;
                shown.SelectionBackColor = Theme.Red;
            }
            shown.Select(matched, 0);
            SendMessage(shown.Handle, SetRedraw, new IntPtr(1), IntPtr.Zero);
            shown.ScrollToCaret();
            shown.Invalidate();

            progress.ForeColor = typo ? Theme.Red : Theme.Muted;
            progress.Text = !typo ? matched + " of " + target.Length + " characters."
                : matched < target.Length ? "Typo at character " + (matched + 1) + ". Fix it to go on."
                : "Remove the extra text at the end.";
            pause.Enabled = PauseLock.Matches(target, typed.Text);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
            Theme.DarkScrollBars(shown.Handle);
            Theme.DarkScrollBars(typed.Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Check();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            typed.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode != Keys.Escape) return;
            e.SuppressKeyPress = true;
            DialogResult = DialogResult.Cancel;
        }
    }
}
