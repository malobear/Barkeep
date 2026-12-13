# Submitting Barkeep to Dalamud

Checklist for getting Barkeep onto the official plugin list, from goatcorp's
publishing docs (dalamud.dev/plugin-publishing: restrictions, submission, approval, AI policy)
and the D17 README. Checked 2026-12-12.

New plugins go to the **testing** track first (`testing/live/`), then move to stable later.

## Already done

- [x] Open source, AGPL-3.0, public repo link in the plugin manifest.
- [x] Fixed version number (`<Version>` in `Barkeep.csproj`), not a timestamp or build counter.
- [x] All windows use the Dalamud Windowing API. The installer's main and settings buttons both work.
- [x] Plugin manifest JSON builds and is valid (author, name, punchline, description, tags, API 15).
- [x] **No automation:** never switches job, runs macros, or presses anything. Writing bars only
      happens when you press Apply, and it's the same as dragging actions yourself.
- [x] **No PvP:** refuses PvP layouts and won't read or write while PvP bars are showing.
- [x] **No game server traffic.** The only network call is to xivbars, only when you ask,
      sending only the layout number. No personal data is collected or uploaded.
- [x] Backups before every change, undo, and Recycle Bin deletes, so it's hard to lose anything.
- [x] README with what it does and doesn't do, build steps, and credits.

## Still to do (you)

- [ ] **Test it in game** (list below). The reviewers check that it installs cleanly, works,
      and that the settings window behaves.
- [ ] **Icon:** `icon.png`, square, 64x64 to 512x512. **Hand-made, not AI.** The AI policy
      says reviewers would rather have "a crude MS Paint icon" than an AI one, and they may ask.
      The Dalamud Discord also offers to help make one.
- [ ] **Screenshots (optional, recommended):** `image1.png` to `image5.png`, PNG, no bigger
      than 730x380. Good ones: the Library tab, the Load & apply preview with green and red marks,
      and Make macros.
- [ ] **AI disclosure:** fill in `[plugin.ai_disclosure]` in `docs/submission/manifest.toml`,
      **in your own words** (the policy requires that). The levels:
  - **assist**: you led; AI did specific bits on request.
  - **pair**: about equal back and forth.
  - **copilot**: AI did most of the writing; you planned, decided and reviewed.
  - **auto**: AI worked mostly on its own with little direction.

  Pick the one that honestly fits. Copilot and auto submissions get reviewed "at our discretion",
  and the reviewers expect you to be able to explain the code ("the AI did it" isn't an answer).
  `docs/log.md` and `docs/plan.md` explain why things are the way they are, which helps.
  Hiding AI use in a clearly AI-written plugin gets you **banned**, so don't skip this.
- [ ] **Bump the version** for the first release, like `0.1.0.0`, and commit.
- [ ] **Make the GitHub repo public** (Settings → General → Danger Zone → Change visibility).
      The build system has to be able to download it.
- [ ] Optional: ask in the Dalamud Discord (discord.gg/holdshift) whether a hotbar importer is fine
      before submitting. The docs suggest this if you're unsure. Writing your own bars is a
      normal user action, so it should be fine.

## In-game test list

1. **Show** for Hotbars and Cross hotbars: icons match your real bars, and the cross hotbar
   diamonds match the game (the order in `Layouts/CrossSlots.cs`).
2. On a spare job: **Copy share code**, change hotbar 10 by hand, paste the code, check the
   preview colours, **Apply**, then **Undo last apply**.
3. Load a saved xivbars link (like `/job/BLM/80508`) on that job, check the preview, apply one bar.
4. Library: save, rename, copy, delete (check the Recycle Bin), and drop a file in by hand.
5. Make macros, paste one into a game macro and run it (this checks `/crosshotbar set`).
6. **Ownership checks:** apply a layout for your own job and check nothing you really have is
   shown yellow (role actions, base class actions like THM ones on BLM, crafter actions, mounts).
   Items you have none of should go on at 0 with a hover note. Then try a code with a mount or emote you don't have: it should be yellow.
   Actions above your level or not learned yet should go on (green), with a hover note, and show
   greyed out in game. On Blue Mage, unlearned spells should do the same.
7. Apply, log out, log in to another character on the same job: Undo should be gone.
8. Start a fight: Apply and Undo should wait until it's over.
   **Controller:** press **Show** for cross hotbars. Check that the L2 and R2 halves, the button
   symbols and the hover names ("Hold L2, press Triangle") match your controller, in both
   PlayStation and Xbox styles (Settings). Then check the "Your game right now" line against
   Character Configuration > Hotbar Settings > Custom, and open **What each button brings up**:
   each row (double tap L2, double tap R2, L2 then R2, R2 then L2) should name the set and half the
   game shows for that press, and the weapon drawn and sheathed rows should match Set Selection.
   (Checked once on 2026-12-12; see `docs/controller-settings.md`.)
9. Change the library folder in settings, choosing "Move them".
10. Unload and reload the plugin, and check that nothing complains in `/xllog`.

## Making the pull request

1. Fork `goatcorp/DalamudPluginsD17` on GitHub, and make a new branch in your fork.
2. Add `testing/live/Barkeep/manifest.toml` (copy `docs/submission/manifest.toml`, with the
   tested commit hash and your disclosure filled in) and `testing/live/Barkeep/images/icon.png`
   (plus any screenshots).
3. Open a pull request to `goatcorp/DalamudPluginsD17`. One plugin per pull request.
   The description should be written by you too.
4. The build bot builds that exact commit and posts the result. Reviewers vote; it can take a
   week or more. They're volunteers and happy to help fix things.

**Updates later:** a new pull request (from a new branch) that changes `commit` (and
`changelog`) in the same manifest.
