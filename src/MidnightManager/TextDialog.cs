using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MidnightManager
{
    /// <summary>Edits a title and a message. An empty box means the built-in text, which the box shows greyed out.</summary>
    sealed class TextDialog : Form
    {
        const int SetCueBanner = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr window, int message, IntPtr showWhileFocused, string text);

        readonly TextBox title, body;
        readonly string titleHint, bodyHint;

        public TextDialog(string caption, string titleText, string bodyText, string titleHint, string bodyHint)
        {
            this.titleHint = titleHint;
            this.bodyHint = bodyHint;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = caption;
            Font = Theme.Regular(9.5f);
            BackColor = Theme.Card;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            KeyPreview = true;

            Controls.Add(new Label { Text = "Title", AutoSize = true, Location = new Point(18, 18) });
            title = Field(titleText, 40, 40);
            Controls.Add(new Label { Text = "Message", AutoSize = true, Location = new Point(18, 80) });
            body = Field(bodyText, 120, 102);
            Controls.Add(new Label
            {
                Text = "Leave a box empty for the built-in text. Type {time} to show the clock time.",
                ForeColor = Theme.Muted, Font = Theme.Regular(8.75f), Bounds = new Rectangle(18, 140, 404, 36),
            });

            var save = new FlatButton { Text = "Save", Primary = true, Font = Theme.Bold(10f), Bounds = new Rectangle(302, 182, 120, 36) };
            save.Click += (s, e) => DialogResult = DialogResult.OK;
            var cancel = new FlatButton { Text = "Cancel", Bounds = new Rectangle(192, 182, 100, 36) };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            Controls.Add(save);
            Controls.Add(cancel);

            ClientSize = new Size(440, 236);
            ResumeLayout(false);
            PerformLayout();
        }

        public string TitleText => title.Text.Trim();
        public string BodyText => body.Text.Trim();

        TextBox Field(string text, int maxLength, int y)
        {
            var box = new TextBox
            {
                Text = text, MaxLength = maxLength, Bounds = new Rectangle(18, y, 404, 28),
                BackColor = Theme.Field, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle,
            };
            Controls.Add(box);
            return box;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            SendMessage(title.Handle, SetCueBanner, new IntPtr(1), titleHint);
            SendMessage(body.Handle, SetCueBanner, new IntPtr(1), bodyHint);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter) DialogResult = DialogResult.OK;
            else if (e.KeyCode == Keys.Escape) DialogResult = DialogResult.Cancel;
            else return;
            e.SuppressKeyPress = true;
        }
    }
}
