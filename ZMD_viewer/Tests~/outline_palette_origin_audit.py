#!/usr/bin/env python3
"""Trace Akekuri draw100 palette root to source Hair/Face PPtr identities.

Static original-input/serialization audit, not captured-pose or moving-bone
equality. Re-evaluates the hash-locked pipeline source inputs before reading
actual source SMRs and the current publisher's declared bone selection.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

from ardelia_captured_lighting_audit import need, one, proof
from outline_material_inputs_audit import CAPTURES, read
from outline_pixel_pipeline_audit import run as pipeline_inputs

REPO = Path(__file__).resolve().parents[2]
SOURCE = Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/akekuri_v1")
OUTPUT = REPO / "Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-palette-origin-source-audit.json"
CAB = "CAB-df76bc762499007bbd8f0f59f8e84d62"
ROOT = "-5223016769504534337"


def run():
    source_audit = pipeline_inputs(CAPTURES)
    actor = one((a for a in source_audit["actors"] if a["actor"] == "Akekuri"), "Akekuri input evidence required")
    selected = actor["selectedRootPalette"]
    need(selected["instance0Flags"] & 16 and selected["selectedRootRow"] == 432031,
         "Selected draw no longer uses the audited root-palette branch")
    prefab = SOURCE / "work/prefab-evidence"
    hierarchy = SOURCE / "work/source-hierarchy.json"
    hierarchy_data = read(hierarchy)
    node = one((n for n in hierarchy_data["nodes"] if n["name"] == "Head_Local"), "Unique Head_Local source node required")
    root_transform = prefab / "objects" / f"{CAB}_{ROOT}.json"
    root_data = read(root_transform)
    go = str(root_data["m_GameObject"]["m_PathID"])
    need(root_data["m_GameObject"]["m_FileID"] == 0 and node["identity"] == CAB + ":" + go,
         "Source Transform does not resolve to the identified Head_Local GO")
    root_go = prefab / "objects" / f"{CAB}_{go}.json"
    need(read(root_go)["m_Name"] == "Head_Local", "Source root GO is no longer Head_Local")
    bindings = []
    for kind, renderer_id, materials in (
        ("hair", "-181016641503813441", ["M_actor_karin_hair_01", "M_actor_karin_hairt_01"]),
        ("face", "-927281924813807425", ["M_actor_karin_face_01"]),
    ):
        path = prefab / "objects" / f"{CAB}_{renderer_id}.json"
        data = read(path)
        need(data["m_RootBone"] == {"m_FileID": 0, "m_PathID": int(ROOT)},
             "Hair and Face no longer share the same original rootBone PPtr")
        name = f"S_actor_karin_{kind}_01_lod0"
        renderer = one((r for r in hierarchy_data["renderers"] if r["name"] == name), "Source renderer identity missing")
        need(renderer["materials"] == materials, "Source renderer slot mapping changed")
        bindings.append(dict(part=kind, originalRenderer=proof(path), rendererPathID=renderer_id,
            rendererName=name, materialSlots=renderer["materials"], sourceRootBone=data["m_RootBone"],
            sourceRootTransform=proof(root_transform), sourceRootGameObject=proof(root_go), sourceHierarchyNode=node))
    publisher = REPO / "ZMD_viewer/Editor/EndfieldAkekuriCapturedLighting.cs"
    text = publisher.read_text(encoding="utf-8-sig")
    need('("hair_01", Head, "-181016641503813441", "-5223016769504534337", 2)' in text
         and '("face_01", Head, "-927281924813807425", "-5223016769504534337", 1)' in text
         and 'illumination.verifiedPaletteOrigin = frames.Single(frame => frame.binding.part == "face_01").bone;' in text,
         "Current publisher no longer declares this exact same source node")
    stages = actor["orderedSourceStages"]
    source_stage = one((s for s in stages if "view/palette" in str(s)), "Original source radial stage missing")
    return dict(schema="endfield-outline-palette-origin-source-audit-v1", passed=True,
        scope="Static original draw input, source PPtr/hierarchy identity and current publisher declaration audit. The original Hair SMR and Face SMR share exactly the same rootBone Transform, so selecting the existing verified Face bone for Hair Outline is source-identity justified. This does not execute the animated Unity bone, establish captured-pose equality, validate MainClip/VS normals or restore the whole Outline.",
        producer=proof(Path(__file__)), pixelProgram=actor["pixelProgram"], sourcePipelineEvidence=proof(Path(__file__).with_name("outline_pixel_pipeline_audit.py")),
        originalRootPalette=selected, originalRadialInstructions=source_stage,
        sourceHierarchy=proof(hierarchy), sourceRendererBindings=bindings,
        currentPublisher=proof(publisher), currentPublisherNodeMatchesSource=True,
        radialContract=dict(instanceIndex=0, cb2InstanceStrideFloat4=16, flagsRow=4, activeFlag=16,
            rootBaseRowField="cb2[instance*16+5].x", rootBaseRow=432031,
            xFrom="t1[rootBase].w", zFrom="t1[rootBase+2].w",
            sourceCarrierAbs="v2.xyz + cb0[44].xyz", yBeforeNormalize=2**-14,
            order="Subtract original root x/z in original source world; insert literal 2^-14 in source Y; normalize once; map resulting direction to preview. Do not flatten preview XZ after mapping.",
            sourceFallback="If flag16 is absent source uses cb2[instance*16+3].xz; not audited as the selected captured branch."),
        GPUExecuted=False, movingUnityBoneCompared=False, wholeOutlineReady=False)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    report = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps(dict(passed=True, currentPublisherNodeMatchesSource=True, rootBoneTransform=ROOT, output=str(args.output))))


if __name__ == "__main__":
    main()
