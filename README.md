# Barkeep: hotbar layouts for FFXIV

[![Build check](https://github.com/malobear/Barkeep/actions/workflows/pr-build.yml/badge.svg)](https://github.com/malobear/Barkeep/actions/workflows/pr-build.yml)
[![Licence: AGPL v3](https://img.shields.io/badge/licence-AGPL--3.0-blue.svg)](LICENSE.md)

**Barkeep** is a [Dalamud](https://github.com/goatcorp/Dalamud) plugin for Final Fantasy XIV
that saves, loads and shares **hotbar and cross hotbar layouts**. Import a layout from
[xivbars](https://www.xivbars.com/), see exactly what will change, and apply it to your bars
with a backup taken first. Keep a library of named layouts as plain files, and share them as
codes, xivbars links or `/hotbar` macros.

> **Status: early work in progress.** Everything below is built but not yet tested in game, so expect rough edges.
> See [docs/plan.md](docs/plan.md), and [docs/how-it-works.md](docs/how-it-works.md) for a tour of the code.

## What it does

- **Layout library.** Save your bars under a name. Each layout is a plain file in a
  folder you choose, so it's easy to back up or send to a friend. Subfolders show up as groups.
- **Import from [xivbars](https://www.xivbars.com/).** Paste a layout link, check the
  preview, switch to that job, and press Apply.
- **Export to xivbars.** Turn your current bars into a xivbars link.
- **Share codes.** Copy your bars as a text code and paste one back in. Share codes can
  hold things xivbars can't, like items, emotes, gearsets and macros.
- **Make macros.** Turn any layout into `/hotbar` and `/crosshotbar` macro text for friends
  who don't use plugins. Barkeep only writes the text; you run the macros yourself.
- **See it before you apply it.** Layouts are drawn the way they look in game, with the
  game's icons, and every slot that would change is marked. Hover a slot to see what's there now.
- **Backups and undo.** Your bars are backed up before every Apply, and one click puts them back.

Normal hotbars and cross hotbars are both supported, and **cross hotbars are first class**:
they're drawn like the game's (L2 and R2 halves, D-pad and face buttons), slots are named the way
you press them ("Hold L2, press Triangle"), with PlayStation or Xbox button names, and each set
shows what your controller uses it for: in combat, out of combat, W cross hotbar or expanded hold. Those settings come
in from xivbars, are kept when you save and share, and are shown next to your game's own, so you can
match them in Character Configuration. PvP bars are left alone.

## What it won't do

- Switch your job, run macros, or press anything for you. You pick when to apply a layout.
- Talk to the game servers. The only thing that goes online is fetching a xivbars layout
  when you ask for one, and all that sends is the layout's number.

## Installing

Barkeep isn't on the official plugin list yet. Until it is, you can install it from this
repository as a **custom plugin repository**:

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this link into an empty row, press **+**, and
   make sure its **Enabled** box is ticked:
   ```
   https://raw.githubusercontent.com/malobear/Barkeep/main/repo.json
   ```
3. Press **Save and Close**.
4. Type `/xlplugins`, search for **Barkeep**, and install it. Updates come through the same way.

Plugins from custom repositories aren't checked by the Dalamud team, so please report problems
here on GitHub, not in the Dalamud Discord. Once Barkeep is on the official list, remove the
custom repository and install it from there instead.

## Using it

- `/barkeep` opens the main window.
- `/barkeep settings` opens settings, where you can pick the library folder.

### Import an xivbars layout

1. Open the layout on [xivbars.com](https://www.xivbars.com/) and copy the page's link
   (a saved layout like `xivbars.com/job/BLM/80508`, or a shared `.../new?...` link both work).
   Saved layouts bring their name, description and who made them; shared links are just the bars.
2. In game, `/barkeep`, go to **Load & apply**, paste the link and press **Read it**.
3. Switch to that job, check the preview (green will change, red will be emptied, yellow is
   skipped), pick which bars to apply, and press **Apply**. **Undo** puts your bars back.

### Share your bars with a friend

On the **Library** tab, next to your bars: **Copy share code** gives a text code to paste into
Discord, **Open in xivbars** makes a xivbars link, and **Macros** writes `/hotbar` macros
for friends who don't use plugins.

Layouts can carry a **note** and a **made by** name, which travel with share codes and library
files. Set the name you'd like on your layouts under `/barkeep settings`. It's empty until you
type one: Barkeep never puts your character name on anything.

## Building

Needs the .NET 10 SDK and XIVLauncher with Dalamud installed.

```
dotnet build -c Release
dotnet test -c Release
```

The tests cover reading and writing layouts (xivbars links, share codes, library files)
and don't need the game running.

Then add `Barkeep\bin\x64\Release\Barkeep.dll` under
`/xlsettings` → Experimental → Dev Plugin Locations.

## Credits

- [xivbars](https://www.xivbars.com/) by bdejesus, for the layouts and a public link format.
  Barkeep isn't made by or tied to xivbars.
- [Dalamud](https://github.com/goatcorp/Dalamud) and [FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs).

FINAL FANTASY XIV © SQUARE ENIX CO., LTD. Barkeep isn't made by or tied to Square Enix.

## Licence

[AGPL-3.0-or-later](LICENSE.md). © 2026 Malobear.
