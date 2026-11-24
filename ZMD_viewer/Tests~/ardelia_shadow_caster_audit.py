#!/usr/bin/env python3
"""Read-only source/capture audit of Ardelia Role and Spot caster contracts.

Writes one JSON report. Never launches Unity, a GPU, capture tooling or a model
import. Index comparisons use the captured physical IB pools and original raw
mesh streams, without a winding reversal or positional/name-only matching.
"""
from __future__ import annotations
import argparse
import json
from pathlib import Path
import re
import shlex
import struct

from fur_instruction_oracle import disassemble, f32, sha
from fur_resident_hash_audit import crc32c, desc_bytes

REPO=Path(__file__).resolve().parents[2]
PROJECT=REPO/"Tests~/ZMD_viewer/UnityProject"
ACTOR=PROJECT/"Assets/EndfieldLocal/Ardelia"
RESULTS=PROJECT/"TestResults/ArdeliaFurSource"
CAPTURE_ROOT=Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
LINKS=Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
FNV_INDEX=Path("D:/ZMD_unpack/work/live_capture_20261114/capture-shader-identity-20261115/original-shader-fnv64-index.json")
SOURCE=Path("D:/ZMD_unpack/work/ardelia_20261122/original-textures")
CASTER_PS={
    "d7bb9dd57f5b70c6":("opaque", "aca1cf0d617ea67f21751ae52c7a1980cc8c220290ca4f3366962d5f6f8be83f"),
    "a357a884e01209a0":("stochasticBaseAlpha", "08d02aacbf1ce0c26afbfb77e7334ad17376b4169e81ffe34919ecb8aa150543"),
    "044b75548e7c9fd7":("alphaCutout", "bbefbec97aa7e2402ba33ce3e18385664f4cb476f3b795e7d35fda1ea5e52977"),
}
CASTER_VS={
    "f11c7e1dbf876a69":"b2374fafafc47f408343c5a512697d67f41c3c079a643436194b922ab8b0693c",
    "bbc56f5c4a535c8e":"55d5528624744a9b0bad8f95cef93dd7d1bdaff130d0ff5cfcd70ee83ca213ab",
}


def need(value,reason):
    if not value: raise ValueError(reason)
def read(path): return json.loads(path.read_text(encoding="utf-8-sig"))
def proof(path):
    raw=path.read_bytes()
    return {"path":str(path),"resolvedPath":str(path.resolve()),"bytes":len(raw),"sha256":sha(raw)}
def one(items,reason):
    items=list(items);need(len(items)==1,reason);return items[0]
def descriptor(path): return dict(x.split("=",1) for x in shlex.split(path.read_text(encoding="utf-8-sig").strip()))
def transpose(matrix):return [list(row) for row in zip(*matrix)]
def multiply(a,b):return [[sum(a[i][k]*b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]
def difference(a,b):return max(abs(a[i][j]-b[i][j]) for i in range(4) for j in range(4))


def matrix_and_pass_state_audit(draws,shadow,spot_record):
    # Original caster VS multiplies the position components by cb2[0..3],
    # so the four stored float4s are matrix columns, not mathematical rows.
    clip=[[2.,0.,0.,-1.],[0.,-2.,0.,1.],[0.,0.,1.,0.],[0.,0.,0.,1.]]
    role=transpose([list(struct.unpack_from("<4f",shadow,i*16)) for i in range(128,132)])
    spot=transpose([list(struct.unpack_from("<4f",spot_record,i*16)) for i in range(4)])
    comparisons=[]
    for draw in draws:
        source=role if draw["atlas"]=="14555788" else spot
        expected=[[f32(x) for x in row] for row in multiply(clip,source)]
        actual=transpose(draw["casterClipMatrixRows"])
        ulp=[]
        for i in range(4):
            for j in range(4):
                a,e=actual[i][j],expected[i][j]
                need((a>=0)==(e>=0) or a==e==0,"Caster reconstruction sign changed")
                ai,ei=(struct.unpack("<I",struct.pack("<f",x))[0] for x in (a,e))
                ulp.append(abs(ai-ei))
        error=difference(actual,expected)
        if draw["atlas"]=="14555788":need(error==0,"Role caster cb2 no longer exactly matches its receiver matrix")
        instance=transpose(draw["instanceMatrixColumns"])
        comparisons.append({"event":draw["event"],"atlas":draw["atlas"],"originalCasterMatrix":actual,
            "reconstructedFromReceiverMatrix":expected,"maxAbsoluteError":error,"maxFloat32UlpDistance":max(ulp),
            "bitExact":error==0,"incorrectExtraInstanceMultiplyError":difference(multiply(actual,instance),actual)})
    states=[]
    root=Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1")
    for family in ("HGRP_CharacterNPR","HGRP_CharacterNPR_Hair","HGRP_CharacterNPR_Skin","HGRP_CharacterNPR_Eye"):
        path=root/family/"serialized_shader.json";data=read(path)
        subshader=one((s for s in data["m_SubShaders"] if s["m_LOD"]==600),"Missing exact LOD600 serialized shader")
        number,shader_pass=one(((i,p) for i,p in enumerate(subshader["m_Passes"]) if p["m_State"]["m_Name"]=="ShadowCaster"),"Missing unique serialized ShadowCaster pass")
        state=shader_pass["m_State"]
        expected={"culling":0,"zTest":4,"zWrite":1,"zClip":1,"offsetFactor":0,"offsetUnits":0,"alphaToMask":0}
        for name,value in expected.items():
            need(state[name]["val"]==value and state[name]["name"]=="<noninit>","Original caster fixed pass-state changed: "+name)
        states.append({"family":family,"serializedShader":proof(path),"subshaderLOD":600,"passIndex":number,
            "states":{name:state[name] for name in expected},"cullIsMaterialPropertyReference":False,
            "interpretation":"Fixed Cull Off, ZTest LEqual, ZWrite On, ZClip On, offset0/0; not [_Cull]. Serialized baseline, not a captured live rasterizer/depth-state creation descriptor."})
    return {"storedFourVectorConvention":"cb2 and receiver matrices store columns; transpose the report's raw four float4 vectors before ordinary row-matrix multiplication.",
        "clipFromShadow":clip,"sourceRoleWorldToShadow":role,"sourceSpotWorldToShadow":spot,"comparisons":comparisons,
        "roleMaxError":max(x["maxAbsoluteError"] for x in comparisons if x["atlas"]=="14555788"),
        "spotMaxError":max(x["maxAbsoluteError"] for x in comparisons if x["atlas"]=="971957c7"),
        "spotBitExact":all(x["bitExact"] for x in comparisons if x["atlas"]=="971957c7"),
        "qualification":"Role matches exactly. Spot receiver-record inversion has observed float32 rounding differences and must not be called bit exact. Exact caster matrix parity would require preserving its original cb2 independently. These matrices map source world positions; multiplying the captured instance transform again is incorrect.",
        "serializedPassStates":states,"depthAPIQualification":"Serialized LEqual/CullOff do not directly expose native D3D depth compare/clear semantics. Unity reverses depth conventions by graphics API; source clear0 versus Unity ClearRenderTarget depth1 alone does not prove a defect. Live GPU depth/culling validation remains separate."}


def cross_capture_external_comparison(expected_index_sha,payloads,links):
    result=[]
    for stamp in ("025910","025956","030028"):
        capture=one(CAPTURE_ROOT.glob("FrameAnalysis-2026-11-16-"+stamp+"-*"),"Require unique Ardelia comparison capture")
        log_path=capture/"log.txt";commands=parse_commands(log_path.read_text(encoding="utf-8-sig").splitlines())
        active=None;counts={"14555788":0,"971957c7":0};observations=[];cache={}
        for cmd in commands:
            if cmd["name"]=="OMSetRenderTargets":
                ds=[re.search(r"hash=([\da-f]+)$",s) for s in cmd["block"] if re.match(r"\s*D:",s)]
                active=ds[0][1] if len(ds)==1 and ds[0] else None
            elif cmd["name"]=="DrawIndexedInstanced":
                if active in counts:counts[active]+=1
                event=cmd["event"];textures=list(capture.glob(f"{event:06d}-ps-t0=1b47a43d-*.dsc"))
                if not textures:continue
                texture=one(textures,"External texture/draw descriptor is not unique")
                shaders=re.search(r"-vs=([\da-f]+)-ps=([\da-f]+)\.dsc$",texture.name)
                draw=re.fullmatch(r"IndexCountPerInstance:(\d+), InstanceCount:(\d+), StartIndexLocation:(\d+), BaseVertexLocation:(-?\d+), StartInstanceLocation:(\d+)",cmd["arguments"])
                need(draw,"External comparison draw ABI differs")
                count,instances,start,base_vertex,start_instance=map(int,draw.groups())
                need((count,instances,start,base_vertex,start_instance)==(21303,1,0,0,0),"External instance index domain changed")
                bind=matching(commands,event,"IASetIndexBuffer");ib=re.search(r"Format:(\d+), Offset:(\d+)",bind["arguments"])
                fmt,offset=map(int,ib.groups());need(fmt==57,"External comparison IB is not UInt16")
                path=one(capture.glob(f"{event:06d}-ib=*.buf"),"External comparison IB missing");resolved=path.resolve()
                if resolved not in cache:cache[resolved]=resolved.read_bytes()
                indices=struct.unpack("<21303H",cache[resolved][offset:offset+21303*2]);canonical=struct.pack("<21303I",*indices)
                need(sha(canonical)==expected_index_sha,"External comparison captured index sequence differs")
                vb=one(capture.glob(f"{event:06d}-vb0=*.txt"),"External VB0 metadata missing")
                header="\n".join(vb.read_text(encoding="utf-8-sig").splitlines()[:8])
                need(re.search(r"^vertex count: 4043$",header,re.M) and re.search(r"^stride: 40$",header,re.M),"External VB0 count/stride differs")
                row={"event":event,"depthResourceHash":active,"isRoleCaster":active=="14555788","isSpotCaster":active=="971957c7",
                    "runtimeVS":shaders[1],"runtimePS":shaders[2],"baseMapHash":"1b47a43d","baseMapDescriptor":descriptor(texture),
                    "baseMapDescriptorFile":proof(texture),"drawLogLine":cmd["line"],"indexCount":count,"capturedVBVertexCount":4043,
                    "canonicalIndexSHA256":sha(canonical),"sameCapturedIndicesAsCapture2":True,"indexPool":proof(path),"indexByteOffset":offset,
                    "vb0Dump":proof(vb),"vb0Header":header}
                # PreGBuffer has a different CB ABI. Do not decode its b1 as
                # an instance pool merely because ShadowCaster uses that slot.
                if shaders[1] in CASTER_VS and shaders[2] in CASTER_PS:
                    instance,evidence=buffer_window(capture,commands,event,"vs",1,cache)
                    row.update({"instanceBuffer":evidence,"instanceMatrixColumns":[list(struct.unpack_from("<4f",instance,i*16)) for i in range(4)],
                        "instanceTranslation":list(struct.unpack_from("<4f",instance,48))[:3],"instancePaletteRootUInt4":list(struct.unpack_from("<4I",instance,80))})
                else:row["instanceDecodeQualification"]="Not a selected caster VS/CB ABI; no instance matrix decoded."
                observations.append(row)
        need(observations,"External geometry/texture not observed in this comparison capture")
        result.append({"capture":str(capture),"stamp":stamp,"log":proof(log_path),"roleIndexedDraws":counts["14555788"],
            "spotIndexedDraws":counts["971957c7"],"externalObservations":observations})
    # Limited identity lookup in already-existing small study/registry inputs.
    # A negative string lookup is not an exhaustive source-asset identity proof.
    lookup=[]
    for path in (Path("D:/ZMD_unpack/work/latest_jue_capture_model_candidates.json"),
            Path("D:/ZMD_unpack/work/perlica_lifeng_akekuri_capture_comparison.json"),REPO/"ZMD_URP/Editor/EndfieldTextureRegistry.json"):
        if path.exists():
            text=path.read_text(encoding="utf-8-sig").lower();lookup.append({"source":proof(path),"containsTextureHash":("1b47a43d" in text),"containsIndexResourceHash":("123cf69f" in text)})
    desc=result[1]["externalObservations"][0]["baseMapDescriptor"];candidate_hashes=[]
    for payload in payloads.values():
        if payload["format"]!="BC7" or not payload["sRGB"]:continue
        candidate_mips=[mip for mip in payload["mips"] if mip["width"]==1024 and mip["height"]==1024
            and payload["mipCount"]-mip["level"]==11]
        if not candidate_mips:continue
        path=SOURCE/payload["relativePath"];raw=path.read_bytes();need(sha(raw).lower()==payload["sha256"].lower(),"Identity lookup source texture bytes changed")
        for mip in candidate_mips:
            top=raw[mip["offset"]:mip["offset"]+mip["bytes"]]
            need(sha(top).lower()==mip["sha256"].lower(),"Resident candidate original top mip hash differs")
            value=crc32c(desc_bytes(desc),crc32c(top))
            candidate_hashes.append({"texture":payload["name"],"sourcePayloadSHA256":payload["sha256"],"sourceDimensions":[payload["width"],payload["height"]],
                "sourceMipCount":payload["mipCount"],"firstSourceMip":mip["level"],"topMipCreationCRC32C":f"{value:08x}","matchesObservedHash":value==0x1b47a43d})
    # The non-caster observations provide a less ambiguous shader family
    # than the generic ShadowCaster pair shared by several Character families.
    index=read(FNV_INDEX);pre_programs={}
    for stage,runtime,expected in (("vertex","7b3a141f99cd9b39","588e2efbfc43c84cdd37d2c1295c69089d534802b1facdfaa3906c2d4fd36c77"),
            ("pixel","f3926abc95fa801a","344b3ef13a70808303a402a2c3c71809efc378e74acb094f4edc73f90c7cff26")):
        rows=[x for x in index if x.get("runtimeHash")==runtime]
        need(rows and {x["sha256"] for x in rows}=={expected},"External PreGBuffer runtime/original association differs")
        path=Path(rows[0]["path"]);need(sha(path.read_bytes())==expected,"External original PreGBuffer DXBC hash differs")
        pre_programs[stage]={"runtimeHash":runtime,"dxbc":proof(path)}
    pre_links=[]
    for link in links["links"]:
        pair={x["stage"]:x["sha256"].lower() for x in link["dxbc"]}
        if link["passName"]=="PreGBuffer" and pair=={k:v["dxbc"]["sha256"] for k,v in pre_programs.items()}:
            pre_links.append({k:link[k] for k in ("shader","passName","nativeEntry","parameterEntry","keywords")})
    need(len(pre_links)==1 and pre_links[0]["shader"]=="HGRP/CharacterNPR"
        and pre_links[0]["nativeEntry"]==1831 and pre_links[0]["parameterEntry"]==1789,"External PreGBuffer family association changed")
    return {"captures":result,"sameCapturedIndexSequenceAcrossAllObservations":True,"boundedExistingStudyLookup":lookup,
        "boundedArdelia1024SRGB11MipCandidateHashes":candidate_hashes,"residentSubchainsIncluded":True,
        "fullSizeTextureCandidates":sum(x["firstSourceMip"]==0 for x in candidate_hashes),
        "residentSubchainTextureCandidates":sum(x["firstSourceMip"]>0 for x in candidate_hashes),
        "matchingArdeliaTextureCandidates":[x for x in candidate_hashes if x["matchesObservedHash"]],
        "preGBufferProgramAssociation":{"programs":pre_programs,"serializedProgramPairs":pre_links,
            "qualification":"The observed PreGBuffer pair uniquely selects generic HGRP/CharacterNPR native1831/reflection1789 with _ALPHATEST_ON and _NORMALMAP, not the Hair/Skin shader families. This identifies a compiled family/variant, not a named source mesh/material/character/weapon."},
        "historicalCachedCharacterIdentityProven":False,
        "staticStageGeometryIdentityProven":False,"sourceCharacterOrWeaponIdentityProven":False,
        "conclusion":"The same captured indices,4043-vertex VB metadata and BaseMap hash occur in all three frames, with changing instance placement and Role/Spot/PreGBuffer participation. Capture1 casts Role+Spot at approximatelyY301.088; capture2 casts only Spot atY298; capture3 casts only Role atY300. This is not sufficient to label it historical cache, static stage geometry, another named character or a weapon. Source identity remains unresolved; do not expand extraction or substitute visible Ardelia geometry."}


def parse_commands(lines):
    commands=[]
    for i,line in enumerate(lines):
        m=re.match(r"^(\d{6}) (\w+)\((.*)\)(.*)$",line)
        if not m:continue
        end=next((j for j in range(i+1,len(lines)) if re.match(r"^\d{6} ",lines[j])),len(lines))
        commands.append({"event":int(m[1]),"name":m[2],"arguments":m[3],"tail":m[4],"line":i+1,"block":lines[i+1:end]})
    return commands


def matching(commands,event,name,slot=None):
    return one((x for x in commands if x["event"]==event and x["name"]==name
        and(slot is None or f"StartSlot:{slot}," in x["arguments"])),f"Expected {event} {name} slot{slot}")


def buffer_window(capture,commands,event,stage,slot,cache):
    cmd=matching(commands,event,stage.upper()+"SetConstantBuffers1",slot)
    value=one(cmd["block"],"Expected one constant buffer binding")
    match=re.fullmatch(r"\s*\d+: resource=(0x[\da-fA-F]+) hash=([\da-f]+) first_constant=(\d+) num_constants=(\d+)",value)
    need(match,"Unrecognized constant buffer physical window")
    resource,hash32,first,count=match.groups();offset,length=int(first)*16,int(count)*16
    path=one(capture.glob(f"{event:06d}-{stage.lower()}-cb{slot}={hash32}-*.buf"),"Captured constant pool missing")
    resolved=path.resolve()
    if resolved not in cache:cache[resolved]=resolved.read_bytes()
    raw=cache[resolved][offset:offset+length];need(len(raw)==length,"Constant pool window truncated")
    return raw,{"bindingLogLine":cmd["line"],"physicalPool":proof(path),"resource":resource,"firstConstant":int(first),
        "numConstants":int(count),"byteOffset":offset,"byteLength":length,"windowSHA256":sha(raw)}


def source_programs():
    index,links=read(FNV_INDEX),read(LINKS)
    programs={}
    for runtime,(stage,expected) in {**{k:("ps",v[1]) for k,v in CASTER_PS.items()},**{k:("vs",v) for k,v in CASTER_VS.items()}}.items():
        rows=[x for x in index if x.get("runtimeHash")==runtime]
        need(rows and {x["sha256"] for x in rows}=={expected},"Runtime FNV association changed")
        path=Path(rows[0]["path"]);asm=disassemble(path,expected,0x80)
        instructions=[x.strip() for x in asm if x.strip() and not x.strip().startswith(("//","dcl_","ps_","vs_"))]
        if stage=="vs":
            samples=[x for x in instructions if x.startswith("sample")]
            need(not samples,"Caster VS unexpectedly samples a Fur length/direction map")
            need(not any("v1.z" in x for x in instructions),"Caster VS unexpectedly consumes a Fur layer varying")
        elif runtime=="d7bb9dd57f5b70c6":need(instructions==["ret"],"Opaque caster is no longer an empty PS")
        elif runtime=="044b75548e7c9fd7":
            need("mad r0.x, r0.x, cb1[6].w, -cb1[2].y" in instructions,"Cutout original MAD operands differ")
        else:
            need("mul r0.x, r0.x, cb1[6].w" in instructions and "sqrt r0.x, r0.x" in instructions,"Original stochastic alpha differs")
        programs[runtime]={"stage":stage,"dxbc":proof(path),"instructionSHA256":sha("\n".join(instructions).encode()),
            "instructions":instructions,"textureSampleCount":sum(x.startswith("sample") for x in instructions),
            "furExpansionConsumerPresent":False if stage=="vs" else None}
    return programs,links


def raw_sources():
    manifest_path=ACTOR/"NativeMeshStreams/native-mesh-streams.json"
    slots_path=ACTOR/"renderer-material-slots.json"
    manifest,slots=read(manifest_path),read(slots_path)["renderers"]
    sources=[]
    for mesh in manifest["meshes"]:
        index_path=PROJECT/mesh["indices"]["path"];raw=index_path.read_bytes()
        need(sha(raw).lower()==mesh["indices"]["sha256"].lower(),"Original index payload differs")
        indices=struct.unpack("<"+str(mesh["indices"]["count"])+"I",raw)
        renderer=one((s for s in slots if s["path"]==mesh["rendererPath"].split("/",1)[1]),"Source renderer material mapping missing")
        first=0
        for slot,submesh in enumerate(mesh["submeshes"]):
            subset=indices[first:first+submesh["indexCount"]]
            need(submesh["topology"]=="Triangles" and submesh["baseVertex"]==0,"Unexpected source submesh layout")
            sources.append({"mesh":mesh["name"],"renderer":renderer["name"],"rendererPath":renderer["path"],"sourceMeshPathId":mesh["pathId"],
                "materialSlot":slot,"material":renderer["materials"][slot],"firstIndex":first,"indexCount":len(subset),
                "vertexCount":mesh["vertexCount"],"indexPayload":proof(index_path),"indices":subset})
            first+=submesh["indexCount"]
        need(first==len(indices),"Unexpected bytes outside original submesh ranges")
    return sources,{"meshManifest":proof(manifest_path),"rendererMaterialSlots":proof(slots_path)}


def audit(args):
    capture=one(CAPTURE_ROOT.glob("FrameAnalysis-2026-11-16-025956-*"),"Require unique Ardelia capture2")
    log_path=capture/"log.txt";lines=log_path.read_text(encoding="utf-8-sig").splitlines();commands=parse_commands(lines)
    programs,links=source_programs();sources,source_proofs=raw_sources()
    materials={x["name"]:x for x in read(SOURCE/"unity_material_inputs.json")["materials"]}
    payloads={x["name"]:x for x in read(SOURCE/"unity_texture_payloads.json")["textures"]}
    cache={};draws=[];atlas=None;vs=None;ps=None;vp_calls=[];clear_draws=[]
    for cmd in commands:
        event,name=cmd["event"],cmd["name"]
        if name=="OMSetRenderTargets":
            depth=[re.search(r"hash=([\da-f]+)$",s) for s in cmd["block"] if re.match(r"\s*D:",s)]
            atlas=depth[0][1] if len(depth)==1 and depth[0] else None
        elif name in ("VSSetShader","PSSetShader"):
            runtime=re.search(r"hash=([\da-f]+)",cmd["tail"])
            if runtime:
                if name=="VSSetShader":vs=runtime[1]
                else:ps=runtime[1]
        elif name=="RSSetViewports":vp_calls.append({"event":event,"logLine":cmd["line"],"arguments":cmd["arguments"]})
        elif name.startswith("Draw") and atlas in ("14555788","971957c7"):
            if name!="DrawIndexedInstanced":
                clear_draws.append({"event":event,"operation":name,"arguments":cmd["arguments"],"atlas":atlas,"runtimeVS":vs,"runtimePS":ps});continue
            need(vs in CASTER_VS and ps in CASTER_PS,"Unknown source caster program")
            operation=re.fullmatch(r"IndexCountPerInstance:(\d+), InstanceCount:(\d+), StartIndexLocation:(\d+), BaseVertexLocation:(-?\d+), StartInstanceLocation:(\d+)",cmd["arguments"])
            need(operation,"Unexpected indexed draw ABI")
            count,instances,start,base_vertex,start_instance=map(int,operation.groups())
            need(instances==1 and base_vertex==start_instance==0,"Multi-instance/base-vertex requires a different index contract")
            ib_command=matching(commands,event,"IASetIndexBuffer")
            ib=re.search(r"Format:(\d+), Offset:(\d+)",ib_command["arguments"]);need(ib,"IB binding missing")
            fmt,offset=map(int,ib.groups());need(fmt in (42,57),"Unsupported captured IB format")
            size=2 if fmt==57 else 4
            ib_path=one(capture.glob(f"{event:06d}-ib=*.buf"),"IB physical pool missing");resolved=ib_path.resolve()
            if resolved not in cache:cache[resolved]=resolved.read_bytes()
            begin=offset+start*size;raw=cache[resolved][begin:begin+count*size];need(len(raw)==count*size,"Captured IB window truncated")
            indices=struct.unpack("<"+str(count)+("H" if size==2 else "I"),raw)
            candidates=[s for s in sources if s["indices"]==indices]
            need(len(candidates)<=1,"Captured index sequence has ambiguous source matches")
            source={k:v for k,v in candidates[0].items() if k!="indices"} if candidates else None
            u32=struct.pack("<"+str(count)+"I",*indices)
            row={"event":event,"atlas":atlas,"runtimeVS":vs,"runtimePS":ps,"casterMode":CASTER_PS[ps][0],
                "drawArguments":cmd["arguments"],"drawLogLine":cmd["line"],"source":source,
                "indexProof":{"physicalPool":proof(ib_path),"bindingLogLine":ib_command["line"],"formatDXGI":fmt,
                    "bindingByteOffset":offset,"startIndex":start,"byteOffset":begin,"byteLength":len(raw),"capturedByteSHA256":sha(raw),
                    "canonicalU32SHA256":sha(u32),"minimumIndex":min(indices),"maximumIndex":max(indices),
                    "exactOriginalIndexSequence":bool(source),"windingReversed":False},
                "viewportPointerCall":vp_calls[-1] if vp_calls else None}
            pairs=[]
            for link in links["links"]:
                if link["passName"]!="ShadowCaster":continue
                pair={x["stage"]:x["sha256"].lower() for x in link["dxbc"]}
                if pair.get("pixel")==CASTER_PS[ps][1] and pair.get("vertex")==CASTER_VS[vs]:
                    pairs.append({k:link[k] for k in ("shader","nativeEntry","parameterEntry","keywords")})
            need(pairs,"Exact PS/VS pair lacks serialized original ShadowCaster link")
            row["serializedProgramPairs"]=pairs
            if source:
                row["sourceFamilyProgramPairs"]=[p for p in pairs if p["shader"]==materials[source["material"]]["shader"]]
                need(row["sourceFamilyProgramPairs"],"Caster pair does not belong to the identified material shader family")
            instance,instance_proof=buffer_window(capture,commands,event,"vs",1,cache)
            row["instanceBuffer"]=instance_proof;row["instanceMatrixColumns"]=[list(struct.unpack_from("<4f",instance,i*16)) for i in range(4)]
            row["instanceRootPaletteUInt4"]=list(struct.unpack_from("<4I",instance,5*16))
            vp,vp_proof=buffer_window(capture,commands,event,"vs",2,cache)
            row["casterClipMatrixBuffer"]=vp_proof;row["casterClipMatrixRows"]=[list(struct.unpack_from("<4f",vp,i*16)) for i in range(4)]
            row["casterClipMatrix64"]={"physicalPool":vp_proof["physicalPool"],"bindingLogLine":vp_proof["bindingLogLine"],
                "byteOffset":vp_proof["byteOffset"],"byteLength":64,"sha256":sha(vp[:64]),
                "storedVectorsAreMatrixColumns":True}
            if row["casterMode"]!="opaque":
                globals_raw,global_proof=buffer_window(capture,commands,event,"ps",0,cache)
                mat,mat_proof=buffer_window(capture,commands,event,"ps",1,cache)
                vs_mat,vs_mat_proof=buffer_window(capture,commands,event,"vs",3,cache)
                need(mat==vs_mat,"VS/PS material windows unexpectedly differ")
                bias=struct.unpack_from("<f",globals_raw,26*16)[0];alpha=struct.unpack_from("<f",mat,6*16+12)[0]
                cutoff=struct.unpack_from("<f",mat,2*16+4)[0];st=list(struct.unpack_from("<4f",mat,10*16))
                need(bias==-1,"Captured caster SampleBias changed")
                texture_path=one(capture.glob(f"{event:06d}-ps-t0=*.dsc"),"Alpha caster BaseMap descriptor missing")
                match=re.search(r"-ps-t0=([\da-f]+)-",texture_path.name);desc=descriptor(texture_path)
                texture={"resourceHash":match[1],"descriptor":desc,"descriptorFile":proof(texture_path),"sourceTexture":None,
                    "topMipCRC32CCorroborated":False,"capturedPixelPayloadObserved":any((capture/(texture_path.stem+ext)).exists() for ext in (".dds",".bin"))}
                if source:
                    material=materials[source["material"]]
                    base=one((x for x in material["textures"] if x["name"]=="_BaseMap"),"Source BaseMap missing")
                    payload=payloads[base["textureName"]];raw_payload=(SOURCE/payload["relativePath"]).read_bytes()
                    need(sha(raw_payload).lower()==payload["sha256"].lower(),"Source BaseMap payload hash differs")
                    need(payload["format"]=="BC7" and payload["width"]==int(desc["width"]) and payload["height"]==int(desc["height"])
                        and payload["mipCount"]==int(desc["mips"]),"Captured/source BaseMap dimensions or residency differ")
                    computed=crc32c(desc_bytes(desc),crc32c(raw_payload[:payload["mips"][0]["bytes"]]))
                    need(f"{computed:08x}"==match[1],"Source BaseMap topMip+creation descriptor CRC differs")
                    expected_st=[base["scale"]["x"],base["scale"]["y"],base["offset"]["x"],base["offset"]["y"]]
                    need(max(abs(a-b) for a,b in zip(st,expected_st))<1e-6,"Caster BaseMap_ST differs from original material")
                    texture.update({"sourceTexture":base["textureName"],"sourcePayload":proof(SOURCE/payload["relativePath"]),
                        "topMipCRC32CCorroborated":True,"firstSourceMip":0})
                row["alphaInputs"]={"globals":global_proof,"psMaterial":mat_proof,"vsMaterial":vs_mat_proof,"sourceMipBias":bias,
                    "baseColorAlpha":alpha,"cutoff":cutoff,"baseMapST":st,"texture":texture,
                    "formula":"clip(mad(BaseMap.a,BaseColor.a,-Cutoff))" if row["casterMode"]=="alphaCutout" else
                        "coverage=sqrt(BaseMap.a*BaseColor.a); noise=frac(frac(dot(atlasPixelXY,(.0671105608344,.00583714991808)))*52.9829177856); clip(coverage-(coverage>=0?noise:-noise))"}
            depth=one(capture.glob(f"{event:06d}-oD={atlas}-*.dsc"),"Captured depth resource descriptor missing")
            row["depthResource"]={"descriptor":descriptor(depth),"proof":proof(depth)};draws.append(row)

    # Derive tile contracts from actual captured receiver data, not from the
    # opaque pointer-only RSSetViewports log calls.
    native_path=RESULTS/"native-lighting-source-audit.json";native=read(native_path)
    need(native["passed"] and native["event"]==110,"Recovered original source lighting audit missing")
    shadow,native_shadow_proof=buffer_window(capture,commands,110,"ps",5,cache)
    need(sha(shadow)=="07eda6636fc7474092345f84d35e3a02d15d12717eb99083a31e59778ae31e8a","Captured source ShadowData differs")
    rows=lambda b,n:list(struct.unpack_from("<4f",b,n*16))
    role_tile,role_info=rows(shadow,218),rows(shadow,233)
    spot=native["spot944"];spot_path=Path(spot["sourceT2"]["payload"]["path"]);spot_pool=spot_path.read_bytes()
    record=spot_pool[spot["byteOffset"]:spot["byteOffset"]+96];need(sha(record)==spot["sha256"],"Captured Spot944 record differs")
    spot_tile=rows(record,5)
    matrix_state_evidence=matrix_and_pass_state_audit(draws,shadow,record)
    role=[x for x in draws if x["atlas"]=="14555788"];spot_draws=[x for x in draws if x["atlas"]=="971957c7"]
    known_spot=[x for x in spot_draws if x["source"]];unknown=[x for x in draws if not x["source"]]
    role_materials=[x["source"]["material"] for x in role if x["source"]]
    spot_materials=[x["source"]["material"] for x in known_spot]
    # Explicit qualified status. Do not silently equate all eleven Spot draws
    # to Ardelia, or replace the external instance with HairT/LOD0/LOD1.
    need(len(role)==13 and len(role_materials)==13,"Observed Role caster source set changed")
    need(len(spot_draws)==11 and len(known_spot)==10 and len(unknown)==1 and unknown[0]["event"]==37,"Observed Spot partial identity contract changed")
    spot_projection_hashes={x["casterClipMatrix64"]["sha256"] for x in spot_draws}
    need(spot_projection_hashes=={"a2042d3691ab356e29ca52096f434440519bbaca00f7a8dc24b29f47a3bc46dd"},
        "All eleven captured Spot draws must use the same hash-locked original first64-byte VS cb2 projection")
    need({x["casterClipMatrix64"]["byteOffset"] for x in spot_draws}=={258816},"Spot original projection physical offset changed")
    external_comparison=cross_capture_external_comparison(unknown[0]["indexProof"]["canonicalU32SHA256"],payloads,links)
    alternate=[]
    for manifest in [RESULTS/"ShadowCasterLodSources/mesh-streams.json",RESULTS/"ShadowCasterLodSources/OtherCandidates/mesh-streams.json"]:
        if not manifest.exists():continue
        for mesh in read(manifest)["meshes"]:
            path=Path(mesh["indices"]["path"]);raw=path.read_bytes();need(sha(raw).lower()==mesh["indices"]["sha256"].lower(),"Alternate source mesh indices changed")
            alternate.append({"name":mesh["name"],"pathId":mesh["pathId"],"cab":mesh["cab"],"vertexCount":mesh["vertexCount"],
                "indexCount":mesh["indices"]["count"],"indexPayload":proof(path),"matchesUnknownCapturedCanonicalU32":sha(raw)==unknown[0]["indexProof"]["canonicalU32SHA256"]})
    return {"schema":"endfield-ardelia-shadow-caster-source-audit-v1","passed":True,"status":"ROLE_IDENTIFIED_SPOT_HAS_ONE_EXTERNAL_UNIDENTIFIED_INSTANCE",
        "completeSourceCasterIdentity":False,"sourceBuild":"20261016_66da2b09","capture":str(capture),"log":proof(log_path),
        "sourceInputs":source_proofs,"originalPrograms":programs,"programLinks":proof(LINKS),"runtimeIndex":proof(FNV_INDEX),
        "role":{"drawCount":len(role),"events":[x["event"] for x in role],"materialSequence":role_materials,"allIndicesExactlyMatched":True,
            "atlasDimensions":[int(role_info[2]),int(role_info[3])],"tile":role_tile,"derivedViewport":[role_tile[0]*role_info[2],role_tile[1]*role_info[3],role_tile[2]*role_info[2],role_tile[3]*role_info[3]],
            "sourceShadowBuffer":native_shadow_proof,"biasRow188":rows(shadow,188),"strengthRow34":rows(shadow,34)},
        "spot":{"drawCount":len(spot_draws),"identifiedArdeliaDrawCount":len(known_spot),"events":[x["event"] for x in spot_draws],
            "identifiedMaterialSequence":spot_materials,"unidentifiedEvents":[x["event"] for x in unknown],
            "absentArdeliaMaterialsComparedWithRole":[m for m in role_materials if m not in spot_materials],
            "atlasDimensions":[6144,4096],"nativeRecordIndex":944,"tile":spot_tile,
            "derivedViewport":[spot_tile[0]*6144,spot_tile[1]*4096,spot_tile[2]*6144,spot_tile[3]*4096],
            "recordSource":proof(spot_path),"recordByteOffset":spot["byteOffset"],"recordSHA256":sha(record),"recordRows":[rows(record,i) for i in range(6)],
            "qualification":"Ten exact Ardelia source index matches plus one independently positioned instance at sourceY298 (Ardelia Y300). Unknown draw37 has21303 indices/maxIndex4042 and another BaseMap hash. Do not substitute HairT or a guessed Ardelia LOD. Full Spot caster content is unresolved."},
        "clearingDrawOperations":clear_draws,"draws":draws,"alternateOriginalHairCandidates":alternate,
        "matrixAndPassStateEvidence":matrix_state_evidence,
        "spotCasterProjection":{"source":spot_draws[0]["casterClipMatrix64"],"allDrawEvents":[x["event"] for x in spot_draws],
            "allElevenMatricesIdentical":True,"matrixColumns":spot_draws[0]["casterClipMatrixRows"],
            "qualification":"Exact original caster projection. Preserve independently from Spot receiver record944; do not change that receiver record or multiply the source actor instance twice."},
        "projectionRoundTrip":{"roleMaximumAbsoluteError":matrix_state_evidence["roleMaxError"],
            "spotMaximumAbsoluteError":matrix_state_evidence["spotMaxError"],"spotBitExact":matrix_state_evidence["spotBitExact"],
            "operation":"clipFromShadow * originalReceiverWorldToShadow, compared with original VS cb2 first64 bytes; no additional instance matrix"},
        "sourceCullState":matrix_state_evidence["serializedPassStates"],
        "crossCaptureExternalInstance":external_comparison,
        "viewportEvidenceBoundary":"The frame log records RSSetViewports pointer calls but no numeric viewport/scissor fields. Viewports above derive from the hash-verified native role/Spot receiver tile records, corroborated by captured depth-resource dimensions. They are not direct numeric viewport API readback.",
        "textureEvidenceBoundary":"Top-mip plus creation-descriptor CRC32C corroborates source BaseMap identity/residency; it is not cryptographic proof of captured texture pixels, lower mip contents or runtime updates.",
        "integration":"Role13 can bind its exact source slot sequence. Set stochastic alpha on Cloth05/Fur02, cutout on Hair02/Cloth02/Cloth03, leave remaining Role slots opaque. All original caster VS variants are non-Fur and do not sample direction/length or evaluate shell coverage. Spot must omit the three absent Ardelia slots, not merely Fur02; its additional instance remains unresolved.",
        "scope":"Offline captured physical IB/CB bytes, serialized source shader links and original instruction disassembly only. No GPU, new capture, deformed-position equivalence, atlas-depth pixels, dynamic culling or final image parity."}


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=RESULTS/"shadow-caster-source-audit.json");args=parser.parse_args()
    report=audit(args);args.output.parent.mkdir(parents=True,exist_ok=True);args.output.write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({"passed":report["passed"],"roleDraws":report["role"]["drawCount"],"spotDraws":report["spot"]["drawCount"],
        "identifiedSpotDraws":report["spot"]["identifiedArdeliaDrawCount"],"completeSourceCasterIdentity":False,"output":str(args.output),"sha256":sha(args.output.read_bytes())}))


if __name__=="__main__":main()
