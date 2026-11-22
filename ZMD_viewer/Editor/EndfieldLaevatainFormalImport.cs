using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HoShader.ZMD.Viewer;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>
    /// Imports the complete local Laevatain source set into an auditable formal
    /// actor candidate. The source Endfield/Lit materials are converted by
    /// serialized property names; no reference-project shader is copied into
    /// the package. Scene registration is deliberately a later step after the
    /// model and motion binding report passes.
    /// </summary>
    public static class EndfieldLaevatainFormalImport
    {
        const string Root = "Assets/EndfieldLocal/Laevatain";
        // Only the build-locked workspace staged by Stage-CharacterWorkspace is
        // accepted. Historical widget/research exports are not body sources.
        const string SourceModel = Root + "/model.fbx";
        const string MaterialPropertiesPath = Root + "/material_properties.json";
        const string TargetMaterials = Root + "/Materials";
        const string ConvertedMotionRoot = Root + "/ConvertedMotions";
        const string NativeRestPosePath = Root + "/NativeRestPose.json";
        const string SourceTextures = Root + "/SourceTextures";
        const string MotionRoot = Root + "/RawMotions";
        const string NativeStreamsManifest = Root + "/NativeMeshStreams/native-mesh-streams.json";
        const string NativeMeshes = Root + "/Meshes";
        const string ProfilePath = "Assets/EndfieldPreview/Viewer/Laevatain.asset";
        const string ControllerPath = Root + "/Laevatain.controller";
        const string ReportPath = "TestResults/LaevatainIntegration/formal-import.json";
        const string ShaderName = "HoShader/Endfield/URP/Character";
        const string ExactRoot = "chr_0016_laevat_uimodel";
        const long ExactPathId = 2646101520071399814L;

        [Serializable] sealed class Report
        {
            public string schema = "zmd-laevatain-formal-import-v1";
            public string utc, unity, project, error, boundary;
            public bool passed, sourceModelImported, workspaceContractValid, shaderAvailable;
            public bool materialsPublished, prefabPublished, profilePublished, controllerPublished;
            public bool nativeStreamsRestored;
            public int sourceMaterialCount, targetMaterialCount, rendererCount, slotCount;
            public int nativeStreamMeshCount;
            public int boundMotionCount, totalMotionCount, missingMotionBindings;
            public int convertedMotionCount;
            public bool nativeRestPoseApplied;
            public string nativeRestPoseSource;
            public string motionBasis = "C=diag(-1,1,-1); missing Transform channels use native rest values when they differ from the imported actor rest pose.";
            public string[] missingFiles = Array.Empty<string>();
            public string[] sourceMaterialNames = Array.Empty<string>();
            public string[] targetMaterialPaths = Array.Empty<string>();
            public string[] motionBindingFailures = Array.Empty<string>();
            public string[] rendererMaterialBindings = Array.Empty<string>();
            public string[] unmatchedMaterialSlots = Array.Empty<string>();
        }

        [Serializable] sealed class MaterialDocument { public MaterialRecord[] materials; }
        [Serializable] sealed class MaterialRecord
        {
            public string name, shader_name;
            public TextureSlot[] texture_slots;
            public ScalarInput[] floats;
            public ColorInput[] colors;
        }
        [Serializable] sealed class TextureSlot { public string slot, texture_name; }
        [Serializable] sealed class ScalarInput { public string name; public float value; }
        [Serializable] sealed class ColorInput { public string name; public SourceColor value; }
        [Serializable] sealed class SourceColor { public float R, G, B, A; }

        sealed class SourceMaterialData
        {
            public string path, name, renderType;
            public readonly Dictionary<string, string> textureGuids = new Dictionary<string, string>();
            public readonly Dictionary<string, float> floats = new Dictionary<string, float>();
            public readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
            public readonly HashSet<string> keywords = new HashSet<string>(StringComparer.Ordinal);
        }

        [MenuItem("HoShader/Endfield Viewer/Import Laevatain formal actor candidate")]
        public static void ImportMenu() => ImportBatch();

        public static void ImportBatch()
        {
            var report = new Report {
                utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                project = Path.GetFullPath("."),
                boundary = "Build-locked chr_0016_laevat_uimodel workspace with exact PathID, audited material JSON, exported textures and staged original motions. Camera, captured light sequence, MC1, IK/LookAt, effect timing and original pixel parity remain separate contracts."
            };
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                EndfieldWorkspaceContract.Require(Root, "laevatain", ExactRoot, ExactPathId);
                report.workspaceContractValid = true;
                var missing = RequiredFiles().Where(path => !File.Exists(path)).ToArray();
                report.missingFiles = missing;
                if (missing.Length != 0) throw new InvalidDataException("Laevatain formal source set is incomplete: " + string.Join(", ", missing));
                var shader = Shader.Find(ShaderName);
                report.shaderAvailable = shader != null;
                if (shader == null) throw new InvalidDataException("Target character shader is unavailable: " + ShaderName);
                var importer = AssetImporter.GetAtPath(SourceModel) as ModelImporter;
                if (importer == null) throw new InvalidDataException("Laevatain source FBX importer is unavailable: " + SourceModel);
                // Keep the source FBX contract identical to the validated Seraph
                // path. Axis baking and hierarchy preservation are part of the
                // skinning contract; only enabling readable vertex data is not
                // sufficient for the authored root/bone basis.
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
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(SourceModel);
                report.sourceModelImported = model != null;
                if (model == null) throw new InvalidDataException("Laevatain build-locked FBX did not import: " + SourceModel);

                var source = ParseSourceMaterials(MaterialPropertiesPath).ToArray();
                report.sourceMaterialCount = source.Length;
                report.sourceMaterialNames = source.Select(m => m.name).ToArray();
                if (source.Length == 0) throw new InvalidDataException("Laevatain material_properties.json contains no materials.");
                Directory.CreateDirectory(TargetMaterials);
                var targetPaths = new List<string>();
                foreach (var item in source)
                {
                    string targetPath = TargetMaterials + "/" + item.name + ".mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(targetPath);
                    if (material == null) { material = new Material(shader) { name = item.name }; AssetDatabase.CreateAsset(material, targetPath); }
                    else material.shader = shader;
                    ApplyMaterial(item, material);
                    EditorUtility.SetDirty(material);
                    targetPaths.Add(targetPath);
                }
                AssetDatabase.SaveAssets();
                report.targetMaterialCount = targetPaths.Count;
                report.targetMaterialPaths = targetPaths.ToArray();
                report.materialsPublished = targetPaths.Count == source.Length;

                var actor = NormalizeImportedRoot(Object.Instantiate(model));
                actor.name = "chr_0016_laevat_formal_candidate";
                actor.hideFlags = HideFlags.None;
                var nativeStreams = EndfieldOriginalMeshStreams.Apply(actor, NativeStreamsManifest, NativeMeshes);
                report.nativeStreamMeshCount = nativeStreams.Length;
                report.nativeStreamsRestored = nativeStreams.Length == actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length
                    && nativeStreams.All(result => result.completeOrientedTopology);
                var materialMap = targetPaths.Select(path => AssetDatabase.LoadAssetAtPath<Material>(path))
                    .Where(material => material != null).ToDictionary(material => material.name, StringComparer.OrdinalIgnoreCase);
                var rendererBindings = new List<string>();
                BindMaterials(actor, materialMap, rendererBindings, report);
                report.rendererCount = actor.GetComponentsInChildren<Renderer>(true).Length;
                report.rendererMaterialBindings = rendererBindings.ToArray();
                if (report.rendererCount == 0 || report.slotCount == 0) throw new InvalidDataException("Laevatain model contains no renderable material slots.");
                if (report.unmatchedMaterialSlots.Length != 0) throw new InvalidDataException("Laevatain body material slots are unmatched: " + string.Join(", ", report.unmatchedMaterialSlots));

                var animator = ResolveMotionAnimator(actor);
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var motionEntries = ReadMotions(animator, report);
                report.totalMotionCount = motionEntries.Count;
                report.boundMotionCount = motionEntries.Count(entry => entry.IsPlayable);
                if (report.boundMotionCount < 12) throw new InvalidDataException("Fewer than 12 Laevatain motions bind to the complete body hierarchy; no formal profile was published.");
                var nativeRestPose = AssetDatabase.LoadAssetAtPath<TextAsset>(NativeRestPosePath);
                if (nativeRestPose == null)
                    throw new InvalidDataException("Laevatain requires the native rest-pose sidecar at " + NativeRestPosePath + ".");
                report.nativeRestPoseApplied = true;
                report.nativeRestPoseSource = NativeRestPosePath;
                PublishConvertedMotions(animator.gameObject, motionEntries, report, nativeRestPose);

                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
                if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
                var machine = controller.layers[0].stateMachine;
                foreach (var entry in motionEntries.Where(entry => entry.clip != null && entry.IsPlayable))
                {
                    var state = machine.states.FirstOrDefault(s => s.state.name == entry.clip.name
                        || s.state.motion == entry.clip).state;
                    if (state == null) state = machine.AddState(entry.clip.name);
                    state.name = entry.clip.name;
                    state.motion = entry.clip; state.writeDefaultValues = true;
                    if (entry.id == "A_actor_laevat_ui_overview_loop") machine.defaultState = state;
                }
                EditorUtility.SetDirty(controller); report.controllerPublished = true;

                // These staged motions are authored Transform curves. Keep the
                // source FBX Generic Avatar so Animator evaluates every exact
                // bone path; converting the actor to Humanoid drops most of
                // those curves.
                var avatar = AssetDatabase.LoadAllAssetsAtPath(SourceModel).OfType<Avatar>()
                    .FirstOrDefault(candidate => candidate != null && candidate.isValid && !candidate.isHuman);
                // The exact exported FBX intentionally carries no Unity Avatar
                // object. Build a Generic Avatar from the audited hierarchy so
                // the authored Transform curves stay on their original paths.
                if (avatar == null) avatar = AvatarBuilder.BuildGenericAvatar(actor, "");
                if (avatar == null || !avatar.isValid) throw new InvalidDataException("Laevatain Generic Avatar could not be built from the audited hierarchy.");
                var nativePose = EndfieldHumanoidAvatarBuilder.CapturePose(actor);
                var avatarPath = Root + "/LaevatainAvatar.asset";
                if (AssetDatabase.LoadAssetAtPath<Avatar>(avatarPath) != null) AssetDatabase.DeleteAsset(avatarPath);
                AssetDatabase.CreateAsset(avatar, avatarPath);
                AssetDatabase.ImportAsset(avatarPath, ImportAssetOptions.ForceSynchronousImport);
                avatar = AssetDatabase.LoadAssetAtPath<Avatar>(avatarPath);
                if (avatar == null || !avatar.isValid || avatar.isHuman)
                    throw new InvalidDataException("Laevatain Generic Avatar could not be persisted.");
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                // The viewer enables this after capturing the authored rest
                // pose. Leaving a default controller state enabled here would
                // seed bones that a sparse clip intentionally does not curve.
                animator.enabled = false;
                nativePose.Restore();
                var hairShadowPath = Root + "/LaevatainHairShadow.prefab";
                PublishHairShadowFeature(actor, hairShadowPath);
                var prefabPath = Root + "/Laevatain.prefab";
                PrefabUtility.SaveAsPrefabAsset(actor, prefabPath);
                report.prefabPublished = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null;
                Object.DestroyImmediate(actor);

                var profile = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
                if (profile == null) { profile = ScriptableObject.CreateInstance<EndfieldCharacterDefinition>(); AssetDatabase.CreateAsset(profile, ProfilePath); }
                profile.characterId = "chr_0016_laevat";
                profile.displayName = "莱万汀 / Laevatain";
                profile.height = 1.7f;
                profile.sourceEvidence = "Build-locked chr_0016_laevat_uimodel workspace; exact PathID; audited source material JSON; exported textures; staged original motions. " + report.boundary;
                profile.motions = motionEntries.Where(entry => entry.IsPlayable).OrderBy(entry => entry.id == "A_actor_laevat_ui_overview_loop" ? 0 : 1).ThenBy(entry => entry.id).ToArray();
                EditorUtility.SetDirty(profile); report.profilePublished = true;
                AssetDatabase.SaveAssets();
                report.passed = report.sourceModelImported && report.workspaceContractValid && report.shaderAvailable
                    && report.materialsPublished && report.prefabPublished && report.profilePublished && report.controllerPublished
                    && report.nativeStreamsRestored && report.nativeRestPoseApplied
                    && report.boundMotionCount >= 12;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_LAEVAT_FORMAL_IMPORT_OK" : "ZMD_LAEVAT_FORMAL_IMPORT_REJECTED")
                + " materials=" + report.targetMaterialCount + " motions=" + report.boundMotionCount + "/" + report.totalMotionCount + " report=" + ReportPath);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static string[] RequiredFiles()
        {
            var files = new List<string> { SourceModel, MaterialPropertiesPath, NativeStreamsManifest, Root + "/workspace.json", Root + "/model_contract_audit.json" };
            files.AddRange(Directory.Exists(SourceTextures) ? Directory.GetFiles(SourceTextures, "*.png") : Array.Empty<string>());
            files.AddRange(Directory.Exists(MotionRoot) ? Directory.GetFiles(MotionRoot, "*.anim") : Array.Empty<string>());
            return files.ToArray();
        }

        static IEnumerable<SourceMaterialData> ParseSourceMaterials(string path)
        {
            var document = JsonUtility.FromJson<MaterialDocument>(File.ReadAllText(path));
            if (document == null || document.materials == null) throw new InvalidDataException("Invalid Laevatain material_properties.json: " + path);
            foreach (var item in document.materials)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.name)) continue;
                var result = new SourceMaterialData { path = path, name = item.name, renderType = item.shader_name };
                foreach (var slot in item.texture_slots ?? Array.Empty<TextureSlot>())
                {
                    if (slot == null || string.IsNullOrWhiteSpace(slot.slot) || string.IsNullOrWhiteSpace(slot.texture_name)) continue;
                    string texturePath = FindTexturePath(slot.texture_name);
                    if (texturePath == null) continue;
                    string guid = AssetDatabase.AssetPathToGUID(texturePath);
                    if (!string.IsNullOrEmpty(guid)) result.textureGuids[slot.slot] = guid;
                }
                foreach (var scalar in item.floats ?? Array.Empty<ScalarInput>())
                    if (scalar != null && !string.IsNullOrEmpty(scalar.name)) result.floats[scalar.name] = scalar.value;
                foreach (var color in item.colors ?? Array.Empty<ColorInput>())
                    if (color?.value != null && !string.IsNullOrEmpty(color.name)) result.colors[color.name] = new Color(color.value.R, color.value.G, color.value.B, color.value.A);
                yield return result;
            }
        }

        static string FindTexturePath(string textureName)
        {
            string stem = Path.GetFileNameWithoutExtension(textureName ?? string.Empty);
            if (string.IsNullOrEmpty(stem) || !Directory.Exists(SourceTextures)) return null;
            return Directory.GetFiles(SourceTextures, "*.png", SearchOption.TopDirectoryOnly)
                .FirstOrDefault(path => string.Equals(Path.GetFileNameWithoutExtension(path), stem, StringComparison.OrdinalIgnoreCase))
                ?.Replace('\\', '/');
        }

        static void ApplyMaterial(SourceMaterialData source, Material target)
        {
            float materialType = MaterialType(source.name, source.renderType);
            target.SetFloat("_MaterialType", materialType);
            CopyTexture(source, target, "_BaseMap", "_BaseMap", "_MainTex");
            bool hair = source.name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0;
            // Hair carries a diffuse normal and a packed HN split-normal. The
            // character shader consumes the latter for its native hair path.
            if (hair) CopyTexture(source, target, "_BumpMap", "_SplitNormalMap", "_BumpMap", "_NormalMap");
            else CopyTexture(source, target, "_BumpMap", "_BumpMap", "_MixedNormalMap", "_MixedNormal", "_NormalMap");
            // The build-locked HGRP export uses the canonical serialized
            // MetallicGloss/Diff/Spec slot names. Keep legacy aliases for
            // older staged material records, but never drop the current ones.
            CopyTexture(source, target, "_PackedMap", "_MetallicGlossMap", "_PBRMaskMap", "_PMaskMap", "_MaskMap");
            CopyTexture(source, target, "_DiffRampMap", "_DiffRampMap", "_DiffuseRampMap", "_RampMap");
            CopyTexture(source, target, "_SpecRampMap", "_SpecRampMap", "_SpecularRampMap");
            CopyTexture(source, target, "_EmissionMap", "_EmissionMap");
            CopyTexture(source, target, "_SDFLightmap", "_SDFLightmap", "_SDFMap");
            CopyTexture(source, target, "_SDFMask", "_SDFMask", "_CustomMask", "_EyeShadowMask");
            CopyTexture(source, target, "_EmotionMap", "_EmotionMap");
            CopyTexture(source, target, "_FaceLipMap", "_HighlightMap", "_LipHighlightMask");
            CopyTexture(source, target, "_OutlineMask", "_OutlineMask");
            if (materialType == 0 || materialType == 2 ||
                (materialType == 4 && source.name.IndexOf("Brow", StringComparison.OrdinalIgnoreCase) >= 0))
                CopyTexture(source, target, "_SkinShadowLUT", "_ShadowLutTex");
            CopyTexture(source, target, "_HairBrowMask", "_HairBrowMask");
            CopyTexture(source, target, "_HairLineMap", "_LineMap");
            CopyTexture(source, target, "_HairStrokeMap", "_StrokeMap");
            // Iris source materials use the capitalized _MatCap property;
            // keep that matcap instead of silently falling back to black.
            CopyTexture(source, target, "_EyeMatcap", "_EyeMatcap", "_MatcapMap", "_MatCap");
            if (target.HasProperty("_UsePackedMap")) target.SetFloat("_UsePackedMap", HasAny(source, "_MetallicGlossMap", "_PBRMaskMap", "_PMaskMap", "_MaskMap") ? 1 : 0);
            if (target.HasProperty("_UseDiffRamp")) target.SetFloat("_UseDiffRamp", HasAny(source, "_DiffRampMap", "_DiffuseRampMap", "_RampMap") ? 1 : 0);
            if (target.HasProperty("_UseSpecRamp")) target.SetFloat("_UseSpecRamp", HasAny(source, "_SpecRampMap", "_SpecularRampMap") ? 1 : 0);
            if (target.HasProperty("_FaceLipStrength") && HasAny(source, "_LipHighlightMask")) target.SetFloat("_FaceLipStrength", 1);
            if (target.HasProperty("_UseNativeHighlight") && HasAny(source, "_LipHighlightMask")) target.SetFloat("_UseNativeHighlight", 1);
            if (target.HasProperty("_UseEmotionMap")) target.SetFloat("_UseEmotionMap", HasAny(source, "_EmotionMap") ? 1 : 0);
            if (target.HasProperty("_FaceLipStrength") && HasAny(source, "_HighlightMap", "_LipHighlightMask")) target.SetFloat("_FaceLipStrength", 1);
            if (target.HasProperty("_UseNativeHighlight") && HasAny(source, "_HighlightMap", "_LipHighlightMask")) target.SetFloat("_UseNativeHighlight", 1);
            if (source.name.IndexOf("Iris", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (target.HasProperty("_EyeNative")) target.SetFloat("_EyeNative", 1);
                if (target.HasProperty("_EyeMatcapStrength")) target.SetFloat("_EyeMatcapStrength", source.floats.TryGetValue("_UseMatCap", out float useMatcap) ? useMatcap : 1);
            }
            if (target.HasProperty("_IsFace")) target.SetFloat("_IsFace", source.name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0);
            if (target.HasProperty("_IsSkin")) target.SetFloat("_IsSkin", source.name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0);
            CopyFloat(source, target, "_Roughness", "_Glossiness", "_Smoothness");
            CopyFloat(source, target, "_OcclusionStrength", "_OcclusionStrength");
            CopyFloat(source, target, "_OutlineWidth", "_OutlineWidth");
            CopyFloat(source, target, "_RimIntensity", "_RimIntensity");
            CopyFloat(source, target, "_RimPower", "_RimPower");
            CopyFloat(source, target, "_BumpScale", "_BumpScale");
            CopyFloat(source, target, "_DirectIntensity", "_DirectLightingIntensity", "_DirectIntensity");
            CopyFloat(source, target, "_IndirectIntensity", "_GIIntensity", "_IndirectIntensity");
            CopyFloat(source, target, "_SpecularStrength", "_SpecularStrength");
            CopyFloat(source, target, "_SSS_Value", "_SSS_Value");
            CopyFloat(source, target, "_SSS_Radius", "_SSS_Radius");
            CopyFloat(source, target, "_AnisotropyValue", "_AnisotropicHLIntensity", "_AnisotropyValue");
            if (hair)
            {
                CopyFloat(source, target, "_AnisotropyDirX", "_AnisotropyDirX");
                CopyFloat(source, target, "_AnisotropyValue", "_AnisotropyValue");
                CopyFloat(source, target, "_AnisotropyValue2", "_AnisotropyValue2");
                CopyFloat(source, target, "_AnisotropyRange2", "_AnisotropyRange2");
                CopyFloat(source, target, "_AnisotropyEdgeFade", "_AnisotropyEdgeFade");
                if (target.HasProperty("_AnisotropyIntensity"))
                {
                    float enabled = source.floats.TryGetValue("_Anisotropy", out float aniso) ? aniso : 1;
                    float intensity = source.floats.TryGetValue("_AnisotropyIntensity", out float value) ? value : 1;
                    target.SetFloat("_AnisotropyIntensity", enabled * intensity);
                }
                CopyFloat(source, target, "_HairBrowMaskThreshold", "_HairBrowMaskThreshold");
                CopyFloat(source, target, "_DrawUnderBrow", "_HairDrawUnderBrow");
            }
            CopyFloat(source, target, "_OutlineStrength", "_Outline");
            CopyFloat(source, target, "_Cutoff", "_Cutoff");
            CopyColor(source, target, "_EmissionColor", "_EmissionColor");
            CopyColor(source, target, "_AnisotropyColor2", "_AnisotropyColor2");
            CopyColor(source, target, "_BaseColor", "_BaseColor", "_Color");
            CopyColor(source, target, "_OutlineColor", "_OutlineColor");
            if (source.keywords.Contains("_NORMALMAP") && target.HasProperty("_NormalEncoding")) target.SetFloat("_NormalEncoding", 1);
            if (hair && target.HasProperty("_UseSpecBumpMap")) target.SetFloat("_UseSpecBumpMap", HasAny(source, "_SplitNormalMap") ? 1 : 0);
            if (source.name.IndexOf("HairShadow", StringComparison.OrdinalIgnoreCase) >= 0 && target.HasProperty("_OverlayNative")) target.SetFloat("_OverlayNative", 0);
            if (target.HasProperty("_ReceiveShadows")) target.SetFloat("_ReceiveShadows", 1);
        }

        static void BindMaterials(GameObject root, Dictionary<string, Material> materialMap,
            List<string> rendererBindings, Report report)
        {
            var unmatched = new List<string>(report.unmatchedMaterialSlots ?? Array.Empty<string>());
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials ?? Array.Empty<Material>();
                var replacement = new Material[slots.Length];
                for (int i = 0; i < slots.Length; i++)
                {
                    string sourceName = slots[i] != null ? slots[i].name : string.Empty;
                    string key = ResolveMaterialAlias(sourceName, materialMap);
                    if (key == null) unmatched.Add(root.name + "/" + renderer.name + "[" + i + "]=" + sourceName);
                    replacement[i] = key != null ? materialMap[key] : slots[i];
                    rendererBindings.Add(root.name + "/" + renderer.name + "[" + i + "]="
                        + (replacement[i] != null ? replacement[i].name : "<null>"));
                }
                renderer.sharedMaterials = replacement;
                report.slotCount += replacement.Length;
            }
            report.unmatchedMaterialSlots = unmatched.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        static void PublishHairShadowFeature(GameObject actor, string path)
        {
            var feature = Object.Instantiate(actor);
            feature.name = "Laevatain hair shadow feature input";
            foreach (var renderer in feature.GetComponentsInChildren<Renderer>(true))
            {
                bool keep = renderer.name.IndexOf("hairshadow", StringComparison.OrdinalIgnoreCase) >= 0
                    || renderer.name.IndexOf("hair_shadow", StringComparison.OrdinalIgnoreCase) >= 0;
                renderer.enabled = keep;
            }
            feature.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(feature, path);
            Object.DestroyImmediate(feature);
        }

        // FBX preserves the authored renderer names while the audited source
        // materials use compact semantic names. Unity can also append a
        // numeric suffix when the same material is embedded in both FBXs, so
        // substring matching alone is not a stable contract.
        static string ResolveMaterialAlias(string sourceName, Dictionary<string, Material> materialMap)
        {
            if (string.IsNullOrWhiteSpace(sourceName)) return null;
            string normalized = sourceName.Trim();
            int suffix = normalized.IndexOf('.', StringComparison.Ordinal);
            if (suffix >= 0) normalized = normalized.Substring(0, suffix);
            string exact = FindMaterial(materialMap, normalized);
            if (exact != null) return exact;
            normalized = normalized.Replace("browAlpha", "brow", StringComparison.OrdinalIgnoreCase)
                .Replace("irisAlpha", "iris", StringComparison.OrdinalIgnoreCase);
            exact = FindMaterial(materialMap, normalized);
            if (exact != null) return exact;
            if (normalized.IndexOf("_fx_", StringComparison.OrdinalIgnoreCase) >= 0)
                return materialMap.Keys.FirstOrDefault(k => k.IndexOf("_fx_", StringComparison.OrdinalIgnoreCase) >= 0);
            if (normalized.StartsWith("M_eyeshadow_common_01", StringComparison.OrdinalIgnoreCase))
                return FindMaterial(materialMap, "Lavaet_EyeShadow");
            if (normalized.StartsWith("M_hairshadow_common_01", StringComparison.OrdinalIgnoreCase))
                return FindMaterial(materialMap, "Lavaet_HairShadow");
            if (!normalized.StartsWith("M_actor_laevat_", StringComparison.OrdinalIgnoreCase)) return null;
            string semantic = normalized.Substring("M_actor_laevat_".Length);
            if (semantic.StartsWith("body_", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Body");
            if (semantic.StartsWith("brow_", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Brow");
            if (semantic.StartsWith("face_", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Face");
            if (semantic.StartsWith("hair_", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Hair");
            if (semantic.StartsWith("iris_", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Iris");
            if (semantic.StartsWith("cloth_01", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Cloth_01");
            if (semantic.StartsWith("cloth_02", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Cloth_02");
            if (semantic.StartsWith("cloth_03", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Cloth_03");
            if (semantic.StartsWith("cloth_04", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Cloth_05");
            if (semantic.StartsWith("cloth_05", StringComparison.OrdinalIgnoreCase)) return FindMaterial(materialMap, "Lavaet_Cloth_05");
            return null;
        }

        static string FindMaterial(Dictionary<string, Material> materialMap, string name)
            => materialMap.ContainsKey(name) ? name : materialMap.Keys.FirstOrDefault(k => string.Equals(k, name, StringComparison.OrdinalIgnoreCase));

        static Animator ResolveMotionAnimator(GameObject actor)
        {
            var existing = actor.GetComponentInChildren<Animator>(true);
            var motionRoot = FindMotionRoot(actor);
            if (motionRoot != null && (existing == null || existing.transform != motionRoot))
            {
                if (existing != null) existing.enabled = false;
                var childAnimator = motionRoot.GetComponent<Animator>();
                if (childAnimator == null) childAnimator = motionRoot.gameObject.AddComponent<Animator>();
                existing = childAnimator;
            }
            return existing ?? actor.AddComponent<Animator>();
        }

        // preserveHierarchy keeps the audited game root below Unity's FBX
        // wrapper. Playback paths and renderer bindposes are relative to that
        // exact root, so remove only the importer wrapper before publishing.
        static GameObject NormalizeImportedRoot(GameObject wrapper)
        {
            var child = wrapper.transform.Find(ExactRoot);
            if (child == null) return wrapper;
            child.SetParent(null, true);
            Object.DestroyImmediate(wrapper);
            return child.gameObject;
        }

        static Transform FindMotionRoot(GameObject actor)
        {
            var firstClipPath = Directory.Exists(MotionRoot)
                ? Directory.GetFiles(MotionRoot, "*.anim").OrderBy(p => p, StringComparer.OrdinalIgnoreCase).FirstOrDefault()
                : null;
            var clip = firstClipPath == null ? null : AssetDatabase.LoadAssetAtPath<AnimationClip>(firstClipPath.Replace('\\', '/'));
            var binding = clip == null ? null : AnimationUtility.GetCurveBindings(clip)
                .FirstOrDefault(b => b.type == typeof(Transform) && !string.IsNullOrEmpty(b.path)).path;
            if (string.IsNullOrEmpty(binding)) return null;
            string firstSegment = binding.Split('/')[0];
            var candidates = actor.GetComponentsInChildren<Transform>(true)
                .Where(t => t.Find(firstSegment) != null)
                .Select(t => new {
                    transform = t,
                    score = AnimationUtility.GetCurveBindings(clip).Count(b => b.type == typeof(Transform) && t.Find(b.path) != null),
                    depth = AnimationUtility.CalculateTransformPath(t, actor.transform).Count(c => c == '/')
                })
                .OrderByDescending(c => c.score).ThenByDescending(c => c.depth).ToArray();
            return candidates.Length != 0 && candidates[0].score > 0 ? candidates[0].transform : null;
        }

        static List<EndfieldMotionEntry> ReadMotions(Animator animator, Report report)
        {
            if (animator == null) throw new InvalidDataException("Laevatain motion audit requires a resolved Animator root.");
            var root = animator.transform;
            var paths = new HashSet<string>(root.GetComponentsInChildren<Transform>(true).Select(t => AnimationUtility.CalculateTransformPath(t, root)), StringComparer.Ordinal);
            var entries = new List<EndfieldMotionEntry>(); var failures = new List<string>();
            foreach (string path in Directory.GetFiles(MotionRoot, "*.anim").OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                string assetPath = path.Replace('\\', '/');
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
                if (clip == null) { failures.Add(Path.GetFileName(path) + ": import failed"); continue; }
                var missing = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => b.type == typeof(Transform) && !paths.Contains(b.path) && !IsOptionalMotionPath(b.path))
                    .Select(b => b.path).Distinct().Take(4).ToArray();
                bool finite = clip.length > 0 && !float.IsNaN(clip.length) && !float.IsInfinity(clip.length);
                string status = missing.Length == 0 && finite ? "verified: body hierarchy path audit passed; authored hair/weapon helper curves may be omitted when the body export has no target bone" : "rejected: body hierarchy path audit failed";
                if (missing.Length != 0 || !finite) { report.missingMotionBindings += missing.Length == 0 ? 1 : missing.Length; failures.Add(Path.GetFileName(path) + ": " + string.Join(",", missing)); }
                string id = Path.GetFileNameWithoutExtension(path).Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries).Length > 0
                    ? Path.GetFileNameWithoutExtension(path).Substring(0, Path.GetFileNameWithoutExtension(path).LastIndexOf('_')) : clip.name;
                entries.Add(new EndfieldMotionEntry { id = id, displayName = DisplayName(id), category = Category(id), source = assetPath, provenance = "Local staged original animation; full-body formal import audit", bindingStatus = status, clip = clip, loop = IsLoop(id) });
            }
            report.motionBindingFailures = failures.ToArray();
            return entries;
        }

        static void PublishConvertedMotions(GameObject motionRoot, List<EndfieldMotionEntry> entries,
            Report report, TextAsset nativeRestPose)
        {
            int publishedCount = 0;
            foreach (EndfieldMotionEntry entry in entries.Where(candidate => candidate.IsPlayable))
            {
                string path = ConvertedMotionRoot + "/" + Path.GetFileNameWithoutExtension(entry.source) + ".anim";
                entry.clip = EndfieldAnimationBasisAdapter.PublishWithRest(entry.clip, path,
                    nativeRestPose, "chr_0016_laevat", motionRoot);
                entry.provenance += "; converted source TRS to imported actor basis";
                entry.bindingStatus += "; converted to imported-space animation basis";
                publishedCount++;
            }
            AssetDatabase.SaveAssets();
            report.convertedMotionCount = publishedCount;
            if (publishedCount != report.boundMotionCount)
                throw new InvalidDataException("Converted Laevatain motion count differs from bound source count.");
        }

        static bool IsOptionalMotionPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return path.EndsWith("Nub", StringComparison.OrdinalIgnoreCase)
                || path.IndexOf("/Hair_base_", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("/wep_", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("_ty_", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("_tz_", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("Lookat", StringComparison.OrdinalIgnoreCase) >= 0
                || path.IndexOf("/IK_", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static void CopyTexture(SourceMaterialData source, Material target, string destination, params string[] candidates)
        {
            if (!target.HasProperty(destination)) return;
            foreach (string candidate in candidates)
            {
                if (!source.textureGuids.TryGetValue(candidate, out string guid)) continue;
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var texture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                if (texture != null) { target.SetTexture(destination, texture); return; }
            }
        }

        static bool HasAny(SourceMaterialData source, params string[] names) => names.Any(source.textureGuids.ContainsKey);
        static void CopyFloat(SourceMaterialData source, Material target, string destination, params string[] candidates) { if (!target.HasProperty(destination)) return; foreach (string candidate in candidates) if (source.floats.TryGetValue(candidate, out float value)) { target.SetFloat(destination, value); return; } }
        static void CopyColor(SourceMaterialData source, Material target, string destination, params string[] candidates) { if (!target.HasProperty(destination)) return; foreach (string candidate in candidates) if (source.colors.TryGetValue(candidate, out Color value)) { target.SetColor(destination, value); return; } }
        static float MaterialType(string name, string renderType) { if (name.IndexOf("Face", StringComparison.OrdinalIgnoreCase) >= 0) return 2; if (name.IndexOf("Hair", StringComparison.OrdinalIgnoreCase) >= 0) return 3; if (name.IndexOf("Eye", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Iris", StringComparison.OrdinalIgnoreCase) >= 0) return 4; if (name.IndexOf("Brow", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0) return 5; if (name.IndexOf("Cloth", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("Weapon", StringComparison.OrdinalIgnoreCase) >= 0) return 1; return 0; }
        static bool IsLoop(string name) => name.IndexOf("loop", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0;
        static string DisplayName(string name) => name.Replace("A_actor_laevat_", "").Replace('_', ' ');
        static string Category(string name) { if (name.IndexOf("interact", StringComparison.OrdinalIgnoreCase) >= 0) return "Interaction"; if (name.IndexOf("uiteam", StringComparison.OrdinalIgnoreCase) >= 0) return "Team"; if (name.IndexOf("relax", StringComparison.OrdinalIgnoreCase) >= 0) return "Relax"; if (name.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0) return "Weapon"; if (name.IndexOf("skill", StringComparison.OrdinalIgnoreCase) >= 0) return "Skill"; if (name.IndexOf("equip", StringComparison.OrdinalIgnoreCase) >= 0) return "Equipment"; if (name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) >= 0) return "Upgrade"; if (name.IndexOf("_to_", StringComparison.OrdinalIgnoreCase) >= 0 || name.EndsWith("_start", StringComparison.Ordinal)) return "Transition"; return "Overview"; }
    }
}
