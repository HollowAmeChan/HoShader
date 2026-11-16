using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Read-only saved-asset audit plus an isolated temporary-material assignment/Undo test.
    /// Audit does not invoke GUI code outside OnGUI, import textures, save assets,
    /// or change scenes. The standalone batch Run entry opens the saved fixture.</summary>
    public static class EndfieldViewerInspectorAudit
    {
        const string ShaderName = "HoShader/Endfield/URP/Character";
        const string RegistryPath = "Packages/com.hoshader.zmd-urp/Editor/EndfieldTextureRegistry.json";
        const string MaterialRoot = "Assets/EndfieldPreview/Materials";
        const string PreviewScene = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string BaselineSourceBuild = "20261016_66da2b09";
        const string BaselineSourceRoot = "Assets/EndfieldLocal/Original";
        // Pins the original 39-object closure, not every object from its build.
        const string BaselinePayloadManifestSha256 = "6974251ca34f6e05a08d7752e5c8d8b1229e4eec1def087db7a7102359187e57";

        [Serializable] public sealed class FileIdentity
        {
            public string path, beforeSha256, afterSha256;
            public bool unchanged;
        }
        [Serializable] public sealed class TextureObservation
        {
            public string slotId, property, registryStatus, contractColorSpace, textureName, assetPath;
            public bool assigned, assetBacked, defaultTexture, appliesToFamily, sRGB, hasTextureImporter, knownSourceResource, sourceHeaderMatches;
            public string graphicsFormat, textureFormat, sourceFormat, sourceBuild, sourcePayloadSha256, sourceInventoryPath, sourceManifestSha256, inspectorImportWarning;
            public int width, height, mipCount, sourceWidth, sourceHeight, sourceMipCount;
            public bool sourceSRGB;
            public Vector2 scale, offset;
        }
        [Serializable] public sealed class MaterialObservation
        {
            public string path, name, shader, family;
            public int familyId;
            public bool mainMaterial, nativeOverlayConsumer, sourceInputCoveragePassed;
            public string[] characterIds;
            public int applicableSourceBindings, sourceAuthoredTextureSlots;
            public string sourceInputStatus = "unresolved";
            public string sourceMaterialName, sourceShader, sourceMaterialInputsPath, sourceMaterialInputsSha256, sourceResolution, sourceInputReason;
            public SourceTextureInput[] sourceTextureInputs, sourceNonemptyTextures;
            public RendererObservation[] rendererReferences;
            public List<TextureObservation> textures = new List<TextureObservation>();
        }
        [Serializable] public sealed class SourceTextureInput { public string name, textureName; public Vector2 scale, offset; }
        [Serializable] public sealed class RendererObservation
        {
            public string characterId, path, type;
            public int materialSlot;
            public bool enabled, activeInHierarchy;
        }
        [Serializable] public sealed class ActorCoverage
        {
            public string characterId, root;
            public bool rootActive, passed;
            public int characterMaterials, assignedBindings, verifiedSourceBindings, applicableSourceBindings, sourceHeaderMismatches, unknownSourceBindings;
            public int sourceTexturedMaterials, sourceNoTextureMaterials, explicitlyWithheldMaterials, unresolvedSourceMaterials;
            public string[] materialPaths, sourceBuilds;
        }
        [Serializable] public sealed class InventoryObservation
        {
            public string root, sourceBuild, payloadManifestSha256;
            public int exportedResources;
            public bool registryManifestMatched, sidecarFileHashesVerified;
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-viewer-inspector-editor-audit-v5";
            public string utc, unityVersion, projectPath, graphicsApi, registryPath, registrySha256;
            public bool passed, editorActualAssetLoad, productionRegistryReadInvoked, productionImportHintsInvoked;
            public bool textAssetMatchesPhysicalJson;
            public bool optionalSourceSlotsVerified, retiredSlotsVerified;
            public bool baselineInventoryVerified, allRegisteredActorsCovered;
            public bool shaderGuiTypeLoaded, shaderGuiInstanceCreated, onGuiExecuted, gpuOrVisualParityClaim;
            public bool allMainMaterialHashesUnchanged, allMaterialHashesUnchanged;
            public bool temporaryAssignmentChecked, matchingShaderAssigned, foreignShaderPreserved, assignmentStatePreserved, undoRestored, temporaryObjectsDestroyed;
            public string baselineSourceBuild = BaselineSourceBuild;
            public string baselineInventoryPath = BaselineSourceRoot + "/unity_texture_payloads.json", baselineInventorySha256;
            public int shaderTextureCount, registryTextureCount, sourceResourceCount, baselineSourceResourceCount, runtimeInputCount;
            public int mainMaterialCount, totalMaterialCount, assignedAssetTextureBindings, sourceHeaderComparisons, sourceHeaderMismatches;
            public string faceHighlightLabel, cmmLabel;
            public string scope = "Actual Unity Editor AssetDatabase / ShaderUtil / production registry integration, all scene-registered actors including inactive roots, and temporary unsaved-material assignment/Undo. Pinned source material/payload sidecars and saved assigned-texture headers are checked; source-no-texture requires zero authored texture inputs, and explicit-withheld is a disabled unsupported baseline VFX placeholder, not a restoration result. Raw GPU payload bytes are not rehashed here. No complete source-slot consumer, OnGUI rendering, texture import, saved-material writes, GPU execution or final visual parity claim. Static CLI checks are separate.";
            public string[] shaderTextures, registryTextures;
            public List<FileIdentity> mainMaterialHashes = new List<FileIdentity>();
            public List<FileIdentity> allMaterialHashes = new List<FileIdentity>();
            public List<MaterialObservation> materials = new List<MaterialObservation>();
            public List<ActorCoverage> actors = new List<ActorCoverage>();
            public List<InventoryObservation> inventories = new List<InventoryObservation>();
            public List<string> errors = new List<string>();
            public List<string> warnings = new List<string>();
        }

        [Serializable] sealed class SourceResource
        {
            public string sourceBuild, name, format, payloadSha256;
            public int width, height, mipCount;
            public bool sRGB;
        }
        [Serializable] sealed class RegistryEnvelope
        {
            public int schemaVersion;
            public SourceResource[] sourceResources;
            public RuntimeEntry[] runtimeInputs;
            public string[] retiredSlotIds;
            public InventoryManifest[] sourceInventoryManifests;
        }
        [Serializable] sealed class RuntimeEntry { public string id, property; }
        [Serializable] sealed class InventoryManifest { public string sourceBuild; public InventoryFile[] files; }
        [Serializable] sealed class InventoryFile { public string name, sha256; }
        [Serializable] sealed class PayloadDocument
        {
            public string schema, sourceBuild;
            public int exported, failures;
            public PayloadResource[] textures;
        }
        [Serializable] sealed class PayloadResource
        {
            public string name, status, format, sha256;
            public int width, height, mipCount;
            public bool sRGB;
        }
        [Serializable] sealed class MaterialDocument { public string schema, sourceBuild; public SourceMaterial[] materials; }
        [Serializable] sealed class SourceMaterial { public string name, shader; public SourceTextureInput[] textures; }
        sealed class LoadedInventory
        {
            public string root, sha256, materialInputsSha256;
            public PayloadDocument document;
            public MaterialDocument materialInputs;
        }

        public static void Run()
        {
            int code = 1;
            try
            {
                string output = Argument("-endfieldInspectorOutput") ?? "TestResults/ViewerInspector";
                if (Application.isBatchMode)
                {
                    if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Start the standalone Inspector audit from Edit Mode.");
                    if (!File.Exists(PreviewScene)) throw new FileNotFoundException("The one saved preview scene is absent.", PreviewScene);
                    for (int index = 0; index < UnityEngine.SceneManagement.SceneManager.sceneCount; index++)
                        if (!string.IsNullOrEmpty(UnityEngine.SceneManagement.SceneManager.GetSceneAt(index).path)
                            && UnityEngine.SceneManagement.SceneManager.GetSceneAt(index).isDirty)
                            throw new InvalidOperationException("Save scene edits before the standalone Inspector audit.");
                    UnityEditor.SceneManagement.EditorSceneManager.OpenScene(PreviewScene, UnityEditor.SceneManagement.OpenSceneMode.Single);
                }
                Report report = Audit(output);
                code = report.passed ? 0 : 1;
                Debug.Log("ZMD_VIEWER_INSPECTOR_AUDIT " + (report.passed ? "PASS" : "FAIL")
                    + " textures=" + report.shaderTextureCount + " inventory=" + report.sourceResourceCount
                    + " mainMaterials=" + report.mainMaterialCount + " sourceHeaders=" + report.sourceHeaderComparisons
                    + " errors=" + report.errors.Count);
                foreach (string error in report.errors) Debug.LogError(error);
            }
            catch (Exception error) { Debug.LogException(error); }
            EditorApplication.Exit(code);
        }

        public static Report Audit() => Audit("TestResults/ViewerInspector");

        public static Report Audit(string outputDirectory)
        {
            if (string.IsNullOrWhiteSpace(outputDirectory)) throw new ArgumentException("An audit output directory is required.");
            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("O"), unityVersion = Application.unityVersion,
                projectPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                graphicsApi = SystemInfo.graphicsDeviceType.ToString(), registryPath = RegistryPath
            };
            string[] materialPaths = Array.Empty<string>();
            try
            {
                if (!AssetDatabase.IsValidFolder(MaterialRoot)) throw new DirectoryNotFoundException(MaterialRoot);
                var paths = new HashSet<string>(AssetDatabase.FindAssets("t:Material", new[] { MaterialRoot })
                    .Select(AssetDatabase.GUIDToAssetPath), StringComparer.Ordinal);
                var rendererReferences = new Dictionary<string, List<RendererObservation>>(StringComparer.Ordinal);
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                var viewers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<EndfieldViewerController>(true)).ToArray();
                if (viewers.Length != 1 || viewers[0].characters == null || viewers[0].characters.Length == 0)
                    throw new InvalidDataException("Open the saved preview scene containing exactly one explicitly registered viewer before this read-only audit.");
                foreach (EndfieldViewerCharacter actor in viewers[0].characters)
                {
                    if (actor?.definition == null || actor.root == null || string.IsNullOrWhiteSpace(actor.definition.characterId))
                        throw new InvalidDataException("A registered actor lacks its saved identity/root.");
                    var actorPaths = new HashSet<string>(StringComparer.Ordinal);
                    // Explicit scene references include inactive actors and disabled
                    // renderers. Never discover the second actor through an active-only Find.
                    foreach (Renderer renderer in actor.root.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] rendererMaterials = renderer.sharedMaterials;
                        for (int slot = 0; slot < rendererMaterials.Length; slot++)
                        {
                            Material material = rendererMaterials[slot];
                            if (material == null || material.shader == null || material.shader.name != ShaderName) continue;
                            string path = AssetDatabase.GetAssetPath(material);
                            if (string.IsNullOrEmpty(path) || !path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) || !File.Exists(ProjectPath(path)))
                                throw new InvalidDataException("Registered Character material is not a separately saved auditable material: " + material.name);
                            actorPaths.Add(path); paths.Add(path);
                            if (!rendererReferences.TryGetValue(path, out List<RendererObservation> references))
                                rendererReferences.Add(path, references = new List<RendererObservation>());
                            references.Add(new RendererObservation { characterId = actor.definition.characterId,
                                path = AnimationUtility.CalculateTransformPath(renderer.transform, actor.root.transform), type = renderer.GetType().Name,
                                materialSlot = slot, enabled = renderer.enabled, activeInHierarchy = renderer.gameObject.activeInHierarchy });
                        }
                    }
                    report.actors.Add(new ActorCoverage { characterId = actor.definition.characterId, root = actor.root.name,
                        rootActive = actor.root.activeInHierarchy, characterMaterials = actorPaths.Count,
                        materialPaths = actorPaths.OrderBy(path => path, StringComparer.Ordinal).ToArray() });
                    Require(actorPaths.Count > 0, report, "Registered actor has no saved Character material references: " + actor.definition.characterId);
                }
                Require(report.actors.Select(actor => actor.characterId).Distinct().Count() == report.actors.Count,
                    report, "Registered actor identities are duplicated.");
                materialPaths = paths.OrderBy(path => path, StringComparer.Ordinal).ToArray();
                foreach (string path in materialPaths)
                {
                    var identity = new FileIdentity { path = path, beforeSha256 = HashFile(ProjectPath(path)) };
                    report.allMaterialHashes.Add(identity);
                    if (IsMainMaterialPath(path)) report.mainMaterialHashes.Add(identity);
                }
                report.mainMaterialCount = report.mainMaterialHashes.Count;
                Require(report.mainMaterialCount == 10, report, "Expected the ten preserved Endminf main material files.");

                var registryAsset = AssetDatabase.LoadAssetAtPath<TextAsset>(RegistryPath);
                if (registryAsset == null) throw new FileNotFoundException("Registry was not loaded as a package TextAsset.", RegistryPath);
                report.editorActualAssetLoad = true;
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(RegistryPath);
                if (package == null) throw new InvalidOperationException("The shader package is not registered with PackageManager.");
                string physicalRegistry = Path.Combine(package.resolvedPath, "Editor/EndfieldTextureRegistry.json");
                report.registrySha256 = HashFile(physicalRegistry);
                report.textAssetMatchesPhysicalJson = registryAsset.text == File.ReadAllText(physicalRegistry);
                Require(report.textAssetMatchesPhysicalJson, report, "AssetDatabase registry TextAsset differs from physical package JSON.");
                RegistryEnvelope envelope = JsonUtility.FromJson<RegistryEnvelope>(registryAsset.text);
                if (envelope == null || envelope.schemaVersion != 1) throw new InvalidDataException("Unsupported registry JSON schema.");
                report.sourceResourceCount = envelope.sourceResources?.Length ?? 0;
                report.runtimeInputCount = envelope.runtimeInputs?.Length ?? 0;
                Require(report.runtimeInputCount >= 15, report, "The existing fifteen runtime texture contracts must remain registered.");
                Require((envelope.runtimeInputs ?? Array.Empty<RuntimeEntry>()).All(entry => !string.IsNullOrWhiteSpace(entry.id) && !string.IsNullOrWhiteSpace(entry.property))
                    && (envelope.runtimeInputs ?? Array.Empty<RuntimeEntry>()).Select(entry => entry.id).Distinct().Count() == report.runtimeInputCount,
                    report, "Runtime input identities are absent or duplicated.");
                var sourceResources = (envelope.sourceResources ?? Array.Empty<SourceResource>())
                    .GroupBy(item => SourceKey(item.sourceBuild, item.name)).ToDictionary(group => group.Key, group => group.ToArray());
                Require(sourceResources.All(group => group.Value.Length == 1), report, "Registry (sourceBuild, name) texture identities are duplicated.");
                var inventories = new Dictionary<string, LoadedInventory>(StringComparer.Ordinal);
                LoadedInventory baseline = LoadInventory(BaselineSourceRoot, envelope, inventories, report);
                report.baselineInventorySha256 = baseline.sha256;
                bool baselinePinned = SameHash(baseline.sha256, BaselinePayloadManifestSha256)
                    && baseline.document.sourceBuild == BaselineSourceBuild && baseline.document.exported == 39;
                Require(baselinePinned, report, "Original 39-object baseline sidecar identity changed; a build ID is not an actor inventory.");
                foreach (PayloadResource payload in baseline.document.textures.Where(texture => texture.status == "exported"))
                    if (sourceResources.TryGetValue(SourceKey(baseline.document.sourceBuild, payload.name), out SourceResource[] found)
                        && found.Length == 1 && SameSource(found[0], payload)) report.baselineSourceResourceCount++;
                report.baselineInventoryVerified = baselinePinned && report.baselineSourceResourceCount == 39;
                Require(report.baselineInventoryVerified, report, "The 39 pinned baseline texture names, payload hashes and headers must remain in the extensible registry.");

                Type registryType = FindType("HoShader.ZMDURP.Editor.EndfieldTextureRegistry");
                MethodInfo read = registryType.GetMethod("Read", BindingFlags.NonPublic | BindingFlags.Static);
                MethodInfo inspectImport = registryType.GetMethod("InspectImport", BindingFlags.NonPublic | BindingFlags.Static);
                if (read == null || inspectImport == null) throw new MissingMethodException("Production registry entry points are absent.");
                object productionDocument = read.Invoke(null, null);
                report.productionRegistryReadInvoked = productionDocument != null;
                if (productionDocument == null) throw new InvalidDataException("Production registry Read returned null.");
                var productionSlots = ((IEnumerable)Field(productionDocument, "slots")).Cast<object>()
                    .Where(slot => TextField(slot, "shader") == ShaderName).ToArray();
                report.registryTextures = productionSlots.Select(slot => TextField(slot, "property"))
                    .OrderBy(name => name, StringComparer.Ordinal).ToArray();
                report.registryTextureCount = report.registryTextures.Length;
                Require(report.registryTextureCount == 17, report, "Expected seventeen source-backed Character slots, including optional T23/T24; Effect uses its separate shader.");
                Require(report.registryTextures.Distinct().Count() == report.registryTextures.Length, report, "Duplicate registry texture properties.");
                report.optionalSourceSlotsVerified = true;
                foreach (string[] expected in new[] { new[] { "T23", "_SilkStockingsMask" }, new[] { "T24", "_HairBrowMask" } })
                {
                    object[] matching = productionSlots.Where(slot => TextField(slot, "id") == expected[0]).ToArray();
                    bool verified = matching.Length == 1 && TextField(matching[0], "property") == expected[1]
                        && TextField(matching[0], "status") == "source-optional"
                        && TextField(matching[0], "colorSpace") == "Linear"
                        && ((string[])Field(matching[0], "originalProperties") ?? Array.Empty<string>()).Contains(expected[1])
                        && ((string[])Field(matching[0], "evidence") ?? Array.Empty<string>()).Length > 0;
                    report.optionalSourceSlotsVerified &= verified;
                    Require(verified, report, expected[0] + " must preserve its exact optional original-property identity and source evidence.");
                }
                string[] retired = Enumerable.Range(16, 7).Select(index => "T" + index).ToArray();
                report.retiredSlotsVerified = retired.All(id => (envelope.retiredSlotIds ?? Array.Empty<string>()).Contains(id))
                    && !productionSlots.Any(slot => retired.Contains(TextField(slot, "id")));
                Require(report.retiredSlotsVerified, report, "T16–T22 must remain retired and absent from production Character slots.");

                Shader shader = Shader.Find(ShaderName);
                if (shader == null) throw new InvalidOperationException("Production Character shader was not loaded.");
                var shaderTextures = new List<string>();
                for (int index = 0; index < ShaderUtil.GetPropertyCount(shader); index++)
                    if (ShaderUtil.GetPropertyType(shader, index) == ShaderUtil.ShaderPropertyType.TexEnv)
                        shaderTextures.Add(ShaderUtil.GetPropertyName(shader, index));
                report.shaderTextures = shaderTextures.OrderBy(name => name, StringComparer.Ordinal).ToArray();
                report.shaderTextureCount = report.shaderTextures.Length;
                Require(report.shaderTextures.SequenceEqual(report.registryTextures), report,
                    "ShaderUtil texture properties and production registry do not match exactly.");
                Require(shader.FindPropertyIndex("_FaceSDFGooCenter") < 0 && shader.FindPropertyIndex("_HairRSMap") < 0
                    && shader.FindPropertyIndex("_ClothBroadStrength") < 0 && shader.FindPropertyIndex("_FaceColorMask") < 0
                    && shader.FindPropertyIndex("_SkinNative") < 0 && shader.FindPropertyIndex("_HairNative") < 0,
                    report, "Historical adapter properties remain in the production shader.");

                Type guiType = FindType("HoShader.ZMDURP.Editor.EndfieldShaderGUI");
                report.shaderGuiTypeLoaded = typeof(ShaderGUI).IsAssignableFrom(guiType);
                report.shaderGuiInstanceCreated = Activator.CreateInstance(guiType) is ShaderGUI;
                Require(report.shaderGuiTypeLoaded && report.shaderGuiInstanceCreated, report, "Production ShaderGUI could not be instantiated.");
                var labels = guiType.GetField("Labels", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as IDictionary;
                if (labels?["_FaceLipMap"] is string[] highlightLabels) report.faceHighlightLabel = string.Join(" / ", highlightLabels);
                if (labels?["_SDFMask"] is string[] cmmLabels) report.cmmLabel = string.Join(" / ", cmmLabels);
                CheckTemporaryAssignment(shader, productionSlots, report);

                string[] familyNames = { "Body", "Cloth", "Face", "Hair", "Eye", "Overlay" };
                foreach (string path in materialPaths)
                {
                    Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material == null || material.shader == null || material.shader.name != ShaderName) continue;
                    int family = Mathf.RoundToInt(material.GetFloat("_MaterialType"));
                    var observation = new MaterialObservation
                    {
                        path = path, name = material.name, shader = material.shader.name, familyId = family,
                        family = family >= 0 && family < familyNames.Length ? familyNames[family] : "invalid",
                        mainMaterial = IsMainMaterialPath(path),
                        characterIds = report.actors.Where(actor => actor.materialPaths.Contains(path)).Select(actor => actor.characterId).ToArray(),
                        rendererReferences = rendererReferences.TryGetValue(path, out List<RendererObservation> references)
                            ? references.ToArray() : Array.Empty<RendererObservation>(),
                        nativeOverlayConsumer = material.HasProperty("_OverlayNative") && material.GetFloat("_OverlayNative") > .5f
                    };
                    report.materials.Add(observation);
                    Require(family >= 0 && family < familyNames.Length, report, "Invalid Character material family: " + material.name);
                    foreach (object slot in productionSlots)
                    {
                        string property = TextField(slot, "property");
                        Texture texture = material.GetTexture(property);
                        var item = new TextureObservation
                        {
                            slotId = TextField(slot, "id"), property = property,
                            registryStatus = TextField(slot, "status"), contractColorSpace = TextField(slot, "colorSpace"),
                            appliesToFamily = ((int[])Field(slot, "families")).Contains(family),
                            scale = material.GetTextureScale(property), offset = material.GetTextureOffset(property)
                        };
                        observation.textures.Add(item);
                        if (texture == null) continue;
                        item.textureName = texture.name;
                        item.assetPath = AssetDatabase.GetAssetPath(texture);
                        item.assetBacked = item.assetPath.StartsWith("Assets/", StringComparison.Ordinal)
                            || item.assetPath.StartsWith("Packages/", StringComparison.Ordinal);
                        item.assigned = item.assetBacked;
                        item.defaultTexture = !item.assetBacked;
                        item.width = texture.width; item.height = texture.height;
                        item.graphicsFormat = texture.graphicsFormat.ToString();
                        item.sRGB = GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat);
                        item.hasTextureImporter = AssetImporter.GetAtPath(item.assetPath) is TextureImporter;
                        if (texture is Texture2D texture2D) { item.mipCount = texture2D.mipmapCount; item.textureFormat = texture2D.format.ToString(); }
                        if (!item.assetBacked) continue;
                        // Built-in defaults on unrelated/disabled slots are not source
                        // assignments. Record them, but do not flag their color format
                        // as an import defect. Actual assigned assets remain inspected.
                        if (item.appliesToFamily)
                        {
                            item.inspectorImportWarning = (string)inspectImport.Invoke(null, new[] { texture, slot, (object)true });
                            report.productionImportHintsInvoked = true;
                            if (!string.IsNullOrEmpty(item.inspectorImportWarning))
                                report.warnings.Add(material.name + "/" + property + ": " + item.inspectorImportWarning);
                        }
                        report.assignedAssetTextureBindings++;
                        LoadedInventory inventory;
                        PayloadResource payload;
                        try
                        {
                            string root = FindInventoryRoot(item.assetPath);
                            inventory = LoadInventory(root, envelope, inventories, report);
                            var payloads = inventory.document.textures.Where(entry => entry.status == "exported" && entry.name == texture.name).ToArray();
                            if (payloads.Length != 1) throw new InvalidDataException("Texture name has no unique exported identity in its own asset-root sidecar.");
                            payload = payloads[0];
                        }
                        catch (Exception error)
                        {
                            report.errors.Add(material.name + "/" + property + ": source identity unresolved for " + item.assetPath + ": " + error.Message);
                            continue;
                        }
                        item.sourceInventoryPath = inventory.root + "/unity_texture_payloads.json";
                        item.sourceManifestSha256 = inventory.sha256;
                        if (!sourceResources.TryGetValue(SourceKey(inventory.document.sourceBuild, texture.name), out SourceResource[] candidates)
                            || candidates.Length != 1 || !SameSource(candidates[0], payload))
                        {
                            report.errors.Add(material.name + "/" + property + ": registry has no unambiguous (build,name)/payload/header match for " + item.assetPath);
                            continue;
                        }
                        SourceResource source = candidates[0];
                        item.knownSourceResource = true; item.sourceBuild = source.sourceBuild;
                        item.sourceFormat = source.format; item.sourceSRGB = source.sRGB;
                        item.sourceWidth = source.width; item.sourceHeight = source.height; item.sourceMipCount = source.mipCount;
                        item.sourcePayloadSha256 = source.payloadSha256;
                        item.sourceHeaderMatches = item.width == source.width && item.height == source.height
                            && item.mipCount == source.mipCount && item.textureFormat == source.format && item.sRGB == source.sRGB;
                        report.sourceHeaderComparisons++;
                        if (item.appliesToFamily) observation.applicableSourceBindings++;
                        if (!item.sourceHeaderMatches)
                        {
                            report.sourceHeaderMismatches++;
                            report.errors.Add(material.name + "/" + property + ": actual Unity texture header differs from registered original: " + item.assetPath);
                        }
                    }
                    AuditSourceMaterial(observation, envelope, inventories, report);
                }
                report.totalMaterialCount = report.materials.Count;
                Require(report.materials.Count(material => material.mainMaterial) == 10, report, "Not all ten main materials loaded with the production shader.");
                Require(report.assignedAssetTextureBindings > 0 && report.sourceHeaderComparisons > 0, report, "No assigned source textures were inspected.");
                foreach (ActorCoverage actor in report.actors)
                {
                    MaterialObservation[] observed = report.materials.Where(material => actor.materialPaths.Contains(material.path)).ToArray();
                    TextureObservation[] bindings = observed.SelectMany(material => material.textures).Where(texture => texture.assigned).ToArray();
                    actor.assignedBindings = bindings.Length;
                    actor.verifiedSourceBindings = bindings.Count(texture => texture.knownSourceResource && texture.sourceHeaderMatches);
                    actor.applicableSourceBindings = bindings.Count(texture => texture.appliesToFamily && texture.knownSourceResource && texture.sourceHeaderMatches);
                    actor.sourceHeaderMismatches = bindings.Count(texture => texture.knownSourceResource && !texture.sourceHeaderMatches);
                    actor.unknownSourceBindings = bindings.Count(texture => !texture.knownSourceResource);
                    actor.sourceTexturedMaterials = observed.Count(material => material.sourceInputStatus == "source-textures-verified");
                    actor.sourceNoTextureMaterials = observed.Count(material => material.sourceInputStatus == "source-no-texture");
                    actor.explicitlyWithheldMaterials = observed.Count(material => material.sourceInputStatus == "explicit-withheld");
                    actor.unresolvedSourceMaterials = observed.Count(material => !material.sourceInputCoveragePassed);
                    actor.sourceBuilds = bindings.Where(texture => texture.knownSourceResource).Select(texture => texture.sourceBuild).Distinct().OrderBy(build => build).ToArray();
                    actor.passed = actor.characterMaterials > 0 && observed.Length == actor.characterMaterials && actor.assignedBindings > 0
                        && actor.verifiedSourceBindings == actor.assignedBindings && actor.applicableSourceBindings > 0
                        && actor.unresolvedSourceMaterials == 0;
                    Require(actor.passed, report, "Saved actor's full Character material/header coverage failed: " + actor.characterId);
                }
                report.allRegisteredActorsCovered = report.actors.Count > 0 && report.actors.All(actor => actor.passed);
                Require(report.allRegisteredActorsCovered, report, "Every explicitly registered actor, including inactive actors, must have source-verified saved material/header coverage.");
            }
            catch (Exception error)
            {
                Exception actual = error is TargetInvocationException invocation && invocation.InnerException != null ? invocation.InnerException : error;
                report.errors.Add(actual.GetType().Name + ": " + actual.Message);
            }
            finally
            {
                foreach (FileIdentity file in report.allMaterialHashes)
                {
                    try { file.afterSha256 = HashFile(ProjectPath(file.path)); file.unchanged = file.beforeSha256 == file.afterSha256; }
                    catch (Exception error) { file.unchanged = false; report.errors.Add("Material hash read failed: " + error.Message); }
                }
                report.allMainMaterialHashesUnchanged = report.mainMaterialHashes.Count == 10 && report.mainMaterialHashes.All(file => file.unchanged);
                report.allMaterialHashesUnchanged = report.allMaterialHashes.Count > 0 && report.allMaterialHashes.All(file => file.unchanged);
                if (report.mainMaterialHashes.Count != 10)
                    report.errors.Add("Preserved main material hash collection incomplete: expected 10, collected " + report.mainMaterialHashes.Count + ".");
                bool mainChanged = report.mainMaterialHashes.Any(file => !string.IsNullOrEmpty(file.beforeSha256)
                    && !string.IsNullOrEmpty(file.afterSha256) && !SameHash(file.beforeSha256, file.afterSha256));
                bool anyChanged = report.allMaterialHashes.Any(file => !string.IsNullOrEmpty(file.beforeSha256)
                    && !string.IsNullOrEmpty(file.afterSha256) && !SameHash(file.beforeSha256, file.afterSha256));
                if (mainChanged) report.errors.Add("A preserved main material hash changed during the read-only audit.");
                else if (report.mainMaterialHashes.Count == 10 && !report.allMainMaterialHashesUnchanged)
                    report.errors.Add("Preserved main material hash verification incomplete; inspect file-read errors.");
                if (report.allMaterialHashes.Count == 0) report.errors.Add("No material hashes were collected; saved-material identity audit was not reached.");
                else if (anyChanged) report.errors.Add("A material hash changed during the read-only audit.");
                else if (!report.allMaterialHashesUnchanged) report.errors.Add("Material hash verification incomplete; inspect file-read errors.");
                report.passed = report.errors.Count == 0;
                string output = Path.GetFullPath(Path.IsPathRooted(outputDirectory) ? outputDirectory : ProjectPath(outputDirectory));
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "inspector-audit.json"), JsonUtility.ToJson(report, true));
            }
            return report;
        }

        static string SourceKey(string build, string name) => build + "\n" + name;
        static bool SameHash(string actual, string expected) => !string.IsNullOrWhiteSpace(actual)
            && string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        static bool SameSource(SourceResource registered, PayloadResource payload) => registered.name == payload.name
            && registered.format == payload.format && registered.width == payload.width && registered.height == payload.height
            && registered.mipCount == payload.mipCount && registered.sRGB == payload.sRGB && SameHash(registered.payloadSha256, payload.sha256);

        static void AuditSourceMaterial(MaterialObservation observation, RegistryEnvelope envelope,
            Dictionary<string, LoadedInventory> inventories, Report report)
        {
            try
            {
                string savedName = Path.GetFileNameWithoutExtension(observation.path);
                if (savedName != observation.name) throw new InvalidDataException("Saved material name differs from its asset filename.");
                string sourceRoot, sourceName;
                if (Path.GetDirectoryName(observation.path)?.Replace('\\', '/') == MaterialRoot)
                {
                    // EndfieldPreviewBuilder.ConvertMaterial/independent HairT use
                    // exactly originalName + "_ZMD" in this generated directory.
                    // This resolves a source record; it never exempts a name from checks.
                    if (!savedName.EndsWith("_ZMD", StringComparison.Ordinal))
                        throw new InvalidDataException("Generated baseline material lacks its exact importer suffix.");
                    sourceRoot = BaselineSourceRoot;
                    sourceName = savedName.Substring(0, savedName.Length - "_ZMD".Length);
                    observation.sourceResolution = "EndfieldPreviewBuilder exact originalName + _ZMD mapping in baseline Materials directory";
                }
                else
                {
                    sourceRoot = FindInventoryRoot(observation.path);
                    sourceName = savedName;
                    observation.sourceResolution = "Exact saved material name in its nearest verified actor source inventory";
                }
                LoadedInventory inventory = LoadInventory(sourceRoot, envelope, inventories, report);
                SourceMaterial[] sources = inventory.materialInputs.materials.Where(material => material.name == sourceName).ToArray();
                if (sources.Length != 1) throw new InvalidDataException("Material has no unique exact record in its verified source input sidecar.");
                SourceMaterial source = sources[0];
                observation.sourceMaterialName = source.name;
                observation.sourceShader = source.shader;
                observation.sourceMaterialInputsPath = inventory.root + "/unity_material_inputs.json";
                observation.sourceMaterialInputsSha256 = inventory.materialInputsSha256;
                observation.sourceTextureInputs = source.textures;
                observation.sourceNonemptyTextures = source.textures.Where(texture => !string.IsNullOrWhiteSpace(texture.textureName)).ToArray();
                observation.sourceAuthoredTextureSlots = observation.sourceNonemptyTextures.Length;
                TextureObservation[] assigned = observation.textures.Where(texture => texture.assigned).ToArray();
                if (observation.sourceAuthoredTextureSlots == 0)
                {
                    if (assigned.Length != 0 || observation.applicableSourceBindings != 0)
                        throw new InvalidDataException("Zero-authored-texture source unexpectedly has assigned external texture assets.");
                    observation.sourceInputStatus = "source-no-texture";
                    observation.sourceInputCoveragePassed = true;
                    observation.sourceInputReason = "The hash-verified original material has zero nonempty authored texture inputs. Runtime Feature/depth/identity dependencies are separate; this is not GPU or visual parity evidence.";
                }
                else if (IsExplicitlyWithheldBaselineVfx(observation, inventory))
                {
                    if (assigned.Length != 0 || observation.familyId != 5 || observation.nativeOverlayConsumer
                        || observation.rendererReferences.Length == 0 || observation.rendererReferences.Any(renderer => renderer.enabled)
                        || observation.characterIds.Length != 1 || observation.characterIds[0] != "chr_0003_endminf")
                        throw new InvalidDataException("The explicitly withheld baseline VFX must remain an untextured Overlay placeholder with native overlay off and every direct renderer reference disabled; an inactive actor root alone is insufficient.");
                    observation.sourceInputStatus = "explicit-withheld";
                    observation.sourceInputCoveragePassed = true;
                    observation.sourceInputReason = "Original HGRP/CharacterNPR_VFX toppotential has three authored inputs (_BlendTex, _MainTex, _MaskTex), retained below. Its unsupported composition is explicitly withheld by the baseline importer; all saved renderer references are individually disabled and the native overlay consumer is off. These inputs are not counted as restored or texture-verified bindings.";
                }
                else
                {
                    if (observation.applicableSourceBindings <= 0 || assigned.Length == 0
                        || assigned.Any(texture => !texture.knownSourceResource || !texture.sourceHeaderMatches))
                        throw new InvalidDataException("Textured source requires applicable assigned source bindings with verified identities and headers.");
                    observation.sourceInputStatus = "source-textures-verified";
                    observation.sourceInputCoveragePassed = true;
                    observation.sourceInputReason = "Current assigned texture resource identities and headers are verified against their source inventories. The original authored slot list is recorded separately; complete slot-consumer and visual parity are outside this audit.";
                }
            }
            catch (Exception error)
            {
                observation.sourceInputStatus = "unresolved";
                observation.sourceInputCoveragePassed = false;
                observation.sourceInputReason = error.Message;
                report.errors.Add(observation.name + ": source material input coverage unresolved: " + error.Message);
            }
        }

        static bool IsExplicitlyWithheldBaselineVfx(MaterialObservation observation, LoadedInventory inventory)
        {
            if (inventory.root != BaselineSourceRoot || !SameHash(inventory.sha256, BaselinePayloadManifestSha256)
                || observation.sourceMaterialName != "M_fx_endminf_toppotential_01"
                || observation.sourceShader != "HGRP/CharacterNPR_VFX") return false;
            string[] expected = { "_BlendTex\nT_fx_flow_101_M", "_MainTex\nT_fx_mask_309_C_M", "_MaskTex\nT_fx_endminf_cloth_01_M" };
            return observation.sourceNonemptyTextures.Select(texture => SourceKey(texture.name, texture.textureName))
                .OrderBy(key => key, StringComparer.Ordinal).SequenceEqual(expected.OrderBy(key => key, StringComparer.Ordinal));
        }

        static string FindInventoryRoot(string assetPath)
        {
            string directory = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            while (!string.IsNullOrEmpty(directory))
            {
                if (File.Exists(ProjectPath(directory + "/unity_texture_payloads.json"))) return directory;
                directory = Path.GetDirectoryName(directory)?.Replace('\\', '/');
            }
            throw new InvalidDataException("No ancestor source-payload sidecar for the actual saved texture asset.");
        }

        static LoadedInventory LoadInventory(string root, RegistryEnvelope envelope, Dictionary<string, LoadedInventory> cache, Report report)
        {
            if (cache.TryGetValue(root, out LoadedInventory previous)) return previous;
            string path = root + "/unity_texture_payloads.json";
            string hash = HashFile(ProjectPath(path));
            PayloadDocument document = JsonUtility.FromJson<PayloadDocument>(File.ReadAllText(ProjectPath(path)));
            if (document == null || document.schema != "endfield-unity-texture-payloads-v1" || document.failures != 0
                || string.IsNullOrWhiteSpace(document.sourceBuild) || document.textures == null || document.exported <= 0
                || document.textures.Count(texture => texture.status == "exported") != document.exported
                || document.textures.Where(texture => texture.status == "exported").Select(texture => texture.name).Distinct().Count() != document.exported)
                throw new InvalidDataException("Invalid or ambiguous exported payload sidecar: " + path);
            var observation = new InventoryObservation { root = root, sourceBuild = document.sourceBuild,
                payloadManifestSha256 = hash, exportedResources = document.exported };
            report.inventories.Add(observation);
            InventoryManifest[] manifests = (envelope.sourceInventoryManifests ?? Array.Empty<InventoryManifest>())
                .Where(manifest => manifest.sourceBuild == document.sourceBuild && (manifest.files ?? Array.Empty<InventoryFile>())
                    .Any(file => file.name == "unity_texture_payloads.json" && SameHash(hash, file.sha256))).ToArray();
            observation.registryManifestMatched = manifests.Length == 1;
            if (!observation.registryManifestMatched) throw new InvalidDataException("Source root has no unique registry manifest identity: " + root);
            string[] expectedFiles = { "unity_material_inputs.json", "unity_resource_settings.json", "unity_texture_payloads.json" };
            InventoryFile[] files = manifests[0].files;
            bool filesMatch = files.Length == expectedFiles.Length && files.Select(file => file.name).OrderBy(name => name, StringComparer.Ordinal)
                .SequenceEqual(expectedFiles.OrderBy(name => name, StringComparer.Ordinal));
            if (filesMatch)
                foreach (InventoryFile file in files)
                    filesMatch &= File.Exists(ProjectPath(root + "/" + file.name)) && SameHash(HashFile(ProjectPath(root + "/" + file.name)), file.sha256);
            observation.sidecarFileHashesVerified = filesMatch;
            if (!filesMatch) throw new InvalidDataException("Source inventory/material/header sidecar hashes differ from the registry: " + root);
            string materialPath = root + "/unity_material_inputs.json";
            MaterialDocument materials = JsonUtility.FromJson<MaterialDocument>(File.ReadAllText(ProjectPath(materialPath)));
            if (materials == null || materials.schema != "endfield-unity-material-inputs-v1" || materials.sourceBuild != document.sourceBuild
                || materials.materials == null || materials.materials.Length == 0
                || materials.materials.Any(material => material == null || string.IsNullOrWhiteSpace(material.name)
                    || string.IsNullOrWhiteSpace(material.shader) || material.textures == null
                    || material.textures.Any(texture => texture == null || string.IsNullOrWhiteSpace(texture.name) || texture.textureName == null)
                    || material.textures.Select(texture => texture.name).Distinct().Count() != material.textures.Length)
                || materials.materials.Select(material => material.name).Distinct().Count() != materials.materials.Length)
                throw new InvalidDataException("Invalid or ambiguous source material input sidecar: " + materialPath);
            var loaded = new LoadedInventory { root = root, sha256 = hash, document = document,
                materialInputs = materials, materialInputsSha256 = HashFile(ProjectPath(materialPath)) };
            cache.Add(root, loaded);
            return loaded;
        }

        static void CheckTemporaryAssignment(Shader shader, object[] slots, Report report)
        {
            Shader foreignShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (foreignShader == null) throw new InvalidOperationException("Load the actual URP Unlit shader for the mixed-shader assignment test.");
            object baseSlot = slots.Single(slot => TextField(slot, "property") == "_BaseMap");
            string slotId = TextField(baseSlot, "id");
            Material matching = null, foreign = null;
            Texture2D candidate = null;
            MaterialEditor materialEditor = null;
            try
            {
                matching = new Material(shader) { name = "ZMD temporary matching material", hideFlags = HideFlags.HideInHierarchy };
                foreign = new Material(foreignShader) { name = "ZMD temporary foreign material", hideFlags = HideFlags.HideInHierarchy };
                candidate = new Texture2D(2, 2) { name = "ZMD temporary slot candidate", hideFlags = HideFlags.HideAndDontSave };
                materialEditor = UnityEditor.Editor.CreateEditor(new UnityEngine.Object[] { matching, foreign }, typeof(MaterialEditor)) as MaterialEditor;
                if (materialEditor == null || materialEditor.targets.Length != 2) throw new InvalidOperationException("Could not construct the mixed-shader MaterialEditor.");

                matching.SetTexture("_BaseMap", Texture2D.grayTexture);
                matching.SetTextureScale("_BaseMap", new Vector2(1.7f, .83f));
                matching.SetTextureOffset("_BaseMap", new Vector2(.13f, .29f));
                matching.SetFloat("_UseEmotionMap", 1f);
                matching.EnableKeyword("_EMOTION_MAP");
                foreign.SetTexture("_BaseMap", Texture2D.blackTexture);
                foreign.SetTextureScale("_BaseMap", new Vector2(.71f, 1.23f));
                foreign.SetTextureOffset("_BaseMap", new Vector2(.31f, .19f));
                foreign.SetFloat("_AlphaClip", 1f);
                foreign.EnableKeyword("_ALPHATEST_ON");
                Texture matchingBefore = matching.GetTexture("_BaseMap"), foreignBefore = foreign.GetTexture("_BaseMap");
                Vector2 matchingScale = matching.GetTextureScale("_BaseMap"), matchingOffset = matching.GetTextureOffset("_BaseMap");
                Vector2 foreignScale = foreign.GetTextureScale("_BaseMap"), foreignOffset = foreign.GetTextureOffset("_BaseMap");
                string matchingKeywords = Keywords(matching), foreignKeywords = Keywords(foreign);

                Type controlType = FindType("HoShader.ZMDURP.Editor.EndfieldTextureControl");
                object control = Activator.CreateInstance(controlType, true);
                var pending = Field(control, "pending") as IDictionary;
                MethodInfo apply = controlType.GetMethod("Apply", BindingFlags.Instance | BindingFlags.NonPublic);
                if (pending == null || apply == null) throw new MissingMethodException("Production texture control pending/Apply entry points are absent.");
                pending[slotId] = candidate;
                Undo.IncrementCurrentGroup();
                int undoGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("ZMD temporary fixed-slot assignment audit");
                apply.Invoke(control, new object[] { materialEditor, slotId });
                report.temporaryAssignmentChecked = true;
                report.matchingShaderAssigned = matching.GetTexture("_BaseMap") == candidate;
                report.foreignShaderPreserved = foreign.GetTexture("_BaseMap") == foreignBefore;
                report.assignmentStatePreserved = matching.GetTextureScale("_BaseMap") == matchingScale
                    && matching.GetTextureOffset("_BaseMap") == matchingOffset
                    && foreign.GetTextureScale("_BaseMap") == foreignScale && foreign.GetTextureOffset("_BaseMap") == foreignOffset
                    && Keywords(matching) == matchingKeywords && Keywords(foreign) == foreignKeywords;
                Require(report.matchingShaderAssigned, report, "Production fixed-slot Apply did not assign its matching shader target.");
                Require(report.foreignShaderPreserved, report, "Production fixed-slot Apply wrote the same-named texture property of a different shader.");
                Require(report.assignmentStatePreserved, report, "Fixed-slot texture assignment changed ST or keywords.");

                Undo.FlushUndoRecordObjects();
                Undo.CollapseUndoOperations(undoGroup);
                Undo.PerformUndo();
                report.undoRestored = matching.GetTexture("_BaseMap") == matchingBefore && foreign.GetTexture("_BaseMap") == foreignBefore
                    && matching.GetTextureScale("_BaseMap") == matchingScale && matching.GetTextureOffset("_BaseMap") == matchingOffset
                    && foreign.GetTextureScale("_BaseMap") == foreignScale && foreign.GetTextureOffset("_BaseMap") == foreignOffset
                    && Keywords(matching) == matchingKeywords && Keywords(foreign) == foreignKeywords;
                Require(report.undoRestored, report, "Undo did not restore the temporary fixed-slot assignment and state.");
            }
            finally
            {
                // Remove only these temporary objects' undo/redo history. No saved
                // project material or existing user undo entry participates in the test.
                if (matching != null) Undo.ClearUndo(matching);
                if (foreign != null) Undo.ClearUndo(foreign);
                if (materialEditor != null) UnityEngine.Object.DestroyImmediate(materialEditor);
                if (matching != null) UnityEngine.Object.DestroyImmediate(matching);
                if (foreign != null) UnityEngine.Object.DestroyImmediate(foreign);
                if (candidate != null) UnityEngine.Object.DestroyImmediate(candidate);
                Undo.IncrementCurrentGroup();
                report.temporaryObjectsDestroyed = matching == null && foreign == null && candidate == null && materialEditor == null;
                Require(report.temporaryObjectsDestroyed, report, "Temporary material audit objects were not destroyed.");
            }
        }

        static string Keywords(Material material) => string.Join("|", material.shaderKeywords.OrderBy(keyword => keyword, StringComparer.Ordinal));

        static bool IsMainMaterialPath(string path) => path.StartsWith(MaterialRoot + "/", StringComparison.Ordinal)
            && Path.GetFileName(path).StartsWith("M_actor_endminf_", StringComparison.Ordinal)
            && path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase);
        static void Require(bool condition, Report report, string error) { if (!condition) report.errors.Add(error); }
        static Type FindType(string fullName) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType(fullName, false)).FirstOrDefault(type => type != null)
            ?? throw new TypeLoadException(fullName);
        static object Field(object instance, string field) => instance.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(instance)
            ?? throw new MissingFieldException(instance.GetType().FullName, field);
        static string TextField(object instance, string field) => Field(instance, field) as string ?? string.Empty;
        static string ProjectPath(string relativePath) => Path.Combine(Application.dataPath, "..", relativePath);
        static string HashFile(string path)
        {
            using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", string.Empty);
        }
        static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
    }
}
