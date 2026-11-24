#!/usr/bin/env python3
"""Read-only Ardelia opaque Outline normal-input/producer design audit.

Only reads original DXBC/reflection, physical capture windows and current code.
Writes one TestResults JSON; does not execute Unity/GPU or change live assets.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import shlex
import struct

from ardelia_captured_lighting_audit import need, one, proof
from fur_instruction_oracle import disassemble
from fur_resident_hash_audit import crc32c, desc_bytes, hex32, source_payload
from outline_material_inputs_audit import CAPTURES, INDEX, LINKS, PROJECT, read

REPO = Path(__file__).resolve().parents[2]
OUTPUT = PROJECT / "TestResults/AkekuriFurNative/ardelia-outline-normal-producer-audit.json"
PS = "75576a00d3d97fdf"
PRE_PS = "00cf31fc5c40c10d"
PS_SHA = "ba531aa9a0bfb47310fa1a1ab793d6aa0381fdf39da7cbcc666cecca91739cbf"
PRE_SHA = "418e85975308d76a328bac37488ce2ef4c7985818a8eeb9ed8c04637c9eaa0c6"


def commands(lines, event, name):
    result = []
    for i, line in enumerate(lines):
        if not line.startswith(f"{event:06d} {name}("):
            continue
        end = next((j for j in range(i + 1, len(lines)) if re.match(r"^\d{6} ", lines[j])), len(lines))
        result.append({"logLine": i + 1, "lines": lines[i:end]})
    return result


def nonempty_command(lines, event, name, token):
    return one((x for x in commands(lines, event, name) if any(token in s for s in x["lines"][1:])),
               f"Unique {event} {name} {token} binding required")


def shader(index, runtime, expected=None):
    matches = [x for x in index if x["runtimeHash"] == runtime]
    shas = {x["sha256"].lower() for x in matches}
    need(len(shas) == 1, f"Runtime shader identity is missing or ambiguous: {runtime}")
    digest = next(iter(shas))
    need(expected is None or digest == expected, "Original shader SHA changed")
    path = Path(matches[0]["path"])
    return {"runtimeHash": runtime, "source": proof(path)}, disassemble(path, digest, 0x80)


def sliced(asm, first, last):
    lines = [x.strip() for x in asm[first - 1:last]]
    return {"firstDisassemblyLine": first, "lastDisassemblyLine": last,
            "instructionSHA256": hashlib.sha256("\n".join(lines).encode()).hexdigest(), "instructions": lines}


def constant_window(capture, lines, event, slot, ps):
    cmd = nonempty_command(lines, event, "PSSetConstantBuffers1", f"{slot}: resource=")
    m = one((re.fullmatch(rf"\s+{slot}: resource=(0x[0-9a-fA-F]+) hash=([0-9a-f]+) first_constant=(\d+) num_constants=(\d+)", s)
             for s in cmd["lines"] if re.match(rf"\s+{slot}: resource=", s)), "Physical window shape changed")
    need(m is not None, "Missing physical CB window")
    handle, hash32, first, count = m.groups()
    first, count = int(first), int(count)
    path = one(capture.glob(f"{event:06d}-ps-cb{slot}={hash32}-vs=*-ps={ps}.buf"), "Physical CB pool required")
    raw = path.read_bytes()[first * 16:(first + count) * 16]
    need(len(raw) == count * 16, "Physical CB slice exceeds pool")
    return raw, {"event": event, "slot": slot, "resource": handle, "binding": cmd,
                 "offsetBytes": first * 16, "lengthBytes": count * 16,
                 "windowSHA256": hashlib.sha256(raw).hexdigest(), "pool": proof(path)}


def resource(capture, lines, event, slot, ps):
    cmd = nonempty_command(lines, event, "PSSetShaderResources", f"{slot}: view=")
    entry = one((s for s in cmd["lines"] if re.match(rf"\s+{slot}: view=", s)), "Resource entry missing")
    m = re.fullmatch(rf"\s+{slot}: view=(0x[0-9a-fA-F]+) resource=(0x[0-9a-fA-F]+) hash=([0-9a-f]+)", entry)
    need(m is not None, "Resource pointer binding changed")
    view, handle, hash32 = m.groups()
    path = one(capture.glob(f"{event:06d}-ps-t{slot}={hash32}-vs=*-ps={ps}.dsc"), "Texture descriptor missing")
    descriptor = dict(x.split("=", 1) for x in shlex.split(path.read_text(encoding="utf-8-sig")))
    return {"event": event, "slot": slot, "view": view, "resource": handle, "creationHash": hash32,
            "binding": cmd, "descriptor": descriptor, "descriptorFile": proof(path),
            "pixelPayloadExported": any(p.suffix in (".dds", ".buf", ".bin") for p in capture.glob(path.stem + ".*"))}


def code(path, marker):
    text = path.read_text(encoding="utf-8-sig")
    need(marker in text, "Current producer code contract changed: " + marker)
    return {"file": proof(path), "line": text[:text.index(marker)].count("\n") + 1, "marker": marker}


def run():
    capture = one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"), "Unique Ardelia capture2 required")
    lines = (capture / "log.txt").read_text(encoding="utf-8-sig").splitlines()
    index, links = read(INDEX), read(LINKS)
    consumer, ps = shader(index, PS, PS_SHA)
    contributor, pre = shader(index, PRE_PS, PRE_SHA)
    need("ld_indexable(texture2d)(float,float,float,float) r8.zw, r9.xyzz, t13.zwxy" in [x.strip() for x in ps],
         "Outline normal Load dataflow changed")
    global_raw, global_proof = constant_window(capture, lines, 94, 1, PS)
    pre_raw, pre_proof = constant_window(capture, lines, 47, 2, PRE_PS)
    pre_global_raw, pre_global_proof = constant_window(capture, lines, 47, 0, PRE_PS)
    screen = list(struct.unpack_from("<4f", global_raw, 0))
    jitter = list(struct.unpack_from("<4f", global_raw, 19 * 16))
    need(screen[:2] == [2560., 1600.], "Captured screen dimensions changed")
    need(struct.unpack_from("<f", pre_raw, 12)[0] == 1. and struct.unpack_from("<f", pre_raw, 20)[0] == 0.,
         "Selected PreGBuffer material normal scale/facing changed")
    need(struct.unpack_from("<f", pre_global_raw, 26 * 16)[0] == -1., "Selected native sampling bias changed")
    t13 = resource(capture, lines, 94, 13, PS)
    copy_input = resource(capture, lines, 57, 0, "369077d5c1ad162e")
    mrt = nonempty_command(lines, 40, "OMSetRenderTargets", "3: view=")
    copy_output = nonempty_command(lines, 57, "OMSetRenderTargets", "0: view=")
    need(t13["resource"] == "0x00000018B5315B60" and copy_input["resource"] == "0x00000018B53160E0",
         "Normal pointer chain changed")
    need(any("3: view=" in x and copy_input["resource"] in x for x in mrt["lines"])
         and any(t13["resource"] in x for x in copy_output["lines"]), "Normal MRT/copy resource chain changed")
    hn = resource(capture, lines, 47, 1, PRE_PS)
    payload_path = PROJECT / "Assets/EndfieldLocal/Ardelia/OriginalTextures/unity_texture_payloads.json"
    payload = one((x for x in read(payload_path)["textures"] if x["name"] == "T_actor_ardelia_hair_01_HN"), "Source HN missing")
    raw, payload_proof = source_payload(payload_path.parent, payload)
    mip = payload["mips"][0]
    creation_hash = hex32(crc32c(desc_bytes(hn["descriptor"]), crc32c(raw[mip["offset"]:mip["offset"] + mip["bytes"]])))
    need(creation_hash == hn["creationHash"] == "7e20b792", "Source HN top-mip/descriptor corroboration failed")
    pre_link = one((x for x in links["links"] if x["shader"] == "HGRP/CharacterNPR_Hair" and x["nativeEntry"] == 730),
                   "Selected Hair PreGBuffer link missing")
    need(pre_link["parameterEntry"] == 696 and pre_link["passName"] == "PreGBuffer"
         and "_SPECULAR_NORMALMAP" in pre_link["keywords"], "Selected Hair PreGB variant changed")
    producer_variants = []
    for runtime, category, mapped, metadata in [
        (PRE_PS, "Hair/SplitNormal RG diffuse", True, [0., 1.]),
        ("816908364e93e433", "Cloth/RA mapped", True, [0., 0.]),
        ("f3926abc95fa801a", "Cloth cutout/RA mapped", True, [0., 0.]),
        ("78015be8a27acd24", "Skin/RA mapped", True, [0., .4]),
        ("69107d3c6860ba9a", "Skin geometric selected no-map", False, [0., .4]),
        ("e24a99a76178cdf5", "Eye geometric", False, [0., .7])]:
        identity, asm = shader(index, runtime)
        producer_variants.append({"category": category, "program": identity, "mappedNormal": mapped,
            "normalOutput": "SV_Target3.RG, world-space Y-up XZY oct", "sourceBA": metadata,
            "BAInR10G10B10A2": [0., round(metadata[1] * 3) / 3],
            "normalOrOutputInstructions": [{"line": i + 1, "instruction": x.strip()} for i, x in enumerate(asm)
                if "sample_b_" in x and "t1." in x or "o3." in x]})
    shaders = REPO / "ZMD_URP/Runtime/Shaders"
    feature = REPO / "ZMD_URP/Runtime/Universal/EndfieldCharacterReceiverRendererFeature.cs"
    report = {
        "schema": "endfield-ardelia-outline-normal-producer-design-v1", "passed": True,
        "scope": "Source-input/producer audit and bounded live-adapter design only; no Unity/GPU/native texture pixels/final frame parity.",
        "GPUExecuted": False, "wholeOpaqueOutlineReady": False,
        "evidence": {"extractor": proof(Path(__file__)), "captureLog": proof(capture / "log.txt"),
            "consumer": consumer, "consumerNormalSlice": sliced(ps, 107, 132),
            "screenGlobals": global_proof, "sourceScreenSize": screen, "sourceJitterRow19": jitter,
            "hairPreGBuffer": contributor, "hairPreGBufferNativeEntry": 730, "hairPreGBufferReflection": 696,
            "hairPreGBufferKeywords": pre_link["keywords"], "hairNormalSlice": sliced(pre, 58, 71),
            "hairOctAndBackfaceSlice": sliced(pre, 88, 106), "hairMaterialWindow": pre_proof,
            "hairGlobalWindow": pre_global_proof, "BumpScale": 1, "BackFaceNormalFlip": 0,
            "HairBrowMaskThreshold": .5, "nativeSampleBias": -1,
            "hairHNBinding": hn, "originalHN": payload_proof, "topMipAndDescriptorCRC32C": creation_hash,
            "CRCscope": "Creation-hash corroboration, not captured pixel/mipmap/update proof."},
        "consumerContract": {
            "carrier": "Unexpanded v2.xyz world carrier reprojected with cb0[32..35].xyw columns; expanded SV_Position UV is separate.",
            "matrixSemanticBoundary": "Recovered reflection has no named TransformVariables fields; no-jitter interpretation follows dataflow/current geometry audit, not a recovered field name.",
            "topLeftUV": [".5*clip.x/clip.w + .5 - cb1[19].z", ".5 - .5*clip.y/clip.w - cb1[19].w"],
            "pixel": "ftou(topLeftUV * cb1[0].xy), t13 integer mip0 Load; source selected code has no clamp/bounds guard.",
            "channels": "t13.RG only; t13.zwxy swizzle into r8.zw does NOT read source B/A.",
            "octDecode": "x,z=2*RG-1; y=1-|x|-|z|; if y<0 fold xz with signs; normalize(x,y,z). World-space Y-up XZY order.",
            "differentNormals": ["GBuffer decoded mapped/geometric material normal drives main/probe/punctual shading.",
                "PS normalized VS geometric normal remains the direct Spot shadow bias normal.",
                "Horizontal palette-root radial is a third vector used for eligibility, not the material normal."],
            "liveCameraBoundary": "Current transport is no-TAA. Use actual current no-TAA matrix/target orientation; never copy nonzero capture jitter into another camera."},
        "sourceProducerChain": {"consumerT13": t13, "fullscreen57Output": copy_output,
            "fullscreen57Input": copy_input, "preGBufferMRTsAt40": mrt,
            "copyPixelShader": "369077d5c1ad162e", "copyVertexShader": "29650ea7d07a6c9a",
            "copySemanticsProven": False,
            "copyBoundary": "Same dimensions and CB0[0]=(1,1,0,0) suggest a copy, but original copy shader is outside recovered Character-only index. Filter/flip/quantization are not proven.",
            "hashIdentityWarning": "Several distinct RT pointers share creation hash72d2b22c. Link by resource pointer, never hash alone.",
            "backgroundClear": "Source clear command has ColorRGBA pointer only; actual RGBA clear values and background normal pixels are not exported.",
            "contributorScope": "draw47 Hair is one proven mapped contributor, not a claim that every bound draw40-54 writes MRT3. Two recovered DepthOnlyOutline PS have no o3 output; later unknown programs remain outside this bounded audit.",
            "materialContributors": producer_variants},
        "currentProduction": {
            "receiverReferences": [code(feature, "public TextureHandle Normals"), code(feature, "GraphicsFormat.A2B10G10R10_UNormPack32"),
                code(shaders / "EndfieldCharacterReceiver.hlsl", "EndfieldReceiverOct(normalize(input.normalWS) * sign)"),
                code(shaders / "EndfieldInput.hlsl", "half3 normalWS : TEXCOORD1"),
                code(shaders / "EndfieldGeometry.hlsl", "PackNormalOctQuadEncode(n)")],
            "receiverNormalsUsableUnmodified": False,
            "receiverMismatch": "Current Receiver stores geometric normal only and A=Hair1/nonHair.7. Source Hair PreGB maps HN RG at scale1, Cloth/Skin mapped variants also differ; type BA is not the same. Matching XZY format alone does not close semantics.",
            "receiverVisibility": "Private actor-only D32S8/RawDepth, clear0, selected opaque surfaces, camera layer mask. No opaque scene-depth seeding, so a foreground non-actor occluder is absent from private normal ownership.",
            "cameraNormalsUsableUnmodified": False,
            "cameraNormalsMismatch": "DepthNormalsOnly uses EndfieldNormalWS generic Hair branch rather than the audited raw-TBN Hair diffuse path; source sampling/bias/selection differ. URP OCT path packs standard oct into RGB888, A0; other path signed XYZ,A0. Not native RG10 XZY plus type metadata.",
            "precisionBoundary": "Current shared normal/tangent varyings are half3/half4. Source PreGB inputs and math are float; actual quantized parity is unverified."},
        "minimalProducerDesign": {
            "recommended": "Add a separately named native material-normal attachment to existing Receiver graph pass/product; preserve current geometric Normals/BA and all existing Overlay/shadow consumers. Do not add another project/material set or silently replace Normals.",
            "shader": "At same classified opaque surface raster, evaluate source-selected PreGB diffuse normal: Hair HN.RG or N.RA, Cloth/Skin RA or proven no-map, Eye geometric; raw TBN, z-before-scale, native bias/BaseST, source facing then second normalization, XZY oct. Reuse audited core kernels; do not generic-normalize TBN or use HN.BA spec normal.",
            "metadata": "New native-material-normal BA must preserve proven type values: Hair(0,1), Skin(0,.4), Eye(0,.7), Cloth(0,0), then native RT quantization. Existing shared geometric metadata must not be repurposed as valid bits.",
            "graph": "ContextItem TextureHandle, current CameraInstanceId/size/subject/role; Reset each camera. Add a write MRT, explicitly UseTexture(Read) in the consuming opaque Outline pass; bind/reset only owned Outline globals in that raster pass. No stale globals, copies, or Resolve CB normal fabrication.",
            "pixelEligibility": "Current camera in-bounds carrier integer pixel; matching live owner plus valid RawDepth; only normal pixels with actual selected opaque surface coverage are trusted. A need not be1: face/cloth visible through selective HairBrow holes are legal contributors.",
            "foregroundOcclusion": "Actor-private normals behind foreground environment are invalid. First adapter can reject when same-pixel current scene opaque depth is nearer than private actor RawDepth. This is an explicit bounded visibility adapter, not recovered source full-scene GBuffer behavior.",
            "backgroundAndUnknown": "Out of bounds, no actor owner/depth, scene-only occluder and unknown source background normal remain unresolved/reject; no fake VS-normal/down-Y/white fallback claimed as source parity.",
            "fullSceneBoundary": "Full source behavior later requires verified normal writers for visible environment/other actors, matching shared scene depth and source57 copy semantics/clear values. CameraNormals cannot provide these without explicit normal/encoding conversion and source consumer proof."},
        "nextValidation": [
            "Independent source-instruction PreGB normal+facing+oct fixtures for HN/N/no-map and RGBA metadata after R10G10B10A2 quantization; include nonunit raw TBN and back faces.",
            "Real RasterGraph current-camera material-normal output vs Forward diffuse cutpoint, UV/bias sentinels; HairBrow clip holes and face/cloth underneath; confirm receiver owners and current camera/target flip.",
            "Camera opaque-depth foreground occluder and actor-private/background/out-of-bounds negative controls, no fake normal/fallback; repeat0 and stale/wrong-camera invalid.",
            "Only then native opaque Outline same actor A/B against temporary per-pixel normal diagnostic; source GBuffer pixels/final color remain unavailable."],
    }
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    report = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"passed": report["passed"], "output": str(args.output), "mappedHairNormal": True,
                      "receiverUnmodifiedUsable": False, "GPUExecuted": False}))


if __name__ == "__main__":
    main()
