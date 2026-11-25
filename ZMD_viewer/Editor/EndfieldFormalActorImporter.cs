using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Viewer;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Publishes the audited body, fixed character materials and staged Transform clips.</summary>
    internal sealed class EndfieldFormalActorImporter
    {
        const string ShaderName = "HoShader/Endfield/URP/Character";
        static readonly HashSet<string> SupportedSourceKeywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "_DIFF_RAMP_ON", "_SPEC_RAMP_ON", "_NORMALMAP", "_SPECULAR_NORMALMAP",
            "_METALLICSPECGLOSSMAP", "_OUTLINE_MASK", "_DRAW_UNDER_BROW", "_STROKE_ON",
            "_SPECULAR_LINE", "_EMISSION", "_ALPHATEST_ON", "_ALPHABLEND_ON", "_MATCAP_ON", "_EYE_HIGHLIGHT",
            "_SILK_STOCKINGS", "_EMOTION_MAP", "_HIGHLIGHT_MAP", "_SHADOW_LUT_TEX", "_SDFLIGHTMAP",
            "DISABLE_DRAW_UNDER_HAIR", "_CLEARCOAT", "_CHARACTER_FUR", "_CHARACTER_FUR_DYE", "_CHARACTER_VFX_SPECIAL"
        };
        readonly string assetName, displayName, characterId, workspaceId, motionToken, textureDirectory;
        readonly long exactPathId;
        readonly int expectedMaterialCount;
        readonly float height;
        readonly bool useYvonneAliases;

        string Root => "Assets/EndfieldLocal/" + assetName;
        string ModelPath => Root + "/model.fbx";
        string MaterialPath => Root + "/material_properties.json";
        string MotionManifestPath => Root + "/motion-manifest.json";
        string TextureRoot => Root + "/" + textureDirectory;
        string TargetRoot => Root + "/Materials";
        string ConvertedMotionRoot => Root + "/ConvertedMotions";
        string NativeStreamsManifest => Root + "/NativeMeshStreams/native-mesh-streams.json";
        string RendererSlotsManifest => Root + "/renderer-material-slots.json";
        string NativeMeshes => Root + "/Meshes";
        string ControllerPath => Root + "/" + assetName + "Formal.controller";
        string PrefabPath => Root + "/" + assetName + "Formal.prefab";
        string ProfilePath => "Assets/EndfieldPreview/Viewer/" + assetName + ".asset";
        string ReportPath => "TestResults/" + assetName + "Integration/formal-import.json";
        string ExactRoot => characterId + "_uimodel";

        internal EndfieldFormalActorImporter(string assetName, string displayName, string characterId,
            long exactPathId, int expectedMaterialCount, float height, string textureDirectory,
            bool useYvonneAliases = false, string workspaceIdOverride = null, string motionToken = null)
        {
            this.assetName = assetName;
            this.displayName = displayName;
            this.characterId = characterId;
            this.exactPathId = exactPathId;
            this.expectedMaterialCount = expectedMaterialCount;
            this.height = height;
            this.textureDirectory = textureDirectory;
            this.useYvonneAliases = useYvonneAliases;
            workspaceId = string.IsNullOrWhiteSpace(workspaceIdOverride) ? assetName.ToLowerInvariant() : workspaceIdOverride;
            this.motionToken = string.IsNullOrWhiteSpace(motionToken) ? workspaceId : motionToken;
        }

        [Serializable] sealed class TextureSlot
        {
            public string slot, texture_name;
            public TextureTransformInput offset, scale;
            public TextureDefault default_texture;
            public ShaderProperty shader_property;
        }

        [Serializable] sealed class TextureTransformInput
        {
            public float X, Y;
        }

        [Serializable] sealed class SourceRenderState
        {
            public string name;
            public int renderQueue;
            public string[] valid_keywords;
        }

        [Serializable] sealed class SourceRenderStateDocument
        {
            public string sourceBuild;
            public SourceRenderState[] materials;
        }

        [Serializable] sealed class ShaderProperty
        {
            public TextureDefault default_texture;
        }

        [Serializable] sealed class TextureDefault
        {
            public string name, dimension;
        }

        [Serializable] sealed class ScalarInput
        {
            public string name;
            public float value;
        }

        [Serializable] sealed class SourceColor
        {
            public float R, G, B, A;
        }

        [Serializable] sealed class ColorInput
        {
            public string name;
            public SourceColor value;
        }

        [Serializable] sealed class MaterialRecord
        {
            public string name, shader_name;
            public string[] valid_keywords;
            public TextureSlot[] texture_slots;
            public ScalarInput[] floats;
            public ColorInput[] colors;
        }

        [Serializable] sealed class MaterialDocument
        {
            public MaterialRecord[] materials;
        }

        [Serializable] sealed class RendererSlots
        {
            public string name;
            public bool enabled, activeSelf;
            public string[] materials;
        }

        [Serializable] sealed class RendererDocument
        {
            public string characterId, sourceBuild, rootName, rootPathId;
            public int rendererCount, slotCount;
            public RendererSlots[] renderers;
        }

        [Serializable] sealed class StagedMotion
        {
            public string name, asset;
        }

        [Serializable] sealed class MotionDocument
        {
            public int selectedCount;
            public StagedMotion[] motions;
        }

        [Serializable] sealed class Report
        {
            public string schema;
            public string utc, unity, project, error, boundary;
            public bool passed, modelImported, workspaceContractValid, shaderAvailable, materialsPublished;
            public bool prefabPublished, profilePublished, controllerPublished, avatarValid;
            public bool nativeStreamsRestored;
            public int sourceMaterialCount, targetMaterialCount, rendererCount, slotCount;
            public int nativeStreamMeshCount, originalTextureCount;
            public EndfieldOriginalMeshStreams.Result[] nativeMeshStreamResults = Array.Empty<EndfieldOriginalMeshStreams.Result>();
            public int boundMotionCount, totalMotionCount, optionalMotionBindingCount;
            public int convertedMotionCount;
            public string motionBasis = "C=diag(-1,1,-1); animation translation x/z and quaternion x/z are converted to match the imported actor basis.";
            public string[] convertedMotionAssets = Array.Empty<string>();
            public string[] motionsRequiringHumanoidBake = Array.Empty<string>();
            public string[] missingFiles = Array.Empty<string>();
            public string[] unmatchedMaterialSlots = Array.Empty<string>();
            public string[] motionBindingFailures = Array.Empty<string>();
            public string[] optionalMotionBindingPaths = Array.Empty<string>();
            public string[] materialBindings = Array.Empty<string>();
            public string[] mappedTextureSlots = Array.Empty<string>();
            public string[] inactiveTextureSlots = Array.Empty<string>();
            public string[] unsupportedTextureSlots = Array.Empty<string>();
            public string[] missingTextureFiles = Array.Empty<string>();
            public string[] mappedTextureTransforms = Array.Empty<string>();
            public string[] mappedMaterialProperties = Array.Empty<string>();
            public string[] unmappedSourceFloats = Array.Empty<string>();
            public string[] unmappedSourceColors = Array.Empty<string>();
            public string[] unmappedSourceKeywords = Array.Empty<string>();
            public string[] unmappedMaterialMappings = Array.Empty<string>();
            public string[] sourceKeywordMismatches = Array.Empty<string>();
            public string[] missingFeatureInputs = Array.Empty<string>();
        }

        internal void ImportBatch(bool materialsOnly = false) => ImportCore(materialsOnly, exitEditor: true);

        // Allows one original-scene install/refresh/validation session without
        // reopening the project or terminating the caller between steps.
        internal void ImportWithoutExit(bool materialsOnly = false) => ImportCore(materialsOnly, exitEditor: false);

        void ImportCore(bool materialsOnly, bool exitEditor)
        {
            string reportPath = materialsOnly ? Path.ChangeExtension(ReportPath, ".materials.json") : ReportPath;
            var report = new Report
            {
                schema = "zmd-" + workspaceId + "-formal-import-v3",
                utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                project = Path.GetFullPath("."),
                boundary = "Material-preview camera/lighting and mapped body shading only. Native capture camera/light transport, fur-specific shading, accessory mounts, overlay draw order, role/Rim shadows, AO/DoF, MC1, IK/LookAt, VFX timing, unsupported source shader properties and pixel parity remain separate contracts."
            };
            GameObject actor = null;
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                string buildId = EndfieldWorkspaceContract.Require(Root, workspaceId, ExactRoot, exactPathId);
                report.workspaceContractValid = true;
                string[] required = materialsOnly
                    ? new[] { PrefabPath, MaterialPath, RendererSlotsManifest }
                    : new[] { ModelPath, MaterialPath, MotionManifestPath, NativeStreamsManifest, RendererSlotsManifest };
                report.missingFiles = required.Where(path => !File.Exists(path)).ToArray();
                if (report.missingFiles.Length != 0)
                    throw new InvalidDataException("Formal source set is incomplete: " + string.Join(", ", report.missingFiles));

                var shader = Shader.Find(ShaderName);
                report.shaderAvailable = shader != null;
                if (shader == null) throw new InvalidDataException("Target character shader is unavailable: " + ShaderName);

                var document = JsonUtility.FromJson<MaterialDocument>(File.ReadAllText(MaterialPath));
                if (document == null || document.materials == null || document.materials.Length != expectedMaterialCount)
                    throw new InvalidDataException("Expected " + expectedMaterialCount + " audited material records.");
                report.sourceMaterialCount = document.materials.Length;

                var originalTextures = EndfieldCharacterTexturePayloads.Import(Root, buildId);
                report.originalTextureCount = originalTextures.Count;
                string settingsPath = Root + "/OriginalTextures/unity_resource_settings.json";
                var renderStates = new Dictionary<string, SourceRenderState>(StringComparer.Ordinal);
                if (File.Exists(settingsPath))
                {
                    var settings = JsonUtility.FromJson<SourceRenderStateDocument>(File.ReadAllText(settingsPath));
                    if (settings?.sourceBuild != buildId)
                        throw new InvalidDataException("Material render states do not match the audited source build.");
                    foreach (var state in settings.materials ?? Array.Empty<SourceRenderState>())
                        renderStates.Add(state.name, state);
                }
                EnsureDirectory(TargetRoot + "/placeholder");
                var materialMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
                foreach (var source in document.materials)
                {
                    if (source == null || string.IsNullOrWhiteSpace(source.name))
                        throw new InvalidDataException("Source material record has no name.");
                    if (materialMap.ContainsKey(source.name))
                        throw new InvalidDataException("Duplicate material record: " + source.name);
                    string path = TargetRoot + "/" + SafeName(source.name) + ".mat";
                    var target = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (target == null)
                    {
                        target = new Material(shader) { name = SafeName(source.name) };
                        AssetDatabase.CreateAsset(target, path);
                    }
                    else target.shader = shader;
                    renderStates.TryGetValue(source.name, out var renderState);
                    source.valid_keywords ??= renderState?.valid_keywords;
                    ApplyMaterial(source, target, report, originalTextures, renderState);
                    EditorUtility.SetDirty(target);
                    materialMap[source.name] = target;
                }
                AssetDatabase.SaveAssets();
                report.targetMaterialCount = materialMap.Count;
                report.materialsPublished = report.targetMaterialCount == report.sourceMaterialCount;
                if (report.missingTextureFiles.Length != 0)
                    throw new InvalidDataException("Source material textures are missing: " + string.Join(", ", report.missingTextureFiles));

                if (materialsOnly)
                {
                    actor = PrefabUtility.LoadPrefabContents(PrefabPath);
                    var materialBindings = new List<string>();
                    BindSourceSlots(actor, materialMap, materialBindings, report, buildId);
                    if (characterId == "chr_0025_ardelia") EndfieldArdeliaFurInputs.Configure(actor, Root);
                    report.materialBindings = materialBindings.ToArray();
                    report.rendererCount = actor.GetComponentsInChildren<Renderer>(true).Length;
                    report.prefabPublished = PrefabUtility.SaveAsPrefabAsset(actor, PrefabPath) != null;
                    report.passed = report.prefabPublished && report.materialsPublished
                        && report.missingFeatureInputs.Length == 0 && report.unmappedMaterialMappings.Length == 0;
                    return;
                }

                var model = ImportModel();
                report.modelImported = true;
                actor = NormalizeImportedRoot(Object.Instantiate(model));
                if (!useYvonneAliases && actor.name.Replace("(Clone)", "").Trim() != ExactRoot)
                    throw new InvalidDataException("Imported FBX does not contain the audited display root " + ExactRoot);
                actor.name = characterId + "_formal_candidate";
                actor.hideFlags = HideFlags.None;
                var nativeStreams = EndfieldOriginalMeshStreams.Apply(actor, NativeStreamsManifest, NativeMeshes);
                report.nativeStreamMeshCount = nativeStreams.Length;
                report.nativeMeshStreamResults = nativeStreams;
                report.nativeStreamsRestored = nativeStreams.Length == actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length
                    && nativeStreams.All(result => result.completeOrientedTopology);
                var bindingLog = new List<string>();
                BindSourceSlots(actor, materialMap, bindingLog, report, buildId);
                report.materialBindings = bindingLog.ToArray();
                report.rendererCount = actor.GetComponentsInChildren<Renderer>(true).Length;
                if (report.rendererCount == 0 || report.slotCount == 0)
                    throw new InvalidDataException("Source model contains no renderable material slots.");
                if (report.unmatchedMaterialSlots.Length != 0)
                    throw new InvalidDataException("Source material slots are unmatched: " + string.Join(", ", report.unmatchedMaterialSlots));

                var animator = actor.GetComponentInChildren<Animator>(true) ?? actor.AddComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var entries = ReadMotions(actor, report);
                report.totalMotionCount = entries.Count;
                report.boundMotionCount = entries.Count(e => e.IsPlayable);
                if (report.boundMotionCount == 0 || (!useYvonneAliases && report.motionBindingFailures.Length != 0))
                    throw new InvalidDataException("Staged motion bindings are incomplete: " + string.Join(", ", report.motionBindingFailures));
                PublishConvertedMotions(entries, report);

                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
                var machine = controller.layers[0].stateMachine;
                foreach (var previous in machine.states.Where(state => state.state.motion != null
                    && report.motionsRequiringHumanoidBake.Any(id => state.state.motion.name == id || state.state.motion.name == id + "_UnityBasis")))
                    machine.RemoveState(previous.state);
                if (!useYvonneAliases)
                {
                    var publishedClips = new HashSet<Motion>(entries.Where(entry => entry.IsPlayable).Select(entry => entry.clip));
                    foreach (var previous in machine.states.Where(state => !publishedClips.Contains(state.state.motion)))
                        machine.RemoveState(previous.state);
                }
                foreach (var entry in entries.Where(e => e.IsPlayable))
                {
                    var state = machine.states.FirstOrDefault(s => s.state.name == entry.clip.name
                        || s.state.motion == entry.clip).state;
                    if (state == null) state = machine.AddState(entry.clip.name);
                    state.name = entry.clip.name;
                    state.motion = entry.clip;
                    state.writeDefaultValues = true;
                }
                var defaultEntry = entries.FirstOrDefault(e => e.IsPlayable && e.id.IndexOf("overview_start_loop", StringComparison.OrdinalIgnoreCase) >= 0)
                    ?? entries.FirstOrDefault(e => e.IsPlayable && e.loop);
                if (defaultEntry != null)
                {
                    var state = machine.states.FirstOrDefault(s => s.state.name == defaultEntry.clip.name).state;
                    if (state != null) machine.defaultState = state;
                }
                EditorUtility.SetDirty(controller);
                report.controllerPublished = true;

                // A persistent Generic Avatar enables the Viewer's exact Transform sampler.
                var avatar = AvatarBuilder.BuildGenericAvatar(animator.gameObject, "");
                if (avatar == null || !avatar.isValid) throw new InvalidDataException("Generic Avatar could not be built from the audited hierarchy.");
                var nativePose = EndfieldHumanoidAvatarBuilder.CapturePose(actor);
                string avatarPath = Root + "/" + assetName + "FormalAvatar.asset";
                if (AssetDatabase.LoadAssetAtPath<Avatar>(avatarPath) != null) AssetDatabase.DeleteAsset(avatarPath);
                AssetDatabase.CreateAsset(avatar, avatarPath);
                AssetDatabase.ImportAsset(avatarPath, ImportAssetOptions.ForceSynchronousImport);
                avatar = AssetDatabase.LoadAssetAtPath<Avatar>(avatarPath);
                if (avatar == null || !avatar.isValid || avatar.isHuman)
                    throw new InvalidDataException("Generic Avatar could not be persisted.");
                report.avatarValid = avatar.isValid && !avatar.isHuman;
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.enabled = false;
                nativePose.Restore();

                if (characterId == "chr_0025_ardelia") EndfieldArdeliaFurInputs.Configure(actor, Root);
                var savedPrefab = PrefabUtility.SaveAsPrefabAsset(actor, PrefabPath);
                report.prefabPublished = savedPrefab != null
                    && savedPrefab.GetComponentInChildren<Animator>(true)?.avatar == avatar;

                var profile = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
                if (profile == null)
                {
                    EnsureDirectory(ProfilePath);
                    profile = ScriptableObject.CreateInstance<EndfieldCharacterDefinition>();
                    AssetDatabase.CreateAsset(profile, ProfilePath);
                }
                profile.characterId = characterId;
                profile.displayName = displayName;
                profile.height = height;
                profile.sourceEvidence = "Audited " + ExactRoot + " workspace, PathID " + exactPathId + ". " + report.boundary;
                var playable = entries.Where(entry => entry.IsPlayable);
                profile.motions = useYvonneAliases
                    ? playable.OrderBy(entry => entry.category).ThenBy(entry => entry.id).ToArray()
                    : playable.OrderByDescending(entry => entry == defaultEntry).ToArray();
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssets();
                report.profilePublished = true;
                report.passed = report.modelImported && report.workspaceContractValid && report.shaderAvailable && report.materialsPublished
                    && report.missingTextureFiles.Length == 0 && report.missingFeatureInputs.Length == 0
                    && report.unmappedMaterialMappings.Length == 0
                    && report.prefabPublished && report.profilePublished && report.controllerPublished
                    && report.avatarValid && report.boundMotionCount > 0 && report.nativeStreamsRestored;
            }
            catch (Exception error)
            {
                report.error = error.ToString();
                Debug.LogException(error);
            }
            finally
            {
                if (actor != null)
                {
                    if (materialsOnly) PrefabUtility.UnloadPrefabContents(actor);
                    else Object.DestroyImmediate(actor);
                }
                Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
                Debug.Log(characterId + " formal import " + (report.passed ? "passed" : "failed") + " | " + reportPath);
                if (Application.isBatchMode && exitEditor) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        GameObject ImportModel()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null) throw new InvalidDataException("Source FBX importer is unavailable: " + ModelPath);
            // Match the validated Seraph import so bindposes and authored vertex streams survive.
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.bakeAxisConversion = true;
            importer.preserveHierarchy = true;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.importAnimation = false;
            importer.isReadable = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.Import;
            importer.optimizeGameObjects = false;
            importer.optimizeBones = false;
            importer.weldVertices = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.SaveAndReimport();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            return model != null ? model : throw new InvalidDataException("Source FBX did not import: " + ModelPath);
        }

        void ApplyMaterial(MaterialRecord source, Material target, Report report,
            IReadOnlyDictionary<string, Texture2D> originalTextures, SourceRenderState renderState)
        {
            bool capturedLifeng = characterId == "chr_0015_lifeng";
            bool capturedAkekuri = characterId == "chr_0019_karin";
            bool capturedArdelia = characterId == "chr_0025_ardelia"
                && new[] { "HGRP/CharacterNPR", "HGRP/CharacterNPR_Skin", "HGRP/CharacterNPR_Hair", "HGRP/CharacterNPR_Eye" }.Contains(source.shader_name)
                && EndfieldArdeliaCapturedLighting.HasCapturedMaterial(source.name)
                && EndfieldArdeliaFurInputs.TryLoad(Root, out _);
            bool retainNativeLighting = (useYvonneAliases || capturedLifeng || capturedAkekuri || capturedArdelia) && target.HasProperty("_NativeIllumination")
                && target.GetFloat("_NativeIllumination") > .5f;
            bool retainDitheredCaster = useYvonneAliases && source.name == "M_actor_yvonne_cloth_03"
                && target.HasProperty("_AtlasCasterDitherAlpha") && target.GetFloat("_AtlasCasterDitherAlpha") > .5f;
            bool retainAkekuriDitheredCaster = capturedAkekuri && source.name == "M_actor_karin_fur_01"
                && target.HasProperty("_AtlasCasterDitherAlpha") && target.GetFloat("_AtlasCasterDitherAlpha") > .5f;
            bool retainAkekuriCutoutCaster = capturedAkekuri && source.name == "M_actor_karin_cloth_02"
                && target.HasProperty("_AtlasCasterCutout") && target.GetFloat("_AtlasCasterCutout") > .5f;
            bool retainArdeliaDitheredCaster = capturedArdelia
                && (source.name == "M_actor_ardelia_cloth_05" || source.name == "M_actor_ardelia_fur_02")
                && target.GetFloat("_AtlasCasterDitherAlpha") > .5f;
            bool retainArdeliaCutoutCaster = capturedArdelia
                && (source.name == "M_actor_ardelia_hair_02" || source.name == "M_actor_ardelia_cloth_02" || source.name == "M_actor_ardelia_cloth_03")
                && target.GetFloat("_AtlasCasterCutout") > .5f;
            bool retainLifengCutout = capturedLifeng && target.HasProperty("_AtlasCasterCutout")
                && target.GetFloat("_AtlasCasterCutout") > .5f;
            bool retainLifengOverlay = capturedLifeng && target.HasProperty("_OverlayNative")
                && target.GetFloat("_OverlayNative") > .5f;
            bool retainLifengHairT = capturedLifeng && source.name == "M_actor_lifeng_hairt_01"
                && target.rawRenderQueue == 2985;
            bool retainAkekuriOverlay = capturedAkekuri && target.HasProperty("_OverlayNative")
                && target.GetFloat("_OverlayNative") > .5f;
            // Reimports start from shader defaults so removed source values do
            // not survive in a previously saved material asset.
            var defaults = new Material(target.shader);
            target.CopyPropertiesFromMaterial(defaults);
            Object.DestroyImmediate(defaults);
            target.shaderKeywords = Array.Empty<string>();

            int type = MaterialType(source.name);
            SetFloat(target, "_MaterialType", type);
            SetFloat(target, "_IsFace", type == 2 ? 1 : 0);
            SetFloat(target, "_IsSkin", type == 0 || type == 2 ? 1 : 0);
            SetFloat(target, "_NativeIllumination", retainNativeLighting && type < 5 ? 1 : 0);
            // Only the independently audited opaque Hair01 Forward program.
            // Runtime additionally requires its completed source50..58 product.
            SetFloat(target, "_NativeHairRimSource", capturedArdelia && source.name == "M_actor_ardelia_hair_01"
                && source.shader_name == "HGRP/CharacterNPR_Hair" ? 1 : 0);
            SetFloat(target, "_NativeRimTintSource", capturedArdelia
                && (source.name=="M_actor_ardelia_hair_01"&&source.shader_name=="HGRP/CharacterNPR_Hair"
                    ||source.name=="M_actor_ardelia_fur_02"&&source.shader_name=="HGRP/CharacterNPR") ? 1 : 0);
            SetFloat(target, "_AtlasCasterDitherAlpha", retainDitheredCaster || retainAkekuriDitheredCaster || retainArdeliaDitheredCaster ? 1 : 0);
            SetFloat(target, "_AtlasCasterCutout", retainLifengCutout || retainAkekuriCutoutCaster || retainArdeliaCutoutCaster ? 1 : 0);
            SetFloat(target, "_OverlayNative", 0);
            SetFloat(target, "_ReceiveShadows", type == 5 ? 0 : 1);

            var mapped = new List<string>(report.mappedTextureSlots ?? Array.Empty<string>());
            var inactive = new List<string>(report.inactiveTextureSlots ?? Array.Empty<string>());
            var unsupported = new List<string>(report.unsupportedTextureSlots ?? Array.Empty<string>());
            var missing = new List<string>(report.missingTextureFiles ?? Array.Empty<string>());
            var mappedTransforms = new List<string>(report.mappedTextureTransforms ?? Array.Empty<string>());
            // Original Hair variants bind either ordinary N or split HN at
            // the same GPU resource register. Authored dormant slots remain
            // in the source material; their JSON order must not select it.
            bool sourceHair = source.shader_name == "HGRP/CharacterNPR_Hair";
            bool splitHairNormal = source.valid_keywords != null
                ? source.valid_keywords.Any(keyword => string.Equals(keyword, "_SPECULAR_NORMALMAP", StringComparison.OrdinalIgnoreCase))
                : (source.floats ?? Array.Empty<ScalarInput>()).Any(value => value != null && value.name == "_UseSpecBumpMap" && value.value > .5f);
            string activeHairNormalSlot = splitHairNormal ? "_SplitNormalMap" : "_BumpMap";
            bool InactiveHairNormal(TextureSlot slot) => sourceHair && slot != null
                && (slot.slot == "_BumpMap" || slot.slot == "_SplitNormalMap") && slot.slot != activeHairNormalSlot;
            // A material can carry both a real source slot and an empty alias
            // with a built-in default (for example _BaseMap plus _MainTex).
            // Resolve explicit source assets first so defaults never overwrite
            // an authored texture later in the JSON list.
            var explicitDestinations = new HashSet<string>(StringComparer.Ordinal);
            foreach (var candidate in source.texture_slots ?? Array.Empty<TextureSlot>())
            {
                if (candidate == null || InactiveHairNormal(candidate) || string.IsNullOrWhiteSpace(candidate.texture_name)) continue;
                string candidateDestination = DestinationForSlot(candidate.slot);
                if (candidateDestination != null) explicitDestinations.Add(candidateDestination);
            }
            void ApplyTextureTransform(TextureSlot slot, string destination)
            {
                if (slot.offset == null && slot.scale == null) return;
                if (slot.offset != null) target.SetTextureOffset(destination, new Vector2(slot.offset.X, slot.offset.Y));
                if (slot.scale != null) target.SetTextureScale(destination, new Vector2(slot.scale.X, slot.scale.Y));
                mappedTransforms.Add(source.name + ":" + slot.slot + " -> " + destination
                    + " offset=" + (slot.offset == null ? "<source default>" : slot.offset.X + "," + slot.offset.Y)
                    + " scale=" + (slot.scale == null ? "<source default>" : slot.scale.X + "," + slot.scale.Y));
            }
            foreach (var slot in source.texture_slots ?? Array.Empty<TextureSlot>())
            {
                if (slot == null) continue;
                if (InactiveHairNormal(slot))
                {
                    inactive.Add(source.name + ":" + slot.slot + "=" + (slot.texture_name ?? "<default>")
                        + "; inactive source Hair normal variant, selected " + activeHairNormalSlot);
                    continue;
                }
                string destination = DestinationForSlot(slot.slot);
                if (string.IsNullOrWhiteSpace(slot.texture_name))
                {
                    string defaultName = slot.default_texture?.name ?? slot.shader_property?.default_texture?.name;
                    var fallback = BuiltinTexture(defaultName);
                    if (fallback != null && destination != null && !explicitDestinations.Contains(destination) && target.HasProperty(destination))
                    {
                        target.SetTexture(destination, fallback);
                        mapped.Add(source.name + ":" + slot.slot + "=<source default " + defaultName + "> -> " + destination);
                    }
                    if (destination != null && target.HasProperty(destination) && !explicitDestinations.Contains(destination))
                        ApplyTextureTransform(slot, destination);
                    continue;
                }
                string entry = source.name + ":" + slot.slot + "=" + slot.texture_name;
                if (destination == null || !target.HasProperty(destination))
                {
                    unsupported.Add(entry);
                    continue;
                }
                originalTextures.TryGetValue(slot.texture_name, out Texture2D originalTexture);
                Texture texture = originalTexture;
                if (texture == null && useYvonneAliases)
                {
                    string path = FindTexture(slot.texture_name);
                    texture = path == null ? null : AssetDatabase.LoadAssetAtPath<Texture>(path);
                }
                if (texture == null) { missing.Add(entry); continue; }
                target.SetTexture(destination, texture);
                ApplyTextureTransform(slot, destination);
                mapped.Add(entry + " -> " + destination);
            }
            report.mappedTextureSlots = mapped.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.inactiveTextureSlots = inactive.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.unsupportedTextureSlots = unsupported.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.missingTextureFiles = missing.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.mappedTextureTransforms = mappedTransforms.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

            var mappedProperties = new List<string>(report.mappedMaterialProperties ?? Array.Empty<string>());
            var unmappedProperties = new List<string>(report.unmappedMaterialMappings ?? Array.Empty<string>());
            var keywordMismatches = new List<string>(report.sourceKeywordMismatches ?? Array.Empty<string>());
            var missingFeatureInputs = new List<string>(report.missingFeatureInputs ?? Array.Empty<string>());
            var consumedFloats = new HashSet<string>(StringComparer.Ordinal);
            var consumedColors = new HashSet<string>(StringComparer.Ordinal);
            Color SourceColorForTarget(string property, SourceColor input)
            {
                Color authored = new Color(input.R, input.G, input.B, input.A);
                // Active Akekuri Cloth01 and Pelica Cloth02 CB6 windows prove
                // ordinary source Color transport for EmissionColor. The target
                // is HDR; retain source alpha and convert immutable RGB once.
                if (QualitySettings.activeColorSpace == ColorSpace.Linear
                    && ((characterId == "chr_0019_karin" && source.name == "M_actor_karin_cloth_01")
                        || (characterId == "chr_0004_pelica" && source.name == "M_actor_pelica_cloth_02"))
                    && source.shader_name == "HGRP/CharacterNPR" && property == "_EmissionColor")
                {
                    mappedProperties.Add(source.name + ":" + property
                        + " -> three-capture verified source Color.linear to target HDR; alpha preserved");
                    return authored.linear;
                }
                // Three live CB6 windows prove ordinary source-color transport
                // for this exact material/field set, while our target is HDR.
                // Convert immutable source values once, including HDR >1 RGB;
                // keep alpha and other families' captured conventions intact.
                if (QualitySettings.activeColorSpace == ColorSpace.Linear
                    && characterId == "chr_0025_ardelia" && source.name == "M_actor_ardelia_fur_02"
                    && source.shader_name == "HGRP/CharacterNPR"
                    && (property == "_VFXColor" || property == "_VFXBlendTint"))
                {
                    mappedProperties.Add(source.name + ":" + property
                        + " -> capture-verified source Color.linear to target HDR; immutable source, alpha preserved");
                    return authored.linear;
                }
                return authored;
            }
            float SourceFloat(string name, float fallback = 0)
            {
                var value = (source.floats ?? Array.Empty<ScalarInput>()).FirstOrDefault(x => x != null && x.name == name);
                if (value != null) consumedFloats.Add(name);
                return value == null ? fallback : value.value;
            }
            bool HasSourceFloat(string name)
            {
                bool found = (source.floats ?? Array.Empty<ScalarInput>()).Any(x => x != null && x.name == name);
                if (found) consumedFloats.Add(name);
                return found;
            }
            bool SourceFeature(string keyword, string scalar, float fallback = 0)
            {
                bool scalarEnabled = SourceFloat(scalar, fallback) > .5f;
                if (source.valid_keywords == null) return scalarEnabled;
                bool keywordEnabled = source.valid_keywords.Any(value =>
                    string.Equals(value, keyword, StringComparison.OrdinalIgnoreCase));
                if (source.shader_name?.EndsWith("_VFX", StringComparison.Ordinal) != true
                    && HasSourceFloat(scalar) && keywordEnabled != scalarEnabled)
                    keywordMismatches.Add(source.name + ":" + keyword + "=" + keywordEnabled + " conflicts with " + scalar + "=" + scalarEnabled);
                return keywordEnabled;
            }
            void MapFloat(string sourceName, string destination, float value)
            {
                if (!target.HasProperty(destination))
                {
                    unmappedProperties.Add(source.name + ":" + sourceName + " -> missing target " + destination);
                    return;
                }
                SetFloat(target, destination, value);
                mappedProperties.Add(source.name + ":" + sourceName + " -> " + destination + "=" + value.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            }
            void MapColor(string sourceName, string destination)
            {
                var input = (source.colors ?? Array.Empty<ColorInput>()).FirstOrDefault(x => x != null && x.name == sourceName && x.value != null);
                if (input == null) return;
                consumedColors.Add(sourceName);
                if (!target.HasProperty(destination))
                {
                    unmappedProperties.Add(source.name + ":" + sourceName + " -> missing target " + destination);
                    return;
                }
                var c = input.value;
                target.SetColor(destination, SourceColorForTarget(sourceName, c));
                mappedProperties.Add(source.name + ":" + sourceName + " -> " + destination);
            }

            foreach (var input in source.floats ?? Array.Empty<ScalarInput>())
            {
                if (input == null || !target.HasProperty(input.name)) continue;
                target.SetFloat(input.name, input.value);
                consumedFloats.Add(input.name);
                mappedProperties.Add(source.name + ":" + input.name + " -> " + input.name + "="
                    + input.value.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            }
            foreach (var input in source.colors ?? Array.Empty<ColorInput>())
            {
                if (input?.value == null || input.name == "_HighlightMapVector" || !target.HasProperty(input.name)) continue;
                var c = input.value;
                target.SetColor(input.name, SourceColorForTarget(input.name, c));
                consumedColors.Add(input.name);
                mappedProperties.Add(source.name + ":" + input.name + " -> " + input.name);
            }

            MapColor("_BaseColor", "_BaseColor");
            MapColor("_EmissionColor", "_EmissionColor");
            MapColor("_SDFRimColor", "_SDFRimColor");
            MapColor("_OutlineColor", "_OutlineColor");
            MapColor("_OutlineTintColor", "_OutlineTintColor");
            MapColor("_AnisotropyColor2", "_AnisotropyColor2");
            MapColor("_MatcapColor", "_EyeMatcapColor");
            MapColor("_EyeHighLightColor", "_EyeHighlightColor");
            MapColor("_EyeScatteringColor", "_EyeScatteringColor");
            var highlightVector = (source.colors ?? Array.Empty<ColorInput>())
                .FirstOrDefault(input => input?.name == "_HighlightMapVector")?.value;
            if (highlightVector != null && target.HasProperty("_HighlightMapVector"))
            {
                target.SetVector("_HighlightMapVector", new Vector4(highlightVector.R, highlightVector.G, highlightVector.B, highlightVector.A));
                consumedColors.Add("_HighlightMapVector");
                mappedProperties.Add(source.name + ":_HighlightMapVector -> _HighlightMapVector");
            }

            bool normalRequested = SourceFeature("_NORMALMAP", "_UseBumpMap", target.GetTexture("_BumpMap") != null ? 1 : 0);
            bool normalMap = normalRequested && target.GetTexture("_BumpMap") != null;
            if (normalRequested && !normalMap) missingFeatureInputs.Add(source.name + ":_NORMALMAP requires _BumpMap");
            MapFloat("_BumpScale", "_BumpScale", normalMap ? SourceFloat("_BumpScale", 1) : 0);
            MapFloat("_UseBumpMap", "_UseBumpMap", normalMap ? 1 : 0);
            MapFloat("_ShadowColorBrightness", "_ShadowColorBrightness", SourceFloat("_ShadowColorBrightness", 1));
            MapFloat("_ShadowColorSaturation", "_ShadowColorSaturation", SourceFloat("_ShadowColorSaturation", 1));
            MapFloat("_Specular", "_Reflectivity", SourceFloat("_Specular", .5f));
            MapFloat("_Smoothness", "_Roughness", 1f - SourceFloat("_Smoothness", .6f));
            MapFloat("_Metallic", "_Metallic", SourceFloat("_Metallic"));
            MapFloat("_OutlineWidth", "_OutlineWidth", SourceFloat("_OutlineWidth", .5f));
            MapFloat("_OutlineAverageNormal", "_OutlineAverageNormal", SourceFloat("_OutlineAverageNormal", 1));
            MapFloat("_OutlineColorBrightness", "_OutlineColorBrightness", SourceFloat("_OutlineColorBrightness", .5f));
            MapFloat("_OutlineColorSaturation", "_OutlineColorSaturation", SourceFloat("_OutlineColorSaturation", 1));
            MapFloat("_OutlineOffsetZ", "_OutlineOffsetZ", SourceFloat("_OutlineOffsetZ"));
            MapFloat("_AlphaClipThreshold", "_Cutoff", SourceFloat("_AlphaClipThreshold", .5f));
            MapFloat("_EnableOutline", "_OutlineStrength", SourceFloat("_EnableOutline"));
            if (type == 4)
                MapFloat("_PreZStencilRefOption", "_PreZStencilRefOption", SourceFloat("_PreZStencilRefOption", 36));
            MapFloat("_OutlineTintEnable", "_OutlineTintEnable", SourceFloat("_OutlineTintEnable"));
            bool outlineMaskRequested = SourceFeature("_OUTLINE_MASK", "_EnableOutlineMask");
            bool outlineMask = outlineMaskRequested && target.GetTexture("_OutlineMask") != null;
            if (outlineMaskRequested && !outlineMask) missingFeatureInputs.Add(source.name + ":_OUTLINE_MASK requires _OutlineMask");
            MapFloat("_EnableOutlineMask", "_OutlineMaskEnable", outlineMask ? 1 : 0);

            bool transparentSurface = SourceFloat("_SurfaceType") > .5f;
            bool furRequested = type == 1 && SourceFeature("_CHARACTER_FUR", "_UseCharacterFur");
            // Ardelia has an active Dye/Noise/normal/VFX Fur variant. Require
            // its complete original texture set and hash-locked independent
            // bias/time input contract before publishing the actual asset.
            // Lighting remains an explicit URP preview adapter until its own
            // native illumination profile is recovered.
            bool ardeliaFur = characterId == "chr_0025_ardelia" && source.name == "M_actor_ardelia_fur_02"
                && source.shader_name == "HGRP/CharacterNPR" && furRequested
                && new[] {
                    ("_BaseMap", "T_actor_ardelia_fur_02_D"), ("_BumpMap", "T_actor_ardelia_fur_04_D"),
                    ("_DiffRampMap", "T_actor_ardelia_cloth_04_RD"), ("_FurMap", "T_actor_ardelia_fur_01_M"),
                    ("_FurDyeMap", "T_actor_ardelia_fur_01_D"), ("_FurDirMap", "T_actor_ardelia_fur_03_D"),
                    ("_VFXSpecialMainTex", "T_fx_lightning_302_02_M"), ("_VFXSpecialBlendTex", "T_fx_actor_ardelia_fur_02_D_M")
                }.All(binding => originalTextures.TryGetValue(binding.Item2, out Texture2D texture)
                    && texture != null && target.GetTexture(binding.Item1) == texture)
                && EndfieldArdeliaFurInputs.TryLoad(Root, out _);
            bool fur = furRequested && (characterId == "chr_0019_karin" || ardeliaFur);
            if (furRequested && !fur)
                missingFeatureInputs.Add(source.name + ":_CHARACTER_FUR requires its audited texture and captured surface-input contract.");
            SetKeyword(target, "_CHARACTER_FUR", fur);
            MapFloat("_UseCharacterFur", "_UseCharacterFur", fur ? 1 : 0);
            if (fur)
            {
                if (!transparentSurface || target.GetTexture("_FurDirMap") == null || target.GetTexture("_FurMap") == null)
                    throw new InvalidDataException(source.name + ": a fur shell needs the transparent source variant and its two original maps.");
                if (source.name == "M_actor_karin_fur_01")
                {
                    target.SetTexture("_FurMap", EndfieldAkekuriFurMipSource.LoadOrCreate(
                        Root, "20261016_66da2b09", originalTextures["T_actor_karin_fur_01_M"]));
                    mappedProperties.Add(source.name + ":_FurMap -> source-derived 32x32 resident BC7 mip2-7 window; original128x128 preserved");
                }
                foreach (string property in new[] { "_FurDirMapEnable", "_FurLengthIntensity", "_FurGravityStrength",
                    "_FurFlowBaseStrength", "_FurCutoffStart", "_FurCutoffEnd", "_FurSharpen", "_FurEdgeFade",
                    "_FurAO", "_FurTTIntensity", "_FurColorEnable", "_FurNoise" })
                    MapFloat(property, property, SourceFloat(property, target.GetFloat(property)));
                MapColor("_FurColor", "_FurColor");
            }
            // Dye is a source compile-time variant, independent of whether a
            // texture happens to be assigned. Do not enable it on unaudited Fur.
            bool furDyeRequested = SourceFeature("_CHARACTER_FUR_DYE", "_FurDyeEnable");
            bool furDye = fur && furDyeRequested;
            if (furDyeRequested && !fur)
                missingFeatureInputs.Add(source.name + ":_CHARACTER_FUR_DYE requires an audited active _CHARACTER_FUR variant.");
            if (furDye && target.GetTexture("_FurDyeMap") == null)
                missingFeatureInputs.Add(source.name + ":_CHARACTER_FUR_DYE requires _FurDyeMap.");
            MapFloat("_FurDyeEnable", "_FurDyeEnable", furDye ? 1 : 0);
            MapFloat("_FurDyeIntensity", "_FurDyeIntensity", SourceFloat("_FurDyeIntensity", 1));
            SetKeyword(target, "_CHARACTER_FUR_DYE", furDye);
            bool vfxRequested = type == 1 && SourceFeature("_CHARACTER_VFX_SPECIAL", "_EnableCharacterVFX");
            bool vfxMeshUv = SourceFloat("_VFXMainUVSet", 1) < 1.5f
                && (SourceFloat("_UseBlendUVSet") <= .5f || SourceFloat("_VFXBlendUVSet", 1) < 1.5f);
            bool vfx = vfxRequested && vfxMeshUv && (!furRequested || fur);
            if (vfxRequested && !vfxMeshUv)
                missingFeatureInputs.Add(source.name + ":_CHARACTER_VFX_SPECIAL screen/projection UV selectors require their source coordinate producer.");
            if (vfxRequested && furRequested && !fur)
                missingFeatureInputs.Add(source.name + ":_CHARACTER_VFX_SPECIAL requires the complete audited Fur material variant.");
            if (vfx && (target.GetTexture("_VFXSpecialMainTex") == null || target.GetTexture("_VFXSpecialBlendTex") == null))
                missingFeatureInputs.Add(source.name + ":_CHARACTER_VFX_SPECIAL requires both source Main and Blend textures/defaults.");
            MapFloat("_EnableCharacterVFX", "_EnableCharacterVFX", vfx ? 1 : 0);
            SetKeyword(target, "_CHARACTER_VFX_SPECIAL", vfx);
            bool alphaClip;
            if (source.valid_keywords == null)
            {
                alphaClip = SourceFloat("_AlphaClip") > .5f || SourceFloat("_EnableAlphaTest") > .5f;
            }
            else
            {
                alphaClip = SourceFeature("_ALPHATEST_ON", "_EnableAlphaTest", SourceFloat("_AlphaClip"));
            }
            MapFloat("_SurfaceType", "_Surface", transparentSurface ? 1 : 0);
            MapFloat("_Cull", "_Cull", SourceFloat("_Cull", 2));
            MapFloat("_AlphaClip", "_AlphaClip", alphaClip ? 1 : 0);
            MapFloat("_AlphaPremultiply", "_NativeAlphaPremultiply", SourceFloat("_AlphaPremultiply"));
            MapFloat("_SrcBlend", "_SrcBlend", SourceFloat("_SrcBlend", 1));
            MapFloat("_DstBlend", "_DstBlend", SourceFloat("_DstBlend", 0));
            MapFloat("_AlphaSrcBlend", "_AlphaSrcBlend", SourceFloat("_AlphaSrcBlend", 1));
            MapFloat("_AlphaDstBlend", "_AlphaDstBlend", SourceFloat("_AlphaDstBlend", 0));
            MapFloat("_ZWrite", "_ZWrite", SourceFloat("_ZWrite", 1));
            MapFloat("_ZTest", "_ZTest", SourceFloat("_ZTest", 4));
            MapFloat("_UseGrayAsAlpha", "_UseGrayAsAlpha", SourceFloat("_UseGrayAsAlpha"));
            MapFloat("_EnablePreDepthPass", "_EnablePreDepthPass", SourceFloat("_EnablePreDepthPass"));
            SetKeyword(target, "_SURFACE_TYPE_TRANSPARENT", transparentSurface);
            SetFloat(target, "_RenderStateMode", 1);
            int baseQueue = transparentSurface ? 3000 : alphaClip ? 2450 : 2000;
            float queueOffset = SourceFloat("_QueueOffset");
            target.renderQueue = renderState != null && renderState.renderQueue >= 0
                ? renderState.renderQueue
                : baseQueue + Mathf.RoundToInt(queueOffset);

            bool packedRequested = SourceFeature("_METALLICSPECGLOSSMAP", "_UseMetallicGlossMap");
            bool packed = packedRequested && target.GetTexture("_PackedMap") != null;
            if (packedRequested && !packed) missingFeatureInputs.Add(source.name + ":_METALLICSPECGLOSSMAP requires _PackedMap");
            MapFloat("_UseMetallicGlossMap", "_UsePackedMap", packed ? 1 : 0);
            if (packed)
            {
                SetFloat(target, "_Metallic", 1);
                SetFloat(target, "_Roughness", 1);
            }
            bool diffRampRequested = SourceFeature("_DIFF_RAMP_ON", "_UseDiffRampMap");
            bool specRampRequested = SourceFeature("_SPEC_RAMP_ON", "_UseSpecRampMap");
            bool diffRamp = diffRampRequested && target.GetTexture("_DiffRampMap") != null;
            bool specRamp = specRampRequested && target.GetTexture("_SpecRampMap") != null;
            if (diffRampRequested && !diffRamp) missingFeatureInputs.Add(source.name + ":_DIFF_RAMP_ON requires _DiffRampMap");
            if (specRampRequested && !specRamp) missingFeatureInputs.Add(source.name + ":_SPEC_RAMP_ON requires _SpecRampMap");
            MapFloat("_UseDiffRampMap", "_UseDiffRamp", diffRamp ? 1 : 0);
            MapFloat("_UseSpecRampMap", "_UseSpecRamp", specRamp ? 1 : 0);
            if (type == 1) MapFloat("_SpecRampIridescentMode", "_SpecRampIridescentMode", SourceFloat("_SpecRampIridescentMode"));
            if (type == 1 && specRamp)
            {
                // The original RS sample has unit weight. These target-only
                // artistic controls must not attenuate a formal source import.
                SetFloat(target, "_SpecRampStrength", 1);
                SetFloat(target, "_ClothRsStrength", 1);
                mappedProperties.Add(source.name + ":source RS RGB -> unit target ramp weights");
            }
            if (type == 3)
            {
                bool specNormalRequested = SourceFeature("_SPECULAR_NORMALMAP", "_UseSpecBumpMap");
                bool specNormal = specNormalRequested && target.GetTexture("_BumpMap") != null;
                if (specNormalRequested && !specNormal) missingFeatureInputs.Add(source.name + ":_SPECULAR_NORMALMAP requires _BumpMap");
                MapFloat("_UseSpecBumpMap", "_UseSpecBumpMap", specNormal ? 1 : 0);
            }
            else SetFloat(target, "_UseSpecBumpMap", 0);

            // The source uses ShadowLutTex on body, cloth, hair and brow
            // variants. The reconstructed shader exposes one fixed LUT slot
            // and consumes it for every material family, so preserve the
            // source gate whenever the texture is available.
            bool shadowLutRequested = SourceFeature("_SHADOW_LUT_TEX", "_UseShadowLutTex");
            bool skinLut = shadowLutRequested && target.GetTexture("_SkinShadowLUT") != null;
            MapFloat("_UseShadowLutTex", "_SkinLutStrength", skinLut ? 1 : 0);
            if (type == 0 || type == 2)
            {
                bool emotionRequested = SourceFeature("_EMOTION_MAP", "_UseEmotionMap");
                bool highlightRequested = SourceFeature("_HIGHLIGHT_MAP", "_FaceHighlightMap");
                bool emotion = emotionRequested && target.GetTexture("_EmotionMap") != null;
                bool highlight = highlightRequested && target.GetTexture("_FaceLipMap") != null;
                if (emotionRequested && !emotion) missingFeatureInputs.Add(source.name + ":_EMOTION_MAP requires _EmotionMap");
                if (highlightRequested && !highlight) missingFeatureInputs.Add(source.name + ":_HIGHLIGHT_MAP requires _FaceLipMap");
                MapFloat("_UseEmotionMap", "_UseEmotionMap", emotion ? 1 : 0);
                MapFloat("_FaceHighlightMap", "_FaceLipStrength", highlight ? 1 : 0);
                MapFloat("_FaceHighlightMap", "_UseNativeHighlight", highlight ? 1 : 0);
                SetKeyword(target, "_EMOTION_MAP", emotion);
                SetKeyword(target, "_HIGHLIGHT_MAP", highlight);
                MapFloat("_EmotionIndex", "_EmotionIndex", SourceFloat("_EmotionIndex"));
                MapFloat("_EmotionBlend", "_EmotionBlend", SourceFloat("_EmotionBlend"));
            }
            if (type == 3)
            {
                MapFloat("_SpecBumpScale", "_SpecBumpScale", SourceFloat("_SpecBumpScale", 1));
                // Hair's two native lobes are driven by authored source
                // values. Leaving these at shader defaults makes Yvonne's
                // hair visibly broader and dimmer than the source material.
                MapFloat("_AnisotropyDirX", "_AnisotropyDirX", SourceFloat("_AnisotropyDirX"));
                MapFloat("_AnisotropyValue", "_AnisotropyValue", SourceFloat("_AnisotropyValue", .45f));
                MapFloat("_AnisotropyValue2", "_AnisotropyValue2", SourceFloat("_AnisotropyValue2", .43f));
                MapFloat("_AnisotropyRange2", "_AnisotropyRange2", SourceFloat("_AnisotropyRange2", .6f));
                MapFloat("_AnisotropyEdgeFade", "_AnisotropyEdgeFade", SourceFloat("_AnisotropyEdgeFade", 3));
                MapFloat("_AnisotropyIntensity", "_AnisotropyIntensity",
                    SourceFloat("_AnisotropyIntensity", 1) * SourceFloat("_Anisotropy", 1));
                MapFloat("_HairBrowMaskThreshold", "_HairBrowMaskThreshold", SourceFloat("_HairBrowMaskThreshold", .5f));
                MapFloat("_DrawUnderBrow", "_HairDrawUnderBrow", SourceFeature("_DRAW_UNDER_BROW", "_DrawUnderBrow") ? 1 : 0);
                bool strokeRequested = SourceFeature("_STROKE_ON", "_StrokeOn");
                bool lineRequested = SourceFeature("_SPECULAR_LINE", "_SpecularLine");
                bool stroke = strokeRequested && target.GetTexture("_HairStrokeMap") != null;
                bool line = lineRequested && target.GetTexture("_HairLineMap") != null;
                if (strokeRequested && !stroke) missingFeatureInputs.Add(source.name + ":_STROKE_ON requires _HairStrokeMap");
                if (lineRequested && !line) missingFeatureInputs.Add(source.name + ":_SPECULAR_LINE requires _HairLineMap");
                MapFloat("_StrokeOn", "_StrokeOn", stroke ? 1 : 0);
                MapFloat("_SpecularLine", "_SpecularLine", line ? 1 : 0);
                MapFloat("_UseLineMap", "_UseLineMap", SourceFloat("_UseLineMap", target.GetTexture("_HairLineMap") != null ? 1 : 0));
                foreach (string property in new[] { "_StrokeScale", "_LineAmount", "_LineValue", "_LineRange", "_LineIntensity", "_LineSaturation" })
                    if (HasSourceFloat(property)) MapFloat(property, property, SourceFloat(property));
                SetKeyword(target, "_STROKE_ON", stroke);
                SetKeyword(target, "_SPECULAR_LINE", line);
            }
            if (type == 4)
            {
                bool iris = source.name.IndexOf("iris", StringComparison.OrdinalIgnoreCase) >= 0;
                bool matcapRequested = SourceFeature("_MATCAP_ON", "_UseMatcap");
                bool eyeHighlightRequested = SourceFeature("_EYE_HIGHLIGHT", "_EyeHighLight");
                bool native = iris && (matcapRequested || eyeHighlightRequested);
                MapFloat("_EyeNative", "_EyeNative", native ? 1 : 0);
                bool matcap = matcapRequested && target.GetTexture("_EyeMatcap") != null;
                if (matcapRequested && !matcap) missingFeatureInputs.Add(source.name + ":_MATCAP_ON requires _EyeMatcap");
                MapFloat("_UseMatcap", "_EyeMatcapStrength", matcap ? 1 : 0);
                MapFloat("_MatcapNormalScale", "_EyeMatcapNormalScale", SourceFloat("_MatcapNormalScale", 1));
                MapFloat("_EyeHighLight", "_EyeHighlightStrength", eyeHighlightRequested ? 1 : 0);
                if (iris && HasSourceFloat("_ParallaxScale"))
                    MapFloat("_ParallaxScale", "_EyeParallax", SourceFloat("_ParallaxScale"));
                SetFloat(target, "_EyeScatteringStrength", native ? 1 : 0);
            }
            bool emissionRequested = SourceFeature("_EMISSION", "_UseEmission");
            bool emission = emissionRequested && target.GetTexture("_EmissionMap") != null;
            if (emissionRequested && !emission) missingFeatureInputs.Add(source.name + ":_EMISSION requires _EmissionMap");
            if (HasSourceFloat("_UseEmission") || source.valid_keywords != null)
                MapFloat("_UseEmission", "_EmissionStrength", emission ? SourceFloat("_EmissionBrightness", 1) : 0);
            bool silk = SourceFeature("_SILK_STOCKINGS", "_SilkStockings");
            MapFloat("_SilkStockings", "_SilkStockings", silk ? 1 : 0);
            SetKeyword(target, "_SILK_STOCKINGS", silk);
            bool clearCoat = type == 1 && SourceFeature("_CLEARCOAT", "_ClearCoat");
            if (clearCoat && target.GetTexture("_ClearCoatMask") == null)
                missingFeatureInputs.Add(source.name + ":_CLEARCOAT requires _ClearCoatMask");
            MapFloat("_ClearCoat", "_ClearCoat", clearCoat ? 1 : 0);
            SetKeyword(target, "_CLEARCOAT", clearCoat);
            if (shadowLutRequested && target.GetTexture("_SkinShadowLUT") == null)
                missingFeatureInputs.Add(source.name + ":_SHADOW_LUT_TEX requires _ShadowLutTex");
            bool sdfLightmapRequested = (source.valid_keywords ?? Array.Empty<string>())
                .Any(keyword => string.Equals(keyword, "_SDFLIGHTMAP", StringComparison.OrdinalIgnoreCase));
            if (sdfLightmapRequested && target.GetTexture("_SDFLightmap") == null)
                missingFeatureInputs.Add(source.name + ":_SDFLIGHTMAP requires _SDFLightmap");
            if (type == 5)
            {
                MapFloat("_ShadowOverIris", "_OverlayStencilRef", SourceFloat("_ShadowOverIris", 4));
                MapFloat("_ShadowAngleRange", "_ShadowAngleRange", SourceFloat("_ShadowAngleRange"));
                bool overlayDisableDrawUnderHair = SourceFeature("DISABLE_DRAW_UNDER_HAIR", "_DisableDrawUnderHair");
                MapFloat("DISABLE_DRAW_UNDER_HAIR", "_OverlayDisableDrawUnderHair", overlayDisableDrawUnderHair ? 1 : 0);
                if (useYvonneAliases)
                {
                    target.renderQueue = renderState?.renderQueue ?? -1;
                    EndfieldYvonneSceneSetup.ConfigureNativeOverlayMaterial(target);
                }
                else if (retainLifengOverlay)
                    EndfieldLifengCapturedOverlay.ConfigureOverlayMaterial(target, source.name);
                else if (retainAkekuriOverlay)
                    EndfieldAkekuriCapturedOverlay.ConfigureMaterial(target);
            }
            if (retainLifengHairT) EndfieldLifengCapturedOverlay.ConfigureHairTMaterial(target);
            if (characterId == "chr_0019_karin" && EndfieldAkekuriHairState.Apply(target))
                mappedProperties.Add(source.name + ":capture Hair/HairT queue and pass state");
            if (characterId == "chr_0019_karin" && EndfieldAkekuriPassState.Apply(target))
                mappedProperties.Add(source.name + ":capture ordinary disabled pass state and Forward clip gate");
            if (EndfieldPreviewDepthState.UseForwardDepthTest(target))
                mappedProperties.Add(source.name + ":_ZTest Equal -> LEqual for the preview camera without active-depth priming");
            mappedProperties.Add(source.name + ":render queue -> " + target.rawRenderQueue);
            report.mappedMaterialProperties = mappedProperties.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.unmappedMaterialMappings = unmappedProperties.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.sourceKeywordMismatches = keywordMismatches.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.missingFeatureInputs = missingFeatureInputs.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.unmappedSourceFloats = report.unmappedSourceFloats
                .Concat((source.floats ?? Array.Empty<ScalarInput>())
                    .Where(input => input != null && !consumedFloats.Contains(input.name))
                    .Select(input => source.name + ":" + input.name + "=" + input.value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.unmappedSourceColors = report.unmappedSourceColors
                .Concat((source.colors ?? Array.Empty<ColorInput>())
                    .Where(input => input?.value != null && !consumedColors.Contains(input.name))
                    .Select(input => source.name + ":" + input.name + "=" + input.value.R + "," + input.value.G + "," + input.value.B + "," + input.value.A))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.unmappedSourceKeywords = report.unmappedSourceKeywords
                .Concat((source.valid_keywords ?? Array.Empty<string>())
                    .Where(keyword => !SupportedSourceKeywords.Contains(keyword))
                    .Select(keyword => source.name + ":" + keyword))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        // preserveHierarchy keeps the audited game root below Unity's FBX
        // wrapper. Playback paths and renderer bindposes are relative to that
        // exact root, so remove only the importer wrapper before publishing.
        GameObject NormalizeImportedRoot(GameObject wrapper)
        {
            var child = wrapper.transform.Find(ExactRoot);
            if (child == null) return wrapper;
            child.SetParent(null, true);
            Object.DestroyImmediate(wrapper);
            return child.gameObject;
        }
        static string DestinationForSlot(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;
            switch (source)
            {
                case "_BaseMap": case "_MainTex": return "_BaseMap";
                case "_BumpMap": case "_SplitNormalMap": case "_NormalMap": return "_BumpMap";
                case "_DiffRampMap": case "_DiffuseRampTex": case "_RampTex": return "_DiffRampMap";
                case "_SpecRampMap": case "_SpecularRampTex": case "_SpecRampTex": return "_SpecRampMap";
                case "_ShadowLutTex": return "_SkinShadowLUT";
                case "_SDFLightmap": return "_SDFLightmap";
                case "_SDFMask": return "_SDFMask";
                case "_HighlightMap": return "_FaceLipMap";
                case "_EmotionMap": return "_EmotionMap";
                case "_HairBrowMask": return "_HairBrowMask";
                case "_FurDirMap": return "_FurDirMap";
                case "_FurMap": return "_FurMap";
                case "_FurDyeMap": return "_FurDyeMap";
                case "_MatcapTex": case "_MatCap": case "_EyeMatcap": return "_EyeMatcap";
                case "_LineMap": return "_HairLineMap";
                case "_StrokeMap": return "_HairStrokeMap";
                case "_MetallicGlossMap": return "_PackedMap";
                case "_OutlineMask": return "_OutlineMask";
                case "_EmissionMap": return "_EmissionMap";
                default: return source;
            }
        }

        void BindSourceSlots(GameObject root, Dictionary<string, Material> materials, List<string> log, Report report, string buildId)
        {
            var document = JsonUtility.FromJson<RendererDocument>(File.ReadAllText(RendererSlotsManifest));
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (document?.renderers == null || document.renderers.Length != renderers.Length)
                throw new InvalidDataException("Original and imported renderer counts differ.");
            int sourceSlotCount = document.renderers.Sum(contract => contract.materials?.Length ?? 0);
            if ((useYvonneAliases || document.rendererCount != 0) && document.rendererCount != document.renderers.Length
                || (useYvonneAliases || document.slotCount != 0) && document.slotCount != sourceSlotCount)
                throw new InvalidDataException("Renderer slot manifest counts do not match its source records.");
            if (useYvonneAliases && (document.characterId != characterId
                || document.sourceBuild != buildId
                || document.rootName != ExactRoot
                || document.rootPathId != exactPathId.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                throw new InvalidDataException("Yvonne renderer slot manifest does not match the audited source identity.");
            var contracts = document.renderers.ToDictionary(contract => contract.name, StringComparer.Ordinal);
            foreach (var renderer in renderers)
            {
                if (!contracts.Remove(renderer.name, out RendererSlots contract) || contract.materials == null || contract.materials.Length == 0)
                    throw new InvalidDataException("Missing source slot sequence for " + renderer.name);
                var importedSlots = renderer.sharedMaterials;
                if (importedSlots.Length == 0 || importedSlots.Length > contract.materials.Length
                    || importedSlots.Where((material, index) => material == null || material.name.Split('.')[0] != contract.materials[index]).Any())
                    throw new InvalidDataException("FBX slot order differs from the source prefab: " + renderer.name);
                var replacement = new Material[contract.materials.Length];
                for (int i = 0; i < replacement.Length; i++)
                {
                    string materialName = contract.materials[i];
                    if (!materials.TryGetValue(materialName, out replacement[i]))
                        throw new InvalidDataException("Source material is unavailable: " + renderer.name + "[" + i + "]=" + materialName);
                    log.Add(renderer.name + "[" + i + "]=" + materialName);
                }
                // Unity draws extra material slots against the last submesh, as in the source prefab.
                renderer.sharedMaterials = replacement;
                renderer.enabled = contract.enabled && !sourceIsVfx(replacement);
                renderer.gameObject.SetActive(contract.activeSelf);
                report.slotCount += replacement.Length;
            }
            if (contracts.Count != 0 || report.slotCount != sourceSlotCount)
                throw new InvalidDataException("Source renderer material slots were not bound completely.");
        }

        static bool sourceIsVfx(Material[] slots) => slots.Any(m => m != null && m.name.IndexOf("_fx_", StringComparison.OrdinalIgnoreCase) >= 0);

        static Texture BuiltinTexture(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            switch (name.ToLowerInvariant())
            {
                case "black": return Texture2D.blackTexture;
                case "white": return Texture2D.whiteTexture;
                case "gray": case "grey": return Texture2D.grayTexture;
                case "bump": case "normal": return Texture2D.normalTexture;
                default: return null;
            }
        }
        static int MaterialType(string name)
        {
            if (name.IndexOf("Overlay", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("shadow_common", StringComparison.OrdinalIgnoreCase) >= 0) return 5;
            if (name.IndexOf("hair", StringComparison.OrdinalIgnoreCase) >= 0) return 3;
            if (name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            if (name.IndexOf("iris", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("brow", StringComparison.OrdinalIgnoreCase) >= 0) return 4;
            if (name.IndexOf("body", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
            return 1;
        }
        static void SetFloat(Material material, string property, float value) { if (material.HasProperty(property)) material.SetFloat(property, value); }
        static void SetKeyword(Material material, string keyword, bool enabled)
        {
            var keywords = new HashSet<string>(material.shaderKeywords ?? Array.Empty<string>(), StringComparer.Ordinal);
            if (enabled) keywords.Add(keyword); else keywords.Remove(keyword);
            material.shaderKeywords = keywords.ToArray();
        }
        static string SafeName(string name) => name.Replace('/', '_').Replace('\\', '_');

        string FindTexture(string name)
        {
            string[] candidates = { TextureRoot + "/" + name, TextureRoot + "/" + name + ".png" };
            foreach (string candidate in candidates) if (File.Exists(candidate)) return candidate;
            string stem = Path.GetFileNameWithoutExtension(name);
            return Directory.Exists(TextureRoot) ? Directory.GetFiles(TextureRoot, stem + ".*", SearchOption.TopDirectoryOnly)
                .Where(path => !path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                .Select(path => path.Replace('\\', '/')).FirstOrDefault() : null;
        }

        List<EndfieldMotionEntry> ReadMotions(GameObject actor, Report report)
        {
            var document = JsonUtility.FromJson<MotionDocument>(File.ReadAllText(MotionManifestPath));
            if (document == null || document.motions == null) throw new InvalidDataException("Invalid staged motion manifest.");
            var paths = new HashSet<string>(actor.GetComponentsInChildren<Transform>(true).Select(t => AnimationUtility.CalculateTransformPath(t, actor.transform)), StringComparer.Ordinal);
            var entries = new List<EndfieldMotionEntry>();
            var failures = new List<string>();
            var requiresHumanoidBake = new List<string>();
            var optionalMissing = new HashSet<string>(StringComparer.Ordinal);
            foreach (var staged in document.motions)
            {
                if (staged == null || string.IsNullOrWhiteSpace(staged.asset)) { failures.Add("<null>"); continue; }
                string assetPath = Root + "/" + staged.asset.Replace('\\', '/').TrimStart('/');
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
                if (clip == null) { failures.Add(assetPath + ": import failed"); continue; }
                // These alternate Yvonne relax clips store the body in Animator muscle curves.
                if (useYvonneAliases && RequiresYvonneHumanoidBake(staged.name))
                {
                    requiresHumanoidBake.Add(staged.name);
                    entries.Add(new EndfieldMotionEntry { id = staged.name, source = assetPath, bindingStatus = "requires Humanoid-to-Transform bake" });
                    continue;
                }
                string[] missing = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => b.type == typeof(Transform) && !paths.Contains(b.path))
                    .Select(b => b.path).Distinct().ToArray();
                string[] optional = useYvonneAliases ? missing.Where(IsOptionalMotionPath).ToArray() : Array.Empty<string>();
                string[] requiredMissing = missing.Except(optional, StringComparer.Ordinal).ToArray();
                foreach (string path in optional) optionalMissing.Add(path);
                bool finite = clip.length > 0 && !float.IsNaN(clip.length) && !float.IsInfinity(clip.length);
                bool valid = finite && requiredMissing.Length == 0;
                if (!valid) failures.Add(Path.GetFileName(assetPath) + ": " + string.Join(",", requiredMissing.Length == 0 ? missing : requiredMissing));
                string status = valid
                    ? optional.Length == 0
                        ? "verified: hierarchy path audit passed; native features remain separate"
                        : "verified: body hierarchy path audit passed; optional physical hair paths omitted: " + string.Join(",", optional.Take(4))
                    : "rejected: required hierarchy path audit failed";
                entries.Add(new EndfieldMotionEntry { id = staged.name, displayName = DisplayName(staged.name), category = Category(staged.name), source = assetPath, provenance = "Local staged original " + assetName + " animation", bindingStatus = status, clip = valid ? clip : null, loop = IsLoop(staged.name) });
            }
            report.motionBindingFailures = failures.ToArray();
            report.motionsRequiringHumanoidBake = requiresHumanoidBake.ToArray();
            report.optionalMotionBindingPaths = optionalMissing.OrderBy(path => path, StringComparer.Ordinal).ToArray();
            report.optionalMotionBindingCount = report.optionalMotionBindingPaths.Length;
            return entries;
        }

        static bool RequiresYvonneHumanoidBake(string motionId) =>
            motionId == "A_actor_yvonne_relax_loop" || motionId == "A_actor_yvonne_relax_sp_02";

        void PublishConvertedMotions(List<EndfieldMotionEntry> entries, Report report)
        {
            var published = new List<string>();
            foreach (EndfieldMotionEntry entry in entries.Where(candidate => candidate.IsPlayable))
            {
                string path = ConvertedMotionRoot + "/" + SafeName(entry.clip.name) + ".anim";
                entry.clip = EndfieldAnimationBasisAdapter.Publish(entry.clip, path);
                entry.provenance += "; converted source TRS to imported actor basis";
                entry.bindingStatus += "; converted to imported-space animation basis";
                published.Add(AssetDatabase.GetAssetPath(entry.clip));
            }
            AssetDatabase.SaveAssets();
            report.convertedMotionCount = published.Count;
            report.convertedMotionAssets = published.ToArray();
            if (published.Count != report.boundMotionCount)
                throw new InvalidDataException("Converted motion count differs from the playable source motion count.");
        }
        static bool IsOptionalMotionPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return path.IndexOf("hair_mawei_", StringComparison.OrdinalIgnoreCase) >= 0
                || path.EndsWith("Nub", StringComparison.OrdinalIgnoreCase)
                || path.IndexOf("/IK_", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("Lookat", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        static string Category(string name) { if (name.IndexOf("uiteam", StringComparison.OrdinalIgnoreCase) >= 0) return "Team"; if (name.IndexOf("gacha", StringComparison.OrdinalIgnoreCase) >= 0) return "Gacha"; if (name.IndexOf("relax", StringComparison.OrdinalIgnoreCase) >= 0) return "Relax"; if (name.IndexOf("skill", StringComparison.OrdinalIgnoreCase) >= 0) return "Skill"; if (name.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0) return "Weapon"; if (name.IndexOf("equip", StringComparison.OrdinalIgnoreCase) >= 0) return "Equipment"; return "Overview"; }
        static bool IsLoop(string name) => name.IndexOf("loop", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0;
        string DisplayName(string name) => (name ?? assetName + " motion").Replace("A_actor_" + motionToken + "_", "").Replace('_', ' ');
        static void EnsureDirectory(string path) { string dir = Path.GetDirectoryName(path)?.Replace('\\', '/'); if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir); }
    }
}
