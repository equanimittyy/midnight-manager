# Midnight Manager

## What this project is

Midnight Manager is a small Windows tray app for people who stay up late at their PC. It runs two independent features side by side:

- **Quiet hours.** During a night window, it listens to the microphone. When the user stays too loud for a few seconds, it warns them with an on-screen banner, a sound, or a Windows notification.
- **Bedtime nagging.** It nags the user to go to bed. An algorithm decides when to nag and how hard. Early in the night, nags are rare and gentle. Later in the night, nags come more often, with harsher messages and stronger annoyances. It learns how late the user tends to stay up, and after late nights it escalates sooner.

The reference design is [QuietGuard](https://github.com/Lennyyydev/QuietGuard), which covers the quiet-hours half. QuietGuard has no license, so its code is all rights reserved: reuse its ideas, never its code or assets.

The stack is C# WinForms on .NET Framework 4.8. Windows 10 and 11 include that runtime, so users install nothing else. Distribution is an Inno Setup installer (per-user, no admin rights, Start Menu entry, uninstaller), not a bare `.exe`. The dev container has the .NET SDK for compile checks only. WinForms apps and the Inno Setup compiler run only on Windows, so run tests and installer builds happen on Windows.

Done well means: the user installs it once, and then it works every night with no setup. Alerts are hard to miss, and no single laugh sets off a false alarm.

## Principles

- **Private by construction.** The app measures loudness. It never records, stores, or sends audio. About the user's nights, it stores only the time of the last keyboard or mouse input, whether nags were paused, whether the app was killed while nags ran, and, until the night ends, when tonight's extra time ends and how many times it was taken. All of it stays on the PC.
- **Nothing to install but the installer.** No runtime downloads and no admin rights.
- **Escalation follows the clock and the habit.** Early in the night, a nag that is easy to ignore beats a nag that annoys. Late in the night, a nag that annoys beats a nag that is easy to ignore. A habit of staying up late brings the annoying nags sooner, and a better habit lets them come later. The ideal bedtime is a target, not the measure of success: a night earlier than the user's own average earns a gentler next night, even when it is still past the ideal.

## Working method

Bias to caution over speed; when in doubt these beat momentum.

1. **Think before coding.** State assumptions. Surface multiple interpretations instead of silently picking one; if it's unclear, ask — don't infer and commit. Name a simpler approach before building the complex one.
2. **Simplicity first.** Minimum code that solves the stated problem. No speculative features, single-use abstractions, unrequested config, or guards for impossible cases. If the diff is 200 lines and the problem needed 50, rewrite it.
3. **Surgical changes.** Touch only what the task requires. Don't reformat or refactor adjacent code; match existing style. Remove orphans your edit creates; flag *pre-existing* dead code, don't silently delete it.
4. **Goal-driven.** Turn fuzzy asks into verifiable outcomes first: "add validation" → tests for invalid inputs; "fix the bug" → a failing repro that goes green. State a brief step → verify plan for multi-step work.
5. **Errors are yours.** Build / typecheck / lint / test failures surfaced during your work are yours to fix or escalate. "Pre-existing" and "unrelated" are deferrals, not diagnoses: if a failure truly predates your diff, say so concretely and ask — don't wave it away.
6. **Commits are explicit-only.** Never `git commit` / `push` unless asked *this turn*; "implement / fix / finish X" means do the work and leave it in the tree for review. Approval for one commit doesn't carry to the next. Before staging, sweep each touched file (not just the diff) for comments that fail the §Documentation & comments bar. When authorised: Conventional Commits (`feat` / `fix` / `docs` / `refactor` / `chore` / `test`, optional scope); a subject naming the change, and a *why*-focused body only where the diff doesn't show the reason. Write the body as Markdown bullets (`- `), one fact per bullet — never prose paragraphs. Each bullet is one physical line (never hard-wrap — it breaks the Markdown render), ≤400 chars.
7. **No branching by default.** Work on the current branch, normally `main`. Never create or switch branches unless the user asks; this overrides any built-in "branch first" default.

## Documentation & comments

Decided things only. Explain **why, never what** — the reader can read the code. Never cite a tracking ID or origin tag (ticket / run / finding / PR, `#1234`, run-dates): they rot; describe the failure mode or constraint directly.

Keep CLAUDE.md slim (purpose + rules; update only when the project's purpose or feel changes). Reference docs hold decided things only — no speculation in prose; update the doc in the same change that alters what it describes. No work-tracking checklists in markdown.

**Layout.** `docs/info/` holds reference docs: the codebase, the architecture, and other decided things. `docs/plans/` holds implementation plans, written before the work starts. Delete a plan when its work is complete; a plan never carries a status.

**Comments** — default none; the bar to add one is high (deleting needs no reason, adding does). First fix the name or split the function — a comment is the last resort, not the first. A line is earned *only* by a *why* the code can't show: a load-bearing invariant, a rejected alternative, a security / concurrency rationale, a non-obvious encoding, a bug's failure mode. Everything else is noise, cut on sight — restating the next line, narrating a branch or how the code got here, re-describing a visible mechanism, hedging, scene-setting, field-restating JSDoc, section banners, per-function / per-block reflexes, commented-out code, names, dates, emojis. One line; a file-top docblock may carry a longer *why* (the module's role, load-bearing invariants), kept tight. Delete any duplicate the docblock or a neighbour already states; when unsure, delete. Bad: `// loop the array`. Good: none, or `// Retry: API flakes under load`.

**Prose docs** keep file:line refs and cross-doc pointers (relative links, anchored to stable headings). Drop tracking citations, run-dated / origin-tagged headings, "last updated", restated titles, and "revisit later". One idea per paragraph; a table for 3+ parallel facts; a heading with no body is a TODO. Filenames are `lower_snake_case` (subdir docs get descriptive names, not `README.md`); `UPPER_CASE` only for repo-root `CLAUDE.md` / `README.md`. Smell test per addition: finish "a future reader won't know that…" — can't? Delete it.
