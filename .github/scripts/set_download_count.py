"""Puts Barkeep's download count into repo.json, so /xlplugins shows it for the custom repository.

Reads download numbers, one per line, from stdin and writes their total as DownloadCount.
The workflows feed it how many times each release's latest.zip was downloaded from GitHub:
    gh api repos/OWNER/REPO/releases --paginate --jq '.[].assets[] | select(.name=="latest.zip") | .download_count' \
        | python set_download_count.py repo.json

This counts downloads, not people: installs, updates and reinstalls each count once.
Exits with 0 whether or not the count changed; prints which it was.
"""

import json
import sys


def main(repo_json_path: str) -> None:
    total = sum(int(line) for line in sys.stdin.read().split() if line.strip())

    with open(repo_json_path, encoding="utf-8-sig") as f:
        plugins = json.load(f)

    before = plugins[0].get("DownloadCount")
    if before == total:
        print(f"Download count is still {total}.")
        return

    plugins[0]["DownloadCount"] = total
    with open(repo_json_path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(plugins, f, indent=2)
        f.write("\n")
    print(f"Download count is now {total} (was {before}).")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit(__doc__)
    main(sys.argv[1])
