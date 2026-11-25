using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Installs source88..93 only after a complete read-only source and
    /// current-asset preflight. No rendering, saving, material writes, imports
    /// or prefab edits. Installation is not source-pixel/GPU acceptance.</summary>
    public static class EndfieldArdeliaNativeOutlineEntry
    {
        public const string ContinuationContract = "TestResults/ArdeliaFurSource/outline-final-dsv-continuation-source-audit.json";
        public const string ContinuationSHA256 = "53be4061cf1f842b3350b88e56dca8e695e5fe3fff7dc3514364a1912ca918a1";
        public const string ActorContract = "TestResults/ArdeliaFurSource/OpaqueOutlinePrefix/source-target-contract-audit.json";
        public const string ActorSHA256 = "a3264be0faefbe85d6d0421c02e4392184bcd293ef56e39b4635c5892ebd04c3";
        public const string WallContract = "TestResults/ArdeliaFurSource/OpaqueOutlinePrefix/Wall88/wall88-depth-source-contract.json";
        public const string WallSHA256 = "9964cb5948c60abc473f67c250c9aa26610cf36e865175cd4adca319d73f043a";
        const string FormalPrefab = "Assets/EndfieldLocal/Ardelia/ArdeliaFormal.prefab";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        static readonly string[] RendererNames = { "S_actor_ardelia_body_01_lod0", "S_actor_ardelia_face_01_lod0", "S_actor_ardelia_cloth_06_lod0", "S_actor_ardelia_cloth_01_lod0" };
        static readonly string[] MaterialGUIDs = { "57105e90b691dee43beabf33e0eb6ea1", "13736679c9ee5b64b981447e4b210d17", "cb9197012e57f7c499e456eecfbaff86", "4ae4fe9c38d7f354095ccf6fb56f96b6" };
        static readonly string[] VertexPrograms = { "784f11ae11c97112", "ea3b0461ae572be3", "303f45d5266d0369", "1041f0408b0e4fc3" };
        static readonly string[] PixelPrograms = { "e1a2c63553bc7635", "5d6113a79b0bfd6f", "2e8c1ab6b13038cf", "2e8c1ab6b13038cf" };
        static readonly string[] ScalarNames = { "_OutlineWidth", "_OutlineOffsetZ", "_OutlineAverageNormal", "_OutlineMaskEnable" };

        [Serializable] sealed class SourceProof { public string path, resolvedPath, sha256; public long bytes; }
        [Serializable] sealed class Program { public string runtimeHash; public SourceProof source, original; }
        [Serializable] sealed class Window { public string stage, windowSHA256; public int slot, offsetBytes, lengthBytes; public SourceProof pool, copiedWindow; }
        [Serializable] sealed class Value { public float value; }
        [Serializable] sealed class Stencil { public Value pass, fail, zFail, comp; }
        [Serializable] sealed class State { public Value zWrite, zTest, culling, stencilRef, stencilReadMask, stencilWriteMask, alphaToMask; public Stencil stencilOp; }
        [Serializable] sealed class Geometry { public string renderer, material; public int materialSlot, matchingPreGBEvent; }
        [Serializable] sealed class ContinuationActor { public int @event; public string vertexProgram, pixelProgram; public Geometry geometry; public State resolvedSourceState; }
        [Serializable] sealed class Comparison { public int slot; public bool exact; public Window before, after; }
        [Serializable] sealed class FloorContinuation { public int beforeEvent, afterEvent; public bool sameOriginalVSProgram, exactPositionAndIndexBytes; public Comparison[] physicalPositionOperandComparisons; }
        [Serializable] sealed class AdditionalWriters { public int[] events, minimumNonIdempotentDepthContinuation; public bool distinctDepthWriter88, fullDSVContinuationAlsoNeeds89Stencil32, omit89ForReadMask16ConsumerCertified; public FloorContinuation floor54To89; }
        [Serializable] sealed class Counts { public int unresolvedDSVWriteStateDraws, exactStageWriterDraws; }
        [Serializable] sealed class WriterState { public State resolvedSourceState; }
        [Serializable] sealed class RasterExecution { public int @event; public WriterState sourceState; }
        [Serializable] sealed class Continuation { public string schema; public bool passed; public ContinuationActor[] outline90Through93Continuation; public RasterExecution[] actualRasterExecutions; public AdditionalWriters additionalStageWriters; public Counts executionCounts; }
        [Serializable] sealed class Scalar { public float source, target; public bool float32Identical; public string sourceFloat32Bits, targetFloat32Bits; }
        [Serializable] sealed class OutlineInputs { public Scalar _OutlineWidth, _OutlineOffsetZ, _OutlineAverageNormal, _OutlineMaskEnable; }
        [Serializable] sealed class TextureEnv { public string guid; public float[] st; }
        [Serializable] sealed class TextureFields { public float m_Width, m_Height, m_TextureFormat, m_MipCount, m_ColorSpace; }
        [Serializable] sealed class Mask { public string targetGUID; public bool targetFullCompressedBytesEqualSource; public SourceProof sourcePayload, targetAsset, targetMeta; public TextureFields targetTextureSettings; }
        [Serializable] sealed class Actor
        {
            public int @event, materialSlot, indexCount; public string rendererName, materialGUID, sourcePixelProgram;
            public SourceProof material, materialMeta; public Program sourceVertexProgram; public Window physicalVSConstantWindow;
            public OutlineInputs outlineInputs; public bool baseMapSTFloat32Identical; public TextureEnv targetBaseMap, targetOutlineMask;
            public Mask maskContract; public State resolvedSourceState;
        }
        [Serializable] sealed class ActorManifest { public string schema; public bool passed; public int drawCount; public Actor[] draws; }
        [Serializable] sealed class SavedMesh { public SourceProof asset, meta, copiedSourceMesh; public string guid, positionFloat32SHA256, indexUInt16SHA256; public int vertexCount; public bool exactAllPositionBits, exactAllIndexBits; }
        [Serializable] sealed class PixelContract { public bool noDiscard, noCustomDepthOrCoverage, constantPixelShaderAllowed; public string[] texturesRequiredForDSVOnly; }
        [Serializable] sealed class Wall { public string schema; public bool passed; public Program sourceVS, sourcePS; public SavedMesh existingViewerMesh; public Window[] physicalConstantWindows; public PixelContract pixelContract; public State sourceState; }
        [Serializable] sealed class StagePrograms { public Program vertexProgram, pixelProgram; }
        [Serializable] sealed class Stage { public int @event, indexCount; public SavedMesh savedUnityMesh; public Window actualObjectCB; public StagePrograms originalVS; }
        [Serializable] sealed class StageManifest { public string schema; public bool passed; public Stage[] draws; }
        [Serializable] sealed class Opaque { public bool passed; public int @event; public Window[] physicalConstantWindows; }
        [Serializable] sealed class HullInputs { public float _OutlineWidth, _OutlineOffsetZ, _OutlineAverageNormal, _OutlineMaskEnable; }
        [Serializable] sealed class HullTexture { public TextureEnv currentTarget; public SourceProof sourcePayload; }
        [Serializable] sealed class Hull { public int sourceEvent, targetMaterialSlot; public string targetRendererName; public Program sourceVS, sourcePS; public HullInputs expectedTargetInputs; public HullTexture sourceMask; public Window physicalPSMaterial, physicalPSGlobals; }
        [Serializable] sealed class HullManifest { public string schema; public bool passed; public Hull[] draws; public SourceProof sourceMaterialDocument, sourceProgramLinks, sourcePayloadManifest; }
        sealed class Plan { public Camera camera; public Transform subject; public EndfieldNativeRimDepth depth; public Mesh wall; public Matrix4x4 wallMatrix; public EndfieldNativeOutlineEntry.ActorBinding[] actors; }

        /// <summary>Read-only validation for callers preparing a deployment.</summary>
        public static void Validate(EndfieldViewerCharacter entry) => Preflight(entry);

        public static EndfieldNativeOutlineEntry Configure(EndfieldViewerCharacter entry)
        {
            var plan = Preflight(entry);
            var existing = plan.camera.GetComponent<EndfieldNativeOutlineEntry>();
            Need(existing == null || existing.subject == null || existing.subject == plan.subject, "Do not replace another actor's Outline-entry owner.");
            var oldSubject = existing != null ? existing.subject : null;
            var oldDepth = existing != null ? existing.sourceDepth : null;
            var oldMesh = existing != null ? existing.wallMesh : null;
            var oldMatrix = existing != null ? existing.wallObjectToSource : Matrix4x4.identity;
            var oldActors = existing != null ? existing.actors : null;
            string oldEvidence = existing != null ? existing.sourceEvidence : null;
            bool oldEnabled = existing != null && existing.enabled, oldDirty = existing != null && EditorUtility.IsDirty(existing);
            bool cameraDirty = EditorUtility.IsDirty(plan.camera.gameObject);
            var prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(plan.camera.gameObject);
            var modifications = prefabRoot != null ? PrefabUtility.GetPropertyModifications(prefabRoot) : null;
            var component = existing;
            try
            {
                if (component == null) component = plan.camera.gameObject.AddComponent<EndfieldNativeOutlineEntry>();
                component.subject = plan.subject; component.sourceDepth = plan.depth;
                component.wallMesh = plan.wall; component.wallObjectToSource = plan.wallMatrix; component.actors = plan.actors;
                component.sourceEvidence = "Ardelia capture2 private Outline94-entry D32S8 continuation: source Wall88 with active original camera offset, "
                    + "Floor89 from frozen source54 geometry/matrix and original stencil Ref0/WriteMask32, then original actor Outline90..93. "
                    + "Continuation SHA256=" + ContinuationSHA256 + "; Wall88 SHA256=" + WallSHA256 + "; Actor SHA256=" + ActorSHA256
                    + ". Source58 sampling snapshot stays independent. Current no-TAA owned-camera/source-map adapter; installation is not GPU, source-pixel or full-frame acceptance.";
                component.enabled = true;
                EditorUtility.SetDirty(component);
                if (prefabRoot != null) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                EditorSceneManager.MarkSceneDirty(plan.camera.gameObject.scene);
                return component;
            }
            catch (Exception failure)
            {
                try
                {
                    if (existing == null && component != null) Object.DestroyImmediate(component);
                    else if (existing != null)
                    {
                        existing.subject = oldSubject; existing.sourceDepth = oldDepth; existing.wallMesh = oldMesh;
                        existing.wallObjectToSource = oldMatrix; existing.actors = oldActors; existing.sourceEvidence = oldEvidence; existing.enabled = oldEnabled;
                        if (oldDirty) EditorUtility.SetDirty(existing); else EditorUtility.ClearDirty(existing);
                    }
                    if (prefabRoot != null) PrefabUtility.SetPropertyModifications(prefabRoot, modifications);
                    if (cameraDirty) EditorUtility.SetDirty(plan.camera.gameObject); else EditorUtility.ClearDirty(plan.camera.gameObject);
                    // Preserve the scene dirty flag and any unrelated unsaved work.
                }
                catch (Exception rollback) { throw new AggregateException("Outline-entry installation and typed rollback failed.", failure, rollback); }
                throw;
            }
        }

        static Plan Preflight(EndfieldViewerCharacter entry)
        {
            Need(entry?.definition?.characterId == EndfieldArdeliaNativePreGB.CharacterId && entry.root != null && entry.controls?.previewCamera != null
                && entry.root.scene.IsValid() && entry.root.scene == entry.controls.previewCamera.gameObject.scene
                && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(entry.root) == FormalPrefab,
                "Require the connected canonical ArdeliaFormal actor and its own Viewer camera.");
            string continuationJson = Locked(ContinuationContract, ContinuationSHA256), actorJson = Locked(ActorContract, ActorSHA256), wallJson = Locked(WallContract, WallSHA256);
            string stageJson = Locked(EndfieldArdeliaNativeRimDepth.StageContract, EndfieldArdeliaNativeRimDepth.StageContractSHA256);
            string opaqueJson = Locked(EndfieldArdeliaOpaqueOutline.Contract, EndfieldArdeliaOpaqueOutline.ContractSHA256);
            string roleJson = Locked(EndfieldArdeliaNativeRoleReceiver.Contract, EndfieldArdeliaNativeRoleReceiver.ContractSHA256);
            string hullJson = Locked(EndfieldArdeliaNativeRimDepth.HullContract, EndfieldArdeliaNativeRimDepth.HullContractSHA256);
            Locked(EndfieldArdeliaNativeRimDepth.CopyContract, EndfieldArdeliaNativeRimDepth.CopyContractSHA256);
            var continuation = JsonUtility.FromJson<Continuation>(continuationJson);
            var actor = JsonUtility.FromJson<ActorManifest>(actorJson);
            var wall = JsonUtility.FromJson<Wall>(wallJson);
            var stages = JsonUtility.FromJson<StageManifest>(stageJson);
            var opaque = JsonUtility.FromJson<Opaque>(opaqueJson);
            var hulls = JsonUtility.FromJson<HullManifest>(hullJson);
            Need(continuation?.passed == true && continuation.schema == "endfield-ardelia-outline-final-dsv-continuation-source-v1"
                && continuation.outline90Through93Continuation?.Length == 4 && continuation.executionCounts?.unresolvedDSVWriteStateDraws == 0
                && continuation.executionCounts.exactStageWriterDraws == 2 && continuation.additionalStageWriters?.events?.SequenceEqual(new[] { 88, 89 }) == true
                && continuation.additionalStageWriters.distinctDepthWriter88 && continuation.additionalStageWriters.fullDSVContinuationAlsoNeeds89Stencil32
                && !continuation.additionalStageWriters.omit89ForReadMask16ConsumerCertified,
                "Require the completed source audit for all six original88..93 writers.");
            Need(actor?.passed == true && actor.schema == "endfield-ardelia-outline-prefix-saved-target-contract-v1" && actor.drawCount == 4 && actor.draws?.Length == 4
                && wall?.passed == true && wall.schema == "endfield-ardelia-wall88-depth-source-contract-v1"
                && wall.pixelContract?.noDiscard == true && wall.pixelContract.noCustomDepthOrCoverage && wall.pixelContract.constantPixelShaderAllowed
                && wall.pixelContract.texturesRequiredForDSVOnly?.Length == 0
                && stages?.passed == true && stages.draws?.Length == 2 && opaque?.passed == true && opaque.@event == 94,
                "Require the independent Wall88, four-actor, source-stage and Outline94 contracts.");
            Need(hulls?.passed == true && hulls.schema == "endfield-ardelia-depth-only-outline-source-v1" && hulls.draws?.Length == 3,
                "Require the complete installed original50..52 hull source contract.");
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            var hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            // Original inputs and existing asset bytes are locked recursively.
            // Saved-scene hashes and Runtime implementation observations are not
            // source inputs: current PPtrs/maps are checked through typed APIs.
            foreach (string json in new[] { continuationJson, actorJson, wallJson, stageJson, roleJson, opaqueJson }) CheckRecordedInputs(json, files, hashes);
            foreach (var p in new[] { hulls.sourceMaterialDocument, hulls.sourceProgramLinks, hulls.sourcePayloadManifest }) CheckProof(p, files, hashes);
            var expected = EndfieldArdeliaNativePreGB.Configure(entry, true);
            var camera = entry.controls.previewCamera; var subject = entry.root.transform;
            var normal = camera.GetComponent<EndfieldNativePreGB>(); var depth = camera.GetComponent<EndfieldNativeRimDepth>();
            var role = camera.GetComponent<EndfieldNativeRoleReceiver>(); var outline = camera.GetComponent<EndfieldNativeOpaqueOutline>();
            var shadow = camera.GetComponent<EndfieldCharacterShadow>();
            var frames = entry.root.GetComponentsInChildren<EndfieldPunctualPublisher>(true);
            // Configuration also runs while this character is deselected.
            // Validate authored enabled/ownership inputs without activating or
            // sampling the actor. Runtime publication still requires activity.
            Need(frames.Length == 1 && frames[0].enabled && normal != null && normal.enabled && normal.subject == subject && normal.bindings?.Length == 10
                && depth != null && depth.enabled && depth.subject == subject && depth.sourceFrame == frames[0] && depth.sourceToWorld.Equals(frames[0].sourceToWorld)
                && depth.hulls?.Length == 3 && depth.stage?.Length == 2 && depth.forwardHairRimForDiagnostics == 0
                && role != null && role.enabled && role.subject == subject && role.sourceFrame == frames[0] && role.sourceToWorld.Equals(depth.sourceToWorld) && role.inputsForDiagnostics == 0
                && role.sourceEvidence != null && role.sourceEvidence.Contains(EndfieldArdeliaNativeRoleReceiver.ContractSHA256)
                && shadow != null && shadow.enabled && shadow.subject == subject && shadow.punctualPublisher == frames[0]
                && outline != null && outline.enabled && outline.subject == subject && outline.sourceProgram == EndfieldNativeOpaqueOutline.Program,
                "Require the existing source PreGB/RimDepth/Role/Shadow/opaque Outline inputs on this camera and actor.");
            Need(depth.sourceEvidence != null && depth.sourceEvidence.Contains(EndfieldArdeliaNativeRimDepth.HullContractSHA256)
                && depth.sourceEvidence.Contains(EndfieldArdeliaNativeRimDepth.StageContractSHA256) && depth.sourceEvidence.Contains(EndfieldArdeliaNativeRimDepth.CopyContractSHA256),
                "Installed source40..58 depth evidence differs.");
            Matrix4x4 sourceMap = ParseMatrix(ExtractValue(ExtractValue(ExtractValue(stageJson, "sourceToPreview"), "punctualPublisher"), "sourceToPreview"));
            Need(Rigid(sourceMap) && depth.sourceToWorld.Equals(sourceMap), "Current source coordinate map differs from the original-stage contract.");
            var shadowSerialized = new SerializedObject(shadow);
            Need(ReadSerializedMatrix(shadowSerialized.FindProperty("capturedSourceToWorld")).Equals(sourceMap) && !string.IsNullOrWhiteSpace(shadow.capturedRoleEvidence),
                "Existing shadow inputs have a different source map/evidence.");
            for (int i = 0; i < 10; i++)
            {
                var a = normal.bindings[i]; var b = expected.Bindings[i];
                Need(a != null && b != null && a.sourceEvent == 40 + i && a.sourceEvent == b.sourceEvent && a.renderer == b.renderer && a.material == b.material
                    && a.materialSlot == b.materialSlot && a.sourceProgram == b.sourceProgram && a.normalMode == b.normalMode && a.clipMode == b.clipMode
                    && a.cull == b.cull && a.stencilRef == b.stencilRef && a.stencilReadMask == b.stencilReadMask && a.stencilWriteMask == b.stencilWriteMask
                    && a.stencilCompare == b.stencilCompare && a.packedOwner == 258, "Installed source PreGB/owner258 binding changed at " + (40 + i));
            }
            for (int i = 0; i < 3; i++)
            {
                var h = depth.hulls[i]; var n = normal.bindings[i + 7];
                Need(h != null && h.sourceEvent == 50 + i && h.renderer == n.renderer && h.material == n.material && h.materialSlot == n.materialSlot
                    && !string.IsNullOrWhiteSpace(h.sourceProgram), "Installed source50..52 hull binding changed.");
                CheckHullGeometry(h, hulls.draws[i], files, hashes);
            }
            foreach (string pass in new[] { "EndfieldNativeRimDepthHull", "EndfieldNativeRimDepthSphere", "EndfieldNativeRimDepthFloor", "EndfieldNativeRimDepthCopy" }) RequirePass(depth.hulls[0].material, pass);
            for (int i = 0; i < 2; i++)
            {
                var s = stages.draws[i]; var current = depth.stage[i];
                Need(s.@event == 53 + i && current != null && current.sourceEvent == s.@event
                    && current.mesh == CheckMesh(s.savedUnityMesh, i == 0 ? 509 : 4, s.indexCount, files, hashes)
                    && current.sourceObjectToWorld.Equals(MatrixFromColumns(CheckWindow(s.actualObjectCB, files, hashes)))
                    && current.sourceProgram == Identity(s.originalVS.vertexProgram, s.originalVS.pixelProgram), "Installed original stage53/54 mesh/matrix/program differs.");
                CheckProgram(s.originalVS.vertexProgram, files, hashes); CheckProgram(s.originalVS.pixelProgram, files, hashes);
            }
            var floor = continuation.additionalStageWriters.floor54To89;
            Need(floor != null && floor.beforeEvent == 54 && floor.afterEvent == 89 && floor.sameOriginalVSProgram && floor.exactPositionAndIndexBytes
                && floor.physicalPositionOperandComparisons?.Length == 3 && floor.physicalPositionOperandComparisons.All(x => x.exact), "Source89 must retain the actual frozen54 geometry/matrix.");
            foreach (var pair in floor.physicalPositionOperandComparisons) { CheckWindow(pair.before, files, hashes); CheckWindow(pair.after, files, hashes); }
            // Source89 differs from54 specifically in its stencil bit32 write.
            CheckState(continuation.actualRasterExecutions.Single(x => x.@event == 89).sourceState.resolvedSourceState, 1, 4, 2, 0, 255, 32, 0, 2, 0, 0, 8);
            CheckFog(outline, opaque, sourceMap, files, hashes);
            Need(outline.sourceRenderer == normal.bindings[7].renderer && outline.sourceMaterial == normal.bindings[7].material && outline.materialSlot == normal.bindings[7].materialSlot,
                "Opaque94 does not use the original Hair01 renderer/material slot.");
            var actorBindings = new EndfieldNativeOutlineEntry.ActorBinding[4];
            for (int i = 0; i < 4; i++)
            {
                var item = actor.draws[i]; var original = continuation.outline90Through93Continuation[i]; var binding = normal.bindings[i + 2];
                Need(item.@event == 90 + i && original.@event == item.@event && item.rendererName == RendererNames[i] && item.materialSlot == 0
                    && item.materialGUID == MaterialGUIDs[i] && original.geometry?.matchingPreGBEvent == 42 + i
                    && item.sourceVertexProgram?.runtimeHash == VertexPrograms[i] && item.sourcePixelProgram == PixelPrograms[i]
                    && original.vertexProgram == VertexPrograms[i] && original.pixelProgram == PixelPrograms[i], "Original actor prefix identity/order changed.");
                CheckProgram(item.sourceVertexProgram, files, hashes);
                CheckState(item.resolvedSourceState, 1, 2, 1, 36, 255, 255, 0, 2, 0, 0, 8);
                var renderer = binding.renderer; var material = binding.material;
                Need(renderer != null && renderer.name == item.rendererName && renderer.enabled && renderer.gameObject.activeSelf && renderer.transform.IsChildOf(subject)
                    && renderer.sharedMesh != null && renderer.sharedMesh.subMeshCount > 0 && renderer.sharedMesh.GetIndexCount(0) == item.indexCount
                    && binding.materialSlot == item.materialSlot && renderer.sharedMaterials[item.materialSlot] == material
                    && material != null && material.shader != null && material.shader.name == CharacterShader
                    && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(material)) == item.materialGUID,
                    "Current actor renderer/material/mesh/GUID differs at " + item.@event);
                RequirePass(material, "EndfieldNativeOutlineEntryActor");
                var inputs = new[] { item.outlineInputs._OutlineWidth, item.outlineInputs._OutlineOffsetZ, item.outlineInputs._OutlineAverageNormal, item.outlineInputs._OutlineMaskEnable };
                byte[] cb = CheckWindow(item.physicalVSConstantWindow, files, hashes); int offset = (i < 2 ? 14 : 12) * 16;
                float[] sourceValues = { BitConverter.ToSingle(cb, offset), BitConverter.ToSingle(cb, offset + 4), BitConverter.ToSingle(cb, offset + 16), i == 1 || i == 3 ? 1 : 0 };
                var whole = new MaterialPropertyBlock(); var part = new MaterialPropertyBlock(); renderer.GetPropertyBlock(whole); renderer.GetPropertyBlock(part, item.materialSlot);
                for (int k = 0; k < inputs.Length; k++)
                {
                    var value = inputs[k]; int id = Shader.PropertyToID(ScalarNames[k]);
                    Need(value != null && value.float32Identical && Bits(value.source) == value.sourceFloat32Bits && Bits(value.target) == value.targetFloat32Bits
                        && Bits(sourceValues[k]) == Bits(value.source) && material.HasProperty(id) && Bits(material.GetFloat(id)) == Bits(value.source)
                        && FloatOverride(whole, id, value.source) && FloatOverride(part, id, value.source), "Actor Outline scalar/MPB changed: " + item.@event + "/" + ScalarNames[k]);
                }
                var st = new Vector4(1, 1, 0, 0); int stId = Shader.PropertyToID("_BaseMap_ST");
                Need(item.baseMapSTFloat32Identical && item.targetBaseMap?.st?.SequenceEqual(new[] { 1f, 1f, 0f, 0f }) == true
                    && Enumerable.Range(0, 4).All(k => BitConverter.ToSingle(cb, 160 + k * 4) == st[k])
                    && material.GetTextureScale("_BaseMap").Equals(Vector2.one) && material.GetTextureOffset("_BaseMap").Equals(Vector2.zero)
                    && VectorOverride(whole, stId, st) && VectorOverride(part, stId, st), "Actor BaseMap_ST/MPB differs from original mask UV.");
                Texture2D mask = null;
                if (sourceValues[3] == 1)
                {
                    mask = CheckMask(material, item.maskContract, files, hashes); int maskId = Shader.PropertyToID("_OutlineMask");
                    Need(TextureOverride(whole, maskId, mask) && TextureOverride(part, maskId, mask), "Actor mask MPB differs from original texture.");
                }
                actorBindings[i] = new EndfieldNativeOutlineEntry.ActorBinding { sourceEvent = item.@event, renderer = renderer, material = material,
                    materialSlot = item.materialSlot, sourceVertexProgram = VertexPrograms[i], sourcePixelProgram = PixelPrograms[i], outlineMask = mask };
            }
            foreach (string pass in new[] { "EndfieldNativeOutlineEntryWall", "EndfieldNativeOutlineEntryFloor", "EndfieldNativeRimDepthCopy" }) RequirePass(actorBindings[0].material, pass);
            CheckProgram(wall.sourceVS, files, hashes); CheckProgram(wall.sourcePS, files, hashes);
            CheckState(wall.sourceState, 1, 4, 1, 0, 255, 255, 0, 0, 0, 0, 8);
            var wallMesh = CheckMesh(wall.existingViewerMesh, 1028, 5400, files, hashes);
            Need(wall.existingViewerMesh.guid == "6efdfd9ff74d78e45ac7e5b378dd0fa9" && wall.physicalConstantWindows?.Length == 6, "Original wall mesh/CB contract changed.");
            Need(wall.physicalConstantWindows.All(w => HasProof(w.copiedWindow)), "Wall88 requires all six frozen copied-window proofs.");
            var wallWindows = wall.physicalConstantWindows.ToDictionary(w => w.stage + w.slot, w => CheckWindow(w, files, hashes));
            Need(BitConverter.ToUInt32(wallWindows["VS3"], 4 * 16 + 12) == 0 && BitConverter.ToSingle(wallWindows["VS0"], 16) == 0
                && BitConverter.ToSingle(wallWindows["VS4"], 52) == 0 && BitConverter.ToSingle(wallWindows["VS4"], 18 * 16) == 0
                && BitConverter.ToSingle(wallWindows["VS4"], 18 * 16 + 4) == 0 && wallWindows["VS4"].SequenceEqual(wallWindows["PS3"]),
                "Original Wall88 static/camera-offset/screen-warp/material gates changed.");
            var currentEntry = camera.GetComponent<EndfieldNativeOutlineEntry>();
            Need(currentEntry == null || (currentEntry.subject == null || currentEntry.subject == subject)
                && !currentEntry.previewRasterDepthForDiagnostics && currentEntry.omitSourceEventForDiagnostics == 0, "Existing entry belongs to another actor or has a transient diagnostic override.");
            return new Plan { camera = camera, subject = subject, depth = depth, wall = wallMesh, wallMatrix = MatrixFromColumns(wallWindows["VS3"]), actors = actorBindings };
        }

        static void CheckFog(EndfieldNativeOpaqueOutline outline, Opaque source, Matrix4x4 map, Dictionary<string, byte[]> files, Dictionary<string, string> hashes)
        {
            var globals = source.physicalConstantWindows.Single(w => w.slot == 1); byte[] raw = CheckWindow(globals, files, hashes);
            var serialized = new SerializedObject(outline); var fog = serialized.FindProperty("capturedFog");
            var sourceMap = serialized.FindProperty("sourceToWorld"); var evidence = serialized.FindProperty("sourceFogEvidence");
            Need(fog != null && fog.isArray && fog.arraySize == 17 && sourceMap != null && ReadSerializedMatrix(sourceMap).Equals(map)
                && evidence != null && evidence.stringValue.Contains(globals.windowSHA256), "Existing opaque fog adapter has different ownership/evidence.");
            for (int row = 0; row < 17; row++)
            {
                var expected = new Vector4(); for (int c = 0; c < 4; c++) expected[c] = BitConverter.ToSingle(raw, (71 + row) * 16 + c * 4);
                Need(fog.GetArrayElementAtIndex(row).vector4Value.Equals(expected), "Existing opaque fog rows differ from original94 globals.");
            }
            Need(fog.GetArrayElementAtIndex(12).vector4Value.z == 0, "The installed source no-volume fog branch changed.");
        }
        static void CheckHullGeometry(EndfieldNativeRimDepth.HullBinding current, Hull source, Dictionary<string, byte[]> files, Dictionary<string, string> hashes)
        {
            Need(source != null && source.sourceEvent == current.sourceEvent && source.targetMaterialSlot == current.materialSlot
                && source.targetRendererName == current.renderer.name && source.expectedTargetInputs != null
                && current.sourceProgram == Identity(source.sourceVS, source.sourcePS), "Installed hull source identity differs.");
            CheckProgram(source.sourceVS, files, hashes); CheckProgram(source.sourcePS, files, hashes);
            CheckWindow(source.physicalPSMaterial, files, hashes); CheckWindow(source.physicalPSGlobals, files, hashes);
            var v = source.expectedTargetInputs; float[] values = { v._OutlineWidth, v._OutlineOffsetZ, v._OutlineAverageNormal, v._OutlineMaskEnable };
            var whole = new MaterialPropertyBlock(); var part = new MaterialPropertyBlock(); current.renderer.GetPropertyBlock(whole); current.renderer.GetPropertyBlock(part, current.materialSlot);
            for (int i = 0; i < ScalarNames.Length; i++)
            {
                int id = Shader.PropertyToID(ScalarNames[i]);
                Need(current.material.HasProperty(id) && Bits(current.material.GetFloat(id)) == Bits(values[i])
                    && FloatOverride(whole, id, values[i]) && FloatOverride(part, id, values[i]), "Installed source hull geometry/MPB changed: " + ScalarNames[i]);
            }
            var st = new Vector4(1, 1, 0, 0); int stId = Shader.PropertyToID("_BaseMap_ST");
            Need(current.material.GetTextureScale("_BaseMap").Equals(Vector2.one) && current.material.GetTextureOffset("_BaseMap").Equals(Vector2.zero)
                && VectorOverride(whole, stId, st) && VectorOverride(part, stId, st), "Installed source hull BaseMap_ST/MPB differs from the frozen identity transform.");
            if (v._OutlineMaskEnable == 1)
            {
                Need(source.sourceMask?.currentTarget != null && !string.IsNullOrWhiteSpace(source.sourceMask.currentTarget.guid), "Source hull mask identity is missing.");
                byte[] raw = CheckProof(source.sourceMask.sourcePayload, files, hashes); var mask = current.material.GetTexture("_OutlineMask") as Texture2D;
                int id = Shader.PropertyToID("_OutlineMask");
                Need(mask != null && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mask)) == source.sourceMask.currentTarget.guid
                    && Hash(mask.GetRawTextureData()) == Hash(raw) && TextureOverride(whole, id, mask) && TextureOverride(part, id, mask), "Installed source hull mask/MPB changed.");
            }
        }
        static Texture2D CheckMask(Material material, Mask source, Dictionary<string, byte[]> files, Dictionary<string, string> hashes)
        {
            Need(source != null && source.targetFullCompressedBytesEqualSource && source.targetTextureSettings != null, "Missing actor source mask proof.");
            CheckProof(source.targetAsset, files, hashes); CheckProof(source.targetMeta, files, hashes); byte[] expected = CheckProof(source.sourcePayload, files, hashes);
            var texture = material.GetTexture("_OutlineMask") as Texture2D; var fields = source.targetTextureSettings;
            Need(texture != null && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(texture)) == source.targetGUID
                && texture.width == fields.m_Width && texture.height == fields.m_Height && texture.mipmapCount == fields.m_MipCount
                && texture.format == (TextureFormat)(int)fields.m_TextureFormat && !GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat)
                && fields.m_ColorSpace == 0 && Hash(texture.GetRawTextureData()) == Hash(expected), "Current actor mask GUID/format/mips/full compressed bytes changed.");
            return texture;
        }
        static Mesh CheckMesh(SavedMesh source, int vertices, int indices, Dictionary<string, byte[]> files, Dictionary<string, string> hashes)
        {
            Need(source != null && source.exactAllPositionBits && source.exactAllIndexBits && source.vertexCount == vertices, "Missing original source mesh proof.");
            CheckProof(source.asset, files, hashes); CheckProof(source.meta, files, hashes); CheckProof(source.copiedSourceMesh, files, hashes);
            string path = AssetPath(source.asset.path); var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            Need(mesh != null && AssetDatabase.AssetPathToGUID(path) == source.guid && mesh.vertexCount == vertices && mesh.subMeshCount == 1
                && mesh.GetIndexCount(0) == indices && mesh.indexFormat == IndexFormat.UInt16 && mesh.GetBaseVertex(0) == 0 && mesh.GetTopology(0) == MeshTopology.Triangles,
                "Current stage Mesh GUID/layout changed.");
            float[] xyz = mesh.vertices.SelectMany(p => new[] { p.x, p.y, p.z }).ToArray(); var position = new byte[xyz.Length * 4]; Buffer.BlockCopy(xyz, 0, position, 0, position.Length);
            ushort[] index = mesh.GetIndices(0, false).Select(i => checked((ushort)i)).ToArray(); var indexBytes = new byte[index.Length * 2]; Buffer.BlockCopy(index, 0, indexBytes, 0, indexBytes.Length);
            Need(Hash(position) == source.positionFloat32SHA256 && Hash(indexBytes) == source.indexUInt16SHA256, "Current stage mesh differs from original position/index bits.");
            return mesh;
        }
        static void CheckState(State s, int zw, int zt, int cull, int reference, int read, int write, int a2c, int pass, int fail, int zfail, int compare)
        {
            Need(s != null && s.stencilOp != null && s.zWrite.value == zw && s.zTest.value == zt && s.culling.value == cull
                && s.stencilRef.value == reference && s.stencilReadMask.value == read && s.stencilWriteMask.value == write && s.alphaToMask.value == a2c
                && s.stencilOp.pass.value == pass && s.stencilOp.fail.value == fail && s.stencilOp.zFail.value == zfail && s.stencilOp.comp.value == compare,
                "Original depth/stencil/cull/A2C state changed.");
        }
        static bool FloatOverride(MaterialPropertyBlock b, int id, float value) => !b.HasProperty(id) || b.HasFloat(id) && Bits(b.GetFloat(id)) == Bits(value);
        static bool VectorOverride(MaterialPropertyBlock b, int id, Vector4 value) => !b.HasProperty(id) || b.HasVector(id) && b.GetVector(id).Equals(value);
        static bool TextureOverride(MaterialPropertyBlock b, int id, Texture value) => !b.HasProperty(id) || b.HasTexture(id) && b.GetTexture(id) == value;
        static void RequirePass(Material material, string pass) => Need(material.FindPass(pass) >= 0 && material.GetShaderPassEnabled(pass), "Required original entry pass is missing: " + pass);
        static byte[] CheckWindow(Window w, Dictionary<string, byte[]> files, Dictionary<string, string> hashes)
        {
            Need(w != null && w.offsetBytes >= 0 && w.lengthBytes > 0, "Missing physical source window."); byte[] pool = CheckProof(w.pool, files, hashes);
            Need(w.offsetBytes <= pool.Length - w.lengthBytes, "Source CB window exceeds pool."); var raw = new byte[w.lengthBytes]; Buffer.BlockCopy(pool, w.offsetBytes, raw, 0, raw.Length);
            Need(Hash(raw) == w.windowSHA256, "Physical source CB window changed.");
            // JsonUtility may create an empty inline class for an absent JSON
            // field. Original Hull/Stage windows have no copiedWindow; Wall88
            // requires it explicitly above before reaching this common reader.
            if (HasProof(w.copiedWindow)) Need(CheckProof(w.copiedWindow, files, hashes).SequenceEqual(raw), "Copied source window differs from original bytes."); return raw;
        }
        static void CheckProgram(Program p, Dictionary<string, byte[]> files, Dictionary<string, string> hashes)
        {
            Need(p != null && !string.IsNullOrWhiteSpace(p.runtimeHash), "Missing original program."); byte[] raw = CheckProof(ProgramProof(p), files, hashes); ulong fnv = 0;
            foreach (byte b in raw) fnv = unchecked(fnv * 0x100000001b3UL) ^ b;
            Need(fnv.ToString("x16", CultureInfo.InvariantCulture) == p.runtimeHash, "Original DXBC SHA/FNV association differs.");
        }
        static void CheckRecordedInputs(string json, Dictionary<string, byte[]> files, Dictionary<string, string> hashes)
        {
            foreach (string item in JsonObjects(json))
            {
                if (!Regex.IsMatch(item, "\\\"path\\\"\\s*:") || !Regex.IsMatch(item, "\\\"sha256\\\"\\s*:") || !Regex.IsMatch(item, "\\\"bytes\\\"\\s*:")) continue;
                var p = JsonUtility.FromJson<SourceProof>(item); if (p == null || string.IsNullOrWhiteSpace(p.path) || string.IsNullOrWhiteSpace(p.sha256)) continue;
                string path = p.path.Replace('\\', '/');
                if (path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) || path.IndexOf("/ZMD_URP/Runtime/", StringComparison.OrdinalIgnoreCase) >= 0
                    || path.IndexOf("/ZMD_viewer/Tests~/Editor/", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                CheckProof(p, files, hashes);
            }
        }
        static byte[] CheckProof(SourceProof p, Dictionary<string, byte[]> files, Dictionary<string, string> hashes)
        {
            Need(p != null && !string.IsNullOrWhiteSpace(p.path) && !string.IsNullOrWhiteSpace(p.sha256), "Missing source proof.");
            string path = Path.GetFullPath(string.IsNullOrWhiteSpace(p.resolvedPath) ? p.path : p.resolvedPath); string expected = p.sha256.ToLowerInvariant();
            if (files.TryGetValue(path, out byte[] cached)) { Need(hashes[path] == expected && cached.LongLength == p.bytes, "Conflicting source proof: " + path); return cached; }
            byte[] raw = File.ReadAllBytes(path); Need(raw.LongLength == p.bytes && Hash(raw) == expected, "Source input proof changed: " + path); files.Add(path, raw); hashes.Add(path, expected); return raw;
        }
        static string Locked(string relative, string expected)
        { byte[] raw = File.ReadAllBytes(Path.Combine(Directory.GetParent(Application.dataPath).FullName, relative)); Need(Hash(raw) == expected, "Frozen source contract changed: " + relative); return Encoding.UTF8.GetString(raw).TrimStart('\uFEFF'); }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", "").ToLowerInvariant(); }
        static string Bits(float value) => BitConverter.ToUInt32(BitConverter.GetBytes(value), 0).ToString("x8", CultureInfo.InvariantCulture);
        static bool HasProof(SourceProof proof) => proof != null && !string.IsNullOrWhiteSpace(proof.path);
        static SourceProof ProgramProof(Program program) => HasProof(program.source) ? program.source : program.original;
        static string Identity(Program vertex, Program pixel) => "VS" + vertex.runtimeHash + "/PS" + pixel.runtimeHash + "; PS DXBC " + ProgramProof(pixel).sha256;
        static Matrix4x4 MatrixFromColumns(byte[] raw)
        { Need(raw != null && raw.Length >= 64, "Source object matrix CB is missing."); var m = new Matrix4x4(); for (int i = 0; i < 16; i++) m[i] = BitConverter.ToSingle(raw, i * 4); Need(Affine(m), "Source CB matrix is not finite affine."); return m; }
        static Matrix4x4 ReadSerializedMatrix(SerializedProperty property)
        {
            Need(property != null, "Existing serialized source matrix is missing."); var matrix = new Matrix4x4();
            for (int row = 0; row < 4; row++) for (int column = 0; column < 4; column++)
            {
                var value = property.FindPropertyRelative("e" + row.ToString(CultureInfo.InvariantCulture) + column.ToString(CultureInfo.InvariantCulture));
                Need(value != null && value.propertyType == SerializedPropertyType.Float, "Existing serialized source matrix component is missing."); matrix[row, column] = value.floatValue;
            }
            Need(Affine(matrix), "Existing serialized source matrix is not finite affine."); return matrix;
        }
        static bool Affine(Matrix4x4 m)
        { for (int i = 0; i < 16; i++) if (float.IsNaN(m[i]) || float.IsInfinity(m[i])) return false; return m.m30 == 0 && m.m31 == 0 && m.m32 == 0 && m.m33 == 1; }
        static bool Rigid(Matrix4x4 m)
        { Vector3 x = m.GetColumn(0), y = m.GetColumn(1), z = m.GetColumn(2); return Affine(m) && Mathf.Abs(x.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(y.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(z.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(Vector3.Dot(x, y)) < 1e-4f && Mathf.Abs(Vector3.Dot(y, z)) < 1e-4f && Mathf.Abs(Vector3.Dot(z, x)) < 1e-4f && Mathf.Abs(Vector3.Dot(Vector3.Cross(x, y), z) - 1) < 1e-4f; }
        static Matrix4x4 ParseMatrix(string json)
        { float[] v = Regex.Matches(json, @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?").Cast<Match>().Select(m => float.Parse(m.Value, CultureInfo.InvariantCulture)).ToArray(); Need(v.Length == 16, "Expected16 source map components."); var r = new Matrix4x4(); for (int row = 0; row < 4; row++) for (int column = 0; column < 4; column++) r[row, column] = v[row * 4 + column]; Need(Affine(r), "Invalid source map."); return r; }
        static string AssetPath(string absolute)
        { string root = Directory.GetParent(Application.dataPath).FullName.Replace('\\', '/') + "/"; string path = Path.GetFullPath(absolute).Replace('\\', '/'); Need(path.StartsWith(root + "Assets/", StringComparison.OrdinalIgnoreCase), "Expected an existing canonical project asset."); return path.Substring(root.Length); }
        static IEnumerable<string> JsonObjects(string json)
        {
            var stack = new Stack<int>(); bool text = false, escape = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i]; if (text) { if (escape) escape = false; else if (c == '\\') escape = true; else if (c == '"') text = false; continue; }
                if (c == '"') text = true; else if (c == '{') stack.Push(i); else if (c == '}') { Need(stack.Count > 0, "Unbalanced source JSON."); int start = stack.Pop(); string item = json.Substring(start, i - start + 1); if (item.IndexOf('{', 1) < 0) yield return item; }
            }
            Need(stack.Count == 0 && !text, "Unbalanced source JSON.");
        }
        static string ExtractValue(string json, string key)
        {
            var match = Regex.Match(json, "\\\"" + Regex.Escape(key) + "\\\"\\s*:\\s*"); Need(match.Success, "Missing source JSON field: " + key);
            int start = match.Index + match.Length; Need(start < json.Length && (json[start] == '{' || json[start] == '['), "Expected source JSON object/array.");
            char open = json[start], close = open == '{' ? '}' : ']'; int depth = 0; bool text = false, escape = false;
            for (int i = start; i < json.Length; i++) { char c = json[i]; if (text) { if (escape) escape = false; else if (c == '\\') escape = true; else if (c == '"') text = false; continue; } if (c == '"') text = true; else if (c == open) depth++; else if (c == close && --depth == 0) return json.Substring(start, i - start + 1); }
            throw new InvalidOperationException("Unbalanced source JSON: " + key);
        }
        static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
