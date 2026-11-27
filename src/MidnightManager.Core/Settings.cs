using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace MidnightManager.Core
{
    /// <summary>
    /// User settings, stored as one "Name=value" line per public field. A missing, unknown, or broken
    /// line falls back to the default, so an old or hand-edited file never stops the app from starting.
    /// </summary>
    public sealed class Settings
    {
        /// <summary>The app synthesizes this many alert sounds; SoundId indexes them.</summary>
        public const int SoundCount = 6;

        public string Device = "";
        public int Threshold = 65;
        public int AlertAfterSeconds = 3;
        public int AlertPauseSeconds = 30;
        public bool QuietScheduled = true;
        public int QuietFrom = 22 * 60;
        public int QuietTo = 7 * 60;
        public bool Banner = true;
        public bool Notification = false;
        public bool Sound = true;
        public int SoundId = 0;
        public int Volume = 60;

        public bool Nag = true;
        public int NagFrom = 23 * 60;
        public int NagTo = 6 * 60;
        public int NagRampMinutes = 180;
        public bool NagSound = true;

        static FieldInfo[] Fields => typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance);

        public static Settings Parse(IEnumerable<string> lines)
        {
            var settings = new Settings();
            var fields = Fields.ToDictionary(f => f.Name);
            foreach (var line in lines)
            {
                int eq = line.IndexOf('=');
                if (eq <= 0 || !fields.TryGetValue(line.Substring(0, eq).Trim(), out var field)) continue;
                string text = line.Substring(eq + 1).Trim();

                if (field.FieldType == typeof(string)) field.SetValue(settings, text);
                else if (field.FieldType == typeof(int) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) field.SetValue(settings, i);
                else if (field.FieldType == typeof(bool) && bool.TryParse(text, out bool b)) field.SetValue(settings, b);
            }
            settings.Clamp();
            return settings;
        }

        public IEnumerable<string> ToLines()
        {
            return Fields.Select(f => f.Name + "=" + Convert.ToString(f.GetValue(this), CultureInfo.InvariantCulture));
        }

        void Clamp()
        {
            Threshold = Limit(Threshold, 0, 100);
            AlertAfterSeconds = Limit(AlertAfterSeconds, 1, 30);
            AlertPauseSeconds = Limit(AlertPauseSeconds, 5, 600);
            QuietFrom = Limit(QuietFrom, 0, TimeWindow.MinutesPerDay - 1);
            QuietTo = Limit(QuietTo, 0, TimeWindow.MinutesPerDay - 1);
            SoundId = Limit(SoundId, 0, SoundCount - 1);
            Volume = Limit(Volume, 0, 100);
            NagFrom = Limit(NagFrom, 0, TimeWindow.MinutesPerDay - 1);
            NagTo = Limit(NagTo, 0, TimeWindow.MinutesPerDay - 1);
            NagRampMinutes = Limit(NagRampMinutes, 30, 8 * 60);
        }

        static int Limit(int value, int min, int max) => Math.Max(min, Math.Min(max, value));
    }
}
