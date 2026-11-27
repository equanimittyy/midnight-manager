using System.Windows.Forms;
using Microsoft.Win32;

namespace MidnightManager
{
    /// <summary>
    /// Sign-in autostart through the per-user Run key, which needs no admin rights. The installer writes
    /// and the uninstaller removes the same value, so keep ValueName in step with installer/MidnightManager.iss.
    /// </summary>
    static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "Midnight Manager";
        public const string BackgroundSwitch = "/background";

        public static bool Enabled
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key?.GetValue(ValueName) != null;
            }
            set
            {
                using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) key.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" " + BackgroundSwitch);
                    else key.DeleteValue(ValueName, false);
                }
            }
        }
    }
}
