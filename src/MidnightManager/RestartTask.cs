using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MidnightManager
{
    /// <summary>
    /// A per-user scheduled task that starts the app every minute while nags are locked. A start does nothing while the app
    /// runs, so the task only brings back an app that was killed. Windows holds the timer, so no second process of the app
    /// exists that a kill could take down too. The uninstaller removes the same task, so keep Name in step with
    /// installer/MidnightManager.iss.
    /// </summary>
    static class RestartTask
    {
        const string Name = "Midnight Manager";
        const int TimeTrigger = 1, RunProgram = 0, CreateOrUpdate = 6, OnlyWhileSignedIn = 3;
        const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss";

        /// <summary>The end time stops the task by itself when a kill or a power cut leaves nobody to remove it.</summary>
        public static void Create(DateTime now, DateTime end) => Try(service =>
        {
            dynamic task = service.NewTask(0);
            task.RegistrationInfo.Description = "Starts Midnight Manager again if it was ended while nags are locked.";
            // By default, Windows starts no task on battery, ends a task after 3 days, and runs it at a low priority.
            task.Settings.DisallowStartIfOnBatteries = false;
            task.Settings.StopIfGoingOnBatteries = false;
            task.Settings.ExecutionTimeLimit = "PT0S";
            task.Settings.Priority = 5;
            dynamic trigger = task.Triggers.Create(TimeTrigger);
            trigger.StartBoundary = now.ToString(TimeFormat, CultureInfo.InvariantCulture);
            trigger.EndBoundary = end.ToString(TimeFormat, CultureInfo.InvariantCulture);
            trigger.Repetition.Interval = "PT1M";
            dynamic action = task.Actions.Create(RunProgram);
            action.Path = Application.ExecutablePath;
            action.Arguments = Autostart.BackgroundSwitch;
            service.GetFolder("\\").RegisterTaskDefinition(Name, task, CreateOrUpdate, null, null, OnlyWhileSignedIn);
        });

        public static void Remove() => Try(service => service.GetFolder("\\").DeleteTask(Name, 0));

        static void Try(Action<dynamic> use)
        {
            try
            {
                dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
                service.Connect();
                use(service);
            }
            catch (COMException) { }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }
    }
}
