#!/usr/bin/env python3
"""Audit the complete captured40..58->Outline94 depth chain, offline only.

Reads existing capture/DXBC/physical windows; writes a new report without
rewriting earlier frozen source reports. Never starts Unity/native replay/GPU.
"""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
import shlex
import struct

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_outline_depth_producers_followup_audit import original, stage_window
from ardelia_outline_normal_producer_audit import commands, nonempty_command, resource, shader
from outline_material_inputs_audit import CAPTURES, INDEX, LINKS, PROJECT, read

ROOT = Path(__file__).resolve().parents[2]
OUT = PROJECT / "TestResults/ArdeliaFurSource"
OUTPUT = OUT / "outline-scene-depth-copy-source-audit.json"
FOLLOWUP = OUT / "outline-depth-producer-followup-source-audit.json"
RIM = OUT / "outline-opaque-rim-depth-source-audit.json"
ORDER = OUT / "pregb-depth-order-source-manifest.json"
COPY_PS, COPY_VS = "369077d5c1ad162e", "29650ea7d07a6c9a"
OUTLINE_PS = "75576a00d3d97fdf"
DSV = "0x00000018B53158A0"
DEST = "0x00000018DBAB5120"


def row(raw, index):
    return list(struct.unpack_from("<4f", raw, index * 16))


def matrix(raw, first):
    columns = [row(raw, first + i) for i in range(4)]
    return [[columns[c][r] for c in range(4)] for r in range(4)]


def mul(a, b):
    return [[sum(a[i][k] * b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]


def error(a, b):
    return max(abs(x - y) for ar, br in zip(a, b) for x, y in zip(ar, br))


def api_records(lines):
    records = []
    for i, text in enumerate(lines):
        match = re.match(r"^(\d{6}) (\w+)\((.*)\)(?: hash=([\da-f]+))?$", text)
        if not match:
            continue
        end = next((j for j in range(i + 1, len(lines)) if re.match(r"^\d{6} ", lines[j])), len(lines))
        records.append(dict(event=int(match[1]), api=match[2], args=match[3], shaderHash=match[4],
                            logLine=i + 1, command=text, details=lines[i + 1:end]))
    return records


def targets(record):
    result = {}
    for line in record["details"]:
        match = re.fullmatch(r"\s+(D|\d+): view=(0x[\da-fA-F]+) resource=(0x[\da-fA-F]+) hash=([\da-f]+)", line)
        if match:
            result[match[1]] = dict(view=match[2], resource=match[3], creationHash=match[4])
    return result


def executions(records):
    rts, dsv, uavs = {}, None, {}
    vs = ps = cs = None
    output = []
    for record in records:
        api = record["api"]
        if api in ("VSSetShader", "PSSetShader", "CSSetShader"):
            if api == "VSSetShader": vs = record["shaderHash"]
            elif api == "PSSetShader": ps = record["shaderHash"]
            else: cs = record["shaderHash"]
        elif api == "OMSetRenderTargets":
            bound = targets(record)
            rts = {k: v for k, v in bound.items() if k != "D"}
            dsv = bound.get("D")
            pointer = re.search(r"pDepthStencilView:(0x[\da-fA-F]+)", record["args"])
            need(pointer is not None and (pointer[1] == "0x0000000000000000" or dsv is not None),
                 "Non-null DSV has no resource identity")
        elif api == "CSSetUnorderedAccessViews":
            start = int(re.search(r"StartSlot:(\d+)", record["args"])[1])
            count = int(re.search(r"NumUAVs:(\d+)", record["args"])[1])
            for slot in range(start, start + count): uavs.pop(str(slot), None)
            uavs.update(targets(record))
        elif api.startswith("Draw"):
            output.append(dict(event=record["event"], operation=api, logLine=record["logLine"],
                               command=record["command"], vertexProgram=vs, pixelProgram=ps,
                               renderTargets=dict(rts), depthStencil=dsv))
        elif api.startswith("Dispatch"):
            output.append(dict(event=record["event"], operation=api, logLine=record["logLine"],
                               command=record["command"], computeProgram=cs, unorderedAccess=dict(uavs)))
    return output


def descriptor(cap, event, slot, hash32):
    path = one(cap.glob(f"{event:06d}-{slot}={hash32}-*.dsc"), "Unique output descriptor required")
    return dict(file=proof(path), values=dict(x.split("=", 1) for x in shlex.split(path.read_text(encoding="utf-8-sig"))))


def instruction_slice(assembly, first, last):
    text = [x.strip() for x in assembly[first - 1:last]]
    return dict(firstLine=first, lastLine=last, instructions=text,
                instructionSHA256=hashlib.sha256("\n".join(text).encode()).hexdigest())


def camera_contract(cap, lines, followup):
    rows, transforms, globals_ = [], [], []
    for event in (50, 51, 52, 53, 54, 94):
        ps = one((x.rsplit("hash=", 1)[1] for x in lines if x.startswith(f"{event:06d} PSSetShader(")), "Unique source PS required")
        transform, tp = stage_window(cap, lines, event, "VS", 0, ps)
        values, gp = stage_window(cap, lines, event, "VS", 1, ps)
        transforms.append(transform); globals_.append(values)
        rows.append(dict(event=event, transform=tp, globals=gp))
    need(all(x == transforms[0] for x in transforms) and all(x == globals_[0] for x in globals_),
         "Producer50..54 and consumer94 physical camera bytes differ")
    transform, values = transforms[0], globals_[0]
    need(hashlib.sha256(transform).hexdigest() == "ccfd5c49bf30d0413cce25a224f5f20b20c9cc2f94bd921814c8f3afd3d143f9"
         and hashlib.sha256(values).hexdigest() == "7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6",
         "Frozen physical camera packet changed")
    projection, carrier, view = matrix(transform, 8), matrix(transform, 32), matrix(transform, 0)
    for i in range(3): view[i][3] = 0.
    no_offset = [list(r) for r in projection]; no_offset[0][2] = no_offset[1][2] = 0.
    jitter = row(values, 19)
    shift = [[float(i == j) for j in range(4)] for i in range(4)]
    shift[0][3], shift[1][3] = -2 * jitter[2], 2 * jitter[3]
    classification = dict(carrierVsProjectionWithoutOffAxisTerms=error(carrier, mul(no_offset, view)),
                          manuallyJitteredCarrierVsRecordedProjection=error(mul(shift, carrier), mul(projection, view)))
    need(max(classification.values()) < 1e-6 and projection[1][1] < 0, "Source carrier/manual-jitter classification changed")
    geometry_slices = []
    index = read(INDEX)
    for event in (50, 51, 52, 53, 54):
        runtime = one((x.rsplit("hash=", 1)[1] for x in lines if x.startswith(f"{event:06d} VSSetShader(")), "Unique source VS required")
        if event in (53, 54):
            source = one((r for r in followup["postActorStages53_54"]["draws"] if r["event"] == event), "Frozen source stage missing")["sourceVS"]
            identity, asm = original(source["source"]["path"], runtime)
        else: identity, asm = shader(index, runtime)
        jitter_lines = [i for i, x in enumerate(asm) if "cb1[19]." in x]
        need(len(jitter_lines) == 1, "Source raster jitter consumer changed")
        at = jitter_lines[0]
        need("l(0x40000000, 0xc0000000," in asm[at + 1] if event in (53, 54) else True,
             "Stage53/54 explicit source raster-shift signs changed")
        geometry_slices.append(dict(event=event, source=identity,
                                   rasterJitter=instruction_slice(asm, max(1, at - 5), min(len(asm), at + 7))))
    return dict(allSixPhysicalCameraWindowsByteExact=True, windows=rows,
                globals=dict(screenSize=row(values, 0), screenSizeAlias=row(values, 1), zBufferParams=row(values, 2),
                             projectionParams=row(values, 3), orthoParams=row(values, 4), screenParams=row(values, 5),
                             jitterPixelsAndUV=jitter),
                transform=dict(recordedProjection=projection, carrierVP=carrier, rotationOnlyView=view),
                matrixClassification=classification, sourceRasterJitterSlices=geometry_slices,
                linearEyeDepth="1 / (rawDepth * ZBufferParams.z + ZBufferParams.w); this conversion occurs at Outline94, not Blit58.",
                previewRule="Use the actual current no-TAA producer-owned GPU VP/View, attachment grid/origins and depth coefficients for its projection; jitterUV is0. Do not bind capture2560x1600, near.1/far10000 or nonzero capture jitter to another preview depth texture.")


def run():
    cap = one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"), "Unique source capture2 required")
    log = cap / "log.txt"; lines = log.read_text(encoding="utf-8-sig").splitlines()
    followup, rim, order = read(FOLLOWUP), read(RIM), read(ORDER)
    need(all(x["passed"] for x in (followup, rim, order)), "Frozen upstream source report failed")
    records = api_records(lines); active = executions(records)
    bounded = [r for r in records if 40 <= r["event"] <= 94]
    names = Counter(r["api"] for r in bounded)
    need(not any(x.startswith(("Copy", "Resolve", "Update", "Map", "OMSetRenderTargetsAnd")) for x in names),
         "New unreviewed direct-resource/combined-UAV mutation API in chain")
    middle = [x for x in active if 55 <= x["event"] <= 58]
    need([(x["event"], x["operation"]) for x in middle] == [(55, "Dispatch"), (56, "DrawInstanced"), (57, "DrawInstanced"), (58, "DrawInstanced")],
         "Source55..58 execution sequence changed")
    need(all(x.get("depthStencil") is None for x in middle), "Unexpected depth-writing raster draw55..58")
    need({x["resource"] for x in middle[0]["unorderedAccess"].values()} == {"0x000000193E673420", "0x0000001002F34F20"},
         "Compute55 output identities changed")
    uavs = [dict(slot=int(slot), resource=target, descriptor=descriptor(cap, 55, "u" + slot, target["creationHash"]))
            for slot, target in middle[0]["unorderedAccess"].items()]
    need(all(x["descriptor"]["values"]["type"] == "Buffer" for x in uavs), "Compute55 output is not an audited buffer")
    source_writes = [
        x for x in active if 40 <= x["event"] <= 58 and (x.get("depthStencil") or {}).get("resource") == DSV]
    need([x["event"] for x in source_writes] == list(range(40, 55)), "Source DSV draw sequence differs from40..54")
    clears = [r for r in bounded if r["event"] <= 58 and r["api"] == "ClearDepthStencilView"]
    need(len(clears) == 1 and clears[0]["event"] == 40 and "ClearFlags:3, Depth:0.000000, Stencil:0" in clears[0]["args"]
         and any("resource=" + DSV in s for s in clears[0]["details"]),
         "DSV clear/reset sequence changed")
    dest_writes = [x for x in active if 58 <= x["event"] <= 94 and (
        any(t["resource"] == DEST for t in x.get("renderTargets", {}).values()) or
        any(t["resource"] == DEST for t in x.get("unorderedAccess", {}).values()))]
    need(len(dest_writes) == 1 and dest_writes[0]["event"] == 58, "Outline94 t3 has another raster/UAV producer")
    need(not any(DEST in str(r) for r in bounded if r["api"].startswith("Clear")), "Outline t3 has an unreviewed clear")
    pi, pa = original(followup["depthBlit58"]["sourcePS"]["source"]["path"], COPY_PS)
    vi, va = original(followup["depthBlit58"]["sourceVS"]["source"]["path"], COPY_VS)
    need(pa[25].strip() == "sample_l_indexable(texture2d)(float,float,float,float) o0.xyzw, v1.xyxx, t0.xyzw, s0, cb0[2].x", "Blit58 PS changed")
    blits = []
    sampler94 = nonempty_command(lines, 94, "PSSetSamplers", "0: handle=")
    sampler_handle = one((re.search(r"0: handle=(0x[\da-fA-F]+)", s)[1] for s in sampler94["lines"] if "0: handle=" in s), "Sampler handle missing")
    for event, expected_input, expected_format in ((56, DSV, "R32_FLOAT"), (57, "0x00000018B53160E0", "R10G10B10A2_UNORM"), (58, DSV, "R32_FLOAT")):
        execution = one((x for x in middle if x["event"] == event), "Blit execution missing")
        need(execution["vertexProgram"] == COPY_VS and execution["pixelProgram"] == COPY_PS, "Blit program differs")
        texture = resource(cap, lines, event, 0, COPY_PS)
        need(texture["resource"] == expected_input, "Blit source resource differs")
        raw, cb = stage_window(cap, lines, event, "PS", 0, COPY_PS)
        vsraw, vcb = stage_window(cap, lines, event, "VS", 0, COPY_PS)
        need(vsraw == raw and row(raw, 0) == [1., 1., 0., 0.] and row(raw, 2)[0] == 0., "Blit physical scale/mip packet differs")
        dest = one(execution["renderTargets"].values(), "Blit output must be one RT")
        dest_desc = descriptor(cap, event, "o0", dest["creationHash"])
        need(dest_desc["values"]["format"] == expected_format and all(dest_desc["values"][k] == v for k, v in (("width", "2560"), ("height", "1600"), ("mips", "1"), ("msaa", "1"))), "Blit output format/grid differs")
        samplers = commands(lines, event, "PSSetSamplers")
        explicit = [x for x in samplers if any("0: handle=" + sampler_handle in s for s in x["lines"])]
        need(explicit, "Blit sampler differs from PointClamp reference")
        blits.append(dict(event=event, execution=execution, source=texture, output=dest, outputDescriptor=dest_desc,
                          pixelCB=cb, vertexCB=vcb, scaleBias=row(raw, 0), mip=row(raw, 2)[0], samplerCommands=samplers))
    t3 = resource(cap, lines, 94, 3, OUTLINE_PS)
    need(t3["resource"] == DEST and blits[-1]["output"]["resource"] == DEST, "Source58->94 pointer chain differs")
    reflection = one((r for r in read(LINKS)["reflections"] if r["shader"] == "HGRP/CharacterNPR_Hair" and r["entry"] == 455), "Outline reflection missing")
    sampler = one((b for s in reflection["descriptorSets"] for b in s["bindings"] if b["name"] == "s_point_clamp_sampler"), "Source PointClamp identity missing")
    need(sampler["packedBinding"] == 0xff00ff03, "PointClamp s0 reflection changed")
    metadata_path = Path(pi["source"]["path"]).parent / "serialized_shader.json"
    metadata = read(metadata_path)
    state = metadata["m_SubShaders"][0]["m_Passes"][0]["m_State"]
    need([state[k]["val"] for k in ("zTest", "zWrite", "culling", "alphaToMask")] == [8, 0, 0, 0], "Source Blit point pass raster state changed")
    blend = state["rtBlend"][0]
    need([blend[k]["val"] for k in ("srcBlend", "destBlend", "srcBlendAlpha", "destBlendAlpha", "blendOp", "blendOpAlpha", "colMask")] == [1, 0, 1, 0, 0, 0, 15], "Source Blit point pass blend/color mask changed")
    recovery_links_path = metadata_path.parents[2] / "blit-program-links.json"
    recovery_links = read(recovery_links_path)
    point_reflection = one((r for r in recovery_links["reflections"] if r["entry"] == 0), "Source Blit PointClamp reflection missing")
    need(any(b["name"] == "sampler_PointClamp" for s in point_reflection["descriptorSets"] for b in s["bindings"]), "Source Blit pass0 is not PointClamp")
    outline, outline_asm = shader(read(INDEX), OUTLINE_PS, "ba531aa9a0bfb47310fa1a1ab793d6aa0381fdf39da7cbcc666cecca91739cbf")
    depth_ops = [dict(line=i + 1, instruction=s.strip()) for i, s in enumerate(outline_asm) if "t3." in s or "cb1[2]." in s]
    viewports = [r for r in records if 40 <= r["event"] <= 58 and r["api"] in ("RSSetViewports", "RSSetScissorRects")]
    destination_refs = [dict(logLine=r["logLine"], event=r["event"], api=r["api"], command=r["command"], details=r["details"])
                        for r in bounded if any("resource=" + DEST in s for s in r["details"])]
    need(all(x["api"] in ("OMSetRenderTargets", "PSSetShaderResources") for x in destination_refs), "Unreviewed destination reference kind")
    return dict(schema="endfield-ardelia-outline-scene-depth-copy-source-v1", passed=True,
        scope="Read-only cached original source58 sampling and complete40..58->94 resource-write/camera packet audit. No Unity/GPU/pixel payload/viewport numeric/full-frame claim; earlier source reports are not rewritten.",
        extractor=proof(Path(__file__)), sourceLog=proof(log), frozenEvidence=[proof(p) for p in (FOLLOWUP, RIM, ORDER)],
        sourceDSV=DSV, sourceFar0Stencil0Clear=clears[0], dsvRasterExecutions40Through54=source_writes,
        executions55Through58=middle, compute55Outputs=uavs, complete55Through58HasNoDSVWrite=True,
        blitProgram=dict(vertex=vi, pixel=pi, vertexInstructions=instruction_slice(va, 19, len(va)), pixelInstructions=instruction_slice(pa, 18, len(pa)),
            serializedSource=proof(metadata_path), pointPassIndex=0, zTest=8, zWrite=0, cull=0, alphaToMask=0,
            blend0={k: blend[k]["val"] for k in ("srcBlend", "destBlend", "srcBlendAlpha", "destBlendAlpha", "blendOp", "blendOpAlpha", "colMask")},
            reflectionLinks=proof(recovery_links_path), pointReflection=point_reflection,
            sameBytecodeLinearPassBoundary="The exact VS/PS pair also occurs in LinearClamp pass1. Runtime shader hash alone cannot select the sampler; source pass0 reflection and independent actual sampler-handle identity are both retained."),
        blits56Through58=blits, outline94DepthBinding=t3, destinationReferences58Through94=destination_refs,
        destinationHasOneProducer58AndNoLaterWrite=True, sourcePointClampReflection=sampler,
        sameDepthBlitAndOutlineSamplerHandle=sampler_handle,
        samplerEvidenceBoundary="Static source PointClamp reflection plus identical captured runtime sampler handles. No exported live D3D11_SAMPLER_DESC or captured depth texels.",
        numericContract=dict(sourceDSVResourceFormat=blits[-1]["source"]["descriptor"]["format"],
            sourceDSVSRVTypedFormat="R32_FLOAT_X8X24_TYPELESS (dedup descriptor view name)", outputFormat="R32_FLOAT",
            operation="Original PS SampleLevel0 returns float4 unchanged; single-channel R32 destination retains R only. No depth linearization, gamma/color conversion, projection, Z inversion or RGBA packing step exists in this shader.",
            consumer=outline, depthSampleAndLinearizationInstructions=depth_ops,
            capturedPixels=False, actualHardwareCopyBitEquality=False),
        rasterGrid=dict(width=2560, height=1600, msaa=1, mips=1, scaleBias=[1., 1., 0., 0.],
            fullscreenVertices=[dict(id=0, clipXY=[-1,-1], UV=[0,1]), dict(id=1, clipXY=[3,-1], UV=[2,1]), dict(id=2, clipXY=[-1,3], UV=[0,-1])],
            d3dMapping="For a zero-origin full-size D3D11 viewport: SV_Position=(x+.5,y+.5), interpolatedUV=((x+.5)/W,(y+.5)/H); top-left row maps to textureV0. No half-texel offset or explicit shader Y flip.",
            viewportAndScissorSetters=viewports, viewportAndScissorNumericPayloadExported=False,
            conditionalIdentity="Original logs export viewport/scissor CPU pointers only. Whole-grid identity additionally requires viewport origin0/full dimensions and no clipping scissor; resource dimensions and unit UV scale do not prove these unexported values."),
        camera=camera_contract(cap, lines, followup),
        proposedRuntimeProduct=dict(name="Independent current-camera sourceScene-depth product after source40..54", fields=[
            "D32S8 after copied PreGB plus source50..54 continuation; R32 raw snapshot after original58-equivalent operation",
            "cameraId/frame/subject, width/height, original/current source-kind and sourceEvents/executedCounts",
            "producer-owned View/GPU VP, actual source/destination TextureUVOrigin, zero current jitter, matching projection depth parameters"],
            resourceChoice="Copy existing immutable NativePreGB.D32S8 into an independent same-format/same-grid D32S8, then continue50..54. Keep PreGB normal/coverage/selectedDepth and its source40..49 selection unchanged. In-place continuation matches original chronology only if the API explicitly versions that product and every earlier consumer/readback is complete; current product has no such version contract.",
            snapshot="Separate raster pass reads completed D32S8 as SRV with PointClamp/LOD0 and writes single-sample R32 only, with no bound DSV. Record read/write dependencies; no simultaneous DSV-write/SRV alias. Bind orientation from the two actual handles via public RenderGraph origins, never guessed GL(true).",
            consumer="Bind raw R32 plus the same current projection ZBufferParams/screen grid and explicit owner/frame readiness; no URP main-depth bridge or old PreGB selectedDepth substitution. Keep normal coverage separate. Missing/unsupported producer rejects native consumer.",
            previewScope="No-TAA perspective D3D11 current-preview map; do not transplant original nonzero jitter or original near/far into this texture. Shared source signatures/math do not establish source animation/environment pixels."),
        readiness=dict(sourceCopyMathAndResourceSequence=True, intervening55Through58WritesClosed=True,
                       cameraPacketConsistencyClosed=True, sourceViewportNumericsClosed=False,
                       RuntimeModified=False, GPUExecuted=False, sourceDepthProducerDeployed=False, originalFrameParity=False))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args(); result = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps(dict(passed=True, sourceDSVDraws=len(result["dsvRasterExecutions40Through54"]),
        middle=[(r["event"],r["operation"]) for r in result["executions55Through58"]],
        sourceCameraBytesEqual=True, report=str(args.output)), ensure_ascii=True))


if __name__ == "__main__": main()
