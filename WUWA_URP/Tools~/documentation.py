#!/usr/bin/env python3
"""Offline checker for the distributable WUWA documentation set."""
from __future__ import annotations

import argparse
import hashlib
import json
import re
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
DOCS = ROOT / "WUWA_URP" / "Documentation~"
LINK = re.compile(r"\[[^\]]+\]\(([^)#]+)(?:#[^)]+)?\)")


def check_links() -> list[str]:
    errors = []
    for source in DOCS.rglob("*.md"):
        text = source.read_text(encoding="utf-8")
        for target in LINK.findall(text):
            if target.startswith(("http://", "https://", "mailto:")):
                continue
            if not (source.parent / target).resolve().exists():
                errors.append(f"missing link: {source.relative_to(ROOT)} -> {target}")
    return errors


def check_archive() -> list[str]:
    errors = []
    catalog_path = DOCS / "Archive" / "catalog.json"
    catalog = json.loads(catalog_path.read_text(encoding="utf-8"))
    for entry in catalog.get("entries", []):
        archived = ROOT / entry["archivedPath"]
        if not archived.exists():
            errors.append(f"missing archive: {entry['archivedPath']}")
            continue
        digest = hashlib.sha256(archived.read_bytes()).hexdigest()
        if digest != entry["archivedSha256"]:
            errors.append(f"archive hash mismatch: {entry['archivedPath']}")
    return errors


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--check", action="store_true", help="check links and archive hashes")
    args = parser.parse_args()
    if not args.check:
        parser.error("use --check")
    errors = check_links() + check_archive()
    if errors:
        print("\n".join(errors))
        return 1
    print(f"WUWA documentation check passed: {len(list(DOCS.rglob('*.md')))} markdown files")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
