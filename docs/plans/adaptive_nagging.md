# Adaptive bedtime nagging

The nagger gets a start time, an ideal bedtime, and a stop time. It also learns how late the user stays at the PC. A late habit makes the nags escalate faster after the ideal bedtime. A better habit makes them escalate more slowly. The user does not set the escalation speed. The app calculates it every night from the history.

## Decisions

| Question | Decision |
|---|---|
| Schedule | "Start nagging", "Ideal bedtime", and "Stop nagging at". The defaults are 10:00 PM, 11:00 PM, and 6:00 AM. |
| Before the ideal bedtime | Only the Gentle tier, with nags that come more often as the ideal bedtime gets near. The Firm tier starts at the ideal bedtime. |
| What adapts | Only the ramp: the time from the ideal bedtime to full force (the Relentless tier). |
| "Full force after" setting | It is removed. The ramp comes only from the history, within fixed bounds. |
| Habit memory | Fixed at 2 weeks. The user can clear the history. The harshness slider is the only control for how strict the app is. |
| Harshness | One slider, from 0 % to 100 % (50 % by default), sets how much a late night costs. It does not change how much an early night gives back. |
| What "up late" means | The time of the last keyboard or mouse input of the night (the "observed bedtime"). |

## Intensity

Intensity still goes from 0 to 1, and the tiers and the gaps between nags still come from intensity as they do now (`NagLadder.TierAt`, `NagLadder.IntervalAt`). Only the curve changes:

- From the start time to the ideal bedtime, intensity goes linearly from 0 to 1/3. This is the Gentle tier, and the gap shrinks from 30 minutes to about 14 minutes.
- From the ideal bedtime, intensity goes linearly from 1/3 to 1 over the ramp. So the Firm tier starts at the ideal bedtime, the Harsh tier starts halfway through the ramp, and the Relentless tier starts at the end of the ramp.
- After the end of the ramp, intensity stays at 1 until the stop time.
- If the start time and the ideal bedtime are the same, there is no Gentle phase.

The ideal bedtime must be inside the window from the start time to the stop time. If a change puts it outside the window, the app moves the ideal bedtime to the start time.

## Observed bedtime

The app observes the night only while the time is inside the nag window and nagging is on. Pause does not stop the observation, because the history records what the user does, not what the app shows.

On each tick, the app reads the time of the last input (`UserIdle`). That time can be earlier than the start time. The night's observed bedtime is the latest input time, with one exception: after an idle gap of 3 hours or more that starts at or after the start time, the night is closed, and later input does not change it. The 3-hour gap separates sleep from a break. A user who goes to bed at 1:00 AM and uses the PC at 5:00 AM gets 1:00 AM, not 5:00 AM. A user who is away from 8:00 PM to 11:30 PM and then stays up until 2:00 AM gets 2:00 AM, because that gap starts before the start time.

This rule needs no extra state. The latest input time is stored, so a gap is visible when a new input time is 3 hours or more after the stored time. The rule therefore also works after a restart, or after the PC sleeps.

The app records a night only if it runs at some time inside the window. If the PC is off or asleep for the whole window, that night has no record. The app cannot tell whether the user was in bed, out, or using another device, so a missing night does not make the ramp harder or softer.

## Habit and ramp

- **Lateness** of one night is the observed bedtime minus the ideal bedtime, in minutes. It is limited to the window: the earliest value is the start time minus the ideal bedtime (−60 minutes by default), and the latest value is the stop time minus the ideal bedtime.
- **Cost** of one night is its lateness. For a late night (lateness above 0), the cost is the lateness multiplied by 2 × harshness. So at 50 % a late minute costs 1 minute, at 100 % it costs 2 minutes, and at 0 % a late night costs nothing. An early night always gives back 1 minute for each early minute.
- **Habit** is the mean cost of the recorded nights in the memory period, which is the last 14 calendar nights before tonight. Tonight is not included, so the ladder times stay the same for the whole night. Because the period is in calendar nights, old late nights leave the memory even when the PC is off on newer nights.
- **Ramp** = 2 hours − habit, limited to the range from 30 minutes to 4 hours. With no recorded nights in the memory period, the ramp is 2 hours.

The cost is applied to each night before the mean, not to the mean. So at a high harshness, a late night outweighs an early night of the same size, and one mistake is not cancelled by one good night.

With the default schedule and the default harshness (50 %):

| Habit | Ramp | Harsh from | Relentless from |
|---|---|---|---|
| No history, or on time | 2 h | 12:00 AM | 1:00 AM |
| 30 min late | 1 h 30 | 11:45 PM | 12:30 AM |
| 90 min late or more | 30 min | 11:15 PM | 11:30 PM |
| 60 min early (in bed by the start time) | 3 h | 12:30 AM | 2:00 AM |

The same two nights, one 60 minutes late and one 60 minutes early, at each harshness:

| Harshness | Costs | Habit | Ramp |
|---|---|---|---|
| 0 % | 0, −60 | −30 | 2 h 30 |
| 50 % | +60, −60 | 0 | 2 h |
| 100 % | +120, −60 | +30 | 1 h 30 |

A plain mean is used instead of a weighted average over time, because the app can show it in one sentence ("48 minutes late on average over the last 2 weeks"). That sentence shows the mean lateness, not the mean cost, because the user knows what a late minute is.

## Storage

The history is in `%APPDATA%\Midnight Manager\nights.txt`, next to `settings.ini`. It has one line for each night, in the form `2026-11-28=2026-11-29 01:42`: the date on which the night's window starts, then the observed bedtime to the minute, in the invariant culture. The app writes the file when tonight's observed bedtime changes, at most once a minute, so a shutdown loses at most one minute. Lines older than the memory period are removed on write. A line that does not parse is skipped.

The file holds only times of keyboard and mouse activity. It stays on the PC, like the settings. "Reset all to default" does not clear it, because it is a record, not a setting. "Clear history" clears it.

## Settings

| Field | Change |
|---|---|
| `NagFrom` | Now the start time. Its default changes from 23:00 to 22:00. |
| `NagBedtime` | New: the ideal bedtime, 23:00 by default. `Settings.Clamp` moves it to `NagFrom` if it is outside the window. |
| `NagHarshness` | New: 50 by default, from 0 to 100. |
| `NagRampMinutes` | Removed. An old line is unknown and is ignored. |

An old settings file has `NagFrom=1380`, so its start time stays at 11:00 PM and the new ideal bedtime is also 11:00 PM. That user has no Gentle phase until they move the start time earlier. There is no migration code, because only one existing install is affected.

## Window

The Schedule card has "Start nagging", "Ideal bedtime", and "Stop nagging at" steppers. The "Full force after" stepper becomes a read-only value, for example "1 h 30, from your habit". Below it, the card has a line such as "Last 2 weeks: 48 min past your ideal bedtime on average (9 nights)", a "Harshness" slider with its percentage, and a "Clear history" button that asks for confirmation. A change to the harshness, or a clear, changes tonight's ramp at once, because the ramp is calculated from the stored nights. The final layout is checked on Windows, because the card may need more height.

The Tonight card labels become "<start> start" and "full force <time>". The ladder rows show the tier start times from the new curve.

## Steps

1. Core intensity: change `NagLadder.Intensity` and `NagScheduler` to use the start time, the ideal bedtime, the ramp, and the stop time. Verify with tests for the Gentle phase, a zero-length Gentle phase, the tier starts in the table above, and the stop time.
2. Core history: add a `NightLog` class that parses and writes the lines, records an input time with the 3-hour gap rule, and calculates the habit and the ramp. Verify with tests for the examples in [Observed bedtime](#observed-bedtime), the lateness limits, the cost at 0 %, 50 %, and 100 % harshness (the table above), old nights leaving the memory period, tonight not counting, the ramp bounds, and a round trip through the file format.
3. Settings: add `NagBedtime` and `NagHarshness`, remove `NagRampMinutes`, and clamp the ideal bedtime and the harshness. Verify with tests in `SettingsTests`.
4. App: load and save `nights.txt`, feed the tracker from `Tick`, set the scheduler's ramp from the history, and change the Schedule card, the Tonight labels, and the ladder rows. Verify that the app builds in the dev container, and then on Windows: change each time, move the harshness slider, clear the history, and check that a night with late use gives a shorter ramp the next night.
5. Docs: rewrite the "Bedtime nagging" section of `docs/info/architecture.md`, add `nights.txt` to the settings file section, and change the "Escalation follows the clock" principle in `CLAUDE.md` to include the habit. Then delete this plan.

## Known limits

- Time without input counts as time in bed, so a user who watches a video without touching the keyboard or mouse gets an earlier observed bedtime than the real one.
- A user who shuts down the PC before the start time gets no record for that night, so a good habit of that kind does not soften the ramp below 2 hours.
- A user who goes to bed late and uses the PC again less than 3 hours later, before the stop time, gets the later time.
