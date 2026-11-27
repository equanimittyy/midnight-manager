using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>
    /// Measures microphone loudness through the waveIn API, which every Windows install has, so the app
    /// needs no audio library. Each 100 ms buffer becomes one level and is then overwritten: no sound is
    /// kept, saved, or sent anywhere.
    /// </summary>
    sealed class MicMeter : IDisposable
    {
        const int SampleRate = 16000;
        const int BufferSamples = SampleRate / 10;
        const int BufferCount = 4;
        const uint WaveMapper = uint.MaxValue;
        const int CallbackEvent = 0x00050000;
        const int HeaderDone = 0x1;
        static readonly TimeSpan StallLimit = TimeSpan.FromSeconds(3);

        public const double SecondsPerLevel = (double)BufferSamples / SampleRate;

        [StructLayout(LayoutKind.Sequential)]
        struct WaveFormat
        {
            public ushort FormatTag, Channels;
            public uint SamplesPerSecond, AverageBytesPerSecond;
            public ushort BlockAlign, BitsPerSample, ExtraSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct WaveHeader
        {
            public IntPtr Data;
            public uint BufferLength, BytesRecorded;
            public IntPtr User;
            public uint Flags, Loops;
            public IntPtr Next, Reserved;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WaveInCaps
        {
            public ushort ManufacturerId, ProductId;
            public uint DriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            public uint Formats;
            public ushort Channels, Reserved;
        }

        [DllImport("winmm.dll")] static extern uint waveInGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveInGetDevCapsW(UIntPtr deviceId, ref WaveInCaps caps, int size);
        [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr handle, uint deviceId, ref WaveFormat format, IntPtr callback, IntPtr instance, int flags);
        [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr handle, IntPtr header, int size);
        [DllImport("winmm.dll")] static extern int waveInStart(IntPtr handle);
        [DllImport("winmm.dll")] static extern int waveInReset(IntPtr handle);
        [DllImport("winmm.dll")] static extern int waveInClose(IntPtr handle);

        /// <summary>
        /// One capture run. Opening a Bluetooth headset can outlast Stop's join timeout, so each run has its
        /// own flag: a late run can never feed levels alongside, or stop, the run that replaced it.
        /// </summary>
        sealed class Run
        {
            public volatile bool Stopped;
        }

        Thread thread;
        volatile Run current;

        /// <summary>Raised on the capture thread with a level from 0 to 100 and whether the buffer was flat (see Loudness.IsFlat).</summary>
        public event Action<double, bool> Level;
        /// <summary>Raised on the capture thread when capture cannot start or stops by itself.</summary>
        public event Action<string> Failed;

        public bool Running => current != null && !current.Stopped;

        public static List<string> DeviceNames()
        {
            var names = new List<string>();
            uint count = waveInGetNumDevs();
            for (uint i = 0; i < count; i++)
            {
                var caps = new WaveInCaps();
                if (waveInGetDevCapsW(new UIntPtr(i), ref caps, Marshal.SizeOf<WaveInCaps>()) == 0)
                    names.Add(caps.Name);
            }
            return names;
        }

        public void Start(string deviceName)
        {
            Stop();
            int device = DeviceNames().IndexOf(deviceName);
            var run = new Run();
            current = run;
            thread = new Thread(() => Capture(device, run)) { IsBackground = true, Name = "Microphone" };
            thread.Start();
        }

        public void Stop()
        {
            var run = current;
            if (run != null) run.Stopped = true;
            thread?.Join(2000);
            thread = null;
            current = null;
        }

        public void Dispose() => Stop();

        void Capture(int device, Run run)
        {
            var format = new WaveFormat
            {
                FormatTag = 1,
                Channels = 1,
                SamplesPerSecond = SampleRate,
                AverageBytesPerSecond = SampleRate * 2,
                BlockAlign = 2,
                BitsPerSample = 16,
            };

            using (var ready = new AutoResetEvent(false))
            {
                int error = waveInOpen(out IntPtr handle, device < 0 ? WaveMapper : (uint)device, ref format,
                    ready.SafeWaitHandle.DangerousGetHandle(), IntPtr.Zero, CallbackEvent);
                if (error != 0)
                {
                    Fail(run, "Could not open the microphone (error " + error + "). Check that one is connected, and that " +
                         "Settings > Privacy & security > Microphone lets desktop apps use it.");
                    return;
                }

                int headerSize = Marshal.SizeOf<WaveHeader>();
                int flagsOffset = Marshal.OffsetOf<WaveHeader>(nameof(WaveHeader.Flags)).ToInt32();
                int recordedOffset = Marshal.OffsetOf<WaveHeader>(nameof(WaveHeader.BytesRecorded)).ToInt32();
                var headers = new IntPtr[BufferCount];
                var buffers = new IntPtr[BufferCount];
                var samples = new short[BufferSamples];
                string failure = null;

                try
                {
                    for (int i = 0; i < BufferCount; i++)
                    {
                        buffers[i] = Marshal.AllocHGlobal(BufferSamples * 2);
                        headers[i] = Marshal.AllocHGlobal(headerSize);
                        Marshal.StructureToPtr(new WaveHeader { Data = buffers[i], BufferLength = BufferSamples * 2 }, headers[i], false);
                        waveInPrepareHeader(handle, headers[i], headerSize);
                        waveInAddBuffer(handle, headers[i], headerSize);
                    }
                    waveInStart(handle);

                    var sinceData = Stopwatch.StartNew();
                    int next = 0;
                    while (!run.Stopped)
                    {
                        ready.WaitOne(250);
                        int flags;
                        while (!run.Stopped && ((flags = Marshal.ReadInt32(headers[next], flagsOffset)) & HeaderDone) != 0)
                        {
                            int count = Math.Min(Marshal.ReadInt32(headers[next], recordedOffset) / 2, BufferSamples);
                            Marshal.Copy(buffers[next], samples, 0, count);
                            Level?.Invoke(Loudness.Level(samples, count), Loudness.IsFlat(samples, count));

                            Marshal.WriteInt32(headers[next], flagsOffset, flags & ~HeaderDone);
                            waveInAddBuffer(handle, headers[next], headerSize);
                            next = (next + 1) % BufferCount;
                            sinceData.Restart();
                        }

                        // An unplugged USB microphone stops returning buffers without reporting an error.
                        if (sinceData.Elapsed > StallLimit)
                        {
                            failure = "The microphone stopped sending sound. Was it unplugged?";
                            break;
                        }
                    }
                }
                finally
                {
                    waveInReset(handle);
                    for (int i = 0; i < BufferCount; i++)
                    {
                        if (headers[i] != IntPtr.Zero)
                        {
                            waveInUnprepareHeader(handle, headers[i], headerSize);
                            Marshal.FreeHGlobal(headers[i]);
                        }
                        if (buffers[i] != IntPtr.Zero) Marshal.FreeHGlobal(buffers[i]);
                    }
                    waveInClose(handle);
                }

                if (failure != null) Fail(run, failure);
            }
        }

        void Fail(Run run, string message)
        {
            if (run.Stopped) return;
            run.Stopped = true;
            Failed?.Invoke(message);
        }
    }
}
