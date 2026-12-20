# Midnight Manager

A small Windows tray app for people who stay up late at their PC.

- **Quiet hours.** During a night window, the app listens to your microphone. When you stay too loud for a few seconds, it warns you. It measures loudness only and never records audio. Turn it on or off with the "Warn me when I'm loud" switch on the Quiet hours tab.
- **Bedtime nagging.** The app nags you to go to bed. You set a start time, an ideal bedtime, and a stop time. Before your ideal bedtime, the nags are rare and gentle. After it, they come more often and get harder to ignore. No nag shows while the PC is locked, the display is off, or a screen saver runs. A nag also waits while you do not use the PC: it shows only when you used the keyboard or mouse in the last 10 seconds. So a PC that you leave on when you go to bed stays quiet. The app learns how late you usually stay at your PC: after late nights, the nags get harsh sooner, and after early nights, they relax. A night earlier than your usual bedtime also relaxes the next night, even when it is past your ideal bedtime. A harshness slider sets how much a late night costs. A counter on the screen, in the top-right corner by default, shows the time until your ideal bedtime, and then the time past it. Nagging is off by default. Turn it on from the Bedtime tab.

A night up to 30 minutes past your ideal bedtime counts as on time. Until 7 nights are recorded, the missing nights count as on time, so one late night alone does not make your average late. While a full-screen nag shows, Alt+Tab and the Windows key do not work.

In the last tier, a panel counts down 60 seconds, and then your PC sleeps. To finish what you are doing, you can take extra time instead: up to 30 minutes, twice a night. The counter then shows the time until the sleep. When the extra time is used up, each use of the PC until the stop time starts the countdown again, so waking the PC does not help. Sleep keeps your open apps, but an online game ends, so save your work during the countdown.

To skip the nags for one night, click "Pause nags". If you turn on the nag lock on the Settings tab, you must first retype a text of about 100 words, which you can change there. At 9:00 AM, the nags resume by themselves. While nags run, you cannot turn nagging off, change the schedule, reset the settings, clear the history, or quit the app, and Task Manager cannot end the app. Pause the nags first. If an admin account ends the app anyway, the app counts that night as if you stayed up until the stop time. A power cut while nags run counts the same way. All of this applies only from the start time to the stop time: outside these hours, a pause needs no text, and nothing is locked.

The app stores only four things about your nights: the time of your last keyboard or mouse input, whether you paused the nags, whether the app was ended while nags ran, and, until the night ends, when tonight's extra time ends and how many times you took it. The last 30 nights set how harsh the nags get, and the app keeps about 3 months so you can see your nights. The history stays on your PC. Click the habit line in the Ladder card on the Bedtime tab to see each night, or right-click it to clear the history.

Status: in development. There is no release yet.

## Install

The app ships as an Inno Setup installer for Windows 10 and 11. It installs per user, needs no admin rights, and adds a Start Menu entry and an uninstaller. It uses .NET Framework 4.8, which Windows already includes. Setup offers "Use default settings": tick it to reset every setting when you install over an earlier version or again after an uninstall. It keeps your bedtime history.

## Development

The stack is C# WinForms on .NET Framework 4.8. All code is in `src/`. For the code layout and how each feature works, see [docs/info/architecture.md](docs/info/architecture.md).

The dev container (`.devcontainer/`) has the .NET SDK for compile checks and the Core tests:

```sh
dotnet test src/MidnightManager.Tests
dotnet build src/MidnightManager.sln
```

WinForms apps and the Inno Setup compiler run only on Windows, so you run the app and build the installer on Windows. With the .NET SDK and Inno Setup 6 installed, double-click `src\build.cmd`, or run:

```powershell
powershell -ExecutionPolicy Bypass -File src\build.ps1
```

The installer is written to `src\installer\Output\`.

To run the app without the installer, first quit the installed app from its tray menu. Only one copy of the app runs at a time, so a second copy only opens the window of the copy that already runs. Then run:

```powershell
dotnet run --project src\MidnightManager
```
