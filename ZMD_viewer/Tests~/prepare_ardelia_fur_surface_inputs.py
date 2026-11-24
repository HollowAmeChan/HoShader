#!/usr/bin/env python3
"""Stage hash-locked Ardelia surface CB windows in the sole original Viewer.

The absolute VFX clock is a captured phase, not an animation-relative offset.
No Unity process, rendering or source asset modification is performed.
"""
import argparse
import hashlib
import json
from pathlib import Path
import struct

from ardelia_fur_sampler_residency_audit import CAPTURE_ROOT, PS, command, cbuffer_window

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / "Tests~/ZMD_viewer/UnityProject"
LOCKS = (
    ("025910", 114, "52b0c5c3e93b2ec4ed451ad15a9e1d6e3da47e618d3bb3a96484598c6250518d", 368.7240295410156),
    ("025956", 110, "7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6", 390.3583984375),
    ("030028", 114, "cf9a3f3ab0d9b0acd90fbd6badee39a40b13e7e3c9dc8e3dca5e51e60cb3b6cc", 403.0835266113281),
)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture-root", type=Path, default=CAPTURE_ROOT)
    args = parser.parse_args()
    actor = PROJECT / "Assets/EndfieldLocal/Ardelia"
    output = actor / "OriginalSurfaceInputs"
    rows = []
    windows = []
    for index, (stamp, event, expected, time) in enumerate(LOCKS, 1):
        candidates = list(args.capture_root.glob(f"FrameAnalysis-2026-11-16-{stamp}-*"))
        if len(candidates) != 1:
            raise ValueError(f"Require unique original capture {stamp}")
        capture = candidates[0]
        log = (capture / "log.txt").read_text(encoding="utf-8-sig").splitlines()
        _, shader = command(log, event, "PSSetShader")
        if not shader[0].endswith("hash=" + PS):
            raise ValueError("Captured Fur draw pixel shader changed")
        evidence = cbuffer_window(capture, event, log)
        raw = Path(evidence["resolvedPoolPath"]).read_bytes()
        offset, length = evidence["windowByteOffset"], evidence["windowBytes"]
        window = raw[offset:offset + length]
        bias, vfx_time = struct.unpack_from("<f", window, 26 * 16)[0], struct.unpack_from("<f", window, 105 * 16 + 12)[0]
        if offset != 66048 or length != 3328 or sha(window) != expected or bias != -1 or vfx_time != time:
            raise ValueError("Captured surface window or its scalar inputs changed")
        name = f"cb1-{stamp}.bytes"
        windows.append((name, window))
        rows.append({"index": index, "stamp": stamp, "event": event, "window": name,
                     "sha256": expected, "mipBias": bias, "vfxTime": vfx_time,
                     "sourcePool": evidence["physicalPool"], "byteOffset": offset, "bytes": length,
                     "bindingLogLine": evidence["bindingLogLine"], "capture": str(capture)})
    document = {"schema": "endfield-ardelia-fur-surface-inputs-v1", "sourceBuild": "20261016_66da2b09",
                "characterId": "chr_0025_ardelia", "material": "M_actor_ardelia_fur_02", "selectedCapture": 2,
                "runtimePS": PS, "sourcePS": "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9",
                "materialManifestSHA256": sha((actor / "material_properties.json").read_bytes()),
                "textureManifestSHA256": sha((actor / "OriginalTextures/unity_texture_payloads.json").read_bytes()),
                "scope": "Original CB1 windows and fixed captured surface phase only. Native illumination, camera, role/Rim shadows, Outline and full-frame parity are not supplied. No animation-relative clock origin was recovered.",
                "captures": rows}
    output.mkdir(parents=True, exist_ok=True)
    for name, window in windows:
        (output / name).write_bytes(window)
    (output / "surface-inputs.json").write_text(json.dumps(document, indent=2, ensure_ascii=False), encoding="utf-8")
    print(json.dumps({"passed": True, "output": str(output), "windows": len(rows), "selectedCapture": 2,
                      "mipBias": rows[1]["mipBias"], "vfxTime": rows[1]["vfxTime"]}))


if __name__ == "__main__":
    main()
