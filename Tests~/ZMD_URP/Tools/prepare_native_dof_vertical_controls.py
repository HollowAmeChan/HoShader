"""Prepare event111 from frozen first-four original outputs, without Unity/game use.

The old compute, fixture, expected files and oracle binaries are read-only inputs.
This command never claims that new Unity or full-chain validation has occurred.
"""
import argparse
import copy
import hashlib
import json
import pathlib
import re
import struct
import subprocess
import sys
import uuid

TESTS = pathlib.Path(__file__).resolve().parents[1]
PACKAGE = TESTS.parent.parent / "ZMD_URP"
SOURCE = TESTS / "Research" / "Live061736CameraLight_20261115"
R16 = TESTS / "Research" / "DoFOracleR16"
UPSTREAM = TESTS / "Research" / "NativeDoFControlsFirst4_v4Spatial_20261115" / "dof-controls-manifest.json"
COMPUTE = PACKAGE / "Runtime" / "Shaders" / "EndfieldNativeDepthOfFieldVertical.compute"
KERNEL = "CircleDoFOneComponentVerticalFilter"
PROGRAM = "4A1E186FB98DB7DA258CE98511DCADAEB8053F962057F17DD1FC78BE4A5B94EF"
OWNERS = ["_DepthOfFieldDownCoCTexture", "_DepthOfFieldDownNearColorTexture"]
BPP = {"R16_Float": 2, "R11G11B10_Float": 4, "R16G16B16A16_Float": 8}
FORMAT = {"R16_FLOAT": "R16_Float", "R16G16B16A16_FLOAT": "R16G16B16A16_Float"}
BOUNDARY = ("Event111 only, on controlled first-four oracle outputs with unchanged raw payloads. "
            "Explicit sampler controls, no known original sampler creation descriptors or game pixels. "
            "No seeded UAV, event114, scene scheduling, full11-kernel or game-frame acceptance.")


def sha(raw):
    return hashlib.sha256(raw).hexdigest().upper()


def proof(path):
    path = pathlib.Path(path).resolve()
    raw = path.read_bytes()
    return {"path": str(path), "sha256": sha(raw), "bytes": len(raw)}


def read_id(item):
    raw = pathlib.Path(item["path"]).read_bytes()
    assert sha(raw) == item["sha256"] and len(raw) == item["bytes"], item["path"]
    return raw


def save(path, raw):
    assert not path.exists(), path
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(raw)
    return proof(path)


def save_json(path, value):
    return save(path, json.dumps(value, indent=2, ensure_ascii=False).encode("utf-8"))


def exact_source():
    paths = list((SOURCE / "dof-selected-ExactSymbolCS").glob(KERNEL + "_11*.hlsl"))
    assert len(paths) == 1
    return paths[0]


def adapted_source(original):
    changed = original.replace("void main(SPIRV_Cross_Input stage_input)", f"void {KERNEL}(SPIRV_Cross_Input stage_input)")
    assert changed != original
    transport = []
    for match in re.finditer(r"SamplerState (EndfieldSamplerState\d+_Register(\d+)) : register\(s\d+\);", original):
        symbol, slot = match.group(1), int(match.group(2))
        owner = OWNERS[slot]
        alias = f"SamplerState sampler{owner} : register(s{slot});\n#define {symbol} sampler{owner}"
        changed = changed.replace(match.group(0), alias)
        transport.append({"slot": slot, "originalSymbol": symbol, "unitySymbol": "sampler" + owner, "ownerTexture": owner})
    assert [t["slot"] for t in transport] == [0, 1]
    reverse = changed.replace(f"void {KERNEL}(SPIRV_Cross_Input stage_input)", "void main(SPIRV_Cross_Input stage_input)")
    for item in transport:
        alias = f"SamplerState {item['unitySymbol']} : register(s{item['slot']});\n#define {item['originalSymbol']} {item['unitySymbol']}"
        reverse = reverse.replace(alias, f"SamplerState {item['originalSymbol']} : register(s{item['slot']});")
    assert reverse == original
    return changed, transport


def production(generate):
    path = exact_source()
    body, transport = adapted_source(path.read_text(encoding="utf-8"))
    header = """// Original user061736 event111 near one-component vertical filter only.
// Independent checkpoint; the validated events107-110 compute remains frozen.
// Arithmetic, CB/registers, thread IDs and boundaries retain the ExactSymbolCS body.
// Only reversible entry and texture-owned sampler aliases adapt it to Unity.
// Explicit sampler policies and exact original intermediate formats are caller contracts.
// No history invention, scene integration or full-chain/game-frame acceptance.
#pragma target 5.0
#pragma only_renderers d3d11
#pragma kernel CircleDoFOneComponentVerticalFilter

"""
    if generate:
        save(COMPUTE, (header + body).encode("utf-8"))
        save(COMPUTE.with_suffix(".compute.meta"), ("fileFormatVersion: 2\nguid: " + uuid.uuid4().hex + "\nComputeShaderImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n").encode("utf-8"))
    assert COMPUTE.read_text(encoding="utf-8") == header + body
    return {"event": 111, "kernel": KERNEL, "exactSource": proof(path), "originalDxbcSha256": PROGRAM,
            "samplerTransport": transport, "arithmeticRoundtripUnchanged": True, "production": proof(COMPUTE)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=pathlib.Path, required=True)
    parser.add_argument("--generate-compute", action="store_true")
    args = parser.parse_args()
    out = args.output.resolve()
    assert not out.exists(), "Fresh research output required"
    out.mkdir(parents=True)
    script = save(out / "preparation-script.py", pathlib.Path(__file__).read_bytes())
    protected = [proof(UPSTREAM), proof(PACKAGE / "Runtime" / "Shaders" / "EndfieldNativeDepthOfField.compute"),
                 proof(TESTS / "Editor" / "EndfieldNativeDepthOfFieldChecks.cs"),
                 proof(R16 / "Binary-v3" / "EndfieldNativeComputeReplay.exe"), proof(R16 / "Binary-v3" / "EndfieldNativeComputeReplay.dll")]
    assert protected[0]["sha256"] == "DBBBEDF9C8942AA4CD4011B2AD607FAA2B3F56264F31D8E600A69DE2093B6136"
    assert protected[1]["sha256"] == "C43200DA7EB8D5EFB5FD2E65987224AB7066850002D843158A53B24D6D2849C8"
    assert protected[4]["sha256"] == "216FDE982E24F3191EC1DD045BE377EA01BA45FF973C077020479ABE529FA85B"
    upstream = json.loads(UPSTREAM.read_text(encoding="utf-8-sig"))
    assert len(upstream["chains"]) == 6 and len(upstream["cases"]) == 24
    for fixture in upstream["cases"]:
        for item in [fixture["shader"], fixture["originalInput"], fixture["originalReport"], *fixture["constants"], *fixture["textures"]]:
            read_id(item)
        for uav in fixture["outputs"]:
            read_id(uav["expectedRaw"]); read_id(uav["expectedDecoded"])
    bindings = json.loads((SOURCE / "dof-live-bindings.json").read_text(encoding="utf-8-sig"))
    event = next(d for d in bindings["dispatches"] if d["event"] == 111)
    assert event["kernel"] == KERNEL and event["originalCodeSha256"] == PROGRAM
    generation = production(args.generate_compute)
    save_json(out / "production-transport-proof.json", generation)
    program = proof(SOURCE / "dof-compute-raw" / "CircleDepthOfFieldCS_6150276962954174991" / (PROGRAM + ".dxbc"))
    assert program["sha256"] == PROGRAM
    cases, chains = [], []
    for chain in upstream["chains"]:
        coverage = chain["name"]
        lookup = {c["event"]: c for c in upstream["cases"] if c["coverage"] == coverage}
        stage = out / coverage / "111"
        stage.mkdir(parents=True)
        # The same _DepthOfFieldData bytes occupy b1 at108 and b0 at111.
        old_cb = next(c for c in lookup[108]["constants"] if c["slot"] == 1)
        raw_cb = read_id(old_cb)
        assert len(raw_cb) == event["constantBuffers"][0]["bytecodeDeclaredBytes"] == 80
        cb = {**save(stage / "b0.raw", raw_cb), "slot": 0, "name": "CB0UBO",
              "capturedSource": copy.deepcopy(old_cb["capturedSource"]), "modifications": copy.deepcopy(old_cb["modifications"])}
        textures = []
        for srv in event["srvs"]:
            producer = srv["producerInSelectedRange"]
            producer_case = lookup[producer["event"]]
            output = next(o for o in producer_case["outputs"] if o["slot"] == producer["slot"])
            read_id(output["expectedRaw"])
            textures.append({**output["expectedRaw"], "name": srv["name"], "slot": srv["slot"], "width": output["width"], "height": output["height"],
                             "format": output["format"], "rowPitch": output["width"] * BPP[output["format"]],
                             "samplerState": "LinearClamp" if srv["slot"] == 2 else coverage.rsplit("-s0", 1)[1],
                             "capturedResourceFormat": srv["descriptor"]["fields"]["format"], "controlledFormatStandin": False,
                             "producerEvent": producer["event"], "producerSlot": producer["slot"], "producerCase": producer_case["name"]})
        width, height = chain["downSize"]
        outputs = [{"slot": u["slot"], "width": width, "height": height, "format": FORMAT[u["descriptor"]["fields"]["format"]], "initialization": "NaN"} for u in event["uavs"]]
        samplers = [{"slot": 0, "state": coverage.rsplit("-s0", 1)[1]}, {"slot": 1, "state": "LinearClamp"}]
        name = coverage + "-111"
        oracle_input = {"schema": "endfield-native-compute-input-v1", "label": name, "provenance": BOUNDARY + " " + coverage,
                        "output": str(stage / "oracle"), "shader": {k: program[k] for k in ("path", "sha256")},
                        "constants": [{k: cb[k] for k in ("slot", "path", "sha256")}],
                        "textures": [{k: t[k] for k in ("slot", "path", "sha256", "format", "width", "height", "rowPitch")} for t in textures],
                        "samplers": samplers, "outputs": outputs, "dispatch": {"x": width // 8, "y": height // 8, "z": 1}}
        input_file = save_json(stage / "input.json", oracle_input)
        completed = subprocess.run([upstream["runner"]["path"], input_file["path"]], capture_output=True, encoding="utf-8")
        save(stage / "oracle-stdout.json", completed.stdout.encode("utf-8"))
        if completed.stderr:
            save(stage / "oracle-stderr.txt", completed.stderr.encode("utf-8"))
        report_path = stage / "oracle" / "compute-replay-report.json"
        oracle = json.loads(report_path.read_text(encoding="utf-8-sig"))
        assert completed.returncode == 0 and oracle["passed"] and oracle["allOutputsFinite"], (name, oracle.get("error"))
        assert oracle["originalComputeShaderUnchanged"] and oracle["dispatchCount"] == 1 and oracle["shader"]["sha256"] == PROGRAM
        expected = []
        for descriptor, uav in zip(outputs, event["uavs"]):
            result = next(r for r in oracle["outputs"] if r["slot"] == uav["slot"])
            raw_file, decoded_file = proof(result["rawPath"]), proof(result["decodedPath"])
            assert raw_file["sha256"] == result["rawSha256"] and decoded_file["sha256"] == result["decodedSha256"]
            if uav["slot"] == 2 and coverage.startswith("localized-near-island"):
                values = {v[0] for v in struct.iter_unpack("<e", pathlib.Path(raw_file["path"]).read_bytes())}
                assert len(values) >= 3 and min(values) == 0 and max(values) > 0, "Spatial alpha coverage is trivial"
            expected.append({**descriptor, "name": uav["name"], "expectedRaw": raw_file, "expectedDecoded": decoded_file})
        cases.append({"name": name, "kernel": KERNEL, "event": 111, "coverage": coverage, "boundary": BOUNDARY,
                      "shader": program, "originalInput": input_file, "originalReport": proof(report_path), "constants": [cb], "textures": textures,
                      "samplers": [{**s, "ownerTexture": OWNERS[s["slot"]]} for s in samplers], "outputs": expected,
                      "dispatch": oracle_input["dispatch"], "threadGroup": [8, 8, 1]})
        chains.append({"name": coverage, "upstreamStages": chain["stages"], "stages": [name], "originalGamePixels": False,
                       "originalOutputPixelsTransferredExactlyBetweenStages": True, "fullSize": chain["fullSize"], "downSize": chain["downSize"], "tileSize": chain["tileSize"]})
    for item in protected:
        assert proof(item["path"]) == item
    manifest = {"schema": "endfield-native-dof-vertical-controls-v1", "boundary": BOUNDARY, "rowOrder": "x-fast-y0-first-no-transform",
                "originalGameFrame": False, "originalLiveSamplerStateKnown": False, "r16MustMatch": True, "packedR11MustMatch": True,
                "absoluteTolerance": 2e-5, "relativeTolerance": 2e-5,
                **{k: upstream[k] for k in ("runner", "runnerAssembly", "buildIdentity", "r16CalibrationRdef", "r16CalibrationShex", "captureBindingAudit")},
                "productionCompute": proof(COMPUTE), "preparationScript": script, "productionGeneration": [generation],
                "upstreamManifest": proof(UPSTREAM), "upstreamUnityReport": proof(TESTS / "UnityProject" / "TestResults" / "NativeDoFFirst4-20261115-0730" / "native-dof-checks.json"),
                "upstreamAudit": proof(UPSTREAM.parent / "unity-0730-independent-audit-v1.json"), "retainedFirst4Compute": protected[1],
                "protectedInputsUnchanged": protected, "chains": chains, "cases": cases,
                "deferred": [{"event": 114, "reason": "Requires separately calibrated seeded typed-float4 UAV history. No Zero/NaN invented-history bypass."}]}
    final = save_json(out / "dof-vertical-controls-manifest.json", manifest)
    print(json.dumps({"passed": True, "manifest": final, "originalDispatches": len(cases), "cases": len(cases), "newUnityValidationPerformed": False, "boundary": BOUNDARY}, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
