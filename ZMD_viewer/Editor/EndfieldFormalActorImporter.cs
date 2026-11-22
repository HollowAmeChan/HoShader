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
            public TextureDefault default_texture;
            public ShaderProperty shader_property;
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
            public string[] unsupportedTextureSlots = Array.Empty<string>();
            public string[] missingTextureFiles = Array.Empty<string>();
            public string[] mappedMaterialProperties = Array.Empty<string>();
        }

        internal void ImportBatch()
        {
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
                string[] required = { ModelPath, MaterialPath, MotionManifestPath, NativeStreamsManifest };
                if (!useYvonneAliases) required = required.Append(RendererSlotsManifest).ToArray();
                report.missingFiles = required.Where(path => !File.Exists(path)).ToArray();
                if (report.missingFiles.Length != 0)
                    throw new InvalidDataException("Formal source set is incomplete: " + string.Join(", ", report.missingFiles));

                var shader = Shader.Find(ShaderName);
                report.shaderAvailable = shader != null;
                if (shader == null) throw new InvalidDataException("Target character shader is unavailable: " + ShaderName);

                var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
                if (importer == null) throw new InvalidDataException("Source FBX importer is unavailable: " + ModelPath);
                // Match the validated Seraph source import exactly. The axis,
                // hierarchy and optimization settings affect both bindposes and
                // the authored hair/face vertex streams.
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
                report.modelImported = model != null;
                if (model == null) throw new InvalidDataException("Source FBX did not import: " + ModelPath);

                var document = JsonUtility.FromJson<MaterialDocument>(File.ReadAllText(MaterialPath));
                if (document == null || document.materials == null || document.materials.Length != expectedMaterialCount)
                    throw new InvalidDataException("Expected " + expectedMaterialCount + " audited material records.");
                report.sourceMaterialCount = document.materials.Length;

                var originalTextures = useYvonneAliases ? null : EndfieldCharacterTexturePayloads.Import(Root, buildId);
                report.originalTextureCount = originalTextures?.Count ?? 0;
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
                    ApplyMaterial(source, target, report, originalTextures);
                    EditorUtility.SetDirty(target);
                    materialMap[source.name] = target;
                }
                AssetDatabase.SaveAssets();
                report.targetMaterialCount = materialMap.Count;
                report.materialsPublished = report.targetMaterialCount == report.sourceMaterialCount;
                if (!useYvonneAliases && report.missingTextureFiles.Length != 0)
                    throw new InvalidDataException("Source material textures are missing: " + string.Join(", ", report.missingTextureFiles));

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
                BindMaterials(actor, materialMap, bindingLog, report);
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
                if (actor != null) Object.DestroyImmediate(actor);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log(characterId + " formal import " + (report.passed ? "passed" : "failed") + " | " + ReportPath);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        void ApplyMaterial(MaterialRecord source, Material target, Report report, IReadOnlyDictionary<string, Texture2D> originalTextures)
        {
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
            SetFloat(target, "_NativeIllumination", 0);
            SetFloat(target, "_OverlayNative", 0);
            SetFloat(target, "_ReceiveShadows", type == 5 ? 0 : 1);

            var mapped = new List<string>(report.mappedTextureSlots ?? Array.Empty<string>());
            var unsupported = new List<string>(report.unsupportedTextureSlots ?? Array.Empty<string>());
            var missing = new List<string>(report.missingTextureFiles ?? Array.Empty<string>());
            // A material can carry both a real source slot and an empty alias
            // with a built-in default (for example _BaseMap plus _MainTex).
            // Resolve explicit source assets first so defaults never overwrite
            // an authored texture later in the JSON list.
            var explicitDestinations = new HashSet<string>(StringComparer.Ordinal);
            foreach (var candidate in source.texture_slots ?? Array.Empty<TextureSlot>())
            {
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.texture_name)) continue;
                string candidateDestination = DestinationForSlot(candidate.slot);
                if (candidateDestination != null) explicitDestinations.Add(candidateDestination);
            }
            foreach (var slot in source.texture_slots ?? Array.Empty<TextureSlot>())
            {
                if (slot == null) continue;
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
                    continue;
                }
                Texture texture;
                if (originalTextures == null)
                {
                    string path = FindTexture(slot.texture_name);
                    texture = path == null ? null : AssetDatabase.LoadAssetAtPath<Texture>(path);
                }
                else
                {
                    originalTextures.TryGetValue(slot.texture_name, out Texture2D originalTexture);
                    texture = originalTexture;
                }
                string entry = source.name + ":" + slot.slot + "=" + slot.texture_name;
                if (texture == null) { missing.Add(entry); continue; }
                if (destination != null && target.HasProperty(destination))
                {
                    target.SetTexture(destination, texture);
                    mapped.Add(entry + " -> " + destination);
                }
                else unsupported.Add(entry);
            }
            report.mappedTextureSlots = mapped.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.unsupportedTextureSlots = unsupported.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            report.missingTextureFiles = missing.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

            var mappedProperties = new List<string>(report.mappedMaterialProperties ?? Array.Empty<string>());
            float SourceFloat(string name, float fallback = 0)
            {
                var value = (source.floats ?? Array.Empty<ScalarInput>()).FirstOrDefault(x => x != null && x.name == name);
                return value == null ? fallback : value.value;
            }
            bool HasSourceFloat(string name) => (source.floats ?? Array.Empty<ScalarInput>()).Any(x => x != null && x.name == name);
            void MapFloat(string sourceName, string destination, float value)
            {
                if (!target.HasProperty(destination)) return;
                SetFloat(target, destination, value);
                mappedProperties.Add(source.name + ":" + sourceName + " -> " + destination + "=" + value.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            }
            void MapColor(string sourceName, string destination)
            {
                var input = (source.colors ?? Array.Empty<ColorInput>()).FirstOrDefault(x => x != null && x.name == sourceName && x.value != null);
                if (input == null || !target.HasProperty(destination)) return;
                var c = input.value;
                target.SetColor(destination, new Color(c.R, c.G, c.B, c.A));
                mappedProperties.Add(source.name + ":" + sourceName + " -> " + destination);
            }

            MapColor("_BaseColor", "_BaseColor");
            MapColor("_EmissionColor", "_EmissionColor");
            MapColor("_SDFRimColor", "_SDFRimColor");
            MapColor("_OutlineColor", "_OutlineColor");
            MapColor("_OutlineTintColor", "_OutlineColor");
            MapColor("_AnisotropyColor2", "_AnisotropyColor2");
            MapColor("_MatcapColor", "_EyeMatcapColor");
            MapColor("_EyeHighLightColor", "_EyeHighlightColor");
            MapColor("_EyeScatteringColor", "_EyeScatteringColor");
            MapColor("_HighlightMapVector", "_HighlightMapVector");

            MapFloat("_BumpScale", "_BumpScale", SourceFloat("_BumpScale", target.GetTexture("_BumpMap") != null ? 1 : 0));
            if (type != 3)
            {
                // Skin/cloth source variants use the normal keyword as the
                // authoritative gate. In particular, Yvonne's face stores a
                // nonzero BumpScale while _UseBumpMap is explicitly zero.
                MapFloat("_UseBumpMap", "_BumpScale",
                    SourceFloat("_UseBumpMap", target.GetTexture("_BumpMap") != null ? 1 : 0) > .5f
                        ? SourceFloat("_BumpScale", 1) : 0);
            }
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
            MapFloat("_EnableOutlineMask", "_OutlineMaskEnable", SourceFloat("_EnableOutlineMask"));

            bool transparentSurface = SourceFloat("_SurfaceType") > .5f;
            MapFloat("_SurfaceType", "_Surface", transparentSurface ? 1 : 0);
            MapFloat("_Cull", "_Cull", SourceFloat("_Cull", 2));
            MapFloat("_AlphaClip", "_AlphaClip", SourceFloat("_AlphaClip", SourceFloat("_EnableAlphaTest")));
            MapFloat("_AlphaPremultiply", "_NativeAlphaPremultiply", SourceFloat("_AlphaPremultiply"));
            MapFloat("_SrcBlend", "_SrcBlend", SourceFloat("_SrcBlend", 1));
            MapFloat("_DstBlend", "_DstBlend", SourceFloat("_DstBlend", 0));
            MapFloat("_AlphaSrcBlend", "_AlphaSrcBlend", SourceFloat("_AlphaSrcBlend", 1));
            MapFloat("_AlphaDstBlend", "_AlphaDstBlend", SourceFloat("_AlphaDstBlend", 0));
            MapFloat("_ZWrite", "_ZWrite", SourceFloat("_ZWrite", 1));
            MapFloat("_ZTest", "_ZTest", SourceFloat("_ZTest", 4));
            MapFloat("_UseGrayAsAlpha", "_UseGrayAsAlpha", SourceFloat("_UseGrayAsAlpha"));
            MapFloat("_OverlayDisableDrawUnderHair", "_OverlayDisableDrawUnderHair", SourceFloat("_OverlayDisableDrawUnderHair"));
            MapFloat("_EnablePreDepthPass", "_EnablePreDepthPass", SourceFloat("_EnablePreDepthPass"));
            SetKeyword(target, "_SURFACE_TYPE_TRANSPARENT", transparentSurface);
            if (transparentSurface)
            {
                SetFloat(target, "_RenderStateMode", 1);
                target.renderQueue = Mathf.Clamp(3000 + Mathf.RoundToInt(SourceFloat("_QueueOffset")), 2501, 3999);
                mappedProperties.Add(source.name + ":transparent render queue -> " + target.renderQueue);
            }

            bool packed = SourceFloat("_UseMetallicGlossMap") > .5f && target.GetTexture("_PackedMap") != null;
            MapFloat("_UseMetallicGlossMap", "_UsePackedMap", packed ? 1 : 0);
            if (packed)
            {
                SetFloat(target, "_Metallic", 1);
                SetFloat(target, "_Roughness", 1);
            }
            bool diffRamp = SourceFloat("_UseDiffRampMap") > .5f && target.GetTexture("_DiffRampMap") != null;
            bool specRamp = SourceFloat("_UseSpecRampMap") > .5f && target.GetTexture("_SpecRampMap") != null;
            MapFloat("_UseDiffRampMap", "_UseDiffRamp", diffRamp ? 1 : 0);
            MapFloat("_UseSpecRampMap", "_UseSpecRamp", specRamp ? 1 : 0);
            MapFloat("_UseBumpMap", "_UseBumpMap", SourceFloat("_UseBumpMap", target.GetTexture("_BumpMap") != null ? 1 : 0));
            if (type != 3) SetFloat(target, "_UseSpecBumpMap", 0);

            // The source uses ShadowLutTex on body, cloth, hair and brow
            // variants. The reconstructed shader exposes one fixed LUT slot
            // and consumes it for every material family, so preserve the
            // source gate whenever the texture is available.
            if (target.GetTexture("_SkinShadowLUT") != null)
            {
                bool skinLut = SourceFloat("_UseShadowLutTex") > .5f && target.GetTexture("_SkinShadowLUT") != null;
                MapFloat("_UseShadowLutTex", "_SkinLutStrength", skinLut ? 1 : 0);
            }
            if (type == 0 || type == 2)
            {
                bool emotion = SourceFloat("_UseEmotionMap") > .5f && target.GetTexture("_EmotionMap") != null;
                bool highlight = SourceFloat("_FaceHighlightMap") > .5f && target.GetTexture("_FaceLipMap") != null;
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
                MapFloat("_UseBumpMap", "_UseBumpMap", SourceFloat("_UseBumpMap", target.GetTexture("_BumpMap") != null ? 1 : 0));
                MapFloat("_UseSpecBumpMap", "_UseSpecBumpMap", SourceFloat("_UseSpecBumpMap", target.GetTexture("_BumpMap") != null ? 1 : 0));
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
                MapFloat("_DrawUnderBrow", "_HairDrawUnderBrow", SourceFloat("_DrawUnderBrow"));
                MapFloat("_StrokeOn", "_StrokeOn", SourceFloat("_StrokeOn"));
                MapFloat("_SpecularLine", "_SpecularLine", SourceFloat("_SpecularLine"));
                MapFloat("_UseLineMap", "_UseLineMap", SourceFloat("_UseLineMap", target.GetTexture("_HairLineMap") != null ? 1 : 0));
                SetKeyword(target, "_STROKE_ON", SourceFloat("_StrokeOn") > .5f && target.GetTexture("_HairStrokeMap") != null);
                SetKeyword(target, "_SPECULAR_LINE", SourceFloat("_SpecularLine") > .5f && target.GetTexture("_HairLineMap") != null);
            }
            if (type == 4)
            {
                bool iris = source.name.IndexOf("iris", StringComparison.OrdinalIgnoreCase) >= 0;
                bool native = iris && (SourceFloat("_UseMatcap") > .5f || SourceFloat("_EyeHighLight") > .5f);
                MapFloat("_EyeNative", "_EyeNative", native ? 1 : 0);
                MapFloat("_UseMatcap", "_EyeMatcapStrength", native && target.GetTexture("_EyeMatcap") != null ? SourceFloat("_UseMatcap", 1) : 0);
                MapFloat("_MatcapNormalScale", "_EyeMatcapNormalScale", SourceFloat("_MatcapNormalScale", 1));
                MapFloat("_EyeHighLight", "_EyeHighlightStrength", native ? SourceFloat("_EyeHighLight") : 0);
                SetFloat(target, "_EyeScatteringStrength", native ? 1 : 0);
            }
            if (HasSourceFloat("_UseEmission"))
                MapFloat("_UseEmission", "_EmissionStrength", SourceFloat("_UseEmission") > .5f ? SourceFloat("_EmissionBrightness", 1) : 0);
            report.mappedMaterialProperties = mappedProperties.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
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
                case "_MatcapTex": case "_MatCap": case "_EyeMatcap": return "_EyeMatcap";
                case "_LineMap": return "_HairLineMap";
                case "_StrokeMap": return "_HairStrokeMap";
                case "_MetallicGlossMap": return "_PackedMap";
                case "_OutlineMask": return "_OutlineMask";
                case "_EmissionMap": return "_EmissionMap";
                default: return null;
            }
        }

        void BindMaterials(GameObject root, Dictionary<string, Material> materials, List<string> log, Report report)
        {
            if (!useYvonneAliases)
            {
                BindSourceSlots(root, materials, log, report);
                return;
            }
            var unmatched = new List<string>();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials ?? Array.Empty<Material>();
                var replacement = new Material[slots.Length];
                for (int i = 0; i < slots.Length; i++)
                {
                    string source = slots[i] == null ? "" : slots[i].name;
                    string key = ResolveAlias(source, materials);
                    if (key == null) unmatched.Add(renderer.name + "[" + i + "]=" + source);
                    replacement[i] = key == null ? slots[i] : materials[key];
                    log.Add(renderer.name + "[" + i + "]=" + (replacement[i] == null ? "<null>" : replacement[i].name));
                }
                renderer.sharedMaterials = replacement;
                report.slotCount += replacement.Length;
                if (sourceIsVfx(slots)) renderer.enabled = false;
            }
            report.unmatchedMaterialSlots = unmatched.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        void BindSourceSlots(GameObject root, Dictionary<string, Material> materials, List<string> log, Report report)
        {
            var document = JsonUtility.FromJson<RendererDocument>(File.ReadAllText(RendererSlotsManifest));
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (document?.renderers == null || document.renderers.Length != renderers.Length)
                throw new InvalidDataException("Original and imported renderer counts differ.");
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
        }

        static bool sourceIsVfx(Material[] slots) => slots.Any(m => m != null && m.name.IndexOf("_fx_", StringComparison.OrdinalIgnoreCase) >= 0);

        string ResolveAlias(string source, Dictionary<string, Material> materials)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;
            string normalized = source.Split('.')[0];
            if (!useYvonneAliases) return Find(materials, normalized);
            if (normalized.StartsWith("M_eyewhiteshadow_common_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_eyewhiteshadow_common_01");
            if (normalized.StartsWith("M_eyeshadow_common_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_eyeshadow_common_02");
            if (normalized.StartsWith("M_hairshadow_common_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_hairshadow_common_03");
            if (normalized.StartsWith("M_fx_yvonne_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_fx_yvonne_toppotential_01");
            if (!normalized.StartsWith("M_actor_yvonne_", StringComparison.OrdinalIgnoreCase)) return null;
            string semantic = normalized.Substring("M_actor_yvonne_".Length);
            if (semantic.StartsWith("body_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_actor_yvonne_body_01");
            if (semantic.StartsWith("brow_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_actor_yvonne_brow_01");
            if (semantic.StartsWith("face_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_actor_yvonne_face_01");
            if (semantic.StartsWith("hairt_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_actor_yvonne_hairt_01");
            if (semantic.StartsWith("hair_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_actor_yvonne_hair_01");
            if (semantic.StartsWith("iris_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_actor_yvonne_iris_01");
            if (semantic.StartsWith("cloth_", StringComparison.OrdinalIgnoreCase)) return Find(materials, "M_actor_yvonne_" + semantic);
            return null;
        }

        static string Find(Dictionary<string, Material> materials, string name) => materials.ContainsKey(name) ? name : null;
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
