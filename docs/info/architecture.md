# Architecture

Midnight Manager is one tray process with two independent features: quiet hours and bedtime nagging. This document describes how the code is split, how each feature decides when to act, and how the app is built and installed.

## Layout

All code is in `src/`.

| Path | Role |
|---|---|
| `src/MidnightManager.Core/` | The pure logic: time windows, loudness, alert timing, nag escalation, the bedtime history, settings. It targets `netstandard2.0`, so the app and the tests can both use it. It has no Windows dependencies. |
| `src/MidnightManager/` | The WinForms app (`net48`): the window, the tray icon, the microphone, sounds, the banner, and the full-screen covers. |
| `src/MidnightManager.Tests/` | xUnit tests for the Core library. They target `net10.0`, so they run in the Linux dev container. |
| `src/installer/MidnightManager.iss` | The Inno Setup script. |
| `src/build.ps1` | The Windows build: it runs the tests, compiles the Release app, and builds the installer. |
| `src/build.cmd` | Runs `build.ps1` on a double-click, then waits for a key so that the result stays on screen. |
| `src/tools/make_icon.py` | Writes `src/MidnightManager/app.ico`. |

The design reference for the quiet-hours behavior is [QuietGuard](https://github.com/Lennyyydev/QuietGuard). That project has no license, so Midnight Manager reuses its ideas only, never its code or assets.

## Window

The look follows CPU-Z: flat, square, and solid. The palette is a moonlit night: a dark navy window, and one pale moonlight-blue accent (`Theme.Accent`) with dark text on it. Every control has square corners, and the windows have square corners on Windows 11 (`Theme.StyleWindow`).

- **Accent bar.** One solid bar in the accent colour (`Theme.Accent`) at the top holds the tabs "Quiet hours", "Bedtime", and "Settings" (`TabStrip` with `OnBar`). The selected tab has the window colour, so it joins the page below it. The other tabs have dark text.
- **Cards.** Each group of controls is a `Card`: a square frame with its caption in the top edge, like a group box.
- **Status bar.** The bar at the bottom shows the version, the status text with a square colour marker, the test button of the open tab ("Test alert" or "Test nag"), and the pause button.
- **Controls.** Switches are square check boxes (`Toggle`). A primary button, a selected tab, a checked box, and the filled part of a slider have a solid accent fill. The state of tonight's nags, such as "Nagging", is a square tag with a solid fill (`Theme.DrawTag`). The state of the live level, such as "Quiet" or "Too loud", is coloured text of the same size as the level, to the left of it. The level sits at the right end of the line, so the state has the rest of the line. A state too long for that room, such as "No microphone", is drawn smaller.

All edges are 1 px and filled, not stroked (`Theme.Box`), so they stay sharp under anti-aliasing.

## Quiet hours

The microphone path has four steps:

1. `MicMeter` captures 16 kHz mono audio through the `waveIn` API in 100 ms buffers. It runs on its own thread. It turns each buffer into one level and then reuses the buffer, so no audio is kept.
2. `Loudness.Level` removes the DC offset and maps the RMS level from −60 dBFS to 0 dBFS onto a 0 to 100 scale.
3. `LoudnessDetector` keeps a "loud time" bucket. The bucket fills while the level is at or above the threshold and drains at half that rate while the level is below. An alert fires on a loud reading when the bucket is full and the pause after the previous alert is over. Because of this, one laugh does not fill the bucket, and short pauses between loud sentences do not empty it.

The pause starts when the previous alert ends, not when it starts. The app tells the detector how long one alert lasts: the longest of the banner's full run, the selected sound, 5 seconds for a Windows notification, and the soft cover's full run. So alerts never overlap, even when "Alert after" and "Pause between alerts" are both 0 seconds. The "Full screen" cover has no set length, so while it is on screen, the detector does not count. The next alert can come only after the cover closes and the pause has passed.
4. `MainForm.Alert` shows any combination of a Windows notification, the banner, and one of the two [full-screen covers](#full-screen-covers), and plays the sound, as the user selected. The user picks the alerts in the checkable "Alert" dropdown, as for a nag tier. The user can also pick the banner colour (a soft red, `#B0343C`, by default). In the [alert editor](#alert-editor), the user can set a title, a message, and a position for each alert, a text colour and a text opacity for the banner and each cover, and the opacity of each cover. Custom text replaces that alert's built-in text (`LoudDefaults` in `MainForm`).

The "Warn me when I'm loud" switch, at the top of the Rules card, turns quiet hours on and off. It is on by default.

The microphone is open only when quiet hours are active or when the window is visible. The window needs the live level so that the user can set the threshold. If the microphone fails to open or stops sending buffers for 3 seconds, the app shows "No microphone" and tries again every 10 seconds.

When Windows privacy settings block desktop apps from the microphone, capture still opens but every sample is zero. After 3 seconds of such flat buffers, the live level shows "No signal" and a hint that names the mute switch and the privacy setting. This is only a hint, not a failure: a virtual microphone with a noise gate can also send flat buffers in a quiet room, so capture continues.

## Bedtime nagging

Bedtime nagging is off by default. The user turns it on with the "Nag me to go to bed" switch on the Bedtime tab. The user can turn it off only while nags are paused or outside the nag window (see [Pause and nag lock](#pause-and-nag-lock)).

`NagScheduler` and `NagLadder` (`src/MidnightManager.Core/Nagging.cs`) decide when to nag and how hard. The user sets three times on the Bedtime tab: "Start nagging" (8:00 PM by default), "Ideal bedtime" (9:00 PM), and "Stop nagging at" (5:00 AM). The ideal bedtime is always inside the window from the start time to the stop time. If a change puts it outside the window, it moves to the start time.

- **Intensity** goes linearly from 0 at the start time to 1/3 at the ideal bedtime. It then goes linearly from 1/3 to 1 ("full force") over the ramp, and it stays at 1 until the stop time.
- **Tier** is one of four. The Gentle tier is the wind-down before the ideal bedtime. The Firm tier starts at the ideal bedtime, the Harsh tier starts halfway through the ramp, and the Relentless tier starts at the end of the ramp. If the start time and the ideal bedtime are the same, there is no Gentle phase.
- **Gap** to the next nag is the interval of the current tier. The user sets it for each tier with the "Every" stepper on the Bedtime tab, in whole minutes, at least 1 minute (30, 15, 6, and 3 minutes by default). Like the quiet-hours timing steppers, it takes a typed value on a double-click. A new tier nags at once, so the first nag of each tier comes at the tier's start time instead of at the end of the previous tier's longer gap. The "next nag" time in the window is therefore exact.
- **Ramp** comes from the user's recent nights, from 30 minutes to 4 hours (see [Habit](#habit)). The user does not set it.

The clock and the habit decide when each tier starts. The user decides how often and how each tier nags: on the Bedtime tab, each tier has its interval, its alerts (any combination of a Windows notification, a banner, and one of the two [full-screen covers](#full-screen-covers), or none of them), a sound (none, one of the six built-in sounds, or a file of the user's own, see [Sounds](#sounds)), and a volume. A tier that shows a banner also has a banner colour. If a tier shows both a banner and the cover, the banner shows on top of the cover. Each tier also has its own title, message, and position for each of its alerts, its own text colour and text opacity for the banner and each cover, and its own opacity for each cover, in the same [alert editor](#alert-editor). So the notification, the banner, and the cover can show different text.

The app shows every clock time in 12-hour form with AM or PM (`TimeWindow.Format`), for example 11:05 PM. In custom text, `{time}` shows the clock time. Empty custom text means the built-in text. A banner stays for 4 seconds in the Gentle tier and 2 seconds longer in each later tier. A click on a banner hides it at once. The banner never takes focus, so the click does not take focus from the app below it.

With the default schedule, no history (a 2-hour ramp), and the default tier settings, the tiers are as follows:

| Tier | Starts | Every | Alert | Sound |
|---|---|---|---|---|
| Gentle | 8:00 PM | 30 min | Notification | None |
| Firm | 9:00 PM | 15 min | Banner (6 s) | Ding at 35 % |
| Harsh | 10:00 PM | 6 min | Banner (8 s) | Phone at 55 % |
| Relentless | 11:00 PM | 3 min | Full screen | Alarm at 75 % |

Nags stop at the "stop nagging" time (5:00 AM by default). Each alert in each tier has its own built-in title and message (`NagMessages`). They get harsher with each tier, and every message shows the current time.

These rules protect the user and the people near them:

- **Nobody at the screen.** While the PC is locked, the display is off, or a screen saver runs, no nag shows and no sound plays (`DesktopWatch`). When the user comes back, a nag that came due in that time shows at once.
- **Not in use.** A nag shows only while the user uses the PC: there was keyboard or mouse input in the last 10 seconds (`UserIdle`). Otherwise the nag waits, and it shows at the next input. So a user who leaves the PC unlocked and goes to bed gets no nag and no sound, and no free full-screen covers are used up on an empty room. A user who watches a video without touching the keyboard or mouse also gets no nag until the next input.
- **A free full-screen cover always ends.** The dismiss button unlocks after 8 seconds. One click then closes the cover. If nobody clicks it within 10 seconds, the cover closes by itself, so it does not hold the screen of a user who is asleep or away. A cover with [penalty words](#full-screen-penalty) holds the screen until the user types them, but it closes when nags stop, so it never holds the screen after the stop time.
- **Daylight saving time.** If the clock moves back during the night, the scheduler treats the last nag as old and nags again. It does not go silent for an hour.

### Overtime counter

The "Overtime counter" switch, under the "Nag me to go to bed" switch in the Schedule card, shows a small counter (`OvertimeCounter`) on the screen, in the top-right corner by default. The switch is on by default. The counter shows only while nags are active: nagging is on, nags are not paused, and the time is inside the nag window.

- Before the ideal bedtime, the counter shows the time that is left, for example "Bedtime in 42 min", in white. It rounds up, so it never shows 0 minutes while the ideal bedtime is still ahead.
- From the ideal bedtime, it shows the time past the ideal bedtime, for example "1 h 12 min past bedtime", in bright red (`#FF3B30`).
- The opacity (100 % by default) is the same for both states. It fades the text and its outline together.

The counter stays on the screen for the whole nag window, so it must not get in the way. It is only a line of text, with no background. The text has a dark outline, so it stays readable on a light window. It never takes focus, and every click goes through it. Each second, it moves to the screen under the mouse pointer. Like the soft cover, it also shows while a full-screen app is in front.

The text button next to the switch opens `CounterEditor`, a small panel at the bottom right of the screen. The panel has one tab for each state, with the colour of that state, and the opacity for both states. While the panel is open, a preview of the counter shows instead of the counter and follows each change. The user drags the preview to move the counter. The position is a [`Placement`](#alert-editor) position inside the working area less a 12 px margin, so the default position (flush right and flush top) is the top-right corner. The preview has a dark fill and a dashed outline, because the counter is a colour-keyed window, and such a window lets a click through every pixel of the key colour. "Save" keeps the changes, and "Cancel" or Esc drops them. "Reset to default" on the text button resets the colours, the opacity, and the position.

### Habit

`NightLog` (`src/MidnightManager.Core/NightLog.cs`) keeps one observed bedtime for each night, together with the start time, ideal bedtime, and stop time in effect that night, and whether nags were paused that night. `MainForm.UpdateHabit` sets the scheduler's ramp from it.

- **Observed bedtime** is the time of the last keyboard or mouse input of the night. The app observes while the time is inside the nag window and nagging is on, also while nags are paused, because the history records what the user does, not what the app shows. The input time can be earlier than the start time.
- **Sleep gap.** After an idle gap of 3 hours or more that starts at or after the start time, the night is closed, and later input does not change it. So a user who goes to bed at 1:00 AM and uses the PC at 5:00 AM gets 1:00 AM. A gap that starts before the start time is a break in the evening, not sleep. The stored bedtime is always the latest input, so a new input 3 hours or more after it proves the gap, even after a restart or while the PC sleeps.
- **Killed night.** If the app was killed while nags were locked, the next start moves that night's bedtime to its stop time (`NightLog.MarkKilled`). The app sees no input after a kill, so without this the time of the kill would count as the bedtime, and the kill would make the next nights gentler. See [Process and startup](#process-and-startup).
- **Lateness** of a night is the observed bedtime minus that night's ideal bedtime, in minutes, limited to that night's window. An idle evening counts as in bed at the start time. Because each night keeps its own schedule, a later change to the schedule does not change how late past nights were.
- **Grace.** A night up to 30 minutes past its ideal bedtime counts as on time, so it costs nothing (`NightLog.Graced`). A later night counts its full lateness, not only the minutes past the grace, so the grace rewards near-on-time nights only. The history window and the habit line still show the real lateness.
- **Few nights.** Until 7 nights are recorded in the 30 nights before tonight, each mean of the habit counts the missing nights as on time (`NightLog.HabitMean`). This applies to the ramp, the improvement bonus, and the [full-screen penalty](#full-screen-penalty). So one late night with no history behind it does not read as a late habit: a night 3 hours late, alone, counts as a mean of about 26 minutes.
- **Cost** of a late night is its lateness multiplied by 2 × the "Harshness" slider (0 % to 100 %, 50 % by default). An early night always gives back 1 minute for each early minute. The cost is applied to each night before the mean, so at a high harshness a late night outweighs an early night of the same size.
- **Ramp** is 2 hours minus the mean cost of the recorded nights in the 30 calendar nights before tonight, limited to the range from 30 minutes to 4 hours, plus the improvement bonus. With no recorded nights, the ramp is 2 hours. Tonight is not included, so the ladder times stay the same for the whole night.
- **Improvement bonus** (`NightLog.Improvement`) is the number of minutes by which last night was earlier than the mean lateness of the 30 calendar nights before it. Harshness does not change it. It is added after the 30-minute limit, and the total ramp is at most 4 hours. So a night that is still past the ideal bedtime, but earlier than usual, gives a gentler next night, even when the habit holds the ramp at 30 minutes. If last night has no record, or if it was not earlier than that mean, there is no bonus.
- **The bonus rewards a change, not a level.** If the user keeps the new bedtime, the mean catches up within 30 nights and the bonus goes back to 0. From then on, only the cost of the new bedtime sets the ramp.

A night with no record, because the PC was off or asleep for the whole window, does not make the ramp harder or softer, because the app cannot tell whether the user was in bed. The only exception is the [few nights](#habit) rule, while fewer than 7 nights are recorded. Time without input counts as time in bed, so a user who watches a video without touching the keyboard or mouse gets an earlier observed bedtime than the real one.

The Ladder card has one box for each tier, filled with the colour of that tier. The box of the selected tier stays bright, and the boxes of the other three tiers are dimmed. A click on a box, or on a tier tab in the Tiers card, selects that tier and shows its settings. The play button next to a box shows that tier's nag.

The first line of the Ladder card shows the mean lateness and the number of recorded nights. Right-clicking it offers "Clear history", which asks the user to confirm. It is disabled while nags are [locked](#pause-and-nag-lock).

Clicking it opens the history window (`HistoryDialog`). The window has one row for each calendar night, newest first, back to the oldest stored night. Each row shows the date, the observed bedtime, the minutes late or early, that night's ideal bedtime, and a bar left (early, green) or right (late: amber up to 60 minutes, red beyond) of the ideal bedtime. The bar reaches its end at 3 hours. A night with no record shows "No record". A night on which nags were paused shows "Paused". Nights older than the 30 that set the ramp are dimmed. The window also has a "Clear history" button.

### Pause and nag lock

The pause button in the status bar, and the pause item in the tray menu, pause nags only. Quiet hours have their own switch. While nags are paused, no nag shows and no nag sound plays. The app still observes the night for the [habit](#habit).

While the nag lock is on and nags are locked (see **Locked state** below), the user must retype the nag lock text in `TypingDialog` to pause. Otherwise, the pause button pauses at once. The dialog shows the text, and the part typed correctly turns green. The first typo turns red, and so does the word counter under the box. The counter counts only the words that are typed in full. Typing then stops until the user deletes the typo with Backspace, so a long text stays possible to finish. "Pause nags" is enabled only when the whole text matches (`PauseLock`). The shown text scrolls so that the line being typed is the top line, and it stops when the last line is in view. The comparison is exact, except that each run of white space counts as one space. Paste is off. To resume, the user clicks the button again, with no text.

The Nag lock card on the Settings tab turns the lock on and off (off by default) and holds the text. Empty text means the built-in text, which has about 100 words. The box shows the built-in text greyed out while it is empty (`CueTextBox`), as the boxes of the [alert editor](#alert-editor) do. The text keeps no line breaks, because the settings file has one line for each value.

**Locked state.** Nags are locked while nags are active: nagging is on, nags are not paused, and the time is inside the nag window (`MainForm.NagsLocked`). Outside the nag window, nothing is locked, so the user can set up the app in the day without the lock text. `MainForm.Tick` enables and disables the controls below when the window starts and ends. "Reset all settings to default" and "Clear history" check the lock again after the user confirms, because the window can start while the question is open. Each way to stop the nags then waits for a pause, so it costs the lock text while the lock is on. While nags are locked, these controls are disabled, and an amber hint tells the user to pause nags first:

- the "Nag me to go to bed" switch, so nagging turns off only after a pause,
- the start time, the ideal bedtime, and the stop time,
- every control of the Auto-start and Nag lock cards,
- "Reset all settings to default",
- "Clear history", in the Ladder card's menu and in the history window, because it also clears the habit that sets the [penalty words](#full-screen-penalty),
- "Quit" in the tray menu.

The tier settings and the harshness stay free.

**Auto-start.** The Auto-start card on the Settings tab has "Resume paused nags at" and a time (on and 9:00 AM by default). A pause ends at the first such time after the pause started (`TimeWindow.NextAt`), so a pause skips one night only. With auto-start off, a pause lasts until the user resumes.

The pause itself is kept in memory only, so a restart of the app resumes nags. Turning nagging off ends a pause, so nagging that is turned on again is not paused.

#### Pause penalty

A pause prepays the full-screen covers that it skips (`CoverPenalty.Prepay`). The penalty is the number of words that the paid covers would cost from now until the usual bedtime, which is the ideal bedtime plus the habit lateness (see [Full-screen penalty](#full-screen-penalty)). So a pause is neither a cheaper way out of the covers nor a dearer one.

- The estimate steps through tonight's tiers from now, one interval at a time. Each nag of a tier that shows the "Full screen" cover counts as a cover. It is free while free covers are left, and the covers already shown tonight count. Otherwise it costs the words of the meter at that time. After a paid cover, the estimate also waits for the typing, at 40 words per minute, because the next nag waits a full gap after the words. The estimate ignores the nag that a new tier sends at once.
- A pause at or after the usual bedtime has no penalty. With a habit at or before the ideal bedtime, the default tiers give no penalty, because no default tier before the ideal bedtime shows the cover.
- The total of the lock text and the penalty stops at 3,000 words (`PauseLock.MaxWords`), and a custom text that is already longer gets no penalty.

With the default schedule and tiers, a pause at 9:00 PM costs the lock text plus about these words:

| Habit lateness | Penalty |
|---|---|
| 1 h 30 min | 108 words |
| 2 h | 252 words |
| 3 h | 480 words |
| 5 h | 924 words |

The lock dialog shows the penalty words only after the lock text matches. It then replaces the lock text with the penalty words, clears the typed text, and names the covers that the pause skips in its instruction. "Pause nags" is enabled only when the penalty words match too. Cancel ends the pause attempt, and the next attempt starts again from the lock text. The words are short common words, new for each pause attempt, so they cannot be learned by heart. The penalty applies only when a pause asks for the lock text.

The Nag lock card and the top of the history window show the number of penalty words, as "Additional penalty to pause now: 252 words". Outside the nag window, a pause is free, so they show the penalty of a pause at the start time, as "Additional penalty to pause at 8:00 PM: 252 words".

A night counts as paused when nags were paused at some time inside that night's nag window (`NightLog.MarkPaused`). The mark is stored with the night's bedtime in `nights.txt`, and "Clear history" removes it with the rest of the record. The history window shows "Paused" in the row of each paused night. The mark does not change the penalty: a paused night still counts in the habit, so a habit of late paused nights makes the next pauses cost more.

### Full-screen penalty

The first "Full screen" nag covers of each night are free: they close with one click after 8 seconds, or by themselves 10 seconds later. After the free covers, the user must type random penalty words to close each cover (`CoverPenalty.Count`). A paid cover bills the minutes since the nag before it, as a taxi meter does: its words are the interval of the tier that shows it, in minutes, multiplied by the speed.

- **Speed.** The speed is 1 word per minute for each 30 minutes of lateness, at least 1 and at most 4 words per minute. The lateness is the larger of the lateness now (the minutes past tonight's ideal bedtime) and the habit lateness (the mean lateness less the [improvement bonus](#habit)). So a late habit starts the meter at the speed of the usual bedtime, and after the usual bedtime, the clock makes it faster. A night earlier than usual makes the next night start slower.

  | Lateness | Speed | A cover in the Relentless tier (every 3 min) |
  |---|---|---|
  | 1 h | 2 words per minute | 6 words |
  | 2 h or later | 4 words per minute | 12 words |

- **Most speed.** The speed stops at 4 words per minute, which is the speed at 2 hours late. Without this limit, the words of a night grow with the square of its lateness, because each cover costs more and the night is longer. With it, past 2 hours late, the words grow only with the length of the night. So only a habit of about 5 hours late gives about 1,000 words in a night.
- **Interval.** A longer interval gives fewer covers that each cost more, so a night costs about the same whatever the interval. The time that the user takes to type the words is not billed, because the next nag waits a full gap after the words (see **No nag on top** below).
- **Mean lateness.** The free covers and the speed use the mean lateness of the recorded nights in the 30 nights before tonight, after the [grace](#habit) and with the [few nights](#habit) rule. These are the same nights that set the [ramp](#habit), but harshness does not change the mean. Tonight is not included, so the free covers and the habit lateness stay the same for the whole night.
- **Free covers** (`CoverPenalty.FreeCovers`) are the sum of three parts:

  | Part | Free covers |
  |---|---|
  | Habit | 10, less 1 for each full 30 minutes of the mean lateness, and at least 5. A mean below 30 minutes gives 10, 30 to 59 minutes gives 9, and 150 minutes or more gives 5. |
  | Improvement | 1 for each full 30 minutes of the [improvement bonus](#habit), added above the floor of 5, as for the ramp. |
  | On-time nights | 1 for each 3 on-time nights in the 30 nights before tonight. A night is on time when it is at most 30 minutes late, and an early night is on time too. |

- **Cap.** A cover costs at most 3,000 words, the same cap as the [pause penalty](#pause-penalty).
- **A night.** With the default schedule and tiers, and typing at 40 words per minute, a night that ends at the usual bedtime costs about 120 words with a habit of 1 h 30 min late, 260 words with 2 h, 490 words with 3 h, and 940 words with 5 h.
- **Night.** The count of covers starts again each night. The count is kept in memory only, because the app stores only input times and pause marks about the user's nights (see [Settings](#settings)). So a restart of the app also starts the count again.
- **Typing.** After the button unlocks, it shows the number of words, for example "Type 120 words to close". A click opens `TypingDialog`, the same dialog as the pause lock, with the penalty words. When they match, the cover closes. Cancel or Esc goes back to the cover and drops the typed text. The words are the short common words of the pause penalty (`PauseLock.Words`), new for each cover.
- **Holding.** The cover does not close by itself, and Alt+F4 does not close it. It closes without the words when nags stop: the user pauses nags, nagging turns off, or the stop time comes (`NagOverlay.Release`).
- **No nag on top.** While the cover holds the screen, no new nag comes and no nag sound plays. A test does not replace the cover. After the user types the words, the next nag waits a full gap of the tier at that time (`NagScheduler.RestartGap`). Without this, a gap or a tier start that passed during the typing would make the next nag due at once, and the covers would follow each other with no break.
- **Scheduled nags only.** "Test nag" and the play buttons of the Ladder card show a free cover and do not count. The quiet-hours "Full screen" alert is always free.

## Full-screen covers

The "Alert" dropdown offers two covers. Both fill the screen under the mouse pointer, so ticking one clears the other.

| | Soft full screen | Full screen |
|---|---|---|
| Class | `SoftCover` | `NagOverlay` |
| Look | A navy tint, with the text near the top by default | Navy, with the text and the "Close" button in the centre by default |
| Opacity | 20 % by default, from 0 % to 100 % | 95 % by default, from 1 % to 100 % |
| Mouse and keyboard | Never takes focus, and every click goes through to the window below | Takes focus, blocks the mouse and the keys that switch apps, and the dismiss button unlocks after 8 seconds |
| How it ends | By itself, after 8 seconds and a fade | When the user clicks "Close", or by itself 10 seconds after the button unlocks. A nag cover with [penalty words](#full-screen-penalty) ends only when the user types them or nags stop. |

Both covers show while a full-screen app, such as a game or a full-screen video, is in front. The "Full screen" cover also takes focus from that app, because an exclusive full-screen game stays above every window until it loses focus. So the cover drops such a game to the desktop.

While the "Full screen" cover shows, `TaskSwitchGuard` swallows the keys that switch to another app: Alt+Tab, Alt+Esc, Ctrl+Esc, and the Windows keys. Without it, Alt+Tab would bring back an exclusive full-screen game, which then stays above the cover. The guard is a low-level keyboard hook, which sees every key of the session. So it is installed only while the cover shows, it reads only the key code, and it stores nothing. Ctrl+Alt+Del still works, because Windows never passes it to a hook. A preview in the [alert editor](#alert-editor) has no guard.

Windows does not give focus to a background app. So for the switch, `NagOverlay` attaches its thread to the input queue of the window in front (`AttachThreadInput`).

`SoftCover` is a layered window with per-pixel alpha, because `Form.Opacity` would fade the text along with the tint. The text has a dark outline, because a light tint does not darken a bright window enough for white text.

The "Full screen" cover stops at 1 %, because `NagOverlay` uses `Form.Opacity`, which fades the text and the "Close" button along with the tint. So the cover never becomes fully invisible while it holds the screen. The soft cover has no limit. At 100 %, it hides the windows that its clicks go through to, but it ends by itself after 8 seconds.

## Alert editor

The text button (the Lucide `type` icon) opens `AlertEditor`, a small panel above every window, at the bottom right of the screen. The panel has one tab for each alert and opens on the first ticked alert. Each tab has a title and a message. The banner tab and the two cover tabs also have a text colour and a text opacity (the "Text" row), and the two cover tabs have the opacity of that cover (the "Cover" row). An empty box means the built-in text, which the box shows greyed out. Quiet hours and each nag tier have their own values.

While the panel is open, the real alert of the selected tab shows on the same screen and follows each keystroke, each colour, and each move of a slider. The previews are separate instances of `AlertBanner`, `SoftCover`, and `NagOverlay` in an edit mode, so the same code draws the preview and the alert. In the edit mode, a preview does not fade out, does not take focus, and does not count down. The notification has no preview, because Windows places it.

The user drags the banner, or the text block of a cover, to move it (`PreviewDrag`). The text block of the full cover includes the "Close" button. A dashed outline shows the text block of each cover. The soft cover also gives the block a faint fill, because a layered window takes a click only on a pixel whose alpha is above zero. In the preview, the "Close" button stays locked, as when the cover first shows, and the disabled button lets the drag through to the cover.

A position is two fractions of the free space around the block (`Placement` in `src/MidnightManager.Core/Placement.cs`): 0 is flush left or top, 1 is flush right or bottom, and 0.5 is the centre. So an alert stays fully on the screen on any monitor and for any length of text. The banner moves inside the working area, so it never goes under the taskbar. The text of a cover moves inside the whole screen.

| Alert | Default position |
|---|---|
| Banner | Centred, 4 % of the free height from the top |
| Soft full screen | Centred, 18 % of the free height from the top |
| Full screen | The centre of the screen |

The banner always has the same size. Its title is one line, and its message wraps to two lines. Text that does not fit ends with an ellipsis (…).

The title and the message share one text colour, white by default. The text opacity (100 % by default) fades only the text into its background, so the banner colour and the cover tint stay the same. The banner and the "Full screen" cover draw their text with GDI, which ignores alpha, so they blend the text colour into their solid background (`Theme.Faded`). The soft cover draws the text and its outline into one layer and then fades the layer, because a translucent fill would show the outline under the inner edge of each letter.

"Save" keeps the changes, and "Cancel" or Esc drops them. "Reset to default" on the text button resets the text, the text colours, the positions, and the opacities of quiet hours or of the selected tier.

## Sounds

Each sound choice, for quiet hours and for each nag tier, offers the six built-in sounds and the user's own files. "Choose file…" at the end of the list opens a file picker. The picker rejects a file that Windows cannot play.

The user's own files are one shared list, so a file added in one sound choice shows in every sound choice. Each of these files has a remove button (×) at the right of its row. Removing a file takes it off every list, but the file stays on the disk. A sound choice that played the removed file gets its default sound back.

| | Built-in sounds | The user's own file |
|---|---|---|
| Source | SFX Kit WAV files, embedded in the `.exe` | Any file that Windows can play, such as MP3, WAV, or WMA. The app stores its path and does not copy it. |
| Player | `SoundPlayer` | MCI (`mciSendString`), because `SoundPlayer` plays only PCM WAV |
| Loudness | Normalized, so one volume setting sounds alike for all six | As recorded |
| Length | Full length | At most 1 minute, because an alert has no stop button |

If the file is gone or Windows can no longer play it, the app plays the built-in Alert sound instead, so an alert never goes silent.

## Settings

The settings file is `%APPDATA%\Midnight Manager\settings.ini`. It has one `Name=value` line for each public field of `Settings`. A missing line, an unknown line, or a line that does not parse gets the default value. Values out of range are clamped. The uninstaller does not delete this file, so a reinstall keeps the user's settings.

The "Reset all settings to default" button, on the Settings tab, asks the user to confirm and then replaces every value in this file with its default. It is disabled while nags are [locked](#pause-and-nag-lock). It does not change the "Start with Windows" switch, because that switch is the registry `Run` value (see [Process and startup](#process-and-startup)), not a value in this file.

The history of observed bedtimes is `%APPDATA%\Midnight Manager\nights.txt` (see [Habit](#habit)). It has one line for each night, for example `2026-11-28=2026-11-29 01:42,22:00,23:00,06:00,paused`: the date on which the night's window starts, then the observed bedtime to the minute, then that night's start time, ideal bedtime, and stop time. The last value, `paused`, is there only for a night on which nags were paused (see [Pause penalty](#pause-penalty)). The app writes the file when tonight's observed bedtime changes, so at most once a minute. A new night removes the nights older than 90 nights, so the history window can show about 3 months while the ramp uses only the last 30. A line that does not parse is skipped, and so is a line in the first format, which had no schedule. The file holds only input times, the stop times of [killed nights](#habit), and pause marks, and it stays on the PC. "Reset all settings to default" does not clear it, because the history is a record, not a setting. The uninstaller does not delete it, like the settings file.

The per-tier nag settings are comma-separated lists with one value for each tier, Gentle first. For example, `NagBanners=False,True,True,False` turns on the banner for the Firm and Harsh tiers. A backslash escapes a comma or a backslash inside a value, so custom text can contain commas. A list with the wrong number of values, or with one value that does not parse, keeps its default.

`CustomSounds` holds the paths of the user's own files. It is a comma-separated list like the per-tier lists, but it can have any number of values. `SoundId` and `NagSounds` use the index `Settings.CustomSound` (6) for one of these files, and `SoundFile` and `NagSoundFiles` hold its path. A custom index with no path gets the default sound. When the settings load, every path in `SoundFile` and `NagSoundFiles` joins `CustomSounds`, so settings saved before the shared list existed keep their files. Paths that differ only in letter case are the same file.

The selected microphone is stored by its name. If that microphone is not connected, the app uses the Windows default microphone but keeps the saved name. When the microphone is connected again, the app uses it again.

## Third-party material

| Material | License | Where |
|---|---|---|
| Lucide icon `palette`, the colour buttons | ISC | `PaletteButton` in `src/MidnightManager/Controls.cs` |
| Lucide icon `type`, the text buttons | ISC, and MIT because it comes from Feather | `TextButton` in `src/MidnightManager/Controls.cs` |
| Cinzel Bold "M", in the app mark | SIL Open Font License | `MoonGlyph.cs` and `src/tools/make_icon.py` |
| The six alert sounds, from SFX Kit by Wyzowl | CC0 1.0 | `src/MidnightManager/sounds/`, embedded in the `.exe` |

The ISC and MIT licenses require their notices in every copy. `src/MidnightManager/third_party_notices.txt` holds it. The build copies that file next to the `.exe`, and the installer installs it. CC0 needs no notice, but the file still names the source of the sounds. Add the notice for any new third-party material to that file.

The sound files are not byte-identical to SFX Kit. Each one was converted from 24-bit to 16-bit mono PCM and normalized to a peak of -1 dBFS, so one volume setting gives every sound a similar loudness. `Sounds` reads the samples to apply the volume, and it reads only 16-bit PCM.

## Process and startup

- **One instance.** `Program` holds the `MidnightManager.Running` mutex. A second launch, for example from the Start Menu, signals the `MidnightManager.Show` event and exits. The running instance then opens its window.
- **Tray life.** Closing the window hides it. The app quits only from the tray menu, at sign-out, or at shutdown. While nags are [locked](#pause-and-nag-lock), "Quit" in the tray menu is disabled.
- **Kill guard.** While nags are locked, the app also refuses to be ended in other ways:
  - `KillGuard` adds an entry at the top of the process's own access list. The entry denies everyone the right to end or suspend the process. So Task Manager, `taskkill`, and Resource Monitor get "Access is denied". When the lock ends, the app puts the original access list back.
  - `OnFormClosing` refuses a close request from another process (`CloseReason.TaskManagerClosing`), for example `taskkill` without `/f`. It then shows a Windows notification that says nags are locked and how to quit.
  - Windows does not tell a process when a request to end or suspend it is refused. So the app cannot report those attempts. The tool that tried shows "Access is denied".
  - An admin can still end the app from an elevated Task Manager or `taskkill`, because the debug privilege skips the access list. A per-user app without admin rights cannot prevent this. The access list also stops a standard user from ending the app if it hangs while nags are locked. Sign-out still ends it.
  - While nags are locked, `%APPDATA%\Midnight Manager\locked.txt` holds the date on which tonight's nag window starts. The app deletes the file when the lock ends, and when it closes at sign-out or shutdown. So a file found at the next start means a kill, and that night counts as a [killed night](#habit). A power cut, a hard reset, or a crash of the app while nags are locked also leaves the file, so that night counts as killed too.
- **Autostart.** The app uses the per-user `Run` registry value `Midnight Manager`, with the command `"<path>\MidnightManager.exe" /background`. The `/background` switch starts the app with the window hidden. The "Start with Windows" switch is on the Settings tab.

## Installer

The installer is per user and needs no admin rights. It installs to `%LOCALAPPDATA%\Programs\Midnight Manager`, adds a Start Menu entry, and registers an uninstaller.

- Setup stops with a message if .NET Framework 4.8 is missing. Windows 10 includes it only from version 1903.
- The "Start Midnight Manager when Windows starts" task is selected by default. It writes the same `Run` value as the app's "Start with Windows" switch. Setup offers the task only on a fresh install, so an upgrade keeps the choice that the user made in the app.
- The uninstaller always deletes the `Run` value, because the app's switch can write it even when the task was not selected.
- `AppMutex` uses the app's mutex name. Setup and the uninstaller therefore ask the user to quit the running app before they replace or delete files. While nags are locked, the user must pause nags first, because "Quit" is disabled.
- The "Use default settings" task is not selected by default, and setup offers it on every install. The uninstaller keeps the settings file, so without the task, an upgrade or a reinstall always brings the old settings back. The task deletes `settings.ini` before the app starts again, so the app starts with every default, as after "Reset all settings to default". It keeps the history, and the `Run` value stays as it is. On a first install, there is no file, so the task changes nothing.
- The `AppId` GUID in the script must never change. Windows uses it to match upgrades and the uninstaller to this app.

## Build and test

| Where | Command | What it does |
|---|---|---|
| Dev container | `dotnet test src/MidnightManager.Tests` | Runs the Core tests. |
| Dev container | `dotnet build src/MidnightManager.sln` | Compiles all projects, including the `net48` app, as a compile check. |
| Windows | `src\build.cmd`, or `powershell -ExecutionPolicy Bypass -File src\build.ps1` | Runs the tests, builds the Release app, and writes `src\installer\Output\MidnightManagerSetup-<version>.exe`. It needs the .NET SDK and Inno Setup 6. |

The version comes from `<Version>` in `src/Directory.Build.props`. The installer reads it from the built `.exe`.

The tray icons and the in-app mark are drawn at run time by `MoonGlyph`. The `.exe` icon, the window icon, and the installer icon come from `app.ico`. To change the mark, change the shapes and colours in both `MoonGlyph.cs` and `src/tools/make_icon.py`, then run `python3 src/tools/make_icon.py`.

The tray icon shows the app state by the colour of the M: soft gold when normal, orange for a loudness warning, red for an alert, and grey when no feature is active. The tile and the moon do not change.

The M is the outline of the Cinzel Bold "M" glyph, copied into both files as points. Windows does not include Cinzel, so the app does not use the font itself. Cinzel uses the SIL Open Font License, which permits its use in a logo.
