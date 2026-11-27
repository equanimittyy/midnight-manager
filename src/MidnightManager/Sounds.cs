using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>
    /// The alert sounds. The built-in ones are SFX Kit files (CC0) in sounds/, embedded in the exe. Each is 16-bit
    /// mono PCM, normalized to a peak of -1 dBFS, so one volume gives every sound a similar loudness. The user's own
    /// file plays through MCI instead, because SoundPlayer plays only PCM WAV and users mostly have MP3 files.
    /// </summary>
    static class Sounds
    {
        /// <summary>Settings store an index into this list, so it must keep Settings.SoundCount entries. Each name has a sounds/&lt;name&gt;.wav.</summary>
        public static readonly string[] Names = { "Ding", "Doorbell", "Alert", "Timer", "Phone", "Alarm" };

        // A file that is gone or no longer plays falls back to this sound, so the alert is never silent.
        const int Fallback = 2;
        // An alert has no stop button, so a long file such as a song is cut short.
        static readonly TimeSpan FileLimit = TimeSpan.FromSeconds(10);
        const string PlayAlias = "MidnightManagerSound", ProbeAlias = "MidnightManagerProbe";

        static readonly SoundPlayer Player = new SoundPlayer();
        static readonly Dictionary<string, (DateTime Written, TimeSpan? Length)> FileLengths = new Dictionary<string, (DateTime, TimeSpan?)>();

        [DllImport("winmm.dll", CharSet = CharSet.Unicode, EntryPoint = "mciSendStringW")]
        static extern int mciSendString(string command, StringBuilder reply, int replyLength, IntPtr callback);

        public static string Name(int id, string file) => id == Settings.CustomSound ? Path.GetFileNameWithoutExtension(file) : Names[id];

        /// <summary>Plays a sound at <paramref name="volume"/> from 0 to 1. A new sound cuts off the one still playing.</summary>
        public static void Play(int id, string file, double volume)
        {
            Player.Stop();
            Mci("close " + PlayAlias);
            // Squared, because loudness is perceived roughly logarithmically and a linear slider feels too loud low down.
            double gain = volume * volume;
            if (id == Settings.CustomSound)
            {
                if (PlayFile(file, gain)) return;
                id = Fallback;
            }

            byte[] wave = Load(id);
            int data = ChunkBody(wave, "data", out int size);
            for (int i = data; i + 1 < data + size; i += 2)
            {
                short sample = (short)Math.Round((short)(wave[i] | wave[i + 1] << 8) * gain);
                wave[i] = (byte)sample;
                wave[i + 1] = (byte)(sample >> 8);
            }
            Player.Stream = new MemoryStream(wave);
            Player.Play();
        }

        public static TimeSpan Length(int id, string file)
        {
            if (id == Settings.CustomSound)
            {
                var length = FileLength(file);
                if (length != null) return length.Value;
                id = Fallback;
            }
            byte[] wave = Load(id);
            int format = ChunkBody(wave, "fmt ", out _);
            ChunkBody(wave, "data", out int size);
            return TimeSpan.FromSeconds((double)size / BitConverter.ToInt32(wave, format + 8));
        }

        public static bool CanPlay(string file) => FileLength(file) != null;

        static bool PlayFile(string file, double gain)
        {
            var length = FileLength(file);
            if (length == null || Mci($"open \"{file}\" type mpegvideo alias {PlayAlias}") != 0) return false;
            Mci($"set {PlayAlias} time format milliseconds");
            Mci($"setaudio {PlayAlias} volume to {(int)Math.Round(gain * 1000)}");
            return Mci($"play {PlayAlias} from 0 to {(int)length.Value.TotalMilliseconds}") == 0;
        }

        /// <summary>Opening a file through MCI takes a moment, and the window asks for the length on every settings change.</summary>
        static TimeSpan? FileLength(string file)
        {
            if (!File.Exists(file)) return null;
            var written = File.GetLastWriteTimeUtc(file);
            if (!FileLengths.TryGetValue(file, out var known) || known.Written != written)
                FileLengths[file] = known = (written, Probe(file));
            return known.Length;
        }

        static TimeSpan? Probe(string file)
        {
            if (Mci($"open \"{file}\" type mpegvideo alias {ProbeAlias}") != 0) return null;
            try
            {
                var reply = new StringBuilder(32);
                Mci($"set {ProbeAlias} time format milliseconds");
                if (mciSendString($"status {ProbeAlias} length", reply, reply.Capacity, IntPtr.Zero) != 0
                    || !int.TryParse(reply.ToString(), out int milliseconds) || milliseconds <= 0)
                    return null;
                var length = TimeSpan.FromMilliseconds(milliseconds);
                return length < FileLimit ? length : FileLimit;
            }
            finally
            {
                Mci("close " + ProbeAlias);
            }
        }

        static int Mci(string command) => mciSendString(command, null, 0, IntPtr.Zero);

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
