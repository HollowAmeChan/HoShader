using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
    /// <summary>Installs only the frozen Ardelia PreGB40..49 source raster order.
    /// All ten exact source slots have independently qualified normal modes;
    /// this installs inputs and source eligibility, not GPU/frame acceptance.
    /// Does not save assets/scenes, reimport materials or install an Outline consumer.</summary>
    public static class EndfieldArdeliaNativePreGB
    {
        public const string CharacterId = "chr_0025_ardelia";
        public const string SourceManifestPath = "TestResults/ArdeliaFurSource/pregb-depth-order-source-manifest.json";
        public const string SourceManifestSHA256 = "0664001bbc6a7fc180e20d4c03a977983550c9b2b750e8b8a333f08319af4a78";
        public const string NormalManifestPath = "TestResults/ArdeliaFurSource/pregb-normal-mode-source-manifest.json";
        public const string NormalManifestSHA256 = "8142d577c827337dfc553f12bbe2fcb51d0ad02fc1b413cc107e02ec5527e832";
        const string ActorRoot = "Assets/EndfieldLocal/Ardelia";
        const string PrefabPath = ActorRoot + "/ArdeliaFormal.prefab";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string EvidencePrefix = "Ardelia capture2 025956 actor PreGB40..49";
        public const string Scope = "Independent source-cleared actor PreGB40..49 raster adapter: exact Hair RG, Eye/Face geometric and Skin/Cloth R*A source variants. "
            + "All ten slots are qualified by original programs, physical inputs and texture payloads; installation is not GPU output acceptance. "
            + "Brow default-white remains source-default/hash-corroborated without captured pixels. No posed VS, environment/background-clear, stage50..54, full opaque Outline or original-frame parity claim.";
        static readonly string[] Properties = { "_NativePreGBNormalMode", "_NativePreGBClipMode", "_NativePreGBStencilRef",
            "_NativePreGBStencilReadMask", "_NativePreGBStencilWriteMask", "_NativePreGBStencilComp" };

        public sealed class Configuration
        {
            public EndfieldNativePreGB Component { get; internal set; }
            public EndfieldNativePreGB.Binding[] Bindings { get; internal set; }
            public Report Audit { get; internal set; }
            public int DrawCount => Bindings.Length;
            public int MappedNormalDrawCount => Bindings.Count(binding => binding.normalMode > 0);
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-ardelia-native-pregb-install-v2";
            public string manifestSHA256, normalManifestSHA256, scope = Scope;
            public bool dryRun, preflightPassed, sourceContractBound, gpuValidated;
            public int sourceDrawCount, mappedNormalDrawCount, materialFloatWrites;
            public Row[] draws;
        }
        [Serializable] public sealed class Row
        {
            public int sourceEvent, materialSlot, indexCount, normalMode, clipMode, cull, stencilRef, stencilReadMask, stencilWriteMask, stencilCompare;
            public string rendererPath, materialPath, sourceVS, sourcePS;
            public float sourceMetadataA;
            public string sourceMetadataABits;
        }
        [Serializable] sealed class Proof { public string path, resolvedPath, sha256; public long bytes; }
        [Serializable] sealed class Program { public string runtimeHash; public Proof source; }
        [Serializable] sealed class Window { public int offsetBytes, lengthBytes, slot; public string stage, windowSHA256; public Proof pool; }
        [Serializable] sealed class State
        {
            public int zWrite, zTestShaderLab, cull, resolvedStencilRef, stencilCompare, stencilPass, stencilFail, stencilZFail, stencilReadMask, stencilWriteMask;
        }
        [Serializable] sealed class SourceIndices { public bool exactOriginalIndexSequenceMatch; public Proof sourceNativeIndices; }
        [Serializable] sealed class Clip { public string kind; public float threshold, baseColorAlpha; }
        [Serializable] sealed class Tex { public string guid; public float[] scale, offset; }
        [Serializable] sealed class ClipInputs
        {
            public float alphaClip, cutoff, HairDrawUnderBrow, HairBrowMaskThreshold, BackFaceNormalFlip;
            public Tex BaseMap, HairBrowMask;
        }
        [Serializable] sealed class SourceDraw
        {
            public int order, sourceEvent, targetMaterialSlot, indexCount, clipCount, clipMode, plannedNativeNormalMode;
            public string targetRendererName, sourceMaterial, sourceShader, targetMaterialGUID;
            public Program sourceVS, sourcePS;
            public Proof targetMaterial;
            public State sourceDepthStencil;
            public SourceIndices indexSource;
            public Window sourceMaterialCB, sourceGlobalsCB;
            public Clip[] clips;
            public ClipInputs currentTargetClipInputs;
        }
        [Serializable] sealed class Clear { public float depth; public int stencil; public bool clearDepth, clearStencil, reversedZFar; }
        [Serializable] sealed class Manifest
        {
            public string schema;
            public bool passed, allOriginalIndexSequencesMatched;
            public int drawCount, onlyAuditedMaterialNormalMode1Event;
            public Proof extractor, captureLog, sourceMaterials, sourceRendererSlots, nativeMeshManifest, sourceLinks;
            public Proof[] sourceShaderLab;
            public Clear initialDepthStencil;
            public SourceDraw[] draws;
        }
        [Serializable] sealed class SourceSlots { public Slot[] renderers; }
        [Serializable] sealed class Slot { public string name, path; public string[] materials; }
        [Serializable] sealed class NativeMeshes { public NativeMesh[] meshes; }
        [Serializable] sealed class NativeMesh { public string name, rendererPath; public int vertexCount; public NativeSubmesh[] submeshes; }
        [Serializable] sealed class NativeSubmesh { public int indexCount; }
        [Serializable] sealed class NormalManifest
        {
            public string schema; public bool passed; public int drawCount, geometricDrawCount, raMappedDrawCount, hairRGDrawCount;
            public Proof frozenDepthOrderManifest, existingHairQualification, sourceMaterialDTO, originalTextureManifest, sourceProgramLinks, nativeNormalCore;
            public NormalDraw[] draws;
        }
        [Serializable] sealed class NormalDraw
        {
            public int sourceEvent, targetMaterialSlot, normalMode, packedA2, bumpScaleByteOffset, backFaceByteOffset, BaseSTByteOffset;
            public string targetRendererName, sourceMaterial, targetMaterialGUID, metadataABits;
            public Program sourceVS, sourcePS;
            public float currentTargetMaterialType, metadataB, metadataA, sourceUseBumpMap, sourceUseSpecBumpMap, currentTargetUseBumpMap, currentTargetUseSpecBumpMap,
                currentTargetBumpScale, bumpScale, backFaceNormalFlip, nativeBias;
            public bool sourceUseBumpMapPropertyPresent, sourceUseSpecBumpMapPropertyPresent;
            public float[] BaseST;
            public Window physicalMaterialCB, physicalGlobalsCB, physicalVSMaterialCB;
            public NormalSample normalSample;
        }
        [Serializable] sealed class NormalSample
        {
            public string textureName, sampleKind; public float nativeBias; public Resource sourceResource;
            public Proof sourcePayload; public CurrentTexture currentTexture; public Tex currentTargetSlot;
        }
        [Serializable] sealed class Resource { public Descriptor descriptor; public Proof descriptorFile; }
        [Serializable] sealed class Descriptor { public string width, height, mips, format; }
        [Serializable] sealed class CurrentTexture
        {
            public Proof asset, meta; public string GUID, payloadSHA256; public int payloadBytes; public TextureFields fields;
        }
        [Serializable] sealed class TextureFields
        {
            public int m_Width, m_Height, m_TextureFormat, m_MipCount, m_ColorSpace, m_MipsStripped, m_IgnoreMipmapLimit;
        }
        [Serializable] sealed class TextureManifest { public OriginalTexture[] textures; }
        [Serializable] sealed class OriginalTexture
        {
            public string name, relativePath, sha256, status; public int width, height, mipCount, formatId, bytes; public bool sRGB;
        }
        [Serializable] sealed class HairQualification { public HairAllowance[] allowlist; public HairCapture[] capturedSourceBindings; }
        [Serializable] sealed class HairCapture { public string stamp; public Window[] physicalWindows; public Resource sourceHN; public float[] BaseST; public float nativeMipBias; }
        [Serializable] sealed class HairAllowance { public string characterId, sourceMaterial, renderer; public int materialSlot; public CurrentTexture currentHNTexture; public HairFloats sourceAuthoringFloats; }
        [Serializable] sealed class HairFloats { public float _UseBumpMap, _UseSpecBumpMap, _BumpScale, _BackFaceNormalFlip; }
        [Serializable] sealed class Route { public int normalMode; public string metadataABits; public Program sourcePS, sourceVS; public Slices sourceSlices; }
        [Serializable] sealed class Slices { public InstructionSlice metadataBA; }
        [Serializable] sealed class InstructionSlice { public string[] instructions; public string instructionSHA256; }
        sealed class MaterialSnapshot
        {
            public Material material;
            public bool dirty;
            public float[] values, storedValues;
            public bool[] stored;
        }

        /// <summary>Preflight all identities and source bytes before any write.
        /// Dry-run does not add a component or dirty assets. Successful installation
        /// is unsaved; only the caller may decide to persist it.</summary>
        public static Configuration Configure(EndfieldViewerCharacter entry, bool dryRun = false)
            => ConfigureCore(entry, dryRun, null);

        /// <summary>Runs the same frozen-source and actual material/texture API
        /// checks before opening the expensive Viewer scene. No scene, renderer,
        /// component, publisher or mesh validation is claimed by this entry.</summary>
        public static Report ValidateFormalMaterialInputsBatch()
            => Preflight(null, true, true).Audit;

        static Configuration ConfigureCore(EndfieldViewerCharacter entry, bool dryRun, Action<string> checkpoint)
        {
            Require(entry?.definition?.characterId == CharacterId && entry.root != null && entry.controls?.previewCamera != null
                && entry.root.scene.IsValid() && entry.root.scene == entry.controls.previewCamera.gameObject.scene,
                "Use the saved Ardelia actor and its own camera in the unique Viewer scene.");
            Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(entry.root) == PrefabPath,
                "Require the connected ArdeliaFormal actor; a name-only replacement is not source identity.");
            var camera = entry.controls.previewCamera;
            var existing = camera.GetComponent<EndfieldNativePreGB>();
            Require(existing == null || existing.subject == null || existing.subject == entry.root.transform,
                "Do not replace another actor's native PreGB owner.");
            var configuration = Preflight(entry, dryRun);
            configuration.Component = existing;
            if (dryRun) return configuration;

            var snapshots = configuration.Bindings.Select(binding => binding.material).Distinct().Select(Snapshot).ToArray();
            // Scene PPtrs must retain their actual Unity object references.
            // Configure only replaces these four fields, so typed rollback
            // avoids any scene-component JSON serialization round trip.
            Transform originalSubject = existing != null ? existing.subject : null;
            string originalEvidence = existing != null ? existing.sourceEvidence : null;
            EndfieldNativePreGB.Binding[] originalBindings = existing != null ? existing.bindings : null;
            bool originalEnabled = existing != null && existing.enabled;
            bool componentDirty = existing != null && EditorUtility.IsDirty(existing);
            bool cameraDirty = EditorUtility.IsDirty(camera.gameObject);
            var prefabRoot = PrefabUtility.GetNearestPrefabInstanceRoot(camera.gameObject);
            var prefabModifications = prefabRoot != null ? PrefabUtility.GetPropertyModifications(prefabRoot) : null;
            EndfieldNativePreGB component = existing;
            try
            {
                foreach (var binding in configuration.Bindings)
                {
                    float[] values = { binding.normalMode, binding.clipMode, binding.stencilRef,
                        binding.stencilReadMask, binding.stencilWriteMask, (int)binding.stencilCompare };
                    for (int index = 0; index < Properties.Length; ++index)
                        if (binding.material.GetFloat(Properties[index]) != values[index])
                        { binding.material.SetFloat(Properties[index], values[index]); configuration.Audit.materialFloatWrites++; }
                    EditorUtility.SetDirty(binding.material);
                    checkpoint?.Invoke("after-material-" + binding.sourceEvent);
                }
                if (component == null) component = camera.gameObject.AddComponent<EndfieldNativePreGB>();
                component.subject = entry.root.transform;
                component.sourceEvidence = EvidencePrefix + "; manifest SHA256 " + SourceManifestSHA256
                    + "; all-ten normal eligibility SHA256 " + NormalManifestSHA256
                    + "; same source DSV explicitly cleared depth0/stencil0 before40; ten original IB sequences matched; " + Scope;
                component.bindings = configuration.Bindings;
                component.enabled = true;
                EditorUtility.SetDirty(component);
                if (prefabRoot != null) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
                EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
                checkpoint?.Invoke("after-component");
                configuration.Component = component;
                configuration.Audit.sourceContractBound = true;
                return configuration;
            }
            catch (Exception original)
            {
                var errors = new List<Exception> { original };
                foreach (var snapshot in snapshots)
                    try { Restore(snapshot); } catch (Exception error) { errors.Add(error); }
                try
                {
                    if (existing == null && component != null) Object.DestroyImmediate(component);
                    else if (existing != null)
                    {
                        existing.subject = originalSubject;
                        existing.sourceEvidence = originalEvidence;
                        existing.bindings = originalBindings;
                        existing.enabled = originalEnabled;
                        if (componentDirty) EditorUtility.SetDirty(existing); else EditorUtility.ClearDirty(existing);
                    }
                    if (prefabRoot != null) PrefabUtility.SetPropertyModifications(prefabRoot, prefabModifications);
                    if (cameraDirty) EditorUtility.SetDirty(camera.gameObject); else EditorUtility.ClearDirty(camera.gameObject);
                    // Restore renderable state, but never clear the scene's dirty
                    // flag or hide other unsaved work after AddComponent failed.
                }
                catch (Exception error) { errors.Add(error); }
                if (errors.Count > 1) throw new AggregateException("Native PreGB installation failed; rollback also reported errors.", errors);
                throw;
            }
        }

        static Configuration Preflight(EndfieldViewerCharacter entry, bool dryRun, bool materialOnly = false)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            byte[] manifestBytes = File.ReadAllBytes(Path.Combine(root, SourceManifestPath));
            Require(Hash(manifestBytes) == SourceManifestSHA256, "Frozen PreGB source manifest changed; review/regenerate its contract before installation.");
            var manifest = JsonUtility.FromJson<Manifest>(System.Text.Encoding.UTF8.GetString(manifestBytes).TrimStart('\uFEFF'));
            Require(manifest != null && manifest.schema == "endfield-ardelia-pregb-depth-order-source-v1" && manifest.passed
                && manifest.allOriginalIndexSequencesMatched && manifest.drawCount == 10 && manifest.draws?.Length == 10
                && manifest.onlyAuditedMaterialNormalMode1Event == 47, "Require the complete ten-draw qualified source manifest.");
            Require(manifest.initialDepthStencil != null && manifest.initialDepthStencil.depth == 0 && manifest.initialDepthStencil.stencil == 0
                && manifest.initialDepthStencil.clearDepth && manifest.initialDepthStencil.clearStencil && manifest.initialDepthStencil.reversedZFar,
                "Native PreGB must use the evidenced source far0/stencil0 initial state.");
            var checkedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var proof in new[] { manifest.extractor, manifest.captureLog, manifest.sourceMaterials, manifest.sourceRendererSlots, manifest.nativeMeshManifest, manifest.sourceLinks }
                .Concat(manifest.sourceShaderLab ?? Array.Empty<Proof>())) CheckProof(proof, checkedPaths);
            byte[] normalBytes = File.ReadAllBytes(Path.Combine(root, NormalManifestPath));
            Require(Hash(normalBytes) == NormalManifestSHA256, "Frozen PreGB normal eligibility manifest changed.");
            string normalJson = System.Text.Encoding.UTF8.GetString(normalBytes).TrimStart('\uFEFF');
            var normalManifest = JsonUtility.FromJson<NormalManifest>(normalJson);
            Require(normalManifest != null && normalManifest.schema == "endfield-ardelia-pregb-normal-mode-source-v1" && normalManifest.passed
                && normalManifest.drawCount == 10 && normalManifest.draws?.Length == 10 && normalManifest.geometricDrawCount == 3
                && normalManifest.raMappedDrawCount == 6 && normalManifest.hairRGDrawCount == 1,
                "Require all ten independently qualified normal routes.");
            foreach (var proof in new[] { normalManifest.frozenDepthOrderManifest, normalManifest.existingHairQualification, normalManifest.sourceMaterialDTO,
                normalManifest.originalTextureManifest, normalManifest.sourceProgramLinks, normalManifest.nativeNormalCore }) CheckProof(proof, checkedPaths);
            Require(normalManifest.frozenDepthOrderManifest.sha256 == SourceManifestSHA256
                && normalManifest.sourceMaterialDTO.sha256 == manifest.sourceMaterials.sha256,
                "Normal eligibility belongs to a different original depth/material contract.");
            var originals = JsonUtility.FromJson<TextureManifest>(File.ReadAllText(normalManifest.originalTextureManifest.path)).textures;
            var hairQualification = JsonUtility.FromJson<HairQualification>(File.ReadAllText(normalManifest.existingHairQualification.path));
            var slots = JsonUtility.FromJson<SourceSlots>(File.ReadAllText(manifest.sourceRendererSlots.path)).renderers;
            var nativeMeshes = JsonUtility.FromJson<NativeMeshes>(File.ReadAllText(manifest.nativeMeshManifest.path)).meshes;
            var renderers = materialOnly ? Array.Empty<SkinnedMeshRenderer>() : entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var bindings = new List<EndfieldNativePreGB.Binding>();
            var rows = new List<Row>();
            var selected = new HashSet<(SkinnedMeshRenderer, int)>();
            for (int index = 0; index < manifest.draws.Length; ++index)
            {
                var draw = manifest.draws[index];
                Require(draw != null && draw.order == index && draw.sourceEvent == 40 + index && draw.targetMaterialSlot == 0
                    && draw.indexCount > 0 && draw.indexSource != null && draw.indexSource.exactOriginalIndexSequenceMatch,
                    "Incomplete/changed source PreGB event or index identity.");
                CheckProof(draw.sourceVS?.source, checkedPaths); CheckProof(draw.sourcePS?.source, checkedPaths);
                CheckProof(draw.indexSource.sourceNativeIndices, checkedPaths);
                byte[] materialCB = CheckWindow(draw.sourceMaterialCB, checkedPaths);
                byte[] globalsCB = CheckWindow(draw.sourceGlobalsCB, checkedPaths);
                Require(globalsCB.Length >= 432 && BitConverter.ToSingle(globalsCB, 26 * 16) == -1,
                    "Source PreGB native sampling bias is not the audited -1.");
                var sourceSlot = slots.Single(slot => slot.name == draw.targetRendererName);
                Require(sourceSlot.materials != null && sourceSlot.materials.Length > draw.targetMaterialSlot
                    && sourceSlot.materials[draw.targetMaterialSlot] == draw.sourceMaterial, "Source renderer/material slot changed.");
                SkinnedMeshRenderer renderer = null;
                if (!materialOnly)
                {
                renderer = renderers.Single(candidate => AnimationUtility.CalculateTransformPath(candidate.transform, entry.root.transform) == sourceSlot.path);
                Require(renderer.name == draw.targetRendererName && renderer.enabled && renderer.gameObject.activeSelf
                    && renderer.sharedMesh != null && renderer.sharedMesh.subMeshCount > 0, "Formal source renderer is missing/disabled.");
                string meshPath = AssetDatabase.GetAssetPath(renderer.sharedMesh);
                var nativeMesh = nativeMeshes.Single(mesh => mesh.name == Path.GetFileNameWithoutExtension(meshPath)
                    && mesh.rendererPath == CharacterId + "_uimodel/" + sourceSlot.path);
                // Fur's actual formal mesh is the source _20 two-submesh asset;
                // do not replace it or invent a renderer-name mesh filename.
                Require(meshPath == ActorRoot + "/Meshes/" + nativeMesh.name + ".asset"
                    && nativeMesh.vertexCount == renderer.sharedMesh.vertexCount
                    && nativeMesh.submeshes.Length == renderer.sharedMesh.subMeshCount
                    && nativeMesh.submeshes[Mathf.Min(draw.targetMaterialSlot, nativeMesh.submeshes.Length - 1)].indexCount == draw.indexCount
                    && renderer.sharedMesh.GetIndexCount(Mathf.Min(draw.targetMaterialSlot, renderer.sharedMesh.subMeshCount - 1)) == (uint)draw.indexCount,
                    "Formal source mesh asset/index count mismatch: " + draw.targetRendererName);
                }
                string materialPath = ActorRoot + "/Materials/" + draw.sourceMaterial + ".mat";
                var material = materialOnly ? AssetDatabase.LoadAssetAtPath<Material>(materialPath) : renderer.sharedMaterials[draw.targetMaterialSlot];
                Require(material != null && material.name == draw.sourceMaterial && AssetDatabase.GetAssetPath(material) == materialPath
                    && AssetDatabase.AssetPathToGUID(materialPath) == draw.targetMaterialGUID && material.shader != null && material.shader.name == CharacterShader
                    && material.GetFloat("_Surface") == 0 && material.GetFloat("_MaterialType") < 4.5f
                    && material.GetShaderPassEnabled("ForwardLit"), "Formal opaque source material identity changed: " + materialPath);
                Require(material.FindPass("EndfieldNativePreGBNormal") >= 0 && material.GetShaderPassEnabled("EndfieldNativePreGBNormal")
                    && Properties.All(material.HasProperty), "Native PreGB shader pass/properties are not installed: " + materialPath);
                var state = draw.sourceDepthStencil;
                Require(state != null && state.zWrite == 1 && state.zTestShaderLab == 4 && state.stencilPass == 2 && state.stencilFail == 0 && state.stencilZFail == 0
                    && (state.cull == 0 || state.cull == 2) && material.GetFloat("_Cull") == state.cull,
                    "Unimplemented source depth/stencil/Cull: " + materialPath);
                bool hair = draw.sourceEvent == 47;
                Require(state.resolvedStencilRef == (draw.sourceEvent <= 41 ? 52 : 36)
                    && state.stencilReadMask == (hair ? 16 : 255) && state.stencilWriteMask == (hair ? 239 : 255)
                    && state.stencilCompare == (hair ? 7 : 8)
                    && draw.plannedNativeNormalMode == (hair ? 1 : 0) && draw.clipMode == (hair ? 2 : draw.sourceEvent >= 48 ? 1 : 0),
                    "Changed/unqualified source raster variant: " + materialPath);
                CheckClipInputs(material, draw, materialCB);
                var normal = normalManifest.draws.Single(value => value.sourceEvent == draw.sourceEvent);
                CheckNormalInputs(material, draw, normal, normalJson, originals, normalManifest.originalTextureManifest.path,
                    hairQualification, checkedPaths);
                if (!materialOnly && (draw.clipMode > 0 || normal.normalMode != 2))
                    Require(HasSourceBias(entry.root, renderer), "No existing verified -1 source mip-bias publisher for " + renderer.name);
                if (!materialOnly) Require(selected.Add((renderer, draw.targetMaterialSlot)), "Duplicate formal PreGB slot.");
                bindings.Add(new EndfieldNativePreGB.Binding { renderer = renderer, materialSlot = draw.targetMaterialSlot, material = material,
                    sourceEvent = draw.sourceEvent, sourceProgram = "VS" + draw.sourceVS.runtimeHash + "/PS" + draw.sourcePS.runtimeHash
                        + "; PS DXBC " + draw.sourcePS.source.sha256,
                    normalMode = normal.normalMode, clipMode = draw.clipMode, cull = state.cull,
                    stencilRef = state.resolvedStencilRef, stencilReadMask = state.stencilReadMask,
                    stencilWriteMask = state.stencilWriteMask, stencilCompare = (CompareFunction)state.stencilCompare });
                rows.Add(new Row { sourceEvent = draw.sourceEvent, rendererPath = sourceSlot.path, materialPath = materialPath,
                    materialSlot = draw.targetMaterialSlot, indexCount = draw.indexCount, normalMode = normal.normalMode,
                    clipMode = draw.clipMode, cull = state.cull, stencilRef = state.resolvedStencilRef,
                    stencilReadMask = state.stencilReadMask, stencilWriteMask = state.stencilWriteMask, stencilCompare = state.stencilCompare,
                    sourceVS = draw.sourceVS.runtimeHash, sourcePS = draw.sourcePS.runtimeHash,
                    sourceMetadataA = normal.metadataA, sourceMetadataABits = normal.metadataABits });
            }
            var opaque = new HashSet<(SkinnedMeshRenderer, int)>();
            foreach (var renderer in renderers.Where(candidate => candidate.enabled && candidate.gameObject.activeSelf && candidate.sharedMesh != null))
                for (int slot = 0; slot < renderer.sharedMaterials.Length; ++slot)
                {
                    var material = renderer.sharedMaterials[slot];
                    if (material != null && material.shader != null && material.shader.name == CharacterShader && material.GetFloat("_MaterialType") < 4.5f
                        && material.GetFloat("_Surface") == 0 && material.GetShaderPassEnabled("ForwardLit")) opaque.Add((renderer, slot));
                }
            if (!materialOnly) Require(opaque.SetEquals(selected) && selected.Count == 10, "The formal actor's opaque set is not exactly the ten audited source slots.");
            return new Configuration { Bindings = bindings.ToArray(), Audit = new Report { manifestSHA256 = SourceManifestSHA256,
                normalManifestSHA256 = NormalManifestSHA256, dryRun = dryRun, preflightPassed = true, sourceContractBound = false,
                gpuValidated = false, sourceDrawCount = 10, mappedNormalDrawCount = bindings.Count(binding => binding.normalMode > 0), draws = rows.ToArray(),
                scope = materialOnly ? "Material-only preflight: frozen source programs/CB windows, exact formal asset identities, clip/normal inputs and texture payloads. No scene, renderer, mesh, publisher or GPU validation. " + Scope : Scope } };
        }

        static void CheckNormalInputs(Material material, SourceDraw draw, NormalDraw normal, string manifestJson,
            OriginalTexture[] originals, string textureManifestPath, HairQualification hairQualification, HashSet<string> proofs)
        {
            Require(normal != null && normal.sourceMaterial == draw.sourceMaterial && normal.targetRendererName == draw.targetRendererName
                && normal.targetMaterialSlot == draw.targetMaterialSlot && normal.targetMaterialGUID == draw.targetMaterialGUID
                && normal.sourceVS?.runtimeHash == draw.sourceVS.runtimeHash && normal.sourcePS?.runtimeHash == draw.sourcePS.runtimeHash
                && normal.sourceVS.source.sha256 == draw.sourceVS.source.sha256 && normal.sourcePS.source.sha256 == draw.sourcePS.source.sha256,
                "Normal route differs from the frozen source draw/program: " + material.name);
            CheckProof(normal.sourceVS.source, proofs); CheckProof(normal.sourcePS.source, proofs);
            float type = material.GetFloat("_MaterialType");
            Require(type == normal.currentTargetMaterialType && material.GetFloat("_UseBumpMap") == normal.currentTargetUseBumpMap
                && material.GetFloat("_UseSpecBumpMap") == normal.currentTargetUseSpecBumpMap,
                "Normal source family/use-map eligibility changed: " + material.name);
            if (normal.sourceUseBumpMapPropertyPresent)
                Require(normal.sourceUseBumpMap == normal.currentTargetUseBumpMap, "Source Bump enable changed.");
            if (normal.sourceUseSpecBumpMapPropertyPresent)
                Require(normal.sourceUseSpecBumpMap == normal.currentTargetUseSpecBumpMap, "Source Spec Bump enable changed.");
            // A missing source UseSpec property is preserved as missing in the
            // source report; target0 is only the adapter's no-split eligibility.
            uint metadata = type == 3 ? 0x3f800000u : type == 4 ? 0x3f333333u : type == 0 || type == 2 ? 0x3ecccccdu : type == 1 ? 0u : uint.MaxValue;
            Require(metadata != uint.MaxValue && FloatBits(normal.metadataA) == metadata && FloatBits(normal.metadataB) == 0
                && Convert.ToUInt32(normal.metadataABits.Substring(2), 16) == metadata
                && normal.packedA2 == Mathf.RoundToInt(normal.metadataA * 3f), "Original literal normal metadata/type mismatch.");

            if (normal.normalMode == 1)
            {
                Require(type == 3 && draw.sourceEvent == 47 && normal.currentTargetUseBumpMap == 1 && normal.currentTargetUseSpecBumpMap == 1
                    && draw.sourcePS.source.sha256 == "418e85975308d76a328bac37488ce2ef4c7985818a8eeb9ed8c04637c9eaa0c6",
                    "Hair RG is limited to its captured split-HN program.");
                var allowance = hairQualification.allowlist.Single(value => value.characterId == CharacterId && value.sourceMaterial == draw.sourceMaterial
                    && value.renderer == draw.targetRendererName && value.materialSlot == draw.targetMaterialSlot);
                var capture = hairQualification.capturedSourceBindings.Single(value => value.stamp == "025956");
                byte[] cb = CheckWindow(draw.sourceMaterialCB, proofs);
                byte[] vs = CheckWindow(capture.physicalWindows.Single(value => value.stage == "VS" && value.slot == 3), proofs);
                Require(material.GetFloat("_UseBumpMap") == allowance.sourceAuthoringFloats._UseBumpMap
                    && material.GetFloat("_UseSpecBumpMap") == allowance.sourceAuthoringFloats._UseSpecBumpMap
                    && material.GetFloat("_BumpScale") == allowance.sourceAuthoringFloats._BumpScale
                    && material.GetFloat("_BackFaceNormalFlip") == allowance.sourceAuthoringFloats._BackFaceNormalFlip
                    && BitConverter.ToSingle(cb, 12) == material.GetFloat("_BumpScale")
                    && BitConverter.ToSingle(cb, 20) == material.GetFloat("_BackFaceNormalFlip") && capture.nativeMipBias == -1,
                    "Original Hair RG normal constants changed.");
                CheckBaseST(material, capture.BaseST, vs, 160);
                CheckNormalTexture(material, allowance.currentHNTexture, originals.Single(value => value.name == "T_actor_ardelia_hair_01_HN"),
                    capture.sourceHN, textureManifestPath, proofs);
                return;
            }

            Require(normal.normalMode == 2 && (type == 2 || type == 4) && normal.currentTargetUseBumpMap == 0 && normal.currentTargetUseSpecBumpMap == 0
                || normal.normalMode == 3 && (type == 0 || type == 1) && normal.currentTargetUseBumpMap == 1 && normal.currentTargetUseSpecBumpMap == 0,
                "Unsupported geometric/RA normal route eligibility: " + material.name);
            var route = JsonUtility.FromJson<Route>(ExtractObject(manifestJson, normal.sourcePS.runtimeHash));
            Require(route != null && route.normalMode == normal.normalMode && route.metadataABits == normal.metadataABits
                && route.sourcePS.source.sha256 == normal.sourcePS.source.sha256 && route.sourceVS.source.sha256 == normal.sourceVS.source.sha256,
                "Original normal route/program metadata proof changed.");
            var literal = route.sourceSlices?.metadataBA;
            string instruction = "mov o3.zw, l(0x00000000,0x00000000,0x00000000," + normal.metadataABits + ")";
            Require(literal?.instructions?.Length == 1 && literal.instructions[0] == instruction
                && Hash(System.Text.Encoding.UTF8.GetBytes(instruction)) == literal.instructionSHA256,
                "Original normal metadata literal instruction evidence changed.");
            byte[] materialCB = CheckWindow(normal.physicalMaterialCB, proofs);
            byte[] globals = CheckWindow(normal.physicalGlobalsCB, proofs);
            byte[] vsMaterial = CheckWindow(normal.physicalVSMaterialCB, proofs);
            Require(normal.physicalMaterialCB.windowSHA256 == draw.sourceMaterialCB.windowSHA256
                && normal.physicalVSMaterialCB.windowSHA256 == normal.physicalMaterialCB.windowSHA256
                && material.GetFloat("_BackFaceNormalFlip") == normal.backFaceNormalFlip
                && BitConverter.ToSingle(materialCB, normal.backFaceByteOffset) == normal.backFaceNormalFlip
                && material.GetFloat("_BumpScale") == normal.currentTargetBumpScale
                && normal.nativeBias == -1 && BitConverter.ToSingle(globals, 26 * 16) == -1,
                "Original normal physical material/global input changed: " + material.name);
            if (normal.normalMode == 2)
            {
                // JsonUtility can materialize a JSON null nested class as an
                // empty DTO. Authoritative null must come from this exact
                // SHA-locked source row; an unknown {} is never equivalent.
                string sourceRow = ExtractDrawObject(manifestJson, normal.sourceEvent);
                Require(System.Text.RegularExpressions.Regex.IsMatch(sourceRow, "\"normalSample\"\\s*:\\s*null\\s*(?=[,}])")
                    && OnlyDefaultDTOFields(normal.normalSample), "Geometric source program unexpectedly samples a normal map.");
                return; // No Bump slot, Bump ST or tangent prerequisite for this source route.
            }
            Require(material.GetFloat("_BumpScale") == normal.bumpScale
                && BitConverter.ToSingle(materialCB, normal.bumpScaleByteOffset) == normal.bumpScale
                && normal.normalSample != null && normal.normalSample.sampleKind == "SampleBias" && normal.normalSample.nativeBias == -1,
                "Original mapped RA scale/sampling contract changed.");
            CheckBaseST(material, normal.BaseST, vsMaterial, normal.BaseSTByteOffset);
            CheckTexture(material, "_BumpMap", normal.normalSample.currentTargetSlot, false); // Source does not consume independent normal ST.
            CheckProof(normal.normalSample.sourcePayload, proofs);
            CheckNormalTexture(material, normal.normalSample.currentTexture,
                originals.Single(value => value.name == normal.normalSample.textureName), normal.normalSample.sourceResource, textureManifestPath, proofs);
        }

        static void CheckBaseST(Material material, float[] source, byte[] vsCB, int offset)
        {
            Require(source?.Length == 4 && offset >= 0 && offset + 16 <= vsCB.Length
                && Enumerable.Range(0, 4).All(index => BitConverter.ToSingle(vsCB, offset + index * 4) == source[index])
                && material.GetTextureScale("_BaseMap").Equals(new Vector2(source[0], source[1]))
                && material.GetTextureOffset("_BaseMap").Equals(new Vector2(source[2], source[3])),
                "Source BaseMap UV transform changed: " + material.name);
        }

        static void CheckNormalTexture(Material material, CurrentTexture current, OriginalTexture original, Resource captured,
            string manifestPath, HashSet<string> proofs)
        {
            Require(current?.fields != null && original != null && original.status == "exported" && captured?.descriptor != null,
                "Missing original/current normal texture contract.");
            CheckProof(current.asset, proofs); CheckProof(current.meta, proofs); CheckProof(captured.descriptorFile, proofs);
            var payload = new Proof { path = Path.Combine(Path.GetDirectoryName(manifestPath), original.relativePath), bytes = original.bytes, sha256 = original.sha256.ToLowerInvariant() };
            CheckProof(payload, proofs);
            var texture = material.GetTexture("_BumpMap") as Texture2D;
            var fields = current.fields;
            Require(texture != null && AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(texture)) == current.GUID
                && string.Equals(Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName, AssetDatabase.GetAssetPath(texture))),
                    Path.GetFullPath(current.asset.path), StringComparison.OrdinalIgnoreCase)
                && texture.width == original.width && texture.height == original.height && texture.mipmapCount == original.mipCount
                && texture.width == fields.m_Width && texture.height == fields.m_Height && texture.mipmapCount == fields.m_MipCount
                && texture.format == (TextureFormat)original.formatId && texture.format == (TextureFormat)fields.m_TextureFormat
                && GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat) == original.sRGB && fields.m_ColorSpace == (original.sRGB ? 1 : 0)
                && fields.m_MipsStripped == 0 && fields.m_IgnoreMipmapLimit == 1
                && int.Parse(captured.descriptor.width) == original.width && int.Parse(captured.descriptor.height) == original.height
                && int.Parse(captured.descriptor.mips) == original.mipCount
                && captured.descriptor.format == (original.formatId == (int)TextureFormat.BC5 ? "BC5_UNORM" : original.sRGB ? "BC7_UNORM_SRGB" : "BC7_UNORM")
                && current.payloadBytes == original.bytes && current.payloadSHA256.Equals(original.sha256, StringComparison.OrdinalIgnoreCase),
                "Normal texture GUID/format/mips/color-space/source payload identity mismatch: " + material.name);
            var serialized = new SerializedObject(texture);
            Require(serialized.FindProperty("m_MipsStripped")?.intValue == 0 && serialized.FindProperty("m_IgnoreMipmapLimit")?.boolValue == true
                && texture.activeMipmapLimit == 0 && texture.isReadable, "Normal texture mip residency/readable payload changed.");
            if (proofs.Add("live-normal:" + texture.GetInstanceID() + ":" + current.payloadSHA256))
            {
                byte[] raw = texture.GetRawTextureData();
                Require(raw.Length == original.bytes && Hash(raw).Equals(original.sha256, StringComparison.OrdinalIgnoreCase),
                    "Actual material normal CPU texture payload differs from original bytes.");
            }
        }

        static uint FloatBits(float value) => BitConverter.ToUInt32(BitConverter.GetBytes(value), 0);
        static bool OnlyDefaultDTOFields(object value)
        {
            if (value == null) return true;
            if (value is string text) return string.IsNullOrEmpty(text);
            if (value is Array array) return array.Length == 0;
            Type type = value.GetType();
            if (type.IsValueType) return value.Equals(Activator.CreateInstance(type));
            return type.GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)
                .All(field => OnlyDefaultDTOFields(field.GetValue(value)));
        }

        static string ExtractDrawObject(string json, int sourceEvent)
        {
            int key = json.IndexOf("\"draws\":", StringComparison.Ordinal);
            Require(key >= 0, "Original source normal draw array is missing.");
            int index = json.IndexOf('[', key) + 1;
            Require(index > 0, "Malformed original source normal draw array.");
            while (index < json.Length)
            {
                while (index < json.Length && (char.IsWhiteSpace(json[index]) || json[index] == ',')) index++;
                if (index >= json.Length || json[index] == ']') break;
                Require(json[index] == '{', "Malformed original source normal draw row.");
                string row = ExtractObjectAt(json, index);
                if (JsonUtility.FromJson<NormalDraw>(row).sourceEvent == sourceEvent) return row;
                index += row.Length;
            }
            throw new InvalidOperationException("Original source normal draw row missing: " + sourceEvent);
        }

        static string ExtractObject(string json, string property)
        {
            int key = json.IndexOf("\"" + property + "\":", StringComparison.Ordinal);
            Require(key >= 0, "Source normal route object missing: " + property);
            return ExtractObjectAt(json, json.IndexOf('{', key));
        }

        static string ExtractObjectAt(string json, int start)
        {
            int depth = 0; bool quoted = false, escaped = false;
            for (int index = start; index >= 0 && index < json.Length; ++index)
            {
                char value = json[index];
                if (quoted) { if (escaped) escaped = false; else if (value == '\\') escaped = true; else if (value == '"') quoted = false; continue; }
                if (value == '"') quoted = true;
                else if (value == '{') depth++;
                else if (value == '}' && --depth == 0) return json.Substring(start, index - start + 1);
            }
            throw new InvalidOperationException("Malformed source normal route object.");
        }

        static void CheckClipInputs(Material material, SourceDraw draw, byte[] sourceCB)
        {
            var input = draw.currentTargetClipInputs;
            Require(input != null, "Missing source clip eligibility: " + material.name);
            Require(draw.clipCount == (draw.clips?.Length ?? 0) && draw.clipCount == (draw.clipMode == 0 ? 0 : 1), "Unexpected original fragment discard contract.");
            if (draw.clipMode == 1)
            {
                CheckTexture(material, "_BaseMap", input.BaseMap);
                Require(draw.clips[0].kind == "BaseMapAlphaTimesBaseColorAlpha" && material.GetFloat("_AlphaClip") == 1
                    && material.GetFloat("_Cutoff") == draw.clips[0].threshold && material.GetColor("_BaseColor").a == draw.clips[0].baseColorAlpha
                    && BitConverter.ToSingle(sourceCB, 36) == draw.clips[0].threshold && BitConverter.ToSingle(sourceCB, 108) == draw.clips[0].baseColorAlpha,
                    "Base-alpha PreGB source threshold/alpha changed: " + material.name);
            }
            else if (draw.clipMode == 2)
            {
                CheckTexture(material, "_HairBrowMask", input.HairBrowMask);
                Require(draw.clips[0].kind == "BrowMaskRed" && material.GetFloat("_HairBrowMaskThreshold") == draw.clips[0].threshold
                    && BitConverter.ToSingle(sourceCB, 192) == draw.clips[0].threshold, "Brow PreGB source threshold changed.");
            }
        }

        static void CheckTexture(Material material, string property, Tex source, bool checkST = true)
        {
            Require(source != null && source.scale?.Length == 2 && source.offset?.Length == 2, "Missing audited texture slot: " + property);
            var serialized = new SerializedObject(material);
            var textures = serialized.FindProperty("m_SavedProperties.m_TexEnvs");
            Object stored = null;
            for (int index = 0; index < textures.arraySize; ++index)
            {
                var pair = textures.GetArrayElementAtIndex(index);
                if (pair.FindPropertyRelative("first").stringValue == property)
                    stored = pair.FindPropertyRelative("second").FindPropertyRelative("m_Texture").objectReferenceValue;
            }
            string actualGUID = stored == null ? null : AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(stored));
            Require((actualGUID ?? string.Empty) == (source.guid ?? string.Empty) && (!checkST
                || material.GetTextureScale(property).Equals(new Vector2(source.scale[0], source.scale[1]))
                && material.GetTextureOffset(property).Equals(new Vector2(source.offset[0], source.offset[1]))),
                "Audited texture/ST changed: " + material.name + "/" + property);
        }

        static bool HasSourceBias(GameObject actor, Renderer renderer)
        {
            bool direct = actor.GetComponentsInChildren<EndfieldSurfaceInputsPublisher>(true).Any(publisher => publisher.enabled
                && (publisher.targetRenderers ?? Array.Empty<Renderer>()).Contains(renderer) && publisher.nativeMipBiasEnabled
                && publisher.nativeMipBias == -1 && !string.IsNullOrWhiteSpace(publisher.nativeMipBiasEvidence));
            bool lighting = actor.GetComponentsInChildren<EndfieldIlluminationPublisher>(true).Any(publisher => publisher.enabled
                && (publisher.targetRenderers ?? Array.Empty<Renderer>()).Contains(renderer) && publisher.profile != null
                && publisher.profile.CanPublish(out _) && publisher.profile.nativeSurfaceMipBiasEnabled && publisher.profile.nativeSurfaceMipBias == -1
                && !string.IsNullOrWhiteSpace(publisher.profile.nativeSurfaceMipBiasEvidence)
                && (publisher.verifiedPaletteOrigin != null && !string.IsNullOrWhiteSpace(publisher.paletteOriginEvidence) || publisher.permitGeometricProbeAdapter));
            return direct || lighting;
        }

        static MaterialSnapshot Snapshot(Material material)
        {
            var result = new MaterialSnapshot { material = material, dirty = EditorUtility.IsDirty(material), values = new float[Properties.Length],
                storedValues = new float[Properties.Length], stored = new bool[Properties.Length] };
            var floats = new SerializedObject(material).FindProperty("m_SavedProperties.m_Floats");
            for (int index = 0; index < Properties.Length; ++index)
            {
                result.values[index] = material.GetFloat(Properties[index]);
                int found = 0;
                for (int entry = 0; entry < floats.arraySize; ++entry)
                {
                    var pair = floats.GetArrayElementAtIndex(entry);
                    if (pair.FindPropertyRelative("first").stringValue != Properties[index]) continue;
                    result.stored[index] = true; result.storedValues[index] = pair.FindPropertyRelative("second").floatValue; ++found;
                }
                Require(found <= 1, "Duplicate saved native PreGB material scalar: " + material.name);
            }
            return result;
        }

        static void Restore(MaterialSnapshot snapshot)
        {
            for (int index = 0; index < Properties.Length; ++index) snapshot.material.SetFloat(Properties[index], snapshot.values[index]);
            var serialized = new SerializedObject(snapshot.material);
            var floats = serialized.FindProperty("m_SavedProperties.m_Floats");
            for (int entry = floats.arraySize - 1; entry >= 0; --entry)
            {
                var pair = floats.GetArrayElementAtIndex(entry);
                int index = Array.IndexOf(Properties, pair.FindPropertyRelative("first").stringValue);
                if (index < 0) continue;
                if (snapshot.stored[index]) pair.FindPropertyRelative("second").floatValue = snapshot.storedValues[index];
                else floats.DeleteArrayElementAtIndex(entry);
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            if (snapshot.dirty) EditorUtility.SetDirty(snapshot.material); else EditorUtility.ClearDirty(snapshot.material);
            for (int index = 0; index < Properties.Length; ++index)
                Require(snapshot.material.GetFloat(Properties[index]) == snapshot.values[index], "Native PreGB material rollback mismatch.");
        }

        static byte[] CheckWindow(Window window, HashSet<string> paths)
        {
            Require(window != null && window.offsetBytes >= 0 && window.lengthBytes > 0, "Missing original PreGB CB physical window.");
            CheckProof(window.pool, paths);
            byte[] data = new byte[window.lengthBytes];
            using (var stream = File.OpenRead(window.pool.path))
            {
                stream.Position = window.offsetBytes;
                int total = 0, count;
                while (total < data.Length && (count = stream.Read(data, total, data.Length - total)) > 0) total += count;
                Require(total == data.Length, "Short original PreGB physical window.");
            }
            Require(Hash(data) == window.windowSHA256, "Original PreGB CB window changed.");
            return data;
        }
        static void CheckProof(Proof proof, HashSet<string> paths)
        {
            Require(proof != null && !string.IsNullOrEmpty(proof.path) && File.Exists(proof.path), "Original PreGB proof file is missing.");
            if (!paths.Add(proof.path + "|" + proof.sha256)) return;
            using (var stream = File.OpenRead(proof.path))
            using (var sha = SHA256.Create())
                Require(stream.Length == proof.bytes && Hex(sha.ComputeHash(stream)) == proof.sha256.ToLowerInvariant(), "Original PreGB proof changed: " + proof.path);
        }
        static string Hash(byte[] data) { using var sha = SHA256.Create(); return Hex(sha.ComputeHash(data)); }
        static string Hex(byte[] data) => BitConverter.ToString(data).Replace("-", "").ToLowerInvariant();
        static void Require(bool valid, string reason) { if (!valid) throw new InvalidOperationException(reason); }
    }
}
