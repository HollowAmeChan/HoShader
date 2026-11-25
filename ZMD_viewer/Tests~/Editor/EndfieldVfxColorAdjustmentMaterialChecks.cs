using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Non-saving clones through the actual legacy importer. No draw,
    /// GPU requirement, import, scene change, asset save or Editor exit.</summary>
    public static class EndfieldVfxColorAdjustmentMaterialChecks
    {
        const string ActorRoot = "Assets/EndfieldLocal/Laevatain";
        const string SourcePath = ActorRoot + "/material_properties.json";
        const string MaterialName = "M_actor_laevat_cloth_03";
        const string RimProperty = "_ColorAdjustmentRimColor";
        const string BlendProperty = "_ColorAdjustmentColorBlend";
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        static readonly string[] Scalars = { "_EnableVFXColorAdjustment", "_ColorAdjustmentBrightness", "_ColorAdjustmentSaturation",
            "_ColorAdjustmentContrast", "_ColorAdjustmentRimWidth", "_ColorAdjustmentRimIntensity" };
        static readonly BindingFlags PrivateStatic = BindingFlags.NonPublic | BindingFlags.Static;
        static readonly BindingFlags Fields = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        public static void RunProduction()
        {
            string output = "TestResults/LaevatainVfxColorAdjustment/importer-checks.json";
            var rows = new JArray(); var report = new JObject
            {
                ["schema"] = "endfield-vfx-color-adjustment-material-importer-v1", ["passed"] = false,
                ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["scope"] = "Four non-saving clone controls through reflection of the real legacy ParseSourceMaterials/ReadRendererDocument/ApplyMaterial methods: original Cloth03, same-source reapply, disabled switch and another real material identity with controlled nonwhite author color. No GPU draw or Forward/image acceptance.",
                ["colorSpace"] = QualitySettings.activeColorSpace.ToString(), ["rows"] = rows,
                ["gpuExecuted"] = false, ["assetsSaved"] = false, ["sceneSaved"] = false,
                ["sourceCBComparison"] = "Unity CPU author.linear transport versus physical source-CB RGB, absolute tolerance2^-24; this is not an original GPU arithmetic oracle. Clone GetColor versus one author.linear conversion compares exact float32 bits.",
            };
            var clones = new List<Material>(); var real = new Dictionary<Material, string>();
            var dirty = new Dictionary<Material, bool>(); var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Need(QualitySettings.activeColorSpace == ColorSpace.Linear, "Run this selected captured color-transport contract in the original Linear Viewer.");
                Type importer = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("HoShader.ZMD.Viewer.Editor.EndfieldLaevatainFormalImport", false)).FirstOrDefault(t => t != null);
                Need(importer != null, "Real legacy Laevatain importer is not loaded.");
                MethodInfo parse = importer.GetMethod("ParseSourceMaterials", PrivateStatic), readStates = importer.GetMethod("ReadRendererDocument", PrivateStatic), apply = importer.GetMethod("ApplyMaterial", PrivateStatic);
                Need(parse != null && readStates != null && apply != null, "Real private importer API differs.");
                report["importer"] = FileProof(PackageFile("com.hoshader.zmd-viewer", "Editor/EndfieldLaevatainFormalImport.cs"));
                Snapshot(SourcePath); Snapshot(ScenePath); Snapshot(ScenePath + ".meta");
                Snapshot(ActorRoot + "/renderer-material-slots.json");
                var sources = Parse(); object original = sources.Single(x => Name(x) == MaterialName);
                object rendererDocument = Invoke(readStates, "20261016_66da2b09");
                var states = ((IEnumerable)Field(rendererDocument, "materialStates")).Cast<object>().ToDictionary(Name, StringComparer.Ordinal);
                var sourceFloats = FloatMap(original); var sourceColors = ColorMap(original);
                Color author = sourceColors[RimProperty], blend = sourceColors[BlendProperty], linear = author.linear;
                report["rawAuthor"] = ColorRecord(author); report["expectedOneLinearConversion"] = ColorRecord(linear);
                report["rawBlendAuthor"] = ColorRecord(blend);
                string auditPath = "TestResults/LaevatainVfxColorAdjustment/source-audit.json";
                JObject sourceAudit = JObject.Parse(File.ReadAllText(auditPath)); report["sourceAudit"] = FileProof(auditPath);
                Need(sourceAudit.Value<bool>("passed") && sourceAudit["program"]?.Value<string>("runtimePS") == "168c2bd7f2a0ccdb", "Exact source audit/program missing.");
                var expected = new JArray(); float maxCBError = 0;
                foreach (JObject capture in (JArray)sourceAudit["captures"])
                {
                    JObject cb = (JObject)capture["materialCB"], poolProof = (JObject)cb["physicalPool"];
                    byte[] pool = File.ReadAllBytes(poolProof.Value<string>("path"));
                    Need(pool.Length == poolProof.Value<int>("bytes") && Hash(pool) == poolProof.Value<string>("sha256"), "Captured physical pool identity differs.");
                    byte[] window = pool.Skip(cb.Value<int>("byteOffset")).Take(cb.Value<int>("byteLength")).ToArray();
                    Need(window.Length == 512 && Hash(window) == cb.Value<string>("sha256"), "Captured material CB window differs.");
                    Color sourceCB = new Color(F32(window, 36), F32(window, 37), F32(window, 38), F32(window, 39));
                    expected.Add(new JObject { ["capture"] = capture["path"], ["CB"] = ColorRecord(sourceCB), ["windowSHA256"] = Hash(window) });
                    for (int lane = 0; lane < 3; lane++) maxCBError = Mathf.Max(maxCBError, Mathf.Abs(linear[lane] - sourceCB[lane]));
                    Need(Bits(linear.a) == Bits(sourceCB.a), "Source RimColor alpha transport differs.");
                    int[] inputLanes = { 12, 13, 14, 15, 16, 17 };
                    for (int i = 0; i < Scalars.Length; i++) Need(Bits(sourceFloats[Scalars[i]]) == Bits(F32(window, inputLanes[i])), "Source scalar/captured CB differs: " + Scalars[i]);
                }
                Need(expected.Count == 3 && maxCBError <= 5.96046448e-8f, "Author.linear differs from the three original captured CBs.");
                report["expectedSourceCB"] = expected; report["maxAuthorLinearSourceCBAbsError"] = maxCBError;
                Material baseline = Clone(MaterialName); object audit = Invoke(apply, original, baseline, states[MaterialName]);
                Validate(baseline, sourceFloats, linear, blend); Row("original-cloth03", baseline, original, audit);
                Invoke(apply, original, baseline, states[MaterialName]);
                Validate(baseline, sourceFloats, linear, blend); Need(ColorBits(ColorMap(original)[RimProperty]).SequenceEqual(ColorBits(author)), "Reapply mutated immutable author inputs.");
                Row("same-source-reapply-no-second-linear", baseline, original, audit);
                object disabled = Parse().Single(x => Name(x) == MaterialName); FloatMap(disabled)[Scalars[0]] = 0;
                Material off = Clone(MaterialName); object disabledAudit = Invoke(apply, disabled, off, states[MaterialName]);
                Validate(off, FloatMap(disabled), linear, blend); Need(Bits(off.GetFloat(Scalars[0])) == 0, "Disabled source switch was not imported.");
                Row("disabled-source-switch", off, disabled, disabledAudit);
                object other = Parse().First(x => Name(x) != MaterialName && (string)Field(x, "renderType") == "HGRP/CharacterNPR" && states.ContainsKey(Name(x)));
                ColorMap(other)[RimProperty] = author; ColorMap(other)[BlendProperty] = blend; FloatMap(other)[Scalars[0]] = 1;
                Material otherClone = Clone(Name(other)); object otherAudit = Invoke(apply, other, otherClone, states[Name(other)]);
                Need(ColorBits(otherClone.GetColor(RimProperty)).SequenceEqual(ColorBits(author)), "A nonmatching real source material identity was incorrectly linearized.");
                Row("other-real-material-controlled-author-identity", otherClone, other, otherAudit);
                Need(!ColorBits(author).SequenceEqual(ColorBits(linear)), "Color control must distinguish identity from conversion.");
                foreach (var entry in real) Need(EditorJsonUtility.ToJson(entry.Key, false) == entry.Value && EditorUtility.IsDirty(entry.Key) == dirty[entry.Key], "A saved real material changed in memory.");
                foreach (var entry in files) Need(HashFile(entry.Key) == entry.Value, "Existing material/scene/meta/source bytes changed: " + entry.Key);
                report["realMaterialMemoryUnchanged"] = true; report["scopedDiskBytesUnchanged"] = true;
                report["scopedFiles"] = new JArray(files.Select(x => new JObject { ["path"] = Path.GetFullPath(x.Key), ["sha256"] = x.Value }));
                report["caseCount"] = rows.Count; Need(rows.Count == 4, "Incomplete clone controls.");
                report["passed"] = true; Debug.Log("ZMD_VFX_COLOR_ADJUSTMENT_IMPORTER_PASS cases=4 saved=0 draws=0");

                object[] Parse() => ((IEnumerable)Invoke(parse, SourcePath, new Dictionary<string, Texture2D>())).Cast<object>().ToArray();
                Material Clone(string name)
                {
                    string path = ActorRoot + "/Materials/" + name + ".mat"; var saved = AssetDatabase.LoadAssetAtPath<Material>(path);
                    Need(saved != null && saved.shader != null && saved.shader.name == "HoShader/Endfield/URP/Character", "Missing saved original material: " + path);
                    if (!real.ContainsKey(saved)) { real.Add(saved, EditorJsonUtility.ToJson(saved, false)); dirty.Add(saved, EditorUtility.IsDirty(saved)); Snapshot(path); Snapshot(path + ".meta"); }
                    var clone = new Material(saved) { hideFlags = HideFlags.HideAndDontSave }; clones.Add(clone); return clone;
                }
                void Snapshot(string path) { Need(File.Exists(path), "Missing preservation input: " + path); if (!files.ContainsKey(path)) files.Add(path, HashFile(path)); }
                void Row(string id, Material target, object source, object result)
                {
                    rows.Add(new JObject { ["id"] = id, ["sourceName"] = Name(source), ["rawAuthor"] = ColorRecord(ColorMap(source)[RimProperty]),
                        ["GetColor"] = ColorRecord(target.GetColor(RimProperty)), ["GetBlendColor"] = ColorRecord(target.GetColor(BlendProperty)),
                        ["scalars"] = JObject.FromObject(Scalars.ToDictionary(x => x, x => target.GetFloat(x))),
                        ["actualImporterAudit"] = JObject.Parse(JsonUtility.ToJson(result)), ["passed"] = true });
                }
            }
            catch (Exception error) { report["error"] = error.ToString(); throw; }
            finally
            {
                foreach (var clone in clones) if (clone != null) Object.DestroyImmediate(clone);
                Directory.CreateDirectory(Path.GetDirectoryName(output)); File.WriteAllText(output, report.ToString(Formatting.Indented) + "\n");
            }
        }

        /// <summary>Root-only serial deployment after the existing GPU and clone
        /// gates pass. Inserts exactly five source floats and one linear color;
        /// never serializes the Material, saves assets, or saves a scene.</summary>
        public static void SaveSourceInputs()
        {
            const string directory = "TestResults/LaevatainVfxColorAdjustment";
            string materialPath = ActorRoot + "/Materials/" + MaterialName + ".mat";
            string output = directory + "/material-deployment.json";
            var report = new JObject
            {
                ["schema"] = "endfield-vfx-color-adjustment-source-material-deployment-v1", ["passed"] = false,
                ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture), ["material"] = materialPath,
                ["boundary"] = "Exactly five source scalar lines and one capture-verified linear HDR RimColor line inserted into original material text. Existing enable/blend and every other byte are retained. No Material serialization, SaveAssets, SaveScene, new project or Editor exit.",
                ["gpuExecutedByThisEntry"] = false, ["assetsSaved"] = false, ["sceneSaved"] = false,
            };
            byte[] before = null; bool wrote = false;
            try
            {
                Need(string.Equals(Path.GetFullPath(Directory.GetParent(Application.dataPath).FullName).TrimEnd('/', '\\'),
                    Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject").TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase),
                    "Use the sole existing validation project.");
                Need(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == ScenePath, "Open the canonical original scene first.");
                Need(QualitySettings.activeColorSpace == ColorSpace.Linear, "Captured RimColor is for the original Linear Viewer.");
                var gates = new JArray();
                foreach (string name in new[] { "production-gpu.json", "scene-gpu.json", "importer-checks.json", "NativeOracle/result-audit.json" })
                {
                    string path = directory + "/" + name;
                    Need(File.Exists(path), "Required gate is missing: " + name);
                    var gate = JObject.Parse(File.ReadAllText(path));
                    Need(gate.Value<bool>("passed"), "Required gate did not pass: " + name);
                    if (name.StartsWith("NativeOracle/", StringComparison.Ordinal)) Need(gate.Value<bool>("complete"), "Original-token GPU oracle is incomplete.");
                    gates.Add(FileProof(path));
                }
                report["gates"] = gates;
                string frozenAuditPath = directory + "/NativeOracle/source-audit-snapshot.json";
                var sourceAudit = JObject.Parse(File.ReadAllText(frozenAuditPath));
                Need(sourceAudit.Value<bool>("passed") && sourceAudit["program"]?.Value<string>("runtimePS") == "168c2bd7f2a0ccdb", "Frozen exact source audit differs.");
                report["frozenSourceAudit"] = FileProof(frozenAuditPath);
                before = File.ReadAllBytes(materialPath);
                Need(Hash(before) == sourceAudit["savedMaterialObservation"]?["file"]?.Value<string>("sha256"), "Original target material differs from the frozen source audit.");
                Need(!(before.Length >= 3 && before[0] == 239 && before[1] == 187 && before[2] == 191), "Unexpected material BOM.");
                string text = new UTF8Encoding(false, true).GetString(before), eol = text.Contains("\r\n") ? "\r\n" : "\n";
                string[] names = Scalars.Skip(1).ToArray();
                float[] values = { 1, 1, 1, .765f, 2.49f };
                Color rim = new Color(.19533129036426544f, .018207678571343422f, .018207678571343422f, 1);
                foreach (string name in names.Concat(new[] { RimProperty }))
                    Need(!Regex.IsMatch(text, @"(?m)^    - " + Regex.Escape(name) + ":"), "Source field is already serialized: " + name);
                Need(Regex.Matches(text, @"(?m)^    - _EnableVFXColorAdjustment: 1(?=\r?$)").Count == 1, "Expected one existing source enable1.");
                var colorAnchor = new Regex(@"(?m)^    - _ColorAdjustmentColorBlend: \{r: 1, g: 1, b: 1, a: 0\}(?=\r?$)");
                var floatAnchor = new Regex(@"(?m)^    m_Colors:(?=\r?$)");
                Need(colorAnchor.Matches(text).Count == 1 && floatAnchor.Matches(text).Count == 1, "Original exact insertion anchors differ.");
                var lines = names.Select((name, i) => "    - " + name + ": " + values[i].ToString("R", CultureInfo.InvariantCulture)).ToArray();
                string floatBlock = string.Join(eol, lines) + eol;
                string colorLine = "    - " + RimProperty + ": {r: " + rim.r.ToString("R", CultureInfo.InvariantCulture)
                    + ", g: " + rim.g.ToString("R", CultureInfo.InvariantCulture) + ", b: " + rim.b.ToString("R", CultureInfo.InvariantCulture) + ", a: 1}";
                string changed = floatAnchor.Replace(text, floatBlock + "    m_Colors:");
                changed = colorAnchor.Replace(changed, match => match.Value + eol + colorLine);
                Need(changed.Replace(floatBlock, "").Replace(eol + colorLine, "") == text, "Patch changes bytes outside the six named source properties.");
                byte[] expected = new UTF8Encoding(false, true).GetBytes(changed);
                var inventory = DeploymentInventory();
                Directory.CreateDirectory(directory);
                string backup = directory + "/material-before.bytes";
                if (File.Exists(backup)) Need(File.ReadAllBytes(backup).SequenceEqual(before), "Previously frozen original material backup differs.");
                else File.WriteAllBytes(backup, before);
                var beforeReport = new JObject
                {
                    ["schema"] = "endfield-vfx-color-adjustment-material-before-v1", ["material"] = materialPath,
                    ["materialBytes"] = FileProof(backup), ["materialSHA256"] = Hash(before),
                    ["expectedAfterSHA256"] = Hash(expected), ["inventory"] = JObject.FromObject(inventory),
                    ["sceneCount"] = inventory.Keys.Count(p => p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)),
                    ["materialCount"] = inventory.Keys.Count(p => p.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)),
                    ["metaCount"] = inventory.Keys.Count(p => p.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)),
                    ["insertedProperties"] = new JArray(names.Concat(new[] { RimProperty })), ["gates"] = gates.DeepClone(),
                };
                string beforeReportPath = directory + "/material-deployment-before.json";
                if (File.Exists(beforeReportPath))
                {
                    var frozenBefore = JObject.Parse(File.ReadAllText(beforeReportPath));
                    Need(frozenBefore.Value<string>("materialSHA256") == Hash(before)
                        && frozenBefore.Value<string>("expectedAfterSHA256") == Hash(expected)
                        && JToken.DeepEquals(frozenBefore["inventory"], beforeReport["inventory"]), "Existing deployment snapshot differs.");
                }
                else File.WriteAllText(beforeReportPath, beforeReport.ToString(Formatting.Indented) + "\n");
                report["beforeSnapshot"] = FileProof(beforeReportPath); report["beforeMaterial"] = FileProof(backup);
                report["insertedLines"] = new JArray(lines.Concat(new[] { colorLine }));
                report["expectedAfterSHA256"] = Hash(expected);
                wrote = true; File.WriteAllBytes(materialPath, expected);
                AssetDatabase.ImportAsset(materialPath, ImportAssetOptions.ForceUpdate);
                Need(File.ReadAllBytes(materialPath).SequenceEqual(expected), "Material import changed bytes beyond the exact patch.");
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                Need(material != null, "Patched original material did not reload.");
                for (int i = 0; i < names.Length; i++) Need(Bits(material.GetFloat(names[i])) == Bits(values[i]), "Saved source scalar differs: " + names[i]);
                Need(ColorBits(material.GetColor(RimProperty)).SequenceEqual(ColorBits(rim)), "Saved HDR linear RimColor differs.");
                Need(material.GetFloat(Scalars[0]) == 1 && ColorBits(material.GetColor(BlendProperty)).SequenceEqual(ColorBits(new Color(1, 1, 1, 0))), "Existing enable/blend changed.");
                var after = DeploymentInventory();
                Need(inventory.Keys.SequenceEqual(after.Keys), "Existing material/scene/meta file inventory changed.");
                string targetKey = materialPath.Replace('\\', '/');
                string[] differences = inventory.Keys.Where(path => inventory[path] != after[path]).ToArray();
                Need(differences.Length == 1 && differences[0] == targetKey, "Unexpected asset byte changes: " + string.Join(",", differences));
                foreach (JObject gate in gates) Need(HashFile(gate.Value<string>("path")) == gate.Value<string>("sha256"), "A required gate changed during deployment.");
                report["changedFiles"] = new JArray(differences); report["afterMaterial"] = FileProof(materialPath);
                report["afterInventory"] = JObject.FromObject(after); report["scopedOtherFilesByteIdentical"] = true;
                report["savedGetColor"] = ColorRecord(material.GetColor(RimProperty)); report["passed"] = true;
                Debug.Log("ZMD_VFX_COLOR_ADJUSTMENT_SOURCE_INPUTS_SAVED exactInsertedProperties=6 otherAssetBytesUnchanged=1");
            }
            catch (Exception error)
            {
                report["error"] = error.ToString();
                if (wrote && before != null)
                {
                    try
                    {
                        File.WriteAllBytes(materialPath, before);
                        AssetDatabase.ImportAsset(materialPath, ImportAssetOptions.ForceUpdate);
                        report["rollbackTargetBytesRestored"] = File.ReadAllBytes(materialPath).SequenceEqual(before);
                    }
                    catch (Exception rollback) { report["rollbackError"] = rollback.ToString(); }
                }
                throw;
            }
            finally
            {
                Directory.CreateDirectory(directory); File.WriteAllText(output, report.ToString(Formatting.Indented) + "\n");
            }
        }

        static SortedDictionary<string, string> DeploymentInventory()
        {
            string project = Directory.GetParent(Application.dataPath).FullName;
            var result = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (string path in Directory.EnumerateFiles(Application.dataPath, "*", SearchOption.AllDirectories)
                .Where(path => path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
                    || path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)))
                result.Add(Path.GetRelativePath(project, path).Replace('\\', '/'), HashFile(path));
            return result;
        }

        static void Validate(Material material, Dictionary<string, float> source, Color expectedRim, Color expectedBlend)
        {
            foreach (string property in Scalars) Need(material.HasProperty(property) && Bits(material.GetFloat(property)) == Bits(source[property]), "Actual importer scalar differs: " + property);
            Need(material.HasProperty(RimProperty) && ColorBits(material.GetColor(RimProperty)).SequenceEqual(ColorBits(expectedRim)), "Actual importer RimColor differs from one conversion.");
            Need(ColorBits(material.GetColor(BlendProperty)).SequenceEqual(ColorBits(expectedBlend)), "Existing blend color transport changed.");
        }
        static object Invoke(MethodInfo method, params object[] args) { try { return method.Invoke(null, args); } catch (TargetInvocationException e) { throw e.InnerException ?? e; } }
        static object Field(object source, string name) { var field = source.GetType().GetField(name, Fields); Need(field != null, "Missing real importer DTO field: " + name); return field.GetValue(source); }
        static string Name(object source) => (string)Field(source, "name");
        static Dictionary<string, float> FloatMap(object source) => (Dictionary<string, float>)Field(source, "floats");
        static Dictionary<string, Color> ColorMap(object source) => (Dictionary<string, Color>)Field(source, "colors");
        static string PackageFile(string packageName, string relative)
        {
            var package = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Single(x => x.name == packageName);
            return Path.Combine(package.resolvedPath, relative);
        }
        static float F32(byte[] bytes, int lane) => BitConverter.ToSingle(bytes, lane * 4);
        static uint Bits(float value) => unchecked((uint)BitConverter.SingleToInt32Bits(value));
        static string[] ColorBits(Color c) => Enumerable.Range(0, 4).Select(i => Bits(c[i]).ToString("x8", CultureInfo.InvariantCulture)).ToArray();
        static JObject ColorRecord(Color c) => new JObject { ["rgba"] = new JArray(c.r, c.g, c.b, c.a), ["float32Bits"] = new JArray(ColorBits(c)) };
        static JObject FileProof(string path) => new JObject { ["path"] = Path.GetFullPath(path), ["bytes"] = new FileInfo(path).Length, ["sha256"] = HashFile(path) };
        static string HashFile(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
