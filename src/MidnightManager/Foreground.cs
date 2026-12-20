using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MidnightManager
{
    /// <summary>
    /// Takes focus from the app in front, because an exclusive full-screen game stays above every window until it loses focus.
    /// </summary>
    static class Foreground
    {
        // Windows refuses focus to a background app, but not to a thread that shares the input queue of the window in front.
        public static void Take(Form form)
        {
            uint own = GetCurrentThreadId(), front = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
            bool attached = AttachThreadInput(own, front, true);
            form.Activate();
            if (attached) AttachThreadInput(own, front, false);
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr processId);
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint thread, uint targetThread, bool attach);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    }
}
