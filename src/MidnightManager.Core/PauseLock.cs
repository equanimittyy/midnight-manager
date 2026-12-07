using System;
using System.Linq;

namespace MidnightManager.Core
{
    /// <summary>
    /// The text that the user retypes to pause nags. The settings file holds one line per value, so the text keeps no
    /// line breaks: every run of white space counts as one space, in the stored text and in the typed text.
    /// </summary>
    public static class PauseLock
    {
        public const int PenaltyPerPause = 50, MaxWords = 500;

        // Short, common words, so the penalty costs typing time rather than spelling skill.
        static readonly string[] PenaltyWords =
        {
            "apple", "bed", "blanket", "book", "bright", "calm", "chair", "clock", "cloud", "cold", "dark", "dawn", "deep", "door",
            "dream", "dusk", "early", "eyes", "field", "floor", "glass", "green", "hall", "heavy", "hill", "home", "hour", "house",
            "lake", "lamp", "late", "leaf", "light", "long", "low", "moon", "morning", "night", "north", "ocean", "open", "paper",
            "path", "pillow", "plain", "quiet", "rain", "rest", "river", "road", "room", "round", "salt", "sand", "sheet", "shore",
            "short", "silent", "sleep", "slow", "small", "snow", "soft", "south", "star", "still", "stone", "storm", "street", "sun",
            "table", "tea", "tired", "town", "tree", "valley", "wall", "warm", "water", "wave", "west", "wind", "window", "winter",
            "wood", "yawn", "yellow", "yesterday",
        };

        public const string DefaultText =
            "I am choosing to stay up tonight instead of going to bed. I know that every hour I lose now comes out of " +
            "tomorrow, and that tomorrow I will be tired, slow, and short with the people around me. I know that nothing " +
            "on this screen is so urgent that it cannot wait until the morning. If I am typing this only to make the " +
            "reminders stop, I should close the computer instead and go to sleep. I am making this choice on purpose, " +
            "and tomorrow I will not blame anyone else for how tired I feel when I wake up.";

        public static string Normalize(string text) => string.Join(" ", text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));

        public static string TextOf(string custom)
        {
            string text = Normalize(custom);
            return text.Length > 0 ? text : DefaultText;
        }

        public static int Matched(string target, string typed)
        {
            string want = Normalize(target), got = Normalize(typed);
            int length = Math.Min(want.Length, got.Length), index = 0;
            while (index < length && want[index] == got[index]) index++;
            return index;
        }

        public static bool Matches(string target, string typed) => Normalize(target) == Normalize(typed);

        public static int WordCount(string text) => Normalize(text).Split(' ').Count(word => word.Length > 0);

        public static int PenaltyCount(string text, int pausedNights) =>
            Math.Max(0, Math.Min(PenaltyPerPause * pausedNights, MaxWords - WordCount(text)));

        /// <summary>The penalty words are random each time, so they cannot be learned by heart.</summary>
        public static string WithPenalty(string text, int pausedNights, Random random)
        {
            var words = Enumerable.Range(0, PenaltyCount(text, pausedNights)).Select(_ => PenaltyWords[random.Next(PenaltyWords.Length)]);
            return string.Join(" ", new[] { Normalize(text) }.Concat(words));
        }
    }
}
