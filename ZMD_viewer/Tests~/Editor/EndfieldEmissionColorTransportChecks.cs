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
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldEmissionColorTransportChecks
    {
        const string Output = "TestResults/EmissionColorTransport";
        const string SourceAuditSHA = "68443415ad6a7048570a516d65850d9118c1301228afbacc4766b29eec39f816";
        const string ProbeName = "Hidden/HoShader/Endfield/Tests/EmissionColorTransport";
        const string Property = "_EmissionColor";
        const string ProductionName = "HoShader/Endfield/URP/Character";
        const string InputPath = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl";
        const BindingFlags InstanceFields = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        const BindingFlags StaticMethods = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        static readonly Actor[] Actors = {
            new Actor("akekuri", "Akekuri", "chr_0019_karin", "M_actor_karin_cloth_01"),
            new Actor("pelica", "Pelica", "chr_0004_pelica", "M_actor_pelica_cloth_02") };
        sealed class Actor
        {
            public readonly string key, folder, character, material;
            public Actor(string key, string folder, string character, string material) { this.key = key; this.folder = folder; this.character = character; this.material = material; }
            public string Root => "Assets/EndfieldLocal/" + folder;
            public string MaterialPath => Root + "/Materials/" + material + ".mat";
        }
        sealed class Context
        {
            public Actor actor; public object importer, state; public Type type; public MethodInfo apply;
            public object[] records; public Dictionary<string, Texture2D> textures; public Color expected, author;
            public float brightness; public JArray windows;
        }

        public static void RunImporter() => Run(false);
        public static void RunProduction() => Run(true);
        public static void RunGpuProbe() => Run(true);

        static void Run(bool draw)
        {
            var importerRows = new JArray(); var gpuRows = new JArray();
            var importer = Base("endfield-emission-color-importer-v1", "Eight non-saving clones through actual generic ApplyMaterial: source, immutable reentry, disabled source _EMISSION/UseEmission and another real material identity with controlled nonwhite author color. GetColor RGBA/brightness compared to physical source CB, not a CPU color formula.");
            var gpu = Base("endfield-emission-color-uniform-gpu-v1", "Eight one-pixel RGBAFloat draws return raw _EmissionColor through the same production EndfieldInput declaration and identical HDR property. Real importer clone values are copied into the probe; no lighting formula, texture sampling or scene claim.");
            importer["rows"] = importerRows; gpu["rows"] = gpuRows;
            importer["gpuExecuted"] = false; gpu["gpuExecuted"] = draw;
            var clones = new List<Material>(); var loaded = new Dictionary<Material, string>(); var dirty = new Dictionary<Material, bool>();
            var identities = new List<JObject>(); var before = Inventory();
            Material probe = null; RenderTexture target = null; CommandBuffer commands = null;
            RenderTexture oldTarget = RenderTexture.active; bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSRGB = GL.sRGBWrite;
            try
            {
                Need(QualitySettings.activeColorSpace == ColorSpace.Linear, "Require the original Linear Viewer.");
                JObject source = Source(); var sourceProof = FileProof(Output + "/source-audit.json"); identities.Add(sourceProof);
                importer["sourceAudit"] = sourceProof.DeepClone(); gpu["sourceAudit"] = sourceProof.DeepClone();
                Type type = FindType("HoShader.ZMD.Viewer.Editor.EndfieldFormalActorImporter");
                var importerProof = FileProof(Package("com.hoshader.zmd-viewer", "Editor/EndfieldFormalActorImporter.cs"));
                identities.Add(importerProof); importer["actualImporter"] = importerProof.DeepClone(); gpu["actualImporter"] = importerProof.DeepClone();
                var moduleProof = FileProof(Package("com.hoshader.zmd-urp", "Runtime/Shaders/EndfieldInput.hlsl")); identities.Add(moduleProof);
                var productionProof = FileProof(Package("com.hoshader.zmd-urp", "Runtime/Shaders/EndfieldCharacter.shader")); identities.Add(productionProof);
                importer["productionShader"] = productionProof.DeepClone(); gpu["productionShader"] = productionProof.DeepClone(); gpu["productionInput"] = moduleProof.DeepClone();
                var contexts = Actors.Select(a => BuildContext(a, type, source)).ToArray();
                if (draw)
                {
                    Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat), "Require sole Viewer D3D11 RGBAFloat support.");
                    Shader shader = Shader.Find(ProbeName), production = Shader.Find(ProductionName);
                    Need(shader != null && shader.isSupported && production != null, "Root must stage the exact probe shader first.");
                    int p = shader.FindPropertyIndex(Property), q = production.FindPropertyIndex(Property);
                    Need(p >= 0 && q >= 0 && shader.GetPropertyType(p) == production.GetPropertyType(q)
                        && shader.GetPropertyType(p) == ShaderPropertyType.Color && shader.GetPropertyFlags(p) == production.GetPropertyFlags(q)
                        && (shader.GetPropertyFlags(p) & ShaderPropertyFlags.HDR) != 0, "Probe HDR Color type/flags differ from production.");
                    string staged = AssetFile(AssetDatabase.GetAssetPath(shader)), original = Package("com.hoshader.zmd-viewer", "Tests~/Editor/EndfieldEmissionColorTransportChecks.shader");
                    Need(HashFile(staged) == HashFile(original) && File.ReadAllText(staged).Contains("#include \"" + InputPath + "\""), "Staged probe differs or does not directly include production Input.");
                    gpu["diagnosticShader"] = FileProof(staged); identities.Add(FileProof(staged));
                    gpu["sameProductionHDRProperty"] = true; gpu["productionInputDirectlyIncluded"] = true;
                    probe = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; Need(probe.passCount == 1, "Expected one raw-uniform pass.");
                    ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false; ShaderUtil.CompilePass(probe, 0, true); CheckShader(shader);
                    target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
                    { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, useMipMap = false, autoGenerateMips = false };
                    Need(target.Create(), "RGBAFloat allocation failed."); commands = new CommandBuffer { name = "Actual importer raw HDR emission transport" };
                }
                foreach (Context context in contexts)
                {
                    object original = Record(context, context.actor.material); string immutable = JsonUtility.ToJson(original);
                    Material baseline = Clone(context.actor.MaterialPath); Apply(context, original, baseline); Check(context, "source", original, baseline, context.expected, context.brightness);
                    Apply(context, original, baseline); Need(JsonUtility.ToJson(original) == immutable, "Reentry mutated immutable source DTO.");
                    Check(context, "immutable-reentry", original, baseline, context.expected, context.brightness);
                    object disabled = Copy(original); Set(disabled, "valid_keywords", ((string[])Field(disabled, "valid_keywords")).Where(k => k != "_EMISSION").ToArray());
                    Scalar(disabled, "_UseEmission", 0); Material off = Clone(context.actor.MaterialPath); Apply(context, disabled, off);
                    Check(context, "source-emission-disabled", disabled, off, context.expected, 0);
                    object other = Copy(context.records.First(x => Name(x) != context.actor.material && (string)Field(x, "shader_name") == "HGRP/CharacterNPR"));
                    SetColor(other, Property, context.author); Scalar(other, "_UseEmission", 1); Scalar(other, "_EmissionBrightness", context.brightness);
                    Set(other, "valid_keywords", ((string[])Field(other, "valid_keywords")).Concat(new[] { "_EMISSION" }).Distinct().ToArray());
                    Material otherClone = Clone(context.actor.Root + "/Materials/" + Name(other) + ".mat"); Apply(context, other, otherClone);
                    Check(context, "other-real-material-controlled-nonwhite-author", other, otherClone, context.author, context.brightness);
                }
                Need(importerRows.Count == 8, "Incomplete eight-case importer inventory.");
                foreach (var item in loaded) Need(EditorJsonUtility.ToJson(item.Key, false) == item.Value && EditorUtility.IsDirty(item.Key) == dirty[item.Key], "An existing real material changed in memory.");
                Need(SameInventory(before, Inventory()), "Clone/probe changed existing .mat/.unity/.meta bytes.");
                foreach (JObject proof in identities) CheckProof(proof);
                importer["caseCount"] = 8; importer["scopedFileCount"] = before.Count; importer["existingMaterialMemoryUnchanged"] = true;
                importer["allMatUnityMetaBytesUnchanged"] = true; importer["passed"] = true;
                if (draw) { Need(gpuRows.Count == 8, "Incomplete raw-uniform draw inventory."); gpu["draws"] = 8; gpu["allMatUnityMetaBytesUnchanged"] = true; gpu["passed"] = true; }
                Debug.Log("ZMD_EMISSION_COLOR_TRANSPORT_PASS importerCases=8 gpuDraws=" + (draw ? 8 : 0));

                Material Clone(string path)
                {
                    Material saved = AssetDatabase.LoadAssetAtPath<Material>(path); Need(saved != null && saved.shader.name == ProductionName, "Missing actual saved material: " + path);
                    if (!loaded.ContainsKey(saved)) { loaded.Add(saved, EditorJsonUtility.ToJson(saved, false)); dirty.Add(saved, EditorUtility.IsDirty(saved)); }
                    var value = new Material(saved) { name = saved.name, hideFlags = HideFlags.HideAndDontSave }; clones.Add(value); return value;
                }
                void Check(Context c, string id, object record, Material material, Color expected, float strength)
                {
                    Color actual = material.GetColor(Property); Need(Equal(actual, expected), "Actual importer GetColor does not match physical CB/identity float32 bits: " + c.actor.folder + "/" + id);
                    Need(Bits(material.GetFloat("_EmissionStrength")) == Bits(strength), "Actual importer emission enable/brightness differs.");
                    var row = new JObject { ["actor"] = c.actor.folder, ["material"] = Name(record), ["case"] = id,
                        ["rawAuthor"] = ColorData(ReadColor(record, Property)), ["GetColor"] = ColorData(actual), ["expected"] = ColorData(expected),
                        ["expectedBrightness"] = strength, ["actualBrightness"] = material.GetFloat("_EmissionStrength"), ["physicalSourceWindows"] = c.windows.DeepClone(), ["passed"] = true };
                    importerRows.Add(row);
                    if (!draw) return;
                    probe.CopyPropertiesFromMaterial(material); Need(Equal(probe.GetColor(Property), actual), "Probe copy altered saved HDR values.");
                    commands.Clear(); commands.SetRenderTarget(target); commands.SetViewport(new Rect(0, 0, 1, 1)); commands.ClearRenderTarget(false, true, Color.magenta);
                    commands.DrawProcedural(Matrix4x4.identity, probe, 0, MeshTopology.Triangles, 3, 1); Graphics.ExecuteCommandBuffer(commands); CheckShader(probe.shader);
                    var read = AsyncGPUReadback.Request(target, 0); read.WaitForCompletion(); Need(!read.hasError && read.GetData<byte>().Length == 16, "Raw uniform readback failed.");
                    var bytes = new byte[16]; read.GetData<byte>().CopyTo(bytes); Color observed = new Color(F32(bytes, 0), F32(bytes, 1), F32(bytes, 2), F32(bytes, 3));
                    var gpuRow = (JObject)row.DeepClone(); gpuRow["actualGPU"] = ColorData(observed); gpuRow["rawSHA256"] = Hash(bytes);
                    gpuRow["passed"] = Equal(observed, expected); gpuRows.Add(gpuRow);
                    Need(Equal(observed, expected), "Actual production-CBUFFER HDR upload differs from physical source CB/identity bits: " + c.actor.folder + "/" + id);
                }
            }
            catch (Exception e) { importer["error"] = e.ToString(); if (draw) gpu["error"] = e.ToString(); throw; }
            finally
            {
                foreach (var clone in clones) if (clone != null) Object.DestroyImmediate(clone);
                commands?.Release(); if (target != null) { target.Release(); Object.DestroyImmediate(target); } if (probe != null) Object.DestroyImmediate(probe);
                ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSRGB; RenderTexture.active = oldTarget;
                Write(Output + "/importer-checks.json", importer); if (draw) Write(Output + "/gpu-probe.json", gpu);
            }
        }

        public static void SaveSourceColors()
        {
            var report = Base("endfield-emission-color-material-deployment-v1", "Exact two-line byte patches of the two qualified original material files only. No SaveAssets/SaveScene. Full Assets .mat/.unity/.meta inventory frozen before and checked after; failure restores only bytes of these two targets.");
            var originals = new Dictionary<string, byte[]>(StringComparer.Ordinal); var expected = new Dictionary<string, byte[]>(StringComparer.Ordinal); var wrote = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                JObject source = Source(); var gates = new JArray();
                foreach (string name in new[] { "importer-checks.json", "gpu-probe.json", "scene-gpu.json" })
                {
                    string path = Output + "/" + name; JObject gate = JObject.Parse(File.ReadAllText(path)); Need(gate.Value<bool>("passed"), "Required gate did not pass: " + name);
                    Need((gate.Value<string>("sourceAuditSHA256") ?? gate["sourceAudit"]?.Value<string>("sha256")) == SourceAuditSHA, "Gate was not based on the same frozen source audit: " + name);
                    gates.Add(FileProof(path));
                }
                var importerGate = JObject.Parse(File.ReadAllText(Output + "/importer-checks.json"));
                var gpuGate = JObject.Parse(File.ReadAllText(Output + "/gpu-probe.json"));
                Need(importerGate.Value<int>("caseCount") == 8 && gpuGate.Value<int>("draws") == 8, "Incomplete importer/probe gate.");
                foreach (JToken p in new[] { importerGate["actualImporter"], importerGate["productionShader"], gpuGate["actualImporter"], gpuGate["productionShader"], gpuGate["productionInput"], gpuGate["diagnosticShader"] }) CheckProof(p);
                foreach (Actor actor in Actors)
                {
                    JArray windows; float brightness; Color color = Expected(source, actor, out windows, out brightness);
                    string path = actor.MaterialPath; byte[] before = File.ReadAllBytes(path);
                    string known = source["materials"]?[actor.key]?["current"]?["proof"]?.Value<string>("sha256");
                    Need(Hash(before) == known, "Unknown target material bytes; refusing repair: " + path);
                    Need(!(before.Length >= 3 && before[0] == 239 && before[1] == 187 && before[2] == 191), "Unexpected material BOM.");
                    string text = new UTF8Encoding(false, true).GetString(before);
                    var pattern = new Regex(@"(?m)^    - _EmissionColor: \{r: [^,\r\n]+, g: [^,\r\n]+, b: [^,\r\n]+, a: [^}\r\n]+\}(?=\r?$)");
                    Need(pattern.Matches(text).Count == 1, "Expected exactly one original EmissionColor line.");
                    string line = "    - _EmissionColor: {r: " + R(color.r) + ", g: " + R(color.g) + ", b: " + R(color.b) + ", a: " + R(color.a) + "}";
                    string oldLine = pattern.Match(text).Value, changed = pattern.Replace(text, line);
                    Need(changed != text && changed.Replace(line, oldLine) == text, "Patch changes bytes outside the one qualified color line.");
                    originals.Add(path, before); expected.Add(path, new UTF8Encoding(false, true).GetBytes(changed));
                }
                var inventory = Inventory();
                var frozen = new JObject { ["schema"] = "endfield-emission-color-deployment-before-v1", ["sourceAudit"] = FileProof(Output + "/source-audit.json"),
                    ["inventory"] = JObject.FromObject(inventory), ["gates"] = gates.DeepClone(), ["materials"] = new JArray() };
                foreach (Actor actor in Actors)
                {
                    string backup = Output + "/Deployment/" + actor.folder + "-material-before.bytes"; FreezeBytes(backup, originals[actor.MaterialPath]);
                    ((JArray)frozen["materials"]).Add(new JObject { ["target"] = actor.MaterialPath, ["original"] = FileProof(backup), ["expectedAfterSHA256"] = Hash(expected[actor.MaterialPath]) });
                }
                FreezeJson(Output + "/Deployment/materials-before.json", frozen); report["before"] = FileProof(Output + "/Deployment/materials-before.json");
                report["gates"] = gates.DeepClone();
                foreach (Actor actor in Actors)
                {
                    string path = actor.MaterialPath; Need(File.ReadAllBytes(path).SequenceEqual(originals[path]), "Target changed after preflight.");
                    wrote.Add(path); File.WriteAllBytes(path, expected[path]); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    Need(File.ReadAllBytes(path).SequenceEqual(expected[path]), "Material import rewrote unexpected bytes.");
                    JArray windows; float brightness; Color color = Expected(source, actor, out windows, out brightness);
                    var saved = AssetDatabase.LoadAssetAtPath<Material>(path); Need(saved != null && Equal(saved.GetColor(Property), color), "Reloaded saved color differs from original CB.");
                    Need(Bits(saved.GetFloat("_EmissionStrength")) == Bits(brightness), "Saving color changed brightness.");
                }
                var after = Inventory(); Need(inventory.Keys.SequenceEqual(after.Keys), "Scoped file inventory changed.");
                string[] changedFiles = inventory.Keys.Where(p => inventory[p] != after[p]).ToArray();
                Need(changedFiles.OrderBy(p => p, StringComparer.Ordinal).SequenceEqual(Actors.Select(a => a.MaterialPath).OrderBy(p => p, StringComparer.Ordinal)), "Expected exactly two changed materials: " + string.Join(",", changedFiles));
                foreach (JObject gate in gates) CheckProof(gate);
                report["changedFiles"] = new JArray(changedFiles); report["afterInventory"] = JObject.FromObject(after);
                report["afterMaterials"] = new JArray(Actors.Select(a => FileProof(a.MaterialPath))); report["scopedOtherFilesByteIdentical"] = true; report["passed"] = true;
                Debug.Log("ZMD_EMISSION_SOURCE_COLORS_SAVED materials=2 changedLines=2 otherMatUnityMetaBytesUnchanged=1");
            }
            catch (Exception e)
            {
                report["error"] = e.ToString(); var rollback = new JArray();
                foreach (string path in wrote)
                    try { File.WriteAllBytes(path, originals[path]); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); rollback.Add(new JObject { ["path"] = path, ["bytesRestored"] = File.ReadAllBytes(path).SequenceEqual(originals[path]) }); }
                    catch (Exception restore) { rollback.Add(new JObject { ["path"] = path, ["error"] = restore.ToString() }); }
                report["rollbackTargetsOnly"] = rollback; throw;
            }
            finally { Write(Output + "/material-deployment.json", report); }
        }

        static Context BuildContext(Actor actor, Type type, JObject source)
        {
            object importer;
            if (actor.key == "akekuri") importer = Invoke(FindType("HoShader.ZMD.Viewer.Editor.EndfieldAdditionalActorFormalImports").GetMethod("AkekuriImporter", StaticMethods), null);
            else importer = Activator.CreateInstance(type, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null,
                new object[] { "Pelica", "佩丽卡 / Perlica", "chr_0004_pelica", -6727969293054765245L, 13, 1.7f, "SourceTextures", false, null, null }, CultureInfo.InvariantCulture);
            Need((string)Field(importer, "characterId") == actor.character && (string)Field(importer, "assetName") == actor.folder
                && (string)Field(importer, "textureDirectory") == "SourceTextures", "Actual actor constructor identity differs.");
            object document = JsonUtility.FromJson(File.ReadAllText(actor.Root + "/material_properties.json"), type.GetNestedType("MaterialDocument", BindingFlags.NonPublic));
            var records = ((IEnumerable)Field(document, "materials")).Cast<object>().ToArray();
            object states = JsonUtility.FromJson(File.ReadAllText(actor.Root + "/OriginalTextures/unity_resource_settings.json"), type.GetNestedType("SourceRenderStateDocument", BindingFlags.NonPublic));
            Need((string)Field(states, "sourceBuild") == "20261016_66da2b09", "Actual source render-state build differs.");
            object state = ((IEnumerable)Field(states, "materials")).Cast<object>().Single(x => Name(x) == actor.material);
            var textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
            foreach (string path in Directory.EnumerateFiles(actor.Root + "/SourceTextures", "*.asset", SearchOption.TopDirectoryOnly))
            { var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path.Replace('\\', '/')); if (texture != null) textures.Add(Path.GetFileNameWithoutExtension(path), texture); }
            JArray windows; float brightness; Color expected = Expected(source, actor, out windows, out brightness);
            var context = new Context { actor = actor, importer = importer, type = type, records = records, textures = textures, state = state,
                apply = type.GetMethod("ApplyMaterial", BindingFlags.NonPublic | BindingFlags.Instance), expected = expected, brightness = brightness, windows = windows };
            context.author = ReadColor(Record(context, actor.material), Property); Need(!Equal(context.author, expected), "Controlled nonwhite author must distinguish source transport.");
            return context;
        }
        static object Record(Context c, string name) => c.records.Single(x => Name(x) == name);
        static void Apply(Context c, object record, Material material)
        {
            string before = JsonUtility.ToJson(record); object report = Activator.CreateInstance(c.type.GetNestedType("Report", BindingFlags.NonPublic), true);
            Invoke(c.apply, c.importer, record, material, report, c.textures, c.state);
            Need(JsonUtility.ToJson(record) == before, "Actual ApplyMaterial mutated source DTO.");
        }
        static Color Expected(JObject source, Actor actor, out JArray windows, out float brightness)
        {
            var rows = ((JArray)source["activeCases"]).OfType<JObject>().Where(x => x.Value<string>("material") == actor.material).ToArray();
            Need(rows.Length == 3, "Require exactly three physical captured windows per selected material."); windows = new JArray(); byte[] firstColor = null; brightness = 0;
            foreach (JObject row in rows)
            {
                Need(row.Value<bool>("passed") && row.Value<string>("sourceShader") == "HGRP/CharacterNPR" && row.Value<string>("runtimePS") == "c459aece0e923e44"
                    && row.Value<int>("nativeEntry") == 667 && row.Value<int>("reflectionEntry") == 114, "Exact active emission source identity differs.");
                JObject cb = (JObject)row["materialCB"], poolProof = (JObject)cb["physicalPool"]; CheckProof(poolProof);
                byte[] pool = File.ReadAllBytes(poolProof.Value<string>("path")); byte[] bytes = pool.Skip(cb.Value<int>("byteOffset")).Take(cb.Value<int>("bytes")).ToArray();
                Need(bytes.Length == 512 && Hash(bytes) == cb.Value<string>("sha256") && row.Value<int>("sourceColorByteOffset") == 112 && row.Value<int>("sourceBrightnessByteOffset") == 28, "Original source CB window/offset differs.");
                byte[] color = bytes.Skip(112).Take(16).ToArray(); string[] encoded = ((JArray)row["expectedCBFloat32Bits"]).Values<string>().ToArray();
                Need(encoded.SequenceEqual(Enumerable.Range(0, 4).Select(i => BitConverter.ToUInt32(color, i * 4).ToString("x8", CultureInfo.InvariantCulture))), "Expected CB bits differ from physical source bytes.");
                if (firstColor == null) { firstColor = color; brightness = F32(bytes, 7); } else Need(color.SequenceEqual(firstColor) && Bits(brightness) == Bits(F32(bytes, 7)), "Captured source windows disagree.");
                Need(Bits(F32(bytes, 7)) == Bits(row.Value<float>("capturedBrightness")) && brightness > 0, "Original brightness gate differs."); windows.Add(row.DeepClone());
            }
            return new Color(F32(firstColor, 0), F32(firstColor, 1), F32(firstColor, 2), F32(firstColor, 3));
        }
        static JObject Source() { string path = Output + "/source-audit.json"; Need(HashFile(path) == SourceAuditSHA, "Frozen source audit changed."); var source = JObject.Parse(File.ReadAllText(path)); Need(source.Value<bool>("passed"), "Source audit failed."); return source; }
        static JObject Base(string schema, string scope) => new JObject { ["schema"] = schema, ["scope"] = scope, ["passed"] = false, ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture), ["unity"] = Application.unityVersion, ["graphicsApi"] = SystemInfo.graphicsDeviceType.ToString(), ["cpuExpectedRGBGenerated"] = false };
        static Type FindType(string name) { var type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name, false)).FirstOrDefault(t => t != null); Need(type != null, "Missing actual type: " + name); return type; }
        static object Field(object value, string name) { var field = value.GetType().GetField(name, InstanceFields); Need(field != null, "Missing actual field: " + name); return field.GetValue(value); }
        static void Set(object value, string name, object input) => value.GetType().GetField(name, InstanceFields).SetValue(value, input);
        static string Name(object value) => (string)Field(value, "name");
        static object Copy(object value) => JsonUtility.FromJson(JsonUtility.ToJson(value), value.GetType());
        static void Scalar(object record, string name, float value) { object input = ((IEnumerable)Field(record, "floats")).Cast<object>().Single(x => Name(x) == name); Set(input, "value", value); }
        static Color ReadColor(object record, string name) { object v = Field(((IEnumerable)Field(record, "colors")).Cast<object>().Single(x => Name(x) == name), "value"); return new Color((float)Field(v, "R"), (float)Field(v, "G"), (float)Field(v, "B"), (float)Field(v, "A")); }
        static void SetColor(object record, string name, Color color) { object v = Field(((IEnumerable)Field(record, "colors")).Cast<object>().Single(x => Name(x) == name), "value"); foreach (var pair in new[] { ("R", color.r), ("G", color.g), ("B", color.b), ("A", color.a) }) Set(v, pair.Item1, pair.Item2); }
        static object Invoke(MethodInfo method, object instance, params object[] args) { Need(method != null, "Missing actual importer method."); try { return method.Invoke(instance, args); } catch (TargetInvocationException e) { throw e.InnerException ?? e; } }
        static SortedDictionary<string, string> Inventory() { string project = Directory.GetParent(Application.dataPath).FullName; var result = new SortedDictionary<string, string>(StringComparer.Ordinal); foreach (string path in Directory.EnumerateFiles(Application.dataPath, "*", SearchOption.AllDirectories).Where(p => new[] { ".mat", ".unity", ".meta" }.Contains(Path.GetExtension(p), StringComparer.OrdinalIgnoreCase))) result.Add(Path.GetRelativePath(project, path).Replace('\\', '/'), HashFile(path)); return result; }
        static bool SameInventory(SortedDictionary<string, string> a, SortedDictionary<string, string> b) => a.Count == b.Count && a.All(x => b.TryGetValue(x.Key, out string hash) && hash == x.Value);
        static string Package(string name, string relative) => Path.Combine(UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Single(x => x.name == name).resolvedPath, relative);
        static string AssetFile(string path) { var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path); return package == null ? Path.GetFullPath(path) : Path.Combine(package.resolvedPath, path.Substring(package.assetPath.Length).TrimStart('/', '\\')); }
        static float F32(byte[] bytes, int lane) => BitConverter.ToSingle(bytes, lane * 4);
        static uint Bits(float value) => unchecked((uint)BitConverter.SingleToInt32Bits(value));
        static bool Equal(Color a, Color b) => Enumerable.Range(0, 4).All(i => Bits(a[i]) == Bits(b[i]));
        static JObject ColorData(Color c) => new JObject { ["rgba"] = new JArray(c.r, c.g, c.b, c.a), ["float32Bits"] = new JArray(Enumerable.Range(0, 4).Select(i => Bits(c[i]).ToString("x8", CultureInfo.InvariantCulture))) };
        static string R(float value) => value.ToString("R", CultureInfo.InvariantCulture);
        static JObject FileProof(string path) => new JObject { ["path"] = Path.GetFullPath(path), ["bytes"] = new FileInfo(path).Length, ["sha256"] = HashFile(path) };
        static void CheckProof(JToken p)
        {
            Need(p != null, "Missing required proof.");string path=p.Value<string>("path");
            Need(File.Exists(path),"Frozen proof is missing: "+path);
            // EFMI aliases are reparse points to deduped buffers. Compare the
            // bytes actually read, not FileInfo's length of the link itself.
            byte[] bytes=File.ReadAllBytes(path);
            Need(bytes.LongLength==p.Value<long>("bytes")&&Hash(bytes)==p.Value<string>("sha256"),"Frozen proof changed: "+path);
        }
        static string HashFile(string path) => Hash(File.ReadAllBytes(path));
        static string Hash(byte[] bytes) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void Write(string path, JObject value) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, value.ToString(Formatting.Indented) + "\n"); }
        static void FreezeBytes(string path, byte[] bytes) { Directory.CreateDirectory(Path.GetDirectoryName(path)); if (File.Exists(path)) Need(File.ReadAllBytes(path).SequenceEqual(bytes), "Frozen original differs: " + path); else File.WriteAllBytes(path, bytes); }
        static void FreezeJson(string path, JObject value) => FreezeBytes(path, new UTF8Encoding(false).GetBytes(value.ToString(Formatting.Indented) + "\n"));
        static void CheckShader(Shader shader) { foreach (var message in ShaderUtil.GetShaderMessages(shader)) Need(message.severity.ToString() != "Error", message.message); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}
