# How the game stores cross hotbar controller settings

Barkeep reads your controller settings to show which cross hotbar set is used for what, and to
send them along with your bars. As far as we could find, nobody had written down what the game's
stored values mean, so here it is. **Barkeep only reads these. It never changes your settings.**

Everything below was checked in game on 2026-12-12 by comparing Barkeep's readings with the
Character Configuration screens, on a Summoner with a custom controller setup.

## Where they are in game

**Character Configuration → Hotbar Settings → Custom** (the tab after Cross), under **PvE Settings**:

- **Expanded Hold Controls**: what holding one trigger and then the other brings up.
- **W Cross Hotbar (WXHB)**: what double tapping a trigger brings up.
- **Set Selection**: which sets the game switches between when you draw or sheathe your weapon.

There's a matching **PvP Settings** section, which Barkeep ignores (it leaves PvP alone).

## How each one is stored

The game keeps these as named options. Dalamud can read them by name (`UiConfigOption`).
All of them are stored as whole numbers, **even the on/off ones** (0 = off, 1 = on).

### "Cross Hotbar N - Left/Right" choices

Several options pick a set **and** a half, like "Cross Hotbar 3 - Right". That's stored as one number:

> **value = (set − 1) × 2, plus 1 for the right half**

| Value | Means |
|---|---|
| 0 | Cross Hotbar 1 - Left |
| 1 | Cross Hotbar 1 - Right |
| 4 | Cross Hotbar 3 - Left |
| 5 | Cross Hotbar 3 - Right |
| 14 | Cross Hotbar 8 - Left |
| 15 | Cross Hotbar 8 - Right |

### Expanded hold

| Game screen | Option name | Example |
|---|---|---|
| Enable expanded controls with LT + RT | `HotbarCrossAdvancedSetting` | 1 (on) |
| Display with: LT → RT | `HotbarCrossAdvancedSettingRight` | 2 = Cross Hotbar 2 - Left |
| Display with: RT → LT | `HotbarCrossAdvancedSettingLeft` | 3 = Cross Hotbar 2 - Right |

**Watch out: the names are the opposite of what you'd guess.** The option called "Right" is
LT then RT, and "Left" is RT then LT. (Maybe the game names them after the trigger you press
second.)

### W cross hotbar (double tap)

| Game screen | Option name | Example |
|---|---|---|
| Enable WXHB with simultaneous LT and RT double tap | `HotbarWXHBEnable` | 1 (on) |
| Display with: Left/LT double tap | `HotbarWXHBSetLeft` | 4 = Cross Hotbar 3 - Left |
| Display with: Right/RT double tap | `HotbarWXHBSetRight` | 5 = Cross Hotbar 3 - Right |

These ones are named the way you'd expect.

### Set selection (weapon drawn and sheathed)

| Game screen | Option name |
|---|---|
| Enable auto hotbar switching when drawing/sheathing weapon | `HotbarCrossSetChangeCustomIsAuto` |
| Enable customization for when weapon is sheathed | `HotbarCrossSetChangeCustom` |
| (sheathed) Hotbar 1 to Hotbar 8 ticks | `HotbarCrossSetChangeCustomSet1` to `Set8` |
| Enable customization for when weapon is drawn | `HotbarCrossSetChangeCustomIsSword` |
| (drawn) Hotbar 1 to Hotbar 8 ticks | `HotbarCrossSetChangeCustomIsSwordSet1` to `Set8` |

"Sword" means weapon drawn. Each Hotbar tick is its own option, 1 if ticked. The ticked sets
only matter when auto switching **and** that list's customization are both on.

Example (the setup this was checked on): drawn ticks 1, 1, 1, 0, 0, 0, 0, 0 (sets 1 to 3 in
combat) and sheathed ticks 0, 0, 0, 0, 1, 1, 0, 0 (sets 5 and 6 out of combat).

The game's defaults (from a fresh config file): auto switching on, both customizations off, sheathed
ticks on sets 1, 2 and 8, drawn ticks on sets 1 and 2, and expanded hold set to Cross Hotbar 8.

### The set showing right now

`HotbarCrossActiveSet` is the set on screen at the moment, counting from 0 (so 4 is set 5). It
changes as you play, so it isn't really a setting. Barkeep only uses it as the "main" set if you
haven't picked any in-combat sets.

## How Barkeep uses them

- **Show** on your cross hotbars labels each set: *In combat*, *Out of combat*, *W cross hotbar*,
  *Expanded hold*, *Main*. **What each button brings up** lists every press in your button style
  ("Double tap RT: Set 3, right half").
- Your settings travel with your bars into **share codes and library files**, all of them, including
  in and out of combat sets.
- **xivbars links** only have room for three numbers (main set, W cross hotbar set, expanded hold
  set; see `docs/xivbars-format.md`). Barkeep sends your first in-combat set as the main set, and
  the LT side's set for the other two.
- Layouts from xivbars or from friends show their controller sets next to yours, so you can match
  them by hand in Character Configuration. Barkeep doesn't change them for you.

The code that reads them is `Barkeep/Game/ControllerSettings.cs`.
