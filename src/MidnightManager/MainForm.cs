using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    sealed class MainForm : Form
    {
        static readonly string DataFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Midnight Manager");
        static readonly string SettingsPath = Path.Combine(DataFolder, "settings.ini");
        static readonly string NightsPath = Path.Combine(DataFolder, "nights.txt");
        // Holds tonight's date only while nags are locked, and a clean exit deletes it, so one found at start means a kill.
        static readonly string LockedPath = Path.Combine(DataFolder, "locked.txt");
        static readonly string SleepPath = Path.Combine(DataFolder, "sleep.txt");
        const string NightFormat = "yyyy-MM-dd";
        // A nag held back here shows at the next input, so a short window only delays it.
        static readonly TimeSpan InUseWithin = TimeSpan.FromSeconds(10);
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
        SleepDeadline sleep = SleepDeadline.Parse(ReadLines(SleepPath).FirstOrDefault()) ?? new SleepDeadline(DateTime.MinValue);
        readonly MicMeter mic = new MicMeter();
        readonly LoudnessDetector detector = new LoudnessDetector();
        readonly NagScheduler nagger = new NagScheduler();
        readonly DesktopWatch desktop = new DesktopWatch();
        readonly AlertBanner banner = new AlertBanner();
        readonly OvertimeCounter counter = new OvertimeCounter();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly Timer clock = new Timer { Interval = 1000 };
        readonly ToolTip tips = new ToolTip();
        readonly Icon trayNormal, trayWarn, trayAlert, trayIdle;
        NagOverlay overlay;
        SoftCover softCover;
        SleepPanel sleepPanel;

        bool nagPaused, askingPause, loading, exiting, closeHintShown, editingCounter, shownLocked;
        string micError;
        DateTime micStartedAt = DateTime.MinValue, lastAlert = DateTime.MinValue, pausedAt;
        double shownLevel, flatSeconds;

        StatusText status;
        FlatButton pauseButton, testAlert, testNag, resetButton;
        ToolStripMenuItem pauseItem, quitItem;
        Toggle quietToggle, nagAutoStart, nagLock;
        Stepper nagAutoStartAt;
        CueTextBox nagLockText;
        Label nagLockWords, scheduleLockHint, settingsLockHint;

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
        Label tierVolumeValue, tierIntervalNote, tierAlertNote, relentlessHint;
        Stepper nagFrom, nagBedtime, nagTo;
        Slider harshness;
        Label harshnessValue, habit;
        readonly TierRow[] tierRows = new TierRow[4];

        public MainForm()
        {
            ChargeKill();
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

        static void Delete(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        void ChargeKill()
        {
            string night = ReadLines(LockedPath).FirstOrDefault();
            if (night != null && DateTime.TryParseExact(night, NightFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                && nights.MarkKilled(date))
                SaveNights();
            Delete(LockedPath);
        }

        void GuardProcess(bool locked)
        {
            KillGuard.Set(locked);
            if (locked) WriteLines(LockedPath, new[] { nagger.StartOfNight(DateTime.Now).ToString(NightFormat, CultureInfo.InvariantCulture) });
            else Delete(LockedPath);
        }


        void BuildWindow()
        {
            const int M = 20, Gap = 14, Col = 360, Right = M + Col + Gap, WindowWidth = Right + Col + M;
            const int BarHeight = 40, Top = BarHeight + 16, PageHeight = 534, StatusHeight = 48;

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

            var bar = new Panel { BackColor = Theme.Accent, Bounds = new Rectangle(0, 0, WindowWidth, BarHeight) };
            var tabs = new TabStrip("Quiet hours", "Bedtime", "Settings") { OnBar = true, Bounds = new Rectangle(M, 6, 3 * 124, BarHeight - 6), Font = Theme.Bold(9.5f) };
            bar.Controls.Add(tabs);
            Controls.Add(bar);

            var pages = new Panel[3];
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i] = new Panel { Bounds = new Rectangle(0, Top, WindowWidth, PageHeight), Visible = i == 0 };
                Controls.Add(pages[i]);
            }
            BuildQuietPage(pages[0], M, Right, Col, PageHeight, Gap);
            BuildBedtimePage(pages[1], M, Right, Col, PageHeight, Gap);
            BuildSettingsPage(pages[2], M, Right, Col, Gap);

            var statusBar = new Panel { BackColor = Theme.Card, Bounds = new Rectangle(0, Top + PageHeight + 16, WindowWidth, StatusHeight) };
            statusBar.Controls.Add(new Label { BackColor = Theme.Line, Bounds = new Rectangle(0, 0, WindowWidth, 1) });
            statusBar.Controls.Add(new Label
            {
                Text = "Midnight Manager " + GetType().Assembly.GetName().Version.ToString(3), ForeColor = Theme.Dim,
                TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(M, 1, 170, StatusHeight - 1),
            });
            status = new StatusText { Bounds = new Rectangle(M + 180, 1, 250, StatusHeight - 1) };
            statusBar.Controls.Add(status);
            pauseButton = new FlatButton { Bounds = new Rectangle(WindowWidth - M - 130, 8, 130, 32) };
            pauseButton.Click += (s, e) => TogglePause();
            statusBar.Controls.Add(pauseButton);
            testAlert = new FlatButton { Text = "Test alert", Primary = true, Font = Theme.Bold(9.5f), Bounds = new Rectangle(WindowWidth - M - 130 - 10 - 120, 8, 120, 32) };
            testAlert.Click += (s, e) => Alert();
            testNag = new FlatButton { Text = "Test nag", Primary = true, Font = Theme.Bold(9.5f), Bounds = testAlert.Bounds, Visible = false };
            testNag.Click += (s, e) => Nag(nagger.IsActive(DateTime.Now) ? NagLadder.TierAt(nagger.IntensityAt(DateTime.Now)) : NagTier.Gentle);
            statusBar.Controls.Add(testAlert);
            statusBar.Controls.Add(testNag);
            Controls.Add(statusBar);

            tabs.Changed += (s, e) =>
            {
                for (int i = 0; i < pages.Length; i++) pages[i].Visible = tabs.Selected == i;
                testAlert.Visible = tabs.Selected == 0;
                testNag.Visible = tabs.Selected == 1;
            };

            ClientSize = new Size(WindowWidth, statusBar.Bottom);
            ResumeLayout(false);
            PerformLayout();
        }

        void BuildQuietPage(Panel page, int m, int right, int col, int pageHeight, int gap)
        {
            int inner = col - 32;
            const int MicHeight = 80, RulesHeight = 246;

            var live = new Card { Text = "Loudness", Bounds = new Rectangle(m, 0, col, pageHeight - MicHeight - gap) };
            page.Controls.Add(live);
            levelReadout = new Readout { StateFirst = true, Bounds = new Rectangle(16, 28, inner, 56) };
            live.Controls.Add(levelReadout);
            levelBar = new SegmentBar { Bounds = new Rectangle(16, 92, inner, 46) };
            levelBar.ColorAt = center => center >= settings.Threshold ? Theme.Red : center >= settings.Threshold * 0.85 ? Theme.Amber : Theme.Green;
            live.Controls.Add(levelBar);
            Note(live, "Threshold", 16, 158);
            thresholdValue = ValueLabel(live, col - 16 - 60, 152, 60, 24);
            threshold = new Slider { Bounds = new Rectangle(16, 182, inner, 28) };
            threshold.Changed += SettingChanged;
            live.Controls.Add(threshold);
            thresholdHint = Hint(live, CalibrationHint, 16, 220, inner, 60);

            var microphone = new Card { Text = "Microphone", Bounds = new Rectangle(m, live.Bottom + gap, col, MicHeight) };
            page.Controls.Add(microphone);
            device = new Dropdown { Bounds = new Rectangle(16, 30, inner, 32) };
            device.Opening += (s, e) => FillDevices();
            device.Changed += (s, e) =>
            {
                if (loading) return;
                settings.Device = device.SelectedIndex > 0 ? device.SelectedItem : "";
                SaveSettings();
                RestartMic();
            };
            microphone.Controls.Add(device);

            var rules = new Card { Text = "Rules", Bounds = new Rectangle(right, 0, col, RulesHeight) };
            page.Controls.Add(rules);
            quietToggle = AddToggle(rules, "Warn me when I'm loud", 16, 28, inner);
            Divider(rules, 16, 64, inner);
            Note(rules, "Alert after", 16, 82);
            alertAfter = AddStepper(rules, col - 16 - 140, 76, 140, 0, 300, 50, FormatTenths);
            alertAfter.Parse = Stepping.ParseTenths;
            alertAfter.Stops = new[] { 0, 10, 20, 30, 50, 100, 150, 200, 250, 300 };
            Note(rules, "Pause between alerts", 16, 120);
            alertPause = AddStepper(rules, col - 16 - 140, 114, 140, 0, 6000, 50, FormatTenths);
            alertPause.Parse = Stepping.ParseTenths;
            Divider(rules, 16, 156, inner);
            quietScheduled = AddToggle(rules, "Only during quiet hours", 16, 166, inner);
            quietFrom = AddStepper(rules, 16, 200, 136, 0, TimeWindow.MinutesPerDay, 30, TimeWindow.Format, wraps: true);
            rules.Controls.Add(new Label { Text = "to", ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleCenter, Bounds = new Rectangle(152, 200, inner - 272, 30) });
            quietTo = AddStepper(rules, col - 16 - 136, 200, 136, 0, TimeWindow.MinutesPerDay, 30, TimeWindow.Format, wraps: true);

            var alerts = new Card { Text = "Alerts", Bounds = new Rectangle(right, RulesHeight + gap, col, pageHeight - RulesHeight - gap) };
            page.Controls.Add(alerts);
            Note(alerts, "Alert", 16, 36);
            loudAlert = new Dropdown { Bounds = new Rectangle(90, 30, col - 16 - 26 - 8 - 26 - 8 - 90, 30) };
            loudAlert.Items.AddRange(AlertNames);
            loudAlert.Changed += (s, e) =>
            {
                OneCover(loudAlert.Checks, settings.SoftFullScreen);
                SettingChanged(s, e);
            };
            alerts.Controls.Add(loudAlert);
            loudText = AddTextButton(alerts, new Rectangle(col - 16 - 26 - 8 - 26, 32, 26, 26), "Edit alerts", loudAlert,
                LoudLooks, () => LoudDefaults, () => settings.BannerColor, SetLoudLooks);
            bannerColor = AddPalette(alerts, new Rectangle(col - 16 - 26, 32, 26, 26), "Banner colour.",
                () => settings.BannerColor, () => Settings.DefaultBannerColor, SetBannerColor);
            soundToggle = AddToggle(alerts, "Play sound", 16, 72, inner);

            sound = new Dropdown { Bounds = new Rectangle(16, 104, inner - 46, 30), CanRemove = index => CustomSoundAt(index, false) >= 0 };
            sound.Changed += (s, e) =>
            {
                if (loading || !TakeSoundChoice(sound, false, ref settings.SoundId, ref settings.SoundFile)) return;
                SettingChanged(s, e);
                PreviewSound();
            };
            sound.Removed += index => RemoveSound(CustomSoundAt(index, false));
            alerts.Controls.Add(sound);
            soundPreview = new FlatButton { PlayGlyph = true, Bounds = new Rectangle(col - 16 - 38, 104, 38, 30) };
            soundPreview.Click += (s, e) => PreviewSound();
            alerts.Controls.Add(soundPreview);

            Note(alerts, "Volume", 16, 152);
            volume = new Slider { Bounds = new Rectangle(90, 146, col - 16 - 90 - 56, 28) };
            volume.Changed += SettingChanged;
            volume.Released += (s, e) => PreviewSound();
            alerts.Controls.Add(volume);
            volumeValue = ValueLabel(alerts, col - 16 - 50, 146, 50, 28);
        }

        void BuildBedtimePage(Panel page, int m, int right, int col, int pageHeight, int gap)
        {
            int inner = col - 32;
            const int TonightHeight = 188, ScheduleHeight = 284;

            var tonight = new Card { Text = "Nag status", Bounds = new Rectangle(m, 0, col, TonightHeight) };
            page.Controls.Add(tonight);
            nagReadout = new Readout { Bounds = new Rectangle(16, 28, inner, 56) };
            tonight.Controls.Add(nagReadout);
            nagBar = new SegmentBar { Bounds = new Rectangle(16, 92, inner, 30) };
            nagBar.ColorAt = center => Theme.TierColor(NagLadder.TierAt(center / 100));
            tonight.Controls.Add(nagBar);
            rampStart = Note(tonight, "", 16, 130, Theme.Dim);
            rampEnd = new Label { ForeColor = Theme.Dim, TextAlign = ContentAlignment.TopRight, Bounds = new Rectangle(col - 16 - 200, 130, 200, 20) };
            tonight.Controls.Add(rampEnd);
            nextNag = new Label { Font = Theme.Regular(10f), Bounds = new Rectangle(16, 154, inner, 24) };
            tonight.Controls.Add(nextNag);

            var tiers = new Card { Text = "Tiers", Bounds = new Rectangle(m, TonightHeight + gap, col, pageHeight - TonightHeight - gap) };
            page.Controls.Add(tiers);
            tierTabs = new TabStrip("Gentle", "Firm", "Harsh", "Relentless") { Bounds = new Rectangle(16, 30, inner, 30), Font = Theme.Bold(9f) };
            tierTabs.Changed += (s, e) =>
            {
                ShowTierSettings();
                ShowTonight(DateTime.Now);
            };
            tiers.Controls.Add(tierTabs);

            tierIntervalNote = Note(tiers, "Every", 16, 82);
            tierInterval = AddStepper(tiers, 96, 76, 140, 1, TimeWindow.MinutesPerDay, 1, minutes => minutes + " min", changed: TierSettingChanged);
            tierInterval.Parse = Stepping.ParseMinutes;

            tierAlertNote = Note(tiers, "Alert", 16, 120);
            tierAlert = new Dropdown { Bounds = new Rectangle(96, 114, col - 16 - 26 - 8 - 26 - 8 - 96, 30) };
            tierAlert.Items.AddRange(AlertNames);
            tierAlert.Changed += TierSettingChanged;
            tiers.Controls.Add(tierAlert);
            tierText = AddTextButton(tiers, new Rectangle(col - 16 - 26 - 8 - 26, 116, 26, 26), "Edit the nags of this tier", tierAlert,
                source => TierLooks(source, tierTabs.Selected), () => TierDefaults((NagTier)tierTabs.Selected),
                () => settings.NagBannerColors[tierTabs.Selected], SetTierLooks);
            tierBannerColor = AddPalette(tiers, new Rectangle(col - 16 - 26, 116, 26, 26), "Banner colour for this tier.",
                () => settings.NagBannerColors[tierTabs.Selected], () => Settings.DefaultNagBannerColor((NagTier)tierTabs.Selected), SetTierBannerColor);
            relentlessHint = Hint(tiers, "At full force, a panel counts down " + SleepPanel.CountdownSeconds + " seconds, and then the PC sleeps. "
                + "It offers up to " + SleepDeadline.MostMinutes + " minutes of extra time instead, twice a night.", 16, 76, inner, 64);

            Note(tiers, "Sound", 16, 158);
            tierSound = new Dropdown { Bounds = new Rectangle(96, 152, col - 16 - 38 - 8 - 96, 30), CanRemove = index => CustomSoundAt(index, true) >= 0 };
            tierSound.Changed += (s, e) =>
            {
                int tier = tierTabs.Selected;
                if (loading || !TakeSoundChoice(tierSound, true, ref settings.NagSounds[tier], ref settings.NagSoundFiles[tier])) return;
                TierSettingChanged(s, e);
                PreviewTierSound();
            };
            tierSound.Removed += index => RemoveSound(CustomSoundAt(index, true));
            tiers.Controls.Add(tierSound);
            tierSoundPreview = new FlatButton { PlayGlyph = true, Bounds = new Rectangle(col - 16 - 38, 152, 38, 30) };
            tierSoundPreview.Click += (s, e) => PreviewTierSound();
            tiers.Controls.Add(tierSoundPreview);

            Note(tiers, "Volume", 16, 196);
            tierVolume = new Slider { Bounds = new Rectangle(96, 190, col - 16 - 96 - 56, 28) };
            tierVolume.Changed += TierSettingChanged;
            tierVolume.Released += (s, e) => PreviewTierSound();
            tiers.Controls.Add(tierVolume);
            tierVolumeValue = ValueLabel(tiers, col - 16 - 50, 190, 50, 28);

            var schedule = new Card { Text = "Schedule", Bounds = new Rectangle(right, 0, col, ScheduleHeight) };
            page.Controls.Add(schedule);
            nagToggle = AddToggle(schedule, "Nag me to go to bed", 16, 28, inner);
            counterToggle = AddToggle(schedule, "Overtime counter", 16, 56, inner - 34);
            tips.SetToolTip(counterToggle, "A counter on the screen, in the top-right corner by default: the time until your ideal bedtime, then the time past it.");
            counterText = new TextButton { Bounds = new Rectangle(col - 16 - 26, 56, 26, 26) };
            counterText.Click += (s, e) => EditCounter();
            tips.SetToolTip(counterText, "Edit the counter: colours, opacity, and position. Right-click to reset them.");
            AddResetMenu(counterText, () => !CounterLookOf(settings).Equals(CounterLookOf(new Settings())), () => SetCounterLook(CounterLookOf(new Settings())));
            schedule.Controls.Add(counterText);
            Divider(schedule, 16, 92, inner);
            Note(schedule, "Start nagging", 16, 110);
            nagFrom = AddStepper(schedule, col - 16 - 140, 104, 140, 0, TimeWindow.MinutesPerDay, 15, TimeWindow.Format, wraps: true);
            Note(schedule, "Ideal bedtime", 16, 148);
            nagBedtime = AddStepper(schedule, col - 16 - 140, 142, 140, 0, TimeWindow.MinutesPerDay, 15, TimeWindow.Format, wraps: true);
            Note(schedule, "Stop nagging at", 16, 186);
            nagTo = AddStepper(schedule, col - 16 - 140, 180, 140, 0, TimeWindow.MinutesPerDay, 15, TimeWindow.Format, wraps: true);
            Note(schedule, "Harshness", 16, 226);
            harshness = new Slider { Bounds = new Rectangle(100, 220, col - 16 - 100 - 56, 28) };
            harshness.Changed += SettingChanged;
            schedule.Controls.Add(harshness);
            harshnessValue = ValueLabel(schedule, col - 16 - 50, 220, 50, 28);
            tips.SetToolTip(harshness, "How much a late night speeds up the nags on the nights after it.");
            scheduleLockHint = Hint(schedule, "Pause nags to change the times or turn nagging off.", 16, 256, inner, 20);
            scheduleLockHint.ForeColor = Theme.Amber;

            var ladder = new Card { Text = "Ladder", Bounds = new Rectangle(right, ScheduleHeight + gap, col, pageHeight - ScheduleHeight - gap) };
            page.Controls.Add(ladder);
            habit = new Label
            {
                ForeColor = Theme.Muted, Font = Theme.Regular(8.75f), TextAlign = ContentAlignment.MiddleRight, Cursor = Cursors.Hand,
                Bounds = new Rectangle(16, 26, inner, 20),
            };
            habit.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowHistory(); };
            tips.SetToolTip(habit, "Your last 30 nights at the PC, which set how fast the nags climb after your ideal bedtime. Click to see each night, or right-click to clear the history.");
            var clearItem = AddResetMenu(habit, () => !NagsLocked && nights.ToLines().Any(), () => ClearHistory(this), "Clear history");
            habit.ContextMenuStrip.Opening += (s, e) => clearItem.Text = NagsLocked ? "Clear history (pause nags first)" : "Clear history";
            ladder.Controls.Add(habit);
            for (int i = 0; i < tierRows.Length; i++)
            {
                var tier = (NagTier)i;
                int top = 52 + i * 44;
                tierRows[i] = new TierRow { Bounds = new Rectangle(12, top, inner - 42, 40), Cursor = Cursors.Hand };
                tierRows[i].Click += (s, e) => tierTabs.Selected = (int)tier;
                ladder.Controls.Add(tierRows[i]);
                var preview = new FlatButton { PlayGlyph = true, Bounds = new Rectangle(col - 16 - 38, top + 3, 38, 34) };
                preview.Click += (s, e) => Nag(tier);
                ladder.Controls.Add(preview);
            }
        }

        void BuildSettingsPage(Panel page, int m, int right, int col, int gap)
        {
            int inner = col - 32;

            var startup = new Card { Text = "Startup", Bounds = new Rectangle(m, 0, col, 72) };
            page.Controls.Add(startup);
            autostart = new Toggle { Text = "Start with Windows", Bounds = new Rectangle(16, 30, inner, 26) };
            autostart.Changed += (s, e) =>
            {
                if (loading) return;
                try { Autostart.Enabled = autostart.Checked; }
                catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Security.SecurityException || ex is IOException)
                {
                    MessageBox.Show("Could not change autostart:\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            startup.Controls.Add(autostart);

            var resume = new Card { Text = "Auto-start", Bounds = new Rectangle(m, startup.Bottom + gap, col, 122) };
            page.Controls.Add(resume);
            nagAutoStart = AddToggle(resume, "Resume paused nags at", 16, 32, inner - 150);
            nagAutoStartAt = AddStepper(resume, col - 16 - 140, 30, 140, 0, TimeWindow.MinutesPerDay, 15, TimeWindow.Format, wraps: true);
            Hint(resume, "At this time each day, a pause ends by itself, so a pause skips one night only.", 16, 72, inner, 40);

            var reset = new Card { Text = "Reset", Bounds = new Rectangle(m, resume.Bottom + gap, col, 112) };
            page.Controls.Add(reset);
            resetButton = new FlatButton { Text = "Reset all settings to default", Bounds = new Rectangle(16, 32, 230, 32) };
            resetButton.Click += (s, e) => ResetAll();
            reset.Controls.Add(resetButton);
            Hint(reset, "Sets every setting on every tab back to its default.", 16, 74, inner, 20);

            settingsLockHint = Hint(page, "Nagging is on. Pause nags to change the auto-start or the nag lock, or to reset.", m, reset.Bottom + gap, col, 40);
            settingsLockHint.ForeColor = Theme.Amber;

            var lockCard = new Card { Text = "Nag lock", Bounds = new Rectangle(right, 0, col, reset.Bottom) };
            page.Controls.Add(lockCard);
            nagLock = AddToggle(lockCard, "Retype a text to pause nags", 16, 28, inner);
            Note(lockCard, "Text to retype", 16, 66, Theme.Muted);
            nagLockWords = new Label { ForeColor = Theme.Muted, TextAlign = ContentAlignment.TopRight, Bounds = new Rectangle(col - 16 - 150, 66, 150, 20) };
            lockCard.Controls.Add(nagLockWords);
            nagLockText = new CueTextBox
            {
                Cue = PauseLock.DefaultText, Multiline = true, ScrollBars = ScrollBars.Vertical, BackColor = Theme.Field, ForeColor = Theme.Text,
                BorderStyle = BorderStyle.FixedSingle, Bounds = new Rectangle(16, 90, inner, reset.Bottom - 90 - 64),
            };
            nagLockText.HandleCreated += (s, e) => Theme.DarkScrollBars(nagLockText.Handle);
            nagLockText.TextChanged += (s, e) =>
            {
                if (loading) return;
                settings.NagLockText = PauseLock.Normalize(nagLockText.Text);
                SaveSettings();
                ShowLockWords();
            };
            lockCard.Controls.Add(nagLockText);
            Hint(lockCard, "Leave the box empty for the built-in text. Line breaks count as spaces.", 16, reset.Bottom - 56, inner, 40);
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

        ToolStripMenuItem AddResetMenu(Control target, Func<bool> changed, Action reset, string text = "Reset to default")
        {
            var item = new ToolStripMenuItem(text, null, (s, e) => reset()) { Padding = new Padding(4, 5, 4, 5) };
            target.ContextMenuStrip = new ContextMenuStrip { Renderer = new DarkMenuRenderer(), ShowImageMargin = false, Font = Theme.Regular(9.5f) };
            target.ContextMenuStrip.Items.Add(item);
            target.ContextMenuStrip.Opening += (s, e) => item.Enabled = changed();
            return item;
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
            var label = new Label { Font = Theme.Bold(10f), TextAlign = ContentAlignment.MiddleRight, Bounds = new Rectangle(x, y, width, height) };
            parent.Controls.Add(label);
            return label;
        }

        Toggle AddToggle(Control parent, string text, int x, int y, int width)
        {
            var toggle = new Toggle { Text = text, Bounds = new Rectangle(x, y, width, 26) };
            toggle.Changed += SettingChanged;
            parent.Controls.Add(toggle);
            return toggle;
        }

        Stepper AddStepper(Control parent, int x, int y, int width, int min, int max, int step, Func<int, string> format, bool wraps = false,
            EventHandler changed = null)
        {
            var stepper = new Stepper
            {
                Bounds = new Rectangle(x, y, width, 30), Font = Theme.Bold(9.5f),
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
            pauseItem = new ToolStripMenuItem("", null, (s, e) => TogglePause()) { Padding = new Padding(4, 5, 4, 5) };
            menu.Items.Add(pauseItem);
            menu.Items.Add(new ToolStripSeparator());
            quitItem = new ToolStripMenuItem("", null, (s, e) => Quit()) { Padding = new Padding(4, 5, 4, 5) };
            menu.Items.Add(quitItem);

            tray.ContextMenuStrip = menu;
            tray.Icon = trayNormal;
            tray.Text = Text;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) ShowWindow(); };
            tray.Visible = true;
        }


        void PushToUi()
        {
            loading = true;
            quietToggle.Checked = settings.Quiet;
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
            nagAutoStart.Checked = settings.NagAutoStart;
            nagAutoStartAt.Value = settings.NagAutoStartAt;
            nagLock.Checked = settings.NagLock;
            nagLockText.Text = settings.NagLockText;
            autostart.Checked = Autostart.Enabled;
            loading = false;
            ShowLockWords();
            FillDevices();
            ShowTierSettings();
        }

        void PullFromUi()
        {
            settings.Quiet = quietToggle.Checked;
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
            settings.NagAutoStart = nagAutoStart.Checked;
            settings.NagAutoStartAt = nagAutoStartAt.Value;
            settings.NagLock = nagLock.Checked;
            // Turning nagging back on later must not find it still paused from before.
            if (!settings.Nag) nagPaused = false;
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
            if (MessageBox.Show(this, "Reset all settings on every tab to their defaults? This cannot be undone.", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            // The nag window can start while the question is open.
            if (NagsLocked) return;
            bool micChanged = settings.Device.Length > 0;
            settings = new Settings();
            nagPaused = false;
            SaveSettings();
            PushToUi();
            if (micChanged) RestartMic();
            else Tick();
        }

        bool ClearHistory(IWin32Window owner)
        {
            // Nags can lock while the history window is open: auto-start ends the pause, or the nag window starts.
            if (NagsLocked) return false;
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
            using (var dialog = new HistoryDialog(nights.History(nagger.NightOf(now)), summary, NagsLocked ? null : (Func<IWin32Window, bool>)ClearHistory))
                dialog.ShowDialog(this);
        }

        void UpdateHabit(DateTime now)
        {
            var tonight = nagger.NightOf(now);
            var lateness = nights.Lateness(tonight);
            nagger.RampLength = NightLog.Ramp(lateness, settings.NagHarshness, nights.Improvement(tonight));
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
            harshness.Enabled = counterToggle.Enabled = counterText.Enabled = settings.Nag;
            bool locked = NagsLocked;
            if (locked != shownLocked) GuardProcess(locked);
            shownLocked = locked;
            nagToggle.Enabled = nagFrom.Enabled = nagBedtime.Enabled = nagTo.Enabled = !locked;
            nagAutoStart.Enabled = nagLock.Enabled = resetButton.Enabled = !locked;
            nagAutoStartAt.Enabled = !locked && settings.NagAutoStart;
            // ReadOnly, not Enabled: a disabled text box ignores BackColor and turns light grey.
            nagLockText.ReadOnly = locked;
            nagLockText.ForeColor = locked ? Theme.Dim : Theme.Text;
            scheduleLockHint.Visible = settingsLockHint.Visible = locked;
            pauseButton.Enabled = pauseItem.Enabled = settings.Nag;
            pauseButton.Text = pauseItem.Text = nagPaused ? "Resume nags" : "Pause nags";
            quitItem.Enabled = !locked;
            quitItem.Text = locked ? "Quit (pause nags first)" : "Quit";
            counterText.Visible = settings.NagCounter;
            harshnessValue.Text = settings.NagHarshness + " %";
            int tier = tierTabs.Selected;
            tierVolumeValue.Text = settings.NagVolumes[tier] + " %";
            tierVolume.Enabled = tierSoundPreview.Enabled = settings.NagSounds[tier] != Settings.NoSound;
            bool relentless = tier == (int)NagTier.Relentless;
            tierIntervalNote.Visible = tierInterval.Visible = tierAlertNote.Visible = tierAlert.Visible = !relentless;
            relentlessHint.Visible = relentless;
            tierBannerColor.Visible = !relentless && settings.NagBanners[tier];
            tierText.Visible = !relentless && TierAlerts.Any(alert => alert[tier]);
            tierBannerColor.Color = ColorTranslator.FromHtml(settings.NagBannerColors[tier]);
        }


        bool QuietActive(DateTime now) =>
            settings.Quiet && (!settings.QuietScheduled || TimeWindow.Contains(settings.QuietFrom, settings.QuietTo, now.TimeOfDay));

        bool NagActive(DateTime now) => !nagPaused && settings.Nag && nagger.IsActive(now);

        /// <summary>While nags run, every way to stop them waits for a pause, and a pause asks for the lock text.</summary>
        bool NagsLocked => NagActive(DateTime.Now);

        DateTime PauseEnd => TimeWindow.NextAt(pausedAt, settings.NagAutoStartAt);

        void Tick()
        {
            var now = DateTime.Now;
            if (nagPaused && settings.NagAutoStart && now >= PauseEnd)
            {
                nagPaused = false;
                Apply();
            }
            if (NagsLocked != shownLocked) Apply();
            UpdateMic(now);
            if (settings.Nag && nagger.IsActive(now))
            {
                bool changed = nights.Observe(nagger, now, now - UserIdle.Duration);
                if (nagPaused) changed |= nights.MarkPaused(nagger, now);
                if (changed) SaveNights();
            }
            UpdateHabit(now);
            var deadline = SleepTonight(now);
            if (SleepCountingDown && !NagActive(now)) sleepPanel.Release();
            if (NagActive(now) && !desktop.Hidden && UserIdle.Duration < InUseWithin)
            {
                if (NagLadder.TierAt(nagger.IntensityAt(now)) == NagTier.Relentless)
                {
                    if (!deadline.InExtraTime(now) && !SleepCountingDown) ShowSleepPanel(test: false);
                }
                else
                {
                    var tier = nagger.Poll(now);
                    if (tier != null) Nag(tier.Value);
                }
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
            detector.AlertLengthSeconds = AlertLength(settings.Banner).TotalSeconds;
            if (settings.Notification)
                tray.ShowBalloonTip(4000, LoudTitle(NotificationAlert, settings.NotificationTitle), LoudBody(NotificationAlert, settings.NotificationBody), ToolTipIcon.Warning);
            if (settings.SoftFullScreen) ShowLoudSoftCover();
            if (settings.FullScreen)
                ShowCover(LoudTitle(FullCoverAlert, settings.FullScreenTitle), LoudBody(FullCoverAlert, settings.FullScreenBody),
                    Ink(settings.FullScreenTextColor, settings.FullScreenTextOpacity), settings.FullScreenOpacity, settings.FullScreenX, settings.FullScreenY);
            // After the cover, because the window shown last goes on top of the other always-on-top windows.
            if (settings.Banner) FlashLoudBanner();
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


        void Nag(NagTier tier)
        {
            if (tier == NagTier.Relentless)
            {
                ShowSleepPanel(test: true);
                return;
            }
            int index = (int)tier;
            if (settings.NagNotifications[index])
                tray.ShowBalloonTip(8000, NagTitle(tier, NotificationAlert, settings.NagNotificationTitles), NagBody(tier, NotificationAlert, settings.NagNotificationBodies),
                    tier >= NagTier.Harsh ? ToolTipIcon.Warning : ToolTipIcon.Info);
            if (settings.NagSoftFullScreens[index]) ShowNagSoftCover(tier);
            if (settings.NagFullScreens[index])
                ShowCover(NagTitle(tier, FullCoverAlert, settings.NagFullScreenTitles), NagBody(tier, FullCoverAlert, settings.NagFullScreenBodies),
                    Ink(settings.NagFullScreenTextColors[index], settings.NagFullScreenTextOpacities[index]), settings.NagFullScreenOpacities[index],
                    settings.NagFullScreenXs[index], settings.NagFullScreenYs[index]);
            // After the cover, because the window shown last goes on top of the other always-on-top windows.
            if (settings.NagBanners[index]) FlashNagBanner(tier);
            PlayNagSound(index);
        }

        void PlayNagSound(int tier)
        {
            if (settings.NagSounds[tier] != Settings.NoSound)
                Sounds.Play(settings.NagSounds[tier], settings.NagSoundFiles[tier], settings.NagVolumes[tier] / 100.0);
        }

        void ShowCover(string title, string body, Color ink, int opacity, double x, double y)
        {
            if (overlay == null || overlay.IsDisposed) overlay = new NagOverlay();
            overlay.Present(title, body, ink, opacity, x, y);
        }

        bool CoverShowing => overlay != null && !overlay.IsDisposed && overlay.Visible;

        bool SleepPanelShowing => sleepPanel != null && !sleepPanel.IsDisposed && sleepPanel.Visible;

        bool SleepCountingDown => SleepPanelShowing && !sleepPanel.Test;

        /// <summary>A test never replaces a countdown, but a countdown replaces a test, so a test cannot hold off the sleep.</summary>
        void ShowSleepPanel(bool test)
        {
            if (SleepPanelShowing && (test || !sleepPanel.Test)) return;
            if (!SleepPanelShowing)
            {
                sleepPanel = new SleepPanel();
                sleepPanel.Taken += TakeExtraTime;
                sleepPanel.Expired += SleepPC;
            }
            sleepPanel.Present(test, sleep.OffersLeft);
            PlayNagSound((int)NagTier.Relentless);
        }

        SleepDeadline SleepTonight(DateTime now)
        {
            var night = nagger.NightOf(now);
            if (sleep.Night != night)
            {
                sleep = new SleepDeadline(night);
                Delete(SleepPath);
            }
            return sleep;
        }

        void TakeExtraTime(int minutes)
        {
            var now = DateTime.Now;
            SleepTonight(now).Take(now, minutes);
            WriteLines(SleepPath, new[] { sleep.ToLine() });
            Tick();
        }

        // Sleep can be turned off on a PC. A lock still ends the session there, and signing in again starts a new countdown.
        static void SleepPC()
        {
            if (!Application.SetSuspendState(PowerState.Suspend, false, false)) LockWorkStation();
        }

        [DllImport("user32.dll")] static extern bool LockWorkStation();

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

        void PreviewTierSound() => PlayNagSound(tierTabs.Selected);

        /// <summary>The per-tier on/off lists, in <see cref="AlertNames"/> order.</summary>
        bool[][] TierAlerts => new[] { settings.NagNotifications, settings.NagBanners, settings.NagSoftFullScreens, settings.NagFullScreens };

        string Describe(NagTier tier)
        {
            var alerts = TierAlerts;
            var parts = tier == NagTier.Relentless ? new List<string> { "Sleep countdown" } : AlertNames.Where((name, alert) => alerts[alert][(int)tier]).ToList();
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
            string text = NagMessages.CounterText(left);
            if (sleep.InExtraTime(now)) text += "\n" + NagMessages.SleepText(sleep.SleepAt.Value - now);
            counter.Display(Screen.FromPoint(Cursor.Position), text,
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
            else if (nagPaused)
            {
                nagReadout.Display("Paused", "", "", Theme.Amber);
                nagBar.Level = 0;
                nextNag.Text = settings.NagAutoStart ? "Paused until " + TimeWindow.Format((int)PauseEnd.TimeOfDay.TotalMinutes) + "." : "Paused. Resume to nag again.";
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
                nextNag.Text = currentTier == NagTier.Relentless ? SleepStatus(now)
                    : minutes <= 1 ? "Next nag within a minute." : "Next nag in " + minutes + " min.";
            }

            rampStart.Text = TimeWindow.Format(settings.NagFrom) + " start";
            rampEnd.Text = "full force " + TimeWindow.Format(settings.NagFrom + (int)nagger.TierOffset(NagTier.Relentless).TotalMinutes);
            var windowLength = TimeWindow.Length(settings.NagFrom, settings.NagTo);
            for (int i = 0; i < tierRows.Length; i++)
            {
                var tier = (NagTier)i;
                var offset = nagger.TierOffset(tier);
                string time = offset < windowLength ? "from " + TimeWindow.Format(settings.NagFrom + (int)offset.TotalMinutes) : "not reached";
                string detail = Describe(tier) + (tier == NagTier.Relentless ? "" : ", every " + settings.NagIntervals[i] + " min");
                tierRows[i].Display(tier.ToString(), time, detail, Theme.TierColor(tier), i != tierTabs.Selected);
            }
        }

        string SleepStatus(DateTime now) =>
            sleep.InExtraTime(now) ? "The PC sleeps at " + TimeWindow.Format((int)sleep.SleepAt.Value.TimeOfDay.TotalMinutes) + "."
            : sleep.OffersLeft > 0 ? "Using the PC now asks for extra time."
            : "Using the PC now starts the sleep countdown.";


        void ShowStatus(DateTime now)
        {
            bool quiet = QuietActive(now), nag = NagActive(now), nagsPaused = settings.Nag && nagPaused;
            int? next = NextStart(now);
            string text;
            Color color;
            if (quiet && micError != null)
            {
                text = "No microphone";
                color = Theme.Red;
            }
            else if (quiet || nag)
            {
                var tier = NagLadder.TierAt(nagger.IntensityAt(now));
                text = quiet && nag ? "Listening · " + tier : nag ? "Bedtime: " + tier : nagsPaused ? "Listening · nags paused" : "Listening";
                color = nag ? Theme.TierColor(tier) : Theme.Green;
            }
            else if (nagsPaused)
            {
                text = "Nags paused";
                color = Theme.Amber;
            }
            else
            {
                text = next == null ? "Off" : "Idle until " + TimeWindow.Format(next.Value);
                color = Theme.Muted;
            }

            status.Text = text;
            status.Tint = color;
            tray.Text = "Midnight Manager – " + text;
        }

        /// <summary>The start of whichever enabled window comes next, or null when neither feature can start by itself.</summary>
        int? NextStart(DateTime now)
        {
            var starts = new List<int>();
            if (settings.Quiet) starts.Add(settings.QuietFrom);
            if (settings.Nag && !nagPaused) starts.Add(settings.NagFrom);
            int minute = now.Hour * 60 + now.Minute;
            return starts.Count == 0 ? (int?)null : starts.OrderBy(start => TimeWindow.Elapsed(minute, TimeSpan.FromMinutes(start))).First();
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
            if (askingPause || !settings.Nag) return;
            if (NagsLocked && settings.NagLock && !EarnPause()) return;
            nagPaused = !nagPaused;
            pausedAt = DateTime.Now;
            Apply();
            Tick();
        }

        bool EarnPause()
        {
            askingPause = true;
            string until = settings.NagAutoStart ? "until " + TimeWindow.Format(settings.NagAutoStartAt) : "until you resume them";
            string text = PauseLock.TextOf(settings.NagLockText);
            using (var dialog = new TypingDialog("Pause nags", "To pause nags " + until + ", type this text exactly.", text))
            {
                bool earned = dialog.ShowDialog(Visible ? this : null) == DialogResult.OK;
                askingPause = false;
                return earned;
            }
        }

        void ShowLockWords() => nagLockWords.Text = PauseLock.WordsText(PauseLock.WordCount(PauseLock.TextOf(settings.NagLockText)));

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
            // WinForms reports a close request from any other process this way, for example taskkill without /f.
            if (e.CloseReason == CloseReason.TaskManagerClosing && NagsLocked)
            {
                e.Cancel = true;
                tray.ShowBalloonTip(4000, "Midnight Manager is still running",
                    "Nags are locked, so it refused to close. Pause nags first, then quit from the tray icon.", ToolTipIcon.Warning);
                return;
            }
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
            Delete(LockedPath);
            base.OnFormClosed(e);
            // Sign-out and shutdown close the window directly; with no window left the app must not linger in the tray.
            Application.ExitThread();
        }
    }
}
