# Plan

**Barkeep**: a Dalamud plugin that saves, loads and shares hotbar layouts,
the way Glamaholic does for glamours from Eorzea Collection.

## What it does

1. **Import from xivbars.** Paste a xivbars link, see a preview, then press Apply.
2. **Export to xivbars.** Turn your current bars into a xivbars link and open it in your browser.
3. **Own format import/export.** Copy your bars as a text code, and paste one back in.
   It can hold things xivbars can't, like items, emotes, gearsets and your own macros.
4. **Copy as macros.** Turn your current bars into `/hotbar action ...` macro text
   on your clipboard, for friends who don't use plugins. The plugin only copies the text and never runs it.
5. **Backups and undo.** Every Apply saves your old bars first, and one button puts them back.
6. **Layout library.** Save your current bars under a name, like Glamaholic's plates.
   Each one is a plain file in a folder you choose, so it's easy to back up or send to a friend.

## Layout library

- **One file per layout** in a folder you pick in Settings, like `My Documents\Barkeep`.
  The default is a `Layouts` folder in the plugin's config folder. There's an "Open folder"
  button that opens it in Explorer.
- Files are `Black Mage raid.barkeep.json`: readable JSON in the same shape as the share code,
  plus a name, a note and the date saved. The file name comes from the layout name, with
  characters Windows doesn't allow swapped out.
- **Subfolders show as groups** in the list (like `Raid/`, `Crafting/`), so you can sort however you like.
- The library window: a list with a job filter and search, then Save current bars, Load (same
  preview → Apply flow as imports), Rename, Duplicate, Delete (asks first, then moves the file to
  the Recycle Bin, not a hard delete), Copy share code, and Export to xivbars.
- **Anything can be saved into the library:** your current bars, a xivbars import, or a pasted share code.
- Drop a `.barkeep.json` file into the folder (from a friend, from Discord) and it shows up.
  The plugin watches the folder for changes, plus a Refresh button just in case.
- Files that won't read (broken JSON, newer version) are listed greyed out with the reason;
  they're never deleted or overwritten.
- **Backups** go in a `Backups` subfolder of the same folder, so backing up that one folder
  covers everything. Keep the last 10 (setting).
- Changing the folder in Settings asks whether to move existing files there or just start fresh.

## How an import works

1. Paste the link. Saved layouts (`/job/BLM/80508`) are fetched with one request.
   `/new?s=...` links are read straight from the link with no request.
2. The visual preview draws each bar the way it looks in game, with the game's own icons
   (a row of 12, or the cross hotbar diamonds), compared with what's on your bars now:
   green = will change, red = will be emptied, yellow = can't be placed so stays as it is.
   Hover a slot for its name and what's there now. Unticked bars are drawn faded.
   Names come from the game's data in your game language. Codes it can't place (xivbars
   macro icons, FC actions) are listed as skipped, and Apply leaves those slots alone.
3. If you're not on that job, it says "Switch to Black Mage to apply" and waits.
   **It never switches job for you.** When you change job (`IClientState.ClassJobChanged`),
   the Apply button wakes up.
4. You pick which bars to write (all ticked by default) and press Apply.
5. It backs up those bars, then writes each slot.

## Writing slots safely

ClientStructs `RaptureHotbarModule` (checked by reflection against the current dev build):

- `SetAndSaveSlot(hotbarId, slotId, HotbarSlotType commandType, uint commandId, bool ignoreSharedHotbars = false, bool allowSaveToPvP = true)`
  sets the live slot **and** saves it, the same as dragging an action on yourself. This is the main write call.
- Hotbar IDs: 0 to 9 are normal hotbars 1 to 10, and 10 to 17 are cross hotbar sets 1 to 8.
  Slots go 0 to 11 on normal bars and 0 to 15 on cross bars.
  The docs warn the game **doesn't check these numbers**, so the plugin must check bounds itself.
- Reading current bars for backup/export: `Hotbars[id].Slots[n]` gives `CommandType` and `CommandId` for each slot.
  `SavedHotbars` holds what's saved per job. Use the live bars for the current job.
- `IsHotbarShared(hotbarId)`: shared bars are the same on every job. If a target bar is
  shared, warn "this will change it on every job" and leave it unticked by default.
- Empty slots: write `HotbarSlotType.Empty`, id 0. Only do this if the user ticks "clear slots
  the layout leaves empty"; otherwise leave existing slots alone.
- Also there: `WriteSavedSlot(classJobId, ...)` could write another job's bars without switching.
  **Not for v1.** Writing to the job you're on keeps it simple and easy to explain.
- Do all writes on the framework thread (`IFramework.RunOnFrameworkThread`), never from the UI draw loop mid-frame.

Mapping xivbars codes to slot types:

| xivbars | HotbarSlotType |
|---|---|
| number, `r` | `Action` (1) |
| `g` | `GeneralAction` (10) |
| `c` | `MainCommand` (12) |
| `b` | `BuddyAction` (11) |
| `e` | `PetAction` (16) |
| `m`, `o`, anything unknown | skipped, shown in the preview |

Before writing, check each ID exists in the game sheet (Lumina) and, for `Action`, that it's
a player action for this job or a role action. Anything that fails is skipped and shown.

## Cross hotbar

- Same flow, with `layout = 0` going to cross hotbar sets 1 to 8 (hotbar IDs 10 to 17).
- **Check in game first:** that xivbars' slot order (LDD, LDL, LDU, LDR, LAD...) matches the game's slot numbers 0 to 15.
  If not, add a small lookup table.
- Leave the extended/WXHB settings (`exhb`, `wxhb`) alone in v1; they're the player's own settings.

## Macros

- xivbars `m` codes are just "a macro goes here" with an icon. The plugin can't know which macro,
  so v1 skips them and says so in the preview. Later idea: let the user pick one of their macros for each.
- Own format: store macro slots as macro set + number (individual/shared). On import, warn if that macro slot is empty.
- "Copy as macros": build `/hotbar action "Name" bar slot` lines (or `/hotbar general`, `/hotbar pet`...),
  15 per macro, with names from Lumina in the client's language. The text goes to the clipboard only.

## Own format

- Text that starts with a short tag and a version, then base64 of zipped JSON:
  `XXX1:H4sIA...`. The version is there so old codes still load later.
- JSON: `{ "v":1, "job":"BLM", "kind":"hotbar"|"cross", "bars":[ { "bar":1, "slots":[ {"t":1,"id":141}, ... ] } ] }`
- Covers every `HotbarSlotType` the game uses. On import, item/emote/gearset slots you
  don't have just get skipped and listed.

## Backup and undo

- Before every Apply, save `{job, bar, slot, type, id}` for each bar it will touch to
  the library's `Backups` folder, stamped with the time.
- Keep the last 10 backups. "Undo last import" plus a small backups list to restore from.
- Backups use the own format, so a backup is also a share code.

## Export to xivbars

- Read the current job's live bars and build `https://www.xivbars.com/job/{JOB}/new?l={0|1}&s=...`.
- Write the right prefix for each type (`r` for role actions, `g`, `c`, `b`, `e`).
  Anything xivbars can't show (items, emotes, macros, gearsets) becomes `0`, and the plugin says so.
- Open it with `Util.OpenLink`, or copy it to the clipboard.

## Dalamud rules this has to meet

From dalamud.dev/plugin-publishing (restrictions, submission, approval, AI policy) and the D17 README:

- **No automation.** The plugin doesn't switch jobs, run macros or press anything for you.
  Writing your own hotbar is the same as dragging actions onto it by hand, and it only
  happens when you press Apply.
- **No PvP.** Refuse PvP layouts (`isPvp: true`) and never write PvP bars. The rules say
  "anything in PvP" is a non-starter, so we stay well clear.
- **No game server traffic.** Hotbars are saved in the local HOTBAR.DAT. The only network call
  is to xivbars, and only when you press Import. Send nothing but the layout number.
- **Open source**, built by their CI from a public commit. New plugins go to `testing/live` first.
- **Technical criteria:** `images/icon.png` (64 to 512 px, square, **hand-made, not AI**), Windowing API for all windows,
  a fixed version number (not a timestamp or build counter).
- **AI disclosure (important):** the D17 AI policy says that if AI helped beyond basic
  autocomplete, `manifest.toml` must include a `[plugin.ai_disclosure]` block, and that
  text must be written by you. Hiding AI use in a clearly AI-written submission gets you **banned**.
  It just says "AI", so no product needs to be named. You also need to be able to explain
  every part of the code ("the AI did it" isn't an answer), and test it yourself.

## Licence

- **AGPL-3.0-or-later.** It's the same as Bartender, Better in Blue and most of the Dalamud scene,
  and lets us borrow small bits from them with credit.
- We don't copy xivbars code. We only read its link format to work with it. README credits xivbars and links to it.
- No game files in the repo. Icons and names come from the game at runtime.

## Repo layout

Same as GilFlip/CollectorScan: SamplePlugin template, `Dalamud.NET.Sdk/15.0.0`, .NET 10, API 15.

```
Barkeep/
  Barkeep.csproj, Barkeep.json, Plugin.cs, Configuration.cs
  Windows/MainWindow.cs        Load & apply tab: paste box, visual preview, Apply
  Windows/MainWindow.Library.cs  Library tab
  Windows/BarView.cs           draws bars with icons, marks what will change
  Windows/SettingsWindow.cs    library folder, backup count, defaults
  Windows/BackupsWindow.cs
  Library/LayoutLibrary.cs     read/write/watch the folder
  Layouts/Layout.cs            job, kind, bars, slots
  Layouts/XivBarsCodec.cs      read/write xivbars links and codes
  Layouts/ShareCodec.cs        own format
  Layouts/MacroText.cs         copy-as-macros
  Game/HotbarReader.cs         read live bars
  Game/HotbarWriter.cs         backup + SetAndSaveSlot
docs/plan.md, docs/log.md, docs/xivbars-format.md
README.md, LICENSE, images/icon.png
```

## Build order

1. Template + repo set-up (after you OK it), LICENSE, README stub.
2. `XivBarsCodec` + `ShareCodec` with small tests (no game needed).
3. Reader + own-format export, tried in game.
4. Writer + backup + undo on normal hotbars, tried on a throwaway job's bars.
5. Layout library: save/load/rename/delete, folder setting, folder watching.
6. Cross hotbar + slot order check in game.
7. xivbars import (fetch + preview), xivbars export, copy-as-macros.
8. Polish, icon (hand-made), README screenshots, AI disclosure, test-track submission.

## Open questions

- What AI disclosure level and wording you're happy with.
- Whether "clear slots the layout leaves empty" should be on or off by default.
