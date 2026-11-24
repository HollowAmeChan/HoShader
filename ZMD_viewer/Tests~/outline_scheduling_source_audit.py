"""Offline Akekuri HairT/Outline ordering audit; never launches Unity or a GPU."""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re


ROOT = Path(__file__).resolve().parents[2]
DEFAULT_CAPTURE = Path(
    "D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI/"
    "FrameAnalysis-2026-11-16-031607-秋栗2"
)
PROJECT = ROOT / "Tests~/ZMD_viewer/UnityProject"
EXPECTED_LOG_SHA = "087046698775880256393f28a66f69881841e9913d9ef2abe948d06449695a18"


def proof(path: Path) -> dict:
    content = path.read_bytes()
    return {"path": str(path.resolve()), "bytes": len(content),
            "sha256": hashlib.sha256(content).hexdigest()}


def commands(lines: list[str]) -> list[dict]:
    result = []
    for index, line in enumerate(lines):
        match = re.match(r"^(\d{6}) (\w+)\(", line)
        if match:
            end = index + 1
            while end < len(lines) and not re.match(r"^\d{6} ", lines[end]):
                end += 1
            result.append({"event": int(match[1]), "command": match[2],
                           "line": index + 1, "text": "\n".join(lines[index:end])})
    return result


def last_before(items: list[dict], line: int, command: str) -> dict:
    return next(item for item in reversed(items)
                if item["line"] <= line and item["command"] == command)


def source_ref(relative: str, needles: list[str]) -> dict:
    path = ROOT / relative
    lines = path.read_text(encoding="utf-8-sig").splitlines()
    return {**proof(path), "sites": [
        {"needle": needle, "line": next(i + 1 for i, value in enumerate(lines) if needle in value)}
        for needle in needles]}


def audit(capture: Path) -> dict:
    log = capture / "log.txt"
    log_proof = proof(log)
    assert log_proof["sha256"] == EXPECTED_LOG_SHA, "This audit locks capture2, not arbitrary event numbers."
    items = commands(log.read_text(encoding="utf-8-sig").splitlines())
    draws = [item for item in items if 93 <= item["event"] <= 102
             and item["command"].startswith("Draw")]
    assert [draw["event"] for draw in draws] == list(range(93, 103))
    records = []
    for draw in draws:
        row = {"event": draw["event"], "draw": draw,
               "pixelShader": last_before(items, draw["line"], "PSSetShader"),
               "depthStencilState": last_before(items, draw["line"], "OMSetDepthStencilState"),
               "blendState": last_before(items, draw["line"], "OMSetBlendState"),
               "renderTargets": last_before(items, draw["line"], "OMSetRenderTargets")}
        if draw["event"] >= 94:
            row["indexBuffer"] = last_before(items, draw["line"], "IASetIndexBuffer")
        records.append(row)
    by_event = {row["event"]: row for row in records}
    hair, outline = by_event[99], by_event[100]
    assert hair["draw"]["text"].split(" ", 1)[1] == outline["draw"]["text"].split(" ", 1)[1]
    assert "IndexCountPerInstance:41901" in hair["draw"]["text"]
    assert hair["indexBuffer"]["text"].split(" ", 1)[1] == outline["indexBuffer"]["text"].split(" ", 1)[1]
    assert "hash=affb068246254faa" in hair["pixelShader"]["text"]
    assert "hash=5c9fcb65273d35f5" in outline["pixelShader"]["text"]
    assert "StencilRef:16" in outline["depthStencilState"]["text"]
    assert hair["blendState"] == outline["blendState"], "Outline inherits HairT blend state."
    assert all(row["renderTargets"] == records[0]["renderTargets"] for row in records)
    assert "hash=c5057d7e" in records[0]["renderTargets"]["text"]
    first, last = records[0]["draw"]["line"], records[-1]["draw"]["line"]
    invalidators = [item for item in items if first < item["line"] < last and
                    item["command"] in ("OMSetRenderTargets", "OMSetRenderTargetsAndUnorderedAccessViews",
                                        "ClearDepthStencilView", "ClearState")]
    assert not invalidators

    materials = PROJECT / "Assets/EndfieldLocal/Akekuri/material_properties.json"
    source = json.loads(materials.read_text(encoding="utf-8-sig"))
    hair_source = next(material for material in source["materials"]
                       if material["name"] == "M_actor_karin_hairt_01")
    floats = {item["name"]: item["value"] for item in hair_source["floats"]}
    assert floats["_EnableOutline"] == 1 and floats["_Outline"] == 0 and floats["_OutlineTransparent"] == 1
    saved_material = PROJECT / "Assets/EndfieldLocal/Akekuri/Materials/M_actor_karin_hairt_01.mat"
    saved = saved_material.read_text(encoding="utf-8-sig")
    saved_values = {key: float(re.search(r"^    - " + re.escape(key) + r": ([^\r\n]+)$", saved, re.M)[1])
                    for key in ("_OutlineStrength", "_LateHairOutlineNativeAlpha", "_OutlineMaskEnable")}

    return {
        "schema": "endfield-akekuri-outline-scheduling-source-v1", "passed": True,
        "scope": "Offline capture command inheritance and current source-code design audit. No Unity/GPU, production edit or original-frame parity.",
        "wholeSourceSequenceReplayed": False,
        "captureLog": log_proof, "sourceMaterials": proof(materials), "savedHairTMaterial": proof(saved_material),
        "sourceDraws": records, "sharedRenderTargets": records[0]["renderTargets"],
        "depthStencilInvalidatorsBetweenDraw93And102": invalidators,
        "sourceGate": {"_EnableOutline": floats["_EnableOutline"], "_Outline": floats["_Outline"],
                       "_OutlineTransparent": floats["_OutlineTransparent"], "currentTarget": saved_values,
                       "conclusion": "_EnableOutline maps to _OutlineStrength. Source _Outline=0 is authoring metadata, not proof the captured pass is absent; actual draw100 proves execution."},
        "production": {
            "overlaySource": source_ref("ZMD_URP/Runtime/Universal/EndfieldCharacterOverlay.cs", [
                "SetEarlyPreDepthContract", "publish && (HasLateHairContract", "SetLateHairContract", "data.transparentLayerMask.value"]),
            "overlayFeature": source_ref("ZMD_URP/Runtime/Universal/EndfieldCharacterOverlayRendererFeature.cs", [
                "BeforeRenderingTransparents-2", "if (late || !source.HasEarlyPreDepthEvidence", "early = overlays.FindAll",
                "RecordHairSurface(graph", "Publish HairT and card depth", "shadow.HairTMask.IsValid()"]),
            "rendererInstaller": source_ref("ZMD_viewer/Editor/EndfieldLaevatainSceneSetup.cs", [
                "internal static void ConfigureLateHairRenderer", "orderedRenderer.transparentLayerMask", "cameraData.SetRenderer"]),
            "currentAkekuriInstaller": source_ref("ZMD_viewer/Editor/EndfieldAkekuriCapturedOverlay.cs", [
                "lateHairRendererIndex", "SetEarlyPreDepthContract(true"]),
        },
        "minimalDesign": {
            "newRuntimeModeRequired": False, "secondMaterialRequired": False,
            "strategy": "Reuse existing late-Hair scheduling with an empty late-card set. Clear the old early-publication contract before assigning the existing late contract. Do not remove their mutual-exclusion checks.",
            "passes": ["Seed private D32S8 from activeDepth (depth only)", "Raster private opaque/iris receiver depth+Stencil4/20",
                       "Three early Overlay cards at2900/2910, hair PreDepth96 before multiply97",
                       "Shared HairT material ForwardLit99", "Same shared material EndfieldLateHairOutline100",
                       "Empty late-card set", "Publish private depth to activeDepth", "Ordinary transparent Fur remains later"],
            "duplicatePrevention": "Dedicated renderer data excludes only the Hair renderer layer from transparentLayerMask; opaque/prepass masks retain it for opaque Hair2450. Keep ForwardLit enabled for manual DrawRenderer. Disable ordinary CharacterOutline/SRPDefaultUnlit on HairT, enable only dedicated outline, and leave _OutlineStrength=1.",
            "depthWhy": "Old early publication only transports PreDepth96 to ordinary HairT99. Manual HairT99 already attaches the same private D32S8 containing96, so an intermediate early bridge is unnecessary. Private stencil stays isolated and alive through Outline100; only final depth is copied to the ordinary camera target.",
            "nativeOutlineResources": ["Declare UseTexture(RoleDepthAtlas) for original four-comparison role filter",
                                       "Declare native PunctualDepthAtlas and PunctualVisibility as consumed by source Spot/Rim helpers",
                                       "Retain HairTMask for Forward99; do not substitute it for Outline role4"],
            "geometryAndColor": "Existing late outline remains an approximate consumer until separate proven native VS/PS ports are enabled. NativeAlpha=1 is independently supported by actual Surface1 alpha instructions; it does not imply the rest of the consumer is native.",
        },
        "boundaries": [
            "Source draw98 (1518 indices, PS45cb546505b973ea, VS211d6042508ea6b7, t0 hash7903057b) lies between cards97 and HairT99. Its material/scene object is not identified here. The before-transparent adapter cannot claim complete original ordering for it.",
            "Source Floor101 lies between Outline100 and Fur102. Existing MenuFloor/floor-only shadow pass is not the source draw101; native Floor101 sequencing remains unimplemented.",
            "Private receiver depth/stencil is a live Unity adapter. Original DSV c5057d7e is shared with two source MRTs; recreating the relevant dependency does not recreate source motion/metadata targets or whole-frame parity.",
            "Capture logs contain D3D state object handles and StencilRef, not independently dumped full raster/blend/depth state descriptors.",
            "Source numeric outline gate is not a global switch for opaque Hair, Brow or other actors; enable variants only with their own source evidence.",
        ],
        "validationPlan": [
            "One existing scene/session; inspect actual Ake HairT pass count exactly Forward1+Outline1, ordinary transparent/outline duplicates0; opaque Hair retains ordinary route.",
            "Assert three Overlay draws, one hair PreDepth, one iris card, two manual HairT draws and two depth bridges; capture a graph/debug sequence if counters alone cannot identify order.",
            "Compare baseline vs native outline-off and early PreDepth-off controls at fullbody/ears/hair views; preserve role/punctual caster geometry and shared material references during clones.",
            "Check RoleDepthAtlas/Spot resource dependencies and native shadow/lamp publication in the actual manually submitted pass, then require restored beauty HDR repeat exactly0 after all controls.",
        ],
    }


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture", type=Path, default=DEFAULT_CAPTURE)
    parser.add_argument("--out", type=Path, default=PROJECT / "TestResults/AkekuriFurNative/outline-scheduling-source-audit.json")
    args = parser.parse_args()
    report = audit(args.capture)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"passed": report["passed"], "out": str(args.out.resolve()),
                      "sourceDraws": len(report["sourceDraws"]), "requiresNewMode": False}, ensure_ascii=False))


if __name__ == "__main__":
    main()
