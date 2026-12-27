# Changelog

## 0.4.4 (2026-12-27)

- **Add to a project.** Forgot a card or the iPhone? The Done screen has "Forgot a card? Add to this project": it
  opens with the same project name and dates, and the copy goes into that project (files already there are skipped).
  Under the project name, "Add to:" offers the last 3 projects in one click, and a note says when a copy adds to an
  existing project.
- Both Mac downloads are built on one Mac machine, so a busy GitHub Mac queue can't hold a release back.
- A release only becomes "latest" once its four downloads are attached, so the README download links always work.
- Release builds no longer wait on a macOS test machine (every change is already tested on macOS before merge).
  A busy macOS queue cancelled the v0.4.3 release build and left it without downloads.

## 0.4.3 (2026-12-14)

- Fixed: with groups on the timeline, the big Copy now at the top of More options copied everything into one
  project and ignored the group names. It now reads "Review N projects" and opens Review with your groups.
- Fixed: after a copy, ShootDrop emptied the whole iPhone staging card, even clips that weren't part of that copy
  (other days), so the iPhone card disappeared. Now only the clips that were copied leave; the rest stay. Nothing
  was ever deleted from the phone itself.
- Naming a timeline group (or starting or merging groups) now turns on "Copy each group into its own project"
  by itself. Before, the names were quietly ignored when that box was off.
- **iPhone works like an SD card.** Pick Today, Yesterday, the last few days or any dates, and the iPhone videos
  recorded on those days are brought in and shown on the iPhone card (before, only videos new since the last copy
  were). Reading the list of videos is quick; only the videos for the chosen days are fetched.
- The iPhone card now shows the whole time the iPhone is plugged in, like an SD card, even when nothing new is on it.
- An iPhone already plugged in when ShootDrop starts is read too (quietly, no pop-up).
- iPhone diary: `phone.log` in the staging folder says what was seen and read, to explain "not detected".

## 0.4.2 (2026-12-12)

- Going to Review (or Settings) and back keeps everything you typed and ticked: project and group names, cards,
  dates and the timeline. The screens start fresh again after a copy.
- The iPhone card no longer blinks off when the phone locks or drops off USB for a moment; it hides only if the
  phone stays unplugged for 15 seconds, and a brief drop doesn't start a new import.
- More options is now a proper button under Copy now (blue outline, so it never looks disabled), and Ready window
  in More options uses the same style.
- More options always opens at one tidy size (1112 × 826) instead of a remembered, oversized one.
- Saved setups can be deleted: click the × next to one in More options (Undo for a few seconds).
- New: app flow tests (`tests/ShootDrop.App.Tests`) click through the screens on every pull request, plus a
  release checklist in `docs/TESTING.md`.

## 0.4.1 (2026-12-12)

- The iPhone card shows only while the iPhone is plugged in, like a card. Videos already brought in are kept, so
  plugging it in again doesn't fetch them twice.
- The dates you pick in the Ready window carry over to More options and back.
- iPhone: a locked phone no longer counts as "no videos"; ShootDrop waits for you to unlock it. The first import
  brings in the past week (earlier days start unticked), not only the latest day. "Nothing new" now says why.
- The window glides between the small Ready window and the full window (about 0.2 s) instead of jumping.
- The app menu shows ShootDrop's own About window (version, links) instead of "About Avalonia".
- The date picker's calendar shrinks to fit narrow columns instead of being cut off.
- Fixed: the date picker no longer closes as soon as you click it. The calendar now opens right below the date.
- Several days at once: the timeline now works over a date range (e.g. 9 Dec and 11 Dec), each group labelled with its
  day, and each group still goes to its own project. The autopilot screen also lists the earlier days of the past week
  the first time it sees a card; those start unticked, so tick them to copy them too.
- Clip thumbnails in the timeline's file list (macOS, via Quick Look). Click one for a quick preview.
- "Open in Finder" on each card in Cards found.

## 0.4.0 (2026-12-11)

Everything since 0.2.0 (0.3.0 was never released separately).

- The date name follows the dates you copy: "Yesterday" on 8 Dec gives "7 Dec 2026", last 3 days gives "6–8 Dec 2026"
  (was always today's date). A name you type stays as it is.
- Fixed: the project name you type is kept when you go back and forth between screens (Ready window, Copy like last
  time, Choose what to copy, Review). After a successful copy the next one starts with the date name again.
- iPhone over USB (macOS): plug in and unlock your iPhone and its new videos come up on the autopilot screen like a
  card, grouped into shoots by recording time, copied into `Video/iPhone`. Read-only on the phone; each video's size is
  checked against the phone, then the copy into the project is verified by checksum. Also in the menu bar: "Copy from iPhone (USB)…".
- Autopilot (ADR-008): put the cards in and one screen opens with the new recording sessions in time order, each named
  by the date and time of its first clip (`2026-11-27 0915`), and the free space. Untick or rename, press **Start
  copying** (or Return) and the rest happens by itself. Next time only clips recorded since are offered. This is now
  what happens when a card goes in; choose "Show Ready to copy" in the menu bar to go back. Also `shootdrop auto`.
- "What did you shoot?": type "morning Sinhagad Fort, evening Cafe review" and the sessions are named from it. With an
  Anthropic API key, Claude suggests the names instead; every name must come from your note or an existing project, or
  it's refused. The reasons are in `last-naming.txt` next to the settings.
- `shootdrop mcp`: ShootDrop's tools for AI apps such as Claude Desktop (list cards, find new sessions, check space, copy).
- The autopilot screen asks you to name each project ("3 shoots found. Name each project"); a blank name uses the date. A macOS notification says when the copy is done.
- A backup drive with a stray WAV file is no longer taken for a DJI Mic card.

- Runs as a service: starts at login (on by default, asked during setup), waits in the menu bar and opens by itself
  when a card goes in. If it ever crashes, macOS starts it again.
- Problems are red: projects drive not connected, not enough space, unknown card, failed files. Copying can't start
  while the drive is missing or too full, from the Ready window, More options or Review.
- Steadier window: switching between the small Ready window and the full window keeps it in place and on screen, and
  the full window remembers the size you gave it.
- Timeline: tick boxes on each group and on each file ("Show files"). Untick a group or single clips to leave them on
  the card; the group shows "40 of 46 files" and the footer counts what's left out. Works with or without splitting.
- Resume: if a copy is cut short (card pulled out, power cut, app closed), ShootDrop shows "A copy didn't finish" with
  **Resume** the next time. Resume copies only what's left, to the same places, removes half-written files first, and
  the reports list every file of the whole copy. Files whose card isn't plugged in wait until it is.
- Timeline: a slider sets how long a pause starts a new group (15 min to 4 h, remembered). A pause of exactly that
  length now counts.
- Timeline: the chosen day's clips appear as coloured groups, split wherever recording paused for an hour or more.
  Tick "Copy each group into its own project", name each group, merge two groups, or start a new group at any clip.
  No times to type.
- Split a day into several projects by time. Type "yesterday till 1 pm into A, till 6 pm into B and after 6 pm into C"
  in the smart box, or press "Split by breaks in recording". Review shows each project (renamable), the clips outside
  every time, and each card's first and last clip time so a wrong camera clock is easy to spot. One report per project.
- Windows code signing set up through SignPath Foundation (free for open source). Signing switches on once the project is approved; see CODE_SIGNING_POLICY.md.
- Homebrew cask: `brew tap nadeem74/shootdrop https://github.com/nadeem74/ShootDrop`, `brew trust nadeem74/shootdrop`, `brew install --cask shootdrop`. Tested on a Mac mini (Apple Silicon, Homebrew 7).
- Buy Me a Coffee link (README and GitHub's Sponsor button).
- README: correct Mac first-launch steps. Since macOS 15, right-click → Open no longer works; use Privacy & Security → Open Anyway.

## 0.2.0 (2026-11-23)

- Runs from the menu bar: cards plugged in, Copy now with your last setup, setups, Settings, Quit
- Closing the window keeps ShootDrop in the menu bar; no Dock icon while it waits
- Start at login (macOS)
- Global shortcut, ⌃⌥⌘C by default, change it in Settings (macOS)
- When cards are plugged in: show Ready to copy, copy automatically, or do nothing
- Drag and drop in the folder editor: move folders, drop a camera on a folder to route it
- Cameras: add, edit and delete cameras inside the app; fill in from a plugged-in card
- File types: remove any extension (with Undo), add your own
- Toast messages with Undo
- New date picker (calendar) in both windows
- One-colour menu bar icon that follows light and dark mode
- Near-zero idle cost: waits for macOS to report new drives instead of checking every 2 seconds

## 0.1.0 (2026-11-23)

First public version. macOS first; Linux and Windows builds are available for testing.

- Card detection with JSON camera profiles: DJI Osmo Pocket, Panasonic Lumix, DJI Mic
- Copy with xxHash64 verification, `.part` files, never overwrite, `copy-report.txt`
- Folder templates and presets, routing per camera and per file type (audio goes to `Audio/` by default)
- Date filters (today, yesterday, last N days, ranges) and file-type filters
- Saved setups, Copy like last time, Ready to copy window, menu bar icon
- Smart box with English and Hinglish rules
- `shootdrop` CLI
- CI on macOS, Linux and Windows; release builds for macOS (arm64, x64), Windows (x64) and Linux (x64)
