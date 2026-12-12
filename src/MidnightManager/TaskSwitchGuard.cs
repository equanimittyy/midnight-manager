using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MidnightManager
{
    /// <summary>
    /// Swallows the keys that switch away from the full-screen cover: Alt+Tab, Alt+Esc, Ctrl+Esc, and the Windows keys.
    /// Without it, Alt+Tab brings back an exclusive full-screen game, which then stays above the cover. A low-level hook
    /// sees every key of the session, so it lives only while the cover shows, and it reads only the key code.
    /// Ctrl+Alt+Del still works, because Windows never passes it to a hook.
    /// </summary>
    sealed class TaskSwitchGuard : IDisposable
    {
        const int KeyboardLowLevel = 13, AltDownFlag = 0x20, KeyUpFlag = 0x80, Pressed = 0x8000;
        const int Tab = 0x09, Control = 0x11, Escape = 0x1B, LeftWindows = 0x5B, RightWindows = 0x5C;

        // Kept in a field, because Windows calls the delegate after the constructor returns and the GC must not collect it.
        readonly HookProc proc;
        readonly IntPtr hook;
        // A key whose press is swallowed loses its repeats and its release too, so Windows never sees half a keystroke.
        readonly HashSet<int> swallowed = new HashSet<int>();

        public TaskSwitchGuard()
        {
            proc = OnKey;
            hook = SetWindowsHookEx(KeyboardLowLevel, proc, GetModuleHandle(null), 0);
        }

        IntPtr OnKey(int code, IntPtr message, ref KeyInfo key)
        {
            if (code >= 0)
            {
                bool up = (key.Flags & KeyUpFlag) != 0;
                if (swallowed.Contains(key.Code))
                {
                    if (up) swallowed.Remove(key.Code);
                    return (IntPtr)1;
                }
                if (!up && Switches(key.Code, (key.Flags & AltDownFlag) != 0))
                {
                    swallowed.Add(key.Code);
                    return (IntPtr)1;
                }
            }
            return CallNextHookEx(hook, code, message, ref key);
        }

        static bool Switches(int code, bool alt) =>
            code == LeftWindows || code == RightWindows || code == Tab && alt
            || code == Escape && (alt || (GetAsyncKeyState(Control) & Pressed) != 0);

        public void Dispose() => UnhookWindowsHookEx(hook);

        delegate IntPtr HookProc(int code, IntPtr message, ref KeyInfo key);

        [StructLayout(LayoutKind.Sequential)]
        struct KeyInfo { public int Code, ScanCode, Flags, Time; public IntPtr ExtraInfo; }

        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int hookId, HookProc proc, IntPtr module, int threadId);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, ref KeyInfo key);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string module);
    }
}
