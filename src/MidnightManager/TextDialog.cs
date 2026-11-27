using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MidnightManager
{
    /// <summary>Edits a title and a message for each alert, one tab each. An empty box means the built-in text, which the box shows greyed out.</summary>
    sealed class TextDialog : Form
    {
        const int SetCueBanner = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr window, int message, IntPtr showWhileFocused, string text);

        readonly TextBox[] titles, bodies;
        readonly (string Title, string Body)[] hints;

        public TextDialog(string caption, string[] tabs, (string Title, string Body)[] texts, (string Title, string Body)[] hints, int tab)
        {
            this.hints = hints;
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

            Controls.Add(new Label { Text = "Title", AutoSize = true, Location = new Point(18, 64) });
            Controls.Add(new Label { Text = "Message", AutoSize = true, Location = new Point(18, 126) });
            titles = texts.Select(text => Field(text.Title, 40, 86)).ToArray();
            bodies = texts.Select(text => Field(text.Body, 120, 148)).ToArray();
            // Added after the boxes, so the form gives first focus to the shown title box, not to the tabs.
            var strip = new TabStrip(tabs) { Bounds = new Rectangle(18, 18, 404, 32), Font = Theme.Bold(9f), Selected = tab };
            strip.Changed += (s, e) => ShowTab(strip.Selected);
            Controls.Add(strip);
            ShowTab(tab);
            Controls.Add(new Label
            {
                Text = "Leave a box empty for the built-in text. Type {time} to show the clock time.",
                ForeColor = Theme.Muted, Font = Theme.Regular(8.75f), Bounds = new Rectangle(18, 186, 404, 36),
            });

            var save = new FlatButton { Text = "Save", Primary = true, Font = Theme.Bold(10f), Bounds = new Rectangle(302, 228, 120, 36) };
            save.Click += (s, e) => DialogResult = DialogResult.OK;
            var cancel = new FlatButton { Text = "Cancel", Bounds = new Rectangle(192, 228, 100, 36) };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            Controls.Add(save);
            Controls.Add(cancel);

            ClientSize = new Size(440, 282);
            ResumeLayout(false);
            PerformLayout();
        }

        public (string Title, string Body)[] Texts =>
            titles.Select((title, tab) => (title.Text.Trim(), bodies[tab].Text.Trim())).ToArray();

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

        void ShowTab(int tab)
        {
            for (int index = 0; index < titles.Length; index++) titles[index].Visible = bodies[index].Visible = index == tab;
            titles[tab].Focus();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            for (int tab = 0; tab < titles.Length; tab++)
            {
                SendMessage(titles[tab].Handle, SetCueBanner, new IntPtr(1), hints[tab].Title);
                SendMessage(bodies[tab].Handle, SetCueBanner, new IntPtr(1), hints[tab].Body);
            }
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
