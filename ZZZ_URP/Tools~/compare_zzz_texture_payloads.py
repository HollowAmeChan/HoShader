#!/usr/bin/env python3
"""Compare captured DDS payloads against exported native Texture2D payloads."""

from __future__ import annotations

import argparse
import hashlib
import json
import re
import struct
from datetime import datetime, timezone
from pathlib import Path


DUMP_NAME = re.compile(r"(?P<draw>\d+)-ps-(?P<slot>t\d+)=(?P<hash>.+?)-vs=.+-ps=.+\.(?P<ext>dds|jpg|png)$", re.I)


def file_sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def dds_payload(path: Path) -> tuple[dict, bytes]:
    data = path.read_bytes()
    if len(data) < 128 or data[:4] != b"DDS " or struct.unpack_from("<I", data, 4)[0] != 124:
        raise ValueError(f"Invalid DDS header: {path}")
    fourcc = data[84:88].decode("ascii", errors="replace")
    offset = 148 if fourcc == "DX10" else 128
    if len(data) <= offset:
        raise ValueError(f"Missing DDS payload: {path}")
    header = {
        "headerBytes": offset,
        "width": struct.unpack_from("<I", data, 16)[0],
        "height": struct.unpack_from("<I", data, 12)[0],
        "mipCount": struct.unpack_from("<I", data, 28)[0],
        "fourCC": fourcc,
    }
    if fourcc == "DX10":
        names = ("dxgiFormat", "resourceDimension", "miscFlag", "arraySize", "miscFlags2")
        header.update(zip(names, struct.unpack_from("<5I", data, 128)))
    else:
        header["pixelFormatFlags"] = struct.unpack_from("<I", data, 80)[0]
    return header, data[offset:]


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--frame", required=True, type=Path, help="FrameAnalysis dump directory")
    parser.add_argument("--textures", required=True, type=Path, help="Directory with native .tex/.json pairs")
    parser.add_argument("--draws", default="39,40,41,42,43", help="Comma-separated draw IDs")
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    frame = args.frame.resolve(strict=True)
    textures = args.textures.resolve(strict=True)
    draws = {int(value.strip()) for value in args.draws.split(",")}
    if not frame.is_dir() or not textures.is_dir():
        raise ValueError("frame and textures must be directories")
    output = args.output.resolve()
    if output == frame or frame in output.parents or output == textures or textures in output.parents:
        raise ValueError("Output cannot be inside either evidence input directory")

    natives = []
    for path in sorted(textures.glob("*.tex")):
        metadata_path = path.with_suffix(".json")
        metadata = json.loads(metadata_path.read_text(encoding="utf-8-sig")) if metadata_path.exists() else {}
        natives.append({
            "file": str(path), "bytes": path.stat().st_size, "sha256": file_sha256(path),
            "identity": metadata.get("identity"),
            "width": metadata.get("width"), "height": metadata.get("height"),
            "format": metadata.get("format"), "mipCount": metadata.get("mipCount"),
        })
    if not natives:
        raise ValueError("No native .tex payloads found")

    rows = []
    for path in sorted(frame.iterdir()):
        match = DUMP_NAME.fullmatch(path.name)
        if not match or int(match["draw"]) not in draws:
            continue
        row = {
            "drawId": int(match["draw"]), "stage": "ps", "slot": match["slot"],
            "captureResourceHash": match["hash"], "file": str(path),
            "fileBytes": path.stat().st_size, "fileSha256": file_sha256(path),
        }
        if match["ext"].lower() != "dds":
            row.update({"status": "no-lossless-compressed-payload", "exactMatches": []})
        else:
            header, payload = dds_payload(path)
            digest = hashlib.sha256(payload).hexdigest()
            matches = [native for native in natives if native["bytes"] == len(payload) and native["sha256"] == digest]
            row.update({
                "header": header, "payloadBytes": len(payload), "payloadSha256": digest,
                "status": "exact-compressed-payload-match" if matches else "no-exact-compressed-payload-match",
                "exactMatches": matches,
                "sameSizeCandidateCount": sum(native["bytes"] == len(payload) for native in natives),
            })
        rows.append(row)
    if not rows:
        raise ValueError("No matching PS texture dumps for selected draws")

    result = {
        "schema": "zzz-capture-native-texture-payload-comparison", "schemaVersion": 1,
        "generatedAtUtc": datetime.now(timezone.utc).isoformat(), "sourceFrame": str(frame),
        "nativeTextures": str(textures), "captureBuild": None, "selectedDrawIds": sorted(draws),
        "method": "SHA-256 of DDS data after the 128/148-byte header compared to complete native exporter .tex payloads",
        "sourcePolicy": "Read-only inputs; writes only the requested output report",
        "nativePayloads": natives, "comparisons": rows,
        "limitations": [
            "Equal compressed payloads validate a resource pair, not the entire capture build or shader variant.",
            "A missing exact match can reflect a version, revision, replacement, mip-layout, or export difference.",
            "JPEG/PNG previews do not preserve compressed GPU payload identity.",
            "This report does not infer texture channels or shader resource bindings.",
        ],
    }
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    counts = {status: sum(row["status"] == status for row in rows) for status in sorted({row["status"] for row in rows})}
    print(json.dumps({"output": str(output), "comparisons": len(rows), "statuses": counts}, ensure_ascii=False))


if __name__ == "__main__":
    main()
