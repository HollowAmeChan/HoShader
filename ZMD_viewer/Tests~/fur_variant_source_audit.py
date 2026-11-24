#!/usr/bin/env python3
"""Audit live Ardelia Fur Dye/Noise source contracts without launching Unity.

Original arithmetic slices run on injected, already-decoded texture values.
This is not GPU sampler, full-stage, original-atlas or final-image parity.
"""
from __future__ import annotations
import argparse
import itertools
import json
from pathlib import Path
import re
import shlex
import struct

from PIL import Image

from fur_instruction_oracle import SOURCE_ROOT, SliceMachine, disassemble, f32, sat, sha, source_slice

PS_SHA = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
RUNTIME_HASH = "6c2a09200fc882b9"
WORK = Path("D:/ZMD_unpack/work/ardelia_20261122")
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
CAPTURES = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
OUTPUT = Path(__file__).resolve().parents[2] / "Tests~/ZMD_viewer/UnityProject/TestResults/ArdeliaFurSource/fur-variant-source-audit.json"
PROJECT = Path(__file__).resolve().parents[2] / "Tests~/ZMD_viewer/UnityProject"


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def source_threshold(offset, coverage_slice):
    instructions = [s for s in coverage_slice["instructions"]
                    if s.startswith("mad r0.w, cb6[25].y,")]
    if len(instructions) != 1:
        raise ValueError("Expected unique original VFX dissolve-threshold instruction")
    machine = SliceMachine({"cb6[25]":[0,offset,0,0]}).run(instructions)
    return machine.registers["r0"][3], instructions[0]


def saved_normal_contract():
    material_path = PROJECT / "Assets/EndfieldLocal/Ardelia/Materials/M_actor_ardelia_fur_02.mat"
    shader_path = Path(__file__).resolve().parents[2] / "ZMD_URP/Runtime/Shaders/EndfieldInput.hlsl"
    material_bytes, shader_bytes = material_path.read_bytes(), shader_path.read_bytes()
    material_text, shader_text = material_bytes.decode("utf-8-sig"), shader_bytes.decode("utf-8-sig")
    properties = {}
    for name in ("_NativeIllumination","_MaterialType","_NormalEncoding","_UseBumpMap",
                 "_BumpScale","_BackFaceNormalFlip","_Cull"):
        matches = re.findall(r"^\s*- " + re.escape(name) + r": ([^\r\n]+)", material_text, re.M)
        if len(matches) != 1:
            raise ValueError(f"Expected unique saved material property {name}")
        properties[name] = float(matches[0])
    # A source snapshot, not an executable verdict about a later production edit.
    old_gate = ("if (_NormalEncoding > 0.5 && (nativeSkin || nativeCloth))" in shader_text
                and "bool nativeCloth = _NativeIllumination > 0.5" in shader_text)
    return {"materialPath":str(material_path),"materialSHA256":sha(material_bytes),
        "shaderPath":str(shader_path),"shaderSHA256":sha(shader_bytes),
        "savedProperties":properties,"legacyNativeLightingGatePresent":old_gate,
        "nativeLightingGateExcludesSavedFur":bool(old_gate and properties["_NativeIllumination"]<=.5
            and .5<properties["_MaterialType"]<1.5 and properties["_NormalEncoding"]>.5),
        "sourceRequirement":"Validated _NORMALMAP Fur must use source R*A decoding, Z-before-XY-scale and raw-interpolant TBN independently of the native illumination toggle. A no-normal-map Fur variant must explicitly retain geometric normal.",
        "boundary":"Observation applies only to the hashed saved files. It is not production execution or GPU parity."}


def vfx_payload_range(payloads, captures):
    payload = next(t for t in payloads["textures"] if t["name"]=="T_fx_actor_ardelia_fur_02_D_M")
    path = WORK / "original-textures" / payload["relativePath"]
    raw = path.read_bytes()
    if sha(raw).lower()!=payload["sha256"].lower():
        raise ValueError("Original VFX Blend payload SHA256 mismatch")
    if payload["format"]!="BC7" or not payload["sRGB"] or payload["mipCount"]!=1:
        raise ValueError("Revisit CPU BC7/sRGB/mip0 payload-range assumptions")
    decoded = Image.frombytes("RGBA",(payload["width"],payload["height"]),raw,"bcn",(7,"BC7"))
    red = decoded.getchannel("R")
    histogram = red.histogram()
    srgb = [x/255 for x in range(256)]
    linear = [x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in srgb]
    minimum, maximum = red.getextrema()
    return {"texture":"_VFXSpecialBlendTex; PS t23", "sourcePath":str(path),
        "sourceSHA256":sha(raw),"width":payload["width"],"height":payload["height"],
        "decode":"Pillow CPU BC7 mip0 -> UNORM8 RGBA, ideal sRGB transfer for RGB. Not a D3D sampler or a raster oracle.",
        "redUNorm8Range":[minimum,maximum],"redIdealLinearRange":[linear[minimum],linear[maximum]],
        "captureRangeChecks":[{"capture":c["capture"],
            "threshold":c["vfxState"]["liveDissolveThreshold"],
            "texelsStrictlyAboveThreshold":sum(n for x,n in enumerate(histogram)
                if linear[x]>c["vfxState"]["liveDissolveThreshold"]),
            "coverageUpperBound":sat(linear[maximum]-c["vfxState"]["liveDissolveThreshold"])} for c in captures],
        "conclusion":"The original Blend payload range does not support a global-zero dissolve proof. Positive texel controls do not establish visible raster contribution, mesh UV coverage, filtering parity or final color parity."}


def original_slice(decimal, hexadecimal, first, last):
    result = source_slice(decimal, first, last)
    start, end = result["firstDisassemblyLine"] - 1, result["lastDisassemblyLine"]
    result["instructions"] = [s.strip() for s in hexadecimal[start:end]]
    result["hexInstructionsSHA256"] = sha("\n".join(result["instructions"]).encode())
    return result


def original_line_slice(decimal, hexadecimal, first, last):
    selected = [s.strip() for s in decimal[first-1:last]]
    exact = [s.strip() for s in hexadecimal[first-1:last]]
    return {"firstDisassemblyLine":first,"lastDisassemblyLine":last,
        "instructionCount":len(selected),"sha256":sha("\n".join(selected).encode()),
        "instructions":exact,"hexInstructionsSHA256":sha("\n".join(exact).encode())}


def common_value(values):
    return values[0] if all(v==values[0] for v in values) else values


def captured_materials(source_material, coverage_slice):
    rows = []
    static_floats = {x["name"]:x["value"] for x in source_material["floats"]}
    for cap in sorted(CAPTURES.glob("*艾尔黛拉*")):
        log = (cap / "log.txt").read_text(encoding="utf-8", errors="replace")
        match = re.search(r"^(\d+) PSSetShader\([^\n]+hash=" + RUNTIME_HASH, log, re.M)
        if not match:
            continue
        draw = match[1]
        window = re.search(r"^" + draw + r" PSSetConstantBuffers1\(StartSlot:6[^\n]*\n[^\n]*first_constant=(\d+) num_constants=(\d+)", log, re.M)
        pool = re.search(r"^" + draw + r" 3DMigoto Dumping Buffer [^\n]*-ps-cb6=[^\n]*\.buf -> [^\n]*deduped\\([^\s]+\.buf)", log, re.M)
        if not window or not pool:
            raise ValueError(f"Missing physical cb6 window for {cap.name} draw{draw}")
        offset, length = int(window[1]) * 16, int(window[2]) * 16
        raw = (cap / "deduped" / pool[1]).read_bytes()[offset:offset+length]
        if len(raw) != length:
            raise ValueError("Truncated cb6 physical window")
        fields = {name: struct.unpack_from("<f", raw, byte)[0] for name, byte in
                  [("DyeIntensity",224),("Noise",232),("Sharpen",220),("DirEnable",228),
                   ("ColorEnable",236),("Gravity",212),("Length",192),("TT",216)]}
        vectors = {name:list(struct.unpack_from("<4f",raw,byte)) for name,byte in
                   [("BaseST",160),("FurColor",256),("FurMapST",272),("FurDyeST",288)]}

        def constant_buffer(slot):
            cb_window = re.search(r"^" + draw + rf" PSSetConstantBuffers1\(StartSlot:{slot}[^\n]*\n[^\n]*first_constant=(\d+) num_constants=(\d+)", log, re.M)
            cb_pool = re.search(r"^" + draw + rf" 3DMigoto Dumping Buffer [^\n]*-ps-cb{slot}=[^\n]*\.buf -> [^\n]*deduped\\([^\s]+\.buf)", log, re.M)
            if not cb_window or not cb_pool:
                raise ValueError(f"Missing physical PS CB{slot} window for {cap.name} draw{draw}")
            cb_offset, cb_length = int(cb_window[1])*16, int(cb_window[2])*16
            cb_bytes = (cap/"deduped"/cb_pool[1]).read_bytes()[cb_offset:cb_offset+cb_length]
            if len(cb_bytes) != cb_length:
                raise ValueError(f"Truncated PS CB{slot} window for {cap.name}")
            return cb_bytes, cb_offset, cb_pool[1]

        globals_bytes, globals_offset, globals_pool = constant_buffer(1)
        instance_bytes, instance_offset, instance_pool = constant_buffer(2)
        global_row120 = struct.unpack_from("<4f", globals_bytes, 120*16)
        global_override = global_row120[0]
        instance_row4 = struct.unpack_from("<4I", instance_bytes, 4*16)
        instance_row13 = struct.unpack_from("<4I", instance_bytes, 13*16)
        selected_instance_mask = instance_row13[0] if global_override <= .5 else None
        selected_mask_rgba = [selected_instance_mask & 255,
                              (selected_instance_mask >> 8) & 255,
                              (selected_instance_mask >> 16) & 255,
                              (selected_instance_mask >> 24) & 255] if selected_instance_mask is not None else None
        draw_match = re.search(r"^" + draw + r" DrawIndexedInstanced\(IndexCountPerInstance:(\d+), InstanceCount:(\d+), StartIndexLocation:(\d+), BaseVertexLocation:(-?\d+), StartInstanceLocation:(\d+)\)", log, re.M)
        if not draw_match:
            raise ValueError(f"Missing indexed draw identity for {cap.name} draw{draw}")

        cb6_rows = {}
        for row in (0,10,12,13,14,15,16,17,18,22,23,24,25,26,27,28,29,30,31,32):
            cb6_rows[str(row)] = list(struct.unpack_from("<4f",raw,row*16))
        live_offset = cb6_rows["25"][1]
        live_dissolve_threshold, threshold_instruction = source_threshold(live_offset, coverage_slice)
        # PS t23 is Blend, not Main. Only the channel range can establish
        # this zero-coverage bound; a keyword or an existing report cannot.
        vfx_coverage_provably_zero = live_dissolve_threshold >= 1.0
        textures = []
        for slot in (14,15,16,19,20,22,23):
            binding = re.search(r"^"+draw+r" 3DMigoto Dumping Texture2D [^\n]*-ps-t"+str(slot)+r"=([a-f0-9]+)[^\n]*\.dsc -> [^\n]*deduped\\([^\s]+\.dsc)",log,re.M)
            if not binding:
                continue
            descriptor=(cap/"deduped"/binding[2]).read_bytes()
            text=descriptor.decode("utf-8-sig").strip()
            values=dict(token.split("=",1) for token in shlex.split(text))
            textures.append({"slot":slot,"resourceHash":binding[1],"descriptor":binding[2],
                             "descriptorSHA256":sha(descriptor),"descriptorFields":values})
        vfx_parameter_names = {
            "cb6[22]":"_VFXFresnelBias/AffectOpacity/Power/Flip",
            "cb6[23]":"_UseVFXMainTexAsAlpha/MainUVSet/ColorIntensity/ColorAlpha",
            "cb6[24]":"_UseBlendUVSet/BlendUVSet/VFXAlphaAffectTotalMat/reserved",
            "cb6[25]":"_VFXFresnelUseNormalMap/SpecialDissolveScheduleOffset/BlendTexRForDisturb/ScreenUVUseDepth",
            "cb6[26]":"_VFXSpecialParam",
            "cb6[27]":"_VFXBlendTint",
            "cb6[28]":"_VFXFresnelColor",
            "cb6[29]":"_VFXColor",
            "cb6[30]":"_VFXSpecialMainTex_ST",
            "cb6[31]":"_VFXSpecialBlendTex_ST",
        }
        vfx_runtime_gate = {
            "sourceKeywordEnabled":"_CHARACTER_VFX_SPECIAL" in source_material["keywords"],
            "sourceEnableCharacterVFX":static_floats.get("_EnableCharacterVFX"),
            "boundRuntimeSlots":[t for t in textures if t["slot"] in (22,23)],
            "slotMap":{"t22":"_VFXSpecialMainTex; SampleLevel(0); s1 linearRepeat",
                       "t23":"_VFXSpecialBlendTex; SampleLevel(0); s1 linearRepeat"},
            "staticSpecialDissolveOffset":static_floats.get("_SpecialDissolveScheduleOffset"),
            "liveSpecialDissolveOffset":live_offset,
            "liveDissolveThreshold":live_dissolve_threshold,
            "thresholdInstruction":threshold_instruction,
            "thresholdArithmeticScope":"CPU original-instruction arithmetic with exact f32 hex immediates and f32 result; not a D3D mad precision/parity claim.",
            "sourceCoverageFormula":"saturate(t23.r - threshold) * mainTintAlpha; t23.r is the decoded Blend red channel, threshold=mad(SpecialDissolveScheduleOffset,2.02f,-1.01f).",
            "blendRedDecodedMaximum":1.0,
            "provablyZeroCoverage":vfx_coverage_provably_zero,
            "conclusion":("The captured threshold is at least the decoded Blend red maximum, so the dissolve coverage is zero by range."
                if vfx_coverage_provably_zero else
                "Keyword/enable and both texture binds are present; the captured threshold is below 1. A global-zero VFX contribution cannot be inferred. Original Blend payload/UV sampling and full color composition require validation."),
            "optionalTotalMaterialOpacityRouteEnabled":cb6_rows["24"][2]>.5,
            "totalMaterialOpacityConclusion":("The optional VFX-to-total-material-opacity route is enabled."
                if cb6_rows["24"][2]>.5 else
                "cb6[24].z is zero, so ASM697 selects 1 for this optional opacity multiplier. This does not disable the separate VFX color addition."),
            "runtimeCB6Rows":{k:cb6_rows[k] for k in cb6_rows if int(k)>=22},
            "rowPropertyMap":vfx_parameter_names,
            "otherCapturedVfxInputs":{"VFXMainUVSet":cb6_rows["23"][1],"VFXBlendUVSet":cb6_rows["24"][1],
                "UseBlendUVSet":cb6_rows["24"][0],"VFXAlphaAffectTotalMat":cb6_rows["24"][2],
                "FresnelUseNormalMap":cb6_rows["25"][0],"DisturbStrength":cb6_rows["25"][2],
                "ScreenUVUseDepth":cb6_rows["25"][3],"VFXColorIntensity":cb6_rows["23"][2],
                "VFXColorAlpha":cb6_rows["23"][3],"VFXBlendTint":cb6_rows["27"],"VFXColor":cb6_rows["29"]},
            "scrollInput":{"sourceName":"_VFXParams0","cb1Row105":list(struct.unpack_from("<4f",globals_bytes,105*16)),
                "selectedW":struct.unpack_from("<f",globals_bytes,105*16+12)[0],
                "mainVelocity":cb6_rows["26"][:2],"blendVelocity":cb6_rows["26"][2:]},
        }
        rows.append({"capture":str(cap),"draw":int(draw),"runtimePS":RUNTIME_HASH,
                     "physicalPool":pool[1],"byteOffset":offset,"byteLength":length,
                     "windowSHA256":sha(raw),"values":fields,"vectors":vectors,"textureBindings":textures,
                     "draw":{"indexCount":int(draw_match[1]),"instanceCount":int(draw_match[2]),
                             "startIndex":int(draw_match[3]),"baseVertex":int(draw_match[4]),
                             "startInstance":int(draw_match[5]),"instanceIDs":[int(draw_match[5])+i for i in range(int(draw_match[2]))]},
                     "instanceData":{"instanceIDSource":"selected pixel PS v9.x is VS output TEXCOORD9.x; selected exact VS writes o9.x=SV_InstanceID.",
                         "cb2Pool":instance_pool,"cb2ByteOffset":instance_offset,"cb2Row4UInt4":instance_row4,
                         "cb2Row13UInt4":instance_row13,"globalPool":globals_pool,
                         "globalByteOffset":globals_offset,"globalWindowSHA256":sha(globals_bytes),
                         "instanceWindowSHA256":sha(instance_bytes),"globalRow120Float4":global_row120,
                         "selectedMaskPackedUInt":selected_instance_mask,"selectedMaskRGBA8":selected_mask_rgba,
                         "maskBranchState":"disabled; cb1[120].x is 0 so the shader selects cb2[instance*16+13].x, which is zero.",
                         "cb2Row4WBit16":bool(instance_row4[3]&16),
                         "cb2Row4WBit16Meaning":"A separate per-instance shader flag tested at PS instructions 70-81. It controls the dynamic transform/structured-data path; it is not the row13 terrain/snow mask."},
                     "normalMapState":{"sourceKeywordEnabled":"_NORMALMAP" in source_material["keywords"],
                         "sourceBumpScale":static_floats.get("_BumpScale"),"runtimeBumpScale":cb6_rows["0"][3],
                         "runtimeTexture":next((t for t in textures if t["slot"]==20),None),
                         "sourceTexture":"_BumpMap -> T_actor_ardelia_fur_04_D (BC7 sRGB from the source payload sidecar).",
                         "sourceUV":"PS v1.xy: BaseST-transformed baseUV. No BumpMap_ST or BaseMapUVSpeed scroll is applied to t20.",
                         "sourceMipBias":struct.unpack_from("<f",globals_bytes,26*16)[0],
                         "sourceDecode":"XY=2*(R*A,G)-1; Z=sqrt(1-min(dot(XY,XY),1)), clamped below at zero; scale XY by BumpScale only after computing Z.",
                         "sourceTBN":"Use raw interpolated N/T; B=cross(N,T.xyz)*T.w; combine X*T+Y*B+Z*N, normalize once, then multiply VFACE factor.",
                         "originalConsumers":["mapped normal supplies diffuse/specular/environment/punctual lighting", "shadow role and Spot bias use separate normalized geometric N at ASM738-741"],
                         "activeInCapture":("_NORMALMAP" in source_material["keywords"] and any(t["slot"]==20 for t in textures))},
                     "vfxState":vfx_runtime_gate})
    if len(rows)!=3:
        raise ValueError(f"Expected three live Ardelia source selections, found {len(rows)}")
    return rows


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output",type=Path,default=OUTPUT)
    args=parser.parse_args()
    program=SOURCE_ROOT/(PS_SHA.upper()+".dxbc")
    decimal,hexa=(disassemble(program,PS_SHA,flags) for flags in (0,0x80))
    dye=original_slice(decimal,hexa,
        "add r9.xy, v1.xyxx, -cb6[10].zwzz",
        "mad r5.xyz, cb6[14].xxxx, r5.xyzx, r7.xyzx")
    tt=original_slice(decimal,hexa,
        "mul r15.w, r12.w, cb6[14].z",
        "min r7.x, r7.x, l(1.000000)")
    jitter=original_slice(decimal,hexa,
        "dp2 r8.w, v1.zzzz, l(12.989800, 78.233002, 0.000000, 0.000000)",
        "mad r9.xy, cb6[14].yyyy, r9.xyxx, r8.wwww")
    normal_decode=original_line_slice(decimal,hexa,122,130)
    normal_tbn=original_line_slice(decimal,hexa,145,157)
    vfx_main_uv=original_line_slice(decimal,hexa,522,526)
    vfx_blend_uv=original_line_slice(decimal,hexa,571,575)
    vfx_coverage=original_line_slice(decimal,hexa,620,636)
    vfx_fresnel=original_line_slice(decimal,hexa,743,752)
    vfx_color=original_line_slice(decimal,hexa,1425,1440)
    vfx_total_opacity=original_line_slice(decimal,hexa,697,698)
    errors=[]; max_dye=0.; max_uv=0.; max_tt=0.; fixtures=[]; count_dye=0
    base_st=[5.99,5.22,1.97,.12]; dye_st=[1.3,.6,-.2,.17]
    for index,(b,d,intensity,tint) in enumerate(itertools.product(
            (.0,.23,.8,1.2),(.0,.41,1.),(.0,.35,.644,1.),(.4,1.,1.35))):
        count_dye+=1
        albedo=[f32(b),f32(b*.7),f32(b*.3)]
        factor=[f32(tint),f32(tint*.9),f32(tint*1.1)]
        base=[f32(a*c) for a,c in zip(albedo,factor)]
        dye_rgb=[f32(d),f32(d*.8),f32(d*.4)]
        uv=[.21,.78]; transformed=[f32(uv[i]*base_st[i]+base_st[i+2]) for i in range(2)]
        machine=SliceMachine({"v1":[*transformed,0,0],"cb6[10]":base_st,"cb6[18]":dye_st,
                 "cb6[14]":[intensity,1,1,0],"cb1[26]":[-1,0,0,0],
                 "r5":[*albedo,0],"r6":[*factor,0],"r7":[*base,0]},
                 {"t15":[*dye_rgb,.1]}).run(dye["instructions"])
        expected=[base[i]+intensity*dye_rgb[i]*(1-base[i]) for i in range(3)]
        max_dye=max(max_dye,*(abs(machine.registers["r5"][i]-expected[i]) for i in range(3)))
        sampled=machine.samples[0]["uv"]
        max_uv=max(max_uv,*(abs(sampled[i]-(uv[i]*dye_st[i]+dye_st[i+2])) for i in range(2)))
    # Bounded GPU expectations still come from original instructions, including
    # signed/zero/small source ST. Alpha and the disabled compile gate are
    # interface controls; they do not claim full source coverage-alpha parity.
    fixture_sts = ([1,1,0,0], [5.99,5.22,1.97,.12], [-2.3,1.7,.4,-.2],
                   [0,0,.31,-.28], [.0001,-.0002,.31,-.28])
    for index,(bst,dst,intensity) in enumerate(itertools.product(fixture_sts,
            ([1,1,0,0],[1.3,.6,-.2,.17],[-.7,2.1,1.4,-.8]),(0.,.35,.644,1.3))):
        original=[f32(.31),f32(.82),f32(1.17)]
        tint=[f32(1.3),f32(.65),f32(.9)]
        decoded=[f32(.41),f32(.73),f32(.18)]
        product=[f32(a*b) for a,b in zip(original,tint)]
        base_uv=[f32(.21*bst[0]+bst[2]),f32(.78*bst[1]+bst[3])]
        machine=SliceMachine({"v1":[*base_uv,0,0],"cb6[10]":bst,"cb6[18]":dst,
            "cb6[14]":[intensity,1,1,0],"cb1[26]":[-1,0,0,0],
            "r5":[*original,0],"r6":[*tint,0],"r7":[*product,0]},
            {"t15":[*decoded,.91]}).run(dye["instructions"])
        fixtures.append({"name":f"source-st-dye-{index:02d}","albedoBeforeLayerTint":original,
            "layerTintFactor":tint,"dyeRGB":decoded,"dyeIntensity":intensity,
            "sourceAlpha":(0.,.19,.77,1.)[index%4],"baseUV":base_uv,"baseST":list(bst),
            "dyeST":list(dst),"expectedRGB":machine.registers["r5"][:3],
            "disabledExpectedRGB":product,"expectedDyeUV":machine.samples[0]["uv"]})
    count_tt=0
    for noise_r,strength,camera,pre_tt,layer,nl in itertools.product(
            (0.,.2,.65,1.),(0.,.25,1.),(0.,.3,1.),(.0,.166,.618),(0.,.5,1.),(-.4,.2)):
        machine=SliceMachine({"r12":[0,0,0,camera],"cb6[14]":[0,1,strength,0],
            "r8":[0,0,0,noise_r],"r7":[pre_tt,0,0,0],"r13":[0,0,0,nl],
            "v1":[0,0,layer,0]}).run(tt["instructions"])
        gate=sat((1-noise_r)/.7);gate=gate*gate*(3-2*gate)*camera*strength
        expected=min(max(nl+layer*(pre_tt+gate*(1.15-pre_tt)),-1),1)
        max_tt=max(max_tt,abs(machine.registers["r7"][0]-expected));count_tt+=1
    if max_dye>1e-6 or max_uv>1e-6 or max_tt>1e-6:
        errors.append("Original arithmetic differs from reduced source contract")
    dto=read_json(WORK/"original-textures/unity_material_inputs.json")
    material=next(m for m in dto["materials"] if m["name"]=="M_actor_ardelia_fur_02")
    links=read_json(LINKS)
    reflection=next(r for r in links["reflections"] if r["shader"]=="HGRP/CharacterNPR" and r["entry"]==198)
    parameters=next(b["parameters"] for b in reflection["constantBuffers"] if b["name"]=="UnityPerMaterial")
    if any(p["name"]=="_FurDyeEnable" for p in parameters):
        errors.append("Unexpected runtime DyeEnable uniform; revisit keyword-only conclusion")
    expected_vfx_offsets={"_SpecialDissolveScheduleOffset":404,"_VFXFresnelBias":352,
        "_VFXFresnelAffectOpacity":356,"_VFXFresnelPower":360,"_VFXFresnelFlip":364}
    for name,offset in expected_vfx_offsets.items():
        if next((p["byteOffset"] for p in parameters if p["name"]==name),None)!=offset:
            errors.append(f"Reflection changed: {name} is not at byte{offset}")
    texture_bindings=[b for ds in reflection["descriptorSets"] if ds["name"]=="PerMaterial"
        for b in ds["bindings"] if b["name"] in ("_VFXSpecialMainTex","_VFXSpecialBlendTex","_BumpMap")]
    for name,slot in (("_VFXSpecialMainTex",22),("_VFXSpecialBlendTex",23),("_BumpMap",20)):
        binding=next(b for b in texture_bindings if b["name"]==name)
        if (binding["packedBinding"]>>16)&255 != slot:
            errors.append(f"Selected reflection no longer binds {name} at PS t{slot}")
    captures=captured_materials(material,vfx_coverage)
    if any(c["values"]["Noise"]!=1 or abs(c["values"]["DyeIntensity"]-.644)>1e-6 for c in captures):
        errors.append("Live source constants do not select audited active material")
    payloads=read_json(WORK/"original-textures/unity_texture_payloads.json")
    vfx_range=vfx_payload_range(payloads,captures)
    production_normal=saved_normal_contract()
    for capture in captures:
        state=capture["vfxState"]
        if state["provablyZeroCoverage"] != (state["liveDissolveThreshold"]>=state["blendRedDecodedMaximum"]):
            errors.append("VFX zero-coverage conclusion contradicts its captured threshold")
        if len(state["boundRuntimeSlots"])!=2:
            errors.append("Selected capture no longer binds both VFX source slots")
        if not state["provablyZeroCoverage"] and "coverage is zero by range" in state["conclusion"]:
            errors.append("VFX conclusion claims a zero not established by the range bound")
    report={"schema":"endfield-fur-active-variant-source-audit-v2","passed":not errors,"errors":errors,
        "scope":"Exact original source selection, live CB/descriptor evidence, source BC7 payload-range controls and straight-line arithmetic with injected texture samples. No production or GPU replay, full PS, D3D sampler, captured raster, mip-residency or final-image parity.",
        "sourcePS":PS_SHA,"runtimePS":RUNTIME_HASH,"nativeEntry":769,"reflectionEntry":198,
        "sourceProgram":str(program),"material":material["name"],"materialKeywords":material["keywords"],
        "sourceActiveBranches":{"_NORMALMAP":{"keyword":"_NORMALMAP" in material["keywords"],
                "bumpScale":next((x["value"] for x in material["floats"] if x["name"]=="_BumpScale"),None),
                "captureTexture":"T_actor_ardelia_fur_04_D, BC7 sRGB 512x512/10mip, captured at PS t20.",
                "status":"active; not dormant when Fur Dye/Noise are restored."},
            "instanceTerrainSnow":{"keywordIndependent":True,"globalOverride":0,"instanceId":0,
                "instanceRow13UInt4":[0,0,0,0],"status":"dormant in all three captured Fur draws; do not invent nonzero terrain/snow mask defaults."},
            "vfxSpecial":{"keyword":"_CHARACTER_VFX_SPECIAL","staticEnable":next((x["value"] for x in material["floats"] if x["name"]=="_EnableCharacterVFX"),None),
                "staticScheduleOffset":next((x["value"] for x in material["floats"] if x["name"]=="_SpecialDissolveScheduleOffset"),None),
                "capturedScheduleOffset":common_value([c["vfxState"]["liveSpecialDissolveOffset"] for c in captures]),
                "capturedThreshold":common_value([c["vfxState"]["liveDissolveThreshold"] for c in captures]),
                "provablyZeroCoverageInAllCaptures":all(c["vfxState"]["provablyZeroCoverage"] for c in captures),
                "status":"Keyword and both texture binds are active. Derive the threshold and optional opacity gate from each captured CB window; do not infer dormancy from the keyword or conflate total-material opacity with the separate VFX color addition."}},
        "sourceSamplers":[b for ds in reflection["descriptorSets"] if ds["name"]=="Global"
            for b in ds["bindings"] if b["name"]=="s_linear_repeat_sampler"],
        "sourceTextures":[t for t in material["textures"] if t["name"] in
            ("_BaseMap","_BumpMap","_FurMap","_FurDyeMap","_FurDirMap","_VFXSpecialMainTex","_VFXSpecialBlendTex")],
        "sourceVfxReflection":{"parameters":[p for p in parameters if p["name"].startswith(("_VFX","_UseVFX","_UseBlend","_SpecialDissolve"))],
            "textureBindings":texture_bindings},
        "payloads":[t for t in payloads["textures"] if t["name"] in
            [x["textureName"] for x in material["textures"] if x["name"] in
             ("_FurMap","_FurDirMap","_FurDyeMap","_BumpMap","_VFXSpecialMainTex","_VFXSpecialBlendTex")]],
        "captures":captures,"vfxBlendPayloadRange":vfx_range,"productionNormalSnapshot":production_normal,
        "slices":{"dye":dye,"noiseJitter":jitter,"noiseTT":tt,
            "normalDecode":normal_decode,"normalRawTBN":normal_tbn,
            "vfxSelectedMainUVBranch":vfx_main_uv,"vfxSelectedBlendUVBranch":vfx_blend_uv,
            "vfxUVSampleCoverage":vfx_coverage,"vfxFresnel":vfx_fresnel,
            "vfxColorAddition":vfx_color,"vfxOptionalTotalOpacity":vfx_total_opacity},
        "arithmetic":{"dyeFixtures":count_dye,"dyeChannelValues":count_dye*3,"maxDyeError":max_dye,"maxUVError":max_uv,
            "dyeGPUFixtureCount":len(fixtures),
            "ttFixtures":count_tt,"maxTTError":max_tt},"dyeGPUFixtures":fixtures,
        "contracts":{
            "dyeGate":"Compile-time _CHARACTER_FUR_DYE only; _FurDyeEnable selects that keyword. No matching uniform in selected reflection. Intensity is cb6 byte224, not a second boolean.",
            "dyeSample":"PS t15 RGB, s1 linearRepeat SampleBias(cb1[26].x). Recover UV0 with (baseUV-BaseST.zw)/max(abs(BaseST.xy),.001), then DyeST.xy/zw. A is not consumed.",
            "dyeColor":"After layer tint B, before shadow-albedo brightness/saturation: B+Intensity*DyeRGB*(1-B). No saturation and no change to coverage alpha.",
            "noiseJitter":"frac(sin(dot(layer.xx,(12.989800453186035,78.23300170898438)))*43758.546875); signed hash*Noise*.05 adds equally to RG flow after flow strength, before layer-scaled noise UV. CPU sin is not a GPU-exact random oracle.",
            "noiseTT":"preTT lerps toward1.149999976 by saturate(-dot(mainLight.xz,normalizedCameraBackward.xz))*Noise*smoothstep(0,.7,1-noiseSampleR), then multiplies layer and adds normalLight dot before clamp. noiseSampleR is t14 R, not AO.",
            "normalMap":"Ardelia selected PS always samples t20 with s1 linearRepeat SampleBias(cb1[26].x), using v1.xy without BaseMapUVSpeed. R*A decoding reconstructs Z before multiplying XY by BumpScale. Raw TBN is combined before one normalization and VFACE multiplication; separate geometric normal remains for shadow bias.",
            "vfxSelectedUV":"Captured MainUVSet=0 selects v1.xy, the BaseST-transformed baseUV. UseBlendUVSet=0 reuses Main UV. BlendUV=(baseUV+SpecialParam.zw*_VFXParams0.w)*BlendST.xy+BlendST.zw. MainUV=(baseUV+DisturbStrength*blend.r+SpecialParam.xy*_VFXParams0.w)*MainST.xy+MainST.zw. Both textures use SampleLevel0 through s1 linearRepeat.",
            "vfxCoverage":"t22=Main and t23=Blend. main=lerp(main,(1,1,1,main.r),UseMainAsAlpha); mainTint=main*(ColorIntensity*VFXColor.rgb,ColorAlpha*VFXColor.a). coverage=saturate(blend.r-threshold)*mainTint.a, then saturated again before Fresnel opacity multiplication.",
            "vfxFresnel":"Use geometric interpolated N when FresnelUseNormalMap<.5, otherwise mapped r12.xyz. f=pow(saturate(dot(view,N)+Bias),Power); fresnel=lerp(1-f,f,Flip). Row22 order is Bias/AffectOpacity/Power/Flip.",
            "vfxColor":"w=saturate((mainTint.a+blend.a)*BlendTint.a); tint=mainTint.rgb+blend.rgb*BlendTint.rgb*w; edge=saturate(threshold-blend.r); tint=lerp(tint,edge*FresnelColor.rgb*ColorIntensity,edge); tint=lerp(tint,FresnelColor.rgb,fresnel*FresnelColor.a). Add tint*lerp(1,fresnel,AffectOpacity)*saturate(coverage) through source r18.w premultiply multiplier. The optional VFXAlphaAffectTotalMat route is independent and disabled in these captures.",
            "additionalBoundary":"The three captured instance terrain/snow/rain masks are zero. Ardelia normal-map and VFX-special inputs are active and require distinct validation; Dye/Noise alone is not full material parity. Captured t16 FurDir and t20 normal are BC7 sRGB; preserve source sidecars rather than assigning a fixed linear interpretation."}}
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding="utf-8")
    print(json.dumps({"passed":report["passed"],"output":str(args.output),"captures":len(captures),"arithmetic":report["arithmetic"]}))
    return 0 if report["passed"] else 1


if __name__=="__main__":
    raise SystemExit(main())
