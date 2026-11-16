"""Build the exact material subset used by the Endministrator overview_03 root.

The output is an offline binding contract. It deliberately refuses to replace a
VFXRefract material with the VFXBase shader family and keeps duplicate material
slots as authored. The Unity importer consumes the two family contracts later.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path

ROOT_NAME = "P_fxui_endminm003_overview_03"
ROOT_ID = "CAB-5eb203587bcaa0328a08de4960faeb59:6277198576094749248"
REFRACT = "HGRP/Effect/VFXRefract"
VFX = "HGRP/Effect/VFXBaseV2"


def read(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def main() -> None:
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--source", type=Path, required=True)
    ap.add_argument("--vfx", type=Path, required=True)
    ap.add_argument("--refract", type=Path, required=True)
    ap.add_argument("--output", type=Path, required=True)
    args = ap.parse_args()
    if args.output.exists():
        raise SystemExit("preserve existing output; choose a new path")
    source = read(args.source)
    vfx = read(args.vfx)
    refract = read(args.refract)
    if source.get("schema") != "endfield-endministrator-native-effect-sources-v1":
        raise ValueError("source reconstruction schema")
    root = next((r for r in source["roots"] if r["identity"] == ROOT_ID and r["name"] == ROOT_NAME), None)
    if root is None:
        raise ValueError("exact overview_03 root is missing")
    components = [c for c in source["components"] if c["root"] == ROOT_ID]
    renderers = [c for c in components if c["type"] == "ParticleSystemRenderer"]
    if len(renderers) != 6:
        raise ValueError(f"expected six source renderers, got {len(renderers)}")
    identities: list[str] = []
    slots = []
    for renderer in renderers:
        for pointer in renderer.get("pointerTokens", []):
            if pointer["path"].startswith(".m_Materials["):
                identities.append(pointer["targetIdentity"])
                slots.append({"renderer": renderer["identity"], "path": renderer["path"],
                              "slot": pointer["path"], "identity": pointer["targetIdentity"]})
    if len(identities) != 7:
        raise ValueError("overview_03 must have seven authored material slots")
    if len(set(identities)) != 6:
        raise ValueError("overview_03 material identities unexpectedly changed; one authored two-slot renderer should alias")
    vfx_by_id = {m["identity"]: m for m in vfx.get("materials", [])}
    ref_by_id = {m["identity"]: m for m in refract.get("materials", [])}
    materials = []
    for identity in identities:
        if identity in ref_by_id:
            material = ref_by_id[identity]
            if material.get("shader") != REFRACT:
                raise ValueError("Refract material shader family drifted: " + identity)
            family = "VFXRefract"
        elif identity in vfx_by_id:
            material = vfx_by_id[identity]
            if material.get("shader") != VFX or not material.get("supported"):
                raise ValueError("VFX material is withheld or shader family drifted: " + identity)
            family = "VFXBaseV2"
        else:
            raise ValueError("renderer material has no exact family contract: " + identity)
        materials.append({"identity": identity, "name": material.get("name"),
                          "shader": material.get("shader"), "family": family,
                          "contract": "vfx" if family == "VFXBaseV2" else "refract"})
    if sum(m["family"] == "VFXRefract" for m in materials) != 1:
        raise ValueError("overview_03 must retain exactly one Refract leaf")
    document = {
        "schema": "endfield-endministrator-overview03-material-closure-v1",
        "root": {"name": ROOT_NAME, "identity": ROOT_ID},
        "source": {"path": str(args.source.resolve()), "sha256": sha(args.source)},
        "vfxContract": {"path": str(args.vfx.resolve()), "sha256": sha(args.vfx)},
        "refractContract": {"path": str(args.refract.resolve()), "sha256": sha(args.refract)},
        "materials": materials,
        "slots": slots,
        "boundary": "Exact six ParticleSystemRenderer material bindings (seven slots, with one authored duplicate) for overview_03. This is not an import or render parity claim.",
    }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(document, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"output": str(args.output.resolve()), "materials": len(materials),
                      "refract": sum(m["family"] == "VFXRefract" for m in materials)}))


if __name__ == "__main__":
    main()
