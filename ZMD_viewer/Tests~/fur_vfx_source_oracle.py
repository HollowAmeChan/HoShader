#!/usr/bin/env python3
"""Original selected Fur VFX arithmetic/UV fixtures, without running a GPU.

Only UV0/UV1 selectors below1.5 are covered; screen/projection UV branches are
not replaced with a guessed formula. Texture fetches receive injected decoded
RGBA. The live three CB windows, scroll times and source instructions are kept.
"""
from __future__ import annotations
import copy
import itertools
import json
import math
from pathlib import Path

from fur_instruction_oracle import SliceMachine, bits, sha, source_slice, disassemble, SOURCE_ROOT

PS_SHA="871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
ROOT=Path(__file__).resolve().parents[2]/"Tests~/ZMD_viewer/UnityProject/TestResults/ArdeliaFurSource"


class VfxMachine(SliceMachine):
    """Add only original scalar select/log2/exp2 instructions to bounded VM."""
    def run(self,instructions):
        for line in instructions:
            op,_,args=line.partition(" ")
            if op=="movc":
                from fur_instruction_oracle import split_arguments
                dst,condition,yes,no=split_arguments(args)
                c,a,b=self.read(condition),self.read(yes),self.read(no)
                self.write(dst,[a[i] if bits(c[i])!=0 else b[i] for i in range(4)])
            elif op in ("log","exp"):
                dst,src=args.split(", ")
                values=self.read(src)
                self.write(dst,[(math.log2(abs(v)) if v!=0 else -math.inf) if op=="log" else 2.0**v for v in values])
            else:super().run([line])
        return self


def run():
    audit_path=ROOT/"fur-variant-source-audit.json"
    audit=json.loads(audit_path.read_text())
    source=SOURCE_ROOT/(PS_SHA.upper()+".dxbc")
    hexa=[line.strip() for line in disassemble(source,PS_SHA,0x80)]
    slices=audit["slices"]
    for name in ("vfxUVSampleCoverage","vfxFresnel","vfxColorAddition","vfxOptionalTotalOpacity"):
        instructions=slices[name]["instructions"]
        checked=source_slice(hexa,instructions[0],instructions[-1])
        if checked["sha256"]!=slices[name]["hexInstructionsSHA256"]:
            raise ValueError("Source slice changed: "+name)
    main_prefix=["mul r14.xyzw, cb6[23].zzzw, cb6[29].xyzw",
        "add r9.zw, -v1.xxxy, v1.zzzw","mad r16.xy, cb6[23].yyyy, r9.zwzz, v1.xyxx"]
    blend_prefix=["lt r9.zw, l(0x00000000, 0x00000000, 0x3f000000, 0x3f000000), cb6[24].xxxz",
        "add r16.zw, -v1.xxxy, v1.zzzw","mad r17.xy, cb6[24].yyyy, r16.zwzz, v1.xyxx"]
    for line in main_prefix+blend_prefix+["mov_sat r0.w, -r0.w"]:
        if line not in hexa:raise ValueError("Source UV0/1 or edge instruction missing")
    rows=[]
    for capture_index,capture in enumerate(audit["captures"]):
        vfx=capture["vfxState"]
        for variation,(main,blend) in itertools.product(range(6),[
                ([.2,.45,.8,.6],[.05,.2,.9,.4]),([.7,.3,.1,.8],[.9,.6,.2,.7])]):
            cb=copy.deepcopy(vfx["runtimeCB6Rows"])
            if variation==1:cb["23"][1]=1;cb["24"][0:2]=[1,0]
            if variation==2:cb["23"][0]=1;cb["24"][0:3]=[1,1,1]
            if variation==3:cb["22"]=[-.15,.35,2.1,.4];cb["25"][0]=1;cb["28"]=[.3,.6,.9,.7]
            if variation==4:cb["25"][1]=.1;cb["26"]=[.025,-.075,.1,.05];cb["30"]=[1.3,.6,-.2,.11];cb["31"]=[.7,1.1,.2,-.35]
            if variation==5:cb["23"][0]=1
            registers={"cb6["+key+"]":value for key,value in cb.items()}
            registers.update({"cb1[105]":vfx["scrollInput"]["cb1Row105"],"v1":[.23,.71,.37,.83],
                "v3":[.2,.4,.7,0],"r12":[-.3,.5,.65,0],"r2":[0,.1,.2,.97],"r5":[0,0,0,.8]})
            machine=VfxMachine(registers,{"t22":main,"t23":blend})
            machine.run(main_prefix).run(blend_prefix).run(slices["vfxUVSampleCoverage"]["instructions"])
            raw_coverage=machine.registers["r3"][1]
            dissolve=machine.registers["r0"][3]
            machine.run(slices["vfxOptionalTotalOpacity"]["instructions"])
            total_alpha=machine.registers["r5"][3]
            machine.run(["mov_sat r0.w, -r0.w"]).run(slices["vfxFresnel"]["instructions"])
            fresnel=machine.registers["r5"][3]
            # Last original MAD composes onto the already shaded material.
            # Inject zero prior RGB and a separately controlled premultiply1.
            machine.registers["r18"]=[0,0,0,1]
            machine.run(slices["vfxColorAddition"]["instructions"])
            rows.append({"captureIndex":capture_index,"variation":variation,"cb6":cb,
                **{"cb"+str(index):cb[str(index)] for index in range(22,32)},
                "time":vfx["scrollInput"]["selectedW"],"baseUV":[.23,.71],"uv1":[.37,.83],
                "mainRGBA":main,"blendRGBA":blend,"rawNormal":[.2,.4,.7],"mappedNormal":[-.3,.5,.65],
                "view":[.1,.2,.97],"expectedMainUV":machine.samples[1]["uv"],
                "expectedBlendUV":machine.samples[0]["uv"],"expectedRawCoverage":raw_coverage,
                "expectedDissolve":dissolve,"expectedTotalMaterialAlpha":total_alpha,
                "expectedFresnel":fresnel,"expectedAdditiveRGB":machine.registers["r16"][1:4]})
    result={"schema":"endfield-fur-vfx-source-v1","passed":True,"sourcePS":str(source),"sourcePS_SHA256":PS_SHA,
        "auditInputSHA256":sha(audit_path.read_bytes()),"sourceSlices":{key:value for key,value in slices.items() if key.startswith("vfx")},
        "sourceSelectedUVInstructions":{"main":main_prefix,"blend":blend_prefix,"edge":["mov_sat r0.w, -r0.w"]},
        "fixtures":rows,"scope":"CPU original-instruction arithmetic with injected decoded Main/Blend texels and UV0/UV1 selectors. Three real material CB/time windows plus explicitly labelled synthetic controls. Screen/projection UV branches, real sampling, whole original shader and final-frame parity are not covered."}
    out=ROOT/"fur-vfx-fixtures.json";out.write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({"fixtures":len(rows),"fixtureSHA256":sha(out.read_bytes())}))


if __name__=="__main__":run()
