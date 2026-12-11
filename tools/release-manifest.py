#!/usr/bin/env python3
"""Écrit latest.json, le manifeste d'une release (format décrit dans docs/distribution.md).

    python3 tools/release-manifest.py DIST TAG REPO DATE COMMIT

DIST contient les archives et identity.json de tools/export-release.sh. Chaque archive y est décrite par son URL dans
la release TAG du dépôt REPO, son sha256 et sa taille. Le manifeste est ensuite signé par le workflow.
"""
import hashlib
import json
import os
import re
import sys

ARCHIVES = {
    "macos": "Kardashev-macos.zip",
    "macos-arm64": "Kardashev-macos-arm64.zip",
    "macos-x86_64": "Kardashev-macos-x86_64.zip",
    "windows": "Kardashev-windows.zip",
}


def sha256(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for block in iter(lambda: f.read(1 << 20), b""):
            h.update(block)
    return h.hexdigest()


def main(dist, tag, repo, date, commit):
    if not re.fullmatch(r"v\d{4}\.\d{2}\.\d{2}-[0-9a-f]{7}", tag):
        sys.exit(f"tag inattendu : {tag}")
    if not re.fullmatch(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+", repo):
        sys.exit(f"dépôt inattendu : {repo}")
    with open(os.path.join(dist, "identity.json"), encoding="utf-8") as f:
        identity = json.load(f)
    if identity["simBuild"] != tag:
        sys.exit(f"le jeu exporté dit {identity['simBuild']}, la release est {tag}")
    downloads = {}
    for key, name in ARCHIVES.items():
        path = os.path.join(dist, name)
        downloads[key] = {
            "name": name,
            "url": f"https://github.com/{repo}/releases/download/{tag}/{name}",
            "sha256": sha256(path),
            "size": os.path.getsize(path),
        }
    manifest = {
        "format": 1,
        "build": int(identity["build"]),
        "version": tag,
        "date": date,
        "commit": commit,
        "protocol": identity["protocol"],
        "content": identity["content"],
        "simBuild": identity["simBuild"],
        "downloads": downloads,
    }
    if manifest["build"] <= 0:
        sys.exit("numéro de build absent du jeu exporté")
    with open(os.path.join(dist, "latest.json"), "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2, ensure_ascii=False)
        f.write("\n")


if __name__ == "__main__":
    if len(sys.argv) != 6:
        sys.exit(__doc__)
    main(*sys.argv[1:])
