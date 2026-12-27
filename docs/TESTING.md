# Testing ShootDrop before a release

Two layers. Both must pass before a version is tagged.

## 1. Automated (runs on every pull request)

`dotnet test ShootDrop.slnx` runs two projects in GitHub's checks (macOS, Linux, Windows):

- `tests/ShootDrop.Core.Tests`: copy engine, checksums, dates, routing, autopilot. Fake cards in temp folders.
- `tests/ShootDrop.App.Tests`: the screens, clicked through like a person would, on Avalonia's headless
  platform (no window). Fake POCKET card, "today" fixed at 9 Dec 2026. Covers:
  - a name typed on the first screen shows in More options, and is still there coming back
  - a name typed in More options survives Review → Back
  - ticked cards and file types survive Review → Back
  - dates carry over between the first screen and More options, both ways
  - the date name follows the dates until you type your own name
  - timeline group names and unticked groups survive Review → Back
  - after a copy, the next copy starts fresh (name and dates reset)
  - a copy never changes anything on the card
  - Review shows the name you typed
  - the top Copy now follows the timeline groups and their names
  - a forgotten card can be added to the project just copied (same name and dates); recent projects fill the name
  - a saved setup can be deleted (and undone), and the first screen's list follows

Rule: every bug found by hand gets a test here first, then the fix. If the test can't be written, say why in the PR.

## 2. By hand, with fake cards (before each release, ~10 minutes)

Use test mode so no real card is touched: `SHOOTDROP_TEST_DIR=~/ShootDrop-test dotnet run --project src/ShootDrop.App`
(every folder inside `~/ShootDrop-test/cards` acts as a plugged-in card).

| # | Do this | Expect |
|---|---------|--------|
| 1 | Open the app | Ready window, card listed, "Copy now" enabled |
| 2 | Pick Yesterday | Name changes to yesterday's date |
| 3 | Type a name, open More options | Same name and dates there |
| 4 | Turn on timeline, rename a group, untick one, Review, Back | Everything as you left it |
| 5 | Pick dates on the calendar, two days apart | Calendar stays open until you pick; both days listed |
| 6 | Click a clip thumbnail (macOS) | Quick Look preview opens |
| 6b | Turn on the timeline, name 2 groups, press the top Copy now | Review shows 2 projects with your names |
| 7 | Copy | Progress, then Done; files in the project folder; card unchanged |
| 8 | New copy | Fresh name and dates |
| 9 | Resize the window, switch screens | Smooth, nothing cut off |
| 10 | ShootDrop menu → About ShootDrop | ShootDrop's own About window with the version |
| 11 | (macOS) Plug in, then unplug an iPhone | iPhone card appears, then disappears |

Write the result (pass / what broke) in the PR or release notes.
