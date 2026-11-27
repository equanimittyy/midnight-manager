using System;

namespace MidnightManager.Core
{
    public static class NagMessages
    {
        static readonly string[][] Titles =
        {
            new[] { "Bedtime soon", "It's getting late" },
            new[] { "Time for bed", "Wrap it up" },
            new[] { "Go to sleep", "Seriously, bed" },
            new[] { "GO TO BED", "BED. NOW." },
        };

        // {0} is the current clock time.
        static readonly string[][] Bodies =
        {
            new[]
            {
                "It's {0}. A good time to start winding down.",
                "Finish what you're doing and think about bed.",
                "It's {0}. Tomorrow will thank you for an early night.",
            },
            new[]
            {
                "It's {0}. Save your work and head to bed.",
                "One more thing turns into ten more things. Stop here.",
                "Your bed misses you. It's {0}.",
            },
            new[]
            {
                "It's {0}. Tomorrow-you is going to hate this.",
                "You said 'five more minutes' a while ago.",
                "Nothing you do now beats the sleep you're losing.",
            },
            new[]
            {
                "It's {0}. Turn it off and go to sleep.",
                "It's {0}. This stops when you go to bed.",
                "No more 'one more'. It's {0}. Bed.",
            },
        };

        public static string Title(NagTier tier, Random random)
        {
            return Pick(Titles[(int)tier], random);
        }

        public static string Body(NagTier tier, Random random, string clockTime)
        {
            return string.Format(Pick(Bodies[(int)tier], random), clockTime);
        }

        static string Pick(string[] options, Random random)
        {
            return options[random.Next(options.Length)];
        }
    }
}
