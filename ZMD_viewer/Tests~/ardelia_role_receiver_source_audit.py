#!/usr/bin/env python3
"""Lock Resolve74 receiver inputs and original packed-owner cutpoints.

Cached sources/capture bytes only. No Unity/GPU/extraction or asset changes.
The existing14 unchanged-DXBC controls and five-stencil code are referenced,
not re-executed or replaced by this bounded instruction audit.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need,one,proof
from ardelia_outline_normal_producer_audit import constant_window,resource,shader
from ardelia_pregb_depth_order_audit import DRAW_TARGETS
from fur_instruction_oracle import bits,from_bits,f32,split_arguments,disassemble
from outline_material_inputs_audit import CAPTURES,INDEX,PROJECT,read,fnv0
from outline_prelight_oracle import OriginalSlice,slice_evidence

REPO=Path(__file__).resolve().parents[2]
RECOVERY=Path("D:/ZMD_unpack/work/source_shadow_recovery")
FAMILY=RECOVERY/"shaders/HGRP_ScreenSpaceShadowResolve"
PS=FAMILY/"1F30E122A6D9C3257FDC2CC3BDC2B72EF60F7D1926138F89DBD6962C7FA24C52.dxbc"
VS=FAMILY/"A6AFE2C96CAA3FD940004CE9EE725886D0F8DF683D5F73403278743E32563155.dxbc"
OUT=PROJECT/"TestResults/ArdeliaFurSource/RoleReceiver/role-receiver-source-audit.json"


class ReceiverSlice(OriginalSlice):
    """Only the original owner/normal opcodes below; untyped integer bits."""
    def run(self,instructions):
        for line in instructions:
            op,_,tail=line.partition(" ");args=split_arguments(tail)
            if op.startswith("ld_indexable"):
                texture,_,swizzle=args[2].partition(".")
                self.write(args[0],[self.textures[texture]["xyzw".index(c)] for c in swizzle])
            elif op in ("utof","ftou","ftoi","ushr","ishl","ubfe","or","log"):
                v=[self.read(x) for x in args[1:]]
                if op=="utof":out=[float(bits(x)) for x in v[0]]
                elif op=="ftou":out=[from_bits(min(0xffffffff,max(0,int(x)))) for x in v[0]]
                elif op=="ftoi":out=[from_bits(int(x)&0xffffffff) for x in v[0]]
                elif op=="ushr":out=[from_bits(bits(x)>>(bits(y)&31)) for x,y in zip(*v)]
                elif op=="ishl":out=[from_bits((bits(x)<<(bits(y)&31))&0xffffffff) for x,y in zip(*v)]
                elif op=="ubfe":out=[from_bits((bits(x)>>(bits(offset)&31))&((1<<(bits(width)&31))-1)) for width,offset,x in zip(*v)]
                elif op=="or":out=[from_bits(bits(x)|bits(y)) for x,y in zip(*v)]
                else:out=[math.log2(x) if x>0 else -math.inf for x in v[0]]
                self.write(args[0],out)
            else:super().run([line])
        return self


def inherited(lines,event,token):
    end=one((i for i,l in enumerate(lines) if l.startswith(f"{event:06d} Draw")),"Selected source draw missing")
    i,line=[(i,l) for i,l in enumerate(lines[:end]) if token in l][-1]
    tail=[];j=i+1
    while j<len(lines) and not re.match(r"^\d{6} ",lines[j]):tail.append(lines[j]);j+=1
    return dict(logLine=i+1,command=line,resources=tail,inheritedFromEarlierEvent=not line.startswith(f"{event:06d} "))


def encode_owner(slice_,word,cbslot):
    # All captured draws use InstanceID0. Replace only its proven dynamic CB
    # address; preserve the original bit masks/swizzles/utof/multiply sequence.
    instructions=[re.sub(r"cb(\d+)\[r\d+\.[xyzw] \+ 5\]",lambda m:"cb"+m[1]+"[5]",x) for x in slice_["instructions"]]
    machine=ReceiverSlice({f"cb{cbslot}[5]":[0,0,from_bits(word),0]}).run(instructions)
    rgba=machine.registers["o2"]
    code=[round(max(0,min(1,x))*scale) for x,scale in zip(rgba,[1023,1023,1023,3])]
    packed=code[0]|(code[1]<<10)|(code[2]<<20)|(code[3]<<30)
    need(packed==word,"Original owner encoder does not round-trip R10G10B10A2 bits")
    return dict(word=word,hex=f"{word:08x}",sourceFloatRGBA=rgba,typedR10G10B10A2=code,
        packedLittleEndian=struct.pack("<I",packed).hex(),normalizedLoadedRGBA=[f32(x/s) for x,s in zip(code,[1023,1023,1023,3])])


def owner_gate(asm,rgba,count):
    decode=slice_evidence(asm,334,339);eligible=slice_evidence(asm,340,345)
    machine=ReceiverSlice({"r1":rgba,"cb3[234]":[1,1,count,0]}).run(decode["instructions"])
    word=bits(machine.registers["r0"][3]);machine.run(eligible["instructions"])
    role=machine.registers["r0"][3];valid=bits(machine.registers["r1"][0])!=0
    index=None
    if valid:
        machine.run([asm[347].strip()]);index=bits(machine.registers["r0"][3])
    return dict(activeCount=count,packedWord=word,roleFloat=role if math.isfinite(role) else None,
        roleFinite=math.isfinite(role),eligible=valid,integerRoleIndex=index,invalidOwnerReturnsWhite=not valid)


def run():
    cap=one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"),"Unique Ardelia capture2 required")
    log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines()
    need(hashlib.sha256(PS.read_bytes()).hexdigest()==PS.stem.lower() and fnv0(PS.read_bytes())=="1be870a2fa6e28c3","Original resolve PS SHA/FNV changed")
    need(hashlib.sha256(VS.read_bytes()).hexdigest()==VS.stem.lower() and fnv0(VS.read_bytes())=="7012cccc7727b990","Original resolve VS SHA/FNV changed")
    need(inherited(lines,74," PSSetShader(")["command"].endswith("hash=1be870a2fa6e28c3") and inherited(lines,74," VSSetShader(")["command"].endswith("hash=7012cccc7727b990"),"Actual source Resolve74 pair changed")
    asm=disassemble(PS,PS.stem.lower(),0x80)
    need(asm[68].strip()=="ld_indexable(texture2d)(float,float,float,float) r0.zw, r0.xyzw, t6.zwxy","Source mapped-normal load changed")
    count_uses=[i+1 for i,l in enumerate(asm) if "cb3[234]." in l]
    need(count_uses==[345],"Active role count gained another original consumer")
    shadow,shadowproof=constant_window(cap,lines,74,3,"1be870a2fa6e28c3")
    count=struct.unpack_from("<f",shadow,234*16+8)[0];need(count==5,"Original capture active-count changed")
    windows=[]
    for slot in range(4):_,w=constant_window(cap,lines,74,slot,"1be870a2fa6e28c3");windows.append(w)
    resources={str(slot):resource(cap,lines,74,slot,"1be870a2fa6e28c3") for slot in (0,5,6)}
    om40=inherited(lines,40," OMSetRenderTargets(");om74=inherited(lines,74," OMSetRenderTargets(")
    dsv=one((x for x in om74["resources"] if "D: view=" in x),"Resolve DSV missing")
    need(dsv==one((x for x in om40["resources"] if "D: view=" in x),"PreGB DSV missing"),"Resolve DSV is not the same source actor/stage DSV")
    dsv_desc=one(cap.glob("000074-oD=c5057d7e-*.dsc"),"Resolve DSV resource descriptor missing")
    need('format="R32G8X24_TYPELESS"' in dsv_desc.read_text(),"Source DSV backing format changed")
    need(any("2: view=" in x and "resource="+resources["5"]["resource"] in x for x in om40["resources"]),"Resolve t5 is not actual PreGB MRT2")
    need(any("3: view=" in x and "resource="+resources["6"]["resource"] in x for x in om40["resources"]),"Resolve t6 is not actual PreGB MRT3")
    need(resources["5"]["descriptor"]["format"]==resources["6"]["descriptor"]["format"]=="R10G10B10A2_UNORM","Original normal/owner framebuffer format changed")
    output58=inherited(lines,58," OMSetRenderTargets(");need(any("resource="+resources["0"]["resource"] in x for x in output58["resources"]),"Resolve t0 is not source58 copied depth")
    copied_depth=resource(cap,lines,58,0,"369077d5c1ad162e")
    need("resource="+copied_depth["resource"] in dsv,"Copy58 does not read this same DSV backing")
    stage_state={str(e):inherited(lines,e," OMSetDepthStencilState(") for e in (40,47,53,54,74)}
    legacy=read(RECOVERY/"source-shadow-contract.json")
    pass_=one((x for x in legacy["programs"] if x["passIndex"]==1),"Original Character resolve link missing")
    need(pass_["pixelDxbcSha256"].lower()==PS.stem.lower() and pass_["parameterEntry"]==2 and pass_["nativeEntry"]==3,"Original native/reflection pass identity changed")
    pass_state=one((x for x in legacy["states"] if x["name"]=="ScreenSpaceShadowResolve_Character"),"Original Character stencil state missing")
    need([pass_state[k] for k in ("stencilRef","stencilReadMask","stencilCompare","zWrite")]==[4,7,3,0],"Original classified Character stencil gate changed")
    encoded_sources=[];index=read(INDEX);source_groups={};actual_owner=None
    for event,name,slot,index_count,ps in DRAW_TARGETS:
        identity,pa=shader(index,ps)
        cbslot=2 if event in (42,43) else 1
        raw,cb=constant_window(cap,lines,event,cbslot,ps);word=struct.unpack_from("<I",raw,5*16+8)[0]
        need(word==258,"Source actor packed ownership changed")
        first=one((i for i,l in enumerate(pa) if l.strip().startswith("and ") and "l(0x000003ff)" in l and re.search(r"cb\d+\[r\d+\.[xyzw] \+ 5\]\.z",l)),"Source owner low10 slice missing")
        last=max(i for i,l in enumerate(pa) if re.match(r"\s*\w+ o2\.",l))
        selected=slice_evidence(pa,first,last)
        encode=encode_owner(selected,word,cbslot)
        need(encode["typedR10G10B10A2"]==[258,0,0,0],"Captured owner typed channels changed")
        # Demonstrate all four channels rather than only the captured R258.
        controls=[encode_owner(selected,w,cbslot) for w in (0,256,258,514,0x40000102,0x80000102,0xc0000102)]
        actual_owner=encode
        source_groups.setdefault(ps,dict(pixelProgram=identity,sourceCBSlot=cbslot,ownerEncodingInstructions=selected,controlledAllChannelEncodes=controls,events=[]))["events"].append(event)
        encoded_sources.append(dict(event=event,renderer=name,sourcePerDrawCB=cb,instanceID=0,wordOffset=5*16+8,packedWord=word,encoding=encode))
    need(len(source_groups)>=3,"Audit must cover the selected source owner instruction shapes/families")
    count_controls=[]
    for role in range(14):
        word=(1<<(8+role))|2
        # The owner split kernel was proved above on all source-selected PSs.
        rgba=[f32((word&1023)/1023),f32(((word>>10)&1023)/1023),f32(((word>>20)&1023)/1023),f32((word>>30)/3)]
        a,b=owner_gate(asm,rgba,5),owner_gate(asm,rgba,1)
        need(a["packedWord"]==b["packedWord"]==word,"Resolve owner reassembly changed bits")
        count_controls.append(dict(sourceRole=role,packedWord=word,sourceCount5=a,viewerCount1=b,
            branchEquivalent=a==dict(b,activeCount=5)))
    need(count_controls[0]["branchEquivalent"] and count_controls[0]["sourceCount5"]["integerRoleIndex"]==0,"Source count5/current registry1 are not equivalent for the actual captured role0 owner")
    normal_controls=[]
    for rg in ((205/1023,818/1023),(512/1023,512/1023),(0,1),(1,1)):
        expected=None
        for ba in ((0,0),(0,1),(1,0),(1,1)):
            sample=[f32(x) for x in (*rg,*ba)]
            machine=ReceiverSlice({"r0":[from_bits(7),from_bits(11),0,0]}, {"t6":sample}).run([l.strip() for l in asm[68:81]])
            normal=machine.registers["r3"][:3]
            need(all(math.isfinite(x) for x in normal),"Normal cutpoint nonfinite")
            if expected is None:expected=normal
            need(normal==expected,"Source Role resolve consumes normal BA")
            normal_controls.append(dict(sampledRGBA=sample,decodedXZYNormal=normal,exactSameForAllBA=True))
    old_manifest=REPO/"Tests~/ZMD_URP/Research/RawGUnityRasterPortV3_20261115/role-shadow-unity-manifest-v3.json"
    old=read(old_manifest);need(old["schema"]=="endfield-role-shadow-unity-controls-v3" and len(old["cases"])==14,"Original14-controlled-DXBC contract missing")
    matrix_probe=REPO/"ZMD_viewer/Tests~/Editor/EndfieldNativePreGBMatrixProbe.shader"
    native_pass=REPO/"ZMD_URP/Runtime/Universal/EndfieldNativePreGBPass.cs"
    return dict(schema="endfield-ardelia-role-receiver-source-v1",passed=True,producer=proof(Path(__file__)),log=proof(log),
        scope="Cached actual capture/ShaderLab/DXBC/CB input contract and bounded original instruction owner/normal/eligibility cutpoints. Existing14 unchanged original-DXBC/nativeRG8 GPU cases and five stencil controls are reused as legacy contract references, not re-executed here. No Unity/GPU/asset/runtime changes, source texel payload or new whole-PS/frame claim.",
        sourceProgram=dict(event=74,pixelRuntimeHash="1be870a2fa6e28c3",pixel=proof(PS),vertexRuntimeHash="7012cccc7727b990",vertex=proof(VS),nativeEntry=3,parameterEntry=2,sourceCharacterPassState=pass_state,
            existingRecovery=proof(RECOVERY/"source-shadow-contract.json"),sourceDescriptorBindings=pass_["bindings"],physicalConstantWindows=windows),
        sourceResources=resources,framebufferIdentity=dict(preGB=om40,resolve=om74,copiedDepth58=output58,copiedDepthSource=copied_depth,
            dsvPointerAndBacking=dsv,dsvResourceDescriptor=proof(dsv_desc),dsvFormat="R32G8X24_TYPELESS",
            dsvViewFormat="Not exported separately; original depth/stencil view is evidenced by its pointer and stencil test, do not invent a captured DSV_DESC.",
            sourceNormal="Resolve t6 = original MRT3; Outline94 t13 is its separate copy57. This resolve does not consume normal BA.",sourceOwner="Resolve t5 = original MRT2 (logical GBufferTexture0), typed R10G10B10A2, all four channels reconstruct the packed uint.",
            sourceDepth="Resolve t0 = copy58 R32 result of the same source40..54 DSV, not actor40..49 selectedDepth MRT.",sourceStates=stage_state),
        normal=dict(originalInstructions=slice_evidence(asm,68,80),loadMaskExplanation="ld r0.zw,t6.zwxy writes destination z/w from swizzle components z/w, which are original texture x/y. Original R/G alone reach XZY oct decode; BA are not read.",controls=normal_controls),
        owner=dict(sourceEncodedPerDraw=encoded_sources,selectedPixelPrograms=list(source_groups.values()),
            formula="packed=asuint(PerDraw[InstanceID*16+5].z); RGBA=(packed&1023, (packed>>10)&1023, (packed>>20)&1023, packed>>30)*(float32(1/1023),float32(1/1023),float32(1/1023),float32(1/3)); store typed R10G10B10A2 UNorm.",
            typedLayout="32-bit little-endian R bits0..9, G10..19, B20..29, A30..31. Captured owner258 stores word0x00000102 / bytes02-01-00-00, RGBAcodes(258,0,0,0). CPU round-to-nearest typed encoding shown here is unambiguous at these code-center fixtures; actual store/load remains GPU validation.",
            sourceResolveReassembly=slice_evidence(asm,334,342),actual=actual_owner),
        activeCount=dict(sourceValue=5,currentRegistryValue=1,soleSourceCountUseLines=count_uses,
            originalEligibility=slice_evidence(asm,343,348),invalidFallback=slice_evidence(asm,412,415),controls=count_controls,
            actualRole0BranchEquivalent=True,fullPopulationEquivalent=False,
            proof="Count is used once, solely for 0<=log2(float(packed))-8<count; actual258 passes both5 and1 and truncates to index0. After this cutpoint no source instruction reads row234.z, so identical role0 inputs select identical matrix/bias/ray/tile and unchanged16-Gather calculation. Other role1..4 differ: do not call the population contract globally equivalent."),
        minimalProductionContract=dict(onlyQualifiedArdelia=True,newOwnerMRT="Add exact source Owner as fourth MRT, A2B10G10R10_UNormPack32 (source DXGI R10G10B10A2_UNORM). Write in the same ten40..49 draws as mapped normal/coverage/selectedDepth so clip/stencil selection cannot diverge. Keep prior normal BA and coverage semantics independent.",
            dependencies="Use native normal Publication + completed RimDepth.RawDepth/DepthStencil + native owner under same camera/frame/subject/grid/origin. Bind current world-reconstruction constants from the actual normal producer VP; preserve existing role0 registry1 boundary.",
            diagnosticsConflict=dict(currentProbeShader=proof(matrix_probe),currentProducerPass=proof(native_pass),requirement="Fourth MRT occupies slot3: move pixel-UAV register(u3) and UseBufferRandomAccess(...,3) together to u4/index4, require sufficient combined output slots. Existing helper3-MRT UAV contract cannot remain unchanged."),
            unchanged="Original Gather16/scene strength/Forward second strength, Fur directRole9, HairT independent route and old actor receiver products remain separate.",
            gate="Presence of an arbitrary NativePreGB alone is insufficient. Require original Ardelia selected programs, all-ten supported mapped normals, proven owner258 and completed source40..58; failed qualified products must not fall back to geometric inputs."),
        reuse=dict(manifest=proof(old_manifest),caseCount=len(old["cases"]),caseLabels=[x["label"] for x in old["cases"]],
            checkCode=proof(REPO/"Tests~/ZMD_URP/Editor/EndfieldNativeRoleShadowResolveChecks.cs"),
            scope="Retain original14 DXBC/nativeRG8 and5stencil oracle contracts. This audit does not run their old project or create another project."))


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUT);args=parser.parse_args()
    result=run();args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(result,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,output=str(args.output),owner=258,sourceDraws=len(result["owner"]["sourceEncodedPerDraw"]),selectedPixelPrograms=len(result["owner"]["selectedPixelPrograms"]),normalBAControls=len(result["normal"]["controls"]),activeCountActualRole0Equivalent=True),ensure_ascii=False))

if __name__=="__main__":main()
