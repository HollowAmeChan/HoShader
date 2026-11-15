"""Freeze the observed Bloom graph and run original DXBC on a controlled HDR.

No Unity/game/desktop execution. `freeze-spec` reads physical capture CB bytes.
`prepare` preserves the actual R11 output bytes at every stage boundary and
reuploads those unchanged bytes as an R11 SRV in the next original-DXBC replay.
Neither the camera input nor the two source-generated LUT candidates are
represented as captured game pixels or as an observed active LUT winner.
"""
from __future__ import annotations

import argparse
import base64
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path
import re
import shutil
import subprocess
import sys

import numpy as np

ROOT = Path(__file__).resolve().parents[1] / "Research" / "NativeBloomChain_20261115"
PACKAGE = ROOT.parents[3] / "ZMD_URP"
AUDIT = ROOT.parent / "LivePostBindingAudit_20261115/live-post-bindings.json"
AUDIT_SHA = "848961F5D4EB9D766C241AF2F8A0AEE00D4C7EC99384B0AF3889CE38D30803CD"
COMPUTE_ROOT = Path(r"D:\ZMD_unpack\tools\EndfieldNativeComputeReplay")
COMPUTE_RUNNER = COMPUTE_ROOT / "bin/Release/net10.0-windows/EndfieldNativeComputeReplay.exe"
COMPUTE_EXE_SHA = "BA71EC2A7A73793DB8BE94C58CC8853980818DC11B0BE04026421E5D3E03AF9E"
COMPUTE_DLL_SHA = "F9153B2FF697B049B38BF9BDB0EED41644566513113AA7A3AE9653D25EA7FF14"
PIXEL_ROOT = ROOT.parent / "NativePost352_20261115"
PIXEL_RUNNER = PIXEL_ROOT / "RunnerBinarySnapshot/EndfieldNativeShaderReplay.exe"
PIXEL_EXE_SHA = "3F790BCC6B6212549F27B4A99CFAB81513F486D8437AA3986224962411CDFB11"
PIXEL_DLL_SHA = "CE034775D876E9B8642BB572354444CCCFA7468634D7BE450D9F0E883131F12C"
PS_SHA = "AB47BE6896022308B646557F6AC329DD1D6AB9750E3DDDE0A4497091EC6B7F49"
VS_SHA = "A8C084C37EBA0ECC78F26D984A2B8C658F8D743002048C84431807D9DEE0CE4E"
KERNELS = {
    "39388F8E94375515FE28888AE11B9263B485141BD7ACBD90540265D42C70B9A7": "KPrefilterHighQuality",
    "13D9669C80934A2EA22EE30509CBEB06A3B04AF0EC947A10F6C0C343B02EBDAB": "KDownsample",
    "9FCA13C52E51E35DA8A52533228E82B78D151C2C0EE3A5C3F689EA8D2933C3E4": "KUpsampleHighQuality",
}
EXTENTS = [(1280,800),(640,400),(320,200),(160,100),(80,50),(40,25),(20,13),(10,6),(5,3),
           (10,6),(20,13),(40,25),(80,50),(160,100),(320,200),(640,400),(1280,800)]
DISPATCHES = [(161,101,1),(81,51,1),(41,26,1),(21,13,1),(11,7,1),(6,4,1),(3,2,1),(2,1,1),(1,1,1),
              (2,1,1),(3,2,1),(6,4,1),(11,7,1),(21,13,1),(41,26,1),(81,51,1),(161,101,1)]
LABELS = [f"D{i}" for i in range(9)] + [f"U{i}" for i in range(7,-1,-1)]
BOUNDARY = ("Captured fixed 17-stage dimensions/CB/edge contract executed on a current Unity-camera "
            "RGBA16F payload, not original game pixels. Every boundary uses actual R11 storage. "
            "Original sampler creation state and active LUT winner remain unknown; explicit controlled LinearClamp. "
            "Original352 output is observed in an FP32 comparison target, not the captured UNORM target.")


def sha(path: Path | str) -> str:
    with Path(path).open("rb") as handle:
        h = hashlib.file_digest(handle, "sha256")
    return h.hexdigest().upper()


def ident(path: Path | str) -> dict:
    path = Path(path).resolve()
    return dict(path=str(path), sha256=sha(path))


def checked(identity: dict) -> Path:
    path = Path(identity["path"])
    assert sha(path) == identity["sha256"], f"Frozen identity changed: {path}"
    if "bytes" in identity:
        assert path.stat().st_size == identity["bytes"], f"Frozen extent changed: {path}"
    return path


def write(path: Path, data: bytes) -> Path:
    with path.open("xb") as handle:
        handle.write(data)
    return path


def write_json(path: Path, document: dict) -> Path:
    return write(path, (json.dumps(document, indent=2, allow_nan=False) + "\n").encode("utf-8"))


def below_root(path: Path) -> Path:
    path = path.resolve()
    assert path.is_relative_to(ROOT) and path != ROOT, "Output must be below this new Research directory"
    return path


def file_array_id(paths: list[Path]) -> list[dict]:
    return [ident(p) for p in paths]


def freeze_spec() -> None:
    target = ROOT / "captured-2560x1600-spec.json"
    cbroot = ROOT / "captured-constants"
    assert not target.exists() and not cbroot.exists(), "Preserve frozen specs; do not overwrite"
    assert sha(AUDIT) == AUDIT_SHA
    audit = json.loads(AUDIT.read_text(encoding="utf-8"))
    frame = audit["frames"][0]
    assert frame["name"] == "FrameAnalysis-2026-11-15-014558"
    assert frame["physicalTexturePayloadCount"] == 0 and frame["shaderProgramPayloadCount"] == 0
    assert len(frame["bloomDispatches"]) == 17
    cbroot.mkdir()
    physical_cache: dict[str, bytes] = {}

    def constant(binding: dict, byte_count: int, name: str, slot: int, stage: str) -> dict:
        p = Path(binding["physicalSource"])
        if str(p) not in physical_cache:
            assert sha(p) == binding["physicalSourceSha256"]
            physical_cache[str(p)] = p.read_bytes()
        raw = physical_cache[str(p)][binding["byteOffset"]:binding["byteOffset"] + binding["byteCount"]]
        assert hashlib.sha256(raw).hexdigest().upper() == binding["windowSha256"]
        frozen = audit["constantBufferWindows"][binding["windowSha256"]]
        assert raw == base64.b64decode(frozen["bytesBase64"])
        assert len(raw) == binding["byteCount"] == frozen["byteCount"] and byte_count <= len(raw)
        window = write(cbroot / (name + ".window.raw"), raw)
        prefix = write(cbroot / (name + ".raw"), raw[:byte_count])
        return dict(**ident(prefix), bytes=byte_count, slot=slot, stage=stage,
                    window=ident(window), windowBytes=len(raw), physicalSource=dict(path=str(p), sha256=binding["physicalSourceSha256"]),
                    physicalByteOffset=binding["byteOffset"], capturedWindowSha256=binding["windowSha256"])

    programs = {p["sha256"]:p for p in audit["programs"]["bloomCompute"]}
    hdr_resource = frame["uber352"]["inputs"]["0"]["resource"]
    producers: dict[str,int] = {}
    stages = []
    for index, captured in enumerate(frame["bloomDispatches"]):
        assert captured["event"] == 120 + index
        output = captured["output"]["descriptor"]
        width, height = output["width"], output["height"]
        assert (width,height) == EXTENTS[index] and output["format"] == "R11G11B10_FLOAT"
        dispatch = tuple(int(v) for v in re.findall(r"ThreadGroupCount[XYZ]:(\d+)", captured["dispatch"]))
        assert dispatch == DISPATCHES[index]
        original = programs[captured["originalShaderSha256"]]
        checked(original)
        input_indices = []
        for slot in ("0","1"):
            entry = captured["inputs"].get(slot)
            input_indices.append(-2 if entry is None else -1 if entry["resource"] == hdr_resource else producers[entry["resource"]])
        assert input_indices == ([-1,-2] if index == 0 else [index-1,-2] if index < 9 else [index-1,16-index])
        cbs = captured["constantBuffers"]
        b0 = constant(cbs["cs0"], 448 if index == 0 else 16 if index < 9 else 48, f"stage{index:02d}-b0", 0,"CS")
        b1 = constant(cbs["cs1"],32,f"stage{index:02d}-b1",1,"CS") if index == 0 else None
        stages.append(dict(index=index,event=captured["event"],label=LABELS[index],kernel=KERNELS[original["sha256"]],
                           width=width,height=height,dispatchX=dispatch[0],dispatchY=dispatch[1],dispatchZ=dispatch[2],
                           input0=input_indices[0],input1=input_indices[1],program=ident(original["path"]),constant0=b0,constant1=b1,
                           runtimeFnv0=captured["runtimeShaderHash"],capturedOutputResource=captured["output"]["resource"]))
        assert captured["output"]["resource"] not in producers
        producers[captured["output"]["resource"]] = index
    consumer = frame["uber352"]
    assert producers[consumer["inputs"]["1"]["resource"]] == 16
    assert audit["programs"]["uber352PS"]["sha256"] == PS_SHA and audit["programs"]["uberVertex"]["sha256"] == VS_SHA
    candidates=[]
    for candidate in audit["sourceProfileEvidenceSeparate"]["lutCandidates"]:
        lut=candidate["sourceGeneratedLut"]
        checked(lut)
        candidates.append(dict(name=candidate["name"], activeWinnerObserved=False,
                               lut=dict(**ident(lut["path"]),bytes=262144,width=1024,height=32,rowPitch=8192,format="R16G16B16A16_Float")))
    document=dict(schema="endfield-native-bloom-chain-spec-v1",createdUtc=datetime.now(timezone.utc).isoformat(),
                  boundary=BOUNDARY,captureAudit=ident(AUDIT),frameName=frame["name"],captureLog=frame["log"],
                  sourceWidth=2560,sourceHeight=1600,sourceFormat="R16G16B16A16_Float",sourceInput=-1,unusedInput=-2,
                  outputFormat="R11G11B10_Float",rowOrder="x-fast-y0-first-no-transform",originalGameFrame=False,
                  originalLiveSamplerStateKnown=False,environmentWinnerObserved=False,
                  controlledSampler=dict(slot=0,state="LinearClamp"),stages=stages,
                  consumer=dict(event=consumer["event"],input0=-1,input1=16,pixelProgram=ident(audit["programs"]["uber352PS"]["path"]),
                                vertexProgram=ident(audit["programs"]["uberVertex"]["path"]),
                                constant0=constant(consumer["constantBuffers"]["ps0"],448,"consumer-ps-b0",0,"PS"),
                                constant1=constant(consumer["constantBuffers"]["ps1"],464,"consumer-ps-b1",1,"PS"),
                                vertexConstant0=constant(consumer["constantBuffers"]["vs0"],32,"consumer-vs-b0",0,"VS"),
                                lutCandidates=candidates,capturedTargetFormat="R8G8B8A8_UNORM",comparisonTargetFormat="R32G32B32A32_Float"))
    write_json(target,document)
    print(json.dumps(dict(spec=ident(target),stages=len(stages),constants=len(list(cbroot.glob("*.raw")))),indent=2))


def pin_tools() -> dict:
    assert sha(COMPUTE_RUNNER)==COMPUTE_EXE_SHA and sha(COMPUTE_RUNNER.with_suffix(".dll"))==COMPUTE_DLL_SHA
    assert sha(PIXEL_RUNNER)==PIXEL_EXE_SHA and sha(PIXEL_RUNNER.with_suffix(".dll"))==PIXEL_DLL_SHA
    return dict(computeRunner=ident(COMPUTE_RUNNER),computeRunnerAssembly=ident(COMPUTE_RUNNER.with_suffix(".dll")),
                computeBuildIdentity=ident(COMPUTE_ROOT/"evidence/tool-build-identity-shex-v1.json"),
                computeCalibration=ident(COMPUTE_ROOT/"evidence/calibration-v3-shex/calibration-report.json"),
                pixelRunner=ident(PIXEL_RUNNER),pixelRunnerAssembly=ident(PIXEL_RUNNER.with_suffix(".dll")),
                pixelRunnerProvenance=ident(PIXEL_ROOT/"runner-provenance.json"))


def run_process(runner: Path, arguments: list[str], folder: Path, name: str) -> None:
    pin_tools()
    result=subprocess.run([str(runner),*arguments],capture_output=True,text=True,encoding="utf-8",errors="replace")
    write(folder/(name+".stdout.txt"),result.stdout.encode("utf-8"))
    write(folder/(name+".stderr.txt"),result.stderr.encode("utf-8"))
    write_json(folder/(name+".process.json"),dict(exitCode=result.returncode,runner=ident(runner),runnerAssembly=ident(runner.with_suffix(".dll"))))
    assert result.returncode==0, f"Preserved failed {name} evidence under {folder}"


def texture(identity: dict,width: int,height: int,fmt: str) -> dict:
    p=checked(identity)
    pixel_bytes={"R16G16B16A16_Float":8,"R11G11B10_Float":4}[fmt]
    assert p.stat().st_size==width*height*pixel_bytes
    return dict(**ident(p),width=width,height=height,format=fmt,rowPitch=width*pixel_bytes,bytes=p.stat().st_size)


def prepare(args: argparse.Namespace) -> None:
    output=below_root(args.output)
    assert not output.exists(), "Preserve every prior chain attempt: choose a fresh output"
    spec_path=args.spec.resolve()
    spec=json.loads(spec_path.read_text(encoding="utf-8"))
    assert spec["schema"]=="endfield-native-bloom-chain-spec-v1" and len(spec["stages"])==17
    assert (spec["sourceWidth"],spec["sourceHeight"])==(2560,1600)
    assert spec["rowOrder"]=="x-fast-y0-first-no-transform"
    checked(spec["captureAudit"])
    source_path=args.source.resolve()
    assert sha(source_path)==args.source_sha256.upper(), "Source byte identity must be explicitly supplied"
    assert source_path.stat().st_size==2560*1600*8
    original_half=np.fromfile(source_path,dtype="<f2").reshape(1600,2560,4)
    assert np.isfinite(original_half).all(), "Controlled HDR must contain only finite half values"
    source_report=args.source_report.resolve()
    source_report_json=json.loads(source_report.read_text(encoding="utf-8"))
    assert source_report_json.get("passed") is True, "Root's half transport/source preparation must pass first"
    tools=pin_tools()
    output.mkdir(parents=True)
    input_folder=output/"inputs"; input_folder.mkdir()
    source=texture(ident(write(input_folder/"current-camera-2560x1600.rgba16f",source_path.read_bytes())),2560,1600,"R16G16B16A16_Float")
    manifest=dict(schema="endfield-native-bloom-chain-fixtures-v1",createdUtc=datetime.now(timezone.utc).isoformat(),boundary=BOUNDARY,
                  originalGameFrame=False,originalLiveSamplerStateKnown=False,environmentWinnerObserved=False,
                  stageTransfer="ByteExactReadbackUploadSameR11Format",rowOrder="x-fast-y0-first-no-transform",
                  absoluteTolerance=2e-5,relativeTolerance=2e-5,packedR11MustMatch=True,spec=ident(spec_path),
                  source=source,sourceOrigin=dict(originalRaw=ident(source_path),report=ident(source_report)),
                  preparationScript=ident(Path(__file__)),**tools,
                  productionCompute=ident(PACKAGE/"Runtime/Shaders/EndfieldNativeBloom.compute"),
                  productionGraph=ident(PACKAGE/"Runtime/EndfieldNativeBloomGraph.cs"),
                  productionPost=ident(PACKAGE/"Runtime/Shaders/EndfieldNativePost.shader"),
                  productionPostCore=ident(PACKAGE/"Runtime/Shaders/EndfieldNativePostCore.hlsl"),stages=[],consumers=[])
    expected_outputs=[]
    for stage in spec["stages"]:
        index=stage["index"]
        assert index==len(expected_outputs)
        checked(stage["program"])
        constants=[stage["constant0"]]+([stage["constant1"]] if stage["constant1"] else [])
        for constant in constants: checked(constant); checked(constant["window"]); checked(constant["physicalSource"])
        folder=output/f"stage{index:02d}-{stage['label']}"; folder.mkdir()
        textures=[]
        for slot,edge in enumerate([stage["input0"],stage["input1"]]):
            if edge==-2: continue
            payload=source if edge==-1 else expected_outputs[edge]
            assert slot==0 or payload["format"]=="R11G11B10_Float"
            textures.append(dict(slot=slot,**{k:v for k,v in payload.items() if k!="bytes"}))
        original=dict(schema="endfield-native-compute-input-v1",label=f"captured-chain-{index:02d}-{stage['label']}",output=str(folder/"original"),
                      provenance=BOUNDARY,shader=stage["program"],constants=[{k:c[k] for k in ("slot","path","sha256")} for c in constants],
                      textures=textures,samplers=[spec["controlledSampler"]],
                      outputs=[dict(slot=0,width=stage["width"],height=stage["height"],format="R11G11B10_Float",initialization="NaN")],
                      dispatch=dict(x=stage["dispatchX"],y=stage["dispatchY"],z=stage["dispatchZ"]))
        original_path=write_json(folder/"original-input.json",original)
        run_process(COMPUTE_RUNNER,["--validate",str(original_path)],folder,"validate")
        run_process(COMPUTE_RUNNER,[str(original_path)],folder,"execute")
        report_path=folder/"original/compute-replay-report.json"
        report=json.loads(report_path.read_text(encoding="utf-8"))
        assert report["passed"] and report["executionSucceeded"] and report["originalComputeShaderUnchanged"] and not report["shaderBytesModified"]
        assert report["dispatchCount"]==1 and report["inputSha256"]==sha(original_path) and report["shader"]["sha256"]==stage["program"]["sha256"]
        assert report["dispatch"]==original["dispatch"]
        for c in constants:
            actual=next(capture for capture in report["actualConstantBuffers"] if capture["slot"]==c["slot"])
            assert actual["sha256"]==c["sha256"] and actual["bytes"]==c["bytes"]
        for t in textures:
            actual=next(capture for capture in report["actualSrvTextures"] if capture["slot"]==t["slot"])
            assert actual["sha256"]==t["sha256"] and actual["resource"]["format"]==t["format"]
        assert report["actualSamplers"][0]["state"]=="LinearClamp"
        raw=folder/"original/u0.raw"; decoded=folder/"original/u0.decoded-f32.raw"
        target=report["outputs"][0]
        assert target["rawSha256"]==sha(raw) and target["decodedSha256"]==sha(decoded)
        assert target["format"]=="R11G11B10_Float" and target["nonfiniteComponents"]==0
        payload=texture(ident(raw),stage["width"],stage["height"],"R11G11B10_Float")
        expected_outputs.append(payload)
        manifest["stages"].append(dict(index=index,label=stage["label"],originalInput=ident(original_path),originalReport=ident(report_path),
                                        expectedRaw=ident(raw),expectedDecoded=ident(decoded),output=payload))
        print(f"Original stage {index:02d} {stage['label']} PASS {payload['sha256']}",flush=True)
    consumer=spec["consumer"]
    for candidate in consumer["lutCandidates"]:
        name=candidate["name"]
        folder=output/("consumer-"+name); folder.mkdir()
        lut=texture(candidate["lut"],1024,32,"R16G16B16A16_Float")
        lut_path=write(input_folder/(name+".rgba16f"),checked(lut).read_bytes()); lut["path"]=str(lut_path)
        constants=[consumer["constant0"],consumer["constant1"],consumer["vertexConstant0"]]
        for c in constants: checked(c)
        for p in (consumer["pixelProgram"],consumer["vertexProgram"]): checked(p)
        native=dict(label="captured-chain-352-"+name,output=str(folder/"original"),pixelShader=consumer["pixelProgram"]["path"],pixelSha256=PS_SHA,
                    vertexShader=consumer["vertexProgram"]["path"],vertexSha256=VS_SHA,width=2560,height=1600,targetFormat="R32G32B32A32_Float",renderTargets=1,
                    constants=[dict(slot=c["slot"],stage=c["stage"],rawPath=c["path"]) for c in constants],
                    textures=[dict(slot=slot,path=t["path"],width=t["width"],height=t["height"],depth=1,format=t["format"],rowPitch=t["rowPitch"])
                              for slot,t in enumerate([source,expected_outputs[16],lut])],samplers=[spec["controlledSampler"]],buffers=[],boundary=BOUNDARY)
        original_path=write_json(folder/"original-input.json",native)
        run_process(PIXEL_RUNNER,[str(original_path)],folder,"execute")
        report_path=folder/"original/replay-report.json"; report=json.loads(report_path.read_text(encoding="utf-8"))
        assert report["passed"] and report["originalPixelShaderUnchanged"] and report["varyingSignatureValidated"]
        assert report["pixelShader"]["original"] and report["pixelShader"]["sha256"]==PS_SHA
        assert report["vertexShader"]["original"] and report["vertexShader"]["sha256"]==VS_SHA
        assert report["inputSha256"]==sha(original_path) and report["drawCount"]==1 and report["explicitSamplerLayout"]
        assert report["samplers"]==[dict(Slot=0,State="LinearClamp")]
        for c in constants:
            actual=next(capture for capture in report["constants"] if capture["Slot"]==c["slot"] and capture["Stage"]==c["stage"])
            assert actual["sha256"]==c["sha256"] and actual["bytes"]==c["bytes"]
        for slot,t in enumerate([source,expected_outputs[16],lut]):
            actual=next(capture for capture in report["resources"] if capture["Slot"]==slot)
            assert actual["sha256"]==t["sha256"] and actual["format"]==t["format"] and actual["RowPitch"]==t["rowPitch"]
        target=report["renderTargets"][0]; raw=Path(target["path"])
        assert target["format"]=="R32G32B32A32_Float" and target["nonfiniteComponents"]==0 and target["sha256"]==sha(raw)
        assert raw.stat().st_size==2560*1600*16
        manifest["consumers"].append(dict(candidate=name,lut=lut,originalInput=ident(original_path),originalReport=ident(report_path),expectedRaw=ident(raw)))
        print(f"Original352 {name} PASS {sha(raw)}",flush=True)
    assert pin_tools()==tools
    for key in ("productionCompute","productionGraph","productionPost","productionPostCore","preparationScript"): checked(manifest[key])
    manifest_path=write_json(output/"native-bloom-chain-fixtures.json",manifest)
    print(json.dumps(dict(manifest=ident(manifest_path),originalDispatches=17,originalDraws=2,boundary=BOUNDARY),indent=2))


def main() -> None:
    parser=argparse.ArgumentParser(description=__doc__)
    commands=parser.add_subparsers(dest="command",required=True)
    commands.add_parser("freeze-spec")
    replay=commands.add_parser("prepare")
    replay.add_argument("--spec",type=Path,default=ROOT/"captured-2560x1600-spec.json")
    replay.add_argument("--source",type=Path,required=True)
    replay.add_argument("--source-sha256",required=True)
    replay.add_argument("--source-report",type=Path,required=True)
    replay.add_argument("--output",type=Path,required=True)
    args=parser.parse_args()
    freeze_spec() if args.command=="freeze-spec" else prepare(args)


if __name__=="__main__":
    try: main()
    except Exception as error:
        print(f"FAIL: {error}",file=sys.stderr)
        raise
