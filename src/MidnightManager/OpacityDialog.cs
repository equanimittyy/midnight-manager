using System;
using System.Drawing;
using System.Windows.Forms;

namespace MidnightManager
{
    sealed class OpacityDialog : Form
    {
        readonly Slider slider;

        public OpacityDialog(string caption, int opacity, int minimum, int maximum)
        {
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

            Controls.Add(new Label { Text = "Opacity", AutoSize = true, Location = new Point(18, 27) });
            slider = new Slider { Minimum = minimum, Maximum = maximum, Bounds = new Rectangle(96, 20, 172, 30), Value = opacity };
            var value = new Label
            {
                Text = slider.Value + " %", Font = Theme.Bold(10f), ForeColor = Theme.Accent, TextAlign = ContentAlignment.MiddleRight,
                Bounds = new Rectangle(274, 20, 48, 30),
            };
            slider.Changed += (s, e) => value.Text = slider.Value + " %";
            Controls.Add(slider);
            Controls.Add(value);

            var save = new FlatButton { Text = "Save", Primary = true, Font = Theme.Bold(10f), Bounds = new Rectangle(202, 68, 120, 36) };
            save.Click += (s, e) => DialogResult = DialogResult.OK;
            var cancel = new FlatButton { Text = "Cancel", Bounds = new Rectangle(92, 68, 100, 36) };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            Controls.Add(save);
            Controls.Add(cancel);

            ClientSize = new Size(340, 122);
            ResumeLayout(false);
            PerformLayout();
        }

        public int Value => slider.Value;

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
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
