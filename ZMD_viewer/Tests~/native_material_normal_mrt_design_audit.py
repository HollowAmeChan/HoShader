"""Offline API/source review for an independent material-normal receiver product.

This emits a design and validation plan, not a GPU acceptance report.
"""
from __future__ import annotations

import hashlib
import json
from pathlib import Path


REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "Tests~/ZMD_viewer/UnityProject"
URP = PROJECT / "Library/PackageCache/com.unity.render-pipelines.universal@40f8b5b9939e"
CORE = PROJECT / "Library/PackageCache/com.unity.render-pipelines.core@648b47f96bf1"
ORIGINAL = Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1")
OUTPUT = PROJECT / "TestResults/ArdeliaFurSource/native-material-normal-mrt-design-audit.json"


def evidence(path: Path, needles: list[str]) -> dict:
    raw = path.read_bytes()
    lines = raw.decode("utf-8-sig").splitlines()
    hits = []
    for needle in needles:
        matches = [{"line": index, "text": text.strip()} for index, text in enumerate(lines, 1) if needle in text]
        assert matches, (path, needle)
        hits.append({"search": needle, "matches": matches})
    return {"path": str(path), "sha256": hashlib.sha256(raw).hexdigest(), "bytes": len(raw), "evidence": hits}


def run() -> dict:
    proofs = [
        evidence(PROJECT / "Packages/manifest.json", ['"com.unity.render-pipelines.universal": "17.3.0"']),
        evidence(URP / "Runtime/UniversalRenderer.cs", ["bool needsDepth =", "bool eventBeforeRenderingOpaques =", "requiresDepthPrepass |= needsNormals"]),
        evidence(URP / "Runtime/ScriptableRenderer.cs", ["pass.renderPassEvent >= eventStart && pass.renderPassEvent < eventEnd", "endInjectionPoint + range"]),
        evidence(URP / "Runtime/Passes/ScriptableRenderPass.cs", ["AfterRenderingPrePasses = 200", "BeforeRenderingGbuffer = 210"]),
        evidence(URP / "Runtime/UniversalRendererRenderGraph.cs", ["bool hasFullPrepass =", "bool renderToAttachment =", "TextureHandle depthTarget = renderToAttachment", "copySchedules.depth == DepthCopySchedule.AfterPrepass", "RecordCustomRenderGraphPasses(renderGraph, RenderPassEvent.AfterRenderingPrePasses)"]),
        evidence(URP / "Runtime/FrameData/UniversalResourceData.cs", ["Contains the scene depth if the CopyDepth or Depth Prepass", "public TextureHandle cameraDepthTexture"]),
        evidence(CORE / "Runtime/RenderGraph/RenderGraph.cs", ["kMaxMRTCount = 8", "Previous data in the resource is not preserved", "WriteAll = Write | Discard"]),
        evidence(CORE / "Runtime/RenderGraph/IRenderGraphBuilder.cs", ["void SetRenderAttachment(TextureHandle tex, int index", "you know you will write the full screen", "you can only test-against and write-to a single depth texture"]),
        evidence(CORE / "Runtime/RenderGraph/RenderGraphBuilders.cs", ["CheckUseFragment(tex, false);", "m_RenderPass.SetColorBufferRaw", "m_RenderPass.SetDepthBufferRaw"]),
        evidence(CORE / "Runtime/RenderGraph/Compiler/NativePassCompiler.cs", ["attRenderTargetInfo.width != nativePassWidth", "new AttachmentDescriptor(renderTargetInfo.format)", "currBeginAttachment.clearColor = desc.clearColor;"]),
        evidence(CORE / "Runtime/RenderGraph/RenderGraphResourceTexture.cs", ["public TextureDesc GetDescriptor(RenderGraph renderGraph)", "public bool clearBuffer;", "public Color clearColor;"]),
        evidence(REPO / "ZMD_URP/Runtime/Universal/EndfieldCharacterReceiverRendererFeature.cs", ["class EndfieldCharacterReceiverProduct", "AfterRenderingPrePasses + 1", "product.Reset();", "SetRenderAttachment(product.Owner,0", "SetRenderAttachment(product.Normals,1", "SetRenderAttachment(product.RawDepth,2", "SetRenderAttachmentDepth(product.DepthStencil"]),
        evidence(REPO / "ZMD_URP/Runtime/Shaders/EndfieldCharacterReceiver.hlsl", ["SV_Target0", "SV_Target1", "SV_Target2", "must not be aliased to the native opaque Outline GBuffer-normal input"]),
        evidence(REPO / "ZMD_URP/Runtime/Universal/EndfieldCharacterShadowRendererFeature.cs", ["data.normals=receivers.Normals", '"receiver-normal",receivers.Width,receivers.Height,TextureFormat.RGBA32']),
        evidence(REPO / "ZMD_URP/Runtime/Shaders/EndfieldCharacter.shader", ["#pragma target 3.5", 'Name "EndfieldCharacterReceiver"', 'Name "EndfieldCharacterReceiverIris"', "ZWrite On ZTest LEqual Blend Off"]),
    ]
    receiver_source = (REPO / "ZMD_URP/Runtime/Universal/EndfieldCharacterReceiverRendererFeature.cs").read_text(encoding="utf-8-sig")
    report = {
        "schema": "endfield-native-material-normal-mrt-design-v2",
        "reviewOnly": True,
        "productionChangedByThisAudit": False,
        "gpuExecutedByThisAudit": False,
        "validationSummary": "Five mixed-format MRT attachments are API-feasible but cannot reproduce distinct native Hair/Eye depth-stencil selection while sharing the established geometric receiver draw. Native material normals require an independent raster draw sequence and private DSV. Keep all existing geometric attachments and shader states unchanged. This offline design proves neither producer execution nor material/source-frame parity.",
        "currentSourceSnapshot": {"receiverDeclaresDepthInput": "ConfigureInput(ScriptableRenderPassInput.Depth)" in receiver_source},
        "confirmedIssues": [
            "Current geometric oct-normal product is actively consumed by Role/Punctual receivers and explicitly excludes original material-mapped PreGB parity. It must remain a distinct texture and contract.",
            "A valid cameraDepthTexture handle alone proves allocation, not completed full-scene prepass content. The feature must declare Depth input before opaque rendering and consume the current graph handle explicitly.",
            "Existing shadow debug readback requests RGBA32 conversion for R10 normal. It cannot verify the original ten-bit channel payload. Native MRT validation needs raw-format readback.",
            "Current receiver passes inherit target 3.5. Five targets need an explicit shader requirement/variant policy rather than assuming that the RenderGraph eight-slot capacity configures shader capabilities."
        ],
        "recommendedDesign": {
            "sameRasterPass": {
                "preserved": ["RT0 Owner A2B10G10R10_UNormPack32", "RT1 geometric oct-normal/identity A2B10G10R10_UNormPack32", "RT2 RawDepth R32_SFloat", "private D32S8 depth/stencil; original draw admission, order, clipping and stencil remain authoritative"],
                "added": ["RT3 native material normal/family payload A2B10G10R10_UNormPack32 (the DirectX R10G10B10A2 UNORM view)", "RT4 source-supported-and-visible coverage R8_UNorm"],
                "descriptors": "Derive added TextureDesc from graph-backed existing receiver Owner descriptor (or the actual common receiver graph descriptor), modify name/format/clearColor/filter only. Keep identical width, height, dimension, slices, no mip, msaa None; clearBuffer true, clearColor Color.clear, Point filtering. Do not reconstruct from cameraTargetDescriptor when the graph descriptor already exists.",
                "access": "RT0..4 SetRenderAttachment(...,index,AccessFlags.Write). Geometry does not cover every pixel: never WriteAll/Discard. Existing private DSV stays SetRenderAttachmentDepth(...,ReadWrite). Keep Blend Off. Camera depth is a separate sampled resource with UseTexture(...,Read); never bind it as a second DSV or alias current receiver MRT for sampling.",
                "coverage": "Every existing admitted receiver draw writes RT4, including source-unsupported material variants. Supported+visible writes 1; unsupported or foreground-occluded writes 0 and zero RT3. Still write original RT0/1/2 and DSV: do not clip the whole fragment for a new native-support/depth failure. Thus unsupported nearer actor surfaces overwrite older supported RT4, while the established geometric product remains unchanged.",
                "cameraDepth": "ReceiverPass.ConfigureInput(ScriptableRenderPassInput.Depth) at AfterRenderingPrePasses+1 forces a prepass in this actual URP. Read UniversalResourceData.cameraDepthTexture, require valid current-camera matching dimensions, and declare UseTexture(Read). Use current execution texture UV-origin relation to the receiver attachment when addressing integer pixels. Compare consistent raw reversed-Z or linear-eye depths with an explicit validated self-surface tolerance; do not rely on stale _CameraDepthTexture globals or a hardcoded flip.",
                "shaderAndDevice": "Explicit pragma require mrt8 for the five-target variant; gate supportedRenderTargetCount>=8 consistently with that shader requirement, and IsFormatSupported(A2B10G10R10_UNormPack32/R8_UNorm, GraphicsFormatUsage.Render and Sample). Preserve existing D3D11/full non-XR fixed-resolution camera limits. To retain the prior MRT4-platform geometric path, use an internal pass-level keyword variant: default outputs only 0..2; native keyword adds outputs 3/4 and '#pragma require mrt8 : KEYWORD'. Enable/reset only in that recorded pass; no extra material asset or GUI is required. If instead all receiver variants require mrt8, explicitly bound support to D3D11; do not claim unchanged lesser-MRT portability."
            },
            "typedProduct": {
                "nameSuggestion": "EndfieldNativeMaterialNormalProduct : ContextItem (separate from EndfieldCharacterReceiverProduct)",
                "fields": ["TextureHandle NativeNormals", "TextureHandle Coverage", "CameraInstanceId", "FrameNumber", "SubjectInstanceId", "Width/Height", "RecordedDrawCount", "SourceSupportedDrawCount", "SourceUnsupportedDrawCount", "SourceContract/evidence status"],
                "recording": "Reset both added handles and every metadata field on each recording and rejection. Frame/Camera/Subject must come from this current recording. IsValid means resources were recorded/scheduled, not executed. Consumer checks current camera/frame/subject/dimensions and explicit native support, then UseTexture(Read) on both handles.",
                "execution": "Feature diagnostics record actual LastExecutedCameraInstanceId/Frame/Subject, actual total/supported/unsupported draw counts only in the static render func. Do not present recorded counts as executed. Set valid inputs only from this executed pass; reset on camera begin/end and every rejected camera so another actor/camera cannot inherit them.",
                "fallback": "Missing native product or coverage zero is unsupported native input. Do not silently substitute geometric RT1, camera normals, last-frame normal or the material default. Existing geometric receiver users continue reading the unchanged original product."
            }
        },
        "apiProof": {"renderGraphColorSlotCapacity": 8, "proposedColorAttachments": 5,
                     "mixedFormat": "Compiler validates attachment width/height/MSAA and creates a separate AttachmentDescriptor from each attachment's own GraphicsFormat. No same-color-format constraint appears in the reviewed API path; actual device render/sample format support still requires runtime checks.",
                     "perAttachmentClear": "Native compiler supplies desc.clearColor independently per attachment on Clear load action. Color.clear gives zero both R10 and R8; coverage zero never means a normal encoded at zero is valid.",
                     "officialShaderRequirements": "https://docs.unity3d.com/6000.3/Documentation/Manual/SL-ShaderCompileTargets.html"},
        "bindingSnippet": "var desc = geom.Owner.GetDescriptor(graph); desc.name = \"Endfield source material normal\"; desc.format = GraphicsFormat.A2B10G10R10_UNormPack32; desc.clearBuffer = true; desc.clearColor = Color.clear; native.NativeNormals = graph.CreateTexture(desc); desc.name = \"Endfield source material normal coverage\"; desc.format = GraphicsFormat.R8_UNorm; native.Coverage = graph.CreateTexture(desc); builder.SetRenderAttachment(native.NativeNormals,3,AccessFlags.Write); builder.SetRenderAttachment(native.Coverage,4,AccessFlags.Write); builder.UseTexture(cameraDepth,AccessFlags.Read);",
        "validationPlan": [
            {"step": "One sole-scene load", "assertions": "Use the unique saved EndministratorPreview scene once. Keep actor pose, source time, camera, animation sampling and resolution frozen; no TAA/dynamic scaling. Run all draws serially in this loaded scene. Hash saved scene/assets before and after. No SaveScene, import, Configure, prefab duplication or project copy is needed for the diagnostic."},
            {"step": "Raw producer readback", "assertions": "One-shot graph readback pass after producer declares UseTexture(Read) on native normal/coverage and old geom products. RequestAsyncReadback without destination format preserves four raw bytes/pixel for packed R10 and one for R8; decode uint low10 R / next10 G / next10 B / high2 A. Verify actual texture formats, byte lengths, callback errors/counts, camera/frame/subject identity, nonzero covered pixels, coverage only 0/255, zero native payload outside coverage, finite decoded normals and expected source BA codes. Do not use existing RGBA32-converted normal debug as ten-bit evidence."},
            {"step": "Original mapped HN sensitivity", "assertions": "Use the actually imported source HN and its source-selected family/keyword branch. Temporarily disable normal use or replace only its mapped normal input with a flat diagnostic, explicitly labeling it a synthetic negative control rather than a captured no-map variant. Native RT3 must change on actual hair-covered pixels; RT4 and unchanged RT0/RT1/RT2/private-classification counters must remain stable. Restore input and demand exact packed native/coverage/geom repeat. Restore original float/texture/ST/MPB/dirty state in finally."},
            {"step": "Unsupported foreground occlusion", "assertions": "Create a transient hidden non-actor opaque standard URP foreground mesh, outside receiver.subject and camera-visible. Its shader must actually participate in DepthOnly and the camera prepass layer mask. Require it overlaps a measured nonzero baseline native-covered region and is nearer in raw camera depth. Native coverage there must become zero, not show actor normal through it. Original private actor geometric receiver may remain behind that foreground by its established contract. Remove the transient object and demand exact native/geom repeat. A transparent or DepthOnly-disabled occluder does not validate this depth contract."},
            {"step": "Unsupported admitted foreground", "assertions": "If any existing classified actor renderer is outside the audited native material set, explicitly assert its foreground pixels write coverage zero rather than expose an older supported layer. Record supported/unsupported source identities and counts; do not manufacture a supported family solely from a material name/type."},
            {"step": "Owner and disabled controls", "assertions": "A different existing camera/actor, disabled generateReceivers, no source contract, missing Depth input or unsupported device/format must yield invalid native inputs/zero globals for that camera. No previous camera's texture/owner/frame may remain accepted. Existing geom users must still receive their original product where its original contract permits."},
            {"step": "Persistence/reopen boundary", "assertions": "The producer code introduces no required scene fields if it derives ownership from existing receiver/subject components. The loaded diagnostic must leave saved scene hash unchanged. Root may then reopen that same saved scene and run a read-only baseline without calling Configure/Refresh; matching raw producer data and actual execution counts prove persistence. An offline YAML hash or an IsValid graph handle alone is not reopened GPU proof."}
        ],
        "likelyIssuesOrRiskyAssumptions": [
            "Full depth prepass means all objects admitted by that prepass, its layer mask and usable DepthOnly/DepthNormals shader passes. It is not proof that transparent or deliberately DepthOnly-disabled foreground writes camera depth.",
            "Independent clear colors and attachment formats are supported by current Core source, but actual R10/R8 MRT writes/readback conversion/UV orientation require the proposed sole-scene GPU run.",
            "A material-normal texture can be source-kernel-correct while Unity skinning/current pose, missing capture inputs or derivative/mip residency differ. Keep per-source-family support evidence and current-adapter scope visible.",
            "Adding a camera-depth request can change URP prepass scheduling globally for that camera; compare old geom output and feature draw counts before/after instead of claiming an extra MRT is behavior-free."
        ],
        "missingInformation": ["Root's final native source-family mapping and exact RT3 BA payload/coverage support gate.", "Actual producer raw GPU output, HN A/B, foreground-depth rejection, execution owner/frame and reopen baseline results; none is supplied by this offline review."],
        "sourceProofs": proofs,
    }
    # New source stencil evidence invalidates the earlier same-draw proposal, not
    # Core's MRT capability. Preserve it only as an explicitly rejected design.
    initial = report["recommendedDesign"].pop("sameRasterPass")
    report["rejectedInitialFiveMRTProposal"] = {
        "reason": "One raster draw has one fixed-function depth/stencil state for all color attachments. MRT color blending may differ, depth/stencil cannot. Original HairPreGB differs from the established Geom receiver, so adding RT3/4 to that draw is not a source-normal producer.",
        "proposal": initial,
    }
    report["confirmedIssues"].insert(0, "Source HairPreGB uses ReadMask16/WriteMask239/GreaterEqual/Replace and a material _HairStencilRef. The established Geom receiver uses Always/Write255/Ref4. A shared draw cannot satisfy both contracts, regardless of MRT count.")
    report["confirmedIssues"][-1] = "The rejected five-MRT variant would require explicit mrt8 shader/device support. The recommended independent native pass needs only two color outputs, or three with selected raw depth, so this requirement need not spread to existing receiver passes."

    def original_state(family: str, index: int) -> dict:
        path = ORIGINAL / family / "serialized_shader.json"
        raw = path.read_bytes()
        doc = json.loads(raw.decode("utf-8-sig"))
        state = doc["m_SubShaders"][0]["m_Passes"][index]["m_State"]
        keys = ["m_Name", "zTest", "zWrite", "culling", "zClip", "offsetFactor", "offsetUnits", "alphaToMask",
                "stencilOp", "stencilOpFront", "stencilOpBack", "stencilReadMask", "stencilWriteMask", "stencilRef"]
        return {"path": str(path), "sha256": hashlib.sha256(raw).hexdigest(), "subshader": 0, "passIndex": index,
                "state": {key: state[key] for key in keys}}

    hair_state, eye_state = original_state("HGRP_CharacterNPR_Hair", 3), original_state("HGRP_CharacterNPR_Eye", 1)
    hs, es = hair_state["state"], eye_state["state"]
    assert (hs["stencilReadMask"]["val"], hs["stencilWriteMask"]["val"], hs["stencilOp"]["comp"]["val"], hs["stencilOp"]["pass"]["val"]) == (16, 239, 7, 2)
    assert (es["stencilReadMask"]["val"], es["stencilWriteMask"]["val"], es["stencilOp"]["comp"]["val"], es["stencilOp"]["pass"]["val"]) == (255, 255, 8, 2)
    source_path = PROJECT / "Assets/EndfieldLocal/Ardelia/material_properties.json"
    source_bytes = source_path.read_bytes()
    source = json.loads(source_bytes.decode("utf-8-sig"))
    refs = []
    for material in source["materials"]:
        property_name = "_HairStencilRef" if material["name"] == "M_actor_ardelia_hair_01" else "_PreZStencilRefOption" if material.get("shader_name") == "HGRP/CharacterNPR_Eye" else None
        if property_name is None:
            continue
        values = [item["value"] for item in material["floats"] if item["name"] == property_name]
        assert len(values) == 1
        refs.append({"material": material["name"], "property": property_name, "explicitValue": values[0], "masked16": int(values[0]) & 16})
    assert len(refs) == 3
    report["sourceDepthStencilProof"] = {"hair": hair_state, "eye": eye_state,
        "ArdeliaSourceMaterialPath": str(source_path), "ArdeliaSourceMaterialSHA256": hashlib.sha256(source_bytes).hexdigest(), "materialRefs": refs,
        "comparison": "GreaterEqual compares masked reference against masked stored stencil. Hair36&16=0 fails against Eye52&16=16. WriteMask239 preserves bit16. Both original passes use ZTest4/LEqual and ZWrite1, Cull bound to source _Cull; native passes must retain these states and verified source fragment clipping.",
        "boundary": "Serialized pass state is not a captured D3D state-descriptor or full coverage proof. Only exact source variant/material/draw qualification is admissible; no generic state is assigned to unknown families."}
    qualification_path = OUTPUT.parent / "hair-pregb-qualification-source-audit.json"
    qualification = json.loads(qualification_path.read_text(encoding="utf-8-sig"))
    clear_proofs = []
    import re
    for captured in qualification["capturedSourceBindings"]:
        log_path = Path(captured["log"]["path"])
        log_bytes = log_path.read_bytes()
        lines = log_bytes.decode("utf-8-sig", errors="replace").splitlines()
        shader_index = next(index for index, line in enumerate(lines)
                            if re.match(r"^\d{6} PSSetShader\(.*hash=e24a99a76178cdf5", line))
        event = int(lines[shader_index][:6])
        draw_index = next(index for index in range(shader_index, len(lines)) if lines[index].startswith(f"{event:06d} Draw"))
        clear_index = max(index for index in range(draw_index)
                          if re.match(r"^\d{6} ClearDepthStencilView\(.*ClearFlags:3, Depth:0.000000, Stencil:0\)", lines[index]))
        assert not any(re.match(r"^\d{6} Draw", line) for line in lines[clear_index + 1:draw_index])
        view = re.search(r"pDepthStencilView:(0x[0-9A-Fa-f]+)", lines[clear_index])[1]
        rt_index = max(index for index in range(clear_index, draw_index) if lines[index].startswith(f"{event:06d} OMSetRenderTargets(NumViews:5,"))
        assert f"pDepthStencilView:{view})" in lines[rt_index]
        assert "hash=c5057d7e" in lines[clear_index + 1]
        assert "IndexCountPerInstance:996," in lines[draw_index]
        clear_proofs.append({"stamp": captured["stamp"], "firstEyeEvent": event,
            "log": {"path": str(log_path), "sha256": hashlib.sha256(log_bytes).hexdigest()},
            "clearLineNumber": clear_index + 1, "clear": lines[clear_index], "resource": lines[clear_index + 1],
            "preGBFiveMRTLineNumber": rt_index + 1, "preGBFiveMRT": lines[rt_index],
            "firstEyeDrawLineNumber": draw_index + 1, "firstEyeDraw": lines[draw_index], "drawsBetweenClearAndFirstEye": 0})
    report["sourceDepthStencilProof"]["preGBInitialState"] = {
        "depth": 0, "stencil": 0, "clearFlags": 3, "allThreeCapturesVerified": True, "captures": clear_proofs,
        "conclusion": "The same DSV is explicitly cleared before the first Eye PreGB draw. Earlier DepthOnly draws are not a seed for this stage. A new independent Native DSV can begin at this evidenced far0/stencil0 state; do not copy current Geom or main camera depth into it. Unity logical depth-clear arguments still require the root-owned reversed-Z GPU check, not raw-value assumptions."}
    report["recommendedDesign"]["independentNativeRasterSequence"] = {
        "attachments": "Independent R10G10B10A2 native normal RT0 + R8_UNorm coverage RT1 + private D32S8 DSV. Add R32_SFloat selectedRawDepth RT2 if visibility/debug needs the source-selected surface depth. This does not need a five-MRT variant or edits to old Geom receiver outputs/states.",
        "descriptorAndAccess": "Derive common dimensions/sampling/UV domain from current graph receiver descriptor. Coverage clear0 means unsupported/background; normal background clear is not captured evidence and is not accepted when coverage0. Private DSV starts at captured far0/stencil0; use Write for partial raster color outputs and ReadWrite for private DSV. Private depth/stencil must not alias or copy established Geom/main camera DSV. No camera depth input is required to reproduce this isolated actor stage.",
        "sourceOrder": "Execute only source-qualified material/pass entries in captured order. EyePreGB seeds before the corresponding HairPreGB, with its true source coverage, Ref[_PreZStencilRefOption], Always/Replace/Read255/Write255/ZWrite1/LEqual/Cull source. Hair has its own ShaderLab pass using Ref[_HairStencilRef], GreaterEqual/Replace/Read16/Write239/ZWrite1/LEqual/Cull source. Fail and ZFail keep. Do not infer order among unqualified families or call all Eye objects first without the captured-order evidence.",
        "eyeCoverageBoundary": "If Eye is currently qualified only as a stencil seed, it may write no accepted native-normal coverage. Publishing Eye native coverage1 additionally requires its original normal/BA and fragment clip contract. A stencil scalar52 alone is not proof of original Eye fragment coverage.",
        "externalForeground": "Do not introduce main camera depth rejection into this source-cleared 40..49 actor-normal producer. Captured stage starts from its own cleared DSV; copying/comparing main nearest depth would suppress source Eye-over-Hair selection. Environment or later draws are not restored by this product. Any future final Outline consumer must separately qualify those later visibility inputs; if it elects to consume cameraDepth before opaques, declare Depth input and explicit graph use as established in the API review, and distinguish external depth from current actor hair rather than comparing directly to selected Eye depth.",
        "unsupportedActorForeground": "Unknown native families do not receive guessed fixed-function passes. Mask their occlusion conservatively using a separately qualified nearest-surface support/depth classification. A native selected surface behind nearest unknown actor geometry must not stay valid. The Eye-over-known-Hair exception is limited to proven source stencil/current actor Hair membership, never all nearer actor surfaces. If the available Geom classification cannot distinguish that membership, keep the affected coverage0 / scope open until an independent support mask is provided.",
        "consumerAndLifetime": "Keep the new typed camera/frame/subject product proposed above and name its scope sourceActorPreGB40Through49. Source-selected raw depth/DSV belongs to native product and must not reuse geometric depth. Existing Geom normal/owner/raw-depth consumers and execution counts remain intact. Source draws50..54 or environment/full-scene visibility belong to a future Outline consumer, not proof supplied by this producer.",
    }
    report["apiProof"]["recommendedNativeColorAttachments"] = "2, or 3 when selectedRawDepth is retained"
    report["apiProof"]["fiveAttachmentSupportIsSourceParity"] = False
    report["bindingSnippet"] = "builder.SetRenderAttachment(native.Normal,0,AccessFlags.Write); builder.SetRenderAttachment(native.Coverage,1,AccessFlags.Write); /* optional native.SelectedRawDepth at2 */ builder.SetRenderAttachmentDepth(native.DepthStencil,AccessFlags.ReadWrite); /* clear source-private DSV to evidenced far0/stencil0; source-qualified 40..49 draws use independent native ShaderLab pass states and captured order; no main/Geom depth seed */"
    report["validationPlan"].insert(3, {"step": "Eye/Hair source stencil negative controls", "assertions": "In the same sole loaded scene, read selected native normal/coverage/depth plus an explicit read-only stencil classification probe. Prove source Eye52 suppresses mapped Hair36 at measured overlap, source scalar36 removes only the draw-over-hair bit, and restoration repeats exactly. Existing Geom RT0/1/2/DSV remain bit-identical across native-only controls. No main camera hair-depth test may erase the source Eye52 result. A native producer does not by itself validate later environment/final Outline visibility."})
    for step in report["validationPlan"]:
        if step["step"] == "Unsupported foreground occlusion":
            step["step"] = "External foreground scope negative"
            step["assertions"] = "A transient non-actor opaque foreground outside the source actor 40..49 list must not silently become a native input or cause main-depth seeding. Source-private actor product retains its isolated stage semantics. Coverage0/background does not claim restored environment normals. A future full Outline consumer needs a separate external-foreground rejection test before publishing final scene visibility; this producer audit must not claim that test is passed."
    report["missingInformation"] = [item for item in report["missingInformation"] if "all participating source-family stencil states" not in item]
    report["missingInformation"].append("Source-qualified captured-order/clip kernels for every participating 40..49 family and the later50..54 consumer visibility sequence. PreGB initial DSV0/0 is evidenced and is not an open seed issue.")
    report["missingInformation"].extend(["Exact captured Eye-to-Hair ordering and all participating source-family stencil states beyond the two extracted source families.", "A source-qualified per-pixel support classification for any unsupported nearer current-actor material; do not infer it solely from a normal texture or Shader name."])
    return report


if __name__ == "__main__":
    report = run()
    OUTPUT.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"reviewOnly": True, "apiSourceChecksPassed": True, "report": str(OUTPUT)}, ensure_ascii=False))
