#!/usr/bin/env python3
"""Refresh authored source identities after a reviewed local source change.

This command deliberately writes the manifest. Normal preflight only verifies it.
No Unity, raw dataset, or historical Research configuration is changed.
"""
import hashlib
import json
from pathlib import Path

root = Path(__file__).resolve().parents[1]
repo = root.parents[2]
manifest_path = root / "source-manifest.json"
manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
old = {row["path"]: row for row in manifest["files"]}
rows = []
for folder in ("Runtime", "Editor", "Tools", "Compile"):
    for path in sorted((root / folder).rglob("*")):
        if not path.is_file() or any(part in ("obj", "bin", "__pycache__") for part in path.parts):
            continue
        relative = path.relative_to(root).as_posix()
        data = path.read_bytes()
        row = {"path": relative, "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest().upper()}
        if relative in old:
            row.update({key: value for key, value in old[relative].items() if key not in ("path", "bytes", "sha256", "unityMeta", "sourceIdentity")})
            if "originSha256" in row:
                row["sourceIdentity"] = "byte-identical" if row["sha256"] == row["originSha256"] else "explicit-wiring-adaptation"
        rows.append(row)
for name in (".gitattributes",):
    path = root / name
    data = path.read_bytes()
    rows.append({"path": name, "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest().upper()})
manifest["files"] = rows
manifest["packageFiles"] = []
package = repo / "ZMD_URP"
for path in sorted(package.rglob("*")):
    if not path.is_file() or not (path.suffix in (".cs", ".hlsl", ".shader", ".compute", ".asmdef") or path.name == "package.json"):
        continue
    if any(part.endswith("~") for part in path.relative_to(package).parts):
        continue
    data = path.read_bytes()
    manifest["packageFiles"].append({"path": path.relative_to(repo).as_posix(), "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest().upper()})
manifest["qualification"] = "Source closure identity and CPU compilation only. NativePreview is an Editor preview, not a Player renderer or original full-scene acceptance."
manifest_path.write_text(json.dumps(manifest, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(json.dumps({"files": len(rows), "packageFiles": len(manifest["packageFiles"]), "manifestSha256": hashlib.sha256(manifest_path.read_bytes()).hexdigest().upper()}))
