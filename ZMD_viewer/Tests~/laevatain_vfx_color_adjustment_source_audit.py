#!/usr/bin/env python3
"""Audit Laevatain Cloth03's live post-lighting color adjustment, offline only.

Reads existing source material, original DXBC, three captured bindings and exact
mesh indices. No Unity, GPU, texture replay, full-PS or final-image assertion.
Only writes the sole validation project's TestResults directory.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import command, need, one, proof
from fur_instruction_oracle import disassemble, source_slice

REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "Tests~/ZMD_viewer/UnityProject"
SOURCE = Path("D:/ZMD_unpack/work/laevatain_20261118")
CAPTURES = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
INDEX = Path("D:/ZMD_unpack/work/live_capture_20261114/capture-shader-identity-20261115/original-shader-fnv64-index.json")
PS, VS = "168c2bd7f2a0ccdb", "1479b2b594b9c91a"
PS_SHA = "135b25965ed786752775596a86f4069f58942eae340be4d143d291eea9429680"
DTO_SHA = "25d023788bee8f6042a02adf5bed66cbea38cf710eaab6595f3b72ecab84babf"
CB_SHA = "115af0699656f84d89d6921ad47e953e77db1d37016678011d1b37511002c3ea"
INDEX_SHA = "7167db5e079381d79d27b39a9469fb2f7bc64c38f656e876647bece0dfab02c8"
MATERIAL, MESH = "M_actor_laevat_cloth_03", "S_actor_laevat_cloth_03_lod0"


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def f32(value):
    return struct.unpack("<f", struct.pack("<f", value))[0]


def fnv0(raw):
    value = 0
    for byte in raw:
        value = ((value * 0x100000001B3) ^ byte) & 0xFFFFFFFFFFFFFFFF
    return f"{value:016x}"


def program():
    runtime = one((x for x in read(INDEX) if x["runtimeHash"] == PS), "Original PS identity is not unique")
    path = Path(runtime["path"])
    need(sha(path.read_bytes()) == PS_SHA and fnv0(path.read_bytes()) == PS, "Original PS identity changed")
    links = read(LINKS)
    link = one((x for x in links["links"] if x["shader"] == "HGRP/CharacterNPR" and x["nativeEntry"] == 675), "Native675 missing")
    need(link["parameterEntry"] == 117 and link["passName"] == "ForwardLit", "Selected native program changed")
    pixel = one((x for x in link["dxbc"] if x["stage"] == "pixel"), "Selected PS missing")
    vertex = one((x for x in link["dxbc"] if x["stage"] == "vertex"), "Selected VS missing")
    need(pixel["sha256"].lower() == PS_SHA and fnv0(Path(vertex["path"]).read_bytes()) == VS, "Captured shader pair differs")
    reflection = one((x for x in links["reflections"] if x["shader"] == link["shader"] and x["entry"] == 117), "Reflection117 missing")
    asm = disassemble(path, PS_SHA, 0x80)
    slices = {
        "gateAndAdjustment": source_slice(asm, "lt r1.x, l(0x3f000000), cb6[3].x", "mad r16.xyz, r3.xyzx, cb6[4].yyyy, r1.xyzx"),
        "arithmeticInterior": source_slice(asm, "dp3 r1.x, r16.xyzx, l(0x3e59c6ed, 0x3f371437, 0x3d93d07d, 0x00000000)", "mad r16.xyz, r3.xyzx, cb6[4].yyyy, r1.xyzx"),
        "viewNormalDot": source_slice(asm, "dp3 r13.w, r2.xyzx, r12.yzwy", "dp3 r13.w, r2.xyzx, r12.yzwy"),
        "exposureAndAlpha": source_slice(asm, "mul r1.xyz, r16.xyzx, cb1[27].yyyy", "movc o0.w, r2.w, r5.w, l(0x3f800000)"),
    }
    need(slices["arithmeticInterior"]["instructionCount"] == 20, "Source arithmetic cutpoint changed")
    start = slices["viewNormalDot"]["lastDisassemblyLine"]
    end = slices["gateAndAdjustment"]["firstDisassemblyLine"] - 1
    writes = [s.strip() for s in asm[start:end] if re.match(r"\s*\w+\s+r13\.[xyzw]*w[xyzw]*,", s)]
    need(not writes, "NoV register overwritten before adjustment")
    return {"runtimePS": PS, "runtimeVS": VS, "originalPS": proof(path), "link": link,
            "reflectionSHA256": reflection["sha256"], "sourceSlices": slices,
            "reflectionBoundary": "Reflection117 omits adjustment field names; selected program instructions and physical captured rows are authoritative. Common CharacterNPR symbol layout and source DTO identify those rows.",
            "normalView": "Signed source1611 dp3(view r2.xyz, shading-normal r12.yzw), unchanged until this tail; saturated only inside the tail. Weather/normal construction before this cutpoint is outside this audit."}, asm


def captured_cb(cap, lines, event, floats):
    line, block = command(lines, event, "PSSetConstantBuffers1", 6)
    need(len(block) == 2, "Unexpected CB binding shape")
    match = re.fullmatch(r"\s+6: resource=(0x[\da-fA-F]+) hash=([\da-f]{8}) first_constant=(\d+) num_constants=(\d+)", block[1])
    need(match is not None, "Physical material subrange unavailable")
    handle, hash32, first, count = match.groups()
    offset, size = int(first) * 16, int(count) * 16
    path = one(cap.glob(f"{event:06d}-ps-cb6={hash32}-vs={VS}-ps={PS}.buf"), "Physical material pool missing")
    raw = path.read_bytes()[offset:offset + size]
    need((offset, size, sha(raw)) == (3639552, 512, CB_SHA), "Captured CB window changed")
    rows = {str(i): list(struct.unpack_from("<4f", raw, i * 16)) for i in (3, 4, 8, 9)}
    fields = {"_EnableVFXColorAdjustment": (3, 0), "_ColorAdjustmentBrightness": (3, 1),
              "_ColorAdjustmentSaturation": (3, 2), "_ColorAdjustmentContrast": (3, 3),
              "_ColorAdjustmentRimWidth": (4, 0), "_ColorAdjustmentRimIntensity": (4, 1)}
    for name, (row, component) in fields.items():
        need(rows[str(row)][component] == f32(floats[name]), "Captured/source scalar differs: " + name)
    need(rows["3"][0] > .5 and rows["4"][1] > 0 and any(c > 0 for c in rows["9"][:3]), "Candidate is dormant")
    need(rows["8"] == [1, 1, 1, 0], "Captured replacement blend changed")
    return {"bindingLogLine": line, "resource": handle, "resourceHash": hash32,
            "firstConstant": int(first), "numConstants": int(count), "byteOffset": offset,
            "byteLength": size, "sha256": sha(raw), "physicalPool": proof(path), "selectedFloat4Rows": rows,
            "fieldLocations": {name: {"row": row, "component": component, "byteOffset": row * 16 + component * 4}
                               for name, (row, component) in fields.items()}}


def run(output):
    material_file = SOURCE / "original-textures/unity_material_inputs.json"
    need(sha(material_file.read_bytes()) == DTO_SHA, "Source material DTO changed")
    material = one((m for m in read(material_file)["materials"] if m["name"] == MATERIAL), "Source material missing")
    floats = {x["name"]: x["value"] for x in material["floats"]}
    need(floats["_EnableVFXColorAdjustment"] == 1 and "_EMISSION" not in material["keywords"] and floats["_UseEmission"] == 0,
         "Source activation or dormant emission control changed")
    mesh_file = SOURCE / "native-mesh-streams/mesh-streams.json"
    mesh = one((m for m in read(mesh_file)["meshes"] if m["name"] == MESH), "Source mesh missing")
    index_path = Path(mesh["indices"]["path"])
    index_raw = index_path.read_bytes()
    need(sha(index_raw) == INDEX_SHA and len(index_raw) == 10698 * 4, "Source mesh indices changed")
    indices = struct.unpack("<10698I", index_raw)
    source_program, asm = program()
    need(set(material["keywords"]).issubset(source_program["link"]["keywords"]), "Material keywords differ from selected Forward program")
    captures = []
    for stamp, event in (("030116", 97), ("030231", 88), ("030251", 98)):
        cap = one(CAPTURES.glob("FrameAnalysis-2026-11-16-" + stamp + "*"), "Capture missing or ambiguous")
        log = cap / "log.txt"
        lines = log.read_text(encoding="utf-8-sig").splitlines()
        ps_line = one((i + 1 for i, s in enumerate(lines) if s.startswith(f"{event:06d} PSSetShader(") and s.endswith("hash=" + PS)), "Selected original PS not bound")
        ib = one(cap.glob(f"{event:06d}-ib=4d91cc2a*-vs={VS}-ps={PS}.txt"), "Captured source mesh draw missing")
        actual = tuple(int(token) for line in ib.read_text(encoding="utf-8-sig").splitlines()
                       if re.fullmatch(r"\d+ \d+ \d+", line) for token in line.split())
        need(actual == indices, "Captured full draw is not the source Cloth03 mesh")
        captures.append({"path": str(cap), "event": event, "log": proof(log), "shaderLogLine": ps_line,
                         "indices": proof(ib), "indexCount": len(actual), "exactSourceIndices": True,
                         "materialCB": captured_cb(cap, lines, event, floats)})
    target = PROJECT / "Assets/EndfieldLocal/Laevatain/Materials" / (MATERIAL + ".mat")
    text = target.read_text(encoding="utf-8-sig")
    saved = {k: float(v) for k, v in re.findall(r"^    - (_[^:]+): ([\d.eE+-]+)$", text, re.M)}
    snapshots = {}
    for relative in ("ZMD_URP/Runtime/Shaders/EndfieldCharacter.shader", "ZMD_URP/Runtime/Shaders/EndfieldInput.hlsl",
                     "ZMD_URP/Runtime/Shaders/EndfieldLighting.hlsl", "ZMD_URP/Runtime/Shaders/EndfieldOverlayCore.hlsl",
                     "ZMD_viewer/Editor/EndfieldFormalActorImporter.cs"):
        path = REPO / relative
        contents = path.read_text(encoding="utf-8-sig")
        snapshots[relative] = dict(proof(path), adjustmentLines=[{"line": i + 1, "text": s.strip()}
                                    for i, s in enumerate(contents.splitlines()) if "ColorAdjustment" in s])
    report = {"schema": "endfield-laevatain-vfx-color-adjustment-source-audit-v1", "passed": True,
        "boundary": "Offline original program/binding/material/mesh identity only. No Unity/GPU, texture replay, whole-stage or final-image parity.",
        "sourceMaterial": dict(material, file=proof(material_file)),
        "sourceMesh": {"file": proof(mesh_file), "indices": proof(index_path), "name": mesh["name"],
                       "pathId": mesh["pathId"], "rendererPath": mesh["rendererPath"], "vertexCount": mesh["vertexCount"]},
        "program": source_program, "captures": captures,
        "activeEvidence": "Three actual Forward draws contain all 10698 source Cloth03 indices and identical enabled/nonzero captured CB rows. This is actual-draw evidence, not an assumption based on stored material defaults or prefab enabled state.",
        "consumerContract": {"gate": "enable > .5, material uniform; no dedicated keyword required",
            "inputs": "Full accumulated lighting r16.rgb and signed shading-normal/view dot r13.w",
            "order": "Saturation -> contrast -> brightness -> color replacement blend -> additive rim; after complete punctual lighting, before exposure and fog",
            "rim": "t=saturate(((1-saturate(NoV))-(1-width))/(1-(1-width))); add rimRGB * (t*t*(3-2*t)) * intensity, preserving original ADD/DIV/MUL/MAD order",
            "blendAlpha": "Only gates color replacement, never the rim. Captured blend alpha0 leaves an active red rim.",
            "alpha": "Alpha is chosen separately after exposure; tail RGB has no material alpha multiplication",
            "clamps": "Only NoV and rim interpolation factor saturate; no RGB, intensity, brightness/contrast/saturation or width clamp is in this slice",
            "colorTransport": "Author RimColor is (.4792453,.14377354,.14377354,1); captured linear CB is (.19533129,.0182076786,.0182076786,1). Do not inject author color directly as raw linear shader data."},
        "savedMaterialObservation": {"file": proof(target), "selectedFloats": {k: saved.get(k) for k in
            ("_EnableVFXColorAdjustment", "_NativeIllumination", "_Surface", "_NativeAlphaPremultiply")}},
        "implementationSnapshot": snapshots,
        "excludedFalseGap": "Stored nonzero emission color/brightness and emission texture are inactive: _UseEmission0 and no _EMISSION keyword. This candidate is the enabled material post-lighting tail, distinct from overlay blend or CP/NPR Rim tint.",
        "minimumRepair": "Add missing source scalar/color properties, CBUFFER fields and a small exact-order tail function; apply at final Forward post-lighting/pre-exposure cutpoint. Generic same-name importer can retain the source fields. Scope initial deployment to source-verified Cloth03.",
        "requiredAcceptance": ["Original-token GPU controlled input oracle and actual production tail comparison with gate0/.5/>.5, blendA0, signed NoV and nonunit BSC controls",
            "Actual Forward validates post-punctual/pre-exposure order and alpha independence; verify ordinary Color author-to-linear transport against captured CB",
            "Sole original scene demonstrates nonzero Cloth03 change with finite HDR and exact state restoration; saved deployment changes only audited target material fields",
            "Keep complete original shading-normal, textures, full original PS and captured-image equivalence outside this bounded tail claim"]}
    output = output.resolve()
    need(output.is_relative_to((PROJECT / "TestResults").resolve()), "Output must stay in the sole validation project's TestResults")
    output.mkdir(parents=True, exist_ok=True)
    (output / "source-original-ps.hex.asm").write_text("\n".join(asm) + "\n", encoding="utf-8")
    result = output / "source-audit.json"
    result.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return {"passed": True, "report": str(result), "captures": len(captures), "nativeEntry": 675,
            "reflectionEntry": 117, "sourceIndicesPerDraw": len(indices), "sourceGate": 1,
            "rimIntensity": floats["_ColorAdjustmentRimIntensity"], "rimWidth": floats["_ColorAdjustmentRimWidth"]}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=PROJECT / "TestResults/LaevatainVfxColorAdjustment")
    print(json.dumps(run(parser.parse_args().output), ensure_ascii=False, indent=2))
