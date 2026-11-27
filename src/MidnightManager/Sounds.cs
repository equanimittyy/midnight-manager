using System;
using System.IO;
using System.Media;
using System.Text;

namespace MidnightManager
{
    /// <summary>Alert sounds, synthesized on demand so the app ships no audio files.</summary>
    static class Sounds
    {
        /// <summary>Settings store an index into this list, so it must keep Settings.SoundCount entries.</summary>
        public static readonly string[] Names = { "Chime", "Bell", "Blip", "Pulse", "Siren", "Pad" };
        public const int Chime = 0, Pulse = 3, Siren = 4;

        const int Rate = 22050;
        static readonly SoundPlayer Player = new SoundPlayer();

        /// <summary>Plays a sound at <paramref name="volume"/> from 0 to 1. A new sound cuts off the one still playing.</summary>
        public static void Play(int id, double volume)
        {
            Player.Stream = new MemoryStream(Wave(Render(id), volume));
            Player.Play();
        }

        public static TimeSpan Length(int id) => TimeSpan.FromSeconds((double)Render(id).Length / Rate);

        static float[] Render(int id)
        {
            float[] mix;
            switch (id)
            {
                case Chime:
                    mix = new float[(int)(Rate * 1.3)];
                    Tone(mix, 0.00, 0.9, _ => 1318.5, 0.004, 4.0, 1, 1, 2, 0.25);
                    Tone(mix, 0.18, 1.1, _ => 1046.5, 0.004, 3.5, 1, 1, 2, 0.25);
                    break;
                case 1:
                    mix = new float[(int)(Rate * 1.8)];
                    Tone(mix, 0.0, 1.8, _ => 880, 0.002, 2.2, 1, 1, 2.4, 0.5, 3.9, 0.25, 5.6, 0.12);
                    break;
                case 2:
                    mix = new float[(int)(Rate * 0.25)];
                    Tone(mix, 0.00, 0.07, _ => 1760, 0.003, 0);
                    Tone(mix, 0.12, 0.07, _ => 1760, 0.003, 0);
                    break;
                case Pulse:
                    mix = new float[(int)(Rate * 0.75)];
                    for (int i = 0; i < 4; i++) Tone(mix, i * 0.17, 0.11, _ => 990, 0.003, 0, 1, 1, 3, 0.2);
                    break;
                case Siren:
                    mix = new float[(int)(Rate * 1.6)];
                    Tone(mix, 0.0, 1.6, t => 760 + 260 * Math.Sin(2 * Math.PI * 1.6 * t), 0.05, 0, 1, 1, 2, 0.3);
                    break;
                default:
                    mix = new float[(int)(Rate * 1.4)];
                    foreach (double hz in new[] { 440, 554.37, 659.25 })
                        Tone(mix, 0.0, 1.4, _ => hz, 0.15, 1.5);
                    break;
            }
            return mix;
        }

        /// <summary>
        /// Adds one note to <paramref name="mix"/>. <paramref name="partials"/> lists (frequency ratio, gain)
        /// pairs; with none the note is a pure sine.
        /// </summary>
        static void Tone(float[] mix, double start, double length, Func<double, double> hz, double attack, double decay, params double[] partials)
        {
            if (partials.Length == 0) partials = new[] { 1.0, 1.0 };
            int first = (int)(start * Rate), count = (int)(length * Rate);
            double phase = 0;
            for (int i = 0; i < count && first + i < mix.Length; i++)
            {
                double t = (double)i / Rate;
                phase += 2 * Math.PI * hz(t) / Rate;
                double envelope = Math.Min(1, t / attack) * Math.Exp(-decay * t) * Math.Min(1, (count - i) / (Rate * 0.015));
                double sample = 0;
                for (int p = 0; p + 1 < partials.Length; p += 2)
                    sample += partials[p + 1] * Math.Sin(phase * partials[p]);
                mix[first + i] += (float)(sample * envelope);
            }
        }

        static byte[] Wave(float[] mix, double volume)
        {
            float peak = 0;
            foreach (float s in mix) peak = Math.Max(peak, Math.Abs(s));
            // Squared, because loudness is perceived roughly logarithmically and a linear slider feels too loud low down.
            double gain = peak > 0 ? 0.9 * volume * volume / peak : 0;

            var stream = new MemoryStream();
            using (var w = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
            {
                int dataBytes = mix.Length * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + dataBytes);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(Rate);
                w.Write(Rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(dataBytes);
                foreach (float s in mix) w.Write((short)(s * gain * short.MaxValue));
            }
            return stream.ToArray();
        }
    }
}
