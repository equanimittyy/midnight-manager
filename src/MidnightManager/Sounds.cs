using System;
using System.IO;
using System.Media;
using System.Reflection;
using System.Text;

namespace MidnightManager
{
    /// <summary>
    /// The alert sounds: SFX Kit files (CC0) in sounds/, embedded in the exe. Each file is 16-bit mono PCM,
    /// normalized to a peak of -1 dBFS, so one volume gives every sound a similar loudness.
    /// </summary>
    static class Sounds
    {
        /// <summary>Settings store an index into this list, so it must keep Settings.SoundCount entries. Each name has a sounds/&lt;name&gt;.wav.</summary>
        public static readonly string[] Names = { "Ding", "Doorbell", "Alert", "Timer", "Phone", "Alarm" };

        static readonly SoundPlayer Player = new SoundPlayer();

        /// <summary>Plays a sound at <paramref name="volume"/> from 0 to 1. A new sound cuts off the one still playing.</summary>
        public static void Play(int id, double volume)
        {
            byte[] wave = Load(id);
            int data = ChunkBody(wave, "data", out int size);
            // Squared, because loudness is perceived roughly logarithmically and a linear slider feels too loud low down.
            double gain = volume * volume;
            for (int i = data; i + 1 < data + size; i += 2)
            {
                short sample = (short)Math.Round((short)(wave[i] | wave[i + 1] << 8) * gain);
                wave[i] = (byte)sample;
                wave[i + 1] = (byte)(sample >> 8);
            }
            Player.Stream = new MemoryStream(wave);
            Player.Play();
        }

        public static TimeSpan Length(int id)
        {
            byte[] wave = Load(id);
            int format = ChunkBody(wave, "fmt ", out _);
            ChunkBody(wave, "data", out int size);
            return TimeSpan.FromSeconds((double)size / BitConverter.ToInt32(wave, format + 8));
        }

        static byte[] Load(int id)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("sounds/" + Names[id].ToLowerInvariant() + ".wav"))
            using (var copy = new MemoryStream())
            {
                stream.CopyTo(copy);
                return copy.ToArray();
            }
        }

        static int ChunkBody(byte[] wave, string id, out int size)
        {
            for (int at = 12; at + 8 <= wave.Length; at += 8 + size + (size & 1))
            {
                size = BitConverter.ToInt32(wave, at + 4);
                if (Encoding.ASCII.GetString(wave, at, 4) == id) return at + 8;
            }
            throw new InvalidDataException("The sound has no " + id + " chunk.");
        }
    }
}
