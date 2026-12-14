# How xivbars stores a layout

Plain notes from reading the site's own source code (github.com/bdejesus/xiv-bars, GPL-3.0)
and poking at real layouts. Checked 2026-12-12.

## The short version

A whole layout is one comma-separated list of slot codes, called `encodedSlots`.
Each code says what goes in one slot. The list fills bars in order, left to right.

- Normal hotbars (`layout = 1`): 10 bars x 12 slots = **120 codes**
- Cross hotbars (`layout = 0`): 8 sets x 16 slots = **128 codes**

## Slot codes

| Code | Meaning | Game sheet | ClientStructs slot type |
|---|---|---|---|
| `0` | empty slot | none | `Empty` |
| `141` (just a number) | job action | `Action` | `Action` |
| `r7561` | role action (still an `Action` row) | `Action` | `Action` |
| `g3` | general action (Sprint, Limit Break...) | `GeneralAction` | `GeneralAction` |
| `c12` | main command (open a menu) | `MainCommand` | `MainCommand` |
| `b2` | chocobo companion command | `BuddyAction` | `BuddyAction` |
| `e5` | pet action | `PetAction` | `PetAction` |
| `o4` | Free Company action | `CompanyAction` | no direct slot type, so skip it |
| `m25` | "a macro goes here" placeholder icon | `MacroIcon` | can't map: xivbars doesn't know *your* macros |

The prefix letters come from `data/ActionCategory.json` and the role prefix `r` from `lib/constants.ts`.
The numbers are plain game sheet row IDs, so they line up with what the game uses.

## The two kinds of link

1. **Saved layout:** `https://www.xivbars.com/job/BLM/80508`
   (sometimes with a language in front, like `/en/job/...`)
   - The plugin gets the data with one request:
     `POST https://www.xivbars.com/api/layout` with body `{"method":"read","layoutId":80508}`
   - This works without logging in for published layouts and returns JSON with
     `jobId`, `layout`, `isPvp`, `encodedSlots`, `title` and more.
   - Barkeep also keeps `description` (as the layout's note), `user.name` (as its author) and
     the layout's own link (as its source, with an **Open on xivbars** button).
2. **Unsaved / share link:** `https://www.xivbars.com/job/BLM/new?l=1&s=141,152,0,...`
   - `l` is the layout type (0 = cross hotbar, 1 = normal hotbar)
   - `s` is the slot list (the site also accepts the older names `s1` and `encodedSlots`)
   - Other optional params are just for how the page looks: `hb` (bar shapes), `xhb`, `wxhb`, `exhb`, `isPvp`
   - There's **no title, description or author** in these links (checked in the site's
     `lib/utils/url.ts`), so layouts read from them come in unnamed, and Barkeep can't send a
     name when it opens one on xivbars. You name it when you save it on the site.
   - The plugin can read these without going online at all. It's also the format
     for **exporting** to xivbars: build this link and open it in the browser.

There's no official public API or docs. The read call above is what the site's
own pages use, so it could change. The plugin should fail politely if it does.

## Real example decoded

Layout 80508, "Icy Veins Black Mage 7.55", job `BLM`, `layout: 0` (cross hotbar), not PvP.
Its first cross hotbar set (16 slots):

| # | xivbars slot | Code | Action |
|---|---|---|---|
| 1 | LDD | `3573` | Ley Lines |
| 2 | LDL | `155` | Aetherial Manipulation |
| 3 | LDU | `149` | Transpose |
| 4 | LDR | `36989` | Flare Star |
| 5 | LAD | `r7561` | Swiftcast (role) |
| 6 | LAL | `36986` | High Thunder |
| 7 | LAU | `7421` | Triplecast |
| 8 | LAR | `16507` | Xenoglossy |
| 9 | RDD | `158` | Manafont |
| 10 | RDL | `154` | Blizzard III |
| 11 | RDU | `3576` | Blizzard IV |
| 12 | RDR | `16506` | Umbral Soul |
| 13 | RAD | `141` | Fire |
| 14 | RAL | `152` | Fire III |
| 15 | RAU | `3577` | Fire IV |
| 16 | RAR | `16505` | Despair |

Set 2 has `m25` (a macro placeholder) twice, and set 3 has `g3` (Limit Break) and one `0` (empty).
Sets 4 to 8 are all `0`.

The xivbars slot names are: L/R = left or right side, D/A = D-pad or action buttons,
then the direction. In each group of 4, xivbars goes **Down, Left, Up, Right**.

### Cross hotbar slot order: xivbars vs the game

The official Lodestone page for `/crosshotbar` numbers the game's slot names
`LDL` (LD1), `LDU` (LD2), `LDR` (LD3), `LDD` (LD4), and the same for LA, RD and RA.
So the game goes **Left, Up, Right, Down** in each group, a quarter turn from xivbars.

Barkeep keeps layouts in the game's order and turns xivbars layouts round on the way in and
out. That all lives in one table, `Barkeep/Layouts/CrossSlots.cs`. In the decoded example above,
Ley Lines (xivbars `LDD`) lands in the game's 4th slot. **Still to confirm in game**: that the
game's slot numbers 0 to 15 follow the Lodestone numbering (LD, LA, RD, RA, each L-U-R-D).

## xivbars' own "Export to Macro"

The site can turn a layout into macro text like:

```
/hotbar remove 1 all
/hotbar action "Fire" 1 1
/hotbar general "Sprint" 1 2
```

These are grouped 15 lines per macro (the game's macro limit). It skips main commands,
macro icons and FC actions. Names are in the site's language.

For cross hotbars, the site writes `/chotbar action ...`. But the Lodestone page says the
`/crosshotbar` (or `/chotbar`) subcommand for actions is **`set`**, as in
`/crosshotbar set "Fire" 1 LDL`. Barkeep's own "Make macros" uses `set`, along with
`blueaction` for Blue Mage spells and `minion`, `mount`, `item` and `emote` where they fit.

## How Bartender exported to xivbars (now switched off)

Bartender (AGPL-3.0) built `https://www.xivbars.com/{lang}/job/{JOB}/new?l=1&s=...`
from a saved profile, writing `g` for general actions and `c` for main commands, and
plain IDs for everything else. It's now marked `[Obsolete]`, with no reason given.
Likely culprits: it never wrote the `r`, `b`, `e` prefixes, and it put items, emotes
and macros in as bare numbers, which xivbars would read as the wrong actions.

## Controller settings (cross hotbar layouts)

Saved layouts and "new" links also carry three numbers for controller players
(seen in the site's source and in a real saved layout):

| Field (API and link) | Meaning | Default |
|---|---|---|
| `xhb` | The main cross hotbar set, 1 to 8 | 1 |
| `wxhb` | The set the W cross hotbar (double tap L2 or R2) uses, 0 = off | 0 |
| `exhb` | The set expanded hold (L2 then R2, or R2 then L2) uses, 0 = off | 0 |

The site won't let two of them pick the same set. Barkeep reads them into `ControllerSets`,
keeps them in its own files and share codes, and writes them back into xivbars links. Bad
values fall back to the defaults. The game itself is more detailed: it picks a set and half for
each side of the W cross hotbar and of expanded hold (`HotbarWXHBSetLeft` / `Right`,
`HotbarCrossAdvancedSettingLeft` / `Right`, `HotbarCrossActiveSet`). Barkeep shows those next to
the layout's but doesn't change them. When Barkeep reads your own cross hotbars, it turns
your game's settings into xivbars' three numbers (your first in-combat set as main, and the L2 side's set
for W cross and expanded hold), so they go out in xivbars links. How the game stores its own
settings: `docs/controller-settings.md`. The site reads all three from a "new" link's query.

The API reply also has `hb`, a list of 10 numbers for normal hotbars (probably each bar's shape,
like 12x1 or 6x2). Barkeep doesn't use it yet.
