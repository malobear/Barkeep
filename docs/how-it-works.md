# How Barkeep works

A plain-language tour of the code, for anyone who wants to understand it without reading
every line (including me, when a reviewer asks a question). Every file also starts with a
short "what this file is" note.

## The folders

| Folder | What's in it | Touches the game? |
|---|---|---|
| `Layouts/` | What a layout **is**, and turning it into and out of text: Barkeep's own files and share codes, xivbars links, macro text. Plain C#, no game code, so it has tests. | No |
| `Library/` | The layout files on your disk: saving, renaming, deleting (to the Recycle Bin), backups, noticing new files. | No |
| `Game/` | Talking to the game: reading your bars, writing your bars, looking up names and icons, checking you have things, reading your controller settings (read-only). | **Yes** |
| `Online/` | Fetching a saved layout from xivbars. | Internet only |
| `Windows/` | What you see: the main window, the preview drawing, settings. | Only through `Game/` |

`Plugin.cs` is the starting point. Dalamud creates it when the plugin loads. It sets up the
windows and the `/barkeep` command, and holds the shared pieces (library, backups, xivbars client).

## What happens when you apply a layout

1. **You paste something and press Read it** (`Windows/MainWindow.cs`, `ReadPasted`).
   Barkeep works out what it is:
   - A Barkeep share code (`BARKEEP1:...`): unzipped and read by `Layouts/LayoutFormat.cs`.
   - A xivbars "new" link (layout in the link itself): read by `Layouts/XivBarsCodec.cs`.
   - A saved xivbars link (`/job/BLM/80508`): `Online/XivBarsClient.cs` asks xivbars for
     layout 80508, then `XivBarsCodec` reads the answer.

   Either way you get a `Layout` (`Layouts/Layout.cs`): a job, normal or cross hotbars, and
   a list of bars, each a list of slots. A slot is just "what kind of thing" plus "which one",
   the same two numbers the game uses (for example "action 141" is Fire).

2. **The preview** (`Windows/BarView.cs`). Barkeep reads your bars as they are now
   (`Game/HotbarReader.cs`, read-only) and draws the layout with game icons. Each slot is
   marked: green = will change, red = will be emptied, yellow = skipped. Hovering says why.

3. **You press Apply** (`MainWindow.StartApply`). The actual work is handed to the game's
   own thread, because the game doesn't like being changed from anywhere else. The window shows
   "applying" until it's done.

4. **The write** (`Game/HotbarWriter.cs`, `Apply`):
   1. Checks again that it's allowed (see "Safety checks" below). If not, stops with a message.
   2. **Backs up** the bars it's about to change (`Library/Backups.cs`). If the backup can't be
      saved, it stops and nothing changes.
   3. For each slot, checks it's a real thing (`GameData.WhyNotPlaceable`) and that you could
      have it (`Game/Ownership.cs`). Skips any that fail.
   4. Writes each remaining slot with the game's own "set this hotbar slot and save it" function.
   5. Reports how many slots changed and which were skipped.

5. **Undo** just applies the backup the same way.

## The three places a reviewer will look hardest

**1. Writing to your bars: one line.** `Game/HotbarWriter.cs` calls the game's
`SetAndSaveSlot`, which is what the game itself uses when you drag something onto a bar. It only
runs when you press Apply or Undo, never on its own. Nothing is sent to the game's servers by
this: hotbars are saved on your own PC (the game's HOTBAR.DAT file).

**2. Going online: one class.** `Online/XivBarsClient.cs` sends one request to xivbars.com,
only when you press Read it on a saved xivbars link. It sends the layout number and
nothing else, with "Barkeep/version" as its name. Nothing about you or your character is sent.
It gives up after 15 seconds and refuses replies bigger than 512 KB.

**3. Deleting files: three spots.**
- Deleting a layout from the library sends it to the Recycle Bin (`Library/RecycleBin.cs`, which
  uses a standard Windows function for that).
- Renaming writes the new file first, then removes the old one.
- Old backups beyond the "backups to keep" setting are removed. Only files named like
  backups, in the Backups folder.

## Safety checks, and why each exists

| Check | Where | Why |
|---|---|---|
| Only on your current job | `HotbarWriter.WhyCantApply` | So a BLM layout can't land on your WHM bars. |
| Not in PvP | `WhyCantApply` (PvP area, or PvP bars showing) | Dalamud's rules: no plugins in PvP. |
| Not in combat | `WhyCantApply` | Changing bars mid-fight is never what you want. |
| Backup first | `HotbarWriter.Apply` | So nothing is ever lost. If the backup fails, nothing changes. |
| Real things only | `GameData.WhyNotPlaceable` | A broken or hand-edited code can't feed the game nonsense numbers. |
| Things you could have | `Game/Ownership.cs` | No other jobs' actions, PvP actions, or mounts, minions and emotes you don't own. Your own job's actions **are** allowed before you learn them, and items before you have them: the game itself keeps both on your bars, greyed out. |
| Undo stays with its character | `MainWindow.Draw` | So logging into an alt can't put your main's bars on it. |
| Shared bars unticked | Load & apply tab | A shared bar is the same on every job, so changing it is opt-in. |
| Size limits on codes and files | `LayoutFormat`, `LayoutLibrary` | So a huge or malicious file can't freeze the game. |

## Words you'll see

- **Dalamud**: the plugin system for FFXIV. Barkeep only uses what it provides.
- **FFXIVClientStructs**: a shared, community-made map of the game's memory. Barkeep uses it to
  find your hotbars (`RaptureHotbarModule`).
- **Lumina / sheets**: the game's data tables (all actions, items, mounts...) read from the game
  files. Used for names, icons and checks.
- **Framework thread**: the game's main loop. Changes to the game have to happen there.
- **ImGui**: the toolkit Dalamud windows are drawn with. A window's `Draw` runs every frame.
- **Share code**: a layout zipped into text, so it fits in a Discord message.
- **Cross hotbar slot order**: xivbars and the game list the four directions in a different order.
  `Layouts/CrossSlots.cs` is the one table that converts between them, and it also names each
  slot the way you press it ("Hold L2, press Triangle").
- **Controller sets**: which cross hotbar set is your main one, and which sets the W cross hotbar
  and expanded hold use. Layouts carry xivbars' version (`ControllerSets` in `Layout.cs`);
  `Game/ControllerSettings.cs` reads your game's own (set selection for weapon drawn and
  sheathed, expanded hold, W cross hotbar), only to show them and send them along.
  Barkeep never changes game settings. What the game's stored values mean:
  `docs/controller-settings.md`.

## Questions a reviewer might ask

**"Is this automation?"** No. It only changes bars when you press a button, and does the same
as dragging. It never switches jobs, never runs macros (it only writes the text for you to
copy) and never presses actions.

**"Can it put things on bars that you couldn't normally?"** No. `Ownership.cs` checks each slot.
The two things it allows that you can't drag yet (your own job's higher-level actions, and items
you're out of) are both states the game keeps on your bars itself.

**"Why does it talk to xivbars?"** To load a saved xivbars layout when you paste its link. Only
when you press Read it, and only the layout number is sent.

**"Why the Windows system call?"** So deleting a layout goes to the Recycle Bin and can be undone.

**"Where do I start reading?"** `Game/HotbarWriter.cs`, then `Game/Ownership.cs`. Those two are
everything that changes the game.

## Tests

`Barkeep.Tests/` checks the plain C# parts (`Layouts/` and the library) without the game:
reading and writing codes and files, xivbars links, cross slot order, macro text, safe file
names. Run them with `dotnet test`. The game parts can only be checked in game
(see the test list in `docs/submission.md`).
