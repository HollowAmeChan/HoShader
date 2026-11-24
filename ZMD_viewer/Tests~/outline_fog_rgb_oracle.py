#!/usr/bin/env python3
"""Independent original Akekuri no-volume fog RGB instruction fixtures.

Expected T/S and final RGB execute real hash-locked original instructions.
The source camera-relative carrier is an injected cutpoint, not skinned
geometry. Includes real three-frame fog packets and labeled nonzero controls.
No Unity, GPU, volumetric texture, final game image or whole PS execution.
"""
from __future__ import annotations

import argparse
import copy
import json
import math
from pathlib import Path

from ardelia_captured_lighting_audit import need, one, proof
from fur_instruction_oracle import f32, sat, split_arguments
from outline_material_inputs_audit import ACTORS, CAPTURES, INDEX, cbuffer, program, read
from outline_pixel_pipeline_audit import WINDOWS, row
from outline_prelight_oracle import OriginalSlice, slice_evidence

REPO=Path(__file__).resolve().parents[2]
HERE=Path(__file__).resolve().parent
OUTPUT=REPO/"Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-fog-rgb-original-fixtures.json"
CANDIDATE=HERE/"EndfieldOutlineFogRGBNoVolumeCandidate.hlsl"
RANGES={"viewProducer":(66,74),"absoluteCarrier":(85,85),
        "analyticFog":(1207,1226),"noVolumeHeightFog":(1315,1364),
        "rgbTransmissionAndScattering":(1366,1380),"rgbComposite":(1381,1381)}


class FogSlice(OriginalSlice):
    """Add only SM5 exp2/log2 and IEEE divide needed by the original block.

    DXBC evaluates both sides of movc, so zero-density source controls contain
    an unselected 0/0. Preserve NaN until the source movc; do not skip or replace
    the original instructions with a production fog function.
    """
    def run(self,instructions):
        for line in instructions:
            op,_,tail=line.partition(" ")
            if op in ("exp","log","div"):
                args=split_arguments(tail)
                values=[self.read(x) for x in args[1:]]
                if op=="exp": result=[2**x if x>-1075 else 0. for x in values[0]]
                elif op=="log": result=[math.log2(x) if x>0 else (-math.inf if x==0 else math.nan) for x in values[0]]
                else:
                    result=[a/b if b!=0 else (math.nan if a==0 else math.copysign(math.inf,a)) for a,b in zip(*values)]
                self.write(args[0],result)
            else: super().run([line])
        return self


def vec(v): return [f32(x) for x in v]


def packets():
    result=[]
    for stamp,event in ACTORS[0]["captures"]:
        cap=one(CAPTURES.glob(f"FrameAnalysis-2026-11-16-{stamp}-*"),"Unique captured frame required")
        log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines()
        constants={};evidence=[]
        for slot in (0,1):
            constants[slot],ev=cbuffer(cap,lines,"PS",event,slot,WINDOWS["Akekuri"][slot] if stamp=="031607" else None)
            evidence.append(ev)
        fog=[row(constants[1],71+n) for n in range(17)]
        camera=[row(constants[0],44)[i] for i in range(3)]
        backward=[row(constants[0],i)[2] for i in range(3)]
        cp12w=row(constants[1],122)[3];ortho=row(constants[1],4)[3]
        need(fog[12][2]==0 and cp12w<.5 and ortho in (0.,1.),"Captured no-volume branch changed")
        result.append(dict(name=f"Akekuri-{stamp}-draw{event}",fog=fog,sourceCamera=camera,sourceBackward=backward,
            sourceOrthographic=ortho,cp12w=cp12w,capturedCBWindows=evidence,log=proof(log)))
    return result


def execute(slices,packet,fixture):
    fog=fixture["fog"]
    backward=fixture["sourceBackward"]
    registers={f"cb1[{71+i}]":v for i,v in enumerate(fog)}
    registers.update({f"cb0[{i}]": [0.,0.,backward[i],0.] for i in range(3)})
    registers.update({"cb0[44]":[*fixture["sourceCamera"],0.],"cb1[4]":[0.,0.,0.,fixture["sourceOrthographic"]],
        "v2":[*fixture["sourceRelativeCarrier"],0.]})
    machine=FogSlice(registers)
    machine.run(slices["viewProducer"]["instructions"])
    distance_squared=machine.registers["r0"][3];inverse_length=machine.registers["r1"][3]
    view=machine.registers["r1"][:3]
    machine.run(slices["absoluteCarrier"]["instructions"])
    machine.run(slices["analyticFog"]["instructions"])
    analytic=machine.registers["r3"][1:4]
    machine.run(slices["noVolumeHeightFog"]["instructions"])
    height_t=machine.registers["r0"][0]
    height_s=machine.registers["r4"][1:4]
    machine.run(slices["rgbTransmissionAndScattering"]["instructions"])
    trans=machine.registers["r0"][1:4];scatter=machine.registers["r1"][:3]
    exposed=fixture["sourceExposedRGB"]
    # Source r2.xywx is the exposed post-punctual/material-adjusted RGB. Set
    # that exact final-color cutpoint AFTER the fog phase temporaries used z.
    machine.registers["r2"]=[exposed[0],exposed[1],0.,exposed[2]]
    machine.run(slices["rgbComposite"]["instructions"])
    final=machine.registers["o0"][:3]
    outputs=dict(transmissionRGB=trans,scatteringRGB=scatter,finalRGB=final,
        analyticTransmissionRGB=analytic,heightTransmission=height_t,heightScatteringRGB=height_s,
        sourceDistance=f32(distance_squared*inverse_length),sourceTowardCamera=view)
    need(all(math.isfinite(x) for value in outputs.values() for x in (value if isinstance(value,list) else [value])),
         "Missing/non-finite original no-volume fog cutpoint")
    fixture.update(expected=outputs,fogFlat=[x for v in fog for x in v],sourcePacketName=packet["name"])
    return fixture


def run():
    identity,source=program(read(INDEX),ACTORS[0]["ps"],ACTORS[0]["psSHA"])
    slices={name:slice_evidence(source,a-1,b-1) for name,(a,b) in RANGES.items()}
    need(slices["rgbComposite"]["instructions"]==["mad o0.xyz, r2.xywx, r0.yzwy, r1.xyzx"],"Original fog RGB consumer changed")
    original_packets=packets();fixtures=[]
    def make(packet,name,relative):
        return dict(name=name,scope="Captured fog/camera packet; injected carrier and exposed RGB cutpoints.",
            fog=copy.deepcopy(packet["fog"]),sourceCamera=packet["sourceCamera"],sourceBackward=packet["sourceBackward"],
            sourceOrthographic=packet["sourceOrthographic"],cp12w=packet["cp12w"],
            sourceRelativeCarrier=vec(relative),sourceExposedRGB=vec((.23,.71,1.7)))
    for packet in original_packets:
        for number,relative in enumerate(((.13,-.2,1.4),(-.2,-1.,1.),(.2,.4,2.1))):
            f=execute(slices,packet,make(packet,f"{packet['name']}-carrier{number}",relative))
            need(f["expected"]["transmissionRGB"]==[1.,1.,1.] and f["expected"]["scatteringRGB"]==[0.,0.,0.],
                 "Captured global fog is no longer exact identity")
            fixtures.append(f)
    packet=original_packets[1]
    for number,(relative,ortho) in enumerate(((r,o) for r in ((.2,.3,2.),(-.4,-.7,1.4),(.1,0.,2.),(.2,1e-8,2.),(.5,2.,4.)) for o in (0.,1.))):
        f=make(packet,f"control-nonzero-height-phase-{number}",relative)
        f["scope"]="Counterfactual nonzero analytic/height source parameters; not a captured fog/frame."
        f["sourceOrthographic"]=ortho
        fog=f["fog"]
        fog[0][3]=.1;fog[1]=vec((.1,.2,.97,.71));fog[2]=vec((.11,.17,.23,.3))
        fog[3]=vec((.0003,.0004,.0002,-.002));fog[4]=vec((.0004,.0001,.0003,.6));fog[5]=vec((.0002,.0003,.0001,-.4))
        camera_y=f["sourceCamera"][1]
        fog[6]=vec((camera_y-.2,.06,.15,0.));fog[7]=vec((-.02,.03,-.01,.01));fog[8]=vec((.09,.03,.13,.1))
        fog[9]=vec((.09,.03,camera_y+.4,0.));fog[10]=vec((0.,-1.,0.,.2));fog[11]=vec((.12,.08,.03,2.))
        fixtures.append(execute(slices,packet,f))
    need(any(max(f["expected"]["scatteringRGB"])>.001 for f in fixtures),"Nonzero scattering controls did not reach source RGB")
    return dict(schema="endfield-outline-fog-rgb-original-fixtures-v1",passed=True,
        scope="Original Akekuri Outline no-volume global fog source instructions, including camera-relative view construction and final RGB MAD. Real three-frame packets produce exact identity; independently labeled nonzero height/analytic phase controls demonstrate a nontrivial RGB producer. This does not validate original skinning/carrier, volume3D, whole PS, GPU/FMA precision or a final game image.",
        producer=proof(Path(__file__)),pixelProgram=identity,candidateHLSL=proof(CANDIDATE),originalSlices=slices,
        capturedPackets=original_packets,fixtureCount=len(fixtures),fixtures=fixtures,
        expectedOutputsPerFixture=6,totalExpectedDraws=len(fixtures)*6+3,
        overlayCoreReference=proof(REPO/"ZMD_URP/Runtime/Shaders/EndfieldOverlayFog.hlsl"),
        sharedIntermediateContract=dict(transmissionRGB="Overlay _970 * (_388,_389,_390)",
            scatteringRGB="Overlay final per-channel mad(...,_970,(_972,_971,_973))",
            RGBConsumer="mad(exposedRGB,transmissionRGB,scatteringRGB); independent SurfaceType alpha retained",
            overlayAlphaConsumer="opacity * mean(transmissionRGB) * (1-saturate(mean(scatteringRGB)))",
            selectedOriginalRange="Outline1207-1226,1315-1364,1366-1381; no volume only",
            volumeActiveRejected=True),
        readiness=dict(candidateGPUExecuted=False,sourceCarrierProduced=False,volumeFogImplemented=False,wholeOutlineReady=False))


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUTPUT);args=parser.parse_args()
    report=run();args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps({k:report[k] for k in ("passed","fixtureCount","totalExpectedDraws")}|{"output":str(args.output)}))


if __name__=="__main__":main()
