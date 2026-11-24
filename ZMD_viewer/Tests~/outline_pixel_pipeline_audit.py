#!/usr/bin/env python3
"""Freeze exact Outline PS stages/resources and bounded production reuse claims.

Reads Akekuri capture2 draw100 and Ardelia capture2 draw94, original programs,
reflection and current source files. Does not invent normal, carrier, depth,
probe or lighting data and does not run Unity/GPU or execute the whole PS.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import command, need, one, proof
from outline_material_inputs_audit import ACTORS, CAPTURES, INDEX, LINKS, cbuffer, program, read, resource, sampler
from outline_prelight_oracle import slice_evidence, source_slices


REPO = Path(__file__).resolve().parents[2]
OUTPUT = REPO / "Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-pixel-pipeline-source-audit.json"
SHADERS = REPO / "ZMD_URP/Runtime/Shaders"
WINDOWS = {
    "Akekuri": [
        (64512, 1536, "a8a9e367b5ae884c946d5dc1c837f1ed773a4ecd2a5e18497eb29225f47a1ddd"),
        (66048, 3328, "7ade50205a0ffc64a116be3c1d5dd665631acab8005c901fba72d79239694d93"),
        (130816, 65536, "1ee5a2106c663ca0953b529b783af31c8cace404c3a551ba4566eb321314d128"),
        (21760, 33024, "7dfce674a379f50c2e8479aea10fa724ec42032c5fbc19425c0507cb3b4b218f"),
        (54784, 256, "5fb61da70953adf5fdb8897eb81c10ca4a0d59a89a736780efa294ab357f8fce"),
        (151040, 6400, "461c11656e081a4ea24c99c20cb32ebd40966487a1f66c811fcd14e3af81fffe"),
        (57088, 512, "0ee438b26e534fe71af29288fd3942a8abf3f643f6e57312c6568daa98692dc4")],
    "Ardelia": [
        (64512, 1536, "ccfd5c49bf30d0413cce25a224f5f20b20c9cc2f94bd921814c8f3afd3d143f9"),
        (66048, 3328, "7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6"),
        (157696, 65536, "c36bd54ec1c1186725b97e44e75972705f71e8c778675a11a02cb23294ff7a99"),
        (21760, 33024, "9ec065ac8752162829f3596d30172a74b0a72a695fe268ea939bab09f35dd010"),
        (54784, 256, "e21c7a5509e40640319cd78aa3824e0f4ddbfa53087427be34a280c3b777c220"),
        (138752, 6400, "07eda6636fc7474092345f84d35e3a02d15d12717eb99083a31e59778ae31e8a"),
        (454656, 512, "763c788a94abc2ed481a86d6e9b98ed61ab2813dd366d0c4f6729dcbf5c1406c")]
}
STAGES = {
    "Akekuri": [
        ("view/palette radial and VS geometric normals; BaseMap SampleBias", [(66, 93)]),
        ("source prelight color/Tint/source opacity", [(94, 101)]),
        ("ShadowLUT sRGB encoding and strip-query coordinates", [(102, 112)]),
        ("AutoIV clipmap probe/SH branch or captured CP2 CustomTint", [(114, 307)]),
        ("0.96 diffuse energy and two ShadowLUT samples", [(308, 315)]),
        ("expanded current/previous motion-MRT packing", [(316, 337)]),
        ("CP/scene main-light selection", [(338, 342)]),
        ("geometry-local Role4 hardware comparisons", [(343, 388)]),
        ("CSM/ASM/cloud or forced scene visibility; strength and CP1.z", [(389, 618)]),
        ("main radial NoL/wrap/RD; view gate; diffuse/ambient radiance; alpha factor", [(619, 714)]),
        ("main brightness-dependent saturation", [(715, 718), (750, 752)]),
        ("CP8/9 AutoRim using view-width gate", [(719, 736), (753, 771)]),
        ("cluster addresses and pre-light material cutpoints", [(737, 749), (772, 780)]),
        ("ordered cluster punctual geometry/Spot9/NPR0,1,2,3,4", [(781, 1178)]),
        ("optional material VFX color adjustment/Fresnel", [(1179, 1201)]),
        ("final exposure and exact SurfaceType alpha", [(1202, 1204)]),
        ("global analytic/height/optional volume fog RGB only", [(1205, 1384)]),
        ("motion-MRT tail", [(1385, 1386)])],
    "Ardelia": [
        ("source BrowMask R clip and palette/view/VS geometric normals", [(66, 97)]),
        ("source prelight color/Tint/source opacity", [(98, 105)]),
        ("shadow color precompute", [(106, 106)]),
        ("unexpanded MainClip reprojection -> GBuffer RG oct normal", [(107, 132)]),
        ("AutoIV clipmap probe/SH branch or captured CP2 CustomTint", [(133, 327)]),
        ("0.96 diffuse and material ShadowBrightness/Saturation", [(328, 332)]),
        ("expanded current/previous motion-MRT packing", [(333, 354)]),
        ("CP/scene main light; MainClip pixel opaque shadow RG Load", [(355, 364)]),
        ("GBuffer NoL/wrap/RD/view gate/diffuse+ambient radiance+alpha factor", [(365, 460)]),
        ("main brightness-dependent saturation", [(461, 464), (505, 507)]),
        ("CP8/9 AutoRim with GBuffer-view offset and point depth gate", [(465, 491), (508, 531)]),
        ("cluster addresses and pre-light material cutpoints", [(492, 504), (532, 540)]),
        ("ordered cluster punctual geometry/Spot9/NPR0,1,2,3,4", [(541, 944)]),
        ("optional material VFX color adjustment/Fresnel", [(945, 967)]),
        ("final exposure and exact SurfaceType alpha", [(968, 970)]),
        ("global analytic/height/optional volume fog RGB only", [(971, 1150)]),
        ("motion-MRT tail", [(1151, 1152)])]
}


def row(raw, number):
    return list(struct.unpack_from("<4f", raw, number * 16))


def words(raw, number):
    return list(struct.unpack_from("<4I", raw, number * 16))


def code_reference(filename, function):
    path = SHADERS / filename
    text = path.read_text(encoding="utf-8-sig")
    pattern = re.compile(r"(?m)^(?:[A-Za-z_0-9<>]+\s+)+" + re.escape(function) + r"\s*\(")
    found = one(pattern.finditer(text), "Current production function definition missing: " + function)
    first = text.index("{", found.start())
    level, end = 1, first + 1
    while level and end < len(text):
        level += (text[end] == "{") - (text[end] == "}")
        end += 1
    need(level == 0, "Current function body cannot be bounded")
    body = text[found.start():end]
    return {"file": str(path), "fileSHA256": hashlib.sha256(path.read_bytes()).hexdigest(),
        "function": function, "firstLine": text.count("\n", 0, found.start()) + 1,
        "lastLine": text.count("\n", 0, end) + 1, "bodySHA256": hashlib.sha256(body.encode()).hexdigest()}


def reflection_bindings(reflection, kind):
    # Audited packedBinding byte2 is PS register; byte3 is VS register.
    result = {}
    for descriptor in reflection["descriptorSets"]:
        for b in descriptor["bindings"]:
            register = b["packedBinding"].to_bytes(4, "little")[2]
            if b["descriptorType"] in kind and register != 255:
                need(register not in result, "Ambiguous source PS resource register")
                result[register] = b
    return result


def accesses(source, resources, samplers):
    output = []
    for i, instruction in enumerate(source):
        instruction = instruction.strip()
        if not (instruction.startswith("sample_") or instruction.startswith("ld_")):
            continue
        tex = re.search(r"\bt(\d+)\.", instruction)
        if tex is None:
            continue
        slot = int(tex[1]); need(slot in resources, "Original sample resource is not mapped by exact reflection")
        sampler_match = re.search(r", s(\d+)(?:,|$)", instruction)
        sample_slot = int(sampler_match[1]) if sampler_match else None
        if sample_slot is not None:
            need(sample_slot in samplers, "Original hardware sampler is not mapped by reflection")
        output.append({"line": i + 1, "instruction": instruction, "resourceSlot": slot,
            "resourceName": resources[slot]["name"], "samplerSlot": sample_slot,
            "samplerName": samplers[sample_slot]["name"] if sample_slot is not None else None})
    return output


def live_register_reads(source, register, first_line):
    reads, first_write = [], None
    for i in range(first_line, len(source)):
        instruction = source[i].strip()
        destination = re.match(r"\S+ " + register + r"\.([xyzw]+),", instruction)
        operands = instruction.split(",", 1)[1] if "," in instruction else ""
        uses = re.search(r"\b" + register + r"\.([xyzw]+)", operands)
        if uses and any(x in uses[1] for x in "xyz"):
            reads.append({"line": i + 1, "instruction": instruction})
        if destination and any(x in destination[1] for x in "xyz"):
            first_write = {"line": i + 1, "instruction": instruction}
            break
    return {"register": register, "establishedAtLine": first_line, "readsBeforeFirstXYZOverwrite": reads,
            "firstXYZOverwrite": first_write}


def resource_evidence(capture, lines, event, actor, slots):
    result = []
    first, block = command(lines, event, "PSSetShaderResources", 0)
    for slot in sorted(slots):
        descriptor_files = list(capture.glob(f"{event:06d}-ps-t{slot}=*-vs=*-ps={actor['ps']}.dsc"))
        if descriptor_files:
            item = resource(capture, lines, event, "PS", slot, actor["ps"])
        else:
            position, match = one(((i, re.fullmatch(rf"\s+{slot}: view=(0x[\da-fA-F]+) resource=(0x[\da-fA-F]+) hash=([\da-f]{{8}})", s))
                                   for i, s in enumerate(block) if re.match(rf"\s+{slot}: ", s)), "Source binding absent from log")
            need(match is not None, "Source resource bind cannot be parsed")
            item = {"stage": "PS", "slot": slot, "resourceLogLine": first + position,
                "view": match[1], "resource": match[2], "resourceHash": match[3],
                "descriptor": None, "descriptorFile": None, "capturedPixelPayloadPresent": False,
                "missingDescriptorScope": "The bind is logged, but this draw's existing dump has no descriptor/pixels. Compiled AutoIV/volume-fog access is listed; captured CP1.y=1 and global83.z=0 leave those branches dormant."}
        item["sourceName"] = slots[slot]["name"]
        if item["descriptorFile"] is not None:
            payload = Path(item["descriptorFile"]["path"]).with_suffix(".buf")
            if payload.is_file():
                item["capturedBufferPayload"] = proof(payload)
        result.append(item)
    return result


def bin_lights(resources, constants):
    binning = next(x for x in resources if x["sourceName"] == "_GlobalBinningBuffer")
    path = Path(binning["capturedBufferPayload"]["path"])
    raw = path.read_bytes()
    b = constants[4]
    tile_start, z_start = words(b, 0)[2:4]
    dimensions = row(b, 2)
    tiles, slices = int(dimensions[1] * dimensions[2]), int(dimensions[3])
    masks, indices = [], []
    for group in range(8):
        tile_mask = z_mask = 0
        for tile in range(tiles):
            tile_mask |= struct.unpack_from("<I", raw, 4 * (tile_start + 8 * tile + group))[0]
        for z in range(slices):
            z_mask |= struct.unpack_from("<I", raw, 4 * (z_start + 8 * z + group))[0]
        mask = tile_mask & z_mask
        masks.append(mask)
        indices.extend(group * 32 + bit for bit in range(32) if mask & (1 << bit))
    records = []
    for index in indices:
        first = 6 + index * 8
        records.append({"nativeIndex": index, "byteOffsetWithinLightCB": first * 16,
            "nprKindUInt32": words(constants[3], first + 3)[3],
            "numericLightKind": row(constants[3], first)[3], "NPR": row(constants[3], first + 4),
            "records": [row(constants[3], first + j) for j in range(8)],
            "recordBits": [words(constants[3], first + j) for j in range(8)]})
    return {"capturedBuffer": binning["capturedBufferPayload"], "tileStart": tile_start, "zStart": z_start,
        "tileCount": tiles, "zSliceCount": slices, "maskUnionWords": masks, "orderedUnionNativeIndices": indices,
        "lights": records, "scope": "Tile-mask union intersected with Z-mask union; original loop visits groups/bits in increasing native index order. This is not live per-outline-pixel membership or validation of the current publisher's enumeration/culling."}


def palette_evidence(resources, instance):
    palette = next(x for x in resources if x["sourceName"] == "_VertexSkinMatrices")
    selected = words(instance, 5)
    flags = words(instance, 4)[3]
    need(flags & 16, "Original selected palette-root branch is no longer active")
    offset = selected[0] * 16
    with Path(palette["capturedBufferPayload"]["path"]).open("rb") as stream:
        stream.seek(offset); raw = stream.read(48)
    need(len(raw) == 48, "Selected root palette exceeds its buffer")
    return {"resource": palette["capturedBufferPayload"], "instance0Flags": flags, "instance0Row5UInt32": selected,
        "selectedRootRow": selected[0], "byteOffset": offset, "bytes": 48,
        "selectedRowsSHA256": hashlib.sha256(raw).hexdigest(), "rows": [row(raw, i) for i in range(3)],
        "worldOrigin": [row(raw, i)[3] for i in range(3)],
        "scope": "Actual PS root-palette w lanes used for radial direction; no head/object pivot guessed. Mapping this captured root to the moving Unity SMR rootBone remains the already-audited actor frame producer's responsibility."}


def run(capture_root):
    links, index = read(LINKS), read(INDEX)
    actor_rows = []
    for actor in ACTORS:
        original_slices, source = source_slices(actor, index)
        reflection = one((r for r in links["reflections"] if r["shader"] == "HGRP/CharacterNPR_Hair"
                          and r["entry"] == actor["reflection"]), "Original Outline reflection missing")
        need(reflection["sha256"].lower() == actor["reflectionSHA"], "Original reflection changed")
        source_resources = reflection_bindings(reflection, (2, 7))
        source_samplers = reflection_bindings(reflection, (0,))
        fetches = accesses(source, source_resources, source_samplers)
        used_slots = sorted(set(x["resourceSlot"] for x in fetches))
        need(set(used_slots) == set(source_resources), "Reassess unused reflected resource identity")
        stamp, event = actor["captures"][1 if actor["actor"] == "Akekuri" else 0]
        cap = one(capture_root.glob(f"FrameAnalysis-2026-11-16-{stamp}-*"), "Unique selected capture required")
        log = cap / "log.txt"; lines = log.read_text(encoding="utf-8-sig").splitlines()
        _, draw = command(lines, event, "DrawIndexedInstanced")
        need("InstanceCount:1," in draw[0] and "StartInstanceLocation:0)" in draw[0], "Actual source instance identity changed")
        constants, bindings = {}, []
        for slot, lock in enumerate(WINDOWS[actor["actor"]]):
            constants[slot], evidence = cbuffer(cap, lines, "PS", event, slot, lock); bindings.append(evidence)
        need(words(constants[2], 5)[2] == 258, "Captured source role owner mask changed")
        role_index = int(math.log2(words(constants[2], 5)[2]) - 8)
        need(role_index == 0 and row(constants[5], 234)[2] == 5., "Captured source Role selector changed")
        resources = resource_evidence(cap, lines, event, actor, source_resources)
        cp = [row(constants[1], 110 + i) for i in range(17)]
        need(cp[1][1] == 1. and cp[8][:3] == [0., 0., 0.] and row(constants[5], 35)[2:] == [1., 1.],
             "Captured CustomTint/AutoRim/forced-scene branch contract changed")
        pipeline = []
        for name, ranges in STAGES[actor["actor"]]:
            chunks = [slice_evidence(source, first - 1, last - 1) for first, last in ranges]
            matched = [x for x in fetches if any(first <= x["line"] <= last for first, last in ranges)]
            pipeline.append({"name": name, "sourceChunks": chunks, "actualResourceAccesses": matched})
        binned = bin_lights(resources, constants)
        expected_kinds = [0, 0, 3, 0, 1, 3, 4] if actor["actor"] == "Akekuri" else [3, 0, 0, 0, 0, 3, 0, 4]
        need([x["nprKindUInt32"] for x in binned["lights"]] == expected_kinds, "Selected Outline native light membership/kind order changed")
        normals = ({
            "materialLightProbeRimNormal": {"source": "palette-origin horizontal radial, y=2^-14 then normalize", "dataflow": live_register_reads(source, "r3", 93)},
            "VSGeometricBiasNormal": {"source": "normalized original v3.xyz, independent of smooth Outline VS raster normal", "dataflow": live_register_reads(source, "r5", 89)},
            "GBufferNormalConsumer": False,
        } if actor["actor"] == "Akekuri" else {
            "materialLightProbeRimNormal": {"source": "Load GBufferTexture1.RG at unexpanded MainClip pixel, oct decode with Y-up XZY order", "dataflow": live_register_reads(source, "r10", 132)},
            "paletteRadialEligibility": {"source": "palette-root horizontal radial; distinct from GBuffer material normal", "dataflow": live_register_reads(source, "r5", 97)},
            "VSGeometricBiasNormal": {"source": "normalized v3.xyz retained only for inline punctual Spot normal bias in this source", "dataflow": live_register_reads(source, "r6", 93)},
            "GBufferNormalConsumer": True,
        })
        actor_rows.append({"actor": actor["actor"], "capture": str(cap), "event": event, "draw": draw[0], "log": proof(log),
            "pixelProgram": original_slices["pixelProgram"], "originalPrelightSlices": original_slices,
            "sourceReflection": {"entry": actor["reflection"], "sha256": reflection["sha256"]},
            "physicalPSConstantBindings": bindings, "capturedSourceResources": resources,
            "capturedSamplers": [dict(sampler(lines, event, "PS", slot), sourceName=source_samplers[slot]["name"])
                                 for slot in sorted(source_samplers)],
            "normalContracts": normals, "selectedRootPalette": palette_evidence(resources, constants[2]),
            "characterParams": cp, "characterParamBits": [words(constants[1], 110 + i) for i in range(17)],
            "capturedBranchContracts": {"CustomTint_CP1y": cp[1][1], "autoIVClipmapBranchNeeded": False,
                "autoRimRGBZero": cp[8][:3] == [0., 0., 0.], "forcedSceneParams2": row(constants[5], 35),
                "directionalShadowStrength": row(constants[5], 34)[0], "roleIndex": role_index,
                "mainAlphaPremultiplyAtMaterialByte24": struct.unpack_from("<f", constants[6], 24)[0],
                "materialVfxColorAdjustmentAtByte48": struct.unpack_from("<f", constants[6], 48)[0],
                "globalFogBranchEnabledByCP12w": cp[12][3] < .5,
                "volumeFogBranchEnabledByGlobal83z": row(constants[1], 83)[2] > 0.,
                "qualification": "These facts bound the locked captures; do not silently apply them when a profile/CP/material producer changes."},
            "sourceScreenInputs": {str(i): row(constants[1], i) for i in [0, 1, 2, 3, 4, 5, 19, 26, 27, 29]},
            "sourceFogGlobals71Through87": {str(i): row(constants[1], i) for i in range(71, 88)},
            "lightBinningUnion": binned, "orderedSourceStages": pipeline,
            "sourcePSHasCubeOrBumpPackedSpecRampConsumer": False,
            "textureAccessScope": "Complete instruction resource accesses are listed, including compiled dormant branches. Captured bound Texture descriptors do not prove pixels; raw/structured .buf files are separately SHA256 recorded."})
    reusable = [
        ("main selector/environment and diffuse-radiance core", [
            ("EndfieldIllumination.hlsl", "EndfieldResolveIlluminationMainLight"),
            ("EndfieldIllumination.hlsl", "EndfieldResolveIlluminationEnvironment"),
            ("EndfieldIllumination.hlsl", "EndfieldEvaluateIllumination")],
         "Reuse low-level functions after supplying the source-qualified normal, shadow/material cutpoints and explicit Outline gates. CP1.y=1 makes current CustomTint producer sufficient; compiled AutoIV clipmap/SH branch still needs original probe resource producers when enabled."),
        ("Outline RD wrapping and gates", [
            ("EndfieldIllumination.hlsl", "EndfieldIlluminationClothHairRampU"),
            ("EndfieldIllumination.hlsl", "EndfieldIlluminationClothHairGates")],
         "Use source Outline light normal. RD is SampleLevel0 at row.5. Supply AO=1, roleG, RD.a and the independent smoothstep(saturate((dot(N,cameraBackward)-.25)*4/3)) as view gate. Current high-level binding's second RD alpha sample is not this source Outline gate."),
        ("Ake LUT / Ard material shadow color", [
            ("EndfieldLighting.hlsl", "EndfieldClothShadowLookup"),
            ("EndfieldIllumination.hlsl", "EndfieldIlluminationSaturation")],
         "Akekuri _SHADOW_LUT_TEX transforms prelight outline RGB to saturated source sRGB coordinates, samples two LOD0 strip slices and scales by.96. Ardelia ref455 has no LUT consumer: material ShadowBrightness/Saturation then.96. Never apply the Forward hair packed map or gloss/line/specular setup."),
        ("main-color composition", [("EndfieldNativeMainComposition.hlsl", "EndfieldNativeMainComposition")],
         "Same brightness-dependent saturation follows source main diffuse/radiance and material alpha factor, before independent CP8 Rim and all punctual lamps. Outline has no main Hair lobe/specular/line, cube, emission or extra CustomTintDefaultRim block."),
        ("AutoRim query/math", [
            ("EndfieldSecondarySpecular.hlsl", "EndfieldSecondaryAutoRimDirection"),
            ("EndfieldSecondarySpecular.hlsl", "EndfieldSecondaryAutoRimViewGate"),
            ("EndfieldSecondarySpecular.hlsl", "EndfieldSecondaryHairAutoRimDepthUV"),
            ("EndfieldSecondarySpecular.hlsl", "EndfieldSecondaryHairAutoRimDepthGate"),
            ("EndfieldSecondarySpecular.hlsl", "EndfieldSecondaryAutoRimColor")],
         "Ake uses palette radial light normal and view-width gate. Ard uses GBuffer light normal and actual point-clamp depth offset at expanded raster UV, but palette radial only for eligibility. CP8.rgb=0 here bounds its color to zero; do not invent a nonzero default or fake palette origin."),
        ("local punctual geometry / default / ramp / Rim direction", [
            ("EndfieldPunctualAttenuation.hlsl", "EndfieldResolvePunctualGeometry"),
            ("EndfieldPunctualDiffuse.hlsl", "EndfieldPunctualDefaultLightColor"),
            ("EndfieldPunctualDiffuse.hlsl", "EndfieldEvaluatePunctualDefault"),
            ("EndfieldPunctualDiffuse.hlsl", "EndfieldPunctualRampGate"),
            ("EndfieldPunctualDiffuse.hlsl", "EndfieldEvaluatePunctualRamp"),
            ("EndfieldPunctual.hlsl", "EndfieldPunctualRimDirection")],
         "A dedicated Outline dispatch can reuse these low-level operations with zero specular product supplied directly, never by invoking an unguarded GGX/hair lobe then multiplying it by zero. NPR2 is zero. Ake NPR3 uses view-width, Ard NPR3 point-depth gate. Source777 precomputes mad(prelightRGB,.96,-.5), so preserve raw prelight RGB for the source NPR3 tint rather than feeding the rounded main energy-color into the Forward Rim color helper. Both Spot9 shadows use carrier WS plus the same PS-normalized interpolated VS normal as Role bias, rather than visibility at expanded screen/background pixels."),
        ("source Spot9 PCF geometry-local consumer", [("EndfieldCharacterSpotShadowFilter.hlsl", "EndfieldCurrentSpotVisibility")],
         "Compare/query shape and carrier/geometric-normal inputs match the candidate reusable kernel; original Spot record/index/current-actor atlas and source-to-preview map must still be explicit. Forward Fur-only macro guards and screen-shadow bindings are not an Outline caller."),
        ("exposure", [("EndfieldIllumination.hlsl", "EndfieldApplyIlluminationExposure")],
         "Once after ordered punctual and optional material color-adjust, before global fog RGB. Final SurfaceType alpha is separately retained.")
    ]
    reuse_rows = [{"part": name, "productionFunctions": [code_reference(file, function) for file, function in functions],
                   "contract": contract} for name, functions, contract in reusable]
    return {"schema": "endfield-outline-pixel-pipeline-source-v1", "passed": True,
        "scope": "Exact source identity/physical input/data-flow audit and bounded production decomposition only. Source instruction chunks and every actual resource access are preserved. No production edit, original whole-PS execution, new normal/carrier geometry, source pixel payload, GPU precision, live cluster membership, animation or final-frame assertion.",
        "wholeOutlineReady": False, "GPUExecuted": False, "fixtureCoverage": "Prelight/Tint/source-alpha and Brow clip only; separate original-fixture report. Remaining stages are source-data-flow/provenance findings, not passing CPU/GPU kernels.",
        "extractor": proof(Path(__file__)), "sourceProgramIndex": proof(INDEX), "sourceProgramLinks": proof(LINKS),
        "actors": actor_rows, "productionReuseCandidates": reuse_rows,
        "highLevelCallsNotReusableAsOutline": [
            {"function": code_reference("EndfieldIlluminationBinding.hlsl", "EndfieldEvaluateNativeMain"),
             "reason": "Builds Forward-family normals/materials, applies Forward view RD sample, specular/hair strand+line and CustomTintDefaultRim. Outline needs its own source normal/material/gate/shadow construction and omits those terms."},
            {"function": code_reference("EndfieldIlluminationBinding.hlsl", "EndfieldApplyBoundPunctual"),
             "reason": "Chooses Forward material family, hair/GGX specular queries and screen visibility. Outline needs specular-free dispatch plus inline carrier Spot9; source NPR4 blends attenuation*npr.x without the current helper's extra normal-directional weighting. Captured NPR4.w=0 makes that specific extra weight1, but does not justify the wrong general caller."},
            {"function": code_reference("EndfieldOverlayFog.hlsl", "EndfieldOverlayFogAlpha"),
             "reason": "Outline global fog changes RGB while its SurfaceType alpha survives. Overlay helper returns a derived alpha attenuation and must not be called as an Outline color or alpha function. Its underlying analytic/height/volume math is a reference for a separately validated RGB consumer."}
        ],
        "minimalNewInterfaces": [
            "Explicit audited Outline material/PS route, independent of _MaterialType; do not enable every existing native Forward asset by name/family.",
            "Carrier positionWS, raw normalized post-skin VS geometric normal, source SMR root-palette origin/current verified bone frame; expanded raster SV_Position kept separate.",
            "Opaque route: unexpanded current MainClip with actual current-camera GPU projection/jitter -> current camera receiver GBuffer RG oct normal and opaque shadow RG Load. Current receiver Normals A2B10G10R10 product exists but is not presently published as an Outline texture; wire valid current-camera/actor resources explicitly.",
            "Transparent route: palette radial main normal and new geometry-local Role4 cross hardware comparisons (±asfloat(0x3f34fdf4)*atlasReciprocal, average4). Existing opaque Gather16 and Fur9 tent are different kernels, even if the depth atlas can be shared.",
            "Both routes: inline carrier/raw-geometric-normal Spot9 resources and exact source record; current per-screen visibility of the opaque surface behind an expanded contour is not an interchangeable input.",
            "A dedicated specular-free ordered Outline NPR dispatcher and source NPR4 blend; keep fog in native lamp order before material color-adjust/exposure.",
            "Optional original global fog RGB producer/consumer: analytic and height globals, current source-qualified frame/camera and volumetric resource when enabled. The captured branch uses CP12.w0, volume83.z0 and recorded near-neutral globals; no identity shortcut is asserted for arbitrary future worlds/profiles.",
            "Previous expanded geometry/motion MRT requires its own true previous pose/view producer. Current shader's one color output does not restore source MRT1 or earlier pass scheduling."
        ]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture-root", type=Path, default=CAPTURES)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    report = run(args.capture_root)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({"passed": True, "actors": len(report["actors"]),
        "sourceStages": [len(x["orderedSourceStages"]) for x in report["actors"]],
        "resourceCounts": [len(x["capturedSourceResources"]) for x in report["actors"]],
        "wholeOutlineReady": False, "output": str(args.output)}, ensure_ascii=True))


if __name__ == "__main__":
    main()
