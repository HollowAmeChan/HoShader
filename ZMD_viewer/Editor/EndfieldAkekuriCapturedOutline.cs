using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Installs the captured Akekuri native523 transparent Outline gate
    /// and its ordered private-depth route. This is producer/consumer wiring,
    /// not frame-parity acceptance; scene saving remains the caller's decision.</summary>
    public static class EndfieldAkekuriCapturedOutline
    {
        public const string CharacterId = "chr_0019_karin";
        public const string OrderedRendererPath = "Assets/EndfieldPreview/Viewer/AkekuriRenderer.asset";
        public const string SourceLogSHA256 = "087046698775880256393f28a66f69881841e9913d9ef2abe948d06449695a18";
        const string DefaultRendererPath = "Assets/EndfieldPreview/PreviewRenderer.asset";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string HairLayer = "Endfield Akekuri Late Hair";
        const int HairTSlot = 1;
        const string Evidence = "Akekuri capture2 031607: cards94/95, hair PreDepth96/multiply97, HairT99 PSaffb068246254faa, "
            + "Outline100 PS5c9fcb65273d35f5; same41901-index draw/IB and inherited blend, stencilRef16, shared DSVc5057d7e from93 through102.";
        public const string Scope = "Akekuri native523 transparent Outline wiring: early cards then shared-material HairT Forward and dedicated native Outline, "
            + "then depth publication before ordinary Fur. A configured shader gate does not prove current-camera input validity or rendered parity. "
            + "Source draw98 (PS45cb546505b973ea) is unidentified and Floor101 between Outline100/Fur102 is not restored. "
            + "No original-frame, full transparent-order or source MRT parity claim.";

        public sealed class Configuration
        {
            public SkinnedMeshRenderer Hair { get; internal set; }
            public Material HairT { get; internal set; }
            public EndfieldCharacterOverlay Overlay { get; internal set; }
            public UniversalRendererData OrderedRenderer { get; internal set; }
            public int RendererIndex { get; internal set; }
            public bool SourceOrderReady { get; internal set; }
            /// <summary>Reports selected shader/pass wiring only; not source-frame,
            /// producer-resource, current-camera or successful-render parity.</summary>
            public bool NativeOutlineConsumerReady => HairT != null && HairT.HasProperty("_OutlineNative")
                && HairT.GetFloat("_OutlineNative") == 1f && HairT.FindPass("EndfieldLateHairOutline") >= 0
                && HairT.GetShaderPassEnabled("EndfieldLateHairOutline");
            public string Boundary => Scope;
        }

        [Serializable] sealed class SourceFloat { public string name; public float value; }
        [Serializable] sealed class SourceMaterial { public string name; public SourceFloat[] floats; }
        [Serializable] sealed class SourceDocument { public SourceMaterial[] materials; }

        /// <summary>Call outside rendering after selecting Akekuri and installing its own captured inputs.
        /// Mutates the shared HairT material, actor/camera/Overlay, project layer, renderer data and pipeline list.
        /// May create AkekuriRenderer.asset. No SaveScene/SaveAssets is called. On failure the old renderable
        /// configuration is restored; a newly copied, unregistered renderer asset may remain for review.</summary>
        public static Configuration Configure(EndfieldViewerCharacter entry, string captureDirectory)
            => ConfigureCore(entry, captureDirectory, null);

        // The private checkpoint is an offline-candidate fault-injection seam.
        // Normal Configure passes null. Tests can invoke this method reflectively
        // without introducing a public runtime switch or an environment hook.
        static Configuration ConfigureCore(EndfieldViewerCharacter entry, string captureDirectory, Action<string> checkpoint)
        {
            var actor = entry?.root;
            var camera = entry?.controls?.previewCamera;
            Require(entry?.definition?.characterId == CharacterId && actor != null && camera != null
                && actor.scene.IsValid() && actor.scene == camera.gameObject.scene && actor.activeInHierarchy
                && !string.IsNullOrWhiteSpace(captureDirectory),
                "Select the existing Akekuri actor and its camera in the already-loaded Viewer scene.");
            ValidateCapturedSequence(captureDirectory);
            ValidateSourceAuthoring();
            var renderers = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var hair = renderers.Single(renderer => renderer.name == "S_actor_karin_hair_01_lod0");
            var eyes = renderers.Single(renderer => renderer.name == "S_actor_karin_eyeshadow_01_lod0");
            var card = renderers.Single(renderer => renderer.name == "S_actor_karin_hairshadow_01_lod0");
            Require(hair.sharedMesh != null && hair.sharedMesh.subMeshCount == 1 && hair.sharedMaterials.Length == 2
                && hair.sharedMaterials[0]?.name == "M_actor_karin_hair_01"
                && hair.sharedMaterials[1]?.name == "M_actor_karin_hairt_01"
                && hair.sharedMesh.GetIndexCount(0) == 41901,
                "The formal Hair/HairT submesh pair differs from source draw99/100.");
            Material material = hair.sharedMaterials[HairTSlot];
            Require(material.shader != null && material.shader.name == CharacterShader
                && material.GetFloat("_MaterialType") == 3 && material.GetFloat("_Surface") == 1
                && material.renderQueue == 2985 && material.GetFloat("_ZWrite") == 1
                && material.GetFloat("_ZTest") == (float)CompareFunction.Less
                && material.GetFloat("_OutlineStrength") == 1 && material.GetFloat("_OutlineWidth") == .5f
                && material.GetFloat("_NativeIllumination") == 1
                && material.GetFloat("_SrcBlend") == (float)BlendMode.SrcAlpha
                && material.GetFloat("_DstBlend") == (float)BlendMode.OneMinusSrcAlpha
                && material.GetFloat("_AlphaSrcBlend") == (float)BlendMode.One
                && material.GetFloat("_AlphaDstBlend") == (float)BlendMode.OneMinusSrcAlpha
                && material.FindPass("ForwardLit") >= 0 && material.FindPass("EndfieldLateHairOutline") >= 0
                && material.FindPass("EndfieldOverlayDepthBridge") >= 0
                && material.GetShaderPassEnabled("ForwardLit") && material.GetShaderPassEnabled("UniversalForwardOnly")
                && !material.GetShaderPassEnabled("DepthOnly") && !material.GetShaderPassEnabled("DepthNormalsOnly")
                && !material.GetShaderPassEnabled("ShadowCaster"),
                "HairT needs the audited source transparent state and native light inputs; _Outline=0 is not an enable gate.");
            ValidateEarlyHelpers(eyes, card);
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>();
            Require(overlay != null && overlay.isActiveAndEnabled && overlay.visualEnabled && overlay.subject == actor.transform,
                "Configure the existing native Akekuri Overlay before migrating its scheduler.");
            var overlaySerialized = new SerializedObject(overlay);
            Require(!string.IsNullOrWhiteSpace(overlay.sourceFogEvidence)
                && !string.IsNullOrWhiteSpace(overlaySerialized.FindProperty("earlyPreDepthEvidence").stringValue),
                "Migration requires the existing captured fog and early shared-depth evidence.");
            // Everything below this snapshot, including the existing validation
            // publishers' MPB writes, belongs to the same failed-or-committed operation.
            var transaction = MigrationSnapshot.Preflight(actor, camera, hair, material, overlay);
            try
            {
                ValidateNativeDependencies(actor, camera, hair, eyes, card, captureDirectory);
                checkpoint?.Invoke("after-native-publication");
                // The old early bridge existed only to give ordinary HairT draw99 the card96 depth.
                // Manual HairT99 uses that same private D32S8 directly, so the two contracts stay exclusive.
                overlay.SetEarlyPreDepthContract(false, Evidence + "; replaced early publication with same-private-depth HairT ownership.");
                checkpoint?.Invoke("after-early-off");
                EndfieldLaevatainSceneSetup.ConfigureLateHairRenderer(camera, hair, HairTSlot, overlay,
                    OrderedRendererPath, HairLayer, Evidence);
                checkpoint?.Invoke("after-late-route");
                var ordered = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(OrderedRendererPath);
                RequireFeatures(ordered);
                int layer = 1 << hair.gameObject.layer;
                Require((ordered.transparentLayerMask.value & layer) == 0
                    && (ordered.opaqueLayerMask.value & layer) != 0 && (ordered.prepassLayerMask.value & layer) != 0
                    && (camera.cullingMask & layer) != 0,
                    "Only ordinary transparent HairT must be excluded; opaque Hair and prepasses retain their source route.");

                // Keep the same material and Forward pass for explicit DrawRenderer; exclude the ordinary outline route.
                material.SetFloat("_OutlineNative", 1);
                material.SetFloat("_LateHairOutlineNativeAlpha", 1);
                material.SetShaderPassEnabled("CharacterOutline", false);
                material.SetShaderPassEnabled("SRPDefaultUnlit", false);
                material.SetShaderPassEnabled("EndfieldLateHairOutline", true);
                EditorUtility.SetDirty(material);
                EditorUtility.SetDirty(overlay);
                PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
                checkpoint?.Invoke("after-material-state");
                var pipeline = UniversalRenderPipeline.asset;
                int index = Array.IndexOf(pipeline.rendererDataList.ToArray(), ordered);
                Require(index >= 0 && ReferenceEquals(pipeline.GetRenderer(index), camera.GetUniversalAdditionalCameraData().scriptableRenderer),
                    "The current Akekuri camera must select its registered ordered renderer.");
                checkpoint?.Invoke("after-postconditions");
                Debug.Log("ZMD_AKEKURI_OUTLINE_SCHEDULER_CONFIGURED earlyCards3, preDepth1, sharedMaterialHairT99/Outline100; " + Scope);
                return new Configuration { Hair = hair, HairT = material, Overlay = overlay,
                    OrderedRenderer = ordered, RendererIndex = index, SourceOrderReady = true };
            }
            catch (Exception failure)
            {
                var rollbackErrors = transaction.Rollback();
                if (transaction.RetainedNewRendererAsset)
                {
                    failure.Data["EndfieldRetainedRendererAsset"] = OrderedRendererPath;
                    Debug.LogWarning("Akekuri late-Hair migration failed. "
                        + (rollbackErrors.Count == 0 ? "The old renderable configuration was restored. "
                            : "Rollback reported errors; inspect the configuration before rendering. ")
                        + "New renderer file/metadata remains at " + OrderedRendererPath
                        + ". This operation does not delete files.");
                }
                if (rollbackErrors.Count != 0)
                    throw new AggregateException("Akekuri migration failed and rollback also reported errors; inspect the preserved assets.",
                        new[] { failure }.Concat(rollbackErrors));
                throw;
            }
        }


        /// <summary>Logical rendering-state rollback, not a disk snapshot or a
        /// promise to preserve already-disposed URP renderer instances. No files
        /// are deleted, saved or reverted through another process.</summary>
        sealed class MigrationSnapshot
        {
            readonly Camera camera;
            readonly UniversalAdditionalCameraData cameraData;
            readonly SkinnedMeshRenderer hair;
            readonly Material material;
            readonly EndfieldCharacterOverlay overlay;
            readonly UniversalRenderPipelineAsset pipeline;
            readonly UnityEngine.Object tagManager;
            readonly UniversalRendererData oldOrdered;
            readonly int oldCameraMask, oldCameraRenderer, oldHairLayer;
            readonly int oldPrepassMask, oldOpaqueMask, oldTransparentMask;
            readonly int defaultPrepassMask, defaultOpaqueMask, defaultTransparentMask;
            readonly float oldNativeAlpha, oldNativeOutline;
            readonly bool[] oldMaterialPasses;
            readonly string[] oldLayerNames;
            readonly UnityEngine.Object[] oldRendererList;
            readonly bool oldEarly;
            readonly string oldEarlyEvidence, oldLateEvidence;
            readonly UnityEngine.Object oldLateRenderer;
            readonly int oldLateSlot, oldLateIndex;
            readonly bool orderedFileExisted;
            readonly System.Collections.Generic.List<BlockState> blocks = new();
            readonly System.Collections.Generic.Dictionary<UnityEngine.Object, bool> dirtyBefore = new();
            readonly System.Collections.Generic.Dictionary<GameObject, PropertyModification[]> prefabBefore = new();
            static readonly string[] MaterialPasses = { "CharacterOutline", "SRPDefaultUnlit", "EndfieldLateHairOutline" };
            public bool RetainedNewRendererAsset { get; private set; }

            sealed class BlockState
            {
                public Renderer renderer;
                public MaterialPropertyBlock common;
                public MaterialPropertyBlock[] slots;
            }

            public static MigrationSnapshot Preflight(GameObject actor, Camera camera, SkinnedMeshRenderer hair,
                Material material, EndfieldCharacterOverlay overlay)
            {
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                var normal = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(DefaultRendererPath);
                Require(pipeline != null && ReferenceEquals(pipeline, UniversalRenderPipeline.asset)
                    && normal != null && pipeline.rendererDataList.ToArray().Contains(normal),
                    "The current Viewer pipeline must already register the original renderer.");
                RequireFeatures(normal);
                var additional = camera.GetComponent<UniversalAdditionalCameraData>();
                Require(additional != null, "Do not create an AdditionalCameraData component during late-Hair migration.");
                Require(material.HasProperty("_OutlineNative") && material.HasProperty("_OutlineTintEnable")
                    && material.HasProperty("_OutlineTintColor"), "Compile the captured native Outline shader properties before migration.");
                Color tint = material.GetColor("_OutlineTintColor");
                Require(material.GetFloat("_OutlineTintEnable") == 0 && tint.r == 0 && tint.g == 0 && tint.b == 0 && tint.a == 0,
                    "The selected capture has TintEnable0/TintColor0; migration does not silently overwrite a different tint variant.");
                Require(AssetDatabase.IsValidFolder(Path.GetDirectoryName(OrderedRendererPath).Replace('\\', '/')),
                    "The existing Viewer asset folder is required; migration does not create directories.");
                var main = AssetDatabase.LoadMainAssetAtPath(OrderedRendererPath);
                var ordered = main as UniversalRendererData;
                Require(main == null || ordered != null, "The ordered renderer path is occupied by another asset type.");
                Require(main != null || !File.Exists(OrderedRendererPath) && !File.Exists(OrderedRendererPath + ".meta"),
                    "An existing renderer file/metadata is not loadable; preflight will not overwrite it.");
                if (ordered != null) RequireFeatures(ordered);

                var tag = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").FirstOrDefault();
                Require(tag != null, "TagManager is unavailable.");
                var tags = new SerializedObject(tag);
                var layers = tags.FindProperty("layers");
                Require(layers != null && layers.arraySize >= 32, "The project layer table is invalid.");
                var names = Enumerable.Range(0, layers.arraySize).Select(i => layers.GetArrayElementAtIndex(i).stringValue).ToArray();
                Require(names.Count(name => name == HairLayer) <= 1, "The late-Hair layer name is ambiguous.");
                int layer = Array.IndexOf(names, HairLayer);
                if (layer < 0) layer = Array.FindIndex(names, 8, name => string.IsNullOrEmpty(name));
                Require(layer >= 8, "The Viewer has no unused user layer for captured Akekuri HairT.");
                int mask = 1 << layer;
                Require((normal.prepassLayerMask.value & mask) != 0 && (normal.opaqueLayerMask.value & mask) != 0
                    && (normal.transparentLayerMask.value & mask) != 0,
                    "The original Viewer renderer must keep the chosen layer in every ordinary route.");
                Require(!UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Any(renderer => renderer != hair && renderer.gameObject.layer == layer),
                    "The chosen late-Hair layer is already used by another loaded renderer.");
                Require(hair.transform.IsChildOf(overlay.subject) && HairTSlot < hair.sharedMaterials.Length
                    && !string.IsNullOrWhiteSpace(Evidence), "The existing late-Hair setter preconditions are not satisfied.");
                return new MigrationSnapshot(actor, camera, additional, hair, material, overlay, pipeline, normal, ordered, tag, names);
            }

            MigrationSnapshot(GameObject actor, Camera camera, UniversalAdditionalCameraData cameraData,
                SkinnedMeshRenderer hair, Material material, EndfieldCharacterOverlay overlay,
                UniversalRenderPipelineAsset pipeline, UniversalRendererData normal, UniversalRendererData ordered,
                UnityEngine.Object tagManager, string[] layerNames)
            {
                this.camera = camera; this.cameraData = cameraData; this.hair = hair;
                this.material = material; this.overlay = overlay; this.pipeline = pipeline;
                this.tagManager = tagManager; oldOrdered = ordered; oldLayerNames = layerNames;
                orderedFileExisted = File.Exists(OrderedRendererPath);
                oldCameraMask = camera.cullingMask; oldHairLayer = hair.gameObject.layer;
                oldCameraRenderer = new SerializedObject(cameraData).FindProperty("m_RendererIndex").intValue;
                oldNativeAlpha = material.GetFloat("_LateHairOutlineNativeAlpha");
                oldNativeOutline = material.GetFloat("_OutlineNative");
                oldMaterialPasses = MaterialPasses.Select(material.GetShaderPassEnabled).ToArray();
                defaultPrepassMask = normal.prepassLayerMask.value; defaultOpaqueMask = normal.opaqueLayerMask.value;
                defaultTransparentMask = normal.transparentLayerMask.value;
                if (ordered != null)
                {
                    oldPrepassMask = ordered.prepassLayerMask.value; oldOpaqueMask = ordered.opaqueLayerMask.value;
                    oldTransparentMask = ordered.transparentLayerMask.value;
                }
                var list = new SerializedObject(pipeline).FindProperty("m_RendererDataList");
                oldRendererList = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                var state = new SerializedObject(overlay);
                oldEarly = state.FindProperty("publishEarlyPreDepth").boolValue;
                oldEarlyEvidence = state.FindProperty("earlyPreDepthEvidence").stringValue;
                oldLateRenderer = state.FindProperty("lateHairRenderer").objectReferenceValue;
                oldLateSlot = state.FindProperty("lateHairMaterialSlot").intValue;
                oldLateIndex = state.FindProperty("lateHairRendererIndex").intValue;
                oldLateEvidence = state.FindProperty("lateHairEvidence").stringValue;
                foreach (var value in new UnityEngine.Object[] { camera, cameraData, hair.gameObject, material, overlay, pipeline, tagManager, ordered })
                    if (value != null) dirtyBefore[value] = EditorUtility.IsDirty(value);
                foreach (var value in new[] { camera.gameObject, hair.gameObject, overlay.gameObject })
                {
                    var root = PrefabUtility.GetOutermostPrefabInstanceRoot(value);
                    if (root != null && !prefabBefore.ContainsKey(root))
                        prefabBefore[root] = Clone(PrefabUtility.GetPropertyModifications(root));
                }
                var illumination = actor.GetComponent<EndfieldIlluminationPublisher>();
                var punctual = actor.GetComponent<EndfieldPunctualPublisher>();
                var targets = actor.GetComponentsInChildren<Renderer>(true)
                    .Concat(illumination != null ? illumination.targetRenderers ?? Array.Empty<Renderer>() : Array.Empty<Renderer>())
                    .Concat(punctual != null ? punctual.targetRenderers ?? Array.Empty<Renderer>() : Array.Empty<Renderer>());
                foreach (var renderer in targets.Where(value => value != null).Distinct())
                {
                    var block = new BlockState { renderer = renderer, common = new MaterialPropertyBlock(),
                        slots = new MaterialPropertyBlock[renderer.sharedMaterials.Length] };
                    renderer.GetPropertyBlock(block.common);
                    for (int slot = 0; slot < block.slots.Length; slot++)
                    { block.slots[slot] = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block.slots[slot], slot); }
                    blocks.Add(block);
                }
            }

            public System.Collections.Generic.List<Exception> Rollback()
            {
                var errors = new System.Collections.Generic.List<Exception>();
                void Restore(Action action) { try { action(); } catch (Exception error) { errors.Add(error); } }
                Restore(() =>
                {
                    var state = new SerializedObject(overlay);
                    state.FindProperty("publishEarlyPreDepth").boolValue = oldEarly;
                    state.FindProperty("earlyPreDepthEvidence").stringValue = oldEarlyEvidence;
                    state.FindProperty("lateHairRenderer").objectReferenceValue = oldLateRenderer;
                    state.FindProperty("lateHairMaterialSlot").intValue = oldLateSlot;
                    state.FindProperty("lateHairRendererIndex").intValue = oldLateIndex;
                    state.FindProperty("lateHairEvidence").stringValue = oldLateEvidence;
                    state.ApplyModifiedPropertiesWithoutUndo();
                });
                Restore(() => cameraData.SetRenderer(oldCameraRenderer));
                Restore(() => camera.cullingMask = oldCameraMask);
                Restore(() => hair.gameObject.layer = oldHairLayer);
                Restore(() =>
                {
                    material.SetFloat("_LateHairOutlineNativeAlpha", oldNativeAlpha);
                    material.SetFloat("_OutlineNative", oldNativeOutline);
                    for (int i = 0; i < MaterialPasses.Length; i++) material.SetShaderPassEnabled(MaterialPasses[i], oldMaterialPasses[i]);
                });
                Restore(() =>
                {
                    var state = new SerializedObject(pipeline);
                    var list = state.FindProperty("m_RendererDataList"); list.arraySize = oldRendererList.Length;
                    for (int i = 0; i < oldRendererList.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = oldRendererList[i];
                    state.ApplyModifiedPropertiesWithoutUndo();
                });
                Restore(() =>
                {
                    var ordered = oldOrdered != null ? oldOrdered : AssetDatabase.LoadAssetAtPath<UniversalRendererData>(OrderedRendererPath);
                    if (ordered != null)
                    {
                        ordered.prepassLayerMask = oldOrdered != null ? oldPrepassMask : defaultPrepassMask;
                        ordered.opaqueLayerMask = oldOrdered != null ? oldOpaqueMask : defaultOpaqueMask;
                        ordered.transparentLayerMask = oldOrdered != null ? oldTransparentMask : defaultTransparentMask;
                        EditorUtility.SetDirty(ordered);
                    }
                });
                Restore(() =>
                {
                    var state = new SerializedObject(tagManager); var layers = state.FindProperty("layers");
                    Require(layers.arraySize == oldLayerNames.Length, "The layer table changed size during migration rollback.");
                    for (int i = 8; i < layers.arraySize; i++)
                    {
                        var slot = layers.GetArrayElementAtIndex(i);
                        if (slot.stringValue != HairLayer || oldLayerNames[i] == HairLayer) continue;
                        Require(string.IsNullOrEmpty(oldLayerNames[i]), "A newly claimed layer is not owned by this migration.");
                        slot.stringValue = oldLayerNames[i];
                    }
                    state.ApplyModifiedPropertiesWithoutUndo();
                });
                foreach (var block in blocks) Restore(() =>
                {
                    if (block.renderer == null) return;
                    block.renderer.SetPropertyBlock(block.common.isEmpty ? null : block.common);
                    Require(block.renderer.sharedMaterials.Length == block.slots.Length, "Material slot count changed during rollback.");
                    for (int slot = 0; slot < block.slots.Length; slot++)
                        block.renderer.SetPropertyBlock(block.slots[slot].isEmpty ? null : block.slots[slot], slot);
                });
                foreach (var pair in prefabBefore) Restore(() =>
                {
                    if (pair.Key != null) PrefabUtility.SetPropertyModifications(pair.Key, Clone(pair.Value));
                });
                // Do not hide a partially failed rollback by clearing dirtiness.
                // Scene dirtiness is never cleared or saved by this operation.
                if (errors.Count == 0)
                    foreach (var pair in dirtyBefore) Restore(() =>
                    {
                        if (pair.Key == null) return;
                        if (pair.Value) EditorUtility.SetDirty(pair.Key); else EditorUtility.ClearDirty(pair.Key);
                    });
                RetainedNewRendererAsset = !orderedFileExisted && (File.Exists(OrderedRendererPath) || File.Exists(OrderedRendererPath + ".meta"));
                return errors;
            }

            static PropertyModification[] Clone(PropertyModification[] values) => values == null ? Array.Empty<PropertyModification>()
                : values.Select(value => new PropertyModification { target = value.target, propertyPath = value.propertyPath,
                    value = value.value, objectReference = value.objectReference }).ToArray();
        }

        static void ValidateEarlyHelpers(SkinnedMeshRenderer eyes, SkinnedMeshRenderer card)
        {
            Require(eyes.sharedMesh != null && eyes.sharedMesh.subMeshCount == 1 && eyes.sharedMaterials.Length == 2
                && card.sharedMesh != null && card.sharedMesh.subMeshCount == 1 && card.sharedMaterials.Length == 1,
                "Akekuri requires the two same-submesh eye slots and one hair shadow card.");
            Check(eyes.sharedMaterials[0], "M_eyewhiteshadow_common_01", "T_actor_common_eyeshadow_01_M", false, false);
            Check(eyes.sharedMaterials[1], "M_eyeshadow_common_03", "T_actor_common_eyeshadow_02_M", true, false);
            Check(card.sharedMaterials[0], "M_hairshadow_common_03", null, false, true);
            static void Check(Material value, string name, string texture, bool iris, bool pre)
            {
                Require(value != null && value.name == name && value.shader != null && value.shader.name == CharacterShader
                    && value.GetFloat("_MaterialType") == 5 && value.GetFloat("_OverlayNative") == 1
                    && value.FindPass("EndfieldOverlay") >= 0 && value.FindPass("EndfieldOverlayPreDepth") >= 0
                    && value.GetShaderPassEnabled("EndfieldOverlay")
                    && value.GetFloat("_OverlayStencilRef") == (iris ? 20 : 4)
                    && value.GetFloat("_EnablePreDepthPass") == (pre ? 1 : 0)
                    && (!pre || value.GetShaderPassEnabled("EndfieldOverlayPreDepth"))
                    && value.GetFloat("_OverlayDisableDrawUnderHair") == (pre ? 0 : 1)
                    && value.GetFloat("_UseGrayAsAlpha") == (pre ? 0 : 1)
                    && value.GetFloat("_EnableSceneDepthClip") == 0 && value.GetFloat("_EnableVFXColorAdjustment") == 0
                    && value.GetFloat("_ShadowAngleRange") == (iris ? .0001f : 0)
                    && (value.rawRenderQueue < 0 ? 2900 : value.renderQueue) == (pre ? 2910 : 2900)
                    && (texture == null ? value.GetTexture("_BaseMap") == null || value.GetTexture("_BaseMap") == Texture2D.whiteTexture
                        : value.GetTexture("_BaseMap")?.name == texture),
                    "The existing early Overlay contract differs from source: " + name);
            }
        }

        static void ValidateNativeDependencies(GameObject actor, Camera camera, SkinnedMeshRenderer hair,
            SkinnedMeshRenderer eyes, SkinnedMeshRenderer card, string captureDirectory)
        {
            var illumination = actor.GetComponent<EndfieldIlluminationPublisher>();
            string reason = null;
            Require(illumination != null && illumination.isActiveAndEnabled && illumination.profile != null
                && illumination.profile.CanPublish(out reason) && illumination.profile.nativeDirectionalInputs
                && illumination.profile.nativeDirectionalDirection && illumination.profile.nativeSurfaceMipBiasEnabled
                && illumination.profile.nativeSurfaceMipBias == -1 && illumination.profile.characterParams[12] == new Vector4(1, 1, 1, 0)
                && (illumination.profile.sourceEvidence ?? "").StartsWith("Akekuri capture 2", StringComparison.Ordinal)
                && new Renderer[] { hair, eyes, card }.All(renderer => (illumination.targetRenderers ?? Array.Empty<Renderer>()).Contains(renderer))
                && illumination.verifiedPaletteOrigin != null && !illumination.permitGeometricProbeAdapter,
                "Akekuri's own source illumination, origin and surface SampleBias -1 are required: " + reason);
            var cube = illumination.profile.characterCubemap;
            Require(cube != null && cube.format == TextureFormat.BC6H && cube.width == 128 && cube.mipmapCount == 8,
                "The source CharInfo BC6H cubemap is missing.");
            var punctual = actor.GetComponent<EndfieldPunctualPublisher>();
            int[] kinds = { 0, 0, 3, 0, 1, 3, 4 };
            Require(punctual != null && punctual.isActiveAndEnabled && punctual.lights != null && punctual.lights.Length == 7
                && (punctual.targetRenderers ?? Array.Empty<Renderer>()).Contains(hair)
                && punctual.orderMode == EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter
                && !punctual.disableRimShadowOcclusionForPreview
                && !punctual.lights.Where((light, index) => light == null || !light.enabled || (int)light.nprKind != kinds[index]
                    || light.requiresShadow != (index == 2 || index == 5)
                    || index == 2 && light.shadowVisibilitySlice != 0 || index == 5 && light.shadowVisibilitySlice != 1).Any(),
                "Keep the seven actual Akekuri lights and shadow-dependent Rim records944/945.");
            Require(!actor.GetComponentsInChildren<EndfieldPunctualPublisher>(true).Any(writer => writer != punctual && writer.enabled
                    && (writer.targetRenderers ?? Array.Empty<Renderer>()).Contains(hair)),
                "Another punctual writer must not overwrite HairT's captured input.");
            var shadow = camera.GetComponent<EndfieldCharacterShadow>();
            var receiver = camera.GetComponent<EndfieldCharacterReceiver>();
            Require(shadow != null && shadow.isActiveAndEnabled && shadow.subject == actor.transform
                && shadow.punctualPublisher == punctual && shadow.enableRoleShadows && shadow.enablePunctualShadows
                && (shadow.capturedRoleEvidence ?? "").StartsWith("Akekuri capture 2", StringComparison.Ordinal)
                && (shadow.excludedCasterMaterials ?? Array.Empty<Material>()).Contains(hair.sharedMaterials[HairTSlot])
                && receiver != null && receiver.isActiveAndEnabled && receiver.subject == actor.transform && receiver.generateReceivers,
                "Actual current-camera role/Spot producers and opaque receiver classification are required.");
            byte[] sourceShadow = EndfieldCapturedLightingInputs.ReadWindow(Path.Combine(captureDirectory, "deduped", "f599c23e.buf"),
                151040, 6400, "461c11656e081a4ea24c99c20cb32ebd40966487a1f66c811fcd14e3af81fffe");
            var values = new SerializedObject(shadow).FindProperty("capturedShadowConstants");
            Require(values != null && values.arraySize == 395 * 4, "The actual captured role ShadowData is absent.");
            for (int index = 0; index < values.arraySize; index++)
                Require(BitConverter.SingleToInt32Bits(values.GetArrayElementAtIndex(index).floatValue) == BitConverter.ToInt32(sourceShadow, index * 4),
                    "The installed role ShadowData differs at float " + index + ".");
            illumination.Apply(camera);
            punctual.Apply(camera);
            Require(punctual.LastPublishedCount == 7 && punctual.TryGetShadowLights(camera, out var shadowLights, out reason)
                && shadowLights.Length == 2, "Captured light publication is invalid: " + reason);
        }

        static void ValidateSourceAuthoring()
        {
            string path = "Assets/EndfieldLocal/Akekuri/material_properties.json";
            Require(Hash(path) == "5880efb58d36b963528d47cb37c518b4be8d8946b4a8a4d142d00dcb0b69d8ec",
                "The source Akekuri material DTO has changed; reaudit its Outline gates.");
            var material = JsonUtility.FromJson<SourceDocument>(File.ReadAllText(path)).materials
                .Single(value => value.name == "M_actor_karin_hairt_01");
            float Value(string name) => material.floats.Single(value => value.name == name).value;
            Require(Value("_EnableOutline") == 1 && Value("_Outline") == 0 && Value("_OutlineTransparent") == 1,
                "Source _EnableOutline controls author enable; _Outline=0 must not disable actual captured draw100.");
        }

        static void ValidateCapturedSequence(string captureDirectory)
        {
            string path = Path.Combine(captureDirectory, "log.txt");
            Require(Hash(path) == SourceLogSHA256, "Use the frozen Akekuri capture2 log; event numbers are not portable across captures.");
            string[] lines = File.ReadAllLines(path);
            int Draw(int number) => Array.FindIndex(lines, line => line.StartsWith(number.ToString("D6") + " Draw", StringComparison.Ordinal));
            int start = Draw(93), forward = Draw(99), outline = Draw(100), fur = Draw(102);
            Require(start >= 0 && start < forward && forward < outline && outline < fur,
                "The source draw93/HairT99/Outline100/Fur102 ordering changed.");
            Require(lines[forward].Substring(7) == lines[outline].Substring(7)
                && lines[forward].Contains("IndexCountPerInstance:41901"),
                "The source HairT99/Outline100 draw arguments changed.");
            Require(LastBeforeDraw(99, "PSSetShader", forward).Contains("hash=affb068246254faa"),
                "Source HairT99 must bind PSaffb068246254faa before its draw.");
            Require(LastBeforeDraw(100, "PSSetShader", outline).Contains("hash=5c9fcb65273d35f5"),
                "Source Outline100 must bind PS5c9fcb65273d35f5 before its draw.");
            Require(LastBeforeDraw(100, "OMSetDepthStencilState", outline).Contains("StencilRef:16"),
                "Source Outline100 stencil reference changed.");
            Require(!lines.Skip(forward + 1).Take(outline - forward - 1).Any(line => line.Contains(" OMSetBlendState(")),
                "Source Outline100 no longer inherits HairT99's blend state.");
            Require(!lines.Skip(start + 1).Take(fur - start - 1).Any(line => Regex.IsMatch(line,
                @"^\d{6} (OMSetRenderTargets(?:AndUnorderedAccessViews)?|ClearDepthStencilView|ClearState)\(")),
                "The source shared depth/render-target interval was cleared or rebound.");
            // These reflected values are absent from this material DTO's saved
            // overrides. Use the real draw100 material window, not an invented
            // alias/default authoring property, to bound the selected tint gate.
            byte[] sourceMaterial = EndfieldCapturedLightingInputs.ReadWindow(
                Path.Combine(captureDirectory, "deduped", "3b554f85.buf"), 57088, 512,
                "0ee438b26e534fe71af29288fd3942a8abf3f643f6e57312c6568daa98692dc4");
            Require(BitConverter.ToSingle(sourceMaterial, 236) == 0
                && Enumerable.Range(0, 4).All(index => BitConverter.ToSingle(sourceMaterial, 240 + index * 4) == 0),
                "Captured native523 TintEnable/TintColor changed; reaudit the source variant.");
            string LastBeforeDraw(int number, string command, int drawLine)
            {
                // The opening parenthesis is part of the command identity:
                // PSSetShaderResources must never match PSSetShader. Also do
                // not accept a same-event restore recorded after the draw.
                string prefix = number.ToString("D6") + " " + command + "(";
                string value = lines.Take(drawLine).LastOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
                Require(value != null, "Missing source command before draw: " + prefix);
                return value;
            }
        }

        static void RequireFeatures(UniversalRendererData data)
        {
            Require(data != null
                && data.rendererFeatures.OfType<EndfieldCharacterReceiverRendererFeature>().Any(feature => feature.isActive)
                && data.rendererFeatures.OfType<EndfieldCharacterShadowRendererFeature>().Any(feature => feature.isActive)
                && data.rendererFeatures.OfType<EndfieldCharacterOverlayRendererFeature>().Any(feature => feature.isActive),
                "The existing Viewer renderer needs active Receiver, CharacterShadow and Overlay features.");
        }
        static string Hash(string path)
        {
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
        static void Require(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
    }
}
