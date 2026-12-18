# Plan: the bedtime cat and the new look (1.4.0)

Version 1.4.0 turns the bedtime nags into a companion: a sleepy pixel-art cat that lives on the screen during the nag window. It also gives the window a new look. The mockup is the canvas "Midnight Manager 1.4 mockup" (https://claude.ai/artifact/Cis8NjG4WzdDZyUsaMP96Z).

## Decisions

| Topic | Decision |
|---|---|
| Character | An original sleepy black cat in flat, blocky pixel art, 16 by 16 pixels, with gold eyes, a light outline, and a blue nightcap between its ears. Its default name is Dozy, and the user can rename it. |
| Tone | The cat is there to entertain, and the humour is in what it does, never in what it says. Written jokes make the cat read as a brand mascot, so the cat makes only cat sounds, and the speech bubble states plain facts about the user's night (see [Words](#words)). Late nags get bolder, not meaner: the cat gets bigger, louder, and more in the way, and the covers add friction. |
| Fit | The cat replaces the banner and the Windows notification in the nag tiers. The sound and the two full-screen covers stay. Quiet hours keep their banner and notification. |
| Data | Mood, rewards, and unlocks come only from the existing 90-night history. The app stores no new data about the user's nights. An unlock lapses when the nights that earned it leave the history. |

## Research behind the design

The levers come from published research on bedtime procrastination, in-game stop cues, and companion characters. Most of the evidence is from lab studies, gambling, and phone use, not from bedtime nags for gamers.

| Finding | What the app does |
|---|---|
| Forceful wording causes pushback, and a human-like agent that gives orders causes more. No study shows that harsher wording works. | The bubble states facts and asks, and it never gives orders. Escalation is size, place, sound, and friction. |
| A question about the user's own behaviour ("Still the plan?") works better than a plain fact. A bare elapsed-time counter does nothing. | The bubble states facts about the user's own night, often compared with the usual night, and some end in a short question such as "Still the plan?". |
| If-then plans (d = 0.65 over 94 tests) and reminders of a limit that the user set raise follow-through. | "Your plan" on the Companion page, and the "One more" deal, which the cat quotes back. |
| Identical warnings stop working within days. Varied warnings keep working. | Several antics per tier that change place, and several phrasings per situation. |
| A one-click way out did most of the work in the "one sec" study. | "Going to bed" is the first button of every speech bubble. |
| A broken streak makes people quit. A reward for coming back works best (+27 % in a megastudy). Promised rewards weaken motivation, and praise does not. | No streak counter. Praise for a night earlier than the user's own average. Unlocks are surprises with hidden rules. |
| Interrupting a match makes players angry. An interruption at a break point causes less frustration. | Gentle and Firm nags wait for a likely break point (see [Break points](#break-points)). |

## The cat by tier

Each tier has a set of antics. Which of them can play depends on what is on the screen (see [Where the cat can go](#where-the-cat-can-go)).

| Tier | Antics |
|---|---|
| Gentle | **Peek**: the cat peeks up over the taskbar with wide eyes. **Loaf**: it loafs on the taskbar and blinks slowly. **Snack**: it eats from a bowl, then stops and stares at the user. One speech bubble per nag, with "Going to bed" and "One more" (see [Deals](#deals)). |
| Firm | **Stare**: it sits on the title bar of the window in front and stares at the user. **Mug**: it slowly pushes a mug off that title bar, with a crash sound. |
| Harsh | **Sign run**: it runs across the bottom of the screen with a "BED" sign, stops, and runs back. **Box**: it sits in a box in a corner and screams. It snores if "Snore out loud" is on. |
| Relentless | It sleeps in the middle of the "Full screen" cover. The penalty words stay as they are. |

Two antics answer the user. After "Going to bed", the cat wiggles, says "mrrp", and leaves. If the user is still at the PC when the hold ends, the cat comes back and stares, and it says nothing.

A click on the cat or on its bubble always sends it away. The cat never moves the pointer, and it never blocks a click, except on the full-screen cover. Each antic has a switch on the Companion page, so a user can turn off any antic that annoys them. The page names each antic by what it does, such as "Knocks a mug off your window", and never by the name of a meme.

## Where the cat can go

An antic needs a spot that the user can see. A title-bar antic is impossible over a full-screen game, and a taskbar antic is impossible when no taskbar shows. So when a nag fires, the app finds the stage of the screen, and it picks only from the antics that have a spot on that stage. The cat uses the monitor of the window in front.

| Stage | How the app tells | Spots |
|---|---|---|
| Desktop | No window is in front, or the window in front is the desktop or the taskbar. | Taskbar, bottom edge, corner |
| Windowed | The window in front has a title bar, is not maximized, and has room above its title bar for the cat. | Taskbar, title bar, bottom edge, corner |
| Maximized | The window in front is maximized, or it fills the working area. Its title bar is at the top of the screen. | Taskbar, top edge, bottom edge, corner |
| Full screen | The window in front covers the whole monitor, as a borderless game or a full-screen video does. | Top edge, bottom edge, corner |
| Exclusive full screen | Windows reports a Direct3D game in exclusive full-screen mode (`SHQueryUserNotificationState`). | None |

- **Taskbar** means the top of the taskbar, when the taskbar is at the bottom and does not hide itself. Otherwise the antic uses the bottom edge.
- **Title bar** is the top edge of the visible frame of the window in front (`DWMWA_EXTENDED_FRAME_BOUNDS`).
- **Top edge** antics hang the cat upside down from the top of the screen, so that it peeks down.

| Antic | Tier | Spots that it can use |
|---|---|---|
| Peek | Gentle | Taskbar, bottom edge |
| Loaf | Gentle | Taskbar, bottom edge, corner |
| Snack | Gentle | Taskbar, bottom edge, corner |
| Stare | Firm | Title bar, top edge |
| Mug | Firm | Title bar |
| Sign run | Harsh | Taskbar, bottom edge |
| Box | Harsh | Corner |
| Sleep on the cover | Relentless | The "Full screen" cover, on every stage |

The app picks the antic of the tier that has a spot and that the user saw least recently that night. If no antic of the tier has a spot, it takes one from the tier below. The app checks the stage again each second while an antic plays. If the spot goes away, for example because the user maximizes the window, the cat walks or drops out of view.

In exclusive full screen, nothing that the app draws shows over the game. So a nag plays only its sound there, and the speech bubble waits until the stage changes. The "Full screen" cover still works, because it takes the focus and drops the game to the desktop.

## Words

The cat and the speech bubble have separate jobs.

- **The cat** makes only cat sounds, such as "mrrp", "mew", "*crunch*", and the scream in the box. It never makes a joke in words.
- **The bubble** states one or two plain facts about tonight, in the voice of a normal app message. It has no jokes and no slang, and it never gives orders.

| Situation | Example |
|---|---|
| A plain nag | "8:40. Bedtime is 10:30." |
| The user's plan | "11:30. Your plan: finish the match and wind down. Still the plan?" |
| A deal that ends | "11:40. One more game was 25 minutes ago." |
| Later than usual | "12:20. You're usually off by 12:00." |
| Still at the PC after "Going to bed" | "You clicked Going to bed at 12:05." |
| A night earlier than usual | "Off at 11:50 last night, 35 minutes earlier than usual." |

The phrasings live in Core (`CompanionLines`), with a few for each situation. Each phrasing can use `{time}`, `{bedtime}`, `{usual}` (the usual bedtime from the habit), `{plan}` (the user's plan text), and `{deal}` (the time of the last "One more"). The app picks the order with a shuffle seeded by the night's date. So no phrasing repeats in one night, and the order differs every night, without stored data.

## Deals

"One more" holds the nags for a deal, and the cat comes back when the deal ends, with the deal in the bubble. A deal is 15 minutes the first time, then 10, then 5. From the Harsh tier, the bubble offers only "Going to bed". The deal is kept in memory only, like the pause.

"Going to bed" holds the nags for 10 minutes. If the user is still at the PC after that, the cat comes back and stares, and the bubble shows the time of the click.

## Break points

A Gentle or Firm nag waits for the first input after an idle gap of at least 20 seconds, such as a loading screen or the end of a match. It waits at most 3 minutes, so steady play cannot hold it back forever. Harsh and Relentless nags keep the present rule: they show at the next input when there was input in the last 10 seconds. No study tests idle gaps as break points in games, so these numbers are a first guess.

## Mood and unlocks

The cat's mood comes from the habit lateness (`NightLog`). It has four steps, from "Well rested" to "Exhausted", and the sprite shows it with its eyes and the bags under them. A night earlier than the user's own average gives a happy greeting at the first nag of the next night, even when that night was still past the ideal bedtime.

Unlocks are nightcap colours, a star pom, a moon blanket, slippers, and sleeping spots. Each one has a hidden rule over the 90-night history, for example "5 nights earlier than the average of the 30 nights before each". The Companion page shows the found items and a "?" for each item that is still hidden.

## Sprites

Each frame is a grid of palette letters in C# (`CatSprites`), 16 by 16 pixels. The style is flat and blocky, in the spirit of the Claude Code mascot: one fill colour for the body with no shading, square eyes, four stubby legs, and whiskers that stick out of the sides. The app adds the 1 px outline at load time, so the grids hold only fills, and whiskers have no outline. It scales the frames by a whole number with nearest-neighbour sampling, so the pixels stay sharp: 4 times on the desktop and 8 times on the Companion page, at 100 % display scale. The cat is a layered window with per-pixel alpha, as `SoftCover` is, and the speech bubble is drawn into the same window.

The frames are: sit with 9 faces (awake, sleepy, eyes closed, yawn, happy, tongue out, side glance, scream, wide-eyed stare), a loaf, sleep with 2 breaths, a front-facing waddle with 2 steps for walking and running, and eat with 2 frames (the head down at the bowl). The props are a mug, a box, a bowl, and the BED sign. Mood and unlocks add small overlays (eye bags, cap colours, the star pom, the blanket) on the same grid. No image files ship, so no licence applies.

## The new look

The look follows the plain dark style of a video site, not the square CPU-Z style of 1.3.

| Token | Value | Use |
|---|---|---|
| Background | `#0F0F0F` | The window |
| Surface | `#1A1A1A` | The few panels, such as "Tonight" |
| Raised | `#272727` | Chips, value pills, the selected menu item, secondary buttons |
| Line | `#272727` | Row dividers |
| Text | `#F1F1F1` | Text, and the fill of the primary button |
| Secondary | `#AAAAAA` | Hints and labels |
| Accent | `#F2C14E` | Switches that are on and the slider fill. It is the gold of the app mark. |

- A menu on the left replaces the tab bar. Its pages are Bedtime, Quiet hours, Companion, History, and Settings. History becomes a page instead of a dialog.
- Settings are rows: the label on the left, the control on the right, and a thin line between rows. Cards with frames go away.
- Buttons, value fields, steppers, and chips are pills. Switches are round. The primary button has a light fill and dark text.
- On Windows 11, the windows keep the round corners of the system.

## Order of work

Each step ends with a build and the Core tests in the dev container, and a run on Windows by the user.

1. The new look: `Theme`, the controls in `Controls.cs`, the menu, and the pages, with no change in behaviour.
2. The cat: `CatSprites`, the cat window, the four tier antics, and the removal of the banner and the notification from the nag tiers.
3. The words, the deals, the plan, and the break points.
4. Mood, the greeting after an earlier night, and unlocks.
5. Docs (`docs/info/architecture.md`, `README.md`), the principle in `CLAUDE.md`, and the version 1.4.0 in `src/Directory.Build.props`.

## Settings that go away

`NagBanners`, `NagNotifications`, and the per-tier banner and notification text, colours, and positions go away. `Settings.Parse` skips unknown lines, so an old settings file still loads. The alert editor keeps the two covers for each tier. The bubble's phrasings are not editable, because a pool replaces one fixed text. The user's own words go into "Your plan".
