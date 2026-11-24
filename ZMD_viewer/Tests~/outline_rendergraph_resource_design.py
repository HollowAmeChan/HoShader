"""Read-only source inventory/design for native Outline inside the existing LateHair raster pass."""
from pathlib import Path
import hashlib
import json

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-rendergraph-resource-design.json"


def source(relative, needles):
    path = ROOT / relative
    data = path.read_bytes()
    lines = data.decode("utf-8-sig").splitlines()
    return {"path": str(path), "sha256": hashlib.sha256(data).hexdigest(), "sites": [
        {"contains": needle, "line": next(index + 1 for index, line in enumerate(lines) if needle in line)}
        for needle in needles]}


def main():
    report = {
        "schema": "endfield-outline-rendergraph-resource-design-v1",
        "status": "READ_ONLY_DESIGN_NOT_IMPLEMENTED_OR_GPU_VERIFIED",
        "scope": "Current source inventory, source-selected Outline PS slices and proposed minimal RenderGraph transport. No production/Assets mutation, scene load, GPU execution or full-PS/frame equivalence.",
        "sourceOutline": {
            "runtimePS": "5c9fcb65273d35f5",
            "sha256": "A89F16C20162BA015417FC0F9902DE454D7366BC04B09B7370D2A9F9ECD048D5",
            "geometry": "Carrier world position and full-float geometric VS-normal interpolation, normalized by the source PS before Role/Spot bias; no expanded screen-edge reconstruction, bump/strand normal, front-face flip or opaque receiver behind the pixel.",
            "role": "t5/s2 D16 four axial +/-0.707 texel comparisons, ordered sum*.25; original row203 ray has no extra PS normalization.",
            "spot": "t4/s2 direct D16 nine-comparison tent at the Outline's own carrier geometry; stable original source shadow record identity, x5 normal bias and original fade/strength.",
        },
        "existingProduct": {
            "publicHandles": ["RoleAtlas:R16_UNorm", "RoleDepthAtlas:D16_UNorm", "RoleMask:RG8 screen", "HairTMask:RG8 screen strengthened",
                              "PunctualVisibility:R8_UNorm Tex2DArray32", "PunctualAtlas:R16_UNorm", "PunctualDepthAtlas:D16_UNorm"],
            "ownership": "CameraInstanceId set after successful TryBuild. Product resets all handles/camera/count at each CastPass.RecordRenderGraph and ContextItem.Reset. Handles are graph-local, not retained GPU objects.",
            "currentLatePassReads": ["mainShadowsTexture if valid", "additionalShadowsTexture if valid", "ssaoTexture if valid", "HairTMask if valid", "PunctualVisibility if valid", "cameraDepthTexture"],
            "missingLatePassReadsForNativeOutline": ["RoleDepthAtlas", "PunctualDepthAtlas"],
            "textureAccessorRequired": False,
            "whyNoNewTextureAccessor": "All necessary handles already have public getters. Add explicit UseTexture(Read) on the current product handles; a global texture name alone does not declare a RenderGraph dependency or lifetime.",
        },
        "constantBuffers": {
            "names": ["EndfieldRoleTransformVariables:720bytes", "EndfieldRoleShaderVariablesGlobal:1696bytes", "EndfieldRoleShadowData:6320bytes"],
            "actualBinding": "EnsureResources owns three persistent ComputeBuffer(Constant) objects and Material.SetConstantBuffer binds them only to nativeResolve and utility materials. UploadConstants queues SetBufferData at resolve execution. There is no SetGlobalConstantBuffer call; the Character shared material does not inherit these bindings.",
            "resolveBuffersAreNotFullOutlineInputs": "Frame.transformConstants has45 rows and only inverseVP rows24..27 populated here; Frame.globalConstants has106 rows and only row0 screen populated here. Original Outline reads CP110..126 and SH135..140. Even explicitly binding these resolve-specific arrays cannot supply the full Outline source CB contract.",
            "preferredMinimalPath": "Use existing material/MPB CP/light/cubemap/sampling inputs and a small graph-local frozen shadow DTO. Full original role-resolve CBs are unnecessary for the translated Outline Role4/Spot9 consumers.",
            "newDtoOrInternalAccessor": "Add an internal snapshot to EndfieldCharacterShadowProduct, consumed by Overlay in the same Universal assembly. Copy the prepared Frame's role matrix/raw ray/bias/info/tile/strength and stable-slice Spot matrices/positions/biasFade/tile; retain current camera/frame and intentional cast-enabled flags. Do not expose caster draw lists or read mutable source component fields at execution.",
            "rawRayWarning": "TryBuild normalizes roleLightRay for the old opaque resolver. furRoleLightRay preserves the original mapped ray. Native Outline must use the latter raw value (or a renamed generic raw field), never silently normalize again.",
            "receiverVsCasterMatrix": "Outline Spot reads frame.punctualMatrices (original receiver projection mapped to preview), not punctualCasterGpuVPs (separately verified caster VS clip projection). Role tile is offset+size; Spot tile is original min/max. Keep original Spot atlas info from shadowConstants.row64 and contract tile float values instead of rebuilding them from rounded pixel viewports.",
            "ifFullSourceCBIsChosen": "Then add explicit scoped bind/upload for the actual Outline material/draw, with current-camera ownership and lifetime, rather than relying on utility's material-local binding. Queue uploads in execution order, do not CPU SetData during graph recording. Do not hardcode original b0/b1/b3 layouts into a URP Character pass without checking collisions and shader reflection.",
        },
        "minimalChanges": [
            {"file": "EndfieldCharacterShadowRendererFeature.cs", "change": "Populate/reset an internal graph-local native-shadow snapshot alongside the already-public handles; freeze role/Spot enabled policy and per-stable-slice constants after successful TryBuild. No new shadow atlas or filter resolve is required."},
            {"file": "EndfieldCharacterOverlayRendererFeature.cs:RecordHairSurface", "change": "Require matching product.CameraInstanceId, add RoleDepthAtlas/PunctualDepthAtlas reads when the native Outline uses them, copy snapshot and current-camera Frame into a dedicated PassData, and AllowGlobalStateModification(true). Keep activeColor + existing private D32S8 attachments."},
            {"file": "RecordHairSurface render func", "change": "Draw unchanged HairT Forward first. Then bind only Outline-scoped shadow/camera inputs and source fog constants, draw the same material dedicated Outline pass, finally clear only those Outline-scoped valid/owner/camera fields. Do not clear shared HairT/Punctual/Fur validity that later transparents still need."},
            {"file": "Native Outline consumer", "change": "Distinct pure Outline dispatch: Role4 from direct role depth and Spot9 from direct punctual depth at carrier/geometric normal. Do not call the generic Hair family screen-visibility branch or sample HairTMask as Outline role. Reuse resource-free scalar/native illumination helpers only."},
        ],
        "samePassSequence": [
            "Graph declaration: current activeColor ReadWrite + private D32S8 ReadWrite; existing Forward dependencies; native RoleDepthAtlas/PunctualDepthAtlas Read; global state modification allowed.",
            "Execution: keep common current-camera HairTMask and punctual screen/depth resources valid and DrawRenderer ForwardLit once.",
            "Clear Outline-specific validity first; validate current graph product camera/frame/handles and explicit source/no-cast policy.",
            "Bind Outline camera using EndfieldOutlineCameraInputs.TryBind on this declared activeColor; bind thin shadow matrices/vectors and direct depth texture handles; bind frozen source fog/world map if consumed.",
            "Publish Outline-specific validity last; DrawRenderer same material EndfieldLateHairOutline once.",
            "finally: Reset Outline camera and Outline-specific shadow/fog owner-valid fields. Preserve the shared camera shadow globals for late cards/Fur; final existing depth bridge publishes the modified private depth to activeDepth.",
        ],
        "validityPolicy": {
            "missingProducer": "Reject/skip the native Outline draw and report the missing input; do not manufacture white visibility, omit a source shadowed light, or fall back to HairT screen samples while claiming native output.",
            "intentionalRoleOff": "An explicit captured-config diagnostic/no-cast policy returns role1 while retaining other source lights. Distinguish this policy from an absent or mismatched producer.",
            "intentionalSpotOff": "Preserve original shadow-dependent light identities/ordering and return shadow1 under the explicit no-cast policy. Invalid PunctualDepthAtlas alone does not distinguish this from producer failure; freeze the policy in the snapshot.",
            "lifetime": "Direct UseTexture declares each graph reader and extends D16 lifetime past early resolve to the late Outline draw. Existing SetGlobalTextureAfterPass is global exposure only. Before/AfterRendering reset gates protect subsequent cameras but are not a substitute for same-pass ownership.",
        },
        "otherRequiredInputs": [
            "Per-renderer/index MPB: CP0..16, source directional/env/exposure, exact palette/reference origin, frozen decoded punctual records+metadata and BC6H cube validity; current actor surface mip bias. The existing publishers own these, no second material/profile should be created.",
            "Shared material: original BaseMap/BaseColor, BaseST, OutlineMask VS LOD0, Outline brightness/saturation/tint-enable/tint, RD and LUT sampling. Material-local property maps remain separate from graph-local shadow resources.",
            "Fog: existing Overlay TryGetFog already yields17 source rows, worldToSource/current source-camera backward and scattering handle. Pass these explicitly to native Outline if reused; do not rely on the last early Overlay global bind surviving implicitly. Current selected captured volumetric branch is dormant, not generally absent.",
        ],
        "regressionBoundary": [
            "HairT Forward remains on its established RG screen shadow and punctual-screen visibility contract. Native Outline must not globally toggle _CHARACTER_FUR merely to access direct depth helpers.",
            "Avoid resetting _EndfieldPunctualResources, _EndfieldHairTShadowInputsValid or _EndfieldFurRoleShadowValid after Outline: ordinary transparent Fur runs later and needs them.",
            "The private D32S8 remains attached through early cards, HairT and Outline. Camera constants must be bound after declaring the actual color target, never to a tiny diagnostic target or from post-render stale globals.",
            "Counter accumulation correction (LastPreDepthDrawCount/LastLateHairDrawCount) remains a separate known task; this design does not alter counters.",
            "Original source draw98/Floor101 order, source MRT/motion output and original-frame pixel equivalence remain separate unresolved interfaces.",
        ],
        "evidence": [
            source("ZMD_URP/Runtime/Universal/EndfieldCharacterShadowRendererFeature.cs", ["public TextureHandle RoleDepthAtlas", "public TextureHandle PunctualDepthAtlas", "nativeResolve.SetConstantBuffer", "var product=frameData.GetOrCreate<EndfieldCharacterShadowProduct>();product.Reset();", "SetGlobalTextureAfterPass(spotDepth", "SetGlobalTextureAfterPass(depthAtlas", "static void UploadConstants"]),
            source("ZMD_URP/Runtime/Universal/EndfieldCharacterOverlayRendererFeature.cs", ["static void RecordHairSurface", "shadow.HairTMask.IsValid()", "shadow.PunctualVisibility.IsValid()", "DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.main)"]),
            source("ZMD_URP/Runtime/Universal/EndfieldCharacterShadow.cs", ["Vector3 furRoleRay = ray", "ray.Normalize();", "punctualMatrices=spotMatrices.ToArray()"]),
            source("ZMD_URP/Runtime/Shaders/EndfieldIlluminationBinding.hlsl", ["#if defined(_CHARACTER_FUR)", "Transparent fur evaluates visibility", "shadow=SAMPLE_TEXTURE2D_ARRAY_LOD"]),
            source("Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/hairt-outline-original.pixel.hlsl", ["float _260 =", "dot(float3(_267, _268, _269), float3(CB5_m0[_1024 + 203u].xyz))", "_1234 = (((T5.SampleCmpLevelZero", "float _4442 = asfloat(_4338.y) * 5.0f;"]),
        ],
    }
    OUT.parent.mkdir(parents=True, exist_ok=True)
    OUT.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"out": str(OUT), "status": report["status"], "textureAccessorRequired": False}, ensure_ascii=False))


if __name__ == "__main__":
    main()
