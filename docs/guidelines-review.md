# Guidelines review

A pass over Barkeep against Dalamud's plugin rules (dalamud.dev/plugin-publishing:
restrictions, approval, AI policy) and the D17 approval and technical criteria, looking for
anything that could get it rejected or cause trouble. Done 2026-12-12, before any in-game testing.

## Verdict

**The idea itself is safe.** Writing your own hotbars is a normal player action, and
the main repo already has plugins that do it:

| Plugin | Writes hotbars? | On the main repo? | Downloads |
|---|---|---|---|
| Bartender | Yes. It even swaps profiles **automatically** on conditions | Yes | ~30,000 |
| Better in Blue | Yes (Blue Mage loadouts) | Yes | ~28,000 |
| Hotbar Backup | Yes (imports, "on classes you don't have") | Yes | ~9,800 |
| Vanilla Hotbar Extender | Yes | Testing only | ~8,700 |

Barkeep is more careful than these: it only writes when you press Apply, takes a backup first,
and never touches PvP bars.

The real risks are a few rough edges in the code, and the AI disclosure.

## Automation rules

| Rule | Barkeep | Risk |
|---|---|---|
| Nothing automatic, no requests without the user doing something | Applies only on Apply; fetches xivbars only on Read it; never switches job; never runs macros (only makes the text) | **None** |
| Don't let players do or send things to the server that normal play can't | Hotbars are saved in the local HOTBAR.DAT, not sent to the server. But see **R1**: it can put things on bars you couldn't drag there yourself | **Medium** |
| Don't interfere with combat | Applying mid-fight changes your bars the way dragging would, but see **R3** | **Low** |
| Nothing in PvP | Refuses PvP layouts and won't touch bars while PvP bars show. See **R4** for a gap | **Low** |
| No account IDs of other players, no personal data uploaded | No character info is stored; xivbars only gets the layout number | **None** |
| Not only useful out of spec | Normal use | **None** |

## Risks found, most important first

### R1. It can put things on your bars that you couldn't put there yourself (medium) — **fixed**
Barkeep checks that each ID **exists** in the game data, not that **you have it**. A share code
(or a hand-edited file) could put another job's action, a mount you don't own, an emote you
haven't unlocked, or an item you don't have onto your bars. Pressing that slot would at best
do nothing, and at worst ask the server for something you can't normally ask for. That's
exactly what the "outside of specification" rule is about. Bartender and Hotbar Backup don't
check this either, but a reviewer could still flag it, and it's untidy.

**Fix:** before writing, also check that you have it:
- **Actions:** part of the current job (`ClassJobCategory`) or a role action.
- **Mounts, minions, emotes:** unlocked (Dalamud's unlock checks).
- **Items:** in your inventory or armoury.

Anything that fails gets skipped with "You don't have this yet", and the preview shows it yellow.

**Done** (`Game/Ownership.cs`). Actions must be for your current job (or its base class, or a role
action it can use) and not PvP. Crafting actions must be for your current crafter.
Your own job's actions **are** allowed before you reach their level or learn them, so you can set
up the layout you're working towards. That's a normal game state: when you sync down, higher-level
actions stay on your bars, greyed out, and pressing them does nothing until you can use them. The
preview's hover note says "Needs level 90" or "You haven't learned this yet" for these. General actions,
chocobo actions, emotes, mounts and minions must be unlocked. Items go on whether you have them
or not (Malobear's call, for raid food and potions you'll buy later): the game itself leaves an
item on your bar at 0 when you run out, so it's a normal state, and the hover note says you have none. Undo skips these checks, because it only puts back what was already on your bars.
Hovering a yellow slot says what the layout had there and why it's skipped.

### R2. Undo can land on the wrong character (medium, a real bug) — **fixed**
Undo remembers your bars in memory and only checks the **job**. Apply on your main, log out,
log in to an alt on the same job, press Undo, and the main's bars get written onto the alt.

**Fix:** forget the undo (and the preview's "now" comparison) when you log out or change character.

**Done.** The undo remembers which character it belongs to and is dropped as soon as that changes.
(The "now" comparison is read fresh every frame, so it was already fine.)

### R3. Applying during combat or a duty (low) — **fixed**
Allowed today. It's not an advantage (you could drag the same actions yourself), but changing
up to 160 slots mid-fight is never what anyone wants, and it reads badly in a review.

**Fix:** disable Apply and Undo while in combat (`ConditionFlag.InCombat`), with
"Can't change bars during combat."

**Done.** Apply and Undo both wait until the fight is over.

### R4. PvP check is only "are PvP bars showing" (low) — **fixed**
In a PvP area the game swaps to PvP bars, so this works in practice. Adding the plain
"am I in PvP" check too (`IClientState.IsPvP`) makes it airtight and obvious to a reviewer.

**Fix:** block when `IsPvP` as well.

**Done.**

### R5. Right after a job change, the bars might not have switched yet (low, needs testing)
Apply checks your job, but the game loads that job's bars a moment after the switch. Pressing
Apply in that instant could back up and write the wrong job's bars.

**Fix:** also check that the game's active hotbar job (`ActiveHotbarClassJobId`) matches.
Needs testing first, because base classes and jobs (THM and BLM) may share bars.

### R6. Using xivbars' site without asking (low, a courtesy issue)
The site's layout read call isn't a published API. Barkeep only calls it when you ask, sends
the layout number, and identifies itself as `Barkeep/<version>`. That's fine by Dalamud's rules,
but it's polite (and protects against breakage) to let the xivbars developer know, or ask.
They could also change the call at any time. Barkeep fails with a plain message if they do.

**Fix:** none in code. Message bdejesus (xivbars on GitHub) before release.

### R7. Recycle Bin uses a Windows system call (low)
`RecycleBin.cs` calls `SHFileOperation` in `shell32.dll`. It's harmless and commented, but native
calls get a second look. Under Wine (Linux, Mac) it may fail, and then Delete shows an error
and the file stays.

**Fix:** none needed. If a reviewer asks, the reason is "so deleting a layout is never permanent".

### R8. Raw macro and gear set numbers (low)
Macro and gear set slots are copied as the game stores them, with only a range check. A share
code from someone else's character points at **their** macro or gear set number, which on
yours may be a different macro or gear set.

**Fix:** in the preview, mark macro and gear set slots from codes made on another character
"may differ on your character", or skip them by default for codes and files that aren't yours.

## Submission issues (not code)

### S1. AI disclosure (high, if mishandled)
Required in the D17 manifest, written by you. By the policy's levels this is **copilot**
(the AI did most of the writing; you planned, decided and reviewed). Copilot plugins are
"reviewed at our discretion", and may be closed if the plugin is bigger than the author can
account for. "Entirely AI-generated with no meaningful human involvement" is auto-rejected,
so **your own in-game testing matters**. Undisclosed AI use means a ban.

**To do:** disclose honestly; test it yourself; read `HotbarWriter.cs` and `XivBarsCodec.cs`
so you can explain them; keep `docs/log.md` and `docs/plan.md` (they show the why).

### S2. Nothing has been tested in game yet (high)
Reviewers check that it installs cleanly, works and that settings behave.

**To do:** the test list in `docs/submission.md`.

### S3. Icon (required)
Hand-made, square, 64 to 512 px. Not AI.

### S4. Build bot (low, check on submission)
The D17 build has no internet and builds the `project_path` (`Barkeep`). The test project in
the repo shouldn't matter, but check the bot's first build output.

### S5. Size (low)
About 3,000 lines across 20 files (plus tests). `docs/how-it-works.md` is the plain-language tour for this. Not huge, but large for a first submission at copilot level.
Keeping it as it is is fine, but be ready to walk a reviewer through any part of it.

## Suggested order

1. ~~Fix R1 to R4.~~ Done.
2. Check the R1 unlock checks in game: they must not skip things you really have.
3. Test in game, including R5.
4. R8 and R6 before release.
5. Icon, screenshots, disclosure, then submit to testing.
