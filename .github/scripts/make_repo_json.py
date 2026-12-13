"""Writes repo.json, the list Dalamud reads when Barkeep is added as a custom plugin repository.

Run by the Release workflow after building a tagged version:
    python make_repo_json.py <built Barkeep.json> <tag, like v0.1.0.0> <owner/repo> <output repo.json>

It takes the plugin's own manifest (made by the build from Barkeep.csproj), checks the tag matches
its version, and adds the download links for that release's latest.zip.
"""

import json
import sys
import time


def normalise(version: str) -> str:
    """'v0.1' and '0.1.0.0' both become '0.1.0.0'."""
    parts = version.lstrip("vV").split(".")
    if not all(p.isdigit() for p in parts) or not 1 <= len(parts) <= 4:
        raise SystemExit(f"'{version}' isn't a version number like v0.1.0.0")
    return ".".join(parts + ["0"] * (4 - len(parts)))


def main(manifest_path: str, tag: str, repository: str, output_path: str) -> None:
    with open(manifest_path, encoding="utf-8-sig") as f:
        manifest = json.load(f)

    version = normalise(manifest["AssemblyVersion"])
    if normalise(tag) != version:
        raise SystemExit(
            f"The tag {tag} doesn't match the plugin's version {version}. "
            "Change <Version> in Barkeep/Barkeep.csproj, or tag the right version.")

    download = f"https://github.com/{repository}/releases/download/{tag}/latest.zip"
    manifest.update({
        "DownloadLinkInstall": download,
        "DownloadLinkUpdate": download,
        "DownloadLinkTesting": download,
        "LastUpdate": int(time.time()),
    })

    with open(output_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump([manifest], f, indent=2)
        f.write("\n")
    print(f"repo.json now offers Barkeep {version} from {download}")


if __name__ == "__main__":
    if len(sys.argv) != 5:
        raise SystemExit(__doc__)
    main(*sys.argv[1:])
