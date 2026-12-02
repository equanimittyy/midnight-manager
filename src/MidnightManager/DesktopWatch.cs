using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MidnightManager
{
    /// <summary>
    /// Whether the user can see the desktop. It is hidden while the session is locked, the display is off, or a screen
    /// saver runs. Windows reports the display state only as a message to a window, so this class owns a hidden window.
    /// The lock state is read on each call instead, so it is right even when the app starts on a locked PC, as after
    /// Windows Update restarts the PC and signs the user in.
    /// </summary>
    sealed class DesktopWatch : NativeWindow
    {
        const int WmPowerBroadcast = 0x218, PowerSettingChange = 0x8013, NotifyWindowHandle = 0, DisplayOff = 0;
        const int CurrentSession = -1, SessionInfoEx = 25, SessionStateLock = 0;
        // WTSINFOEXW starts with a DWORD, then 4 bytes of padding (the union holds a LARGE_INTEGER), then SessionId and SessionState.
        const int SessionFlagsOffset = 16;
        const int GetScreenSaverRunning = 0x72;
        static readonly Guid ConsoleDisplayState = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");

        bool displayOff;

        public DesktopWatch()
        {
            CreateHandle(new CreateParams());
            // Windows sends the current display state as soon as the window registers, so displayOff is right from the start.
            var setting = ConsoleDisplayState;
            RegisterPowerSettingNotification(Handle, ref setting, NotifyWindowHandle);
        }

        public bool Hidden => displayOff || ScreenSaverRunning || Locked;

        static bool ScreenSaverRunning => SystemParametersInfo(GetScreenSaverRunning, 0, out bool running, 0) && running;

        static bool Locked
        {
            get
            {
                if (!WTSQuerySessionInformation(IntPtr.Zero, CurrentSession, SessionInfoEx, out var info, out _)) return false;
                try { return Marshal.ReadInt32(info, SessionFlagsOffset) == SessionStateLock; }
                finally { WTSFreeMemory(info); }
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmPowerBroadcast && m.WParam.ToInt32() == PowerSettingChange)
            {
                var change = Marshal.PtrToStructure<PowerBroadcastSetting>(m.LParam);
                if (change.Setting == ConsoleDisplayState) displayOff = change.Data == DisplayOff;
            }
            base.WndProc(ref m);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PowerBroadcastSetting { public Guid Setting; public int DataLength, Data; }

        [DllImport("user32.dll")] static extern IntPtr RegisterPowerSettingNotification(IntPtr recipient, ref Guid setting, int flags);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(int action, int parameter, out bool value, int update);
        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode)] static extern bool WTSQuerySessionInformation(IntPtr server, int session, int infoClass, out IntPtr buffer, out int bytes);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr memory);
    }
}
