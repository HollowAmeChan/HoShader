#!/usr/bin/env python3
"""Reconstruct a private RGB normal painting brush from a verified BC5 RG crop.

This preserves R/G and reconstructs positive Z before quantization. It does not
make a character atlas patch seamless or turn it into a redistributable asset.
"""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path
import numpy as np
from PIL import Image

PRIVATE = (Path(__file__).resolve().parent.parent.parent / "Tests~/HoZmdTextureResearch").resolve()
def sha(p: Path) -> str:
    return hashlib.sha256(p.read_bytes()).hexdigest()
def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--sample", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    source, output = args.sample.resolve(), args.output.resolve()
    if PRIVATE / "ReferenceCrops" not in source.parents or PRIVATE / "PrivateDerivatives" not in output.parents:
        raise ValueError("Keep reference input and private derivative outside UPM.")
    if output.exists(): raise FileExistsError("Preserve previous evidence: " + str(output))
    metadata = json.loads((source / "sample.json").read_text(encoding="utf-8"))
    desc = metadata["maps"]["_BumpMap"]
    if desc["format"] != "BC5" or desc["srgb"] or not metadata["privateOnly"]:
        raise ValueError("Expected a verified private linear BC5 normal crop.")
    image = source / desc["output"]
    if sha(image) != desc["outputSha256"]: raise ValueError("Normal crop identity drift.")
    pixels = np.asarray(Image.open(image).convert("RGBA")).copy()
    xy = pixels[:, :, :2].astype(np.float64) / 255.0 * 2 - 1
    z = np.sqrt(np.clip(1 - np.sum(xy * xy, axis=2), 0, 1))
    result = pixels.copy()
    result[:, :, 2] = np.rint((z * 0.5 + 0.5) * 255).astype(np.uint8)
    result[:, :, 3] = 255
    output.mkdir(parents=True)
    path = output / "NormalPainting_linearRGB.png"
    Image.fromarray(result).save(path)
    assert np.array_equal(result[:, :, :2], pixels[:, :, :2])
    assert sha(image) == desc["outputSha256"]
    record = {
        "schema": "hozmd-private-normal-brush-v1", "privateOnly": True, "mayRedistribute": False,
        "sourceSample": str(source), "sourceMetadataSha256": sha(source / "sample.json"),
        "sourceNormalCropSha256": sha(image), "sourceTexture": desc["textureName"],
        "sourceBuild": desc["sourceBuild"], "uvRect": metadata["uvRect"],
        "output": path.name, "outputSha256": sha(path),
        "processing": "Keep BC5 R/G unchanged; XY=RG*2-1; Z=sqrt(saturate(1-dot(XY,XY))); encode RGB to 0..1; alpha=1",
        "srgb": False, "tileable": False, "rgByteEquality": True,
        "note": "Linear positive-Z tangent normal painting reference. Not a height map, not a seamless tile, not original BC bytes."
    }
    (output / "normal-brush.json").write_text(json.dumps(record, indent=2), encoding="utf-8")
    print(json.dumps({"status": "PASS", "output": str(path), "rgByteEquality": True}, indent=2))
    return 0
if __name__ == "__main__":
    raise SystemExit(main())
