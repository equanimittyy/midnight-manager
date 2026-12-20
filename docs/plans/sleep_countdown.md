# 1.4.0: the Relentless tier sleeps the PC

The Relentless tier stops "just one more game". Today, a late user can play on if they type words to close each full-screen nag. In 1.4.0, the Relentless tier asks once how much more time the user needs. When that time is over, the app puts the PC to sleep after a 60-second countdown. The typed-word penalties go, so the nag lock text is the only thing that the user types.

## Decisions

| Topic | Decision |
|---|---|
| Extra time | The user picks the extra time, from 1 minute up to the maximum. The first maximum is 60 minutes. The default is 15 minutes, or the maximum if that is less. The extra time is free. |
| Countdown | When the extra time is over, a panel counts down 60 seconds, and then the PC sleeps. |
| Asking again | After each sleep, the next panel offers extra time again, with half the last maximum: 60, 30, 15, then 7 minutes. Then no more extra time is offered. Each later use of the PC starts the countdown, until the stop time. So the user can stay up at most 1 h 52 min past the start of the Relentless tier. |
| Pause | A pause costs only the nag lock text. The pause penalty goes. |
| Typed words | The paid full-screen covers, the free-cover count, and the word meter go. The "Full screen" cover stays as an alert for the other tiers, and it is always free. |
| Stored data | The app stores tonight's sleep time and the number of times that the user asked for extra time, until the stop time. Without this, a restart would offer new extra time. |

## A night, old and new

The default schedule is used: start 8:00 PM, ideal bedtime 9:00 PM, stop 5:00 AM. With no history, the Relentless tier starts at 11:00 PM. A match is running at 11:00 PM.

| Time | Old (1.3.3) | New (1.4.0) |
|---|---|---|
| 11:00 PM | A full-screen nag comes every 3 minutes. The first 10 close with one click. | The panel asks for extra time. The user picks 30 minutes. The counter shows "Sleep in 30 min" under the bedtime line. |
| 11:30 PM | The paid nags start: 6 to 12 words each, every 3 minutes. The user types and plays on. | The countdown panel shows. It offers no extra time. At 11:31 PM, the PC sleeps. |
| 11:35 PM | The user plays on and types words. | The user wakes the PC. The panel offers up to 30 minutes. The user picks 15 minutes. |
| 11:50 PM | The user plays on and types words. | The PC sleeps again after the countdown. The next offers are 15 minutes, then 7 minutes. |
| After the offers | The user can play until 5:00 AM. | Each use of the PC gives only the 60-second countdown, until 5:00 AM. |

## The sleep panel

The panel (`SleepPanel`) replaces every alert of the Relentless tier. It shows at the first Relentless nag, under the same rules as a nag: the user used the keyboard or mouse in the last 10 seconds, the PC is not locked, and the display is on.

- **Look.** It is a small topmost window in the centre of the screen. It shows the clock time, the countdown ("The PC sleeps in 0:47"), and "Save your work".
- **Extra time.** When the panel offers extra time, it also has a minute stepper (1 to the maximum, at the default) and a "Get time" button. "Get time" closes the panel and starts the extra time.
- **When it offers extra time.** It offers extra time when the user did not ask for extra time tonight, and when the PC slept or the app restarted after the last extra time ended. It never offers extra time at the end of an extra time.
- **No answer.** If the countdown ends, the PC sleeps. An offer that the user did not use stays the same for the next panel.
- **Focus.** It takes focus once, when it opens, so that it shows over an exclusive full-screen game. It does not block the mouse or the keyboard, so the user can switch back and save. Sleep keeps every open app, so the user loses only online sessions.
- **Sound.** It plays the Relentless sound once, when it opens.
- **End.** It closes without a sleep when nags stop: the user pauses nags, nagging turns off, or the stop time comes.
- **Test.** "Test nag" and the play button of the Relentless box show the panel with "Test: the PC will not sleep". A test does not sleep the PC and does not change tonight's state.

## Sleep and wake

The app calls `Application.SetSuspendState(PowerState.Suspend, false, false)`. It needs no admin rights. If the call fails, for example because sleep is turned off on the PC, the app locks the PC with `LockWorkStation`.

No special wake code is necessary. After the extra time ends, the first use of the PC opens the panel, by the same rules that hold any nag. Waking the PC is a use, and so is signing in after the lock. The rule also covers a restart of the app, because the stored state keeps the sleep time.

A user who watches a video without input gets no countdown until the next input. This is the same rule that holds the other nags.

## The overtime counter

During the extra time, the counter shows a second line under the bedtime line, for example "Sleep in 14 min", in the same colour as the bedtime line. It rounds up, like the bedtime line. The line shows only during the extra time.

## Stored data

The file is `%APPDATA%\Midnight Manager\sleep.txt`. It has one line, for example `2026-12-21=2026-12-22 01:20,2`: the date on which the night's window starts, the sleep time, and the number of times that the user asked for extra time. The app writes it each time that the user gets extra time. At start, it reads the file. It deletes the file at the stop time, and it ignores and deletes a file from another night.

The privacy principle in `CLAUDE.md` and the privacy text in `README.md` add this item: the sleep time chosen tonight and the number of times that the user asked for extra time.

## The Relentless tier in the window

The Relentless tab of the Tiers card keeps only the sound and its volume, and a line that explains the panel. The interval, the alerts, and the alert texts of the Relentless tier are no longer used. The per-tier settings keep four entries each, so the settings file stays compatible. The status bar shows "Sleep at 11:30 PM" during the extra time.

## What goes

| Part | Where |
|---|---|
| The cover price, the free covers, and the pause prepay | `CoverPenalty` and `CoverPenaltyTests` |
| The holding cover and its typing | `NagOverlay` (`Holding`, `Release`, `Typed`) |
| The gap restart after the typed words | `NagScheduler.RestartGap` and its test |
| The second stage of the lock dialog | `TypingDialog` (the penalty words) |
| The penalty lines | The Nag lock card and the top of the history window (`MainForm`, `HistoryDialog`) |
| The cover count of the night | `MainForm` (`coversTonight`) |
| The docs | The "Full-screen penalty" and "Pause penalty" sections of `docs/info/architecture.md`, and the word paragraphs of `README.md` |

`PauseLock.Words` and `PauseLock.MaxWords` go too, if nothing else uses them after this change.

## Order of work

1. **Core.** Add `SleepDeadline` to the Core library: the maximum and the default for each ask, the sleep time, and the line format of `sleep.txt`. Verify: new tests pass with `dotnet test`.
2. **Remove the word penalties.** Remove the parts in "What goes". Verify: `dotnet build` has no warnings, and the remaining tests pass.
3. **The panel and the sleep.** Add `SleepPanel`, the sleep call, the stored state, and the counter line. Verify: `dotnet build` has no warnings.
4. **The window and the docs.** Change the Relentless tab and the status bar. Update `architecture.md`, `README.md`, and the privacy principle in `CLAUDE.md`. Set the version to 1.4.0.
5. **Windows test.** Check each of these on Windows:
   - The PC sleeps at the end of the countdown. On a PC with sleep turned off, it locks.
   - Waking the PC opens the panel with half the last offer.
   - After the last offer, each wake gives only the countdown.
   - A restart during the extra time keeps the sleep time.
   - The panel shows over an exclusive full-screen game.
   - A pause, or the stop time, closes the panel without a sleep.
   - "Test nag" does not sleep the PC.
