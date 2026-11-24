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
    /// <summary>Installs the frozen Ardelia50..54 depth inputs only after a
    /// read-only source/material/mesh preflight. No selection, rendering, saving,
    /// material writes, mesh creation or actor-prefab changes. Installation is
    /// not GPU acceptance or a claim of the original source frame.</summary>
    public static class EndfieldArdeliaNativeRimDepth
    {
        public const string HullContract = "TestResults/ArdeliaFurSource/depth-only-outline-source-contract.json";
        public const string HullContractSHA256 = "8cf37389b1c48626a83b3b18e47736f32332c12e260e377dfb4f9127e2bfa873";
        public const string StageContract = "TestResults/ArdeliaFurSource/StageDepth/stage53-54-depth-asset-contract.json";
        public const string StageContractSHA256 = "642c31672f942115409ae1dbe8c00b20f3b4d5b0ecb15223f5c0cfdb9ded8dfe";
        public const string CopyContract = "TestResults/ArdeliaFurSource/outline-scene-depth-copy-source-audit.json";
        public const string CopyContractSHA256 = "b12b74701e9a8afd4d0459db4d696a6740670f4a6ce06a39cba4e99bbef2df8c";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string Prefab = "Assets/EndfieldLocal/Ardelia/ArdeliaFormal.prefab";
        static readonly string[] HullNames = { "S_actor_ardelia_hair_01_lod0", "S_actor_ardelia_cloth_02_lod0", "S_actor_ardelia_cloth_03_lod0" };
        static readonly string[] MaterialGUIDs = { "890313970b6012f4a8d4f17efdf9c121", "3d9d283765130ac49971c306d3295fe2", "5302624bdbfc41246b8e2f37da33361b" };
        static readonly string[] MeshGUIDs = { "4cd4b50f6e82fad42a3f62eea4736ebe", "dc88aa34cedc6734a898e8a4ce1bdfc1" };
        static readonly string[] GeometryProperties = { "_OutlineWidth", "_OutlineOffsetZ", "_OutlineAverageNormal", "_OutlineMaskEnable" };
        [Serializable] sealed class Proof { public string path, resolvedPath, sha256; public long bytes; }
        [Serializable] sealed class Program { public string runtimeHash; public Proof source; }
        [Serializable] sealed class Window { public int offsetBytes, lengthBytes; public string windowSHA256; public Proof pool; }
        [Serializable] sealed class Inputs
        {
            public float _OutlineWidth, _OutlineOffsetZ, _OutlineAverageNormal, _OutlineMaskEnable,
                _AlphaClip, _Cutoff, _HairDrawUnderBrow, _HairBrowMaskThreshold, _MaterialType, _PreZStencilRefOption;
        }
        [Serializable] sealed class Slot { public string guid; public float[] scale, offset; }
        [Serializable] sealed class Fields { public int m_Width, m_Height, m_TextureFormat, m_MipCount, m_ColorSpace, m_MipsStripped, m_IgnoreMipmapLimit; }
        [Serializable] sealed class Compressed { public Proof asset, meta; public string GUID, payloadSHA256; public int payloadBytes; public Fields fields; }
        [Serializable] sealed class TextureContract { public string sourceSlot, currentTargetSlot; public Slot currentTarget; public Proof sourcePayload; public Compressed currentCompressedAsset; }
        [Serializable] sealed class Parameter { public string name; public int byteOffset; public float[] float32; }
        [Serializable] sealed class Hull
        {
            public int sourceEvent, targetMaterialSlot, exactIndicesMatchPreGBEvent;
            public string sourceMaterial, targetRendererName, targetMaterialGUID;
            public Program sourceVS, sourcePS;
            public Inputs expectedTargetInputs, currentTargetInputs;
            public Window physicalPSMaterial, physicalPSGlobals;
            public TextureContract sourceMask, sourceClipTexture;
            public Parameter[] consumedMaterialParameters;
        }
        [Serializable] sealed class HullManifest { public string schema; public bool passed; public Hull[] draws; public Proof sourceMaterialDocument, sourceProgramLinks, sourcePayloadManifest; }
        [Serializable] sealed class SavedMesh
        {
            public Proof asset, meta, copiedSourceMesh;
            public string guid, positionFloat32SHA256, indexUInt16SHA256;
            public int vertexCount;
            public bool exactAllPositionBits, exactAllIndexBits;
        }
        [Serializable] sealed class Original { public Program vertexProgram, pixelProgram; public bool noTextureAlphaClip, noCustomDepthOutput, shaderBytecodeIdentityVerified; }
        [Serializable] sealed class Stage
        {
            public int @event, indexCount;
            public string name;
            public SavedMesh savedUnityMesh;
            public Proof sourceMeshJson;
            public Window actualObjectCB, actualCameraCB, actualGlobalsCB;
            public Original originalVS;
        }
        [Serializable] sealed class ActorWindow { public int byteOffset, byteLength; public string windowSHA256; public Proof physicalPool; }
        [Serializable] sealed class SourceMap { public Proof lightingSourceAudit; public ActorWindow capturedActorWindow; }
        [Serializable] sealed class StageManifest { public string schema; public bool passed, existingAssetsOnly, newMeshAssetsCreated; public Stage[] draws; public SourceMap sourceToPreview; }
        [Serializable] sealed class CopyPrograms { public Program vertex, pixel; public Proof serializedSource, reflectionLinks; }
        [Serializable] sealed class Blit { public int @event; public Window pixelCB, vertexCB; }
        [Serializable] sealed class CameraWindows { public int @event; public Window transform, globals; }
        [Serializable] sealed class CameraPacket { public bool allSixPhysicalCameraWindowsByteExact; public CameraWindows[] windows; }
        [Serializable] sealed class CopyManifest
        {
            public string schema;
            public bool passed, complete55Through58HasNoDSVWrite, destinationHasOneProducer58AndNoLaterWrite;
            public CopyPrograms blitProgram;
            public Blit[] blits56Through58;
            public CameraPacket camera;
        }
        sealed class Plan
        {
            public Camera camera;
            public Transform subject;
            public EndfieldPunctualPublisher sourceFrame;
            public Matrix4x4 sourceToWorld;
            public EndfieldNativeRimDepth.HullBinding[] hulls;
            public EndfieldNativeRimDepth.StageBinding[] stage;
        }

        public static EndfieldNativeRimDepth Configure(EndfieldViewerCharacter entry)
        {
            var plan = Preflight(entry); // Nothing below runs until every source/asset guard passes.
            var existing = plan.camera.GetComponent<EndfieldNativeRimDepth>();
            Require(existing == null || existing.subject == null || existing.subject == plan.subject,
                "Do not replace another actor's source depth owner.");
            var oldSubject = existing != null ? existing.subject : null;
            var oldFrame = existing != null ? existing.sourceFrame : null;
            var oldMap = existing != null ? existing.sourceToWorld : Matrix4x4.identity;
            var oldHulls = existing != null ? existing.hulls : null;
            var oldStage = existing != null ? existing.stage : null;
            var oldEvidence = existing != null ? existing.sourceEvidence : null;
            bool oldEnabled = existing != null && existing.enabled;
            bool oldDirty = existing != null && EditorUtility.IsDirty(existing);
            bool cameraDirty = EditorUtility.IsDirty(plan.camera.gameObject);
            var prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(plan.camera.gameObject);
            var modifications = prefabRoot != null ? PrefabUtility.GetPropertyModifications(prefabRoot) : null;
            var component = existing;
            try
            {
                if (component == null) component = plan.camera.gameObject.AddComponent<EndfieldNativeRimDepth>();
                component.subject = plan.subject; component.sourceFrame = plan.sourceFrame;
                component.sourceToWorld = plan.sourceToWorld; component.hulls = plan.hulls; component.stage = plan.stage;
                component.sourceEvidence = "Ardelia capture2 source40..49 D32S8 continuation: original hull50..52, SphereOutside53, CharFloorEffect54 and PointClamp raw-depth copy58. "
                    + "Hull SHA256=" + HullContractSHA256 + "; Stage SHA256=" + StageContractSHA256 + "; Copy SHA256=" + CopyContractSHA256
                    + ". Current no-TAA owned-camera raster adapter; original viewport values/pixels/full frame remain outside installation acceptance.";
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
                        existing.subject = oldSubject; existing.sourceFrame = oldFrame; existing.sourceToWorld = oldMap;
                        existing.hulls = oldHulls; existing.stage = oldStage; existing.sourceEvidence = oldEvidence; existing.enabled = oldEnabled;
                        if (oldDirty) EditorUtility.SetDirty(existing); else EditorUtility.ClearDirty(existing);
                    }
                    if (prefabRoot != null) PrefabUtility.SetPropertyModifications(prefabRoot, modifications);
                    if (cameraDirty) EditorUtility.SetDirty(plan.camera.gameObject); else EditorUtility.ClearDirty(plan.camera.gameObject);
                    // Never clear the scene dirty flag or overwrite unrelated unsaved work.
                }
                catch (Exception rollback) { throw new AggregateException("Native Rim-depth installation and typed rollback failed.", failure, rollback); }
                throw;
            }
        }

        static Plan Preflight(EndfieldViewerCharacter entry)
        {
            Require(entry?.definition?.characterId == EndfieldArdeliaNativePreGB.CharacterId && entry.root != null && entry.controls?.previewCamera != null
                && entry.root.scene.IsValid() && entry.root.scene == entry.controls.previewCamera.gameObject.scene
                && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(entry.root) == Prefab,
                "Require the connected canonical ArdeliaFormal actor and its own Viewer camera.");
            string hullJson = Locked(HullContract, HullContractSHA256), stageJson = Locked(StageContract, StageContractSHA256), copyJson = Locked(CopyContract, CopyContractSHA256);
            var hull = JsonUtility.FromJson<HullManifest>(hullJson);
            var stage = JsonUtility.FromJson<StageManifest>(stageJson);
            var copy = JsonUtility.FromJson<CopyManifest>(copyJson);
            Require(hull?.passed == true && hull.schema == "endfield-ardelia-depth-only-outline-source-v1" && hull.draws?.Length == 3,
                "Require the three original depth-only hull contracts.");
            Require(stage?.passed == true && stage.schema == "endfield-ardelia-stage53-54-depth-asset-contract-v1" && stage.draws?.Length == 2
                && stage.existingAssetsOnly && !stage.newMeshAssetsCreated, "Require the two existing original stage Mesh assets.");
            Require(copy?.passed == true && copy.schema == "endfield-ardelia-outline-scene-depth-copy-source-v1" && copy.complete55Through58HasNoDSVWrite
                && copy.destinationHasOneProducer58AndNoLaterWrite && copy.camera?.allSixPhysicalCameraWindowsByteExact == true
                && copy.camera.windows?.Length == 6 && copy.blits56Through58?.Length == 3, "Require the complete source58 copy/write/camera contract.");

            // Reuse the read-only full formal normal/clip/texture preflight,
            // including current Bump identity. No material or component writes.
            var expected = EndfieldArdeliaNativePreGB.Configure(entry, true);
            var camera = entry.controls.previewCamera;
            var preGB = camera.GetComponent<EndfieldNativePreGB>();
            Require(preGB != null && preGB.enabled && preGB.subject == entry.root.transform && preGB.bindings?.Length == 10,
                "Install the exact ten original PreGB draws first.");
            var frames = entry.root.GetComponentsInChildren<EndfieldPunctualPublisher>(true);
            Require(frames.Length == 1 && frames[0].transform.IsChildOf(entry.root.transform), "Require the unique original actor source-coordinate publisher.");
            Matrix4x4 map = MatrixFromArray(ExtractValue(ExtractValue(ExtractValue(stageJson, "sourceToPreview"), "punctualPublisher"), "sourceToPreview"));
            Require(frames[0].sourceToWorld.Equals(map) && Rigid(map), "Existing source-coordinate map differs from the independent stage source contract.");
            var proofs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var proof in new[] { hull.sourceMaterialDocument, hull.sourceProgramLinks, hull.sourcePayloadManifest }) CheckProof(proof, proofs);
            Require(stage.sourceToPreview?.capturedActorWindow != null, "Missing original actor coordinate-frame physical window.");
            CheckProof(stage.sourceToPreview.lightingSourceAudit, proofs);
            var actorWindow = stage.sourceToPreview.capturedActorWindow;
            CheckWindow(new Window { offsetBytes = actorWindow.byteOffset, lengthBytes = actorWindow.byteLength,
                windowSHA256 = actorWindow.windowSHA256, pool = actorWindow.physicalPool }, proofs);
            CheckProgram(copy.blitProgram?.vertex, proofs); CheckProgram(copy.blitProgram?.pixel, proofs);
            CheckProof(copy.blitProgram.serializedSource, proofs); CheckProof(copy.blitProgram.reflectionLinks, proofs);
            foreach (var item in copy.blits56Through58) { CheckWindow(item.pixelCB, proofs); CheckWindow(item.vertexCB, proofs); }
            foreach (var item in copy.camera.windows) { CheckWindow(item.transform, proofs); CheckWindow(item.globals, proofs); }

            var hulls = new EndfieldNativeRimDepth.HullBinding[3];
            for (int index = 0; index < hulls.Length; index++)
            {
                var source = hull.draws[index];
                Require(source.sourceEvent == 50 + index && source.exactIndicesMatchPreGBEvent == 47 + index && source.targetMaterialSlot == 0
                    && source.targetRendererName == HullNames[index] && source.targetMaterialGUID == MaterialGUIDs[index], "Source hull order/slot/GUID changed.");
                var reference = expected.Bindings.Single(x => x.sourceEvent == 47 + index);
                var binding = preGB.bindings.Single(x => x.sourceEvent == 47 + index);
                Require(binding.renderer == reference.renderer && binding.material == reference.material && binding.materialSlot == reference.materialSlot
                    && binding.normalMode == reference.normalMode && binding.clipMode == reference.clipMode && binding.cull == reference.cull
                    && binding.stencilRef == reference.stencilRef && binding.stencilReadMask == reference.stencilReadMask
                    && binding.stencilWriteMask == reference.stencilWriteMask && binding.stencilCompare == reference.stencilCompare
                    && binding.sourceProgram == reference.sourceProgram, "Installed original47..49 PreGB binding differs from source preflight.");
                var renderer = binding.renderer; var material = binding.material;
                Require(renderer != null && renderer.name == source.targetRendererName && renderer.enabled && renderer.gameObject.activeSelf
                    && renderer.sharedMesh != null && renderer.sharedMaterials[binding.materialSlot] == material
                    && material != null && material.name == source.sourceMaterial && material.shader != null && material.shader.name == CharacterShader
                    && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(material)) == MaterialGUIDs[index]
                    && material.FindPass("EndfieldNativeRimDepthHull") >= 0 && material.GetShaderPassEnabled("EndfieldNativeRimDepthHull"), "Formal hull renderer/material/pass changed.");
                CheckProgram(source.sourceVS, proofs); CheckProgram(source.sourcePS, proofs);
                byte[] materialCB = CheckWindow(source.physicalPSMaterial, proofs);
                CheckWindow(source.physicalPSGlobals, proofs);
                string sourceRow = ExtractDraw(hullJson, source.sourceEvent, "sourceEvent");
                string vsWindows = ExtractValue(sourceRow, "physicalVSWindows");
                byte[] vsMaterial = null;
                for (int slot = 0; slot < 4; slot++)
                {
                    byte[] raw = CheckWindow(JsonUtility.FromJson<Window>(ExtractValue(vsWindows, slot.ToString(CultureInfo.InvariantCulture))), proofs);
                    if (slot == 3) vsMaterial = raw;
                }
                foreach (var parameter in source.consumedMaterialParameters)
                {
                    byte[] raw = parameter.name == "_BaseMap_ST" || GeometryProperties.Contains(parameter.name) ? vsMaterial : materialCB;
                    Require(parameter.float32 != null && Enumerable.Range(0, parameter.float32.Length).All(i =>
                        BitConverter.ToSingle(raw, parameter.byteOffset + i * 4) == parameter.float32[i]), "Source material parameter/window changed: " + parameter.name);
                    if (parameter.name == "_BaseMap_ST")
                        Require(material.GetTextureScale("_BaseMap").Equals(new Vector2(parameter.float32[0], parameter.float32[1]))
                            && material.GetTextureOffset("_BaseMap").Equals(new Vector2(parameter.float32[2], parameter.float32[3])), "Source BaseMap ST changed.");
                    else if (parameter.name == "_BaseColor") Require(material.GetColor("_BaseColor").a == parameter.float32[3], "Source clip BaseColor alpha changed.");
                }
                CheckScalars(material, source, renderer, binding.materialSlot);
                if (index < 2) CheckTexture(material, source.sourceMask, proofs);
                CheckTexture(material, source.sourceClipTexture, proofs);
                CheckHiddenPreGB(material, binding);
                hulls[index] = new EndfieldNativeRimDepth.HullBinding { sourceEvent = source.sourceEvent, renderer = renderer,
                    material = material, materialSlot = binding.materialSlot, sourceProgram = Identity(source.sourceVS, source.sourcePS) };
            }
            foreach (string pass in new[] { "EndfieldNativeRimDepthCopy", "EndfieldNativeRimDepthSphere", "EndfieldNativeRimDepthFloor" })
                Require(hulls[0].material.FindPass(pass) >= 0 && hulls[0].material.GetShaderPassEnabled(pass), "Missing source depth utility pass: " + pass);

            var stages = new EndfieldNativeRimDepth.StageBinding[2];
            for (int index = 0; index < stages.Length; index++)
            {
                var source = stage.draws[index]; var saved = source.savedUnityMesh;
                Require(source.@event == 53 + index && source.indexCount == (index == 0 ? 2304 : 6) && saved != null
                    && saved.guid == MeshGUIDs[index] && saved.exactAllPositionBits && saved.exactAllIndexBits,
                    "Original stage mesh/order contract changed.");
                CheckProof(saved.asset, proofs); CheckProof(saved.meta, proofs); CheckProof(saved.copiedSourceMesh, proofs); CheckProof(source.sourceMeshJson, proofs);
                CheckProgram(source.originalVS?.vertexProgram, proofs); CheckProgram(source.originalVS?.pixelProgram, proofs);
                Require(source.originalVS.noTextureAlphaClip && source.originalVS.noCustomDepthOutput && source.originalVS.shaderBytecodeIdentityVerified,
                    "Stage source no-clip/raster-depth program boundary changed.");
                CheckWindow(source.actualObjectCB, proofs); CheckWindow(source.actualCameraCB, proofs); CheckWindow(source.actualGlobalsCB, proofs);
                string assetPath = AssetPath(saved.asset.path);
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
                Require(mesh != null && AssetDatabase.AssetPathToGUID(assetPath) == saved.guid && mesh.vertexCount == saved.vertexCount
                    && mesh.vertexCount == (index == 0 ? 509 : 4) && mesh.subMeshCount == 1 && mesh.indexFormat == IndexFormat.UInt16
                    && mesh.GetIndexCount(0) == source.indexCount && mesh.GetTopology(0) == MeshTopology.Triangles && mesh.GetBaseVertex(0) == 0,
                    "Saved stage Mesh asset/GUID/layout changed.");
                float[] positions = mesh.vertices.SelectMany(v => new[] { v.x, v.y, v.z }).ToArray();
                var positionBytes = new byte[positions.Length * sizeof(float)]; Buffer.BlockCopy(positions, 0, positionBytes, 0, positionBytes.Length);
                ushort[] indices = mesh.GetIndices(0, false).Select(v => checked((ushort)v)).ToArray();
                var indexBytes = new byte[indices.Length * sizeof(ushort)]; Buffer.BlockCopy(indices, 0, indexBytes, 0, indexBytes.Length);
                Require(Hash(positionBytes) == saved.positionFloat32SHA256 && Hash(indexBytes) == saved.indexUInt16SHA256,
                    "Stage Mesh position/index payload differs from original source bits.");
                var objectToWorld = MatrixFromArray(ExtractValue(ExtractDraw(stageJson, source.@event, "event"), "sourceObjectToWorld"));
                stages[index] = new EndfieldNativeRimDepth.StageBinding { sourceEvent = source.@event, mesh = mesh,
                    sourceObjectToWorld = objectToWorld, sourceProgram = Identity(source.originalVS.vertexProgram, source.originalVS.pixelProgram) };
            }
            return new Plan { camera = camera, subject = entry.root.transform, sourceFrame = frames[0], sourceToWorld = map, hulls = hulls, stage = stages };
        }

        static void CheckScalars(Material material, Hull source, SkinnedMeshRenderer renderer, int slot)
        {
            var expected = source.expectedTargetInputs; var current = source.currentTargetInputs;
            var values = new Dictionary<string, float> { { "_OutlineWidth", expected._OutlineWidth }, { "_OutlineOffsetZ", expected._OutlineOffsetZ },
                { "_OutlineAverageNormal", expected._OutlineAverageNormal }, { "_OutlineMaskEnable", expected._OutlineMaskEnable },
                { "_AlphaClip", current._AlphaClip }, { "_Cutoff", current._Cutoff }, { "_HairDrawUnderBrow", current._HairDrawUnderBrow },
                { "_HairBrowMaskThreshold", current._HairBrowMaskThreshold }, { "_MaterialType", current._MaterialType }, { "_PreZStencilRefOption", current._PreZStencilRefOption } };
            var rendererBlock = new MaterialPropertyBlock(); var slotBlock = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(rendererBlock); renderer.GetPropertyBlock(slotBlock, slot);
            foreach (var value in values)
                Require(material.HasProperty(value.Key) && material.GetFloat(value.Key) == value.Value
                    && (!rendererBlock.HasFloat(Shader.PropertyToID(value.Key)) || rendererBlock.GetFloat(Shader.PropertyToID(value.Key)) == value.Value)
                    && (!slotBlock.HasFloat(Shader.PropertyToID(value.Key)) || slotBlock.GetFloat(Shader.PropertyToID(value.Key)) == value.Value), "Hull scalar/MPB changed: " + material.name + "/" + value.Key);
        }
        static void CheckHiddenPreGB(Material material, EndfieldNativePreGB.Binding binding)
        {
            string[] names = { "_NativePreGBNormalMode", "_NativePreGBClipMode", "_NativePreGBStencilRef", "_NativePreGBStencilReadMask", "_NativePreGBStencilWriteMask", "_NativePreGBStencilComp" };
            float[] values = { binding.normalMode, binding.clipMode, binding.stencilRef, binding.stencilReadMask, binding.stencilWriteMask, (int)binding.stencilCompare };
            Require(Enumerable.Range(0, names.Length).All(i => material.HasProperty(names[i]) && material.GetFloat(names[i]) == values[i]), "Installed source PreGB hidden state changed.");
        }
        static void CheckTexture(Material material, TextureContract source, Dictionary<string, string> proofs)
        {
            Require(source != null && source.currentTarget != null && material.HasProperty(source.currentTargetSlot), "Missing consumed hull texture contract.");
            var texture = material.GetTexture(source.currentTargetSlot) as Texture2D;
            string guid = source.currentTarget.guid ?? string.Empty;
            if (guid.Length == 0)
            {
                Require(source.currentTargetSlot == "_HairBrowMask" && texture == null, "Only original null/default-white Brow is a qualified absent texture.");
                return;
            }
            var current = source.currentCompressedAsset; var fields = current?.fields;
            Require(texture != null && current != null && fields != null && current.GUID == guid && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(texture)) == guid,
                "Hull texture GUID changed: " + source.currentTargetSlot);
            CheckProof(current.asset, proofs); CheckProof(current.meta, proofs); CheckProof(source.sourcePayload, proofs);
            Require(texture.width == fields.m_Width && texture.height == fields.m_Height && texture.mipmapCount == fields.m_MipCount
                && texture.format == (TextureFormat)fields.m_TextureFormat && GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat) == (fields.m_ColorSpace == 1)
                && fields.m_MipsStripped == 0 && fields.m_IgnoreMipmapLimit == 1
                && Hash(texture.GetRawTextureData()) == current.payloadSHA256 && current.payloadBytes == source.sourcePayload.bytes
                && string.Equals(current.payloadSHA256, source.sourcePayload.sha256, StringComparison.OrdinalIgnoreCase), "Hull texture format/mips/payload changed.");
        }
        static void CheckProgram(Program program, Dictionary<string, string> proofs)
        {
            Require(program != null && !string.IsNullOrWhiteSpace(program.runtimeHash), "Missing original program identity.");
            byte[] data = CheckProof(program.source, proofs); ulong value = 0;
            foreach (byte b in data) value = unchecked(value * 0x100000001b3UL) ^ b;
            Require(value.ToString("x16", CultureInfo.InvariantCulture) == program.runtimeHash, "Original program FNV/SHA association changed.");
        }
        static byte[] CheckWindow(Window window, Dictionary<string, string> proofs)
        {
            Require(window != null && window.offsetBytes >= 0 && window.lengthBytes > 0, "Missing original physical CB window.");
            byte[] pool = CheckProof(window.pool, proofs);
            Require(window.offsetBytes <= pool.Length - window.lengthBytes, "Source CB window exceeds pool.");
            var data = new byte[window.lengthBytes]; Buffer.BlockCopy(pool, window.offsetBytes, data, 0, data.Length);
            Require(Hash(data) == window.windowSHA256, "Original physical CB window changed."); return data;
        }
        static byte[] CheckProof(Proof proof, Dictionary<string, string> proofs)
        {
            Require(proof != null && !string.IsNullOrWhiteSpace(proof.path) && !string.IsNullOrWhiteSpace(proof.sha256), "Missing original source proof.");
            string path = Path.GetFullPath(string.IsNullOrWhiteSpace(proof.resolvedPath) ? proof.path : proof.resolvedPath);
            byte[] data = File.ReadAllBytes(path);
            Require(data.LongLength == proof.bytes, "Original source proof length changed: " + path);
            string expected = proof.sha256.ToLowerInvariant();
            if (proofs.TryGetValue(path, out string prior)) Require(prior == expected, "Conflicting original source proof: " + path);
            else { Require(Hash(data) == expected, "Original source proof SHA changed: " + path); proofs.Add(path, expected); }
            return data;
        }
        static string Locked(string relative, string sha)
        {
            byte[] data = File.ReadAllBytes(Path.Combine(Directory.GetParent(Application.dataPath).FullName, relative));
            Require(Hash(data) == sha, "Frozen source contract changed: " + relative);
            return Encoding.UTF8.GetString(data).TrimStart('\uFEFF');
        }
        static string AssetPath(string absolute)
        {
            string root = Directory.GetParent(Application.dataPath).FullName.Replace('\\', '/') + "/";
            string path = Path.GetFullPath(absolute).Replace('\\', '/');
            Require(path.StartsWith(root + "Assets/", StringComparison.OrdinalIgnoreCase), "Expected an existing canonical project asset.");
            return path.Substring(root.Length);
        }
        static string Identity(Program vs, Program ps) => "VS" + vs.runtimeHash + "/PS" + ps.runtimeHash + "; PS DXBC " + ps.source.sha256;
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static Matrix4x4 MatrixFromArray(string array)
        {
            float[] values = Regex.Matches(array, @"[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?").Cast<Match>()
                .Select(m => float.Parse(m.Value, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();
            Require(values.Length == 16 && values.All(v => !float.IsNaN(v) && !float.IsInfinity(v)), "Expected exact finite source matrix rows.");
            var matrix = new Matrix4x4(); for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) matrix[r, c] = values[r * 4 + c];
            Require(matrix.m30 == 0 && matrix.m31 == 0 && matrix.m32 == 0 && matrix.m33 == 1, "Source transform is not affine."); return matrix;
        }
        static bool Rigid(Matrix4x4 m)
        {
            Vector3 x = m.GetColumn(0), y = m.GetColumn(1), z = m.GetColumn(2);
            return Mathf.Abs(x.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(y.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(z.sqrMagnitude - 1) < 1e-4f
                && Mathf.Abs(Vector3.Dot(x, y)) < 1e-4f && Mathf.Abs(Vector3.Dot(x, z)) < 1e-4f && Mathf.Abs(Vector3.Dot(y, z)) < 1e-4f
                && Mathf.Abs(Vector3.Dot(Vector3.Cross(x, y), z) - 1) < 1e-4f;
        }
        // Only used on SHA-locked source reports to select dictionary keys or
        // matrix arrays unsupported by JsonUtility; JSON strings/escapes are skipped.
        static string ExtractValue(string json, string key)
        {
            var match = Regex.Match(json, "\\\"" + Regex.Escape(key) + "\\\"\\s*:\\s*");
            Require(match.Success, "Missing source JSON field: " + key); int start = match.Index + match.Length;
            Require(start < json.Length && (json[start] == '{' || json[start] == '['), "Expected source JSON object/array: " + key);
            char opening = json[start], closing = opening == '{' ? '}' : ']'; int depth = 0; bool text = false, escape = false;
            for (int i = start; i < json.Length; i++)
            {
                char c = json[i];
                if (text) { if (escape) escape = false; else if (c == '\\') escape = true; else if (c == '"') text = false; continue; }
                if (c == '"') { text = true; continue; }
                if (c == opening) depth++; else if (c == closing && --depth == 0) return json.Substring(start, i - start + 1);
            }
            throw new InvalidOperationException("Unbalanced source JSON: " + key);
        }
        static string ExtractDraw(string json, int sourceEvent, string eventKey)
        {
            string array = ExtractValue(json, "draws");
            int start = 1;
            while (start < array.Length)
            {
                while (start < array.Length && (char.IsWhiteSpace(array[start]) || array[start] == ',')) start++;
                if (start >= array.Length || array[start] == ']') break;
                string wrapper = "{\"row\":" + array.Substring(start) + "}";
                string item = ExtractValue(wrapper, "row");
                if (Regex.IsMatch(item, "\\\"" + eventKey + "\\\"\\s*:\\s*" + sourceEvent + "\\s*[,}]")) return item;
                start += item.Length;
            }
            throw new InvalidOperationException("Missing source draw " + sourceEvent);
        }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    }
}
