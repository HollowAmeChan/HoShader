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
    /// Does not invoke GUI code outside OnGUI, import textures, save assets, or change scenes.</summary>
    public static class EndfieldViewerInspectorAudit
    {
        const string ShaderName = "HoShader/Endfield/URP/Character";
        const string RegistryPath = "Packages/com.hoshader.zmd-urp/Editor/EndfieldTextureRegistry.json";
        const string MaterialRoot = "Assets/EndfieldPreview/Materials";
        const string BaselineSourceBuild = "20261016_66da2b09";

        [Serializable] public sealed class FileIdentity
        {
            public string path, beforeSha256, afterSha256;
            public bool unchanged;
        }
        [Serializable] public sealed class TextureObservation
        {
            public string slotId, property, registryStatus, contractColorSpace, textureName, assetPath;
            public bool assigned, assetBacked, defaultTexture, appliesToFamily, sRGB, hasTextureImporter, knownSourceResource, sourceHeaderMatches;
            public string graphicsFormat, textureFormat, sourceFormat, sourceBuild, sourcePayloadSha256, inspectorImportWarning;
            public int width, height, mipCount, sourceWidth, sourceHeight, sourceMipCount;
            public bool sourceSRGB;
            public Vector2 scale, offset;
        }
        [Serializable] public sealed class MaterialObservation
        {
            public string path, name, shader, family;
            public int familyId;
            public bool mainMaterial;
            public int applicableSourceBindings;
            public List<TextureObservation> textures = new List<TextureObservation>();
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-viewer-inspector-editor-audit-v2";
            public string utc, unityVersion, projectPath, graphicsApi, registryPath, registrySha256;
            public bool passed, editorActualAssetLoad, productionRegistryReadInvoked, productionImportHintsInvoked;
            public bool textAssetMatchesPhysicalJson;
            public bool shaderGuiTypeLoaded, shaderGuiInstanceCreated, onGuiExecuted, gpuOrVisualParityClaim;
            public bool allMainMaterialHashesUnchanged, allMaterialHashesUnchanged;
            public bool temporaryAssignmentChecked, matchingShaderAssigned, foreignShaderPreserved, assignmentStatePreserved, undoRestored, temporaryObjectsDestroyed;
            public string baselineSourceBuild = BaselineSourceBuild;
            public int shaderTextureCount, registryTextureCount, sourceResourceCount, baselineSourceResourceCount, runtimeInputCount;
            public int mainMaterialCount, totalMaterialCount, assignedAssetTextureBindings, sourceHeaderComparisons, sourceHeaderMismatches;
            public string faceHighlightLabel, cmmLabel;
            public string scope = "Actual Unity Editor AssetDatabase / ShaderUtil / production registry integration and temporary unsaved-material assignment/Undo. No OnGUI rendering, texture import, saved-material writes, GPU shader execution or final visual parity claim. Static CLI checks are separate.";
            public string[] shaderTextures, registryTextures;
            public List<FileIdentity> mainMaterialHashes = new List<FileIdentity>();
            public List<FileIdentity> allMaterialHashes = new List<FileIdentity>();
            public List<MaterialObservation> materials = new List<MaterialObservation>();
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
        }
        [Serializable] sealed class RuntimeEntry { public string id, property; }

        public static void Run()
        {
            int code = 1;
            try
            {
                string output = Argument("-endfieldInspectorOutput") ?? "TestResults/ViewerInspector";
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
                materialPaths = AssetDatabase.FindAssets("t:Material", new[] { MaterialRoot })
                    .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path, StringComparer.Ordinal).ToArray();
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
                report.baselineSourceResourceCount = envelope.sourceResources?.Count(resource => resource.sourceBuild == BaselineSourceBuild) ?? 0;
                report.runtimeInputCount = envelope.runtimeInputs?.Length ?? 0;
                Require(report.baselineSourceResourceCount == 39, report, "Expected the 39-object baseline-build source texture inventory; additional builds are permitted.");
                Require(report.runtimeInputCount >= 15, report, "The existing fifteen runtime texture contracts must remain registered.");
                Require((envelope.runtimeInputs ?? Array.Empty<RuntimeEntry>()).All(entry => !string.IsNullOrWhiteSpace(entry.id) && !string.IsNullOrWhiteSpace(entry.property))
                    && (envelope.runtimeInputs ?? Array.Empty<RuntimeEntry>()).Select(entry => entry.id).Distinct().Count() == report.runtimeInputCount,
                    report, "Runtime input identities are absent or duplicated.");
                var sourceResources = (envelope.sourceResources ?? Array.Empty<SourceResource>())
                    .GroupBy(item => item.name).ToDictionary(group => group.Key, group => group.ToArray());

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
                Require(report.registryTextureCount == 15, report, "Expected fifteen native character slots; retired adapter slots must not return.");
                Require(report.registryTextures.Distinct().Count() == report.registryTextures.Length, report, "Duplicate registry texture properties.");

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
                        mainMaterial = IsMainMaterialPath(path)
                    };
                    report.materials.Add(observation);
                    if (observation.mainMaterial) Require(family >= 0 && family < familyNames.Length, report, "Invalid main material family: " + material.name);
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
                        if (!sourceResources.TryGetValue(texture.name, out SourceResource[] candidates))
                        {
                            report.warnings.Add(material.name + "/" + property + ": asset has no registered source inventory identity: " + item.assetPath);
                            continue;
                        }
                        SourceResource source = candidates.SingleOrDefault(candidate => candidate.sourceBuild == BaselineSourceBuild);
                        if (source == null) continue;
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
                    if (observation.mainMaterial) Require(observation.applicableSourceBindings > 0, report,
                        "No applicable registered source texture was inspected for main material " + material.name);
                }
                report.totalMaterialCount = report.materials.Count;
                Require(report.materials.Count(material => material.mainMaterial) == 10, report, "Not all ten main materials loaded with the production shader.");
                Require(report.assignedAssetTextureBindings > 0 && report.sourceHeaderComparisons > 0, report, "No assigned source textures were inspected.");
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
                Require(report.allMainMaterialHashesUnchanged, report, "A preserved main material hash changed during the read-only audit.");
                Require(report.allMaterialHashesUnchanged, report, "A material hash changed during the read-only audit.");
                report.passed = report.errors.Count == 0;
                string output = Path.GetFullPath(Path.IsPathRooted(outputDirectory) ? outputDirectory : ProjectPath(outputDirectory));
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "inspector-audit.json"), JsonUtility.ToJson(report, true));
            }
            return report;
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

        static bool IsMainMaterialPath(string path) => Path.GetFileName(path).StartsWith("M_actor_endminf_", StringComparison.Ordinal)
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
