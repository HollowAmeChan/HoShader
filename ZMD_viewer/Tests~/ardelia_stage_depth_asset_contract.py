#!/usr/bin/env python3
"""Freeze source53/54 depth mesh, state and relative-position inputs.

Read cached original stage JSON/DXBC, Ardelia physical CB/VB/IB and existing
canonical Mesh.asset bytes. No extraction, Unity, GPU or asset/runtime edits.
Existing mesh assets are reused; output binaries contain oracle clip results,
not replacement geometry. No Goo/Blender geometry participates.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need, one, proof, identity, mul, inverse, maximum
from ardelia_outline_depth_producers_followup_audit import STAGE, original, row, words, stage_window, vertex_index_identity
from ardelia_pregb_depth_order_audit import inherited
from fur_instruction_oracle import f32
from outline_material_inputs_audit import CAPTURES, PROJECT, read
from outline_prelight_oracle import OriginalSlice, slice_evidence

REPO=Path(__file__).resolve().parents[2]
ASSETS=PROJECT/"Assets/EndfieldPreview/NativeStage061736"
OUT=PROJECT/"TestResults/ArdeliaFurSource/StageDepth"
SCENE=PROJECT/"Assets/EndfieldPreview/EndministratorPreview.unity"
LIGHTING=PROJECT/"TestResults/ArdeliaFurSource/native-lighting-source-audit.json"
FOLLOWUP=PROJECT/"TestResults/ArdeliaFurSource/outline-depth-producer-followup-source-audit.json"


def digest(data):return hashlib.sha256(data).hexdigest()
def packed(values,code="f"):return struct.pack("<"+str(len(values))+code,*values)
def det3(m):
    return (m[0][0]*(m[1][1]*m[2][2]-m[1][2]*m[2][1])
        -m[0][1]*(m[1][0]*m[2][2]-m[1][2]*m[2][0])
        +m[0][2]*(m[1][0]*m[2][1]-m[1][1]*m[2][0]))
def mv(m,v):return [sum(x*y for x,y in zip(r,v)) for r in m]
def transpose_columns(columns):return [[columns[c][r] for c in range(4)] for r in range(4)]
def rows_f32(m):return [[f32(v) for v in r] for r in m]


def asset_proof(name,mesh):
    """Mesh YAML single-stream Float32 bytes, independent of Unity GetVertices."""
    path=ASSETS/"Meshes"/(name+".asset");text=path.read_text(encoding="utf-8-sig")
    copy=ASSETS/"SourceMeshJson"/(name+".mesh.json")
    need(read(copy)==mesh,"Copied semantic source mesh differs from original JSON")
    count=int(one(re.findall(r"(?m)^    m_VertexCount: (\d+)$",text),"Asset vertex count missing"))
    need(count==mesh["m_VertexCount"],"Saved asset vertex count changed")
    channel_text=text.split("    m_Channels:\n",1)[1].split("    m_DataSize:",1)[0]
    channels=[tuple(map(int,m)) for m in re.findall(r"- stream: (\d+)\s+offset: (\d+)\s+format: (\d+)\s+dimension: (\d+)",channel_text)]
    need(len(channels)==14 and channels[0]==(0,0,0,3),"Source POSITION is no longer stream0 Float32x3 offset0")
    need(all(stream==0 and fmt==0 for stream,offset,fmt,dim in channels if dim),"Saved source stream contains unsupported packing")
    raw=bytes.fromhex(one(re.findall(r"(?m)^    _typelessdata: ([a-fA-F\d]+)$",text),"Saved asset semantic payload missing"))
    stride=len(raw)//count
    need(len(raw)==stride*count and stride==max(o+d*4 for s,o,f,d in channels if d),"Saved asset stream stride changed")
    actual=b"".join(raw[i*stride:i*stride+12] for i in range(count));expected=packed(mesh["positions"])
    need(actual==expected,"Saved Mesh.asset POSITION float32 bits differ from source/captured VB")
    index_format=int(one(re.findall(r"(?m)^  m_IndexFormat: (\d+)$",text),"Saved index format missing"))
    indices=bytes.fromhex(one(re.findall(r"(?m)^  m_IndexBuffer: ([a-fA-F\d]+)$",text),"Saved index payload missing"))
    need(index_format==0 and indices==packed(mesh["indices"],"H"),"Saved Mesh.asset UInt16 index sequence differs from source/captured IB")
    meta=path.with_suffix(".asset.meta");guid=one(re.findall(r"(?m)^guid: ([a-f\d]{32})$",meta.read_text()),"Asset GUID missing")
    return dict(asset=proof(path),meta=proof(meta),guid=guid,fileID=4300000,copiedSourceMesh=proof(copy),
        vertexCount=count,vertexStride=stride,positionSemantic=dict(stream=0,offset=0,format="Float32",dimension=3),
        positionFloat32SHA256=digest(actual),indexUInt16SHA256=digest(indices),exactAllPositionBits=True,exactAllIndexBits=True,
        reuseInstruction="AssetDatabase.LoadAssetAtPath<Mesh>(asset path); retain original positions/indices/winding and DrawMesh with source-specific relative vertex inputs. Do not create a primitive or replacement mesh.",
        reconstructionFallback="Only if the asset is genuinely missing: use existing SourceMeshJson Float32 XYZ unchanged, original UInt16 indices, source submesh range/topology; no sign swap, axis rotation, winding reversal or geometry fit. This audit creates no Mesh asset.")


def state_contract(record,node,sources):
    pairs={(x["shader"],x["subshaderIndex"],x["passIndex"],x["passName"]) for x in record["exactVSPSPairCandidates"]}
    family,subshader,pass_index,pass_name=one(pairs,"Stage VS/PS pair has ambiguous pass state")
    source_path=STAGE/"shaders"/family.replace("/","_")/"serialized_shader.json"
    raw=read(source_path)["m_SubShaders"][subshader]["m_Passes"][pass_index]["m_State"]
    material=one((x for x in sources["materials"] if x["source"]==node["materials"][0]["target"]),"Stage source material missing")
    floats={x["name"]:x["value"] for x in material["floats"]}
    def resolve(v):return floats[v["name"]] if v["name"]!="<noninit>" else v["val"]
    keys=("zClip","zTest","zWrite","culling","offsetFactor","offsetUnits","stencilReadMask","stencilWriteMask","stencilRef")
    resolved={k:resolve(raw[k]) for k in keys}
    resolved["stencilOp"]={k:resolve(v) for k,v in raw["stencilOp"].items()}
    need(pass_name==raw["m_Name"]=="HGBuffer","Stage pass no longer matches HGBuffer")
    need([resolved[k] for k in keys]==[1,4,1,0 if record["event"]==53 else 2,0,0,255,255,0 if record["event"]==53 else 5]
        and resolved["stencilOp"]==dict(**{"pass":2,"fail":0,"zFail":0,"comp":8}),"Selected source HGBuffer render state changed")
    return dict(shader=family,subshader=subshader,passIndex=pass_index,passName=pass_name,serializedShader=proof(source_path),
        material=material["source"],sourceMaterialProperties={raw[k]["name"]:floats[raw[k]["name"]] for k in keys if raw[k]["name"]!="<noninit>"},
        authoredState={k:raw[k] for k in (*keys,"stencilOp","stencilOpFront","stencilOpBack")},resolved=resolved,
        replay="Private depth-only pass, ColorMask0; source logical ZTest LEqual/ZWriteOn/ZClipOn (Unity handles D3D11 reversed Z), source CullOff/Back, stencil Always Replace with exact ref/read/write. No custom depth bias or alpha clip.",
        boundary="Capture exports state-object pointers and StencilRef, not D3D11_RASTERIZER_DESC/DEPTH_STENCIL_DESC. Logical state comes from exact VS+PS source ShaderLab pass and source material; pointer sharing corroborates reuse, not an invented descriptor.")


def source_oracle(record,mesh,object_cb,camera_cb,global_cb,output):
    vertex,asm=original(record["originalVS"][0]["path"],record["vsRuntimeHash"])
    pixel,psasm=original(record["originalPS"][0]["path"],record["psRuntimeHash"])
    need(not any("discard" in x or "oDepth" in x or x.strip().startswith("retc") for x in psasm),"Source stage clips or writes SV_Depth")
    need(words(object_cb,4)[3]==0,"Source stage now enables a non-rigid position path")
    if record["event"]==53:
        world=slice_evidence(asm,212,216);clip=slice_evidence(asm,239,244);zw=slice_evidence(asm,271,271)
        need(world["instructions"][0].startswith("mul r3.xyz, r2.wwww") and world["instructions"][3].startswith("add r4.yzw, -cb0[44]"),"Sphere source world path changed")
        need(clip["instructions"][-1].startswith("mad o0.xy,") and zw["instructions"]==["mov o0.zw, r6.zzzw"],"Sphere output clip path changed")
    else:
        world=slice_evidence(asm,48,52);clip=slice_evidence(asm,53,59);zw=None
        need(world["instructions"][3].startswith("add r1.xyz, -cb0[44]") and clip["instructions"][-1]=="mov o0.zw, r1.zzzw","Floor source world/clip path changed")
    constants={**{"cb2["+str(i)+"]":row(object_cb,i) for i in range(4)},**{"cb0["+str(i)+"]":row(camera_cb,i) for i in [32,33,34,35,44]},"cb1[19]":row(global_cb,19)}
    def selected(instructions):
        return [re.sub(r"cb2\[r(?:1\.z|0\.x) \+ (\d+)\]",lambda m:"cb2["+m[1]+"]",x) for x in instructions]
    all_clips=[];all_prejitter=[];all_relative=[];fixtures=[];reduction_error=0.
    object_rows=transpose_columns([row(object_cb,i) for i in range(4)]);vp=transpose_columns([row(camera_cb,i) for i in range(32,36)])
    origin=row(camera_cb,44)[:3];jitter=row(global_cb,19)[2:]
    count=mesh["m_VertexCount"];chosen={0,1,2,count-1,*range(0,count,max(1,count//8))}
    for i in range(count):
        p=list(struct.unpack("<3f",packed(mesh["positions"][i*3:i*3+3])))
        registers=dict(constants)
        if record["event"]==53:registers.update({"r2":[0,0,p[0],p[1]],"r4":[p[2],0,0,0]})
        else:registers["v0"]=[*p,0]
        machine=OriginalSlice(registers).run(selected(world["instructions"]))
        relative=machine.registers["r3"][:3] if record["event"]==53 else machine.registers["r0"][1:]
        machine.run(clip["instructions"][:4])
        prejitter=list(machine.registers["r6" if record["event"]==53 else "r1"])
        machine.run(clip["instructions"][4:])
        if zw:machine.run(zw["instructions"])
        result=machine.registers["o0"]
        need(all(math.isfinite(v) for v in (*relative,*result)),"Source instruction oracle produced nonfinite output")
        absolute=mv(object_rows,[*p,1]);reduced=mv(vp,[*(absolute[k]-origin[k] for k in range(3)),1])
        reduced[0]-=2*reduced[3]*jitter[0];reduced[1]+=2*reduced[3]*jitter[1]
        error=max(abs(a-b) for a,b in zip(result,reduced));reduction_error=max(reduction_error,error)
        all_clips.extend(result);all_prejitter.extend(prejitter);all_relative.extend(relative)
        if i in chosen:fixtures.append(dict(vertex=i,positionOS=p,expectedRelativePosition=relative,expectedClipBeforeRasterJitter=prejitter,expectedClip=result,
            expectedRawDepth=result[2]/result[3] if result[3]!=0 else None,positiveW=result[3]>0,independentDoubleReductionMaxError=error))
    need(reduction_error<1e-4,"Independent matrix reduction disagrees with original relative-world/clip instruction slices")
    clip_path=output/(record["node"]+".source-clip-f32x4.bin");relative_path=output/(record["node"]+".source-relative-f32x3.bin")
    prejitter_path=output/(record["node"]+".source-prejitter-clip-f32x4.bin")
    clip_path.write_bytes(packed(all_clips));relative_path.write_bytes(packed(all_relative));prejitter_path.write_bytes(packed(all_prejitter))
    return dict(vertexProgram=vertex,pixelProgram=pixel,worldSlice=world,projectionJitterSlice=clip,outputZWSlice=zw,
        inputContract="InstanceID0, current sourceObject cb2[0..3] and uint cb2[4].w=0. Sphere rigid branch selects raw v0 POSITION; no bone/stream/tangent/color/UV displacement reaches SV_Position. Floor rigid VS consumes POSITION directly. Original live positions and indices match cached original Mesh JSON independently.",
        instanceFlags=words(object_cb,4)[3],sourceCameraOrigin=origin,sourceRelativeVP=vp,sourceRasterJitterUV=jitter,
        sourceFormula="Y*ObjectColumn1 -> MAD(ObjectColumn0,X,linear) -> MAD(ObjectColumn2,Z,linear); add(ObjectTranslation - cb0[44].xyz); then Y*VPColumn1 -> X MAD -> Z MAD -> add VPColumn3; jitterXY=(-2,+2)*clipW*row19.zw; preserve clip.zw",
        noTextureAlphaClip=True,noCustomDepthOutput=True,shaderBytecodeIdentityVerified=True,
        allVertexCount=count,allOriginalInstructionRelative=proof(relative_path),allOriginalInstructionClip=proof(clip_path),allOriginalInstructionPreJitterClip=proof(prejitter_path),fixtures=fixtures,
        maximumIndependentDoubleReductionError=reduction_error,
        scope="Bounded original instruction CPU float32 oracle, not GPU execution or source raster pixels. Source MAD is interpreted at float32 cutpoints; hardware refactoring/rounding remains an actual GPU check. Raster depth is clip Z/W after normal clipping/interpolation; behind-camera fixtures do not imply valid visible pixels.")


def relative_map_algebra(mesh,object_rows,camera_cb,source_to_preview):
    """Independent double-precision equality of absolute and relative maps.

    Re-express the captured source camera through the actual saved publisher
    map. This is an algebra fixture, not the current Viewer camera pose.
    """
    source_vp=transpose_columns([row(camera_cb,i) for i in range(32,36)])
    source_view_rotation=transpose_columns([row(camera_cb,i) for i in range(4)])
    for i in range(3):source_view_rotation[i][3]=0
    source_view_rotation[3]=[0,0,0,1]
    source_projection=mul(source_vp,inverse(source_view_rotation))
    preview_rotation=[r[:] for r in source_to_preview]
    for i in range(3):preview_rotation[i][3]=0
    preview_view_rotation=mul(source_view_rotation,inverse(preview_rotation))
    source_camera=[*row(camera_cb,44)[:3],1]
    preview_camera=mv(source_to_preview,source_camera)
    recovered_source_camera=mv(inverse(source_to_preview),preview_camera)
    relative_vp=mul(source_projection,mul(preview_view_rotation,preview_rotation))
    preview_view=[r[:] for r in preview_view_rotation]
    for i in range(3):preview_view[i][3]=-sum(preview_view_rotation[i][j]*preview_camera[j] for j in range(3))
    preview_vp=mul(source_projection,preview_view)
    need(maximum(relative_vp,source_vp)<1e-12,"P*(preview ViewRotation*SourceToPreviewRotation) does not recover source relative VP")
    need(max(abs(a-b) for a,b in zip(source_camera,recovered_source_camera))<1e-10,"Shared-map camera origin round-trip failed")
    maximum_clip_error=0.
    for i in range(mesh["m_VertexCount"]):
        p=[*mesh["positions"][i*3:i*3+3],1]
        absolute=mv(object_rows,p);world=mv(source_to_preview,absolute)
        direct=mv(preview_vp,world)
        relative=mv(relative_vp,[*(absolute[k]-recovered_source_camera[k] for k in range(3)),1])
        maximum_clip_error=max(maximum_clip_error,max(abs(a-b) for a,b in zip(direct,relative)))
    need(maximum_clip_error<1e-10,"Relative caller map differs from the independent absolute-world reference")
    return dict(sourceProjection=source_projection,sourceViewRotation=source_view_rotation,
        previewViewRotation=preview_view_rotation,previewCameraPosition=preview_camera[:3],recoveredSourceCameraOrigin=recovered_source_camera[:3],
        currentRelativeVPFormulaFixture=relative_vp,sourceRelativeVP=source_vp,
        relativeVPRecoveryError=maximum(relative_vp,source_vp),absoluteVsRelativeMaximumClipError=maximum_clip_error,
        allMeshVerticesChecked=mesh["m_VertexCount"],
        boundary="Independent double-precision coordinate algebra using the captured source camera transformed through the real saved publisher map. This is not the current Viewer camera or a GPU float32 equality claim. Production should compute current source origin once and preserve the source linear/relative-offset order rather than evaluating the large absolute product first.")


def winding(mesh):
    p=[mesh["positions"][i:i+3] for i in range(0,len(mesh["positions"]),3)];normals=[mesh["normals"][i:i+3] for i in range(0,len(mesh["normals"]),3)]
    pos=neg=zero=0
    for i in range(0,len(mesh["indices"]),3):
        a,b,c=[p[j] for j in mesh["indices"][i:i+3]];u=[b[k]-a[k] for k in range(3)];v=[c[k]-a[k] for k in range(3)]
        cross=[u[1]*v[2]-u[2]*v[1],u[2]*v[0]-u[0]*v[2],u[0]*v[1]-u[1]*v[0]]
        dot=sum(cross[k]*normals[mesh["indices"][i]][k] for k in range(3))
        if abs(dot)<1e-16:zero+=1
        elif dot>0:pos+=1
        else:neg+=1
    return dict(triangleCount=len(mesh["indices"])//3,positiveCrossDotSourceNormal=pos,negativeCrossDotSourceNormal=neg,degenerateOrNearZero=zero,
        firstTriangles=mesh["indices"][:min(18,len(mesh["indices"]))],basis="Original Unity XYZ, not a Blender/export basis. Signed cross/normal dot is a geometry diagnostic, not a new D3D front-face descriptor.",
        instruction="Keep original index order. Source ObjectToWorld and actor C=diag(-1,1,-1) both have positive determinant; no orientation reversal is needed. A future negative-scale current map must be rejected or separately audited, not silently repaired by index reversal.")


def preview_map():
    lighting=read(LIGHTING);need(lighting["passed"],"Captured lighting source coordinate audit missing")
    instance=lighting["coordinateMap"]["instanceMatrix"]
    # Recheck this authoritative source actor instance physical slice.
    captured=one((x for x in lighting["physicalConstantBindings"] if x["stage"]=="VS" and x["event"]==110 and x["slot"]==2),"Captured actor matrix source missing")
    pool=Path(captured["physicalPool"]["path"])
    with pool.open("rb") as stream:stream.seek(captured["byteOffset"]);raw=stream.read(captured["byteLength"])
    need(digest(raw)==captured["windowSHA256"] and transpose_columns([row(raw,i) for i in range(4)])==instance,"Captured actor instance physical bytes changed")
    script_meta=REPO/"ZMD_URP/Runtime/EndfieldPunctualPublisher.cs.meta";guid=one(re.findall(r"(?m)^guid: ([a-f\d]{32})$",script_meta.read_text()),"Punctual script GUID missing")
    text=SCENE.read_text(encoding="utf-8-sig");matches=[]
    for key,body in re.findall(r"--- !u!114 &(-?\d+)\n(.*?)(?=--- !u!|\Z)",text,re.S):
        if "guid: "+guid not in body or "Ardelia2:nativeBufferIndex=0" not in body:continue
        block=one(re.findall(r"(?m)^  sourceToWorld:\n((?:    e\d\d: [^\n]+\n){16})",body),"Saved Ardelia punctual source map missing")
        values={(int(r),int(c)):float(v) for r,c,v in re.findall(r"e(\d)(\d): ([^\n]+)",block)}
        matrix=[[values[r,c] for c in range(4)] for r in range(4)]
        go=int(one(re.findall(r"m_GameObject: \{fileID: (-?\d+)\}",body),"Publisher GO missing"))
        matches.append(dict(componentFileID=int(key),gameObjectFileID=go,sourceToPreview=matrix))
    current=one(matches,"Unique saved Ardelia source punctual map required")
    source_to_preview=current["sourceToPreview"]
    need(abs(det3(source_to_preview)-1)<2e-5,"Saved source-to-preview map must be orientation-preserving rigid")
    c=identity();c[0][0]=c[2][2]=-1
    # Current authoritative map is reused rather than reconstructed from a
    # possibly different actor or animated reference-bone transform.
    inferred_root=mul(mul(source_to_preview,instance),c)
    return dict(lightingSourceAudit=proof(LIGHTING),capturedActorWindow=captured,sourceActorInstance=instance,
        currentSavedScene=proof(SCENE),punctualPublisher=current,scriptGUID=guid,inferredConfiguredActorRoot=inferred_root,
        actorRootIsIdentityWithinCurrentFloat32Map=maximum(inferred_root,identity())<6e-5,
        sourceToPreviewDeterminant=det3(source_to_preview),
        authoritativeInput="Use the exact existing selected actor EndfieldPunctualPublisher.sourceToWorld. At the original setup it was actorRoot.localToWorld*C*inverse(captured actor draw110), C=diag(-1,1,-1). It is the same rigid map used by native lights/shadows/fog, not a per-mesh fitted transform.",
        sceneBinding="Stage53/54 follows the configured actor-root/world coordinate map, not Bip001, Head, any animated skin reference frame or MC bone. Existing absolute stage prefab hierarchy is source provenance only; do not instance it under a moved actor and apply the -300/300/-300 translation twice.",
        relativeCaller="currentSourceCameraOrigin = inverse(sourceToPreview) * float4(currentCamera.worldPosition,1); relative = sourceObject.linear*positionOS + (sourceObject.translation-currentSourceCameraOrigin), preserving source Ymul/Xmad/Zmad/add order; clip = producerRasterP * (currentViewRotation * sourceToPreviewRotation) * float4(relative,1). Use only 3x3 rotations in that second product: never apply camera/SourceToPreview translation again. Keep source near Z/W projection and current preview no-TAA raster jitter=0.",
        runtimeGuards="Same selected actor/subject and publisher map as this graph; sourceToPreview must remain finite, rigid and positive determinant. If changing actor root, refresh the shared map consistently for light/shadow/fog/stage rather than following a bone or only moving stage. Freeze map/origin/VP per graph and validate actual producer raster inputs.",
        boundary="This offline contract reads the saved publisher map and infers its configured root. It does not independently execute current Unity transform hierarchy, validate a moved runtime actor, or prove current camera pixel matching. Source jitter is preserved in original fixtures; the current preview no-TAA path deliberately uses zero jitter.")


def run(output):
    output.mkdir(parents=True,exist_ok=True)
    previous=read(FOLLOWUP);need(previous["passed"],"Required prior53/54 source follow-up audit missing")
    stage=read(STAGE/"stage-frame-audit.json");sources=read(STAGE/"source/stage-source.json")
    cap=one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"),"Unique Ardelia capture2 required");log=cap/"log.txt";lines=log.read_text(encoding="utf-8-sig").splitlines()
    mapping=preview_map();rows=[]
    for event in (53,54):
        record=one((r for r in stage["records"] if r["event"]==event),"Cached source stage missing")
        node=one((n for n in sources["nodes"] if n["name"]==record["node"]),"Source stage PPtr node missing")
        mesh=read(Path(record["geometry"]["sourceMesh"]));need(len(mesh["submeshes"])==1 and mesh["submeshes"][0]["topology"]==0,"Source mesh topology/submesh changed")
        need(mesh["submeshes"][0]["firstByte"]==0 and mesh["submeshes"][0]["baseVertex"]==0 and len(mesh["indices"])==mesh["submeshes"][0]["indexCount"],"Source mesh range changed")
        exact=vertex_index_identity(cap,event,record)
        obj,objp=stage_window(cap,lines,event,"VS",2,record["psRuntimeHash"])
        cam,camp=stage_window(cap,lines,event,"VS",0,record["psRuntimeHash"])
        glob,globp=stage_window(cap,lines,event,"VS",1,record["psRuntimeHash"])
        object_rows=transpose_columns([row(obj,i) for i in range(4)])
        need(object_rows==record["perDraw"]["objectToWorldRows"],"Current Ardelia source stage matrix differs from previously independently source-identified object")
        for token,key in ((" VSSetShader(","vsRuntimeHash"),(" PSSetShader(","psRuntimeHash")):
            need(inherited(lines,event,token)["command"].endswith("hash="+record[key]),"Current stage program differs from exact cached source")
        state=state_contract(record,node,sources)
        stencil=inherited(lines,event," OMSetDepthStencilState(")
        need(int(re.search(r"StencilRef:(\d+)\)",stencil["command"])[1])==state["resolved"]["stencilRef"],"Actual source stencil ref differs from its source HGBuffer state")
        result=dict(event=event,name=record["node"],sourceGameObject=node["source"],sourceTransformPathID=node["transformPathId"],sourceMesh=node["meshFilter"]["mesh"],
            sourceMeshJson=proof(Path(record["geometry"]["sourceMesh"])),currentCapturePhysicalGeometry=exact,savedUnityMesh=asset_proof(record["node"],mesh),winding=winding(mesh),
            indexCount=len(mesh["indices"]),sourceSubmesh=mesh["submeshes"][0],
            sourceObjectToWorld=object_rows,sourceObjectColumns=[row(obj,i) for i in range(4)],sourceObjectToWorldDeterminant=det3(object_rows),
            actualObjectCB=objp,actualCameraCB=camp,actualGlobalsCB=globp,sourceState=state,
            actualStatePointers=dict(depthStencil=stencil,rasterizer=inherited(lines,event," RSSetState(")),
            originalVS=source_oracle(record,mesh,obj,cam,glob,output),
            relativeMapAlgebra=relative_map_algebra(mesh,object_rows,cam,mapping["punctualPublisher"]["sourceToPreview"]))
        need(result["sourceObjectToWorldDeterminant"]>0,"Source stage unexpectedly reverses orientation")
        result["previewObjectToWorldAlgebraOnly"]=mul(mapping["punctualPublisher"]["sourceToPreview"],object_rows)
        result["preferredPreviewTransport"]="Retain original local mesh and original sourceObject linear/translation separately. Use shared publisher sourceToPreview and camera-relative source-origin algorithm; the precomputed product above is only an algebra/reference bound, not the recommended large-translation shader evaluation order."
        rows.append(result)
    return dict(schema="endfield-ardelia-stage53-54-depth-asset-contract-v1",passed=True,extractor=proof(Path(__file__)),
        scope="Reproducible cached-source-only contract for existing canonical stage Mesh assets and actual Ardelia source53/54 depth inputs. Original positions/UInt16 winding, source object transforms, VS relative origin/jitter and exactpair ShaderLab depth/stencil/cull are verified offline. No bundle re-extraction, Assets/Runtime mutation, Unity/GPU or source raster-pixel/full-stage material claim.",
        priorSourceFollowup=proof(FOLLOWUP),sourceStageAudit=proof(STAGE/"stage-frame-audit.json"),sourceStageDTO=proof(STAGE/"source/stage-source.json"),sourceLog=proof(log),
        sourceToPreview=mapping,draws=rows,
        producerSchedule="Keep exact independent D32S8 clearDepth0/stencil0 before actor40..49, then source expanded DepthOnlyOutline50..52, SphereOutside53 and CharFloorEffect54 in that order. Native material-normal coverage remains owned by40..49;53/54 are depth/stencil participants, not fabricated actor normals. Copy58 is the independently recovered PointClamp SampleLevel0 direct R32 depth copy; viewport/pixel equality remains separately bounded.",
        existingAssetsOnly=True,newMeshAssetsCreated=False,originalWholeShadersExecuted=False,actualGpuValidated=False)


def main():
    parser=argparse.ArgumentParser(description=__doc__);parser.add_argument("--output",type=Path,default=OUT);args=parser.parse_args()
    result=run(args.output);path=args.output/"stage53-54-depth-asset-contract.json"
    path.write_text(json.dumps(result,ensure_ascii=False,indent=2,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps(dict(passed=True,output=str(path),draws=[dict(event=x["event"],name=x["name"],guid=x["savedUnityMesh"]["guid"],vertices=x["savedUnityMesh"]["vertexCount"],indices=x["indexCount"],positionSHA256=x["savedUnityMesh"]["positionFloat32SHA256"],originalVerticesInterpreted=x["originalVS"]["allVertexCount"]) for x in result["draws"]]),ensure_ascii=False))

if __name__=="__main__":main()
