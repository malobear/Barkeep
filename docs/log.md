# Step log

## 2026-12-12: Does this already exist?

- Went through the main and testing Dalamud repos (509 plugins) and a couple of big third-party repos, plus GitHub and Reddit.
- Nothing imports from xivbars. The closest is Bartender (AGPL-3.0): hotbar profiles,
  plus an "Export to XivBars" button that's now switched off. Hotbar Backup does its own
  JSON import/export, but its source isn't public.
- Decision: build a new plugin, licensed AGPL-3.0. Added: own import/export format,
  export to xivbars, copy-as-macros.

## 2026-12-12: How xivbars stores layouts

- Read the site's source (GPL-3.0). A layout is a comma list of slot codes with letter
  prefixes for non-action types. Wrote it up with a real Black Mage layout decoded in
  `xivbars-format.md`.
- Found the site's read call that returns a saved layout as JSON, no login needed.

## 2026-12-12: Plan

- Checked `RaptureHotbarModule` by reflection: `SetAndSaveSlot`, `IsHotbarShared`,
  `Hotbars`/`SavedHotbars`, the `HotbarSlotType` list.
- Read Dalamud's publishing docs. Key bits: no automation, no PvP, hand-made icon,
  and the AI disclosure block in `manifest.toml`.
- Wrote `plan.md`.

## 2026-12-12: Licence

- Looked at MIT vs AGPL. Picked **AGPL-3.0-or-later** because it's the least hassle:
  it matches Dalamud and the SamplePlugin template, and we can reuse bits from
  Bartender and Better in Blue (both AGPL) with credit.

## 2026-12-12: Name and layout library

- Named it **Barkeep**. It's not used by any official Dalamud plugin or on GitHub.
- Added a layout library like Glamaholic's: save bars under a name, one `.barkeep.json`
  file each, in a folder you choose. Subfolders become groups, and backups live in a
  `Backups` subfolder, so backing up one folder covers everything.

## 2026-12-12: Repo set up

- Made `Code Projects\Barkeep` from the SamplePlugin template: kept the licence (AGPL-3.0),
  `.editorconfig`, `.gitignore` and the build-check workflow. Rewrote the code as a bare
  Barkeep skeleton: `/barkeep`, a main window, and settings with the library folder.
  Dropped the sample goat picture and sample windows.
- Wrote the README. Builds clean (0 warnings).
- Made a private GitHub repo, `malobear/Barkeep`. Nothing pushed yet.

## 2026-12-12: Reading and writing layouts (build step 2)

- `Barkeep/Layouts/` is plain C# with no game code, so it can be tested without the game:
  - `Layout.cs`: the model (job, normal or cross hotbars, bars, slots). Slot type numbers
    match the game's, and every layout gets bounds-checked, because the game doesn't check them itself.
  - `XivBarsCodec.cs`: reads xivbars links (saved and `/new?s=`), decodes slot codes,
    builds export links, and reads the site's layout reply. Refuses PvP layouts.
    All-empty bars are left out, so applying won't wipe them.
  - `LayoutFormat.cs`: Barkeep's own format. Library files are readable JSON; share codes are
    the same JSON zipped, starting `BARKEEP1:`. It has size limits so a bad code can't blow up.
- `Barkeep.Tests`: 48 tests, all passing, including the real Black Mage layout from
  `xivbars-format.md` decoded slot by slot and exported back.

## 2026-12-12: Reading your bars (build step 3)

- `Game/HotbarReader.cs` reads the bars you can see right now, for normal or cross hotbars.
  Read-only, nothing gets changed. It refuses while PvP hotbars are showing.
- `Game/GameData.cs`: slot names from the game's sheets in your game language; job
  abbreviations always in English so they match xivbars.
- Main window: per bar kind, **Show**, **Copy share code** and **Open in xivbars**
  (pulled forward from step 7, because seeing your own bars on xivbars is an easy check that
  the reader works). Plus a paste box that reads a share code or a xivbars `/new` link
  and shows what's in it. Nothing applies to your bars yet.
- Builds clean; the 48 tests still pass. **Not tried in game yet.**

## 2026-12-12: Applying layouts, backups and undo (build step 4)

- `Game/HotbarWriter.cs` is the only part of Barkeep that changes the game. For each slot it
  calls `SetAndSaveSlot`, the same thing as dragging an action onto the bar, on the game's
  own thread. Before writing it checks again: logged in, right job, PvP bars not showing.
- **Safety:** only slot types Barkeep knows, and only IDs that exist in the game's data,
  get written (macros and gear sets have a sane range check). Anything else is skipped and listed.
- **Backup first:** the bars about to change (empty ones too) are saved to
  `<library>\Backups\<date> <job> <kind>.barkeep.json`. If the backup can't be saved,
  nothing is changed. The oldest backups past the setting (10) are removed.
- **Undo last apply** puts those bars back exactly, including slot types Barkeep wouldn't
  place from a code, since they came straight off your bars.
- Apply panel: tick which bars to apply (shared bars start unticked), optionally empty slots
  that are empty in the layout. If you're on the wrong job it says "Switch to X", and Apply
  appears as soon as you do. It never switches for you.
- Works for share codes and xivbars `/new` links. Cross hotbar slot order from xivbars is
  still to check in game (step 6).
- Checked Bartender for comparison: it also writes raw slot types and IDs back through the
  game's own functions.
- Builds clean; 48 tests pass. **Not tried in game yet.**

## 2026-12-12: Layout library and visual preview (build step 5)

- **Library** (`Library/LayoutLibrary.cs`): one `.barkeep.json` per layout in the library
  folder, subfolders as groups, `Backups` shown as its own group (folded by default), so older
  backups can be loaded too. Save, Load, Rename, Copy (duplicate), share Code, xivbars, Delete.
  - Never overwrites without asking ("Replace it" / "Pick another name"). Rename writes the
    new file before removing the old one.
  - Delete asks first, then sends the file to the Windows Recycle Bin.
  - Files that won't read are listed greyed out with the reason, and never touched.
  - Names are made safe for Windows (no `\ / : * ? " < > |`, no `CON`/`NUL`...), so a name
    can't point outside the library folder.
  - The folder is watched, so files dropped in from outside show up on their own.
- **Settings:** pick the library folder. If you have layouts, it asks whether to move them
  over or just switch. Moving never overwrites a file already in the new folder.
- **Visual preview**, added after a mid-step suggestion: `Windows/BarView.cs` draws bars the
  way they look in game, with the game's icons. The cross hotbar uses two diamonds per side.
  Compared with your bars now: green = will change, red = will be emptied, yellow = can't be
  placed so stays as is. Hover a slot for what's there now. Unticked bars are faded.
  "Show what's there now" adds a "Now" row above each bar.
  - Fixed while doing this: xivbars slots Barkeep can't fill (macro placeholders) now get
    left alone by Apply, even with "also empty slots" ticked, matching what the preview shows.
- Main window is now two tabs: **Library**, and **Load & apply** (paste, preview, Apply, Undo).
- The diamond positions follow xivbars' order (down, left, up, right) and still need checking
  in game (step 6). It's one small table in `BarView.cs` if it's wrong.
- Builds clean; 65 tests pass (17 new for the library). **Not tried in game yet.**

## 2026-12-12: Saved xivbars links and macros (build step 7)

- **Saved xivbars links** (`/job/BLM/80508`) now load: `Online/XivBarsClient.cs` asks the
  site for that one layout when you press Read it. It sends only the layout number, with
  a 15-second timeout and a size cap on the reply. Errors come back as plain messages.
- **Make macros** (`Layouts/MacroText.cs`): turns the loaded layout into `/hotbar` or
  `/crosshotbar` lines, 15 per macro, each with a Copy button. There's an option to empty each bar first.
  Barkeep never runs them. You can do it from the Load & apply tab, or with **Macros** next to your bars.
  - Checked the command syntax on the official Lodestone pages. Cross hotbars use `set`
    (not `action`) and slot names like `LDL`. xivbars' own macro export uses `action` there.
  - Macros, gear sets and menu commands have no text command, so they're listed as left out.
- **Cross hotbar slot order:** the Lodestone numbering (LDL = LD1, LDU = LD2, LDR = LD3,
  LDD = LD4) means the game goes Left, Up, Right, Down in each group, while xivbars goes
  Down, Left, Up, Right. Added `Layouts/CrossSlots.cs` as the one table for this. It's used
  by xivbars import and export, the preview diamonds, and macro slot names. Still to confirm in game.
- Builds clean; 74 tests pass (macros and slot order added). **Not tried in game yet.**

## 2026-12-12: Submission prep (build step 8, part 1)

- Checked against Dalamud's published criteria. The generated plugin JSON is valid, the version
  is fixed, all windows use the Windowing API, and the main and settings buttons work. No automation,
  no PvP, and the only network call is to xivbars when you ask.
- Everything a reviewer looks at closely is in one obvious place: one game write
  (`SetAndSaveSlot` in `HotbarWriter`), one network class (`XivBarsClient`), and file deletes
  only for old backups, renames, and the Recycle Bin.
- Refreshed the plugin description to mention the preview, undo and macros.
- `docs/submission.md`: what's done, what's left (in-game test, hand-made icon,
  screenshots, AI disclosure in your own words, version bump, making the repo public),
  the in-game test list, and how the D17 pull request works.
- `docs/submission/manifest.toml`: draft D17 manifest. The commit and the AI disclosure are
  left as FILL IN on purpose.

## 2026-12-12: Guidelines review and fixes

- Went through Dalamud's rules looking for anything that could get Barkeep rejected.
  Write-up in `docs/guidelines-review.md`. Short version: the idea is fine (Bartender, Better
  in Blue and Hotbar Backup already write hotbars on the main repo). It found 8 code risks
  and 5 submission issues.
- Fixed the four that mattered most:
  - **R1, it could place things you don't have.** New `Game/Ownership.cs` checks your job,
    level and unlocks for actions, unlocks for mounts, minions, emotes, general and chocobo
    actions, and your inventory and armoury for items. Anything you don't have is skipped and shows
    yellow, and hovering it says what and why. This uses Dalamud's unlock checks, so
    **still to confirm in game** that it never skips something you really have.
  - **R2, Undo could hit the wrong character.** The undo now remembers whose bars it is
    and goes away when you log out or switch character.
  - **R3, applying in combat.** Apply and Undo now wait until the fight's over.
  - **R4, PvP.** Also checks "am I in a PvP area", not just "are PvP bars showing".
- Builds clean and the 74 tests still pass. Nothing tried in game yet.
- **Changed my mind on one R1 check** (Malobear's call): your own job's actions now go on even
  before you reach their level or learn them, so you can set up the layout you're levelling
  towards. The game does the same thing itself when you sync down (they sit there greyed out).
  The preview still says "Needs level 90" or "not learned yet" on hover. Other jobs' actions,
  PvP actions, and mounts, minions and emotes you don't own are still skipped.
- **Items too** (Malobear's call): items now go on even if you have none, so a raid layout can
  hold the right food and potions before you've bought them. The game does this itself when
  you run out (the slot stays, at 0). The hover note says you have none right now.

## 2026-12-12: Making the code easier to follow

- New `docs/how-it-works.md`: a plain-language tour. What each folder does, what happens
  step by step when you apply a layout, the three places reviewers look hardest (the one
  write to your bars, the one online call, the file deletes), why each safety check is there,
  a short glossary, and likely reviewer questions with answers.
- Every source file now starts with a two or three line note: what it's for and what it
  works with. The two most important ones (`HotbarWriter.cs`, `XivBarsClient.cs`) say so in capitals.
- No code changes. Builds clean; 74 tests pass.

## 2026-12-12: Making the repo easier to find

- README opening rewritten so it says what Barkeep is in the words people search for:
  FFXIV, Dalamud plugin, hotbar, cross hotbar, xivbars. It also has badges for the build check
  and the licence, an **Installing** section (testing builds), and short how-tos for
  importing an xivbars layout and sharing your bars.
- The build check now also runs on every push to main, so the badge shows a real result.
- Drafted a repo description and topics (from what the most-starred Dalamud plugin repos use).
  These are GitHub settings, so they wait for Malobear's OK.

## 2026-12-12: Cross hotbars as a first-class part of Barkeep

Malobear plays on controller, and noticed xivbars layouts came in with nothing about the
controller. Turns out xivbars saves three controller settings with every cross hotbar layout:
the main set (`xhb`), the W cross hotbar set (`wxhb`) and the expanded hold set (`exhb`).

- **Layouts keep controller sets** now (`ControllerSets` in `Layout.cs`). They come in from
  saved xivbars layouts and links, are kept in Barkeep files and share codes (an optional new
  field, so older files still load), and go back out in xivbars links.
- **Cross hotbars are drawn like the game's**: an L2 half and an R2 half, each with a D-pad
  diamond and a face button diamond. Empty slots show the faint button symbol (arrows, then
  shapes for PlayStation or letters for Xbox), as the game does.
- **Slots are named the way you press them**: hovering says "Hold L2, press Triangle (LAU)".
- **Each set's title says what it's for**: Main, W cross hotbar, Expanded hold.
- **Your game's own settings** are read (read-only, `Game/ControllerSettings.cs`) and shown
  under the layout's, so you can match them in Character Configuration. How the game numbers the
  W cross and expanded hold choices is a guess, shown with the raw numbers until checked in game.
- **Settings**: PlayStation or Xbox button names, and "Show cross hotbars first".
- Macros can't set controller options, so the macro panel says what to set by hand.
- Barkeep still never changes game settings, only hotbar slots.
- Builds clean; 92 tests pass (18 new for controller support). Not tried in game yet.
- **What each button brings up**: next to "Your game right now", a button opens a small table of
  your game's presses in your button style: hold L2 or R2, double tap L2, double tap R2,
  L2 then R2, R2 then L2, and which set and half each brings up. Read straight from your
  Character Configuration. Which way round "left" and "right" go, and how the set numbers
  are stored, are still to confirm in game.
- **Your own controller settings now travel with your bars.** Reading your cross hotbars (Show,
  share code, Open in xivbars, Macros, saving, backups) attaches your game's main, W cross
  hotbar and expanded hold sets. So **Open in xivbars** now opens with them set (checked in the
  site's source that it reads `xhb`, `wxhb` and `exhb` from the link). xivbars has one set per
  feature and the game has one per side, so the L2 side's set is used. This depends on the
  same still-to-confirm guess about how the game stores those numbers.
- **Bug fix:** the W cross hotbar and expanded hold on/off settings are stored as numbers, but
  Barkeep read them as true/false. That read most likely failed, which made the whole controller
  settings read come back empty, so nothing went out to xivbars. Now read as numbers.
- **Weapon drawn and sheathed sets** (Malobear's point: in combat you see a different set). The
  game has options for switching sets by itself: `SetChangeCustomIsAuto`, `SetChangeCustom`,
  `SetChangeCustomSet1` to `8`, `SetChangeCustomIsSword`, `SetChangeCustomIsSwordSet1` to `8`.
  In the game's default config these are on/off flags per set (defaults 1,1,0,0,0,0,0,1 and
  1,1,0,0,0,0,0,0), so they look like "which sets to use" lists rather than one set number.
  Nobody seems to have mapped them yet, so for now they're shown raw under
  **What each button brings up**, to compare against the Character Configuration screen.
- **Mapped the game's controller settings**, using Malobear's Character Configuration
  screenshots next to Barkeep's raw readings. Everything is written up in plain words in
  `docs/controller-settings.md`. The short version:
  - A "Cross Hotbar N - Left/Right" choice is stored as (N - 1) x 2, plus 1 for right.
  - Expanded hold's option names are swapped: "Right" is LT then RT, "Left" is RT then LT.
    Barkeep had them the wrong way round; fixed.
  - Set Selection: `IsAuto` = auto switching, `Custom` + `Set1..8` = weapon sheathed sets,
    `IsSword` + `IsSwordSet1..8` = weapon drawn sets ("sword" = weapon drawn).
- **In combat and out of combat sets** are now part of Barkeep's controller sets: shown as
  roles on each set ("In combat", "Out of combat"), in the button table ("Weapon drawn: sets
  1, 2, 3"), and kept in files and share codes as readable lists (`"inCombat": [1, 2, 3]`).
- **The main set is now your first in-combat set**, not whichever set happened to be showing
  when you pressed Show. That's what goes to xivbars as its main set.
- The raw grid is gone now that the values are understood.
- Builds clean; 96 tests pass. Checked in game: the readings match the screens. Not yet
  re-checked after these fixes.

## 2026-12-12: Installing from GitHub (custom plugin repository)

- People can now install Barkeep before it's on the official list, by adding
  `https://raw.githubusercontent.com/malobear/Barkeep/main/repo.json` under Experimental →
  Custom Plugin Repositories. Steps are in the README.
- New **Release** workflow: push a tag like `v0.1.0.0` and it builds Barkeep, checks the tag
  matches the version, makes a GitHub release with the zip, and commits an updated `repo.json`
  to main. `docs/releasing.md` has the steps.
- `repo.json` is written by `.github/scripts/make_repo_json.py` from the plugin's own manifest.
  Tested here: right tag, wrong tag (refused), short tag (v0.0.1 works).
- Needs the repository to be public before anyone else can install it.

## 2026-12-12: First release, v0.1.0.0

- Version bumped to 0.1.0.0 and tagged `v0.1.0.0`: the first run of the Release workflow and
  the first version installable from the custom repository (once the repo is public).
- Not fully tested in game yet: the controller settings readings were checked against the game
  screens, the rest of the test list in `docs/submission.md` is still to do.
- The first Release run failed before making anything: it built only the plugin project, which
  puts the files in `bin/Release` instead of `bin/x64/Release`. Now it builds the whole
  solution, like the Build check does (checked here that the files land where the workflow
  looks). The `v0.1.0.0` tag gets moved to the fixed commit and pushed again.

## 2026-12-13: Who made a layout, and what it's for

- Layouts now have an **author** ("made by") and a **source** link, as well as the name and
  note they already had. Both are optional, so older files and codes still load.
- New setting: **Name to put on layouts you share**. Empty by default, and Barkeep never fills
  it from your character, so nothing personal gets shared unless you type it.
- Saving a layout now has **Made by** and **Note** boxes.
- Saved xivbars layouts now bring their **description** (as the note), the **xivbars user who
  made it** (as the author) and **their link** (with an Open on xivbars button in the preview).
  Shared `.../new?...` links can't: the site doesn't put a name in them.
- The Library shows "by ..." next to names, the hover shows the note and the source, and search
  looks at authors too.
- Sources are only kept if they're web links, and the button only shows for xivbars.com links,
  so a share code can't sneak in some other kind of link.
- 13 new tests (109 in all), all passing.

## 2026-12-13: Release v0.1.1.0

- Adds made-by names, notes when saving, source links, and descriptions and authors from saved
  xivbars layouts. Not yet checked in game.

## 2026-12-13: Download count

- `repo.json` now gets a `DownloadCount`, so the custom repository shows how many times Barkeep
  was downloaded. It's GitHub's own count of `latest.zip` downloads across all releases, added
  up by `.github/scripts/set_download_count.py`. Nothing in the plugin reports anything.
- The Release workflow fills it in, and a new daily **Download count** workflow keeps it up to
  date, only committing when the number changes.
- Both workflows take turns on `repo.json`, so they can't both change it at once.
- Tested the script against the real numbers: 5 downloads so far, all from testing.
