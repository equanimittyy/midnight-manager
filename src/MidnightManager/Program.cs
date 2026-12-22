using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace MidnightManager
{
    static class Program
    {
        // The installer's AppMutex names this mutex, so setup can ask the user to quit the app before it replaces files.
        const string RunningMutexName = "MidnightManager.Running";
        const string ShowEventName = "MidnightManager.Show";

        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        static extern bool AllowSetForegroundWindow(int processId);

        const int AnyProcess = -1;

        [STAThread]
        static void Main(string[] args)
        {
            bool background = args.Any(a => a.Equals(Autostart.BackgroundSwitch, StringComparison.OrdinalIgnoreCase));
            using (new Mutex(false, RunningMutexName, out bool firstInstance))
            using (var showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName))
            {
                if (!firstInstance)
                {
                    // RestartTask starts the app every minute, and that must not open the window.
                    if (background) return;
                    // A second launch (Start Menu, desktop) opens the running instance's window instead. Only this
                    // process was launched by the user, so it must hand over the right to come to the front.
                    AllowSetForegroundWindow(AnyProcess);
                    showRequest.Set();
                    return;
                }

                SetProcessDPIAware();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                var window = new MainForm();
                ThreadPool.RegisterWaitForSingleObject(showRequest, (state, timedOut) => window.Post(window.ShowWindow), null, Timeout.Infinite, false);
                if (!background) window.ShowWindow();

                // No main form: closing the window only hides it, and the app lives in the tray until Quit.
                Application.Run(new ApplicationContext());
            }
        }
    }
}
