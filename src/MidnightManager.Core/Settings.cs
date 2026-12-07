using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;

namespace MidnightManager.Core
{
    /// <summary>
    /// User settings, stored as one "Name=value" line per public field. A missing, unknown, or broken
    /// line falls back to the default, so an old or hand-edited file never stops the app from starting.
    /// </summary>
    public sealed class Settings
    {
        public const int SoundCount = 6;
        /// <summary>The sound index that plays one of the user's own files (SoundFile, or the tier's NagSoundFiles entry).</summary>
        public const int CustomSound = SoundCount;
        public const int NoSound = -1;
        // Indexes into the app's sound list: Alert for quiet hours, and Ding, Phone and Alarm for the nag tiers.
        const int DefaultSoundId = 2;
        static readonly int[] DefaultNagSounds = { NoSound, 0, 4, 5 };
        public const string DefaultBannerColor = "#B0343C";
        public const string DefaultNagCounterColor = "#FFFFFF", DefaultNagOvertimeColor = "#FF3B30";
        public const string DefaultTextColor = "#FFFFFF";
        static readonly string[] DefaultNagBannerColors = { "#0369A1", "#6D28D9", "#C2410C", "#B91C1C" };
        public const int DefaultSoftFullScreenOpacity = 20;
        // A full cover fades its own Close button along with the tint, so it never goes fully invisible.
        public const int DefaultFullScreenOpacity = 95, MinFullScreenOpacity = 1;

        public bool Quiet = true;
        public string Device = "";
        public int Threshold = 65;
        public double AlertAfterSeconds = 3;
        public double AlertPauseSeconds = 30;
        public bool QuietScheduled = true;
        public int QuietFrom = 22 * 60;
        public int QuietTo = 7 * 60;
        public bool Banner = true;
        public string BannerColor = DefaultBannerColor;
        // Empty text means the built-in text.
        public string BannerTitle = "";
        public string BannerBody = "";
        public string NotificationTitle = "";
        public string NotificationBody = "";
        public string SoftFullScreenTitle = "";
        public string SoftFullScreenBody = "";
        public string FullScreenTitle = "";
        public string FullScreenBody = "";
        public bool Notification = false;
        public bool SoftFullScreen = false;
        public bool FullScreen = false;
        public int SoftFullScreenOpacity = DefaultSoftFullScreenOpacity;
        public int FullScreenOpacity = DefaultFullScreenOpacity;
        public string BannerTextColor = DefaultTextColor;
        public string SoftFullScreenTextColor = DefaultTextColor;
        public string FullScreenTextColor = DefaultTextColor;
        public int BannerTextOpacity = 100;
        public int SoftFullScreenTextOpacity = 100;
        public int FullScreenTextOpacity = 100;
        // Positions are Placement fractions.
        public double BannerX = 0.5;
        public double BannerY = 0.04;
        public double SoftFullScreenX = 0.5;
        public double SoftFullScreenY = 0.18;
        public double FullScreenX = 0.5;
        public double FullScreenY = 0.5;
        public bool Sound = true;
        public int SoundId = DefaultSoundId;
        public string SoundFile = "";
        // Every sound picker offers all of these files.
        public string[] CustomSounds = { };
        public int Volume = 60;

        public bool Nag = false;
        public int NagFrom = 20 * 60;
        public int NagBedtime = 21 * 60;
        public int NagTo = 5 * 60;
        public int NagHarshness = 50;
        public bool NagCounter = true;
        public string NagCounterColor = DefaultNagCounterColor;
        public string NagOvertimeColor = DefaultNagOvertimeColor;
        public int NagCounterOpacity = 100;
        public double NagCounterX = 1;
        public double NagCounterY = 0;
        public bool NagAutoStart = true;
        public int NagAutoStartAt = 12 * 60;
        public bool NagLock = true;
        // Empty text means the built-in text.
        public string NagLockText = "";
        // One entry per NagTier, Gentle first.
        public int[] NagIntervals = { 30, 15, 6, 3 };
        public bool[] NagNotifications = { true, false, false, false };
        public bool[] NagBanners = { false, true, true, false };
        public bool[] NagSoftFullScreens = { false, false, false, false };
        public bool[] NagFullScreens = { false, false, false, true };
        public int[] NagSoftFullScreenOpacities = Enumerable.Repeat(DefaultSoftFullScreenOpacity, 4).ToArray();
        public int[] NagFullScreenOpacities = Enumerable.Repeat(DefaultFullScreenOpacity, 4).ToArray();
        public string[] NagBannerTextColors = Enumerable.Repeat(DefaultTextColor, 4).ToArray();
        public string[] NagSoftFullScreenTextColors = Enumerable.Repeat(DefaultTextColor, 4).ToArray();
        public string[] NagFullScreenTextColors = Enumerable.Repeat(DefaultTextColor, 4).ToArray();
        public int[] NagBannerTextOpacities = { 100, 100, 100, 100 };
        public int[] NagSoftFullScreenTextOpacities = { 100, 100, 100, 100 };
        public int[] NagFullScreenTextOpacities = { 100, 100, 100, 100 };
        public double[] NagBannerXs = { 0.5, 0.5, 0.5, 0.5 };
        public double[] NagBannerYs = { 0.04, 0.04, 0.04, 0.04 };
        public double[] NagSoftFullScreenXs = { 0.5, 0.5, 0.5, 0.5 };
        public double[] NagSoftFullScreenYs = { 0.18, 0.18, 0.18, 0.18 };
        public double[] NagFullScreenXs = { 0.5, 0.5, 0.5, 0.5 };
        public double[] NagFullScreenYs = { 0.5, 0.5, 0.5, 0.5 };
        public int[] NagSounds = (int[])DefaultNagSounds.Clone();
        public string[] NagSoundFiles = { "", "", "", "" };
        public int[] NagVolumes = { 30, 35, 55, 75 };
        public string[] NagBannerColors = (string[])DefaultNagBannerColors.Clone();
        public string[] NagNotificationTitles = { "", "", "", "" };
        public string[] NagNotificationBodies = { "", "", "", "" };
        public string[] NagBannerTitles = { "", "", "", "" };
        public string[] NagBannerBodies = { "", "", "", "" };
        public string[] NagSoftFullScreenTitles = { "", "", "", "" };
        public string[] NagSoftFullScreenBodies = { "", "", "", "" };
        public string[] NagFullScreenTitles = { "", "", "", "" };
        public string[] NagFullScreenBodies = { "", "", "", "" };

        static FieldInfo[] Fields => typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance);

        public static Settings Parse(IEnumerable<string> lines)
        {
            var settings = new Settings();
            var fields = Fields.ToDictionary(f => f.Name);
            foreach (var line in lines)
            {
                int eq = line.IndexOf('=');
                if (eq <= 0 || !fields.TryGetValue(line.Substring(0, eq).Trim(), out var field)) continue;
                if (TryRead(field.FieldType, line.Substring(eq + 1).Trim(), field.GetValue(settings), out object value))
                    field.SetValue(settings, value);
            }
            settings.Clamp();
            return settings;
        }

        /// <summary>
        /// An array must have as many values as its default, so a per-tier list always covers every tier. An array
        /// whose default is empty can have any number of values.
        /// </summary>
        static bool TryRead(Type type, string text, object current, out object value)
        {
            value = null;
            if (type.IsArray)
            {
                var parts = SplitList(text);
                int length = ((Array)current).Length;
                if (length > 0 && parts.Count != length) return false;
                var array = Array.CreateInstance(type.GetElementType(), parts.Count);
                for (int index = 0; index < parts.Count; index++)
                {
                    if (!TryRead(type.GetElementType(), parts[index].Trim(), null, out object item)) return false;
                    array.SetValue(item, index);
                }
                value = array;
            }
            else if (type == typeof(string)) value = text;
            else if (type == typeof(int) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)) value = number;
            else if (type == typeof(double) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double real) && !double.IsNaN(real) && !double.IsInfinity(real)) value = real;
            else if (type == typeof(bool) && bool.TryParse(text, out bool flag)) value = flag;
            else if (type.IsEnum && Enum.GetNames(type).Contains(text)) value = Enum.Parse(type, text);
            return value != null;
        }

        public IEnumerable<string> ToLines()
        {
            return Fields.Select(f => f.Name + "=" + Write(f.GetValue(this)));
        }

        // List items are comma-separated, so a comma or backslash inside text is escaped with a backslash.
        static string Write(object value) => value is Array array
            ? string.Join(",", array.Cast<object>().Select(item => Write(item).Replace("\\", "\\\\").Replace(",", "\\,")))
            : Convert.ToString(value, CultureInfo.InvariantCulture);

        static List<string> SplitList(string text)
        {
            var parts = new List<string>();
            var part = new StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '\\' && i + 1 < text.Length) part.Append(text[++i]);
                else if (text[i] == ',')
                {
                    parts.Add(part.ToString());
                    part.Clear();
                }
                else part.Append(text[i]);
            }
            parts.Add(part.ToString());
            return parts;
        }

        void Clamp()
        {
            Threshold = Limit(Threshold, 0, 100);
            if (!IsHexColor(BannerColor)) BannerColor = DefaultBannerColor;
            AlertAfterSeconds = Limit(Math.Round(AlertAfterSeconds, 1), 0, 30);
            AlertPauseSeconds = Limit(Math.Round(AlertPauseSeconds, 1), 0, 600);
            QuietFrom = Limit(QuietFrom, 0, TimeWindow.MinutesPerDay - 1);
            QuietTo = Limit(QuietTo, 0, TimeWindow.MinutesPerDay - 1);
            SoundId = Limit(SoundId, 0, CustomSound);
            if (SoundId == CustomSound && SoundFile.Length == 0) SoundId = DefaultSoundId;
            Volume = Limit(Volume, 0, 100);
            SoftFullScreenOpacity = Limit(SoftFullScreenOpacity, 0, 100);
            FullScreenOpacity = Limit(FullScreenOpacity, MinFullScreenOpacity, 100);
            if (!IsHexColor(BannerTextColor)) BannerTextColor = DefaultTextColor;
            if (!IsHexColor(SoftFullScreenTextColor)) SoftFullScreenTextColor = DefaultTextColor;
            if (!IsHexColor(FullScreenTextColor)) FullScreenTextColor = DefaultTextColor;
            BannerTextOpacity = Limit(BannerTextOpacity, 0, 100);
            SoftFullScreenTextOpacity = Limit(SoftFullScreenTextOpacity, 0, 100);
            FullScreenTextOpacity = Limit(FullScreenTextOpacity, 0, 100);
            BannerX = Limit(BannerX, 0, 1);
            BannerY = Limit(BannerY, 0, 1);
            SoftFullScreenX = Limit(SoftFullScreenX, 0, 1);
            SoftFullScreenY = Limit(SoftFullScreenY, 0, 1);
            FullScreenX = Limit(FullScreenX, 0, 1);
            FullScreenY = Limit(FullScreenY, 0, 1);
            NagFrom = Limit(NagFrom, 0, TimeWindow.MinutesPerDay - 1);
            NagTo = Limit(NagTo, 0, TimeWindow.MinutesPerDay - 1);
            NagBedtime = Limit(NagBedtime, 0, TimeWindow.MinutesPerDay - 1);
            KeepBedtimeInWindow();
            NagHarshness = Limit(NagHarshness, 0, 100);
            if (!IsHexColor(NagCounterColor)) NagCounterColor = DefaultNagCounterColor;
            if (!IsHexColor(NagOvertimeColor)) NagOvertimeColor = DefaultNagOvertimeColor;
            NagCounterOpacity = Limit(NagCounterOpacity, 0, 100);
            NagCounterX = Limit(NagCounterX, 0, 1);
            NagCounterY = Limit(NagCounterY, 0, 1);
            NagAutoStartAt = Limit(NagAutoStartAt, 0, TimeWindow.MinutesPerDay - 1);
            for (int tier = 0; tier < NagSounds.Length; tier++)
            {
                NagSounds[tier] = Limit(NagSounds[tier], NoSound, CustomSound);
                if (NagSounds[tier] == CustomSound && NagSoundFiles[tier].Length == 0) NagSounds[tier] = DefaultNagSounds[tier];
                NagVolumes[tier] = Limit(NagVolumes[tier], 0, 100);
                NagSoftFullScreenOpacities[tier] = Limit(NagSoftFullScreenOpacities[tier], 0, 100);
                NagFullScreenOpacities[tier] = Limit(NagFullScreenOpacities[tier], MinFullScreenOpacity, 100);
                foreach (var positions in new[] { NagBannerXs, NagBannerYs, NagSoftFullScreenXs, NagSoftFullScreenYs, NagFullScreenXs, NagFullScreenYs })
                    positions[tier] = Limit(positions[tier], 0, 1);
                foreach (var colors in new[] { NagBannerTextColors, NagSoftFullScreenTextColors, NagFullScreenTextColors })
                    if (!IsHexColor(colors[tier])) colors[tier] = DefaultTextColor;
                foreach (var opacities in new[] { NagBannerTextOpacities, NagSoftFullScreenTextOpacities, NagFullScreenTextOpacities })
                    opacities[tier] = Limit(opacities[tier], 0, 100);
                NagIntervals[tier] = Limit(NagIntervals[tier], 1, TimeWindow.MinutesPerDay);
                if (!IsHexColor(NagBannerColors[tier])) NagBannerColors[tier] = DefaultNagBannerColors[tier];
            }
            // Adding the pickers' files carries over settings saved before this list existed. An empty list reads back
            // as one empty value.
            var seen = new HashSet<string>(Paths);
            CustomSounds = CustomSounds.Append(SoundFile).Concat(NagSoundFiles).Where(file => file.Length > 0 && seen.Add(file)).ToArray();
        }

        public int CustomSoundIndex(string file) => Array.FindIndex(CustomSounds, known => Paths.Equals(known, file));

        public void AddCustomSound(string file)
        {
            CustomSounds = CustomSounds.Append(file).ToArray();
            Clamp();
        }

        /// <summary>Takes the file off every picker. A picker that played it gets its default sound back.</summary>
        public void RemoveCustomSound(string file)
        {
            CustomSounds = CustomSounds.Where(known => !Paths.Equals(known, file)).ToArray();
            if (Paths.Equals(SoundFile, file)) SoundFile = "";
            for (int tier = 0; tier < NagSoundFiles.Length; tier++)
                if (Paths.Equals(NagSoundFiles[tier], file)) NagSoundFiles[tier] = "";
            Clamp();
        }

        /// <summary>Nag intensity climbs from the start time to the ideal bedtime, so the bedtime must be inside the window.</summary>
        public void KeepBedtimeInWindow()
        {
            if (!TimeWindow.Contains(NagFrom, NagTo, TimeSpan.FromMinutes(NagBedtime))) NagBedtime = NagFrom;
        }

        public static string DefaultNagBannerColor(NagTier tier) => DefaultNagBannerColors[(int)tier];

        static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;

        static int Limit(int value, int min, int max) => Math.Max(min, Math.Min(max, value));
        static double Limit(double value, double min, double max) => Math.Max(min, Math.Min(max, value));

        static bool IsHexColor(string text) => text.Length == 7 && text[0] == '#' && text.Skip(1).All(Uri.IsHexDigit);
    }
}
