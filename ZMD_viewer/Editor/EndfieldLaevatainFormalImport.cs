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
        const string RendererSlotsManifest = Root + "/renderer-material-slots.json";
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
            public bool materialMappingPassed, materialContractComplete;
            public int sourceMaterialCount, targetMaterialCount, rendererCount, slotCount;
            public int nativeStreamMeshCount, originalTextureCount;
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
            public MaterialAudit[] materialAudits = Array.Empty<MaterialAudit>();
            public string[] missingTextureFiles = Array.Empty<string>();
            public string[] unsupportedTextureSlots = Array.Empty<string>();
            public string[] unsupportedMaterialInputs = Array.Empty<string>();
            public string[] materialMappingFailures = Array.Empty<string>();
        }

        [Serializable] sealed class MaterialAudit
        {
            public string name, sourceShader;
            public int sourceTextureSlotCount;
            public string[] sourceKeywords = Array.Empty<string>();
            public string[] mappedTextureSlots = Array.Empty<string>();
            public string[] missingTextureFiles = Array.Empty<string>();
            public string[] unsupportedTextureSlots = Array.Empty<string>();
            public string[] mappedProperties = Array.Empty<string>();
            public string[] unsupportedInputs = Array.Empty<string>();
            public string[] mappingFailures = Array.Empty<string>();
        }

        [Serializable] sealed class MaterialDocument { public MaterialRecord[] materials; }
        [Serializable] sealed class RendererDocument
        {
            public string characterId, sourceBuild, rootName, rootPathId;
            public int rendererCount, slotCount;
            public RendererSlots[] renderers;
            public SourceRenderState[] materialStates;
        }
        [Serializable] sealed class SourceRenderState
        {
            public string name, renderType;
            public int queue;
            public string[] disabledPasses;
        }
        [Serializable] sealed class RendererSlots
        {
            public string name;
            public bool enabled, activeSelf;
            public string[] materials;
        }
        [Serializable] sealed class MaterialRecord
        {
            public string name, shader_name;
            public string[] valid_keywords, invalid_keywords;
            public TextureSlot[] texture_slots;
            public IntInput[] ints;
            public ScalarInput[] floats;
            public ColorInput[] colors;
        }
        [Serializable] sealed class TextureSlot
        {
            public string slot, texture_name;
            public TextureVector2 scale, offset;
            public TextureDefault default_texture;
            public ShaderProperty shader_property;
        }
        [Serializable] sealed class TextureVector2 { public float X, Y; }
        [Serializable] sealed class TextureDefault { public string name, dimension; }
        [Serializable] sealed class ShaderProperty { public TextureDefault default_texture; }
        [Serializable] sealed class IntInput { public string name; public int value; }
        [Serializable] sealed class ScalarInput { public string name; public float value; }
        [Serializable] sealed class ColorInput { public string name; public SourceColor value; }
        [Serializable] sealed class SourceColor { public float R, G, B, A; }

        sealed class SourceTexture
        {
            public string slot, textureName, guid, defaultTexture;
            public Vector2 scale = Vector2.one, offset;
        }

        sealed class SourceMaterialData
        {
            public string path, name, renderType;
            public readonly List<SourceTexture> textures = new List<SourceTexture>();
            public readonly Dictionary<string, float> floats = new Dictionary<string, float>();
            public readonly Dictionary<string, int> ints = new Dictionary<string, int>();
            public readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
            public readonly HashSet<string> keywords = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> invalidKeywords = new HashSet<string>(StringComparer.Ordinal);
        }

        [MenuItem("HoShader/Endfield Viewer/Import Laevatain formal actor candidate")]
        public static void ImportMenu() => ImportBatch();

        public static void ImportBatch() => Import(false);

        public static void ImportMaterialsBatch() => Import(true);

        static void Import(bool materialsOnly)
        {
            var report = new Report {
                utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                project = Path.GetFullPath("."),
                boundary = "Build-locked chr_0016_laevat_uimodel workspace with exact PathID, audited material JSON, exported textures and staged original motions. Camera, captured light sequence, MC1, IK/LookAt, effect timing and original pixel parity remain separate contracts."
            };
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                string buildId = EndfieldWorkspaceContract.Require(Root, "laevatain", ExactRoot, ExactPathId);
                report.workspaceContractValid = true;
                var missing = RequiredFiles(materialsOnly).Where(path => !File.Exists(path)).ToArray();
                report.missingFiles = missing;
                if (missing.Length != 0) throw new InvalidDataException("Laevatain formal source set is incomplete: " + string.Join(", ", missing));
                var shader = Shader.Find(ShaderName);
                report.shaderAvailable = shader != null;
                if (shader == null) throw new InvalidDataException("Target character shader is unavailable: " + ShaderName);
                var model = materialsOnly ? null : ImportSourceModel(report);

                var originalTextures = EndfieldCharacterTexturePayloads.Import(Root, buildId);
                report.originalTextureCount = originalTextures.Count;
                var source = ParseSourceMaterials(MaterialPropertiesPath, originalTextures).ToArray();
                var rendererDocument = ReadRendererDocument(buildId);
                var states = rendererDocument.materialStates.ToDictionary(state => state.name, StringComparer.Ordinal);
                report.sourceMaterialCount = source.Length;
                report.sourceMaterialNames = source.Select(m => m.name).ToArray();
                if (source.Length == 0) throw new InvalidDataException("Laevatain material_properties.json contains no materials.");
                Directory.CreateDirectory(TargetMaterials);
                var targetPaths = new List<string>();
                var materialAudits = new List<MaterialAudit>();
                foreach (var item in source)
                {
                    if (!states.TryGetValue(item.name, out SourceRenderState state))
                        throw new InvalidDataException("Laevatain source render state is missing for " + item.name);
                    string targetPath = TargetMaterials + "/" + item.name + ".mat";
                    var material = AssetDatabase.LoadAssetAtPath<Material>(targetPath);
                    if (material == null) { material = new Material(shader) { name = item.name }; AssetDatabase.CreateAsset(material, targetPath); }
                    else material.shader = shader;
                    materialAudits.Add(ApplyMaterial(item, material, state));
                    EditorUtility.SetDirty(material);
                    targetPaths.Add(targetPath);
                }
                AssetDatabase.SaveAssets();
                report.targetMaterialCount = targetPaths.Count;
                report.targetMaterialPaths = targetPaths.ToArray();
                report.materialsPublished = targetPaths.Count == source.Length;
                report.materialAudits = materialAudits.ToArray();
                report.missingTextureFiles = materialAudits.SelectMany(audit => audit.missingTextureFiles).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                report.unsupportedTextureSlots = materialAudits.SelectMany(audit => audit.unsupportedTextureSlots).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                report.unsupportedMaterialInputs = materialAudits.SelectMany(audit => audit.unsupportedInputs).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                var publishedMaterials = targetPaths.Select(path => AssetDatabase.LoadAssetAtPath<Material>(path))
                    .Where(material => material != null).ToDictionary(material => material.name, StringComparer.OrdinalIgnoreCase);
                report.materialMappingFailures = VerifyMaterialContracts(source, publishedMaterials, materialAudits, states);
                report.materialMappingPassed = report.missingTextureFiles.Length == 0
                    && report.materialMappingFailures.Length == 0
                    && materialAudits.All(audit => audit.mappedTextureSlots.Length + audit.missingTextureFiles.Length
                        + audit.unsupportedTextureSlots.Length >= audit.sourceTextureSlotCount);
                report.materialContractComplete = report.materialMappingPassed
                    && report.unsupportedTextureSlots.Length == 0 && report.unsupportedMaterialInputs.Length == 0;
                if (report.missingTextureFiles.Length != 0)
                    throw new InvalidDataException("Laevatain source material textures are missing: " + string.Join(", ", report.missingTextureFiles));
                if (report.materialMappingFailures.Length != 0)
                    throw new InvalidDataException("Laevatain target material contract failed: " + string.Join(", ", report.materialMappingFailures));

                if (materialsOnly)
                {
                    const string materialPrefabPath = Root + "/Laevatain.prefab";
                    GameObject existing = PrefabUtility.LoadPrefabContents(materialPrefabPath);
                    try
                    {
                        var bindings = new List<string>();
                        BindMaterials(existing, publishedMaterials, bindings, report, rendererDocument);
                        report.rendererCount = existing.GetComponentsInChildren<Renderer>(true).Length;
                        report.rendererMaterialBindings = bindings.ToArray();
                        report.prefabPublished = PrefabUtility.SaveAsPrefabAsset(existing, materialPrefabPath) != null;
                    }
                    finally { PrefabUtility.UnloadPrefabContents(existing); }
                    report.passed = report.materialsPublished && report.materialMappingPassed && report.prefabPublished;
                    return;
                }

                var actor = NormalizeImportedRoot(Object.Instantiate(model));
                actor.name = "chr_0016_laevat_formal_candidate";
                actor.hideFlags = HideFlags.None;
                var nativeStreams = EndfieldOriginalMeshStreams.Apply(actor, NativeStreamsManifest, NativeMeshes);
                report.nativeStreamMeshCount = nativeStreams.Length;
                report.nativeStreamsRestored = nativeStreams.Length == actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length
                    && nativeStreams.All(result => result.completeOrientedTopology);
                var rendererBindings = new List<string>();
                BindMaterials(actor, publishedMaterials, rendererBindings, report, rendererDocument);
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
                    && report.materialsPublished && report.materialMappingPassed
                    && report.prefabPublished && report.profilePublished && report.controllerPublished
                    && report.nativeStreamsRestored && report.nativeRestPoseApplied
                    && report.boundMotionCount >= 12;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally { WriteReport(report, materialsOnly); }
        }

        static void WriteReport(Report report, bool materialsOnly)
        {
            string path = materialsOnly ? "TestResults/LaevatainIntegration/material-import.json" : ReportPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_LAEVAT_FORMAL_IMPORT_OK" : "ZMD_LAEVAT_FORMAL_IMPORT_REJECTED")
                + " materials=" + report.targetMaterialCount + " motions=" + report.boundMotionCount + "/" + report.totalMotionCount + " report=" + path);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static string[] RequiredFiles(bool materialsOnly)
        {
            if (materialsOnly) return new[] { Root + "/Laevatain.prefab", MaterialPropertiesPath, RendererSlotsManifest };
            var files = new List<string> { SourceModel, MaterialPropertiesPath, NativeStreamsManifest,
                RendererSlotsManifest, Root + "/workspace.json", Root + "/model_contract_audit.json" };
            files.AddRange(Directory.Exists(SourceTextures) ? Directory.GetFiles(SourceTextures, "*.png") : Array.Empty<string>());
            files.AddRange(Directory.Exists(MotionRoot) ? Directory.GetFiles(MotionRoot, "*.anim") : Array.Empty<string>());
            return files.ToArray();
        }

        static GameObject ImportSourceModel(Report report)
        {
            var importer = AssetImporter.GetAtPath(SourceModel) as ModelImporter;
            if (importer == null) throw new InvalidDataException("Laevatain source FBX importer is unavailable: " + SourceModel);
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
            if (model == null) throw new InvalidDataException("Laevatain build-locked FBX did not import: " + SourceModel);
            report.sourceModelImported = true;
            return model;
        }

        static IEnumerable<SourceMaterialData> ParseSourceMaterials(string path,
            IReadOnlyDictionary<string, Texture2D> originalTextures)
        {
            var document = JsonUtility.FromJson<MaterialDocument>(File.ReadAllText(path));
            if (document == null || document.materials == null) throw new InvalidDataException("Invalid Laevatain material_properties.json: " + path);
            foreach (var item in document.materials)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.name)) continue;
                var result = new SourceMaterialData { path = path, name = item.name, renderType = item.shader_name };
                foreach (string keyword in item.valid_keywords ?? Array.Empty<string>())
                    if (!string.IsNullOrWhiteSpace(keyword)) result.keywords.Add(keyword);
                foreach (string keyword in item.invalid_keywords ?? Array.Empty<string>())
                    if (!string.IsNullOrWhiteSpace(keyword)) result.invalidKeywords.Add(keyword);
                foreach (var slot in item.texture_slots ?? Array.Empty<TextureSlot>())
                {
                    if (slot == null || string.IsNullOrWhiteSpace(slot.slot)) continue;
                    string defaultTexture = slot.default_texture?.name ?? slot.shader_property?.default_texture?.name;
                    if (string.IsNullOrWhiteSpace(slot.texture_name) && string.IsNullOrWhiteSpace(defaultTexture)) continue;
                    string texturePath = null;
                    if (!string.IsNullOrWhiteSpace(slot.texture_name))
                        texturePath = originalTextures.TryGetValue(slot.texture_name, out var originalTexture)
                            ? AssetDatabase.GetAssetPath(originalTexture)
                            : FindTexturePath(slot.texture_name);
                    result.textures.Add(new SourceTexture
                    {
                        slot = slot.slot,
                        textureName = string.IsNullOrWhiteSpace(slot.texture_name) ? null : slot.texture_name,
                        guid = texturePath == null ? null : AssetDatabase.AssetPathToGUID(texturePath),
                        defaultTexture = defaultTexture,
                        scale = slot.scale == null ? Vector2.one : new Vector2(slot.scale.X, slot.scale.Y),
                        offset = slot.offset == null ? Vector2.zero : new Vector2(slot.offset.X, slot.offset.Y)
                    });
                }
                foreach (var integer in item.ints ?? Array.Empty<IntInput>())
                    if (integer != null && !string.IsNullOrEmpty(integer.name)) result.ints[integer.name] = integer.value;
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
            string native = SourceTextures + "/" + stem + ".asset";
            if (File.Exists(native)) return native;
            string png = SourceTextures + "/" + stem + ".png";
            return File.Exists(png) ? png : null;
        }

        static MaterialAudit ApplyMaterial(SourceMaterialData source, Material target, SourceRenderState state)
        {
            var audit = new MaterialAudit { name = source.name, sourceShader = source.renderType, sourceKeywords = source.keywords.OrderBy(value => value, StringComparer.Ordinal).ToArray() };
            var mappedProperties = new List<string>();
            var unsupportedInputs = new List<string>();
            var consumedFloats = new HashSet<string>(StringComparer.Ordinal);
            var consumedColors = new HashSet<string>(StringComparer.Ordinal);
            var consumedInts = new HashSet<string>(StringComparer.Ordinal);
            var consumedKeywords = new HashSet<string>(StringComparer.Ordinal);
            bool retainNativeIllumination = target.HasProperty("_NativeIllumination") && target.GetFloat("_NativeIllumination") > .5f;
            bool retainNativeOverlay = target.HasProperty("_OverlayNative") && target.GetFloat("_OverlayNative") > .5f;
            bool retainDitheredCaster = source.name == "M_actor_laevat_cloth_03"
                && target.HasProperty("_AtlasCasterDitherAlpha") && target.GetFloat("_AtlasCasterDitherAlpha") > .5f;

            var defaults = new Material(target.shader);
            target.CopyPropertiesFromMaterial(defaults);
            Object.DestroyImmediate(defaults);
            target.shaderKeywords = Array.Empty<string>();

            int type = MaterialType(source.name, source.renderType);
            bool iris = type == 4 && source.name.IndexOf("iris", StringComparison.OrdinalIgnoreCase) >= 0;
            bool eyeMaterial = type == 4;
            bool overlay = type == 5;
            SetMaterialFloat("_MaterialType", type);
            SetMaterialFloat("_IsFace", type == 2 ? 1 : 0);
            SetMaterialFloat("_IsSkin", type == 0 || type == 2 ? 1 : 0);
            SetMaterialFloat("_NativeIllumination", retainNativeIllumination && type < 5 ? 1 : 0);
            SetMaterialFloat("_AtlasCasterDitherAlpha", retainDitheredCaster ? 1 : 0);
            SetMaterialFloat("_OverlayNative", 0);
            SetMaterialFloat("_ReceiveShadows", overlay ? 0 : 1);

            ApplyTextureInputs(source, target, type, audit, unsupportedInputs, consumedKeywords);

            float SourceFloat(string name, float fallback = 0)
                => source.floats.TryGetValue(name, out float value) ? value : fallback;
            bool HasSourceFloat(string name) => source.floats.ContainsKey(name);

            void SetMaterialFloat(string property, float value)
            {
                if (target.HasProperty(property)) target.SetFloat(property, value);
            }

            void MapFloatValue(string sourceName, string destination, float value)
            {
                if (!source.floats.ContainsKey(sourceName) || !target.HasProperty(destination)) return;
                consumedFloats.Add(sourceName);
                target.SetFloat(destination, value);
                mappedProperties.Add(source.name + ":" + sourceName + " -> " + destination + "=" + value.ToString("R", CultureInfo.InvariantCulture));
            }

            void MapFloat(string sourceName, string destination)
            {
                if (source.floats.TryGetValue(sourceName, out float value)) MapFloatValue(sourceName, destination, value);
            }

            void MapColor(string sourceName, string destination)
            {
                if (!source.colors.TryGetValue(sourceName, out Color value) || !target.HasProperty(destination)) return;
                consumedColors.Add(sourceName);
                target.SetColor(destination, SourceColorForTarget(source, sourceName, value));
                mappedProperties.Add(source.name + ":" + sourceName + " -> " + destination);
            }

            bool SourceFeature(string keyword, string floatName)
            {
                bool keywordEnabled = source.keywords.Contains(keyword);
                bool hasFloat = source.floats.TryGetValue(floatName, out float floatValue);
                bool floatEnabled = hasFloat && floatValue > .5f;
                if (keywordEnabled) consumedKeywords.Add(keyword);
                if (hasFloat) consumedFloats.Add(floatName);
                if (keywordEnabled != floatEnabled && hasFloat)
                    unsupportedInputs.Add(source.name + ": conflicting feature inputs " + keyword + " / " + floatName);
                return keywordEnabled || floatEnabled;
            }

            MapColor("_EmissionColor", "_EmissionColor");
            MapColor("_SDFRimColor", "_SDFRimColor");
            MapColor("_OutlineColor", "_OutlineColor");
            MapColor("_AnisotropyColor2", "_AnisotropyColor2");
            MapColor("_ColorAdjustmentColorBlend", "_ColorAdjustmentColorBlend");
            MapColor("_ColorAdjustmentRimColor", "_ColorAdjustmentRimColor");
            bool clothEffect = type == 1 && source.keywords.Contains("_CHARACTER_VFX_SPECIAL");
            if (clothEffect)
            {
                bool uv1 = SourceFloat("_VFXMainUVSet") == 1 && SourceFloat("_VFXBlendUVSet") == 0;
                bool staticUV = !source.colors.TryGetValue("_VFXSpecialParam", out Color scroll)
                    || ((Vector4)scroll).sqrMagnitude == 0;
                bool emissionOnly = SourceFloat("_VFXAlphaAffectTotalMat") == 0;
                if (uv1 && staticUV && emissionOnly && target.GetTexture("_VFXSpecialBlendTex") != null)
                {
                    consumedKeywords.Add("_CHARACTER_VFX_SPECIAL");
                    foreach (string name in new[] { "_VFXMainUVSet", "_VFXBlendUVSet", "_VFXAlphaAffectTotalMat" })
                        consumedFloats.Add(name);
                    consumedColors.Add("_VFXSpecialParam");
                    foreach (string name in new[] { "_VFXColor", "_VFXBlendTint", "_VFXFresnelColor" })
                        MapColor(name, name);
                    foreach (string name in new[] { "_VFXColorAlpha", "_VFXColorIntensity", "_VFXSpecialBlendTexRForDisturb",
                        "_SpecialDissolveScheduleOffset", "_UseVFXMainTexAsAlpha", "_VFXFresnelBias", "_VFXFresnelPower",
                        "_VFXFresnelFlip", "_VFXFresnelAffectOpacity", "_VFXFresnelUseNormalMap" })
                        MapFloat(name, name);
                    MapFloatValue("_EnableCharacterVFX", "_EnableCharacterVFX", 1);
                    SetKeyword(target, "_CHARACTER_VFX_SPECIAL", true);
                }
                else unsupportedInputs.Add(source.name + ": cloth effect differs from the captured static UV1 emission mode");
            }
            if (eyeMaterial)
            {
                MapColor("_MatcapColor", "_EyeMatcapColor");
                MapColor("_EyeHighLightColor", "_EyeHighlightColor");
                MapColor("_EyeScatteringColor", "_EyeScatteringColor");
            }

            bool hasBaseColor = source.colors.TryGetValue("_BaseColor", out Color baseColor);
            Color eyeTint = Color.white;
            bool hasEyeTint = eyeMaterial && source.colors.TryGetValue("_EyeTintColor", out eyeTint);
            if (hasBaseColor || hasEyeTint)
            {
                consumedColors.Add("_BaseColor");
                if (hasEyeTint) consumedColors.Add("_EyeTintColor");
                Color combined = hasBaseColor ? baseColor : Color.white;
                if (hasEyeTint) combined *= eyeTint;
                if (target.HasProperty("_BaseColor"))
                {
                    target.SetColor("_BaseColor", combined);
                    mappedProperties.Add(source.name + ":BaseColor * EyeTint -> _BaseColor");
                }
            }
            if (source.colors.TryGetValue("_HighlightMapVector", out Color highlightVector))
            {
                consumedColors.Add("_HighlightMapVector");
                if (target.HasProperty("_HighlightMapVector"))
                {
                    target.SetVector("_HighlightMapVector", new Vector4(highlightVector.r, highlightVector.g, highlightVector.b, highlightVector.a));
                    mappedProperties.Add(source.name + ":_HighlightMapVector -> _HighlightMapVector");
                }
            }

            MapFloat("_BumpScale", "_BumpScale");
            MapFloat("_ShadowColorBrightness", "_ShadowColorBrightness");
            MapFloat("_ShadowColorSaturation", "_ShadowColorSaturation");
            MapFloat("_Specular", "_Reflectivity");
            MapFloat("_Metallic", "_Metallic");
            MapFloat("_OcclusionStrength", "_OcclusionStrength");
            MapFloat("_OutlineWidth", "_OutlineWidth");
            MapFloat("_OutlineAverageNormal", "_OutlineAverageNormal");
            MapFloat("_OutlineColorBrightness", "_OutlineColorBrightness");
            MapFloat("_OutlineColorSaturation", "_OutlineColorSaturation");
            MapFloat("_OutlineOffsetZ", "_OutlineOffsetZ");
            MapFloat("_SkinRimOffScale", "_SkinRimOffScale");
            MapFloat("_FaceRimOffScale", "_FaceRimOffScale");
            MapFloat("_EmotionIndex", "_EmotionIndex");
            MapFloat("_EmotionBlend", "_EmotionBlend");
            MapFloat("_SpecBumpScale", "_SpecBumpScale");
            MapFloat("_AnisotropyDirX", "_AnisotropyDirX");
            MapFloat("_AnisotropyValue", "_AnisotropyValue");
            MapFloat("_AnisotropyValue2", "_AnisotropyValue2");
            MapFloat("_AnisotropyRange2", "_AnisotropyRange2");
            MapFloat("_AnisotropyEdgeFade", "_AnisotropyEdgeFade");
            if (type == 3)
            {
                float intensity = SourceFloat("_Anisotropy", 1) * SourceFloat("_AnisotropyIntensity", 1)
                    * SourceFloat("_AnisotropyIntensityMultiplier", 1);
                SetMaterialFloat("_AnisotropyIntensity", intensity);
                foreach (string input in new[] { "_Anisotropy", "_AnisotropyIntensity", "_AnisotropyIntensityMultiplier" })
                    if (HasSourceFloat(input)) consumedFloats.Add(input);
                mappedProperties.Add(source.name + ":anisotropy source gates -> _AnisotropyIntensity=" + intensity.ToString("R", CultureInfo.InvariantCulture));
            }
            MapFloat("_HairBrowMaskThreshold", "_HairBrowMaskThreshold");
            MapFloat("_UseLineMap", "_UseLineMap");
            MapFloat("_StrokeScale", "_StrokeScale");
            MapFloat("_LineAmount", "_LineAmount");
            MapFloat("_LineValue", "_LineValue");
            MapFloat("_LineRange", "_LineRange");
            MapFloat("_LineIntensity", "_LineIntensity");
            MapFloat("_LineSaturation", "_LineSaturation");
            if (eyeMaterial)
            {
                MapFloat("_ParallaxScale", "_EyeParallax");
                MapFloat("_MatcapNormalScale", "_EyeMatcapNormalScale");
            }
            MapFloat("_UseGrayAsAlpha", "_UseGrayAsAlpha");
            MapFloat("_EnablePreDepthPass", "_EnablePreDepthPass");
            MapFloat("_EnableSceneDepthClip", "_EnableSceneDepthClip");
            MapFloat("_SceneDepthClipThreshold", "_SceneDepthClipThreshold");
            MapFloat("_EnableVFXColorAdjustment", "_EnableVFXColorAdjustment");
            MapFloat("_ColorAdjustmentBrightness", "_ColorAdjustmentBrightness");
            MapFloat("_ColorAdjustmentSaturation", "_ColorAdjustmentSaturation");
            MapFloat("_ColorAdjustmentContrast", "_ColorAdjustmentContrast");
            MapFloat("_ColorAdjustmentRimWidth", "_ColorAdjustmentRimWidth");
            MapFloat("_ColorAdjustmentRimIntensity", "_ColorAdjustmentRimIntensity");
            MapFloat("_ShadowAngleRange", "_ShadowAngleRange");
            MapFloat("_ShadowOverIris", "_OverlayStencilRef");
            MapFloat("_Cull", "_Cull");
            MapFloat("_ZWrite", "_ZWrite");
            MapFloat("_ZTest", "_ZTest");
            MapFloat("_SrcBlend", "_SrcBlend");
            MapFloat("_DstBlend", "_DstBlend");
            MapFloat("_AlphaSrcBlend", "_AlphaSrcBlend");
            MapFloat("_AlphaDstBlend", "_AlphaDstBlend");
            MapFloat("_AlphaPremultiply", "_NativeAlphaPremultiply");

            bool normal = SourceFeature("_NORMALMAP", "_UseBumpMap") && target.GetTexture("_BumpMap") != null;
            SetMaterialFloat("_UseBumpMap", normal ? 1 : 0);
            SetMaterialFloat("_NormalEncoding", normal ? 1 : 0);
            if (!normal && (type == 0 || type == 2)) SetMaterialFloat("_BumpScale", 0);
            mappedProperties.Add(source.name + ":normal keyword -> _UseBumpMap/_NormalEncoding=" + (normal ? "1" : "0"));

            bool packed = SourceFeature("_METALLICSPECGLOSSMAP", "_UseMetallicGlossMap") && target.GetTexture("_PackedMap") != null;
            SetMaterialFloat("_UsePackedMap", packed ? 1 : 0);
            if (packed)
            {
                if (HasSourceFloat("_Smoothness")) consumedFloats.Add("_Smoothness");
                SetMaterialFloat("_Metallic", 1);
                SetMaterialFloat("_Roughness", 1);
            }
            else if (HasSourceFloat("_Smoothness")) MapFloatValue("_Smoothness", "_Roughness", 1f - SourceFloat("_Smoothness"));
            bool diffRamp = SourceFeature("_DIFF_RAMP_ON", "_UseDiffRampMap") && target.GetTexture("_DiffRampMap") != null;
            bool specRamp = SourceFeature("_SPEC_RAMP_ON", "_UseSpecRampMap") && target.GetTexture("_SpecRampMap") != null;
            SetMaterialFloat("_UseDiffRamp", diffRamp ? 1 : 0);
            SetMaterialFloat("_UseSpecRamp", specRamp ? 1 : 0);

            bool shadowLut = SourceFeature("_SHADOW_LUT_TEX", "_UseShadowLutTex") && target.GetTexture("_SkinShadowLUT") != null;
            SetMaterialFloat("_SkinLutStrength", shadowLut ? 1 : 0);
            bool emotion = SourceFeature("_EMOTION_MAP", "_UseEmotionMap") && target.GetTexture("_EmotionMap") != null;
            SetMaterialFloat("_UseEmotionMap", emotion ? 1 : 0);
            SetKeyword(target, "_EMOTION_MAP", emotion);
            bool highlight = SourceFeature("_HIGHLIGHT_MAP", "_FaceHighlightMap") && target.GetTexture("_FaceLipMap") != null;
            SetMaterialFloat("_FaceLipStrength", highlight ? 1 : 0);
            SetMaterialFloat("_UseNativeHighlight", highlight ? 1 : 0);
            SetKeyword(target, "_HIGHLIGHT_MAP", highlight);
            bool outlineMask = SourceFeature("_OUTLINE_MASK", "_EnableOutlineMask") && target.GetTexture("_OutlineMask") != null;
            SetMaterialFloat("_OutlineMaskEnable", outlineMask ? 1 : 0);
            if (source.keywords.Contains("_SDFLIGHTMAP") && HasSourceFloat("_UseSDFLightmap"))
                consumedFloats.Add("_UseSDFLightmap");
            bool drawUnderBrow = SourceFeature("_DRAW_UNDER_BROW", "_DrawUnderBrow");
            SetMaterialFloat("_HairDrawUnderBrow", drawUnderBrow ? 1 : 0);
            bool specularNormal = SourceFeature("_SPECULAR_NORMALMAP", "_UseSpecBumpMap") && target.GetTexture("_BumpMap") != null;
            SetMaterialFloat("_UseSpecBumpMap", specularNormal ? 1 : 0);
            bool stroke = SourceFeature("_STROKE_ON", "_StrokeOn") && target.GetTexture("_HairStrokeMap") != null;
            SetMaterialFloat("_StrokeOn", stroke ? 1 : 0);
            SetKeyword(target, "_STROKE_ON", stroke);
            bool line = SourceFeature("_SPECULAR_LINE", "_SpecularLine") && target.GetTexture("_HairLineMap") != null;
            SetMaterialFloat("_SpecularLine", line ? 1 : 0);
            SetKeyword(target, "_SPECULAR_LINE", line);

            if (HasSourceFloat("_EnableOutline")) MapFloat("_EnableOutline", "_OutlineStrength");
            else MapFloat("_Outline", "_OutlineStrength");

            bool emission = SourceFeature("_EMISSION", "_UseEmission") && target.GetTexture("_EmissionMap") != null;
            if (HasSourceFloat("_EmissionBrightness")) consumedFloats.Add("_EmissionBrightness");
            SetMaterialFloat("_EmissionStrength", emission ? SourceFloat("_EmissionBrightness", 1) : 0);
            mappedProperties.Add(source.name + ":_UseEmission/_EMISSION + _EmissionBrightness -> _EmissionStrength");

            if (iris)
            {
                bool matcap = SourceFeature("_MATCAP_ON", "_UseMatcap") && target.GetTexture("_EyeMatcap") != null;
                bool eyeHighlight = SourceFeature("_EYE_HIGHLIGHT", "_EyeHighLight");
                SetMaterialFloat("_EyeNative", 1);
                SetMaterialFloat("_EyeMatcapStrength", matcap ? SourceFloat("_UseMatcap", 1) : 0);
                SetMaterialFloat("_EyeHighlightStrength", eyeHighlight ? SourceFloat("_EyeHighLight", 1) : 0);
                SetMaterialFloat("_EyeScatteringStrength", source.colors.ContainsKey("_EyeScatteringColor") ? 1 : 0);
                mappedProperties.Add(source.name + ":iris material family -> native eye path");
            }

            bool transparent = overlay || SourceFeature("_ALPHABLEND_ON", "_SurfaceType");
            SetMaterialFloat("_Surface", transparent ? 1 : 0);
            SetMaterialFloat("_RenderStateMode", 1);
            SetKeyword(target, "_SURFACE_TYPE_TRANSPARENT", transparent);
            bool alphaClip = source.keywords.Contains("_ALPHATEST_ON");
            if (source.keywords.Contains("_ALPHATEST_ON")) consumedKeywords.Add("_ALPHATEST_ON");
            foreach (string gate in new[] { "_EnableAlphaTest", "_UseCutOff", "_AlphaClip" })
            {
                if (!source.floats.TryGetValue(gate, out float gateValue)) continue;
                consumedFloats.Add(gate);
                alphaClip |= gateValue > .5f;
            }
            if (source.keywords.Contains("_ALPHAPREMULTIPLY_ON"))
            {
                consumedKeywords.Add("_ALPHAPREMULTIPLY_ON");
                SetMaterialFloat("_NativeAlphaPremultiply", 1);
            }
            SetMaterialFloat("_AlphaClip", alphaClip ? 1 : 0);
            if (source.name == "M_actor_laevat_hairt_01")
                SetMaterialFloat("_LateHairOutlineNativeAlpha", SourceFloat("_SurfaceType") == 1 ? 1 : 0);
            if (HasSourceFloat("_AlphaClipThreshold")) MapFloat("_AlphaClipThreshold", "_Cutoff");
            else MapFloat("_Cutoff", "_Cutoff");
            if (HasSourceFloat("_AlphaClip")) consumedFloats.Add("_AlphaClip");
            target.renderQueue = state.queue;
            target.SetOverrideTag("RenderType", state.renderType ?? string.Empty);
            var disabledPasses = new HashSet<string>(state.disabledPasses ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            target.SetShaderPassEnabled("ForwardLit", !disabledPasses.Contains("ForwardOnly") && !overlay);
            target.SetShaderPassEnabled("DepthOnly", !disabledPasses.Contains("DepthOnly") && !overlay);
            target.SetShaderPassEnabled("DepthNormalsOnly", !disabledPasses.Contains("DepthOnly") && !overlay);
            target.SetShaderPassEnabled("ShadowCaster", !disabledPasses.Contains("ShadowCaster") && !overlay);
            target.SetShaderPassEnabled("CharacterOutline", !disabledPasses.Contains("CharacterOutline") && !overlay);
            if (EndfieldPreviewDepthState.UseForwardDepthTest(target))
                mappedProperties.Add(source.name + ":_ZTest Equal -> LEqual for the preview camera without active-depth priming");
            if (HasSourceFloat("_QueueOffset")) consumedFloats.Add("_QueueOffset");
            mappedProperties.Add(source.name + ":serialized custom render queue -> " + state.queue);

            bool disableUnderHair = SourceFeature("DISABLE_DRAW_UNDER_HAIR", "_DisableDrawUnderHair");
            SetMaterialFloat("_OverlayDisableDrawUnderHair", disableUnderHair ? 1 : 0);
            if (overlay && retainNativeOverlay)
                EndfieldYvonneSceneSetup.ConfigureNativeOverlayMaterial(target);
            if (source.keywords.Contains("_SDFLIGHTMAP") && target.GetTexture("_SDFLightmap") != null)
            {
                consumedKeywords.Add("_SDFLIGHTMAP");
                mappedProperties.Add(source.name + ":_SDFLIGHTMAP -> _SDFLightmap face consumer");
            }

            if (!string.IsNullOrWhiteSpace(source.renderType) && source.renderType.IndexOf("_VFX", StringComparison.OrdinalIgnoreCase) >= 0)
                unsupportedInputs.Add(source.name + ":source shader family " + source.renderType + " has no Character shader equivalent");

            if (source.colors.TryGetValue("_OutlineTintColor", out Color outlineTint) && SourceFloat("_OutlineTintEnable") > .5f)
            {
                consumedColors.Add("_OutlineTintColor");
                if (HasSourceFloat("_OutlineTintEnable")) consumedFloats.Add("_OutlineTintEnable");
                if (target.HasProperty("_OutlineColor")) target.SetColor("_OutlineColor", outlineTint);
                mappedProperties.Add(source.name + ":_OutlineTintColor -> _OutlineColor");
            }
            else if (HasSourceFloat("_OutlineTintEnable") && SourceFloat("_OutlineTintEnable") <= .5f)
            {
                consumedFloats.Add("_OutlineTintEnable");
                if (source.colors.ContainsKey("_OutlineTintColor")) consumedColors.Add("_OutlineTintColor");
            }

            if (source.keywords.Contains("_SDFLIGHTMAP") && !HasSourceFloat("_UseSDFLightmap"))
                mappedProperties.Add(source.name + ":_SDFLIGHTMAP -> _SDFLightmap face consumer");

            foreach (var input in source.floats.Where(input => !consumedFloats.Contains(input.Key)))
                unsupportedInputs.Add(source.name + ":float " + input.Key + "=" + input.Value.ToString("R", CultureInfo.InvariantCulture));
            foreach (var input in source.colors.Where(input => !consumedColors.Contains(input.Key)))
                unsupportedInputs.Add(source.name + ":color " + input.Key + "=" + input.Value);
            foreach (var input in source.ints.Where(input => !consumedInts.Contains(input.Key)))
                unsupportedInputs.Add(source.name + ":int " + input.Key + "=" + input.Value.ToString(CultureInfo.InvariantCulture));
            foreach (string keyword in source.keywords.Where(keyword => !consumedKeywords.Contains(keyword)))
                unsupportedInputs.Add(source.name + ":keyword " + keyword);
            foreach (string keyword in source.invalidKeywords)
                unsupportedInputs.Add(source.name + ":invalid keyword " + keyword);

            audit.mappedProperties = mappedProperties.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            audit.unsupportedInputs = unsupportedInputs.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            audit.mappedTextureSlots = audit.mappedTextureSlots.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            audit.missingTextureFiles = audit.missingTextureFiles.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            audit.unsupportedTextureSlots = audit.unsupportedTextureSlots.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            return audit;
        }

        static RendererDocument ReadRendererDocument(string buildId)
        {
            var document = JsonUtility.FromJson<RendererDocument>(File.ReadAllText(RendererSlotsManifest));
            if (document?.renderers == null || document.materialStates == null
                || document.characterId != "chr_0016_laevat" || document.sourceBuild != buildId
                || document.rootName != ExactRoot || document.rootPathId != ExactPathId.ToString(CultureInfo.InvariantCulture)
                || document.rendererCount != document.renderers.Length
                || document.slotCount != document.renderers.Sum(item => item.materials?.Length ?? 0))
                throw new InvalidDataException("Laevatain renderer material sidecar differs from the source prefab identity or counts.");
            return document;
        }

        static void BindMaterials(GameObject root, IReadOnlyDictionary<string, Material> materials,
            List<string> rendererBindings, Report report, RendererDocument document)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length != document.rendererCount)
                throw new InvalidDataException("Laevatain prefab renderer count differs from the source prefab.");
            var byName = document.renderers.ToDictionary(item => item.name, StringComparer.Ordinal);
            foreach (var renderer in renderers)
            {
                if (!byName.Remove(renderer.name, out RendererSlots source) || source.materials == null || source.materials.Length == 0)
                    throw new InvalidDataException("Laevatain source renderer slots are missing for " + renderer.name);
                var imported = renderer.sharedMaterials;
                if (imported.Length == 0 || imported.Length > source.materials.Length
                    || imported.Where((material, index) => material == null || material.name.Split('.')[0] != source.materials[index]).Any())
                    throw new InvalidDataException("Laevatain FBX material order differs from the source prefab: " + renderer.name);

                var replacement = new Material[source.materials.Length];
                for (int i = 0; i < replacement.Length; i++)
                {
                    if (!materials.TryGetValue(source.materials[i], out replacement[i]))
                        throw new InvalidDataException("Laevatain source slot material is unavailable: " + renderer.name + "[" + i + "]=" + source.materials[i]);
                    rendererBindings.Add(renderer.name + "[" + i + "]=" + source.materials[i]);
                }
                // Unity renders material slots beyond the submesh count against the last submesh.
                renderer.sharedMaterials = replacement;
                renderer.enabled = source.enabled && !source.materials.Any(name => name.StartsWith("M_fx_", StringComparison.OrdinalIgnoreCase));
                renderer.gameObject.SetActive(source.activeSelf);
                report.slotCount += replacement.Length;
            }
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

        static string[] VerifyMaterialContracts(IEnumerable<SourceMaterialData> sources,
            IReadOnlyDictionary<string, Material> targets, IEnumerable<MaterialAudit> audits,
            IReadOnlyDictionary<string, SourceRenderState> states)
        {
            var failures = new List<string>();
            var auditByName = audits.ToDictionary(audit => audit.name, StringComparer.OrdinalIgnoreCase);
            foreach (SourceMaterialData source in sources)
            {
                if (!targets.TryGetValue(source.name, out Material target))
                {
                    failures.Add(source.name + ": published Material is missing");
                    continue;
                }
                if (!auditByName.TryGetValue(source.name, out MaterialAudit audit))
                {
                    failures.Add(source.name + ": material audit record is missing");
                    continue;
                }

                var materialFailures = new List<string>();
                foreach (string mapping in audit.mappedTextureSlots)
                {
                    if (mapping.Contains("=<default ", StringComparison.Ordinal)) continue;
                    int arrow = mapping.LastIndexOf(" -> ", StringComparison.Ordinal);
                    if (arrow < 0) continue;
                    string destination = mapping.Substring(arrow + 4);
                    if (target.GetTexture(destination) == null)
                        materialFailures.Add("mapped texture slot " + destination + " is empty");
                }

                foreach (SourceTexture slot in source.textures.Where(slot => HasNonIdentityTransform(slot)
                    && SupportsTextureTransform(DestinationForSlot(slot.slot))))
                {
                    string destination = DestinationForSlot(slot.slot);
                    bool mapped = audit.mappedTextureSlots.Any(value => value.StartsWith(source.name + ":" + slot.slot + "=", StringComparison.Ordinal)
                        && value.EndsWith(" -> " + destination, StringComparison.Ordinal));
                    if (!mapped) continue;
                    if (Vector2.Distance(target.GetTextureScale(destination), slot.scale) > 0.00001f
                        || Vector2.Distance(target.GetTextureOffset(destination), slot.offset) > 0.00001f)
                        materialFailures.Add(slot.slot + " ST differs from the source material");
                }

                int type = MaterialType(source.name, source.renderType);
                bool packed = SourceFeatureEnabled(source, "_METALLICSPECGLOSSMAP", "_UseMetallicGlossMap")
                    && target.GetTexture("_PackedMap") != null;
                bool eyeMaterial = type == 4;
                bool overlay = type == 5;
                VerifyFloat(source, target, "_BumpScale", "_BumpScale", value => type != 3 && (type == 0 || type == 2)
                    && !SourceFeatureEnabled(source, "_NORMALMAP", "_UseBumpMap") ? 0 : value, materialFailures);
                VerifyFloat(source, target, "_Specular", "_Reflectivity", value => value, materialFailures);
                VerifyFloat(source, target, "_Smoothness", "_Roughness", value => packed ? 1 : 1 - value, materialFailures);
                VerifyFloat(source, target, "_Metallic", "_Metallic", value => packed ? 1 : value, materialFailures);
                VerifyGate(source, target, "_METALLICSPECGLOSSMAP", "_UseMetallicGlossMap", "_PackedMap", "_UsePackedMap", materialFailures);
                VerifyGate(source, target, "_DIFF_RAMP_ON", "_UseDiffRampMap", "_DiffRampMap", "_UseDiffRamp", materialFailures);
                VerifyGate(source, target, "_SPEC_RAMP_ON", "_UseSpecRampMap", "_SpecRampMap", "_UseSpecRamp", materialFailures);
                VerifyGate(source, target, "_SHADOW_LUT_TEX", "_UseShadowLutTex", "_SkinShadowLUT", "_SkinLutStrength", materialFailures);
                VerifyGate(source, target, "_NORMALMAP", "_UseBumpMap", "_BumpMap", "_UseBumpMap", materialFailures);
                VerifyGate(source, target, "_SPECULAR_NORMALMAP", "_UseSpecBumpMap", "_BumpMap", "_UseSpecBumpMap", materialFailures);
                VerifyGate(source, target, "_OUTLINE_MASK", "_EnableOutlineMask", "_OutlineMask", "_OutlineMaskEnable", materialFailures);
                VerifyGate(source, target, "_EMOTION_MAP", "_UseEmotionMap", "_EmotionMap", "_UseEmotionMap", materialFailures);
                VerifyGate(source, target, "_HIGHLIGHT_MAP", "_FaceHighlightMap", "_FaceLipMap", "_UseNativeHighlight", materialFailures);
                VerifyGate(source, target, "_HIGHLIGHT_MAP", "_FaceHighlightMap", "_FaceLipMap", "_FaceLipStrength", materialFailures);
                VerifyGate(source, target, "_STROKE_ON", "_StrokeOn", "_HairStrokeMap", "_StrokeOn", materialFailures);
                VerifyGate(source, target, "_SPECULAR_LINE", "_SpecularLine", "_HairLineMap", "_SpecularLine", materialFailures);
                VerifyGate(source, target, "_EMISSION", "_UseEmission", "_EmissionMap", "_EmissionStrength", materialFailures,
                    enabled => enabled ? SourceFloatValue(source, "_EmissionBrightness", 1) : 0);
                VerifyFloat(source, target, "_EnableOutline", "_OutlineStrength", value => value, materialFailures);
                VerifyFloat(source, target, "_UseLineMap", "_UseLineMap", value => value, materialFailures);
                foreach (string property in new[] { "_EnableVFXColorAdjustment", "_ColorAdjustmentBrightness",
                    "_ColorAdjustmentSaturation", "_ColorAdjustmentContrast", "_ColorAdjustmentRimWidth", "_ColorAdjustmentRimIntensity" })
                {
                    if (!source.floats.ContainsKey(property)) continue;
                    if (!target.HasProperty(property)) materialFailures.Add(property + " target property is missing");
                    if (!audit.mappedProperties.Any(value => value.StartsWith(source.name + ":" + property + " -> " + property + "=", StringComparison.Ordinal)))
                        materialFailures.Add(property + " source scalar was not consumed");
                    VerifyFloat(source, target, property, property, value => value, materialFailures);
                }
                if (source.colors.ContainsKey("_ColorAdjustmentRimColor"))
                {
                    if (!target.HasProperty("_ColorAdjustmentRimColor")) materialFailures.Add("_ColorAdjustmentRimColor target property is missing");
                    if (!audit.mappedProperties.Contains(source.name + ":_ColorAdjustmentRimColor -> _ColorAdjustmentRimColor"))
                        materialFailures.Add("_ColorAdjustmentRimColor source color was not consumed");
                    VerifyColor(source, target, "_ColorAdjustmentRimColor", "_ColorAdjustmentRimColor", materialFailures);
                }
                if (type == 3 && target.HasProperty("_AnisotropyIntensity"))
                {
                    float expectedIntensity = SourceFloatValue(source, "_Anisotropy", 1)
                        * SourceFloatValue(source, "_AnisotropyIntensity", 1)
                        * SourceFloatValue(source, "_AnisotropyIntensityMultiplier", 1);
                    if (Mathf.Abs(target.GetFloat("_AnisotropyIntensity") - expectedIntensity) > 0.00001f)
                        materialFailures.Add("hair anisotropy source gates differ from _AnisotropyIntensity");
                }
                if (eyeMaterial)
                {
                    VerifyGate(source, target, "_MATCAP_ON", "_UseMatcap", "_EyeMatcap", "_EyeMatcapStrength", materialFailures);
                    VerifyGate(source, target, "_EYE_HIGHLIGHT", "_EyeHighLight", null, "_EyeHighlightStrength", materialFailures);
                    bool iris = source.name.IndexOf("iris", StringComparison.OrdinalIgnoreCase) >= 0;
                    float scatteringStrength = iris && source.colors.ContainsKey("_EyeScatteringColor") ? 1 : 0;
                    if (Mathf.Abs(target.GetFloat("_EyeScatteringStrength") - scatteringStrength) > 0.00001f)
                        materialFailures.Add("eye scattering strength differs from authored color presence");
                    VerifyFloat(source, target, "_ParallaxScale", "_EyeParallax", value => value, materialFailures);
                    VerifyFloat(source, target, "_EyeHighLight", "_EyeHighlightStrength", value =>
                        SourceFeatureEnabled(source, "_EYE_HIGHLIGHT", "_EyeHighLight") ? value : 0, materialFailures);
                    VerifyFloat(source, target, "_MatcapNormalScale", "_EyeMatcapNormalScale", value => value, materialFailures);
                    VerifyColor(source, target, "_MatcapColor", "_EyeMatcapColor", materialFailures);
                    VerifyColor(source, target, "_EyeHighLightColor", "_EyeHighlightColor", materialFailures);
                    VerifyColor(source, target, "_EyeScatteringColor", "_EyeScatteringColor", materialFailures);
                    VerifyEyeBaseColor(source, target, materialFailures);
                }
                if (overlay)
                {
                    VerifyGate(source, target, "DISABLE_DRAW_UNDER_HAIR", "_DisableDrawUnderHair", null,
                        "_OverlayDisableDrawUnderHair", materialFailures);
                    VerifyFloat(source, target, "_ShadowOverIris", "_OverlayStencilRef", value => value, materialFailures);
                    VerifyFloat(source, target, "_UseGrayAsAlpha", "_UseGrayAsAlpha", value => value, materialFailures);
                    VerifyFloat(source, target, "_ShadowAngleRange", "_ShadowAngleRange", value => value, materialFailures);
                    VerifyColor(source, target, "_ColorAdjustmentColorBlend", "_ColorAdjustmentColorBlend", materialFailures);
                }

                if (target.rawRenderQueue != states[source.name].queue) materialFailures.Add("custom render queue differs from source");

                if (materialFailures.Count != 0)
                {
                    audit.mappingFailures = materialFailures.ToArray();
                    failures.AddRange(materialFailures.Select(message => source.name + ": " + message));
                }
            }
            return failures.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        static bool SourceFeatureEnabled(SourceMaterialData source, string keyword, string floatName)
            => source.keywords.Contains(keyword) || SourceFloatValue(source, floatName) > .5f;

        static float SourceFloatValue(SourceMaterialData source, string name, float fallback = 0)
            => source.floats.TryGetValue(name, out float value) ? value : fallback;

        static void VerifyFloat(SourceMaterialData source, Material target, string sourceName,
            string destination, Func<float, float> convert, List<string> failures)
        {
            if (!source.floats.TryGetValue(sourceName, out float sourceValue) || !target.HasProperty(destination)) return;
            float expected = convert(sourceValue);
            if (Mathf.Abs(target.GetFloat(destination) - expected) > 0.00001f)
                failures.Add(sourceName + " -> " + destination + " value differs");
        }

        static void VerifyGate(SourceMaterialData source, Material target, string keyword, string floatName,
            string textureProperty, string destination, List<string> failures, Func<bool, float> convert = null)
        {
            if (!target.HasProperty(destination)) return;
            bool enabled = SourceFeatureEnabled(source, keyword, floatName);
            if (!string.IsNullOrEmpty(textureProperty)) enabled &= target.GetTexture(textureProperty) != null;
            float expected = convert == null ? (enabled ? 1 : 0) : convert(enabled);
            if (Mathf.Abs(target.GetFloat(destination) - expected) > 0.00001f)
                failures.Add(keyword + " / " + floatName + " -> " + destination + " gate differs");
        }

        static void VerifyColor(SourceMaterialData source, Material target, string sourceName,
            string destination, List<string> failures)
        {
            if (!source.colors.TryGetValue(sourceName, out Color expected) || !target.HasProperty(destination)) return;
            expected = SourceColorForTarget(source, sourceName, expected);
            Color actual = target.GetColor(destination);
            if (Vector4.Distance(expected, actual) > 0.00001f)
                failures.Add(sourceName + " -> " + destination + " color differs");
        }

        static Color SourceColorForTarget(SourceMaterialData source, string property, Color authored)
        {
            // Cloth03's three physical CB6 windows prove ordinary source Color
            // transport. Our RimColor property is HDR, so convert immutable
            // author values once; the existing Overlay blend stays unchanged.
            if (QualitySettings.activeColorSpace == ColorSpace.Linear
                && source.name == "M_actor_laevat_cloth_03" && source.renderType == "HGRP/CharacterNPR"
                && property == "_ColorAdjustmentRimColor")
                return authored.linear;
            return authored;
        }

        static void VerifyEyeBaseColor(SourceMaterialData source, Material target, List<string> failures)
        {
            Color expected = source.colors.TryGetValue("_BaseColor", out Color baseColor) ? baseColor : Color.white;
            if (source.colors.TryGetValue("_EyeTintColor", out Color tint)) expected *= tint;
            if (!target.HasProperty("_BaseColor")) return;
            if (Vector4.Distance(expected, target.GetColor("_BaseColor")) > 0.00001f)
                failures.Add("_BaseColor * _EyeTintColor -> _BaseColor color differs");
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

        static void ApplyTextureInputs(SourceMaterialData source, Material target, int materialType,
            MaterialAudit audit, List<string> unsupportedInputs, HashSet<string> consumedKeywords)
        {
            audit.sourceTextureSlotCount = source.textures.Count;
            var mapped = new List<string>();
            var missing = new List<string>();
            var unsupported = new List<string>();
            var slotsByDestination = source.textures
                .Select(slot => new { slot, destination = DestinationForSlot(slot.slot) })
                .Where(item => item.destination != null)
                .GroupBy(item => item.destination, StringComparer.Ordinal)
                .OrderBy(group => group.Key, StringComparer.Ordinal);

            foreach (var sourceSlot in source.textures)
            {
                if (DestinationForSlot(sourceSlot.slot) == null)
                    unsupported.Add(source.name + ":" + sourceSlot.slot + "="
                        + (sourceSlot.textureName ?? "<default " + sourceSlot.defaultTexture + ">") + " has no fixed Character slot");
            }

            foreach (var group in slotsByDestination)
            {
                string destination = group.Key;
                var candidates = group.Select(item => item.slot)
                    .OrderBy(slot => TexturePriority(slot.slot, destination, materialType)).ToArray();
                var authoredCandidates = candidates.Where(slot => !string.IsNullOrWhiteSpace(slot.textureName)).ToArray();
                var selected = authoredCandidates.FirstOrDefault() ?? candidates.FirstOrDefault(slot => !string.IsNullOrWhiteSpace(slot.defaultTexture));
                if (selected == null) continue;
                if (authoredCandidates.Length > 1)
                {
                    foreach (var duplicate in authoredCandidates.Skip(1))
                        unsupported.Add(source.name + ":" + duplicate.slot + "=" + duplicate.textureName
                            + " collides with " + selected.slot + " on fixed destination " + destination);
                }
                if (!target.HasProperty(destination))
                {
                    unsupported.Add(source.name + ":" + selected.slot + " -> " + destination + " is absent from the target shader");
                    continue;
                }

                Texture texture = null;
                if (!string.IsNullOrWhiteSpace(selected.textureName))
                {
                    if (string.IsNullOrWhiteSpace(selected.guid))
                        missing.Add(source.name + ":" + selected.slot + "=" + selected.textureName);
                    else
                    {
                        string path = AssetDatabase.GUIDToAssetPath(selected.guid);
                        texture = AssetDatabase.LoadAssetAtPath<Texture>(path);
                        if (texture == null) missing.Add(source.name + ":" + selected.slot + "=" + selected.textureName);
                    }
                }
                else
                {
                    texture = BuiltinTexture(selected.defaultTexture);
                    if (texture == null)
                        unsupported.Add(source.name + ":" + selected.slot + " source default " + selected.defaultTexture + " is not expressible");
                }

                if (texture != null)
                {
                    target.SetTexture(destination, texture);
                    Vector2 appliedScale = SupportsTextureTransform(destination) ? selected.scale : Vector2.one;
                    Vector2 appliedOffset = SupportsTextureTransform(destination) ? selected.offset : Vector2.zero;
                    target.SetTextureScale(destination, appliedScale);
                    target.SetTextureOffset(destination, appliedOffset);
                    mapped.Add(source.name + ":" + selected.slot + "="
                        + (selected.textureName ?? "<default " + selected.defaultTexture + ">") + " -> " + destination);
                    if (HasNonIdentityTransform(selected) && !SupportsTextureTransform(destination))
                        unsupported.Add(source.name + ":" + selected.slot + " has non-identity ST but " + destination + " has no shader ST consumer");
                }

                foreach (var other in candidates.Where(slot => !ReferenceEquals(slot, selected) && !authoredCandidates.Contains(slot)))
                {
                    if (!string.IsNullOrWhiteSpace(other.defaultTexture))
                        mapped.Add(source.name + ":" + other.slot + "=<default " + other.defaultTexture + "> shadowed by " + selected.slot + " -> " + destination);
                }
            }

            if (source.keywords.Contains("_SDFLIGHTMAP") && target.GetTexture("_SDFLightmap") != null)
                consumedKeywords.Add("_SDFLIGHTMAP");
            audit.mappedTextureSlots = mapped.ToArray();
            audit.missingTextureFiles = missing.ToArray();
            audit.unsupportedTextureSlots = unsupported.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        static string DestinationForSlot(string sourceSlot)
        {
            switch (sourceSlot)
            {
                case "_BaseMap": case "_MainTex": return "_BaseMap";
                case "_BumpMap": case "_NormalMap": case "_MixedNormalMap": case "_MixedNormal": case "_SplitNormalMap": return "_BumpMap";
                case "_MetallicGlossMap": case "_PBRMaskMap": case "_PMaskMap": case "_MaskMap": return "_PackedMap";
                case "_DiffRampMap": case "_DiffuseRampMap": case "_RampMap": return "_DiffRampMap";
                case "_SpecRampMap": case "_SpecularRampMap": return "_SpecRampMap";
                case "_EmissionMap": return "_EmissionMap";
                case "_VFXSpecialMainTex": case "_VFXSpecialBlendTex": return sourceSlot;
                case "_SDFLightmap": case "_SDFMap": return "_SDFLightmap";
                case "_SDFMask": case "_CustomMask": case "_EyeShadowMask": return "_SDFMask";
                case "_EmotionMap": return "_EmotionMap";
                case "_HighlightMap": case "_LipHighlightMask": return "_FaceLipMap";
                case "_OutlineMask": return "_OutlineMask";
                case "_ShadowLutTex": return "_SkinShadowLUT";
                case "_HairBrowMask": return "_HairBrowMask";
                case "_LineMap": return "_HairLineMap";
                case "_StrokeMap": return "_HairStrokeMap";
                case "_MatcapTex": case "_MatcapMap": case "_MatCap": case "_EyeMatcap": return "_EyeMatcap";
                default: return null;
            }
        }

        static int TexturePriority(string slot, string destination, int materialType)
        {
            if (destination == "_BumpMap" && materialType == 3)
            {
                if (slot == "_SplitNormalMap") return 0;
                if (slot == "_BumpMap") return 1;
            }
            if (destination == "_EyeMatcap")
            {
                if (slot == "_MatcapTex") return 0;
                if (slot == "_MatcapMap") return 1;
                if (slot == "_MatCap") return 2;
            }
            return 10;
        }

        static bool SupportsTextureTransform(string destination)
            => destination == "_BaseMap" || destination == "_HairLineMap" || destination == "_HairStrokeMap"
                || destination == "_VFXSpecialMainTex" || destination == "_VFXSpecialBlendTex";

        static bool HasNonIdentityTransform(SourceTexture texture)
            => texture.scale != Vector2.one || texture.offset != Vector2.zero;

        static Texture BuiltinTexture(string name)
        {
            switch ((name ?? string.Empty).ToLowerInvariant())
            {
                case "black": return Texture2D.blackTexture;
                case "white": return Texture2D.whiteTexture;
                case "gray": case "grey": return Texture2D.grayTexture;
                case "bump": case "normal": return Texture2D.normalTexture;
                default: return null;
            }
        }

        static void SetKeyword(Material material, string keyword, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(keyword)) return;
            if (enabled) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }
        static int MaterialType(string name, string sourceShader)
        {
            switch (sourceShader)
            {
                case "HGRP/CharacterNPR_OverlayShadow": return 5;
                case "HGRP/CharacterNPR_Eye": return 4;
                case "HGRP/CharacterNPR_Hair": return 3;
                case "HGRP/CharacterNPR_Skin":
                    return name.IndexOf("_face_", StringComparison.OrdinalIgnoreCase) >= 0 ? 2 : 0;
                default: return 1;
            }
        }
        static bool IsLoop(string name) => name.IndexOf("loop", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0;
        static string DisplayName(string name) => name.Replace("A_actor_laevat_", "").Replace('_', ' ');
        static string Category(string name) { if (name.IndexOf("interact", StringComparison.OrdinalIgnoreCase) >= 0) return "Interaction"; if (name.IndexOf("uiteam", StringComparison.OrdinalIgnoreCase) >= 0) return "Team"; if (name.IndexOf("relax", StringComparison.OrdinalIgnoreCase) >= 0) return "Relax"; if (name.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) >= 0) return "Weapon"; if (name.IndexOf("skill", StringComparison.OrdinalIgnoreCase) >= 0) return "Skill"; if (name.IndexOf("equip", StringComparison.OrdinalIgnoreCase) >= 0) return "Equipment"; if (name.IndexOf("upgrade", StringComparison.OrdinalIgnoreCase) >= 0) return "Upgrade"; if (name.IndexOf("_to_", StringComparison.OrdinalIgnoreCase) >= 0 || name.EndsWith("_start", StringComparison.Ordinal)) return "Transition"; return "Overview"; }
    }
}
