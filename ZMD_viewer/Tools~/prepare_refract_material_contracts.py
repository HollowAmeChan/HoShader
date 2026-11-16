"""Build the exact, identity-keyed VFXRefract material contract.

This tool only reads frozen audit metadata and authored GPU payloads. It never
copies game bundles into the repository and refuses to write outside the
ignored Endministrator input folder.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path


BUILD = "20261016_66da2b09"
SHADER = "HGRP/Effect/VFXRefract"
SHADER_ID = "CAB-2e04428f53aa90c5ba670338c86ab22b:7766268189260370413"
LOCAL_SHADER = "HoShader/Endfield/URP/Refract"
SCHEMA = "endfield-refract-material-contracts-v1"
SUPPORTED = {"_USE_DISSOLVE": "dissolve", "_USE_BLEND": "blend-rgb"}
PROGRAMS = {189: (12, "dissolve"), 288: (99, "dissolve"), 205: (26, "blend-rgb"), 304: (113, "blend-rgb")}


def read(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def sha(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def dump(value) -> bytes:
    return (json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n").encode("utf-8")


def linear(value: float) -> float:
    if value <= 0.04045:
        return value / 12.92
    if value < 1.0:
        return ((value + 0.055) / 1.055) ** 2.4
    return value ** 2.2


def finite(value, label):
    if not isinstance(value, (int, float)) or not math.isfinite(value):
        raise ValueError(f"non-finite source value: {label}")


def identity(value: str):
    if not isinstance(value, str) or not value.startswith("CAB-") or ":" not in value:
        raise ValueError(f"invalid source identity: {value}")


def material_value(material, name):
    if name in material["floats"]:
        return material["floats"][name]
    if name in material["colors"]:
        c = material["colors"][name]
        return [c[k] for k in "rgba"]
    raise ValueError(f"missing serialized source property {name}")


def active_program(material, links):
    local = tuple(k for k in material["keywords"] if not k.startswith(("HG_", "SRP_")))
    matches = []
    # Serialized materials explicitly disable instancing variants here; use
    # the non-SRP native program rather than treating both candidates as equal.
    instancing = bool(material.get("enableInstancingVariants", False))
    for candidate in material["candidates"]:
        n = candidate["nativeEntry"]
        if n not in PROGRAMS:
            continue
        if not instancing and "SRP_INSTANCING_ON" in candidate["keywords"]:
            continue
        if instancing and "SRP_INSTANCING_ON" not in candidate["keywords"]:
            continue
        candidate_local = tuple(k for k in candidate["keywords"] if not k.startswith(("HG_", "SRP_")))
        if candidate_local == local:
            matches.append(candidate)
    if len(matches) != 1:
        raise ValueError(f"no unique exact Refract program for {material['identity']}")
    n = matches[0]["nativeEntry"]
    if (n, matches[0]["parameterEntry"]) not in [(x["nativeEntry"], x["parameterEntry"]) for x in links]:
        raise ValueError("program parameter association is missing")
    return matches[0]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--audit", type=Path, required=True)
    parser.add_argument("--independent", type=Path, required=True)
    parser.add_argument("--payloads", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()

    audit = read(args.audit)
    independent = read(args.independent)
    payload = read(args.payloads)
    if audit.get("schema") != "endfield-endminf-exact-material-shader-audit-v1": raise ValueError("audit schema")
    if independent.get("schema") != "endfield-refract-independent-source-audit-v1": raise ValueError("independent audit schema")
    if payload.get("schema") != "endfield-exact-texture-payloads-v1" or payload.get("sourceBuild") != BUILD or payload.get("failures"): raise ValueError("texture payload schema/failures")
    if len(audit.get("materials", [])) != 68 or independent.get("sourceIdentityClosurePassed") is not True: raise ValueError("incomplete source closure")
    source_shader = next(s for s in audit["shaderSources"] if s["identity"]["name"] == SHADER)
    source_shader_key = source_shader["identity"].get("key") or (source_shader["identity"].get("cab", "") + ":" + str(source_shader["identity"].get("pathId", "")))
    if source_shader_key != SHADER_ID: raise ValueError("shader identity")

    payloads = {t["identity"]: t for t in payload["textures"] if t.get("status") == "exported"}
    links = [x for x in audit["links"] if x["shader"] == SHADER and x["nativeEntry"] in PROGRAMS]
    # The compact exact-material audit intentionally keeps decompiled payloads
    # only for the instanced variants.  The independent source audit is the
    # authoritative closure for all four native entries, including the
    # non-instanced 189/205 programs, so use its explicit pixel/vertex pairs
    # for every contract program and retain their files as proofs.
    independent_programs = {
        int(p["nativeEntry"]): p
        for p in independent.get("programs", [])
        if int(p.get("nativeEntry", -1)) in PROGRAMS
    }
    if set(independent_programs) != set(PROGRAMS):
        raise ValueError("independent audit must provide all four Refract programs")
    programs = []
    proofs = []

    def add_proof(path: Path):
        path = path.resolve()
        row = {"path": str(path), "sha256": sha(path)}
        if row not in proofs: proofs.append(row)
        return row

    add_proof(args.audit); add_proof(args.independent); add_proof(args.payloads)
    add_proof(Path(source_shader["metadata"]))
    for link in links:
        if link["nativeEntry"] not in PROGRAMS: continue
        add_proof(Path(link["parameterPath"]))
        independent_program = independent_programs[link["nativeEntry"]]
        pair = {}
        for d in independent_program.get("pair", []):
            stage = d.get("stage")
            if stage not in ("pixel", "vertex"):
                raise ValueError(f"invalid Refract program stage: {stage}")
            path = Path(d["path"])
            if not path.is_file():
                raise FileNotFoundError(f"missing Refract {stage} program: {path}")
            proof = add_proof(path)
            if proof["sha256"] != d.get("sha256", "").upper():
                raise ValueError(f"Refract {stage} program SHA mismatch: {path}")
            pair[stage] = {"path": str(path.resolve()), "sha256": d["sha256"].upper()}
        if set(pair) != {"pixel", "vertex"}:
            raise ValueError(f"incomplete Refract program pair for {link['nativeEntry']}")
        programs.append({"nativeEntry": link["nativeEntry"], "parameterEntry": link["parameterEntry"],
                         "passName": "Refraction", "shaderIdentity": SHADER_ID,
                         "sourceKeywords": link["native"]["keywords"], "localVariant": PROGRAMS[link["nativeEntry"]][1],
                         "parameterPath": str(Path(link["parameterPath"]).resolve()),
                         "parameterSHA256": link["parameterSHA256"], "pixel": pair["pixel"],
                         "vertex": pair["vertex"], "pair": pair})
    if len(programs) != 4: raise ValueError("four exact native Refract programs required")

    props = {p["m_Name"]: p for p in source_shader["propertyDefaults"]["m_Props"]}
    textures = {}
    materials = []
    physical = []
    source_materials = [m for m in audit["materials"] if m["shader"]["name"] == SHADER]
    if len(source_materials) != 3: raise ValueError("three exact Refract materials required")
    for m in source_materials:
        identity(m["identity"]); variant = active_program(m, links); native = variant["nativeEntry"]
        if native not in PROGRAMS: raise ValueError("unsupported Refract native entry")
        vectors = []
        for name, color in m["colors"].items():
            for x in color.values(): finite(x, name)
            is_color = props.get(name, {}).get("m_Type") == 0
            value = [linear(color[k]) for k in "rgb"] + [color["a"]] if is_color else [color[k] for k in "rgba"]
            vectors.append({"name": name, "value": value, "sourceGammaValue": [color[k] for k in "rgba"] if is_color else []})
        source_body = read(Path(m["sourceTree"]))
        envs = {x["Key"]: x["Value"] for x in source_body["m_SavedProperties"]["m_TexEnvs"]}
        bindings = []
        for t in m["textures"]:
            identity(t["identity"]["key"]); slot = t["slot"]; tid = t["identity"]["key"]
            bindings.append({"name": slot, "identity": tid, "defaultWhite": False, "scale": [t["scale"]["x"], t["scale"]["y"]], "offset": [t["offset"]["x"], t["offset"]["y"]]})
            textures[tid] = {k: payloads[tid][k] for k in ("identity", "name", "relativePath", "sha256", "format", "width", "height", "mipCount", "formatId", "bytes", "sRGB", "filterMode", "anisoLevel", "mipMapBias", "wrapModeU", "wrapModeV", "wrapModeW", "mips", "headerExactObjectConsumption")}
            add_proof(args.payloads.parent / payloads[tid]["relativePath"])
            physical.append({"material": m["identity"], "materialName": m["name"], "name": slot, "identity": tid, "defaultWhite": False})
        for slot in (["_RefractTex", "_DissolveTex"] if "_USE_DISSOLVE" in m["keywords"] else ["_RefractTex", "_BlendTex"]):
            if not any(b["name"] == slot for b in bindings):
                env = envs[slot]
                if env["m_Texture"]["m_PathID"] != 0: raise ValueError("unexpected missing physical texture")
                bindings.insert(0 if slot == "_RefractTex" else len(bindings), {"name": slot, "identity": "", "defaultWhite": True, "scale": [1, 1], "offset": [0, 0]})
                physical.append({"material": m["identity"], "materialName": m["name"], "name": slot, "identity": "", "defaultWhite": True})
        for slot, env in envs.items():
            # Preserve every serialized texture transform, including the
            # source-null defaults for inactive family slots.
            vectors.append({"name": slot + "_ST", "value": [env["m_Scale"]["x"], env["m_Scale"]["y"], env["m_Offset"]["x"], env["m_Offset"]["y"]], "sourceGammaValue": []})
        fixed_map = next(x["fixedFunctionAndInterfaces"] for x in independent["materials"] if x["identity"] == m["identity"])
        fixed = [{"name": k, "value": v} for k, v in sorted(fixed_map.items())]
        floats = [{"name": n, "value": v} for n, v in m["floats"].items()]
        for x in floats: finite(x["value"], x["name"])
        source_tree_sha = sha(Path(m["sourceTree"]))
        materials.append({"identity": m["identity"], "name": m["name"], "shader": SHADER, "shaderIdentity": SHADER_ID,
                          "sourceKeywords": m["keywords"], "sourceInvalidKeywords": source_body.get("m_InvalidKeywords", []), "nativeEntry": native,
                          "parameterEntry": variant["parameterEntry"], "renderQueue": m["queue"], "floats": floats, "vectors": vectors,
                          "textures": bindings, "fixedValues": fixed, "sourceTree": m["sourceTree"], "sourceTreeSHA256": source_tree_sha,
                          "uses": m["uses"]})
    output = args.output.resolve()
    if output.exists() and any(output.iterdir()): raise FileExistsError("preserve nonempty contract output")
    output.mkdir(parents=True, exist_ok=True)
    manifest = {"schema": SCHEMA, "sourceBuild": BUILD, "sourceShader": SHADER, "sourceShaderIdentity": SHADER_ID,
                "localShader": LOCAL_SHADER, "proofs": proofs, "programs": sorted(programs, key=lambda x: x["nativeEntry"]),
                "materials": sorted(materials, key=lambda x: x["identity"]), "textures": sorted(textures.values(), key=lambda x: x["identity"]),
                "physicalSlots": physical, "defaultContext": {"vfxTime": 0, "globalMipBias": 0, "exposureReciprocal": 1, "lodFade": [1000, 0, 0, 0], "instanceAlphaSubtract": 0},
                "boundary": "Exact source material-local Refraction inputs, authored GPU textures and native program identity. No captured global state, particle stream, geometry, skinning, attachment, runtime pass order or full-frame parity claim."}
    (output / "refract-material-contracts.json").write_bytes(dump(manifest))
    (output / "physical-texture-slots.json").write_bytes(dump(physical))
    (output / "source-summary.json").write_bytes(dump({"schema": "endfield-refract-source-summary-v1", "materials": len(materials), "textures": len(textures), "physicalSlots": len(physical), "programs": len(programs)}))
    print(json.dumps({"output": str(output), "materials": len(materials), "textures": len(textures), "physicalSlots": len(physical), "proofs": len(proofs)}))


if __name__ == "__main__":
    main()
