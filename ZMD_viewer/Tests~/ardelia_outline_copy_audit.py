#!/usr/bin/env python3
"""Recover/audit one small original Blit bundle; never starts Unity or GPU.

Default: read cached TestResults only. --recover-small-bundle reads the one
InitBundle index and <=64KiB selected CHK range, then runs existing offline
InlineShaderProbe/native-link tools. No whole-package or character extraction.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import struct
import subprocess
import sys

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_outline_normal_producer_audit import commands, constant_window, nonempty_command, resource
from fur_instruction_oracle import disassemble
from outline_material_inputs_audit import CAPTURES, LINKS, PROJECT, fnv0, read

UNPACK = Path("D:/ZMD_unpack")
OUT = PROJECT / "TestResults/AkekuriFurNative"
RECOVERY = OUT / "ArdeliaNormalCopyRecovery"
BUNDLE_NAME = "29a8f2b624d7f55078d7a15f.ab"
ASSET_PATH = "packages/com.hg.render-pipelines/runtime/shaders/utils/blit.shader"
GROUP = "0CE8FA57"
PS, VS = "369077d5c1ad162e", "29650ea7d07a6c9a"
PS_SHA = "801579e3538b5e63c15e1fb82ec5f0dbb3de838fad6c10e80228303cab60d54c"
VS_SHA = "fb74ef81af3c6b33e5107d98426670e2f7ab346f7d682e98a00e3e01ee6cda3c"
CAB = "CAB-efcc216cc7fc3300dfd22cef00cb39c7"
PATH_ID = 8218498280856943329


def invoke(args):
    result = subprocess.run([str(x) for x in args], capture_output=True, text=True, encoding="utf-8", errors="replace")
    need(result.returncode == 0, "Offline tool failed: " + result.stdout[-1500:] + result.stderr[-1500:])


def recover_small(vfs, recovery):
    sys.path.insert(0, str(UNPACK / "scripts"))
    from endfield_vfs import chacha20, parse_blc
    from endfield_manifest import EndfieldManifest
    from query_endfield_asset_paths import iter_asset_paths

    manifest_path = UNPACK / "output/endfield/builds/20261016_66da2b09/manifest/manifest.decompressed.bin"
    manifest = EndfieldManifest.from_path(manifest_path)
    selected = one((x for x in iter_asset_paths(manifest) if x.path == ASSET_PATH), "Exact original Blit asset path missing")
    need(selected.bundle == "initial/" + BUNDLE_NAME and selected.bundle_index == 177, "Original Blit manifest bundle changed")
    group = vfs / GROUP
    blc = group / (GROUP + ".blc")
    need(blc.stat().st_size <= 1024 * 1024, "Refuse a large BLC input")
    data = blc.read_bytes()
    records = []
    index = parse_blc(chacha20(data[12:], data[:12]), sample_limit=0,
                      file_visitor=lambda row: records.append(row) if row["name"] == "Data/Bundles/Windows/initial/" + BUNDLE_NAME else None)
    row = one(records, "Exact InitBundle entry not found")
    need(0 < row["length"] <= 65536 and row["length"] == 31943 and not row["use_encrypt"],
         "Refuse a changed, encrypted, or larger than64KiB bundle")
    need(index["files_seen"] <= 2048, "Refuse a widened index extraction scope")
    chunk = group / (row["chunk_md5"] + ".chk")
    with chunk.open("rb") as stream:
        stream.seek(row["offset"])
        raw = stream.read(row["length"])
    need(hashlib.md5(raw).hexdigest().upper() == row["data_md5"], "Original VFS range MD5 changed")
    bundle_dir = recovery / "Bundle"
    bundle_dir.mkdir(parents=True, exist_ok=True)
    target = bundle_dir / BUNDLE_NAME
    if target.exists():
        need(target.read_bytes() == raw, "Existing selected bundle differs; refuse overwrite")
    else:
        target.write_bytes(raw)
    extraction = {"schema": "endfield-small-blit-extraction-v1", "oneBundleOnly": True,
        "limitBytes": 65536, "sourceIndex": proof(blc), "sourceChunk": str(chunk),
        "sourceChunkWholeFileRead": False, "rangeBytesRead": len(raw), "indexEntries": index["files_seen"],
        "record": row, "originalManifest": proof(manifest_path), "assetPath": ASSET_PATH,
        "bundleIndex": selected.bundle_index, "bundle": proof(target)}
    (recovery / "small-extraction.json").write_text(json.dumps(extraction, indent=2) + "\n", encoding="utf-8")
    inline = recovery / "Inline"
    probe = UNPACK / "tools/EndfieldInlineShaderProbe/bin/Release/net10.0/EndfieldInlineShaderProbe.dll"
    invoke(["dotnet", probe, bundle_dir, inline])
    invoke([sys.executable, UNPACK / "work/shader_inline_probe/map_native_variants.py", inline, "blit"])
    invoke([sys.executable, UNPACK / "scripts/audit_endfield_shader_program_links.py", inline,
            "--out", recovery / "blit-program-links.json"])


def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def selected_shader(recovery, runtime, digest):
    root = recovery / "Inline/Hidden_HGRP_Blit"
    path = root / (digest.upper() + ".dxbc")
    raw = path.read_bytes()
    need(hashlib.sha256(raw).hexdigest() == digest and fnv0(raw) == runtime, "Original shader identity changed")
    asm = disassemble(path, digest, 0x80)
    (recovery / (runtime + ".asm")).write_text("\n".join(asm) + "\n", encoding="utf-8")
    return {"runtimeHash": runtime, "original": proof(path), "disassembly": asm}


def run(recovery):
    capture = one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"), "Unique Ardelia capture2 required")
    log_path = capture / "log.txt"
    lines = log_path.read_text(encoding="utf-8-sig").splitlines()
    probe_path = recovery / "Inline/inline_shader_report.json"
    report = read(probe_path)
    source = one(report["shaders"], "Recovery must contain exactly one shader")
    need(source["name"] == "Hidden/HGRP/Blit" and source["cab"] == CAB and source["path_id"] == PATH_ID
         and source["exact_object_consumption"], "Blit source object/PPtr contract changed")
    need(report["bundles"] == 1, "Recovery widened beyond one bundle")
    ps, vs = selected_shader(recovery, PS, PS_SHA), selected_shader(recovery, VS, VS_SHA)
    need(one((s.strip() for s in ps["disassembly"] if s.strip().startswith("sample_")), "Exactly one texture sample required") ==
         "sample_l_indexable(texture2d)(float,float,float,float) o0.xyzw, v1.xyxx, t0.xyzw, s0, cb0[2].x",
         "Copy sample/swizzle/LOD contract changed")
    links_path = recovery / "blit-program-links.json"
    links = read(links_path)
    exact = [x for x in links["links"] if all(any(y["sha256"].lower() == sha for y in x["dxbc"]) for sha in [PS_SHA, VS_SHA])]
    need({x["passIndex"] for x in exact} == {0, 1} and {x["parameterEntry"] for x in exact} == {0, 9},
         "Exact pair pass/reflection ambiguity changed")
    metadata = read(recovery / "Inline/Hidden_HGRP_Blit/serialized_shader.json")
    source_cb, cb_proof = constant_window(capture, lines, 57, 0, PS)
    scale = list(struct.unpack_from("<4f", source_cb))
    mip = struct.unpack_from("<f", source_cb, 32)[0]
    need(scale == [1., 1., 0., 0.] and mip == 0., "Captured scale/bias/mip changed")
    pre_output_path = one(capture.glob("000047-o3=*-vs=*-ps=00cf31fc5c40c10d.dsc"), "PreGB normal output descriptor missing")
    copy_output_path = one(capture.glob(f"000057-o0=*-vs={VS}-ps={PS}.dsc"), "Copy target descriptor missing")
    src, dst = resource(capture, lines, 57, 0, PS), resource(capture, lines, 94, 13, "75576a00d3d97fdf")
    mrt = nonempty_command(lines, 40, "OMSetRenderTargets", "3: view=")
    out = nonempty_command(lines, 57, "OMSetRenderTargets", "0: view=")
    need(any(src["resource"] in s and "3: view=" in s for s in mrt["lines"])
         and any(dst["resource"] in s for s in out["lines"]), "Source/destination pointer chain changed")
    need(src["descriptor"] == dst["descriptor"] and src["descriptor"]["format"] == "R10G10B10A2_UNORM"
         and src["descriptor"]["width"] == "2560" and src["descriptor"]["height"] == "1600"
         and src["descriptor"]["mips"] == src["descriptor"]["msaa"] == "1", "Copy format/dimensions changed")
    sampler57 = nonempty_command(lines, 57, "PSSetSamplers", "0: handle=")
    sampler94 = nonempty_command(lines, 94, "PSSetSamplers", "0: handle=")
    handle57 = one((re.search(r"0: handle=(0x[0-9A-Fa-f]+)", s).group(1) for s in sampler57["lines"] if "0: handle=" in s), "Sampler missing")
    handle94 = one((re.search(r"0: handle=(0x[0-9A-Fa-f]+)", s).group(1) for s in sampler94["lines"] if "0: handle=" in s), "Sampler missing")
    need(handle57 == handle94, "Independent source point-clamp handle corroboration changed")
    original_links = read(LINKS)
    ref = one((x for x in original_links["reflections"] if x["shader"] == "HGRP/CharacterNPR_Hair" and x["entry"] == 455), "Independent point sampler source reflection missing")
    point = one((b for s in ref["descriptorSets"] for b in s["bindings"] if b["name"] == "s_point_clamp_sampler"), "Independent point sampler binding missing")
    need((point["packedBinding"] >> 16 & 255) == 0 and point["packedInfo"] == 0x10054, "Independent PS sampler-register0 point-clamp layout changed")
    pass_contracts = []
    for pass_index, reflection in [(0, 0), (1, 9)]:
        r = one((x for x in links["reflections"] if x["entry"] == reflection), "Blit reflection missing")
        state = metadata["m_SubShaders"][0]["m_Passes"][pass_index]["m_State"]
        pass_contracts.append({"passIndex": pass_index, "reflection": r, "state": {
            **{k: state[k] for k in ["zTest", "zWrite", "culling", "alphaToMask", "stencilOp"]},
            "rtBlend0": state["rtBlend"][0]}})
    runtime_resource_root = UNPACK / "work/charinfo_post_recovery"
    pptr_dump = runtime_resource_root / "post-resource-5613980184714137857.txt"
    pptr_text = pptr_dump.read_text(encoding="utf-8-sig")
    need(re.search(r"PPtr<\$Shader> blitPS\s+int m_FileID = 208\s+SInt64 m_PathID = " + str(PATH_ID), pptr_text),
         "Original pipeline resource Blit pointer changed")
    external_report = runtime_resource_root / "runtime-resource-raw-probe/report.json"
    external = one((x for x in read(external_report)[0]["externals"] if x["file_id"] == 208), "Blit external missing")
    need(external["fileName"] == CAB, "Blit CAB pointer changed")
    ideal_roundtrip = []
    for bits in [10, 2]:
        top = (1 << bits) - 1
        mismatches = [n for n in range(top + 1) if round(f32(f32(n / top) * top)) != n]
        need(not mismatches, "Ideal UNorm f32 roundtrip failed")
        ideal_roundtrip.append({"bits": bits, "allRepresentableCodes": top + 1, "mismatches": 0})
    return {
        "schema": "endfield-ardelia-normal-fullscreen-copy-source-audit-v1", "passed": True, "GPUExecuted": False,
        "scope": "Exact original offline program/reflection/capture-input identity; not capture pixels, runtime viewport/clear values or hardware bitwise-copy proof.",
        "supersedes": "Earlier normal-producer report copy shader availability gap is closed here; its mapped-normal/metadata/private-depth mismatches still stand.",
        "source": {"extractor": proof(Path(__file__)), "probeReport": proof(probe_path),
            "sourceObject": {k: source[k] for k in ["name", "cab", "path_id", "byte_size", "sha256", "exact_object_consumption"]},
            "smallBundle": proof(recovery / "Bundle" / BUNDLE_NAME), "originalBundleBytes": 31943,
            "exactLinks": proof(links_path), "pixel": ps, "vertex": vs,
            "pipelineResourceDump": proof(pptr_dump), "pipelineExternalReport": proof(external_report), "pipelineExternal": external},
        "copyKernel": {"PS": "One float4 SampleLevel(t0, UV, cb0[2].x) writes unchanged RGBA directly to SV_Target0. No swizzle, color/normal conversion, alpha override, filtering math, exposure or blend multiplication in shader.",
            "VS": "SV_VertexID0/1/2 -> NDC(-1,-1),(3,-1),(-1,3), z=w=1; UV=(raw.x,1-raw.y)*BlitScaleBias.xy+zw. Standard top-left UV; no extra capture jitter.",
            "physicalCB": cb_proof, "BlitScaleBias": scale, "BlitMipLevel": mip,
            "nativeEntries": sorted({x["nativeEntry"] for x in exact}), "identicalBytecodePassIndices": [0, 1],
            "passIdentityBoundary": "Same pair is serialized in PointClamp pass0 and LinearClamp pass1 and eight dormant platform keyword combinations. Runtime hash alone does not select pass; sampler identity disambiguates source point-clamp here.",
            "passContracts": pass_contracts},
        "captureChain": {"log": proof(log_path), "preGBufferMRTs": mrt, "preGBufferNormalOutputDescriptor": proof(pre_output_path),
            "copyInput": src, "copyOutputBinding": out, "copyOutputDescriptor": proof(copy_output_path), "opaqueOutlineT13": dst,
            "pointerPath": [src["resource"], dst["resource"]],
            "hashWarning": "Creation hash72d2b22c is shared by several distinct RTs. The pointer path, not hash equality, identifies MRT3 -> copy57 output -> Outline94 t13.",
            "sampler57": sampler57, "independentSampler94": sampler94, "sameSamplerHandle": handle57,
            "independentPointSamplerReflection": {"shader": ref["shader"], "entry": 455, "sha256": ref["sha256"], "binding": point},
            "samplerConclusion": "Selected source contract is PointClamp (global point-clamp sampler PSs0 shares identical runtime handle with Blit57s0). A full live D3D11 sampler descriptor is not dumped; source identity/handle correlation is the evidence.",
            "viewport57": commands(lines, 57, "RSSetViewports"), "scissor57": commands(lines, 57, "RSSetScissorRects"),
            "viewportAndScissorValuesExported": False,
            "viewportBoundary": "Capture logs NumViewports1/NumRects1 and CPU pointers only. Numeric origin, extent and rect/raster-state values are not exported; screen/RT dimensions alone do not prove the viewport.",
            "clearCommands": [x for x in commands(lines, 40, "ClearRenderTargetView") if any(src["resource"] in s for s in x["lines"])],
            "clearRGBAExported": False, "capturedNormalPixelsExported": False},
        "precision": {"srcAndDst": src["descriptor"], "RG": "10-bit unsigned normalized oct components; source PreGB normal is quantized before copy.",
            "BA": "B10_UNorm and A2_UNorm; source Hair BA0/1, Skin0/.4→A1/3, Eye0/.7→A2/3, Cloth0/0.",
            "shaderPrecision": "SM5 float resource/output with no min16float or explicit conversion; Point sample performs no inter-texel blend. Same non-sRGB UNorm RTV has no gamma transfer.",
            "idealF32LoadStoreEnumeration": ideal_roundtrip,
            "enumerationBoundary": "CPU enumeration assumes correctly normalized f32 load and nearest UNorm store. It corroborates no inherent additional quantization, not a measured original-device roundtrip.",
            "texelCenter": "With viewport origin0 and extent2560x1600, interpolated UV at pixel(i,j) is((i+.5)/2560,(j+.5)/1600), so PointClamp LOD0 selects the same texel. This is conditional geometry algebra; actual source viewport values are unavailable.",
            "bitwiseWholeCopyProven": False},
        "producerImplication": {
            "whenNoSeparateCopyNeeded": "A live native-material-normal attachment can be read directly by opaque Outline if its verified source-selected PreGB content and R10G10B10A2 quantization, full current-camera grid/top-left orientation, mip0 integer addressing, coverage/foreground visibility and lifetime match. Source57 adds no normal/color processing that requires an extra copy.",
            "doNotCopyIntoExistingGeometricNormals": "Preserve existing Receiver.Normals; source Hair PreGB HN.RG diffuse mapping at scale1 and Skin/Cloth/BA variants remain a distinct producer contract.",
            "clearAndOcclusionBoundary": "Source background clear RGBA and whole-scene normal coverage remain unknown. Do not invent black/up/down normals; gate live actor valid owner/depth and handle foreground scene depth explicitly.",
            "futureGPUBoundary": "Validate native material-normal attachment and same-pixel consumer against per-material PreGB oracle, quantized roundtrip, target flip, current-camera invalidation, clip holes and occluders before claiming live integration parity."}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--recovery", type=Path, default=RECOVERY)
    parser.add_argument("--recover-small-bundle", action="store_true")
    parser.add_argument("--vfs", type=Path, default=Path("E:/Arknights Endfield bilibili/games/Endfield Game/Endfield_Data/StreamingAssets/VFS"))
    parser.add_argument("--output", type=Path, default=OUT / "ardelia-outline-copy-source-audit.json")
    args = parser.parse_args()
    if args.recover_small_bundle:
        recover_small(args.vfs, args.recovery)
    result = run(args.recovery)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({"passed": result["passed"], "output": str(args.output), "GPUExecuted": False,
        "exactBlitProgramFound": True, "pointClamp": True, "wholeCopyBitwiseProven": False}))


if __name__ == "__main__":
    main()
