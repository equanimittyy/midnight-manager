using System;
using System.Drawing;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    struct CounterLook
    {
        public string CounterColor, OvertimeColor;
        public int Opacity;
        public double X, Y;
    }

    /// <summary>
    /// Edits the overtime counter while a preview of it shows on the screen and follows every change. Each tab shows the
    /// counter before or after the ideal bedtime, with the colour of that state.
    /// </summary>
    sealed class CounterEditor : Form
    {
        static readonly string[] Samples = { NagMessages.CounterText(TimeSpan.FromMinutes(42)), NagMessages.CounterText(TimeSpan.FromMinutes(-72)) };

        readonly Screen screen = Screen.FromPoint(Cursor.Position);
        readonly TabStrip tabs;
        readonly PaletteButton color;
        readonly Slider opacity;
        readonly Label opacityValue;
        readonly OvertimeCounter preview = new OvertimeCounter(editing: true);
        CounterLook look;

        public CounterEditor(CounterLook look)
        {
            this.look = look;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Edit the counter";
            Font = Theme.Regular(9.5f);
            BackColor = Theme.Card;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;

            tabs = new TabStrip("Before bedtime", "Past bedtime") { Bounds = new Rectangle(18, 18, 304, 32), Font = Theme.Bold(9f) };
            tabs.Changed += (s, e) => ShowLook();
            Controls.Add(tabs);

            Controls.Add(new Label { Text = "Colour", AutoSize = true, Location = new Point(18, 71) });
            color = new PaletteButton { Bounds = new Rectangle(96, 66, 26, 26) };
            color.Click += (s, e) =>
            {
                string hex = MainForm.PickColor(this, TabColor);
                if (hex == null) return;
                TabColor = hex;
                ShowLook();
            };
            Controls.Add(color);

            Controls.Add(new Label { Text = "Opacity", AutoSize = true, Location = new Point(18, 109) });
            opacity = new Slider { Maximum = 100, Value = look.Opacity, Bounds = new Rectangle(96, 102, 162, 30) };
            opacity.Changed += (s, e) =>
            {
                this.look.Opacity = opacity.Value;
                ShowLook();
            };
            Controls.Add(opacity);
            opacityValue = new Label
            {
                Font = Theme.Bold(10f), ForeColor = Theme.Accent, TextAlign = ContentAlignment.MiddleRight,
                Bounds = new Rectangle(264, 102, 58, 30),
            };
            Controls.Add(opacityValue);

            Controls.Add(new Label
            {
                Text = "Drag the counter on the screen to move it.",
                ForeColor = Theme.Muted, Font = Theme.Regular(8.75f), Bounds = new Rectangle(18, 144, 304, 20),
            });

            var save = new FlatButton { Text = "Save", Primary = true, Font = Theme.Bold(10f), Bounds = new Rectangle(202, 180, 120, 36) };
            save.Click += (s, e) => DialogResult = DialogResult.OK;
            var cancel = new FlatButton { Text = "Cancel", Bounds = new Rectangle(92, 180, 100, 36) };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            Controls.Add(save);
            Controls.Add(cancel);

            preview.Moved += (x, y) => (this.look.X, this.look.Y) = (x, y);

            ClientSize = new Size(340, 234);
            ResumeLayout(false);
            PerformLayout();
        }

        public CounterLook Look => look;

        string TabColor
        {
            get => tabs.Selected == 0 ? look.CounterColor : look.OvertimeColor;
            set
            {
                if (tabs.Selected == 0) look.CounterColor = value;
                else look.OvertimeColor = value;
            }
        }

        void ShowLook()
        {
            var ink = ColorTranslator.FromHtml(TabColor);
            color.Color = ink;
            opacityValue.Text = look.Opacity + " %";
            preview.Display(screen, Samples[tabs.Selected], ink, look.Opacity, look.X, look.Y);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var area = screen.WorkingArea;
            int margin = (int)(24 * Theme.Scale);
            // The bottom right corner stays clear of the counter in its default position.
            Location = new Point(area.Right - Width - margin, area.Bottom - Height - margin);
            ShowLook();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            preview.Dispose();
            base.OnFormClosed(e);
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
