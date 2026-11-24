#!/usr/bin/env python3
"""Audit real Outline material/texture inputs without Unity, GPU or mutations.

Locks Akekuri draw100 in all three captures and one Ardelia capture2 Hair
Outline draw. This is source-input and serialized-asset evidence, not an
arithmetic oracle, hardware sampler replay, live SHA or full Outline parity.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import shlex
import struct

from ardelia_captured_lighting_audit import command, need, one, proof
from fur_instruction_oracle import disassemble
from fur_resident_hash_audit import crc32c, desc_bytes, hex32, source_payload


REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "Tests~/ZMD_viewer/UnityProject"
CAPTURES = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
INDEX = Path("D:/ZMD_unpack/work/live_capture_20261114/capture-shader-identity-20261115/original-shader-fnv64-index.json")
OUTPUT = PROJECT / "TestResults/AkekuriFurNative/outline-material-inputs-source-audit.json"
VS = "f3b955247775c7bf"
VS_SHA = "4f58c14b26897fb5163ce70705e0b7f3b4e6c292154d56f83ae9e66c829d1061"
PARAMETERS = {
    "_OutlineWidth": (208, 1), "_OutlineOffsetZ": (212, 1),
    "_OutlineColorBrightness": (216, 1), "_OutlineColorSaturation": (220, 1),
    "_OutlineAverageNormal": (224, 1), "_OutlineTintEnable": (236, 1),
    "_OutlineTintColor": (240, 4),
}
ACTORS = (
    dict(actor="Akekuri", material="M_actor_karin_hairt_01", ps="5c9fcb65273d35f5",
         psSHA="a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5",
         nativeEntries=[523], reflection=453,
         reflectionSHA="b2be7340d46971421bf762e5558f02d35ca4d417febdf92b0f50b2bdc08c24f8",
         mask="T_actor_karin_hair_01_ST", maskHash="5e39ccc8",
         maskSHA="1c9e85965de158cde74f149eba11f8e7db96a8f3298f51ddad2e087151029fdf",
         cb=(57088, 512, "0ee438b26e534fe71af29288fd3942a8abf3f643f6e57312c6568daa98692dc4"),
         captures=[("031543", 100), ("031607", 100), ("031629", 100)], baseSlot=16, sampler=1,
         expected=[.5, 0., .35, 1.2, 1., 0.], surface=1.),
    dict(actor="Ardelia", material="M_actor_ardelia_hair_01", ps="75576a00d3d97fdf",
         psSHA="ba531aa9a0bfb47310fa1a1ab793d6aa0381fdf39da7cbcc666cecca91739cbf",
         nativeEntries=[526, 606], reflection=455,
         reflectionSHA="8a31570be29a636e428e7b3b4c7006b7fb94d1b5f40fac3857fefa953712c7c4",
         mask="T_actor_ardelia_hair_01_ST", maskHash="e85f8ae3",
         maskSHA="4d9b382c28adbb215d412410cca5fc813bfd53422b726f759193767472fb818d",
         cb=(454656, 512, "763c788a94abc2ed481a86d6e9b98ed61ab2813dd366d0c4f6729dcbf5c1406c"),
         captures=[("025956", 94)], baseSlot=14, sampler=2,
         expected=[.5, 0., .5, 1.6, 1., 0.], surface=0.),
)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def fnv0(raw):
    value = 0
    for byte in raw:
        value = ((value * 0x100000001B3) ^ byte) & 0xFFFFFFFFFFFFFFFF
    return f"{value:016x}"


def program(index, runtime, sha):
    entry = one((x for x in index if x["runtimeHash"] == runtime), "Unique original shader identity required")
    path = Path(entry["path"])
    evidence = proof(path)
    need(evidence["sha256"] == sha == entry["sha256"], "Original shader SHA changed")
    need(fnv0(path.read_bytes()) == runtime, "Original DXBC FNV-0 does not match runtime bind hash")
    return {"runtimeHash": runtime, "source": evidence,
            "runtimeBytecodePayloadExported": False}, disassemble(path, sha, 0x80)


def instructions(lines, predicate):
    return [{"line": i + 1, "instruction": s.strip()} for i, s in enumerate(lines) if predicate(s.strip())]


def cbuffer(capture, lines, stage, event, slot, lock):
    line, block = command(lines, event, stage + "SetConstantBuffers1", slot)
    need(len(block) == 2, "Unexpected selected CB binding shape")
    match = re.fullmatch(r"\s+\d+: resource=(0x[\da-fA-F]+) hash=([\da-f]{8}) first_constant=(\d+) num_constants=(\d+)", block[1])
    need(match is not None, "Selected physical CB window is unavailable")
    resource, hash32, first, count = match.groups()
    offset, length = int(first) * 16, int(count) * 16
    path = one(capture.glob(f"{event:06d}-{stage.lower()}-cb{slot}={hash32}-vs={VS}-ps=*.buf"), "Unique selected CB pool required")
    raw = path.read_bytes()[offset:offset + length]
    digest = hashlib.sha256(raw).hexdigest()
    need(len(raw) == length, "Selected CB window exceeds captured pool")
    if lock is not None:
        need((offset, length, digest) == lock, "Original selected material CB window changed")
    return raw, {"stage": stage, "slot": slot, "bindingLogLine": line, "resource": resource,
        "resourceHash": hash32, "firstConstant": int(first), "numConstants": int(count),
        "windowByteOffset": offset, "windowBytes": length, "windowSHA256": digest, "physicalPool": proof(path)}


def resource(capture, lines, event, stage, slot, ps):
    line, block = command(lines, event, stage + "SetShaderResources", 0)
    matches = [(line + i, re.fullmatch(rf"\s+{slot}: view=(0x[\da-fA-F]+) resource=(0x[\da-fA-F]+) hash=([\da-f]{{8}})", s))
               for i, s in enumerate(block) if re.match(rf"\s+{slot}: ", s)]
    log_line, match = one(matches, "Unique texture binding required")
    need(match is not None, "Texture binding is not decoded")
    view, handle, hash32 = match.groups()
    path = one(capture.glob(f"{event:06d}-{stage.lower()}-t{slot}={hash32}-vs={VS}-ps={ps}.dsc"), "Texture descriptor missing")
    descriptor = dict(x.split("=", 1) for x in shlex.split(path.read_text(encoding="utf-8-sig")))
    siblings = sorted(p.suffix for p in capture.glob(path.stem + ".*"))
    return {"stage": stage, "slot": slot, "resourceLogLine": log_line, "view": view,
        "resource": handle, "resourceHash": hash32, "descriptor": descriptor, "descriptorFile": proof(path),
        "capturedPixelPayloadPresent": any(x in (".dds", ".buf", ".bin") for x in siblings)}


def sampler(lines, event, stage, slot):
    first, block = command(lines, event, stage + "SetSamplers", 0)
    i, match = one(((i, re.fullmatch(rf"\s+{slot}: handle=(0x[\da-fA-F]+)", s))
                   for i, s in enumerate(block) if re.match(rf"\s+{slot}: ", s)), "Sampler handle missing")
    need(match is not None, "Unexpected sampler record")
    return {"stage": stage, "slot": slot, "logLine": first + i, "handle": match[1]}


def original_inputs(actor, link_data):
    root = PROJECT / "Assets/EndfieldLocal" / actor["actor"]
    source = root / "material_properties.json"
    material = one((m for m in read(source)["materials"] if m["name"] == actor["material"]), "Source material missing")
    slots = {t["slot"]: t for t in material["texture_slots"]}
    floats = {t["name"]: t["value"] for t in material["floats"]}
    need(slots["_OutlineMask"]["texture_name"] == actor["mask"], "Original OutlineMask material identity changed")
    need(floats["_SurfaceType"] == actor["surface"] and floats["_EnableOutline"] == floats["_EnableOutlineMask"] == 1,
         "Selected source surface/Outline authoring state changed")
    need("_OutlineStrength" not in floats, "A source Strength control now exists; reassess the adapter")
    payload_path = root / "OriginalTextures/unity_texture_payloads.json"
    payload = one((t for t in read(payload_path)["textures"] if t["name"] == actor["mask"]), "Original mask payload missing")
    raw, payload_proof = source_payload(payload_path.parent, payload)
    need(payload_proof["sha256"].lower() == actor["maskSHA"] and payload["width"] == payload["height"] == 512
         and payload["mipCount"] == 10 and not payload["sRGB"], "Original mask layout/hash changed")
    source_links = [x for x in link_data["links"] if x["shader"] == "HGRP/CharacterNPR_Hair"
                    and all(any(y["sha256"].lower() == q for y in x["dxbc"]) for q in (VS_SHA, actor["psSHA"]))]
    need(sorted(x["nativeEntry"] for x in source_links) == actor["nativeEntries"], "Selected exact program-pair links changed")
    need(all(x["passName"] == "CharacterOutline" and x["parameterEntry"] == actor["reflection"] for x in source_links),
         "Exact bytecode-pair links no longer select this Outline reflection")
    reflection = one((r for r in link_data["reflections"] if r["shader"] == "HGRP/CharacterNPR_Hair"
                      and r["entry"] == actor["reflection"]), "Selected reflection missing")
    need(reflection["sha256"].lower() == actor["reflectionSHA"], "Original reflection SHA changed")
    material_cb = one((c for c in reflection["constantBuffers"] if c["name"] == "UnityPerMaterial"), "Material reflection missing")
    parameters = {p["name"]: p for p in material_cb["parameters"]}
    for name, (offset, width) in PARAMETERS.items():
        need(parameters[name]["byteOffset"] == offset and parameters[name]["columns"] == width,
             "Original Outline parameter offset changed: " + name)
    need("_OutlineStrength" not in parameters, "Unexpected reflected source Strength")
    samplers = [b for s in reflection["descriptorSets"] for b in s["bindings"]
                if b["name"] == "s_linear_repeat_sampler"]
    need(len(samplers) == 1 and samplers[0]["packedInfo"] == 65537, "Original explicit sampler differs")
    return root, material, slots, floats, raw, payload, {
        "material": material["name"], "sourceFile": proof(source), "shader": material["shader_name"],
        "identityScope": "Selected program variant, source material surface/authoring state and exact texture names corroborate this material; capture does not export the original Unity Material object/PPtr.",
        "outlineAuthoringFloats": {k: v for k, v in floats.items() if "Outline" in k},
        "selectedTextureSlots": {k: slots[k] for k in ("_BaseMap", "_OutlineMask", "_HairBrowMask") if k in slots},
        "payloadManifest": proof(payload_path), "maskPayload": payload_proof,
        "maskMipLayout": payload["mips"], "reflectionEntry": actor["reflection"],
        "originalReflectionBlobSHA256": reflection["sha256"], "reflectionMaterialCBBytes": material_cb["size"],
        "selectedParameters": {name: parameters[name] for name in PARAMETERS},
        "originalStrengthParameterPresent": False, "linearRepeatSamplerReflection": samplers[0],
        "exactProgramPairLinks": [{k: v for k, v in x.items() if k != "dxbc"} for x in source_links],
        "nativeLinkAmbiguity": "One bytecode pair may be shared by serialized keyword rows; preserve all exact matches instead of inventing a unique runtime keyword state."
    }


def current_asset(actor, root, source_raw):
    mat_path = root / "Materials" / (actor["material"] + ".mat")
    text = mat_path.read_text(encoding="utf-8-sig")
    block = re.search(r"^    - _OutlineMask:\n(.*?)(?=^    - |^    m_|\Z)", text, re.M | re.S)
    need(block is not None, "Current material OutlineMask slot missing")
    guid = re.search(r"guid: ([\da-f]{32})", block[1])[1]
    asset_path = root / "SourceTextures" / (actor["mask"] + ".asset")
    meta_path = asset_path.with_suffix(".asset.meta")
    need(re.search(r"^guid: ([\da-f]{32})$", meta_path.read_text(), re.M)[1] == guid, "Current mask GUID does not bind the source texture asset")
    asset = asset_path.read_text(encoding="utf-8-sig")
    inline = re.search(r"^  _typelessdata: ([\da-fA-F]+)$", asset, re.M)
    need(inline is not None, "Expected inline current compressed mask bytes")
    current_raw = bytes.fromhex(inline[1])
    need(current_raw == source_raw, "Current serialized mask bytes differ from the complete original payload")
    fields = {name: float(re.search(r"^\s+" + name + r": ([^\n]+)$", asset, re.M)[1]) for name in (
        "m_Width", "m_Height", "m_TextureFormat", "m_MipCount", "m_ColorSpace", "m_FilterMode", "m_MipBias", "m_WrapU", "m_WrapV")}
    need([fields[k] for k in ("m_Width", "m_Height", "m_TextureFormat", "m_MipCount", "m_ColorSpace")] == [512, 512, 25, 10, 0],
         "Current texture serialized layout/color-space differs")
    scalars = {}
    for name, value in re.findall(r"^    - (_[A-Za-z0-9_]+): ([^\n{]+)$", text, re.M):
        try: scalars[name] = float(value)
        except ValueError: pass
    return {"material": proof(mat_path), "maskAsset": proof(asset_path), "maskMeta": proof(meta_path),
        "maskGUID": guid, "maskTextureEnv": block[1].strip(), "compressedPayloadSHA256": hashlib.sha256(current_raw).hexdigest(),
        "fullOriginalCompressedBytesEqual": True, "textureSettings": fields,
        "outlineScalars": {k: v for k, v in scalars.items() if "Outline" in k},
        "scope": "Saved YAML material binding and Texture2D compressed payload only; no live MPB/renderer override or actual GPU residency is asserted."}


def capability_observations(paths, actors):
    """Observe the current module/caller chain without treating a token in a
    declaration, comment or resource-free helper as proof of a live consumer.
    These are code observations only; source evidence remains independently
    locked by the original program/CB/texture checks in run().
    """
    def clean(text):
        return re.sub(r"//[^\n]*|/\*.*?\*/", "", text, flags=re.S)

    code = {name: clean(path.read_text(encoding="utf-8-sig")) for name, path in paths.items()}
    flat = {name: re.sub(r"\s+", "", text) for name, text in code.items()}
    native, wrapper, prelight = flat["native"], flat["outline"], flat["prelight"]
    shader, importer = code["shader"], flat["importer"]
    native_include = '#include"EndfieldOutlineNative.hlsl"' in wrapper
    module_includes = {name: '#include"' + filename + '"' in native
        for name, filename in (("geometry", "EndfieldOutlineGeometry.hlsl"),
                               ("lighting", "EndfieldOutlineLighting.hlsl"),
                               ("role4", "EndfieldOutlineRole4.hlsl"),
                               ("spot", "EndfieldOutlineSpot.hlsl"),
                               ("fog", "EndfieldOutlineFog.hlsl"))}
    module_includes["prelight"] = '#include"EndfieldOutlinePrelight.hlsl"' in flat["lighting"]
    module_includes["fogNoVolume"] = '#include"EndfieldOutlineFogNoVolume.hlsl"' in flat["fog"]
    dedicated_dispatch = (native_include and '#ifdefined(ENDFIELD_LATE_HAIR_OUTLINE)' in wrapper
        and 'if(_OutlineNative>.5)' in wrapper
        and 'returnEndfieldOutlineNativeFragment(' in wrapper)
    shared_mask = ('output.uv=TRANSFORM_TEX(input.uv,_BaseMap);' in wrapper
        and 'input.smoothNormalTS,output.uv)' in wrapper
        and 'SAMPLE_TEXTURE2D_LOD(_OutlineMask,sampler_LinearRepeat,sharedUV,0).rg' in native)
    native_base = 'baseSample=ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BaseMap,sampler_LinearRepeat,uv)' in native
    prelight_call = 'EndfieldOutlinePrelight(baseSample,_BaseColor,_OutlineColorBrightness,_OutlineColorSaturation,_OutlineTintEnable,_OutlineTintColor)' in native
    tint_replace = 'outline=tintEnable!=0.0?tintColor.rgb:outline;' in prelight
    final_alpha = ('EndfieldOutlineFinalAlpha(prelight.a,_Surface)' in native
        and 'returnsurfaceType==1.0?sourceOpacity:1.0;' in prelight
        and 'alpha=saturate(dot(baseSample.aa,baseColor.aa));' in prelight)
    geometry_call = ('EndfieldOutlineNativeGeometry(' in native
        and 'floatEndfieldOutlineNativeHalfFov(floatprojectionY)' in flat["geometry"]
        and 'precisefloattangent=-1.0/projectionY;' in flat["geometry"])
    role4_call = ('visibility.rawGeometryRole4=EndfieldOutlineRole4Raw(carrierWS,frame.sourceNormalizedBiasNormalWS);' in native
        and 'result.roleG=mad(scene.directionalShadowStrength,visibility.rawGeometryRole4-1.0,1.0);' in flat["lighting"])
    main_call = 'EndfieldOutlineAkeEvaluateMain(' in native
    punctual_call = ('EndfieldOutlineNativePunctual(frame,cp,main,color)' in native
        and 'EndfieldOutlineSpotVisibility(' in native
        and 'EndfieldOutlineAkeApplyPunctual(' in native)
    fog_call = ('EndfieldOutlineFog(sourcePosition,fog)' in native
        and 'EndfieldOutlineFogRGBApply(color,fog)' in native)
    # Definition-only Brow helpers are deliberately not searched here.
    # Ardelia's opaque caller requires a real sampling/clip call site outside
    # EndfieldOutlinePrelight.hlsl, plus its separate GBuffer/main pipeline.
    brow_caller = ('EndfieldOutlineBrowSample(' in native + wrapper
        or re.search(r"(?:SAMPLE_TEXTURE2D|\.SampleBias)[^;]*_HairBrowMask", code["native"] + code["outline"]) is not None)
    opaque_gbuffer_caller = re.search(r"(?:SAMPLE_TEXTURE2D\w*|LOAD_TEXTURE2D\w*)\([^;]*_GBuffer|_GBuffer\w*\.Load\(", native + wrapper) is not None
    ardelia_opaque_caller = bool(brow_caller and opaque_gbuffer_caller)
    property_tint = re.search(r"\b_OutlineTintEnable\s*\(", shader) is not None
    direct_tint = 'MapColor("_OutlineTintColor","_OutlineTintColor")' in importer
    direct_enable = 'MapFloat("_OutlineTintEnable","_OutlineTintEnable",SourceFloat("_OutlineTintEnable"))' in importer
    aliased_tint = 'MapColor("_OutlineTintColor","_OutlineColor")' in importer
    installer_native = 'material.SetFloat("_OutlineNative",1);' in flat["akeInstaller"]
    feature_bind = ('EndfieldOutlineCameraInputs.TryBind(' in flat["overlayFeature"]
        and 'EndfieldOutlineShadowInputs.TryBind(' in flat["overlayFeature"]
        and 'data.roleDepth=shadow.RoleDepthAtlas;' in flat["overlayFeature"]
        and 'data.spotDepth=shadow.PunctualDepthAtlas;' in flat["overlayFeature"])
    transparent_guard = '_MaterialType==3.0&&_Surface==1.0' in native
    subset_gate = ('_EndfieldCharacterParams1.y>=.5' in native
        and '!any(_EndfieldCharacterParams8.rgb!=0.0)' in native
        and '_EnableVFXColorAdjustment==0.0' in native
        and '_EndfieldForcedSceneShadow.x>.5' in native)
    code_chain = all(module_includes.values()) and all((dedicated_dispatch, geometry_call,
        shared_mask, native_base, prelight_call, tint_replace, final_alpha, role4_call,
        main_call, punctual_call, fog_call, installer_native, feature_bind, transparent_guard, subset_gate))
    capabilities = {
        "observationScope": "Static current-module include/call-site and editor/feature wiring observations. Not HLSL execution, saved/live gate equality, shader readiness, actual raster or frame-parity validation.",
        "trackedRuntimeModuleIncludes": module_includes,
        "dedicatedNativeDispatchPresent": dedicated_dispatch,
        "currentMaskUsesSharedBaseUVAndLOD0": shared_mask,
        "nativeMaskUsesExplicitLinearRepeat": shared_mask,
        "nativeGeometryModuleCalled": geometry_call,
        "sourceTintEnableShaderPropertyPresent": property_tint,
        "currentTintColorDeclaredButNotUsedByOutline": '_OutlineTintColor' in code["input"] and not prelight_call,
        "importerAliasesTintToColorMultiplier": aliased_tint,
        "importerDirectTintColorMapping": direct_tint,
        "importerDirectTintEnableMapping": direct_enable,
        "nativePrelightUsesNonzeroReplacementTint": prelight_call and tint_replace,
        "nativePrelightAndExactSurfaceAlphaCalled": prelight_call and final_alpha,
        "nativeLateHairAlphaAuthoringGate": '_LateHairOutlineNativeAlpha>0.5' in wrapper,
        "legacyLateHairAlphaBranchPresent": '_LateHairOutlineNativeAlpha>0.5' in wrapper,
        "nativeBaseSamplingOnlyInsideConditionalLateHairPath": '?ENDFIELD_SAMPLE_NATIVE_TEXTURE2D(_BaseMap' in wrapper and not native_base,
        "nativeBaseSamplingIndependentOfLegacyAlpha": native_base,
        "nativeRole4RawAndOneMainStrengthCallPresent": role4_call,
        "nativeMainAndOrderedPunctualCallsPresent": main_call and punctual_call,
        "nativeRGBOnlyFogCallPresent": fog_call,
        "currentCameraRoleSpotProducerBindingPresent": feature_bind,
        "akeInstallerWritesNativeGate": installer_native,
        "akeNativeGuardedCodeChainPresent": code_chain,
        "browLowLevelHelpersPresent": 'EndfieldOutlineBrowSample(' in prelight and 'EndfieldOutlineBrowSurvives(' in prelight,
        "outlineFragmentBrowConsumerPresent": bool(brow_caller),
        "opaqueGBufferSamplingCallerPresent": opaque_gbuffer_caller,
        "ardeliaOpaqueNativeCallerInstalled": ardelia_opaque_caller,
    }
    support = {}
    for actor in actors:
        name = actor["actor"]
        scalars = actor["currentSavedAsset"]["outlineScalars"]
        support[name] = {
            "sourceNativeEntries": ACTORS[0 if name == "Akekuri" else 1]["nativeEntries"],
            "sourceSurfaceType": ACTORS[0 if name == "Akekuri" else 1]["surface"],
            "savedNativeGate": scalars.get("_OutlineNative", 0.),
            "savedLegacyLateHairAlphaGate": scalars.get("_LateHairOutlineNativeAlpha", 0.),
            "gateDefaultQualification": "Missing saved scalar resolves to the current shader property default0. This reads disk YAML, not the live material/MPB or an in-flight scene configuration.",
            "guardedNativeCodeSupported": bool(code_chain) if name == "Akekuri" else ardelia_opaque_caller,
            "scope": ("Ake native523/ref453 transparent CustomTint subset: geometry/shared-UV mask, source prelight/Tint/Surface alpha, Role4/Main, ordered punctual/Spot and no-volume RGB fog are statically connected. AutoIV, nonzero AutoRim, material VFX color adjustment and unforced scene shadow/temporal camera producers remain separate guards. Code support does not imply the saved gate is enabled or that this offline audit rendered it."
                if name == "Akekuri" else
                "Ardelia selected draw94 is opaque and needs its GBuffer normal/main path and Brow sampling/clip caller. Shared geometry/prelight/Brow arithmetic helpers do not install that caller. The current transparent-only native input guard excludes this surface0 comparison."),
            "actualRenderingValidatedByThisAudit": False,
        }
    brow_report = PROJECT / "TestResults/ArdeliaFurSource/brow-default-white-hash-audit.json"
    if brow_report.exists():
        evidence = read(brow_report)
        support["Ardelia"]["defaultBrowCandidateEvidence"] = {"report": proof(brow_report),
            "classification": evidence.get("classification"),
            "capturedPixelPayloadPresent": evidence.get("conclusions", {}).get("capturedPixelPayloadPresent"),
            "qualification": "Separate source-default/current-dump-hash corroboration strengthens the white candidate; it neither supplies captured pixels nor installs the missing opaque Brow consumer."}
    return capabilities, support


def run(capture_root):
    need(crc32c(b"123456789") == 0xE3069283, "CRC32C check vector failed")
    index, links = read(INDEX), read(LINKS)
    vertex, vs_lines = program(index, VS, VS_SHA)
    uv = one(instructions(vs_lines, lambda s: s.startswith("mad r6.xy, v1.xyxx, cb3[10].xyxx, cb3[10].zwzz")), "Shared UV transform changed")
    mask_sample = one(instructions(vs_lines, lambda s: s.startswith("sample_l_") and " t1." in s), "Unique VS mask sample required")
    need(mask_sample["instruction"] == "sample_l_indexable(texture2d)(float,float,float,float) r6.zw, r6.xyxx, t1.zwxy, s0, l(0x00000000)",
         "Original mask channels/sampler/LOD changed")
    need(not any("cb3[" in s for s in vs_lines if re.search(r"cb3\[(?!10\]|13\]|14\])", s)),
         "New material VS inputs require a renewed independent-ST audit")
    actors = []
    for actor in ACTORS:
        root, material, slots, floats, payload_raw, payload, source = original_inputs(actor, links)
        pixel, ps_lines = program(index, actor["ps"], actor["psSHA"])
        base_sample = one(instructions(ps_lines, lambda s: s.startswith("sample_b_") and f"t{actor['baseSlot']}.xyzw, s{actor['sampler']}, cb1[26].x" in s),
                          "Original BaseMap SampleBias input changed")
        color_slice = instructions(ps_lines, lambda s: any(k in s for k in ("cb6[13].z", "cb6[13].w", "cb6[14].w", "cb6[15].xyz")))
        need(any(s["instruction"].startswith("movc") and "cb6[15].xyz" in s["instruction"] for s in color_slice),
             "Native Outline tint no longer conditionally replaces color")
        capture_rows = []
        for stamp, event in actor["captures"]:
            cap = one(capture_root.glob(f"FrameAnalysis-2026-11-16-{stamp}-*"), "Unique capture required")
            log = cap / "log.txt"
            lines = log.read_text(encoding="utf-8-sig").splitlines()
            program_bindings = []
            for stage, runtime in (("VS", VS), ("PS", actor["ps"])):
                line, block = command(lines, event, stage + "SetShader")
                need(block[0].endswith("hash=" + runtime), "Selected Outline source shader changed")
                program_bindings.append({"stage": stage, "runtimeHash": runtime, "logLine": line})
            vs_cb, vs_evidence = cbuffer(cap, lines, "VS", event, 3, actor["cb"])
            ps_cb, ps_evidence = cbuffer(cap, lines, "PS", event, 6, actor["cb"])
            need(vs_cb == ps_cb, "VS and PS no longer share this material window")
            values = []
            for name, (offset, count) in PARAMETERS.items():
                v = list(struct.unpack_from("<" + "f" * count, vs_cb, offset))
                values.append({"name": name, "relativeByteOffset": offset, "physicalByteOffset": actor["cb"][0] + offset,
                    "cbRegister": f"cb3[{offset // 16}] / cb6[{offset // 16}]", "component": "xyzw"[(offset % 16) // 4: (offset % 16) // 4 + count], "value": v})
            need(max(abs(values[i]["value"][0] - x) for i, x in enumerate(actor["expected"])) < 5e-7
                 and values[-1]["value"] == [0., 0., 0., 0.], "Original captured Outline parameter values changed")
            st = list(struct.unpack_from("<4f", vs_cb, 160))
            need(st == [1., 1., 0., 0.], "Captured shared BaseUV ST changed")
            need(struct.unpack_from("<f", vs_cb, 32)[0] == actor["surface"], "Original source SurfaceType changed")
            bound = resource(cap, lines, event, "VS", 1, actor["ps"])
            desc = bound["descriptor"]
            need(bound["resourceHash"] == actor["maskHash"] and desc["format"] == "BC7_UNORM"
                 and [int(desc[k]) for k in ("width", "height", "mips")] == [512, 512, 10], "Captured mask descriptor changed")
            top = payload_raw[:payload["mips"][0]["bytes"]]
            descriptor = desc_bytes(desc)
            computed = hex32(crc32c(descriptor, crc32c(top)))
            need(computed == bound["resourceHash"], "Original top-mip creation CRC does not match the bound mask")
            need(hex32(crc32c(descriptor, crc32c(bytes([top[0] ^ 1]) + top[1:])) ) != computed,
                 "Changed top mip unexpectedly preserves creation CRC")
            vs_sampler = sampler(lines, event, "VS", 0)
            ps_sampler = sampler(lines, event, "PS", actor["sampler"])
            need(vs_sampler["handle"] == ps_sampler["handle"], "VS mask and PS base no longer use the same sampler handle")
            global_cb, global_evidence = cbuffer(cap, lines, "PS", event, 1, None)
            mip_bias = struct.unpack_from("<f", global_cb, 26 * 16)[0]
            need(mip_bias == -1., "Captured PS native surface mip bias changed")
            bound.update({"sourceFirstMip": 0, "topMipBytes": len(top), "topMipSHA256": hashlib.sha256(top).hexdigest(),
                "topMipPlusCreationDescriptorCRC32C": computed, "sourceFullPayloadSHA256": hashlib.sha256(payload_raw).hexdigest(),
                "fullPayloadMipsVerifiedAgainstManifest": True, "capturedLowerMipContentsProven": False,
                "runtimeUpdatedPixelsProven": False})
            row = {"capture": str(cap), "event": event, "log": proof(log), "programBindings": program_bindings,
                "materialConstantBindings": [vs_evidence, ps_evidence], "capturedParameters": values,
                "baseColor": {"relativeByteOffset": 96, "physicalByteOffset": actor["cb"][0] + 96,
                              "value": list(struct.unpack_from("<4f", vs_cb, 96))},
                "sharedUVST": {"byteOffset": 160, "physicalByteOffset": actor["cb"][0] + 160, "value": st},
                "surfaceType": {"relativeByteOffset": 32, "physicalByteOffset": actor["cb"][0] + 32, "value": actor["surface"]},
                "maskBinding": bound, "baseBinding": resource(cap, lines, event, "PS", actor["baseSlot"], actor["ps"]),
                "samplers": [vs_sampler, ps_sampler], "sameVSAndPSLinearRepeatHandle": True,
                "PSGlobalMipBias": mip_bias, "PSGlobalCB": global_evidence}
            if actor["actor"] == "Ardelia":
                row["browMaskBinding"] = resource(cap, lines, event, "PS", 15, actor["ps"])
                row["browThreshold"] = {"relativeByteOffset": 192, "physicalByteOffset": actor["cb"][0] + 192,
                                        "value": struct.unpack_from("<f", vs_cb, 192)[0]}
            capture_rows.append(row)
        actors.append({"actor": actor["actor"], "source": source, "vertexProgram": vertex, "pixelProgram": pixel,
            "originalBaseSample": base_sample, "originalTintInstructions": color_slice,
            "originalAlphaInstructions": instructions(ps_lines, lambda s: "dp2_sat" in s or "o0.w" in s or "cb6[2].x" in s),
            "originalBrowMaskInstructions": instructions(ps_lines, lambda s: ("t15.yxzw" in s or "cb6[12].x" in s or "discard_" in s)) if actor["actor"] == "Ardelia" else [],
            "captures": capture_rows, "currentSavedAsset": current_asset(actor, root, payload_raw)})
    paths = {name: REPO / "ZMD_URP/Runtime/Shaders" / filename for name, filename in (
        ("outline", "EndfieldOutline.hlsl"), ("geometry", "EndfieldOutlineGeometry.hlsl"),
        ("prelight", "EndfieldOutlinePrelight.hlsl"), ("lighting", "EndfieldOutlineLighting.hlsl"),
        ("native", "EndfieldOutlineNative.hlsl"), ("role4", "EndfieldOutlineRole4.hlsl"),
        ("spot", "EndfieldOutlineSpot.hlsl"), ("fog", "EndfieldOutlineFog.hlsl"),
        ("fogNoVolume", "EndfieldOutlineFogNoVolume.hlsl"),
        ("input", "EndfieldInput.hlsl"), ("shader", "EndfieldCharacter.shader"))}
    paths.update({"importer": REPO / "ZMD_viewer/Editor/EndfieldFormalActorImporter.cs",
        "akeInstaller": REPO / "ZMD_viewer/Editor/EndfieldAkekuriCapturedOutline.cs",
        "overlayFeature": REPO / "ZMD_URP/Runtime/Universal/EndfieldCharacterOverlayRendererFeature.cs",
        "cameraProducer": REPO / "ZMD_URP/Runtime/Universal/EndfieldOutlineCameraInputs.cs",
        "shadowProducer": REPO / "ZMD_URP/Runtime/Universal/EndfieldOutlineShadowInputs.cs"})
    ini = capture_root / "d3dx.ini"
    settings = ini.read_text(encoding="utf-8-sig")
    need(re.search(r"(?m)^texture_hash\s*=\s*0\s*$", settings)
         and re.search(r"(?m)^track_texture_updates\s*=\s*0\s*$", settings), "Cached hash/update configuration changed")
    capabilities, actor_support = capability_observations(paths, actors)
    gaps = []
    if not all((capabilities["sourceTintEnableShaderPropertyPresent"], capabilities["importerDirectTintColorMapping"],
                capabilities["importerDirectTintEnableMapping"], capabilities["nativePrelightUsesNonzeroReplacementTint"])):
        gaps.append("The current source TintEnable/TintColor property, direct importer mapping or native replacement-Tint caller chain is incomplete; inspect the per-module observations.")
    gaps.append("Source has no OutlineStrength CB scalar. The connected native route keeps Strength as an authoring/draw gate and derives opacity from the exact source SurfaceType path; the non-native legacy fallback still uses Strength alpha. Source _Outline=0 does not disable actual draw100.")
    if not capabilities["akeNativeGuardedCodeChainPresent"]:
        gaps.append("The guarded Ake native523 include/call-site/editor/feature chain is not complete according to this static observation; this is separate from the locked source evidence.")
    elif actor_support["Akekuri"]["savedNativeGate"] <= .5:
        gaps.append("The Ake native523 guarded code chain is present, but the disk material snapshot still resolves _OutlineNative=0. This audit does not observe the in-flight/live configuration or mark deployment accepted; the native BaseMap SampleBias and exact Surface alpha no longer depend on the legacy LateHairAlpha switch.")
    if not capabilities["outlineFragmentBrowConsumerPresent"]:
        gaps.append("Ardelia opaque draw94 remains open: low-level Brow sampling/coverage helpers exist, but no actual opaque Outline caller combines them with its GBuffer normal/main path. Source-default/current-dump-hash evidence supports a uniform-white Brow candidate; no captured pixel payload exists, and that candidate does not by itself install the missing consumer.")
    gaps.extend([
        "Ake support is the current guarded transparent CustomTint/no-volume/forced-scene subset. Nonzero AutoRim, AutoIV, material VFX color adjustment and temporal camera producers are not implicitly supported by a module include or helper definition.",
        "Replacement-Tint arithmetic and direct property mapping are present, but both locked captures have TintEnable0/TintColor0. This audit does not prove source-authored nonzero Tint color serialization, a captured enabled-Tint variant or its image parity.",
        "This offline material-input audit does not execute the now-connected native geometry/prelight/Main/Role4/Spot/Fog caller. Actual complete deployment, raster coverage, repeated scene output and resource ownership require their own validation; source draw98/Floor101, original two-MRT sequencing and full-frame parity remain open.",
        "Creation CRC32C covers only source top mip plus creation descriptor and is non-cryptographic. Complete lower source mip hashes and current serialized bytes match their manifests, but capture descriptors do not expose lower/runtime-updated texture pixels."
    ])
    return {"schema": "endfield-outline-material-inputs-source-v1", "passed": True,
        "scope": "Pure offline source-program/reflection, selected captured physical CB/SRV/sampler identity and current serialized compressed-asset audit. Passing means these inputs were reconstructed and checked, not production Outline parity. No Unity/GPU, new frame, shader patch, BSDF execution, arithmetic oracle or production edit.",
        "wholeOutlineReady": False, "liveProgramSHA256Proven": False, "capturedTextureByteSHA256Proven": False,
        "extractor": proof(Path(__file__)), "programIndex": proof(INDEX), "exactProgramLinks": proof(LINKS),
        "cachedHashSettings": {**proof(ini), "texture_hash": 0, "track_texture_updates": 0,
            "qualification": "Current cached configuration corroboration; not independently proven historical capture configuration."},
        "sharedVertexInputContract": {
            "uvInstruction": uv, "maskSample": mask_sample,
            "maskChannels": {"R": "Raster and current/previous expanded XY width multiplier (sample destination r6.z from t1.zwxy.z).",
                             "G": "View-depth offset multiplier before perspective/orthographic projection (r6.w from t1.zwxy.w).",
                             "B": "Not consumed by this selected Outline VS/PS mask path.", "A": "Not consumed by this selected Outline VS/PS mask path."},
            "uv": "TEXCOORD0 -> shared cb3[10].xy scale + .zw offset -> VS OutlineMask LOD0 and PS BaseMap UV. Independent OutlineMask ST has no separate consumer in this selected VS.",
            "stSemanticQualification": "All locked captured/source ST values are identity. cb3[10] is identified as the shared BaseUV transform by its VS output feeding the PS BaseMap sampler; no captured non-identity perturbation independently names its authoring property. Do not infer independent OutlineMask ST consumption from a serialized texture-env field.",
            "lod": "Explicit SampleLevel(0), no global bias/derivatives; source first mip0 here. Do not inherit Akekuri FurMap mip2 residency.",
            "sampler": "Original reflection names linear_repeat; VS s0 and PS surface sampler handles match within each draw. Captures contain handles, not a full independently dumped D3D sampler descriptor.",
            "depthScope": "All locked materials have OffsetZ=0, so source instruction reads prove G's semantic role, not a visible nonzero-depth effect in these snapshots."},
        "actors": actors, "currentProductionFiles": {k: proof(p) for k, p in paths.items()},
        "currentCapabilityObservations": capabilities, "actorCapabilityScopes": actor_support,
        "tintMappingObservation": {"currentDirectColorMapping": capabilities["importerDirectTintColorMapping"],
            "currentDirectEnableMapping": capabilities["importerDirectTintEnableMapping"],
            "oldColorMultiplierAliasPresent": capabilities["importerAliasesTintToColorMultiplier"],
            "nativeReplacementSemanticsPresent": capabilities["nativePrelightUsesNonzeroReplacementTint"],
            "capturedTintState": "Both locked captured material CBs have TintEnable0/TintColor0. Their saved material DTOs can omit these overrides; the Ake installer separately verifies the real captured CB and requires matching target zeros without inventing a DTO alias."},
        "remainingGaps": gaps}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture-root", type=Path, default=CAPTURES)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    result = run(args.capture_root)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2, ensure_ascii=False, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({"passed": result["passed"], "actors": len(result["actors"]),
        "captures": sum(len(x["captures"]) for x in result["actors"]), "wholeOutlineReady": False,
        "capabilities": result["currentCapabilityObservations"], "output": str(args.output)}, ensure_ascii=True))


if __name__ == "__main__":
    main()
