using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    sealed class MainForm : Form
    {
        static readonly string DataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Midnight Manager");
        static readonly string SettingsPath = Path.Combine(DataFolder, "settings.ini");
        static readonly string NightsPath = Path.Combine(DataFolder, "nights.txt");
        // A nag siren must not go off over a sleeping user who left the PC on.
        static readonly TimeSpan AwayAfter = TimeSpan.FromMinutes(10);
        static readonly TimeSpan MicRetry = TimeSpan.FromSeconds(10);
        static readonly TimeSpan AlertGlow = TimeSpan.FromSeconds(4);
        static readonly TimeSpan FlatLimit = TimeSpan.FromSeconds(3);
        static readonly TimeSpan LoudBannerHold = TimeSpan.FromSeconds(3);
        // Windows shows a notification for 5 seconds unless the user changes it in accessibility settings.
        static readonly TimeSpan NotificationLength = TimeSpan.FromSeconds(5);
        const string CalibrationHint = "Speak at your normal volume and watch the meter. Set the marker a little above where you peak.";
        const string FlatHint = "The microphone sends pure silence. Is it muted, or blocked under Settings > Privacy & security > Microphone?";
        const string DefaultMicrophone = "Windows default microphone";
        static readonly string[] AlertNames = { "Notification", "Banner", "Soft full screen", "Full screen" };
        internal const int NotificationAlert = 0, BannerAlert = 1, SoftCoverAlert = 2, FullCoverAlert = 3;
        static readonly (string Title, string Body)[] LoudDefaults =
        {
            ("Too loud", "You have been loud for a while. People may be asleep."),
            ("Too loud", "Keep it down a little. People may be asleep."),
            ("A bit quieter", "Lower your voice a little. People nearby may be asleep."),
            ("Too loud for this hour", "You have been loud for a while. Take a breath and keep it down."),
        };
        const string ChooseFile = "Choose file…";

        Settings settings = LoadSettings();
        readonly NightLog nights = LoadNights();
        readonly MicMeter mic = new MicMeter();
        readonly LoudnessDetector detector = new LoudnessDetector();
        readonly NagScheduler nagger = new NagScheduler();
        readonly AlertBanner banner = new AlertBanner();
        readonly OvertimeCounter counter = new OvertimeCounter();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Timer clock = new Timer { Interval = 1000 };
        readonly ToolTip tips = new ToolTip();
        readonly Icon trayNormal, trayWarn, trayAlert, trayIdle;
        NagOverlay overlay;
        SoftCover softCover;

        bool paused, loading, exiting, closeHintShown, editingCounter;
        string micError;
        DateTime micStartedAt = DateTime.MinValue, lastAlert = DateTime.MinValue;
        double shownLevel, flatSeconds;

        Pill status;
        FlatButton pauseButton;
        ToolStripMenuItem pauseItem;
        Panel quietPage, bedtimePage;

        Readout levelReadout;
        SegmentBar levelBar;
        Label thresholdValue, thresholdHint, volumeValue;
        Slider threshold, volume;
        Dropdown device, loudAlert, sound;
        Toggle autostart, quietScheduled, soundToggle;
        Stepper alertAfter, alertPause, quietFrom, quietTo;
        FlatButton soundPreview;
        PaletteButton bannerColor, tierBannerColor;
        TextButton loudText, tierText, counterText;

        Readout nagReadout;
        SegmentBar nagBar;
        Label rampStart, rampEnd, nextNag;
        Toggle nagToggle, counterToggle;
        TabStrip tierTabs;
        Dropdown tierAlert, tierSound;
        FlatButton tierSoundPreview;
        Slider tierVolume;
        Stepper tierInterval;
        Label tierVolumeValue;
        Stepper nagFrom, nagBedtime, nagTo;
        Slider harshness;
        Label harshnessValue, habit;
        readonly TierRow[] tierRows = new TierRow[4];

        public MainForm()
        {
            int trayIconSize = SystemInformation.SmallIconSize.Width;
            trayNormal = MoonGlyph.MakeIcon(trayIconSize, MoonGlyph.Gold);
            trayWarn = MoonGlyph.MakeIcon(trayIconSize, Theme.Orange);
            trayAlert = MoonGlyph.MakeIcon(trayIconSize, Theme.Red);
            trayIdle = MoonGlyph.MakeIcon(trayIconSize, Theme.Muted);

            BuildWindow();
            BuildTray();
            PushToUi();
            Apply();

            mic.Level += (level, flat) => Post(() => OnLevel(level, flat));
            mic.Failed += message => Post(() => OnMicFailed(message));
            clock.Tick += (s, e) => Tick();
            clock.Start();

            // Mic and nag events marshal onto this handle, which must exist even while the window stays hidden.
            CreateHandle();
            ShowMicOff();
            Tick();
        }

        public void Post(Action action)
        {
            try { BeginInvoke(action); }
            catch (InvalidOperationException) { }
        }

        static Settings LoadSettings() => Settings.Parse(ReadLines(SettingsPath));

        void SaveSettings() => WriteLines(SettingsPath, settings.ToLines());

        static NightLog LoadNights() => NightLog.Parse(ReadLines(NightsPath));

        void SaveNights() => WriteLines(NightsPath, nights.ToLines());

        static string[] ReadLines(string path)
        {
            try { return File.Exists(path) ? File.ReadAllLines(path) : new string[0]; }
            catch (IOException) { return new string[0]; }
            catch (UnauthorizedAccessException) { return new string[0]; }
        }

        static void WriteLines(string path, IEnumerable<string> lines)
        {
            try
            {
                Directory.CreateDirectory(DataFolder);
                File.WriteAllLines(path, lines);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }


        void BuildWindow()
        {
            const int M = 20, Gap = 14, Col = 360, Right = M + Col + Gap, Top = 126;
            const int RulesHeight = 262, AlertsHeight = 238, PageHeight = RulesHeight + Gap + AlertsHeight;
            const int ButtonHeight = 42, LeftHeight = PageHeight - ButtonHeight - Gap;

            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = "Midnight Manager";
            Font = Theme.Regular(9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            DoubleBuffered = true;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

            Controls.Add(new MoonTile { Bounds = new Rectangle(M, 18, 40, 40) });
            Controls.Add(new Label { Text = "Midnight Manager", Font = Theme.Bold(17f), AutoSize = true, Location = new Point(M + 52, 12) });
            Controls.Add(new Label { Text = "Quiet nights and an earlier bedtime.", ForeColor = Theme.Muted, AutoSize = true, Location = new Point(M + 54, 44) });
            status = new Pill { Bounds = new Rectangle(Right + Col - 300, 22, 300, 32), Font = Theme.Bold(9f) };
            Controls.Add(status);

            var tabs = new TabStrip("Quiet hours", "Bedtime") { Bounds = new Rectangle(M, 76, 260, 36), Font = Theme.Bold(9.5f) };
            Controls.Add(tabs);
            var reset = new FlatButton { Text = "Reset all to default", Bounds = new Rectangle(Right + Col - 170, 76, 170, 36) };
            reset.Click += (s, e) => ResetAll();
            Controls.Add(reset);

            quietPage = new Panel { Bounds = new Rectangle(0, Top, Right + Col + M, PageHeight) };
            bedtimePage = new Panel { Bounds = quietPage.Bounds, Visible = false };
            Controls.Add(quietPage);
            Controls.Add(bedtimePage);
            tabs.Changed += (s, e) =>
            {
                quietPage.Visible = tabs.Selected == 0;
                bedtimePage.Visible = tabs.Selected == 1;
            };

            BuildQuietPage(quietPage, M, Right, Col, RulesHeight, AlertsHeight, LeftHeight, ButtonHeight, Gap);
            BuildBedtimePage(bedtimePage, M, Right, Col, RulesHeight, AlertsHeight, LeftHeight, ButtonHeight, Gap);

            pauseButton = new FlatButton { Text = "Pause", Bounds = new Rectangle(M, Top + LeftHeight + Gap, 120, ButtonHeight) };
            pauseButton.Click += (s, e) => TogglePause();
            Controls.Add(pauseButton);
            pauseButton.BringToFront();

            ClientSize = new Size(Right + Col + M, Top + PageHeight + M);
            ResumeLayout(false);
            PerformLayout();
        }

        void BuildQuietPage(Panel page, int m, int right, int col, int rulesHeight, int alertsHeight, int leftHeight, int buttonHeight, int gap)
        {
            int inner = col - 36;

            var live = new Card { Bounds = new Rectangle(m, 0, col, leftHeight) };
            page.Controls.Add(live);
            Caption(live, "LIVE LEVEL", 18, 16);
            levelReadout = new Readout { Bounds = new Rectangle(18, 32, inner, 60) };
            live.Controls.Add(levelReadout);
            levelBar = new SegmentBar { Bounds = new Rectangle(18, 100, inner, 46) };
            levelBar.ColorAt = center => center >= settings.Threshold ? Theme.Red : center >= settings.Threshold * 0.85 ? Theme.Amber : Theme.Green;
            live.Controls.Add(levelBar);

            Caption(live, "THRESHOLD", 18, 166);
            thresholdValue = ValueLabel(live, col - 18 - 60, 160, 60, 22);
            threshold = new Slider { Bounds = new Rectangle(3, 186, col - 6, 30) };
            threshold.Changed += SettingChanged;
            live.Controls.Add(threshold);
            thresholdHint = Hint(live, CalibrationHint, 18, 222, inner, 60);

            int deviceTop = leftHeight - 18 - 28 - 14 - 38;
            Divider(live, 18, deviceTop - 36, inner);
            Caption(live, "MICROPHONE", 18, deviceTop - 22);
            device = new Dropdown { Bounds = new Rectangle(18, deviceTop, inner, 38) };
            device.Opening += (s, e) => FillDevices();
            device.Changed += (s, e) =>
            {
                if (loading) return;
                settings.Device = device.SelectedIndex > 0 ? device.SelectedItem : "";
                SaveSettings();
                RestartMic();
            };
            live.Controls.Add(device);

            autostart = new Toggle { Text = "Start with Windows", Bounds = new Rectangle(18, leftHeight - 18 - 28, inner, 28) };
            autostart.Changed += (s, e) =>
            {
                if (loading) return;
                try { Autostart.Enabled = autostart.Checked; }
                catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is IOException)
                {
                    MessageBox.Show("Could not change autostart:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            live.Controls.Add(autostart);

            var test = new FlatButton { Text = "Test alert", Primary = true, Font = Theme.Bold(10f), Bounds = new Rectangle(m + 130, leftHeight + gap, col - 130, buttonHeight) };
            test.Click += (s, e) => Alert();
            page.Controls.Add(test);

            var rules = new Card { Bounds = new Rectangle(right, 0, col, rulesHeight) };
            page.Controls.Add(rules);
            Caption(rules, "RULES", 18, 16);
            Note(rules, "Alert after", 18, 46);
            alertAfter = AddStepper(rules, col - 18 - 140, 40, 140, 0, 300, 50, FormatTenths);
            alertAfter.Parse = Stepping.ParseTenths;
            alertAfter.Stops = new[] { 0, 10, 20, 30, 50, 100, 150, 200, 250, 300 };
            Note(rules, "Pause between alerts", 18, 86);
            alertPause = AddStepper(rules, col - 18 - 140, 80, 140, 0, 6000, 50, FormatTenths);
            alertPause.Parse = Stepping.ParseTenths;
            Divider(rules, 18, 128, inner);
            quietScheduled = AddToggle(rules, "Only during quiet hours", 18, 140, inner);
            quietFrom = AddStepper(rules, 18, 176, 136, 0, TimeWindow.MinutesPerDay, 30, TimeWindow.Format, wraps: true);
            rules.Controls.Add(new Label { Text = "to", ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(154, 176, inner - 272, 32) });
            quietTo = AddStepper(rules, col - 18 - 136, 176, 136, 0, TimeWindow.MinutesPerDay, 30, TimeWindow.Format, wraps: true);

            var alerts = new Card { Bounds = new Rectangle(right, rulesHeight + gap, col, alertsHeight) };
            page.Controls.Add(alerts);
            Caption(alerts, "ALERTS", 18, 16);
            Note(alerts, "Alert", 18, 62);
            loudAlert = new Dropdown { Bounds = new Rectangle(100, 56, inner - 82 - 44 - 34, 32) };
            loudAlert.Items.AddRange(AlertNames);
            loudAlert.Changed += (s, e) =>
            {
                OneCover(loudAlert.Checks, settings.SoftFullScreen);
                SettingChanged(s, e);
            };
            alerts.Controls.Add(loudAlert);
            loudText = AddTextButton(alerts, new Rectangle(col - 18 - 32 - 8 - 26, 59, 26, 26), "Edit alerts", loudAlert,
                LoudLooks, () => LoudDefaults, () => settings.BannerColor, SetLoudLooks);
            bannerColor = AddPalette(alerts, new Rectangle(col - 18 - 32, 59, 26, 26), "Banner colour.",
                () => settings.BannerColor, () => Settings.DefaultBannerColor, SetBannerColor);
            soundToggle = AddToggle(alerts, "Play sound", 18, 110, inner);

            sound = new Dropdown { Bounds = new Rectangle(18, 146, inner - 46, 36), CanRemove = index => CustomSoundAt(index, false) >= 0 };
            sound.Changed += (s, e) =>
            {
                if (loading || !TakeSoundChoice(sound, false, ref settings.SoundId, ref settings.SoundFile)) return;
                SettingChanged(s, e);
                PreviewSound();
            };
            sound.Removed += index => RemoveSound(CustomSoundAt(index, false));
            alerts.Controls.Add(sound);
            soundPreview = new FlatButton { PlayGlyph = true, Bounds = new Rectangle(col - 18 - 38, 146, 38, 36) };
            soundPreview.Click += (s, e) => PreviewSound();
            alerts.Controls.Add(soundPreview);

            Note(alerts, "Volume", 18, 197);
            volume = new Slider { Bounds = new Rectangle(100, 190, col - 18 - 100 - 50, 30) };
            volume.Changed += SettingChanged;
            volume.Released += (s, e) => PreviewSound();
            alerts.Controls.Add(volume);
            volumeValue = ValueLabel(alerts, col - 18 - 48, 190, 48, 30);
        }

        void BuildBedtimePage(Panel page, int m, int right, int col, int rulesHeight, int alertsHeight, int leftHeight, int buttonHeight, int gap)
        {
            int inner = col - 36;

            var tonight = new Card { Bounds = new Rectangle(m, 0, col, leftHeight) };
            page.Controls.Add(tonight);
            Caption(tonight, "TONIGHT", 18, 16);
            nagReadout = new Readout { Bounds = new Rectangle(18, 32, inner, 60) };
            tonight.Controls.Add(nagReadout);
            nagBar = new SegmentBar { Bounds = new Rectangle(18, 104, inner, 34) };
            nagBar.ColorAt = center => Theme.TierColor(NagLadder.TierAt(center / 100));
            tonight.Controls.Add(nagBar);
            rampStart = Note(tonight, "", 18, 146, Theme.Dim);
            rampEnd = new Label { ForeColor = Theme.Dim, TextAlign = ContentAlignment.TopRight, Bounds = new Rectangle(col - 18 - 200, 146, 200, 20) };
            tonight.Controls.Add(rampEnd);
            nextNag = new Label { Font = Theme.Regular(10f), Bounds = new Rectangle(18, 174, inner, 24) };
            tonight.Controls.Add(nextNag);

            Divider(tonight, 18, 208, inner);
            tierTabs = new TabStrip("Gentle", "Firm", "Harsh", "Relentless") { Bounds = new Rectangle(18, 220, inner, 32), Font = Theme.Bold(9f) };
            tierTabs.Changed += (s, e) => ShowTierSettings();
            tonight.Controls.Add(tierTabs);

            Note(tonight, "Every", 18, 270);
            tierInterval = AddStepper(tonight, 100, 264, 140, 1, TimeWindow.MinutesPerDay, 1, minutes => minutes + " min", changed: TierSettingChanged);
            tierInterval.Parse = Stepping.ParseMinutes;

            Note(tonight, "Alert", 18, 308);
            tierAlert = new Dropdown { Bounds = new Rectangle(100, 302, inner - 82 - 44 - 34, 32) };
            tierAlert.Items.AddRange(AlertNames);
            tierAlert.Changed += TierSettingChanged;
            tonight.Controls.Add(tierAlert);
            tierText = AddTextButton(tonight, new Rectangle(col - 18 - 32 - 8 - 26, 305, 26, 26), "Edit the nags of this tier", tierAlert,
                source => TierLooks(source, tierTabs.Selected), () => TierDefaults((NagTier)tierTabs.Selected),
                () => settings.NagBannerColors[tierTabs.Selected], SetTierLooks);
            tierBannerColor = AddPalette(tonight, new Rectangle(col - 18 - 32, 305, 26, 26), "Banner colour for this tier.",
                () => settings.NagBannerColors[tierTabs.Selected], () => Settings.DefaultNagBannerColor((NagTier)tierTabs.Selected), SetTierBannerColor);

            Note(tonight, "Sound", 18, 346);
            tierSound = new Dropdown { Bounds = new Rectangle(100, 340, inner - 82 - 44, 32), CanRemove = index => CustomSoundAt(index, true) >= 0 };
            tierSound.Changed += (s, e) =>
            {
                int tier = tierTabs.Selected;
                if (loading || !TakeSoundChoice(tierSound, true, ref settings.NagSounds[tier], ref settings.NagSoundFiles[tier])) return;
                TierSettingChanged(s, e);
                PreviewTierSound();
            };
            tierSound.Removed += index => RemoveSound(CustomSoundAt(index, true));
            tonight.Controls.Add(tierSound);
            tierSoundPreview = new FlatButton { PlayGlyph = true, Bounds = new Rectangle(col - 18 - 38, 340, 38, 32) };
            tierSoundPreview.Click += (s, e) => PreviewTierSound();
            tonight.Controls.Add(tierSoundPreview);

            Note(tonight, "Volume", 18, 385);
            tierVolume = new Slider { Bounds = new Rectangle(96, 378, col - 18 - 96 - 50, 30) };
            tierVolume.Changed += TierSettingChanged;
            tierVolume.Released += (s, e) => PreviewTierSound();
            tonight.Controls.Add(tierVolume);
            tierVolumeValue = ValueLabel(tonight, col - 18 - 48, 378, 48, 30);

            var test = new FlatButton { Text = "Test nag", Primary = true, Font = Theme.Bold(10f), Bounds = new Rectangle(m + 130, leftHeight + gap, col - 130, buttonHeight) };
            test.Click += (s, e) => Nag(nagger.IsActive(DateTime.Now) ? NagLadder.TierAt(nagger.IntensityAt(DateTime.Now)) : NagTier.Gentle, DateTime.Now);
            page.Controls.Add(test);

            var schedule = new Card { Bounds = new Rectangle(right, 0, col, rulesHeight) };
            page.Controls.Add(schedule);
            Caption(schedule, "SCHEDULE", 18, 16);
            nagToggle = AddToggle(schedule, "Nag me to go to bed", 120, 9, col - 18 - 120);
            // Added before the switch, so it sits on top of its row, just left of the 40 px switch at its right end.
            counterText = new TextButton { Bounds = new Rectangle(col - 18 - 40 - 8 - 26, 42, 26, 26) };
            counterText.Click += (s, e) => EditCounter();
            tips.SetToolTip(counterText, "Edit the counter: colours, opacity, and position. Right-click to reset them.");
            AddResetMenu(counterText, () => !CounterLookOf(settings).Equals(CounterLookOf(new Settings())), () => SetCounterLook(CounterLookOf(new Settings())));
            schedule.Controls.Add(counterText);
            counterToggle = AddToggle(schedule, "Overtime counter", 120, 41, col - 18 - 120);
            tips.SetToolTip(counterToggle, "A counter on the screen, in the top-right corner by default: the time until your ideal bedtime, then the time past it.");
            Divider(schedule, 18, 84, inner);
            Note(schedule, "Start nagging", 18, 102);
            nagFrom = AddStepper(schedule, col - 18 - 140, 96, 140, 0, TimeWindow.MinutesPerDay, 15, TimeWindow.Format, wraps: true);
            Note(schedule, "Ideal bedtime", 18, 142);
            nagBedtime = AddStepper(schedule, col - 18 - 140, 136, 140, 0, TimeWindow.MinutesPerDay, 15, TimeWindow.Format, wraps: true);
            Note(schedule, "Stop nagging at", 18, 182);
            nagTo = AddStepper(schedule, col - 18 - 140, 176, 140, 0, TimeWindow.MinutesPerDay, 15, TimeWindow.Format, wraps: true);
            Note(schedule, "Harshness", 18, 224);
            harshness = new Slider { Bounds = new Rectangle(100, 217, col - 18 - 100 - 50, 30) };
            harshness.Changed += SettingChanged;
            schedule.Controls.Add(harshness);
            harshnessValue = ValueLabel(schedule, col - 18 - 48, 217, 48, 30);
            tips.SetToolTip(harshness, "How much a late night speeds up the nags on the nights after it.");

            var ladder = new Card { Bounds = new Rectangle(right, rulesHeight + gap, col, alertsHeight) };
            page.Controls.Add(ladder);
            Caption(ladder, "LADDER", 18, 16);
            habit = new Label
            {
                ForeColor = Theme.Muted, Font = Theme.Regular(8.75f), TextAlign = ContentAlignment.MiddleRight, Cursor = Cursors.Hand,
                Bounds = new Rectangle(90, 12, col - 18 - 90, 20),
            };
            habit.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowHistory(); };
            tips.SetToolTip(habit, "Your last 2 weeks at the PC, which set how fast the nags climb after your ideal bedtime. Click to see each night, or right-click to clear the history.");
            AddResetMenu(habit, () => nights.ToLines().Any(), () => ClearHistory(this), "Clear history");
            ladder.Controls.Add(habit);
            for (int i = 0; i < tierRows.Length; i++)
            {
                var tier = (NagTier)i;
                int top = 40 + i * 46;
                tierRows[i] = new TierRow { Bounds = new Rectangle(14, top, inner - 42, 42), Cursor = Cursors.Hand };
                tierRows[i].Click += (s, e) => tierTabs.Selected = (int)tier;
                ladder.Controls.Add(tierRows[i]);
                var preview = new FlatButton { PlayGlyph = true, Bounds = new Rectangle(col - 18 - 38, top + 4, 38, 34) };
                preview.Click += (s, e) => Nag(tier, DateTime.Now);
                ladder.Controls.Add(preview);
            }
        }

        PaletteButton AddPalette(Control parent, Rectangle bounds, string tip, Func<string> current, Func<string> fallback, Action<string> choose)
        {
            var palette = new PaletteButton { Bounds = bounds };
            palette.Click += (s, e) =>
            {
                string hex = PickColor(this, current());
                if (hex != null) choose(hex);
            };
            tips.SetToolTip(palette, tip + " Right-click to reset it.");
            AddResetMenu(palette, () => !string.Equals(current(), fallback(), StringComparison.OrdinalIgnoreCase), () => choose(fallback()));
            parent.Controls.Add(palette);
            return palette;
        }

        internal static string PickColor(IWin32Window owner, string current)
        {
            using (var dialog = new ColorDialog { Color = ColorTranslator.FromHtml(current), FullOpen = true })
                return dialog.ShowDialog(owner) == DialogResult.OK
                    ? "#" + dialog.Color.R.ToString("X2") + dialog.Color.G.ToString("X2") + dialog.Color.B.ToString("X2")
                    : null;
        }

        /// <summary>The looks are in <see cref="AlertNames"/> order and read from the given settings, so a fresh Settings gives the defaults.</summary>
        TextButton AddTextButton(Control parent, Rectangle bounds, string caption, Dropdown alerts, Func<Settings, AlertLook[]> looks,
            Func<(string Title, string Body)[]> hints, Func<string> bannerColor, Action<AlertLook[]> choose)
        {
            var button = new TextButton { Bounds = bounds };
            button.Click += (s, e) =>
            {
                using (var editor = new AlertEditor(caption, AlertNames, looks(settings), hints(), ColorTranslator.FromHtml(bannerColor()), Array.IndexOf(alerts.Checks, true)))
                    if (editor.ShowDialog(this) == DialogResult.OK) choose(editor.Looks);
            };
            tips.SetToolTip(button, caption + ": text, colour, position, and opacity. Right-click to reset them.");
            AddResetMenu(button, () => !looks(settings).SequenceEqual(looks(new Settings())), () => choose(looks(new Settings())));
            parent.Controls.Add(button);
            return button;
        }

        void AddResetMenu(Control target, Func<bool> changed, Action reset, string text = "Reset to default")
        {
            var item = new ToolStripMenuItem(text, null, (s, e) => reset()) { Padding = new Padding(4, 5, 4, 5) };
            target.ContextMenuStrip = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false, Font = Theme.Regular(9.5f) };
            target.ContextMenuStrip.Items.Add(item);
            target.ContextMenuStrip.Opening += (s, e) => item.Enabled = changed();
        }

        static void Caption(Control parent, string text, int x, int y)
        {
            parent.Controls.Add(new Label { Text = text, Font = Theme.Bold(7.5f), ForeColor = Theme.Dim, AutoSize = true, Location = new Point(x, y) });
        }

        static Label Note(Control parent, string text, int x, int y, Color? color = null)
        {
            var label = new Label { Text = text, ForeColor = color ?? Theme.Text, AutoSize = true, Location = new Point(x, y) };
            parent.Controls.Add(label);
            return label;
        }

        static Label Hint(Control parent, string text, int x, int y, int width, int height)
        {
            var label = new Label { Text = text, ForeColor = Theme.Muted, Font = Theme.Regular(8.75f), Bounds = new Rectangle(x, y, width, height) };
            parent.Controls.Add(label);
            return label;
        }

        static void Divider(Control parent, int x, int y, int width)
        {
            parent.Controls.Add(new Label { BackColor = Theme.Line, Bounds = new Rectangle(x, y, width, 1) });
        }

        static Label ValueLabel(Control parent, int x, int y, int width, int height)
        {
            var label = new Label { Font = Theme.Bold(10f), ForeColor = Theme.Accent, TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(x, y, width, height) };
            parent.Controls.Add(label);
            return label;
        }

        Toggle AddToggle(Control parent, string text, int x, int y, int width)
        {
            var toggle = new Toggle { Text = text, Bounds = new Rectangle(x, y, width, 28) };
            toggle.Changed += SettingChanged;
            parent.Controls.Add(toggle);
            return toggle;
        }

        Stepper AddStepper(Control parent, int x, int y, int width, int min, int max, int step, Func<int, string> format, bool wraps = false,
            EventHandler changed = null)
        {
            var stepper = new Stepper
            {
                Bounds = new Rectangle(x, y, width, 32), Font = Theme.Bold(9.5f),
                Minimum = min, Maximum = max, Step = step, Format = format, Wraps = wraps,
            };
            stepper.Changed += changed ?? SettingChanged;
            parent.Controls.Add(stepper);
            return stepper;
        }

        static string FormatTenths(int tenths) => (tenths / 10.0).ToString("0.#") + " sec";


        void BuildTray()
        {
            var menu = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false, Font = Theme.Regular(9.5f) };
            menu.Items.Add(new ToolStripMenuItem("Open", null, (s, e) => ShowWindow()) { Padding = new Padding(4, 5, 4, 5) });
            pauseItem = new ToolStripMenuItem("Pause", null, (s, e) => TogglePause()) { Padding = new Padding(4, 5, 4, 5) };
            menu.Items.Add(pauseItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Quit", null, (s, e) => Quit()) { Padding = new Padding(4, 5, 4, 5) });

            tray.ContextMenuStrip = menu;
            tray.Icon = trayNormal;
            tray.Text = Text;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
            tray.Visible = true;
        }


        void PushToUi()
        {
            loading = true;
            threshold.Value = settings.Threshold;
            alertAfter.Value = (int)Math.Round(settings.AlertAfterSeconds * 10);
            alertPause.Value = (int)Math.Round(settings.AlertPauseSeconds * 10);
            quietScheduled.Checked = settings.QuietScheduled;
            quietFrom.Value = settings.QuietFrom;
            quietTo.Value = settings.QuietTo;
            loudAlert.Checks = new[] { settings.Notification, settings.Banner, settings.SoftFullScreen, settings.FullScreen };
            soundToggle.Checked = settings.Sound;
            ShowSound(sound, false, settings.SoundId, settings.SoundFile);
            volume.Value = settings.Volume;
            nagToggle.Checked = settings.Nag;
            nagFrom.Value = settings.NagFrom;
            nagBedtime.Value = settings.NagBedtime;
            nagTo.Value = settings.NagTo;
            harshness.Value = settings.NagHarshness;
            counterToggle.Checked = settings.NagCounter;
            autostart.Checked = Autostart.Enabled;
            loading = false;
            FillDevices();
            ShowTierSettings();
        }

        void PullFromUi()
        {
            settings.Threshold = threshold.Value;
            settings.AlertAfterSeconds = alertAfter.Value / 10.0;
            settings.AlertPauseSeconds = alertPause.Value / 10.0;
            settings.QuietScheduled = quietScheduled.Checked;
            settings.QuietFrom = quietFrom.Value;
            settings.QuietTo = quietTo.Value;
            settings.Notification = loudAlert.Checks[0];
            settings.Banner = loudAlert.Checks[1];
            settings.SoftFullScreen = loudAlert.Checks[SoftCoverAlert];
            settings.FullScreen = loudAlert.Checks[FullCoverAlert];
            settings.Sound = soundToggle.Checked;
            settings.Volume = volume.Value;
            settings.Nag = nagToggle.Checked;
            settings.NagFrom = nagFrom.Value;
            settings.NagBedtime = nagBedtime.Value;
            settings.NagTo = nagTo.Value;
            settings.NagHarshness = harshness.Value;
            settings.NagCounter = counterToggle.Checked;
            settings.KeepBedtimeInWindow();
            loading = true;
            nagBedtime.Value = settings.NagBedtime;
            loading = false;
        }

        /// <summary>A saved microphone that is unplugged shows as the default but stays saved.</summary>
        void FillDevices()
        {
            loading = true;
            device.Items.Clear();
            device.Items.Add(DefaultMicrophone);
            device.Items.AddRange(MicMeter.DeviceNames());
            int index = settings.Device.Length == 0 ? 0 : device.Items.IndexOf(settings.Device);
            device.SelectedIndex = Math.Max(0, index);
            device.Invalidate();
            loading = false;
        }

        void SettingChanged(object sender, EventArgs e)
        {
            if (loading) return;
            PullFromUi();
            SaveSettings();
            Apply();
            Tick();
        }

        void ResetAll()
        {
            if (MessageBox.Show(this, "Reset all settings on both tabs to their defaults? This cannot be undone.", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            bool micChanged = settings.Device.Length > 0;
            settings = new Settings();
            SaveSettings();
            PushToUi();
            if (micChanged) RestartMic();
            else Tick();
        }

        bool ClearHistory(IWin32Window owner)
        {
            if (MessageBox.Show(owner, "Clear the record of your nights? Until new nights are recorded, the nags climb at the normal speed.", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
            nights.Clear();
            SaveNights();
            Tick();
            return true;
        }

        void ShowHistory()
        {
            var now = DateTime.Now;
            string summary = "Full force starts at " + TimeWindow.Format(settings.NagFrom + (int)nagger.TierOffset(NagTier.Relentless).TotalMinutes)
                + (nights.Lateness(nagger.NightOf(now)).Count > 0 ? " due to history." : ".");
            using (var dialog = new HistoryDialog(nights.History(nagger.NightOf(now)), summary, ClearHistory))
                dialog.ShowDialog(this);
        }

        void UpdateHabit(DateTime now)
        {
            var lateness = nights.Lateness(nagger.NightOf(now));
            nagger.RampLength = NightLog.Ramp(lateness, settings.NagHarshness);
            if (lateness.Count == 0)
            {
                habit.Text = "No nights recorded yet";
                return;
            }
            habit.Text = HistoryDialog.DescribeLateness(lateness.Average()) + " on average over " + lateness.Count + (lateness.Count == 1 ? " night" : " nights");
        }

        void Apply()
        {
            detector.Threshold = settings.Threshold;
            detector.AlertAfterSeconds = settings.AlertAfterSeconds;
            detector.PauseSeconds = settings.AlertPauseSeconds;
            detector.AlertLengthSeconds = AlertLength(settings.Banner).TotalSeconds;
            nagger.StartMinute = settings.NagFrom;
            nagger.BedtimeMinute = settings.NagBedtime;
            nagger.StopMinute = settings.NagTo;
            nagger.IntervalMinutes = settings.NagIntervals;

            thresholdValue.Text = settings.Threshold.ToString();
            volumeValue.Text = settings.Volume + " %";
            levelBar.Marker = settings.Threshold;
            quietFrom.Enabled = quietTo.Enabled = settings.QuietScheduled;
            sound.Enabled = soundPreview.Enabled = settings.Sound;
            bannerColor.Visible = settings.Banner;
            loudText.Visible = settings.Notification || settings.Banner || settings.SoftFullScreen || settings.FullScreen;
            bannerColor.Color = ColorTranslator.FromHtml(settings.BannerColor);
            nagFrom.Enabled = nagBedtime.Enabled = nagTo.Enabled = harshness.Enabled = settings.Nag;
            counterToggle.Enabled = counterText.Enabled = settings.Nag;
            counterText.Visible = settings.NagCounter;
            harshnessValue.Text = settings.NagHarshness + " %";
            int tier = tierTabs.Selected;
            tierVolumeValue.Text = settings.NagVolumes[tier] + " %";
            tierVolume.Enabled = tierSoundPreview.Enabled = settings.NagSounds[tier] != Settings.NoSound;
            tierBannerColor.Visible = settings.NagBanners[tier];
            tierText.Visible = TierAlerts.Any(alert => alert[tier]);
            tierBannerColor.Color = ColorTranslator.FromHtml(settings.NagBannerColors[tier]);
        }


        bool QuietActive(DateTime now) =>
            !paused && (!settings.QuietScheduled || TimeWindow.Contains(settings.QuietFrom, settings.QuietTo, now.TimeOfDay));

        bool NagActive(DateTime now) => !paused && settings.Nag && nagger.IsActive(now);

        void Tick()
        {
            var now = DateTime.Now;
            UpdateMic(now);
            if (settings.Nag && nagger.IsActive(now) && nights.Observe(nagger, now, now - UserIdle.Duration)) SaveNights();
            UpdateHabit(now);
            if (NagActive(now))
            {
                var tier = nagger.Poll(now);
                if (tier != null) Nag(tier.Value, now);
            }
            ShowTonight(now);
            ShowCounter(now);
            ShowStatus(now);
            ShowTrayIcon(now);
        }

        void UpdateMic(DateTime now)
        {
            bool wanted = QuietActive(now) || Visible;
            if (wanted && !mic.Running && now - micStartedAt >= MicRetry)
            {
                micStartedAt = now;
                mic.Start(settings.Device);
            }
            else if (!wanted && mic.Running)
            {
                mic.Stop();
                ShowMicOff();
            }
        }

        void RestartMic()
        {
            mic.Stop();
            micError = null;
            micStartedAt = DateTime.MinValue;
            ShowMicOff();
            Tick();
        }

        void ShowMicOff()
        {
            shownLevel = 0;
            flatSeconds = 0;
            thresholdHint.Text = CalibrationHint;
            detector.Reset();
            levelBar.Level = 0;
            levelReadout.Display("–", "/ 100", micError == null ? "Off" : "No microphone", micError == null ? Theme.Muted : Theme.Red);
        }


        void OnLevel(double level, bool flat)
        {
            if (!mic.Running) return;
            var now = DateTime.Now;
            if (micError != null)
            {
                micError = null;
                ShowStatus(now);
            }

            // Rise at once, fall gently, so the meter is readable but still shows every peak.
            shownLevel = level > shownLevel ? level : shownLevel * 0.75 + level * 0.25;
            levelBar.Level = shownLevel;
            flatSeconds = flat ? flatSeconds + MicMeter.SecondsPerLevel : 0;
            bool cutOff = flatSeconds >= FlatLimit.TotalSeconds;
            string hint = cutOff ? FlatHint : CalibrationHint;
            if (thresholdHint.Text != hint) thresholdHint.Text = hint;

            if (cutOff) levelReadout.Display("0", "/ 100", "No signal", Theme.Amber);
            else if (shownLevel >= settings.Threshold) levelReadout.Display(((int)shownLevel).ToString(), "/ 100", "Too loud", Theme.Red);
            else if (shownLevel >= settings.Threshold * 0.85) levelReadout.Display(((int)shownLevel).ToString(), "/ 100", "Close", Theme.Amber);
            else levelReadout.Display(((int)shownLevel).ToString(), "/ 100", "Quiet", Theme.Green);

            // Alerts never stack, so a cover that is still on screen holds the detector until the user closes it.
            if (!QuietActive(now) || CoverShowing) detector.Reset();
            else if (detector.Update(level, MicMeter.SecondsPerLevel)) Alert();
            ShowTrayIcon(now);
        }

        void OnMicFailed(string message)
        {
            if (message != micError)
                tray.ShowBalloonTip(6000, "Midnight Manager: no microphone", message, ToolTipIcon.Error);
            micError = message;
            ShowMicOff();
            ShowStatus(DateTime.Now);
        }

        void Alert()
        {
            lastAlert = DateTime.Now;
            bool bannerInstead = settings.FullScreen && FullScreenApp.Running;
            detector.AlertLengthSeconds = AlertLength(settings.Banner || bannerInstead).TotalSeconds;
            if (settings.Notification)
                tray.ShowBalloonTip(4000, LoudTitle(NotificationAlert, settings.NotificationTitle), LoudBody(NotificationAlert, settings.NotificationBody), ToolTipIcon.Warning);
            if (settings.SoftFullScreen) ShowLoudSoftCover();
            if (settings.FullScreen && !bannerInstead)
                ShowCover(LoudTitle(FullCoverAlert, settings.FullScreenTitle), LoudBody(FullCoverAlert, settings.FullScreenBody),
                    Ink(settings.FullScreenTextColor, settings.FullScreenTextOpacity), settings.FullScreenOpacity, settings.FullScreenX, settings.FullScreenY);
            // After the cover, because the window shown last goes on top of the other always-on-top windows.
            if (settings.Banner || bannerInstead) FlashLoudBanner();
            if (settings.Sound) Sounds.Play(settings.SoundId, settings.SoundFile, settings.Volume / 100.0);
        }

        void FlashLoudBanner() => banner.Flash(LoudTitle(BannerAlert, settings.BannerTitle), LoudBody(BannerAlert, settings.BannerBody),
            ColorTranslator.FromHtml(settings.BannerColor), Ink(settings.BannerTextColor, settings.BannerTextOpacity), LoudBannerHold, settings.BannerX, settings.BannerY);

        void ShowLoudSoftCover() => ShowSoftCover(LoudTitle(SoftCoverAlert, settings.SoftFullScreenTitle), LoudBody(SoftCoverAlert, settings.SoftFullScreenBody),
            Ink(settings.SoftFullScreenTextColor, settings.SoftFullScreenTextOpacity), settings.SoftFullScreenOpacity, settings.SoftFullScreenX, settings.SoftFullScreenY);

        static string LoudTitle(int alert, string custom) => OrBuiltIn(custom, LoudDefaults[alert].Title);

        static string LoudBody(int alert, string custom) => OrBuiltIn(custom, LoudDefaults[alert].Body);

        TimeSpan AlertLength(bool banner)
        {
            var length = TimeSpan.Zero;
            if (banner) length = AlertBanner.Length(LoudBannerHold);
            var soundLength = settings.Sound ? Sounds.Length(settings.SoundId, settings.SoundFile) : TimeSpan.Zero;
            if (soundLength > length) length = soundLength;
            if (settings.Notification && NotificationLength > length) length = NotificationLength;
            if (settings.SoftFullScreen && SoftCover.Length > length) length = SoftCover.Length;
            return length;
        }

        void SetBannerColor(string hex)
        {
            settings.BannerColor = hex;
            SaveSettings();
            Apply();
            FlashLoudBanner();
        }

        void PreviewSound() => Sounds.Play(settings.SoundId, settings.SoundFile, settings.Volume / 100.0);

        void ShowSound(Dropdown box, bool withNone, int id, string file)
        {
            box.Items.Clear();
            if (withNone) box.Items.Add("None");
            box.Items.AddRange(Sounds.Names);
            box.Items.AddRange(settings.CustomSounds.Select(custom => Sounds.Name(Settings.CustomSound, custom)));
            box.Items.Add(ChooseFile);
            box.SelectedIndex = (id == Settings.CustomSound ? Settings.SoundCount + settings.CustomSoundIndex(file) : id) + (withNone ? 1 : 0);
            box.Invalidate();
        }

        /// <summary>Both pickers list the same custom sounds, so a change to that list refills both.</summary>
        void ShowSounds()
        {
            loading = true;
            ShowSound(sound, false, settings.SoundId, settings.SoundFile);
            int tier = tierTabs.Selected;
            ShowSound(tierSound, true, settings.NagSounds[tier], settings.NagSoundFiles[tier]);
            loading = false;
        }

        int CustomSoundAt(int index, bool withNone)
        {
            int custom = index - (withNone ? 1 : 0) - Settings.SoundCount;
            return custom >= 0 && custom < settings.CustomSounds.Length ? custom : -1;
        }

        /// <summary>"Choose file…", the last item, adds a file to the custom sounds. Returns false when the user cancels or picks a file that does not play.</summary>
        bool TakeSoundChoice(Dropdown box, bool withNone, ref int id, ref string file)
        {
            if (box.SelectedIndex == box.Items.Count - 1)
            {
                string picked = PickSoundFile();
                if (picked != null)
                {
                    settings.AddCustomSound(picked);
                    (id, file) = (Settings.CustomSound, picked);
                }
                ShowSounds();
                return picked != null;
            }
            int custom = CustomSoundAt(box.SelectedIndex, withNone);
            id = custom >= 0 ? Settings.CustomSound : box.SelectedIndex - (withNone ? 1 : 0);
            file = custom >= 0 ? settings.CustomSounds[custom] : "";
            return true;
        }

        void RemoveSound(int custom)
        {
            settings.RemoveCustomSound(settings.CustomSounds[custom]);
            SaveSettings();
            ShowSounds();
            Apply();
            ShowTonight(DateTime.Now);
        }

        string PickSoundFile()
        {
            using (var dialog = new OpenFileDialog { Title = "Choose an alert sound", Filter = "Sound files|*.mp3;*.wav;*.wma;*.m4a|All files|*.*" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return null;
                if (Sounds.CanPlay(dialog.FileName)) return dialog.FileName;
                MessageBox.Show(this, "Windows cannot play this file. Try an MP3 or WAV file.", "Midnight Manager", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }
        }


        void Nag(NagTier tier, DateTime now)
        {
            int index = (int)tier;
            bool bannerInstead = settings.NagFullScreens[index] && FullScreenApp.Running;
            if (settings.NagNotifications[index])
                tray.ShowBalloonTip(8000, NagTitle(tier, NotificationAlert, settings.NagNotificationTitles), NagBody(tier, NotificationAlert, settings.NagNotificationBodies),
                    tier >= NagTier.Harsh ? ToolTipIcon.Warning : ToolTipIcon.Info);
            if (settings.NagSoftFullScreens[index]) ShowNagSoftCover(tier);
            if (settings.NagFullScreens[index] && !bannerInstead)
                ShowCover(NagTitle(tier, FullCoverAlert, settings.NagFullScreenTitles), NagBody(tier, FullCoverAlert, settings.NagFullScreenBodies),
                    Ink(settings.NagFullScreenTextColors[index], settings.NagFullScreenTextOpacities[index]), settings.NagFullScreenOpacities[index],
                    settings.NagFullScreenXs[index], settings.NagFullScreenYs[index]);
            // After the cover, because the window shown last goes on top of the other always-on-top windows.
            if (settings.NagBanners[index] || bannerInstead) FlashNagBanner(tier);

            int sound = settings.NagSounds[index];
            if (sound != Settings.NoSound && UserIdle.Duration < AwayAfter)
                Sounds.Play(sound, settings.NagSoundFiles[index], settings.NagVolumes[index] / 100.0);
        }

        void ShowCover(string title, string body, Color ink, int opacity, double x, double y)
        {
            if (overlay == null || overlay.IsDisposed) overlay = new NagOverlay();
            overlay.Present(title, body, ink, opacity, x, y);
        }

        bool CoverShowing => overlay != null && !overlay.IsDisposed && overlay.Visible;

        void ShowSoftCover(string title, string body, Color ink, int opacity, double x, double y)
        {
            if (softCover == null || softCover.IsDisposed) softCover = new SoftCover();
            softCover.Present(title, body, ink, opacity, x, y);
        }

        void ShowNagSoftCover(NagTier tier) => ShowSoftCover(NagTitle(tier, SoftCoverAlert, settings.NagSoftFullScreenTitles),
            NagBody(tier, SoftCoverAlert, settings.NagSoftFullScreenBodies),
            Ink(settings.NagSoftFullScreenTextColors[(int)tier], settings.NagSoftFullScreenTextOpacities[(int)tier]), settings.NagSoftFullScreenOpacities[(int)tier],
            settings.NagSoftFullScreenXs[(int)tier], settings.NagSoftFullScreenYs[(int)tier]);

        /// <summary>Both covers fill the same screen, so ticking one clears the other.</summary>
        static void OneCover(bool[] checks, bool softBefore)
        {
            if (checks[SoftCoverAlert] && checks[FullCoverAlert]) checks[softBefore ? SoftCoverAlert : FullCoverAlert] = false;
        }

        void FlashNagBanner(NagTier tier) => banner.Flash(NagTitle(tier, BannerAlert, settings.NagBannerTitles), NagBody(tier, BannerAlert, settings.NagBannerBodies),
            ColorTranslator.FromHtml(settings.NagBannerColors[(int)tier]),
            Ink(settings.NagBannerTextColors[(int)tier], settings.NagBannerTextOpacities[(int)tier]), TimeSpan.FromSeconds(4 + 2 * (int)tier),
            settings.NagBannerXs[(int)tier], settings.NagBannerYs[(int)tier]);

        static string NagTitle(NagTier tier, int alert, string[] titles) => OrBuiltIn(titles[(int)tier], NagMessages.Title(tier, alert));

        static string NagBody(NagTier tier, int alert, string[] bodies) => OrBuiltIn(bodies[(int)tier], NagMessages.Body(tier, alert));

        void SetTierBannerColor(string hex)
        {
            var tier = (NagTier)tierTabs.Selected;
            settings.NagBannerColors[(int)tier] = hex;
            SaveSettings();
            Apply();
            FlashNagBanner(tier);
        }

        static CounterLook CounterLookOf(Settings source) => new CounterLook
        {
            CounterColor = source.NagCounterColor, OvertimeColor = source.NagOvertimeColor,
            Opacity = source.NagCounterOpacity, X = source.NagCounterX, Y = source.NagCounterY,
        };

        void SetCounterLook(CounterLook look)
        {
            (settings.NagCounterColor, settings.NagOvertimeColor, settings.NagCounterOpacity, settings.NagCounterX, settings.NagCounterY) =
                (look.CounterColor, look.OvertimeColor, look.Opacity, look.X, look.Y);
            SaveSettings();
            ShowCounter(DateTime.Now);
        }

        void EditCounter()
        {
            editingCounter = true;
            counter.Hide();
            using (var editor = new CounterEditor(CounterLookOf(settings)))
            {
                bool save = editor.ShowDialog(this) == DialogResult.OK;
                editingCounter = false;
                if (save) SetCounterLook(editor.Look);
                else ShowCounter(DateTime.Now);
            }
        }

        static AlertLook[] TierLooks(Settings source, int tier) => new[]
        {
            new AlertLook { Title = source.NagNotificationTitles[tier], Body = source.NagNotificationBodies[tier] },
            new AlertLook
            {
                Title = source.NagBannerTitles[tier], Body = source.NagBannerBodies[tier], X = source.NagBannerXs[tier], Y = source.NagBannerYs[tier],
                TextColor = source.NagBannerTextColors[tier], TextOpacity = source.NagBannerTextOpacities[tier],
            },
            new AlertLook
            {
                Title = source.NagSoftFullScreenTitles[tier], Body = source.NagSoftFullScreenBodies[tier],
                X = source.NagSoftFullScreenXs[tier], Y = source.NagSoftFullScreenYs[tier], Opacity = source.NagSoftFullScreenOpacities[tier],
                TextColor = source.NagSoftFullScreenTextColors[tier], TextOpacity = source.NagSoftFullScreenTextOpacities[tier],
            },
            new AlertLook
            {
                Title = source.NagFullScreenTitles[tier], Body = source.NagFullScreenBodies[tier],
                X = source.NagFullScreenXs[tier], Y = source.NagFullScreenYs[tier], Opacity = source.NagFullScreenOpacities[tier],
                TextColor = source.NagFullScreenTextColors[tier], TextOpacity = source.NagFullScreenTextOpacities[tier],
            },
        };

        static (string Title, string Body)[] TierDefaults(NagTier tier) =>
            AlertNames.Select((name, alert) => (NagMessages.Title(tier, alert), NagMessages.Body(tier, alert))).ToArray();

        void SetTierLooks(AlertLook[] looks)
        {
            int tier = tierTabs.Selected;
            var (noteLook, bannerLook, softLook, fullLook) = (looks[NotificationAlert], looks[BannerAlert], looks[SoftCoverAlert], looks[FullCoverAlert]);
            (settings.NagNotificationTitles[tier], settings.NagNotificationBodies[tier]) = (noteLook.Title, noteLook.Body);
            (settings.NagBannerTitles[tier], settings.NagBannerBodies[tier], settings.NagBannerXs[tier], settings.NagBannerYs[tier]) =
                (bannerLook.Title, bannerLook.Body, bannerLook.X, bannerLook.Y);
            (settings.NagSoftFullScreenTitles[tier], settings.NagSoftFullScreenBodies[tier], settings.NagSoftFullScreenXs[tier], settings.NagSoftFullScreenYs[tier],
                settings.NagSoftFullScreenOpacities[tier]) = (softLook.Title, softLook.Body, softLook.X, softLook.Y, softLook.Opacity);
            (settings.NagFullScreenTitles[tier], settings.NagFullScreenBodies[tier], settings.NagFullScreenXs[tier], settings.NagFullScreenYs[tier],
                settings.NagFullScreenOpacities[tier]) = (fullLook.Title, fullLook.Body, fullLook.X, fullLook.Y, fullLook.Opacity);
            (settings.NagBannerTextColors[tier], settings.NagBannerTextOpacities[tier]) = (bannerLook.TextColor, bannerLook.TextOpacity);
            (settings.NagSoftFullScreenTextColors[tier], settings.NagSoftFullScreenTextOpacities[tier]) = (softLook.TextColor, softLook.TextOpacity);
            (settings.NagFullScreenTextColors[tier], settings.NagFullScreenTextOpacities[tier]) = (fullLook.TextColor, fullLook.TextOpacity);
            SaveSettings();
            Apply();
        }

        static AlertLook[] LoudLooks(Settings source) => new[]
        {
            new AlertLook { Title = source.NotificationTitle, Body = source.NotificationBody },
            new AlertLook
            {
                Title = source.BannerTitle, Body = source.BannerBody, X = source.BannerX, Y = source.BannerY,
                TextColor = source.BannerTextColor, TextOpacity = source.BannerTextOpacity,
            },
            new AlertLook
            {
                Title = source.SoftFullScreenTitle, Body = source.SoftFullScreenBody,
                X = source.SoftFullScreenX, Y = source.SoftFullScreenY, Opacity = source.SoftFullScreenOpacity,
                TextColor = source.SoftFullScreenTextColor, TextOpacity = source.SoftFullScreenTextOpacity,
            },
            new AlertLook
            {
                Title = source.FullScreenTitle, Body = source.FullScreenBody,
                X = source.FullScreenX, Y = source.FullScreenY, Opacity = source.FullScreenOpacity,
                TextColor = source.FullScreenTextColor, TextOpacity = source.FullScreenTextOpacity,
            },
        };

        void SetLoudLooks(AlertLook[] looks)
        {
            var (noteLook, bannerLook, softLook, fullLook) = (looks[NotificationAlert], looks[BannerAlert], looks[SoftCoverAlert], looks[FullCoverAlert]);
            (settings.NotificationTitle, settings.NotificationBody) = (noteLook.Title, noteLook.Body);
            (settings.BannerTitle, settings.BannerBody, settings.BannerX, settings.BannerY) = (bannerLook.Title, bannerLook.Body, bannerLook.X, bannerLook.Y);
            (settings.SoftFullScreenTitle, settings.SoftFullScreenBody, settings.SoftFullScreenX, settings.SoftFullScreenY, settings.SoftFullScreenOpacity) =
                (softLook.Title, softLook.Body, softLook.X, softLook.Y, softLook.Opacity);
            (settings.FullScreenTitle, settings.FullScreenBody, settings.FullScreenX, settings.FullScreenY, settings.FullScreenOpacity) =
                (fullLook.Title, fullLook.Body, fullLook.X, fullLook.Y, fullLook.Opacity);
            (settings.BannerTextColor, settings.BannerTextOpacity) = (bannerLook.TextColor, bannerLook.TextOpacity);
            (settings.SoftFullScreenTextColor, settings.SoftFullScreenTextOpacity) = (softLook.TextColor, softLook.TextOpacity);
            (settings.FullScreenTextColor, settings.FullScreenTextOpacity) = (fullLook.TextColor, fullLook.TextOpacity);
            SaveSettings();
            Apply();
        }

        /// <summary>The text colour with its opacity as the alpha.</summary>
        internal static Color Ink(string hex, int opacity) => Theme.WithAlpha(ColorTranslator.FromHtml(hex), opacity * 255 / 100);

        internal static string OrBuiltIn(string custom, string builtIn) =>
            (custom.Length > 0 ? custom : builtIn).Replace("{time}", TimeWindow.Format((int)DateTime.Now.TimeOfDay.TotalMinutes));

        void ShowTierSettings()
        {
            int tier = tierTabs.Selected;
            loading = true;
            tierAlert.Checks = TierAlerts.Select(alert => alert[tier]).ToArray();
            ShowSound(tierSound, true, settings.NagSounds[tier], settings.NagSoundFiles[tier]);
            tierVolume.Value = settings.NagVolumes[tier];
            tierInterval.Value = settings.NagIntervals[tier];
            loading = false;
            Apply();
        }

        void TierSettingChanged(object sender, EventArgs e)
        {
            if (loading) return;
            int tier = tierTabs.Selected;
            OneCover(tierAlert.Checks, settings.NagSoftFullScreens[tier]);
            var alerts = TierAlerts;
            for (int alert = 0; alert < alerts.Length; alert++) alerts[alert][tier] = tierAlert.Checks[alert];
            settings.NagVolumes[tier] = tierVolume.Value;
            settings.NagIntervals[tier] = tierInterval.Value;
            SaveSettings();
            Apply();
            ShowTonight(DateTime.Now);
        }

        void PreviewTierSound()
        {
            int tier = tierTabs.Selected;
            if (settings.NagSounds[tier] != Settings.NoSound)
                Sounds.Play(settings.NagSounds[tier], settings.NagSoundFiles[tier], settings.NagVolumes[tier] / 100.0);
        }

        /// <summary>The per-tier on/off lists, in <see cref="AlertNames"/> order.</summary>
        bool[][] TierAlerts => new[] { settings.NagNotifications, settings.NagBanners, settings.NagSoftFullScreens, settings.NagFullScreens };

        string Describe(NagTier tier)
        {
            var alerts = TierAlerts;
            var parts = AlertNames.Where((name, alert) => alerts[alert][(int)tier]).ToList();
            int sound = settings.NagSounds[(int)tier];
            if (sound != Settings.NoSound) parts.Add(Sounds.Name(sound, settings.NagSoundFiles[(int)tier]));
            return parts.Count > 0 ? string.Join(" + ", parts) : "Nothing";
        }

        void ShowCounter(DateTime now)
        {
            if (!settings.NagCounter || !NagActive(now) || editingCounter)
            {
                counter.Hide();
                return;
            }
            var left = nagger.IdealBedtime(now) - now;
            counter.Display(Screen.FromPoint(Cursor.Position), NagMessages.CounterText(left),
                ColorTranslator.FromHtml(left > TimeSpan.Zero ? settings.NagCounterColor : settings.NagOvertimeColor),
                settings.NagCounterOpacity, settings.NagCounterX, settings.NagCounterY);
        }

        void ShowTonight(DateTime now)
        {
            bool active = NagActive(now);
            var currentTier = NagLadder.TierAt(nagger.IntensityAt(now));

            if (!settings.Nag)
            {
                nagReadout.Display("Off", "", "Disabled", Theme.Muted);
                nagBar.Level = 0;
                nextNag.Text = "Bedtime nagging is off.";
            }
            else if (paused)
            {
                nagReadout.Display("–", "", "Paused", Theme.Amber);
                nagBar.Level = 0;
                nextNag.Text = "Paused. Resume to nag again.";
            }
            else if (!active)
            {
                nagReadout.Display("–", "", "Before bedtime", Theme.Muted);
                nagBar.Level = 0;
                nextNag.Text = "Nags start at " + TimeWindow.Format(settings.NagFrom) + ".";
            }
            else
            {
                nagReadout.Display(currentTier.ToString(), "", "Nagging", Theme.TierColor(currentTier));
                nagBar.Level = nagger.IntensityAt(now) * 100;
                var next = nagger.NextNag;
                int minutes = next == null ? 0 : (int)Math.Ceiling((next.Value - now).TotalMinutes);
                nextNag.Text = minutes <= 1 ? "Next nag within a minute." : "Next nag in " + minutes + " min.";
            }

            rampStart.Text = TimeWindow.Format(settings.NagFrom) + " start";
            rampEnd.Text = "full force " + TimeWindow.Format(settings.NagFrom + (int)nagger.TierOffset(NagTier.Relentless).TotalMinutes);
            var windowLength = TimeWindow.Length(settings.NagFrom, settings.NagTo);
            for (int i = 0; i < tierRows.Length; i++)
            {
                var tier = (NagTier)i;
                var offset = nagger.TierOffset(tier);
                string time = offset < windowLength ? "from " + TimeWindow.Format(settings.NagFrom + (int)offset.TotalMinutes) : "not reached";
                tierRows[i].Display(tier.ToString(), time, Describe(tier) + ", every " + settings.NagIntervals[i] + " min", Theme.TierColor(tier), active && tier == currentTier);
            }
        }


        void ShowStatus(DateTime now)
        {
            bool quiet = QuietActive(now), nag = NagActive(now);
            string text;
            Color color;
            if (paused)
            {
                text = "Paused";
                color = Theme.Amber;
            }
            else if (quiet && micError != null)
            {
                text = "No microphone";
                color = Theme.Red;
            }
            else if (quiet || nag)
            {
                var tier = NagLadder.TierAt(nagger.IntensityAt(now));
                text = quiet && nag ? "Listening · " + tier : quiet ? "Listening" : "Bedtime: " + tier;
                color = nag ? Theme.TierColor(tier) : Theme.Green;
            }
            else
            {
                text = "Idle until " + TimeWindow.Format(NextStart(now));
                color = Theme.Muted;
            }

            status.Text = text;
            status.Tint = color;
            pauseButton.Text = paused ? "Resume" : "Pause";
            pauseItem.Text = pauseButton.Text;
            tray.Text = "Midnight Manager – " + text;
        }

        /// <summary>The start of whichever enabled window comes next. Only called when quiet hours are on a schedule.</summary>
        int NextStart(DateTime now)
        {
            if (!settings.Nag) return settings.QuietFrom;
            var untilQuiet = TimeWindow.Elapsed(now.Hour * 60 + now.Minute, TimeSpan.FromMinutes(settings.QuietFrom));
            var untilNag = TimeWindow.Elapsed(now.Hour * 60 + now.Minute, TimeSpan.FromMinutes(settings.NagFrom));
            return untilQuiet <= untilNag ? settings.QuietFrom : settings.NagFrom;
        }

        void ShowTrayIcon(DateTime now)
        {
            bool quiet = QuietActive(now);
            Icon icon = !quiet && !NagActive(now) ? trayIdle
                : now - lastAlert < AlertGlow ? trayAlert
                : quiet && detector.Progress >= 0.4 ? trayWarn
                : trayNormal;
            if (tray.Icon != icon) tray.Icon = icon;
        }

        void TogglePause()
        {
            paused = !paused;
            detector.Reset();
            Tick();
        }

        public void ShowWindow()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Theme.StyleWindow(Handle);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) return;
            micStartedAt = DateTime.MinValue;
            Tick();
        }

        void Quit()
        {
            exiting = true;
            // Close, not Application.Exit: a window that was never shown is not in Application.OpenForms, so
            // Exit would skip OnFormClosed and leave a dead icon in the tray.
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!closeHintShown)
                {
                    closeHintShown = true;
                    tray.ShowBalloonTip(4000, "Midnight Manager is still running",
                        "It keeps watching in the background. Quit it from the tray icon.", ToolTipIcon.Info);
                }
                return;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            clock.Stop();
            mic.Stop();
            tray.Visible = false;
            tray.Dispose();
            base.OnFormClosed(e);
            // Sign-out and shutdown close the window directly; with no window left the app must not linger in the tray.
            Application.ExitThread();
        }
    }
}
