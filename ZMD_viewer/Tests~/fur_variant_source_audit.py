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

from fur_instruction_oracle import SOURCE_ROOT, SliceMachine, disassemble, f32, sat, sha, source_slice

PS_SHA = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
RUNTIME_HASH = "6c2a09200fc882b9"
WORK = Path("D:/ZMD_unpack/work/ardelia_20261122")
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
CAPTURES = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
OUTPUT = Path(__file__).resolve().parents[2] / "Tests~/ZMD_viewer/UnityProject/TestResults/ArdeliaFurSource/fur-variant-source-audit.json"


def original_slice(decimal, hexadecimal, first, last):
    result = source_slice(decimal, first, last)
    start, end = result["firstDisassemblyLine"] - 1, result["lastDisassemblyLine"]
    result["instructions"] = [s.strip() for s in hexadecimal[start:end]]
    result["hexInstructionsSHA256"] = sha("\n".join(result["instructions"]).encode())
    return result


def captured_materials():
    rows = []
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
        rows.append({"capture":str(cap),"draw":int(draw),"runtimePS":RUNTIME_HASH,
                     "physicalPool":pool[1],"byteOffset":offset,"byteLength":length,
                     "windowSHA256":sha(raw),"values":fields,"vectors":vectors,"textureBindings":textures})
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
    dto=json.loads((WORK/"original-textures/unity_material_inputs.json").read_text())
    material=next(m for m in dto["materials"] if m["name"]=="M_actor_ardelia_fur_02")
    links=json.loads(LINKS.read_text())
    reflection=next(r for r in links["reflections"] if r["shader"]=="HGRP/CharacterNPR" and r["entry"]==198)
    parameters=next(b["parameters"] for b in reflection["constantBuffers"] if b["name"]=="UnityPerMaterial")
    if any(p["name"]=="_FurDyeEnable" for p in parameters):
        errors.append("Unexpected runtime DyeEnable uniform; revisit keyword-only conclusion")
    captures=captured_materials()
    if any(c["values"]["Noise"]!=1 or abs(c["values"]["DyeIntensity"]-.644)>1e-6 for c in captures):
        errors.append("Live source constants do not select audited active material")
    payloads=json.loads((WORK/"original-textures/unity_texture_payloads.json").read_text())
    report={"schema":"endfield-fur-active-variant-source-audit-v1","passed":not errors,"errors":errors,
        "scope":"Exact original source selection, live CB/descriptor evidence and straight-line arithmetic with injected texture samples. No production or GPU replay, full PS, mip-residency, color-space import or captured image parity.",
        "sourcePS":PS_SHA,"runtimePS":RUNTIME_HASH,"nativeEntry":769,"reflectionEntry":198,
        "sourceProgram":str(program),"material":material["name"],"materialKeywords":material["keywords"],
        "sourceSamplers":[b for ds in reflection["descriptorSets"] if ds["name"]=="Global"
            for b in ds["bindings"] if b["name"]=="s_linear_repeat_sampler"],
        "sourceTextures":[t for t in material["textures"] if t["name"] in
            ("_BaseMap","_BumpMap","_FurMap","_FurDyeMap","_FurDirMap")],
        "payloads":[t for t in payloads["textures"] if t["name"] in
            [x["textureName"] for x in material["textures"] if x["name"] in ("_FurMap","_FurDirMap","_FurDyeMap")]],
        "captures":captures,"slices":{"dye":dye,"noiseJitter":jitter,"noiseTT":tt},
        "arithmetic":{"dyeFixtures":count_dye,"dyeChannelValues":count_dye*3,"maxDyeError":max_dye,"maxUVError":max_uv,
            "dyeGPUFixtureCount":len(fixtures),
            "ttFixtures":count_tt,"maxTTError":max_tt},"dyeGPUFixtures":fixtures,
        "contracts":{
            "dyeGate":"Compile-time _CHARACTER_FUR_DYE only; _FurDyeEnable selects that keyword. No matching uniform in selected reflection. Intensity is cb6 byte224, not a second boolean.",
            "dyeSample":"PS t15 RGB, s1 linearRepeat SampleBias(cb1[26].x). Recover UV0 with (baseUV-BaseST.zw)/max(abs(BaseST.xy),.001), then DyeST.xy/zw. A is not consumed.",
            "dyeColor":"After layer tint B, before shadow-albedo brightness/saturation: B+Intensity*DyeRGB*(1-B). No saturation and no change to coverage alpha.",
            "noiseJitter":"frac(sin(dot(layer.xx,(12.989800453186035,78.23300170898438)))*43758.546875); signed hash*Noise*.05 adds equally to RG flow after flow strength, before layer-scaled noise UV. CPU sin is not a GPU-exact random oracle.",
            "noiseTT":"preTT lerps toward1.149999976 by saturate(-dot(mainLight.xz,normalizedCameraBackward.xz))*Noise*smoothstep(0,.7,1-noiseSampleR), then multiplies layer and adds normalLight dot before clamp. noiseSampleR is t14 R, not AO.",
            "additionalBoundary":"Ardelia source also has nontrivial terrain/instance-effect, normal-map and VFX-special branches. Porting only Dye/Noise is not full Ardelia material parity. Capture descriptor t16 is BC7 sRGB, unlike Akekuri linear FurDir; preserve source sidecar."}}
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,indent=2,ensure_ascii=False),encoding="utf-8")
    print(json.dumps({"passed":report["passed"],"output":str(args.output),"captures":len(captures),"arithmetic":report["arithmetic"]}))
    return 0 if report["passed"] else 1


if __name__=="__main__":
    raise SystemExit(main())
