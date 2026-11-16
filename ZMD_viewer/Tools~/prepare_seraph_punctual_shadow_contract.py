"""Recover Seraph's actual spot shadow records from the captured t2 resource.

Supplement to prepare_seraph_render_contract.py. Native buffer indices are
frame-local and are never assigned as persistent light identities/slices here.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import shutil
import struct


def digest(raw: bytes):
    return hashlib.sha256(raw).hexdigest().upper()


def read(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def proof(path: Path):
    raw = path.read_bytes()
    return {"path": str(path.resolve()), "bytes": len(raw), "sha256": digest(raw)}


def new_output(path: Path, parent: Path):
    candidate = path.absolute()
    for ancestor in [candidate, *candidate.parents]:
        if ancestor.exists() and (ancestor.is_symlink() or ancestor.is_junction()):
            raise ValueError("Refusing linked output ancestor: " + str(ancestor))
    candidate, parent = candidate.resolve(), parent.resolve()
    if candidate == parent or not candidate.is_relative_to(parent):
        raise ValueError("Output escaped its explicit evidence root")
    if candidate.exists():
        raise FileExistsError("Preserve existing evidence: " + str(candidate))
    return candidate


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--contract-root", type=Path, required=True)
    p.add_argument("--output", type=Path, required=True)
    p.add_argument("--stage-to", type=Path)
    a = p.parse_args()
    repo = Path(__file__).resolve().parents[2]
    work = Path("D:/ZMD_unpack/work/seraph_20261116")
    manifest_path = a.contract_root / "render-contract.json"
    manifest = read(manifest_path)
    if manifest["schema"] != "endfield-seraph-captured-render-contract-v1" or manifest["characterId"] != "chr_0011_seraph":
        raise ValueError("Require the verified Seraph render contract")
    output = new_output(a.output, work)
    stage = new_output(a.stage_to, repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Seraph") if a.stage_to else None
    hlsl = work / "native-silk.pixel.exact-symbols.hlsl"
    source = hlsl.read_text(encoding="utf-8-sig")
    if "(asuint(_6230) * 96u) + asuint(_PunctualShadowBufferParams).x" not in source:
        raise ValueError("Exact original 96-byte pointer equation is missing")
    output.mkdir(parents=True)
    reports = []
    for number, capture in enumerate(manifest["captures"], 1):
        original = Path(capture["log"]["path"]).parent
        cb_ref, = [x for x in capture["assets"] if x["asset"] == f"capture{number}/silk-ps-b5.bytes"]
        cb = (a.contract_root / cb_ref["asset"]).read_bytes()
        if digest(cb) != cb_ref["sha256"]:
            raise ValueError("Original ShadowData window changed")
        base, next_base, _, _ = struct.unpack_from("<4I", cb, 65 * 16)
        bound, = original.glob(f'{capture["event"]:06d}-ps-t2=*.buf')
        raw = bound.read_bytes()
        if len(raw) % 4:
            raise ValueError("Punctual typed buffer has incomplete words")
        records = []
        for light in capture["punctual"]["lights"]:
            # Spot = 0; the spot branch converts the float shadow index to int.
            kind = light["records"][0]["float32"][3]
            if kind != 0:
                if kind != 1:
                    raise ValueError("Unknown native light kind")
                # All six point-face indices are authored 1023 (unshadowed) in
                # these frames. Do not read their packed words as float indices.
                first = light["records"][2]["uint32"][3]
                second = light["records"][3]["uint32"][0]
                if any(((word >> shift) & 1023) != 1023 for word in (first, second) for shift in (0, 10, 20)):
                    raise ValueError("A newly shadowed point light requires its six-face contract")
                continue
            index = light["records"][3]["float32"][0]
            if index < 0:
                continue
            if int(index) != index:
                raise ValueError("Nonintegral original spot shadow index")
            at = base + int(index) * 96
            record = raw[at:at + 96]
            if len(record) != 96:
                raise ValueError("Spot record lies outside its captured t2 buffer")
            floats = struct.unpack("<24f", record)
            if any(not (-float("inf") < x < float("inf")) for x in floats):
                raise ValueError("Nonfinite spot shadow matrix/bias/tile")
            name = f"capture{number}/spot-native{light['nativeBufferIndex']}-shadow{int(index)}.bytes"
            path = output / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(record)
            records.append({"nativeBufferIndex": light["nativeBufferIndex"], "nprKindUInt32": light["nprKindUInt32"],
                "originalShadowIndex": int(index), "byteOffset": at, "sourceBaseByteOffset": base,
                "asset": {"asset": name, "bytes": len(record), "sha256": digest(record)},
                "columns": [list(floats[i * 4:i * 4 + 4]) for i in range(4)],
                "biasAndFade": list(floats[16:20]), "tileMinMax": list(floats[20:24])})
        if len(records) != 1 or records[0]["originalShadowIndex"] != 944 or records[0]["nprKindUInt32"] != 3:
            raise ValueError("Expected one actual shadow-dependent Rim spot in each Seraph frame")
        reports.append({"captureNumber": number, "capture": capture["capture"], "event": capture["event"],
            "sourceT2": proof(bound), "sourceShadowData": cb_ref, "sourceBufferParamsUInt32": [base, next_base, 0, 0],
            "records": records})
    final = {"schema": "endfield-seraph-punctual-shadow-contract-v1", "characterId": "chr_0011_seraph",
        "extractor": proof(Path(__file__)), "renderContract": proof(manifest_path), "exactConsumer": proof(hlsl),
        "captures": reports,
        "boundary": "Exact captured source t2 record bytes and native 96-byte offset equation. nativeBufferIndex is frame-local; persistent source identity, follower mapping and stable preview slice assignment are separate. No Endministrator shadow records or caster exclusions are reused."}
    (output / "punctual-shadow-contract.json").write_text(json.dumps(final, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    if stage:
        shutil.copytree(output, stage)
    print(json.dumps({"output": str(output), "stage": str(stage) if stage else None, "captures": reports}, ensure_ascii=False))


if __name__ == "__main__":
    main()
