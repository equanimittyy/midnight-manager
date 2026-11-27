using System.Runtime.InteropServices;

namespace MidnightManager
{
    /// <summary>
    /// Tells whether a full-screen app, such as a game or a full-screen video, is in front. The full cover hides that
    /// app until the user clicks "Close", and that click takes focus from the app, which drops an exclusive full-screen
    /// game to the desktop. So while this is true, the banner shows instead of the full cover.
    /// </summary>
    static class FullScreenApp
    {
        const int QunsBusy = 2, QunsRunningD3dFullScreen = 3;

        [DllImport("shell32.dll")]
        static extern int SHQueryUserNotificationState(out int state);

        public static bool Running =>
            SHQueryUserNotificationState(out int state) == 0 && (state == QunsBusy || state == QunsRunningD3dFullScreen);
    }
}
