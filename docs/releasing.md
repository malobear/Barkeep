# Making a release

Barkeep is installed from this repository as a Dalamud **custom plugin repository** until it's on
the official list. Dalamud reads `repo.json` in the root of `main`, which says which version is
current and where to download it. The **Release** workflow (`.github/workflows/release.yml`) keeps
that up to date, so a release is three steps.

## Steps

1. **Bump the version** in `Barkeep/Barkeep.csproj` (`<Version>0.1.0.0</Version>`). Dalamud only
   offers an update when this number goes up. Add a line to `docs/log.md` saying what's new.
2. **Commit and push** to `main` as usual, and check the **Build check** passes.
3. **Tag it and push the tag** (the tag must match the version, with a `v` in front):
   ```
   git tag v0.1.0.0
   git push origin v0.1.0.0
   ```

The Release workflow then:

1. Builds Barkeep from the tagged commit.
2. Checks the tag matches the version in `Barkeep.csproj`, and stops if not.
3. Makes a GitHub release called "Barkeep v0.1.0.0" with the plugin zip (`latest.zip`).
4. Writes a new `repo.json` pointing at that zip and commits it to `main`, as
   `github-actions[bot]`.

A few minutes later, anyone with the custom repository sees the update in `/xlplugins`.

## Good to know

- **The repository has to be public.** Dalamud downloads `repo.json` and the zip without logging
  in to GitHub, which doesn't work for private repositories.
- `repo.json` is made from the plugin's own manifest, which the build makes from
  `Barkeep.csproj` (author, name, description, tags...). Change those there, not in `repo.json`.
- If a release goes wrong, delete the GitHub release and the tag, fix things, and tag again.
  `repo.json` only changes when a release succeeds.
- `.github/scripts/make_repo_json.py` writes `repo.json`. You can run it yourself to see what
  it would make (instructions at the top of the file).
