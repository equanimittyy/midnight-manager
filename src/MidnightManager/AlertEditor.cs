using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>The notification uses only the title and the body. Opacity is the cover's own, so the banner has none.</summary>
    struct AlertLook
    {
        public string Title, Body, TextColor;
        public double X, Y;
        public int Opacity, TextOpacity;
    }

    /// <summary>
    /// Edits each alert, one tab each, while the real alert shows on the screen and follows every change. The previews
    /// are separate windows from the alerts, so an alert that fires during an edit still shows. An empty box means the
    /// built-in text, which the box shows greyed out.
    /// </summary>
    sealed class AlertEditor : Form
    {
        const int SetCueBanner = 0x1501;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr window, int message, IntPtr showWhileFocused, string text);

        readonly AlertLook[] looks;
        readonly (string Title, string Body)[] hints;
        readonly Color bannerColor;
        readonly Screen screen = Screen.FromPoint(Cursor.Position);
        readonly TabStrip tabs;
        readonly TextBox title, body;
        readonly PaletteButton textColor;
        readonly Slider textOpacity, opacity;
        readonly Label textOpacityValue, opacityValue;
        readonly Control[] textRow, opacityRow;
        readonly AlertBanner banner = new AlertBanner(editing: true);
        readonly SoftCover softCover = new SoftCover(editing: true);
        readonly NagOverlay overlay = new NagOverlay(editing: true);
        bool loading;

        public AlertEditor(string caption, string[] names, AlertLook[] looks, (string Title, string Body)[] hints, Color bannerColor, int tab)
        {
            this.looks = (AlertLook[])looks.Clone();
            this.hints = hints;
            this.bannerColor = bannerColor;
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
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            KeyPreview = true;

            Controls.Add(new Label { Text = "Title", AutoSize = true, Location = new Point(18, 64) });
            Controls.Add(new Label { Text = "Message", AutoSize = true, Location = new Point(18, 126) });
            title = Field(40, 86);
            body = Field(120, 148);
            title.TextChanged += (s, e) => Edit(() => this.looks[tabs.Selected].Title = title.Text);
            body.TextChanged += (s, e) => Edit(() => this.looks[tabs.Selected].Body = body.Text);

            textColor = new PaletteButton { Bounds = new Rectangle(96, 192, 26, 26) };
            textColor.Click += (s, e) =>
            {
                string hex = MainForm.PickColor(this, this.looks[tabs.Selected].TextColor);
                if (hex == null) return;
                textColor.Color = ColorTranslator.FromHtml(hex);
                Edit(() => this.looks[tabs.Selected].TextColor = hex);
            };
            textOpacity = new Slider { Maximum = 100, Bounds = new Rectangle(130, 190, 228, 30) };
            textOpacityValue = ValueLabel(190);
            textOpacity.Changed += (s, e) =>
            {
                textOpacityValue.Text = textOpacity.Value + " %";
                Edit(() => this.looks[tabs.Selected].TextOpacity = textOpacity.Value);
            };
            textRow = new Control[] { new Label { Text = "Text", AutoSize = true, Location = new Point(18, 197) }, textColor, textOpacity, textOpacityValue };
            Controls.AddRange(textRow);

            opacity = new Slider { Maximum = 100, Bounds = new Rectangle(130, 228, 228, 30) };
            opacityValue = ValueLabel(228);
            opacity.Changed += (s, e) =>
            {
                opacityValue.Text = opacity.Value + " %";
                Edit(() => this.looks[tabs.Selected].Opacity = opacity.Value);
            };
            opacityRow = new Control[] { new Label { Text = "Cover", AutoSize = true, Location = new Point(18, 235) }, opacity, opacityValue };
            Controls.AddRange(opacityRow);

            // Added after the boxes, so the form gives first focus to the title box, not to the tabs.
            tabs = new TabStrip(names) { Bounds = new Rectangle(18, 18, 404, 32), Font = Theme.Bold(9f), Selected = tab };
            tabs.Changed += (s, e) => ShowTab();
            Controls.Add(tabs);
            Controls.Add(new Label
            {
                Text = "Leave a box empty for the built-in text. Type {time} to show the clock time. Drag the banner or the cover text on the screen to move it.",
                ForeColor = Theme.Muted, Font = Theme.Regular(8.75f), Bounds = new Rectangle(18, 270, 404, 52),
            });

            var save = new FlatButton { Text = "Save", Primary = true, Font = Theme.Bold(10f), Bounds = new Rectangle(302, 330, 120, 36) };
            save.Click += (s, e) => DialogResult = DialogResult.OK;
            var cancel = new FlatButton { Text = "Cancel", Bounds = new Rectangle(192, 330, 100, 36) };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            Controls.Add(save);
            Controls.Add(cancel);

            banner.Moved += (x, y) => (this.looks[MainForm.BannerAlert].X, this.looks[MainForm.BannerAlert].Y) = (x, y);
            softCover.Moved += (x, y) => (this.looks[MainForm.SoftCoverAlert].X, this.looks[MainForm.SoftCoverAlert].Y) = (x, y);
            overlay.Moved += (x, y) => (this.looks[MainForm.FullCoverAlert].X, this.looks[MainForm.FullCoverAlert].Y) = (x, y);

            ClientSize = new Size(440, 384);
            ResumeLayout(false);
            PerformLayout();
        }

        public AlertLook[] Looks => looks.Select(look =>
        {
            look.Title = look.Title.Trim();
            look.Body = look.Body.Trim();
            return look;
        }).ToArray();

        static Label ValueLabel(int y) => new Label
        {
            Font = Theme.Bold(10f), ForeColor = Theme.Accent, TextAlign = ContentAlignment.MiddleRight,
            Bounds = new Rectangle(364, y, 58, 30),
        };

        TextBox Field(int maxLength, int y)
        {
            var box = new TextBox
            {
                MaxLength = maxLength, Bounds = new Rectangle(18, y, 404, 28),
                BackColor = Theme.Field, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle,
            };
            Controls.Add(box);
            return box;
        }

        void Edit(Action change)
        {
            if (loading) return;
            change();
            Preview();
        }

        void ShowTab()
        {
            int tab = tabs.Selected;
            loading = true;
            title.Text = looks[tab].Title;
            body.Text = looks[tab].Body;
            SendMessage(title.Handle, SetCueBanner, new IntPtr(1), hints[tab].Title);
            SendMessage(body.Handle, SetCueBanner, new IntPtr(1), hints[tab].Body);
            foreach (var control in textRow) control.Visible = tab != MainForm.NotificationAlert;
            foreach (var control in opacityRow) control.Visible = tab == MainForm.SoftCoverAlert || tab == MainForm.FullCoverAlert;
            textColor.Color = ColorTranslator.FromHtml(looks[tab].TextColor);
            textOpacity.Value = looks[tab].TextOpacity;
            textOpacityValue.Text = textOpacity.Value + " %";
            opacity.Minimum = tab == MainForm.FullCoverAlert ? Settings.MinFullScreenOpacity : 0;
            opacity.Value = looks[tab].Opacity;
            opacityValue.Text = opacity.Value + " %";
            loading = false;
            Preview();
            // A preview shown just now went above this panel, because the window shown last goes on top of the other always-on-top windows.
            BringToFront();
            title.Focus();
        }

        void Preview()
        {
            int tab = tabs.Selected;
            var look = looks[tab];
            string headline = MainForm.OrBuiltIn(look.Title.Trim(), hints[tab].Title), message = MainForm.OrBuiltIn(look.Body.Trim(), hints[tab].Body);
            var ink = MainForm.Ink(look.TextColor, look.TextOpacity);
            if (tab == MainForm.BannerAlert) banner.ShowStill(screen, headline, message, bannerColor, ink, look.X, look.Y);
            else banner.Hide();
            if (tab == MainForm.SoftCoverAlert) softCover.ShowStill(screen, headline, message, ink, look.Opacity, look.X, look.Y);
            else softCover.Hide();
            if (tab == MainForm.FullCoverAlert) overlay.ShowStill(screen, headline, message, ink, look.Opacity, look.X, look.Y);
            else overlay.Hide();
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
            // The bottom right corner stays clear of the alerts in their default positions.
            Location = new Point(area.Right - Width - margin, area.Bottom - Height - margin);
            ShowTab();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            banner.Dispose();
            softCover.Dispose();
            overlay.Dispose();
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
