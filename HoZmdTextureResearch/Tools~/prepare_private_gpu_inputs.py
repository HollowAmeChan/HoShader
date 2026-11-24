#!/usr/bin/env python3
"""Convert verified private grayscale16 detail studies to linear RGBA8 GPU probes."""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path
import numpy as np
from PIL import Image

PACKAGE = Path(__file__).resolve().parent.parent
PRIVATE_ROOT = (PACKAGE.parent / "Tests~/HoZmdTextureResearch/PrivateDerivatives").resolve()
def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()
def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--studies", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True, help="new directory below Tests~/HoZmdTextureResearch/PrivateDerivatives")
    args = parser.parse_args()
    source, output = args.studies.resolve(), args.output.resolve()
    if PRIVATE_ROOT not in source.parents or PRIVATE_ROOT not in output.parents:
        raise ValueError("Private study inputs and probes must stay outside UPM under PrivateDerivatives.")
    if output.exists(): raise FileExistsError("Preserve existing evidence: " + str(output))
    report = json.loads((source / "weave-studies-report.json").read_text())
    if report["status"] != "PASS" or not report["privateOnly"]: raise ValueError("Unverified study report.")
    output.mkdir(parents=True)
    records = []
    for entry in report["studies"]:
        metadata = json.loads((source / entry["metadata"]).read_text())
        tile = source / Path(entry["metadata"]).parent / metadata["outputs"]["tile"]["path"]
        if not metadata["privateOnly"] or sha(tile) != entry["tileSha256"]:
            raise ValueError("Study tile identity drift: " + str(tile))
        data = np.asarray(Image.open(tile), dtype=np.float64) / 65535.0
        roughness = 1.0 - np.clip(0.5 + 0.15 * (data - 0.5) * 2.0, 0, 1)
        pixels = np.full((*data.shape, 4), 255, dtype=np.uint8)
        pixels[:, :, 0] = np.rint(roughness * 255.0).astype(np.uint8)
        path = output / (entry["studyId"] + ".png")
        Image.fromarray(pixels).save(path)
        records.append({"source": str(tile), "sourceSha256": sha(tile),
                        "renderInput": path.name, "sha256": sha(path)})
    result = {"schema": "hozmd-private-gpu-input-v1", "privateOnly": True, "maps": records,
              "formula": "R = 1 - saturate(0.5 + 0.15 * (D - 0.5) * 2); G=B=A=1",
              "format": "RGBA8 preview conversion from 16-bit study; linear; mipmaps regenerated for this test"}
    (output / "inputs.json").write_text(json.dumps(result, indent=2), encoding="utf-8")
    print(json.dumps({"status": "PASS", "probes": len(records), "output": str(output)}, indent=2))
    return 0
if __name__ == "__main__":
    raise SystemExit(main())
