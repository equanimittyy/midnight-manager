namespace MidnightManager.Core
{
    /// <summary>The built-in nag text for each tier. {time} stands for the clock time.</summary>
    public static class NagMessages
    {
        static readonly string[] Titles = { "Bedtime soon", "Time for bed", "Go to sleep", "GO TO BED" };

        static readonly string[] Bodies =
        {
            "It's {time}. A good time to start winding down.",
            "It's {time}. Save your work and head to bed.",
            "It's {time}. Tomorrow-you is going to hate this.",
            "It's {time}. Turn it off and go to sleep.",
        };

        public static string Title(NagTier tier) => Titles[(int)tier];

        public static string Body(NagTier tier) => Bodies[(int)tier];
    }
}
