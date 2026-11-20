#!/usr/bin/env python3
"""Build a loss-aware WWMI resource manifest for the P0 comparison run.

The FrameAnalysis export contains lossy JPEG snapshots for most consumer inputs;
the manifest records that limitation instead of treating them as float MRTs.
"""
from __future__ import annotations

import hashlib
import json
import re
from pathlib import Path


ROOT = Path(r"D:\WUWA_unpack")
RAW = ROOT / "captures" / "unknown" / "20261120-character-preview" / "raw"
OUT = ROOT / "work" / "viewer-validation" / "p0-reference-manifest.json"
CAPTURES = {
    "fullbody": RAW / "FrameAnalysis-2026-11-20-132248-锁暝1",
    "closeup": RAW / "FrameAnalysis-2026-11-20-132456-锁暝2",
}
SLOTS = {
    "Bangs": (134, 27, "65e8d9f9fda1f87b"),
    "Hair": (133, 26, "65e8d9f9fda1f87b"),
    "Face": (129, 22, "ff25136a3f587aef"),
    "Up": (136, 29, "9e859bf355d88069"),
    "Down": (137, 30, "9589cc1405d5ae8d"),
    "Cloth": (128, 21, "fd532c6982c312a9"),
    "Eye": (127, 19, "8d816b58e6790376"),
}


def sha256(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def dimensions(path: Path) -> list[int] | None:
    data = path.read_bytes()
    if data[:2] != b"\xff\xd8":
        if data[:4] == b"DDS ":
            return [int.from_bytes(data[16:20], "little"), int.from_bytes(data[12:16], "little")]
        return None
    i = 2
    while i + 9 < len(data):
        if data[i] != 0xFF:
            i += 1
            continue
        marker = data[i + 1]
        if marker in (0xC0, 0xC1, 0xC2, 0xC3, 0xC5, 0xC6, 0xC7, 0xC9, 0xCA, 0xCB, 0xCD, 0xCE, 0xCF):
            return [int.from_bytes(data[i + 5:i + 7], "big"), int.from_bytes(data[i + 7:i + 9], "big")]
        if i + 4 > len(data):
            break
        size = int.from_bytes(data[i + 2:i + 4], "big")
        if size < 2:
            break
        i += 2 + size
    return None


def resource(capture: Path, stage: str, index: int, draw: int = 197) -> dict:
    matches = sorted(capture.glob(f"{draw:06}-ps-{stage}{index}=*"))
    if not matches:
        return {"draw": draw, "stage": stage, "index": index, "available": False, "encoding": "unknown"}
    path = matches[-1]
    suffix = path.suffix.lower()
    return {
        "draw": draw,
        "stage": stage,
        "index": index,
        "path": str(path),
        "file": path.name,
        "available": True,
        "encoding": "jpeg-lossy" if suffix in (".jpg", ".jpeg") else "dds",
        "dimensions": dimensions(path),
        "bytes": path.stat().st_size,
        "sha256": sha256(path),
    }


def main() -> int:
    output = {
        "schema": "hoshader.wuwa.p0-reference.v1",
        "status": "approximate-only",
        "scope": "P0 draw197 resource snapshots and seven material identity mapping",
        "build": "3.8.0-resource3.8.12",
        "consumer": {"draw": 197, "vs": "1bf99472af1427ba", "ps": "5da634325e406e1a"},
        "slots": [{"name": name, "fullbodyDraw": full, "closeupDraw": close, "ps": ps} for name, (full, close, ps) in SLOTS.items()],
        "captures": {},
        "limitations": [
            "FrameAnalysis exports the primary consumer inputs as JPEG snapshots; they are not lossless float MRTs.",
            "No file matching draw197-o0 was found in the inspected capture; final consumer output is unavailable here.",
            "Closeup material parity remains unknown until matching consumer shader code is recovered.",
        ],
    }
    for name, capture in CAPTURES.items():
        output["captures"][name] = {"folder": str(capture), "resources": [resource(capture, "t", i) for i in (1, 2, 6, 8)]}
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(output, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"wrote {OUT}")


if __name__ == "__main__":
    main()
