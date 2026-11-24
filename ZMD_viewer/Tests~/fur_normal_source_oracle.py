#!/usr/bin/env python3
"""Bounded original Fur normal-map/no-map instruction fixtures; no GPU."""
from __future__ import annotations
import itertools
import json
from pathlib import Path

from fur_instruction_oracle import SOURCE_ROOT, SliceMachine, disassemble, source_slice, PS_SHA, sha

MAPPED_SHA="871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
OUTPUT=Path(__file__).resolve().parents[2]/"Tests~/ZMD_viewer/UnityProject/TestResults/ArdeliaFurSource/fur-normal-fixtures.json"


def run():
    mapped_path=SOURCE_ROOT/(MAPPED_SHA.upper()+".dxbc")
    lines=disassemble(mapped_path,MAPPED_SHA,0x80)
    decode=source_slice(lines,"sample_b_indexable(texture2d)(float,float,float,float) r9.xyz, v1.xyxx, t20.xywz, s1, cb1[26].x",
        "mul r4.zw, r4.zzzw, cb6[0].wwww")
    combine=source_slice(lines,"mul r7.xyz, v3.zxyz, v4.yzxy","mul r10.xyz, r4.zzzz, r7.xyzx")
    no_map_path=SOURCE_ROOT/(PS_SHA.upper()+".dxbc")
    no_map=source_slice(disassemble(no_map_path,PS_SHA,0x80),"dp3 r4.w, v3.xyzx, v3.xyzx",
        "mul r9.xyz, r4.wwww, r8.xyzx")
    if [decode["instructionCount"],combine["instructionCount"],no_map["instructionCount"]]!=[9,13,6]:
        raise ValueError("Original selected normal instructions changed")
    fixtures=[]
    frames=[([0,0,1],[1,0,0,1]),([.3,-.2,.7],[.8,.1,-.15,-1]),([-.2,.5,.4],[.3,.9,.2,.5])]
    face_controls=[(True,0),(False,0),(False,.65)]
    for frame,packed,scale,(front,flip) in itertools.product(frames,
            ([.45,.61,.23,.8],[.9,.2,.7,.35],[1,1,0,1],[.5,.5,1,1],[0,0,1,0]),(0,1,2.12),face_controls):
        normal,tangent=frame
        registers={"v1":[.2,.4,0,0],"v3":[*normal,0],"v4":tangent,"cb1[26]":[-1,0,0,0],
            "cb6[0]":[0,0,0,scale],"cb6[1]":[0,flip,0,0]}
        machine=SliceMachine(registers,{"t20":packed}).run(decode["instructions"])
        machine.run(combine["instructions"][:7])
        # Original movc is driven by the injected primitive's FRONT_FACE. No
        # source arithmetic is replaced; apply precisely that boolean select.
        machine.registers["r4"][2]=1.0 if front else machine.registers["r4"][2]
        factor=machine.registers["r4"][2]
        machine.run(combine["instructions"][8:])
        fixtures.append({"mapped":True,"normal":normal,"tangent":tangent,"packed":packed,
            "scale":scale,"frontBackFactor":factor,"expected":machine.registers["r10"][:3]})
    for (normal,tangent),(front,flip) in itertools.product(frames,face_controls):
        machine=SliceMachine({"v3":[*normal,0],"cb6[1]":[0,flip,0,0]})
        machine.run(no_map["instructions"][:4])
        machine.registers["r4"][3]=1.0 if front else machine.registers["r4"][3]
        factor=machine.registers["r4"][3]
        machine.run(no_map["instructions"][5:])
        fixtures.append({"mapped":False,"normal":normal,"tangent":tangent,"packed":[0,1,0,.1],
            "scale":2.12,"frontBackFactor":factor,"expected":machine.registers["r9"][:3]})
    report={"schema":"endfield-fur-native-normal-source-v1","passed":True,"mappedPS":str(mapped_path),
        "mappedPS_SHA256":MAPPED_SHA,"noMapPS":str(no_map_path),"noMapPS_SHA256":PS_SHA,
        "slices":{"decode":decode,"rawTBN":combine,"noMap":no_map},"fixtures":fixtures,
        "scope":"Original-instruction CPU float32 interpretation with injected already-decoded t20 values, raw interpolated N/T and primitive FRONT_FACE. Source guards are Z>=asfloat(0x24e69595) and lengthSquared>=asfloat(0x00800000). No GPU source-token, texture sampler or full-image parity claim."}
    OUTPUT.parent.mkdir(parents=True,exist_ok=True)
    OUTPUT.write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({"fixtures":len(fixtures),"fixtureSHA256":sha(OUTPUT.read_bytes())}))


if __name__=="__main__":run()
