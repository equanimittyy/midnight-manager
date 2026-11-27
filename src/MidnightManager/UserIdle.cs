using System;
using System.Runtime.InteropServices;

namespace MidnightManager
{
    static class UserIdle
    {
        [StructLayout(LayoutKind.Sequential)]
        struct LastInputInfo
        {
            public uint Size;
            public uint Time;
        }

        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LastInputInfo info);

        public static TimeSpan Duration
        {
            get
            {
                var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
                if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
                // Both values are 32-bit tick counts that wrap every 49.7 days; unsigned subtraction survives the wrap.
                return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time));
            }
        }
    }
}
