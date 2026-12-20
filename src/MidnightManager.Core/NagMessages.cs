using System;

namespace MidnightManager.Core
{
    /// <summary>
    /// The built-in nag text for each alert and tier, and the text of the overtime counter. The alert index follows the
    /// app's alert list: notification, banner, soft full screen, full screen. {time} stands for the clock time.
    /// </summary>
    public static class NagMessages
    {
        static readonly string[][] Titles =
        {
            new[] { "Getting late", "Wrap it up", "Still up?", "Bed. Now." },
            new[] { "Bedtime soon", "Time for bed", "Go to sleep", "GO TO BED" },
            new[] { "Lights down", "Your bed is waiting", "This is your sign", "Screen off" },
            new[] { "Take a break", "Time to stop", "Enough for tonight", "STOP. GO TO BED." },
        };

        static readonly string[][] Bodies =
        {
            new[]
            {
                "It's {time}. Start finishing up.",
                "It's {time}. Finish this one thing, then bed.",
                "It's {time}. You should be asleep by now.",
                "It's {time}. Close everything and go to sleep.",
            },
            new[]
            {
                "It's {time}. A good time to start winding down.",
                "It's {time}. Save your work and head to bed.",
                "It's {time}. Tomorrow-you is going to hate this.",
                "It's {time}. Turn it off and go to sleep.",
            },
            new[]
            {
                "It's {time}. The day is done. Start winding down.",
                "It's {time}. Finish up and get some sleep.",
                "It's {time}. Every minute now comes out of your sleep.",
                "It's {time}. Nothing here is worth losing more sleep.",
            },
            new[]
            {
                "It's {time}. Step away from the screen and think about bed.",
                "It's {time}. Save your work, close up, and go to bed.",
                "It's {time}. Nothing on this screen beats the sleep you're losing.",
                "It's {time}. Turn it off. Go to sleep. Now.",
            },
        };

        public static string Title(NagTier tier, int alert) => Titles[alert][(int)tier];

        public static string Body(NagTier tier, int alert) => Bodies[alert][(int)tier];

        // Rounds up before the bedtime, so the countdown never reads 0 min while the bedtime is still ahead.
        public static string CounterText(TimeSpan untilBedtime) => untilBedtime > TimeSpan.Zero
            ? "Bedtime in " + Duration((int)Math.Ceiling(untilBedtime.TotalMinutes))
            : Duration((int)Math.Floor(-untilBedtime.TotalMinutes)) + " past bedtime";

        public static string SleepText(TimeSpan untilSleep) => "Sleep in " + Duration((int)Math.Ceiling(untilSleep.TotalMinutes));

        static string Duration(int minutes) =>
            minutes < 60 ? minutes + " min" : minutes / 60 + " h" + (minutes % 60 == 0 ? "" : " " + minutes % 60 + " min");
    }
}
