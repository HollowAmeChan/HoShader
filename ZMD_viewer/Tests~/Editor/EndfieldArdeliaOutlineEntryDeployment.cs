using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP.Universal;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Root-owned typed deployment. Requires explicit prior clean-disk
    /// reopen; no SelectCharacter, activation, sampling, pose repair or asset save.</summary>
    public static class EndfieldArdeliaOutlineEntryDeployment
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string BeforeSHA = "2da0e8af6dcf70c5bfccc9016aef901a013d33bfce63a8e75627df5e2d306b5e";
        const string Output = "TestResults/ArdeliaFurSource/OutlineEntry/Deployment";
        const string ComponentScript = "Packages/com.hoshader.zmd-urp/Runtime/Universal/EndfieldNativeOutlineEntry.cs";
        const string AssetScope = "All existing Assets .mat/.meta/.prefab/.unity/.controller/.overrideController and model sources; non-Texture2D serialized .asset files. Texture2D payload .asset, animation clips, scripts/shaders and Library bytes are outside this preservation assertion. The canonical scene alone may change by one component and its appended camera pointer.";
        static readonly Regex Header = new Regex(@"^--- !u!(\d+) &(-?\d+)( stripped)?\r?$", RegexOptions.Multiline);
        static readonly HashSet<string> SelectedExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".mat", ".meta", ".prefab", ".unity", ".controller", ".overrideController", ".fbx", ".obj", ".gltf", ".glb", ".dae", ".blend" };
        sealed class Doc { internal string id, kind, stripped, text; }

        public static void DeployFromOriginalDisk()
        {
            var report = BaseReport("endfield-ardelia-outline-entry-deployment-v1"); bool saved = false;
            try
            {
                RequireCleanCanonicalScene();
                byte[] original = File.ReadAllBytes(ScenePath); Need(Hash(original) == BeforeSHA, "Canonical before-scene SHA changed; do not save over it.");
                var beforeDocs = Documents(original); Need(beforeDocs.Count == 885, "Expected the original885-object saved scene.");
                report["beforeScene"] = FileProof(ScenePath); report["beforeObjects"] = beforeDocs.Count;
                RequirePassed("TestResults/ArdeliaFurSource/OpaqueOutlinePrefix/Wall88/wall-production-kernel-gpu.json", report, "wallKernelGate");
                RequirePassed("TestResults/ArdeliaFurSource/OutlineEntry/scene-gpu.json", report, "sceneGate", 19);
                RequirePassed("TestResults/ArdeliaFurSource/OutlineEntry/State/state-gpu.json", report, "fixedStateGate");
                ImmutableBytes(Output + "/scene-before.unity.txt", original);
                // The entry name makes the clean original-disk reload explicit.
                // Dirty/transient scenes are rejected above, never overwritten.
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include); Need(viewer != null, "Saved Viewer missing.");
                int selected = viewer.selectedCharacter;
                var actor = viewer.characters.Single(x => x?.definition?.characterId == EndfieldArdeliaNativePreGB.CharacterId);
                Need(actor.root != null && !actor.root.activeSelf, "Deployment requires the inactive saved Ardelia entry.");
                var camera = actor.controls.previewCamera; Need(camera != null && camera.gameObject.scene == scene, "Original per-actor camera missing.");
                Need(!PrefabUtility.IsPartOfPrefabInstance(camera.gameObject), "Camera is a prefab instance: adding a component would also change prefab override records beyond the authorized pointer.");
                Need(camera.GetComponent<EndfieldNativeOutlineEntry>() == null, "Outline-entry component already exists; deployment is not a replacement.");
                var assets = AssetInventory(); Need(Names(assets).Count(x => x.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) == 377, "Expected377 existing materials.");
                ImmutableJson(Output + "/assets-before.json", assets);
                string attempt = Guid.NewGuid().ToString("N");
                var objects = SceneObjects(scene); var before = Serialized(objects); string beforeObjectPath = Output + "/objects-before-" + attempt + ".json";
                ImmutableJson(beforeObjectPath, before); report["beforeObjectSnapshot"] = FileProof(beforeObjectPath);
                var cameraComponents = camera.gameObject.GetComponents<Component>().Select(x => x.GetInstanceID()).ToArray();
                string cameraKey = camera.gameObject.GetInstanceID().ToString();
                var configured = EndfieldArdeliaNativeOutlineEntry.Configure(actor);
                Need(configured != null && configured.gameObject == camera.gameObject && configured.subject == actor.root.transform
                    && configured.sourceDepth == camera.GetComponent<EndfieldNativeRimDepth>() && configured.actors?.Length == 4
                    && configured.actors.Select(x => x.sourceEvent).SequenceEqual(new[] { 90, 91, 92, 93 })
                    && configured.enabled && !configured.previewRasterDepthForDiagnostics && configured.omitSourceEventForDiagnostics == 0, "Typed Configure produced a different six-draw entry contract.");
                Need(viewer.selectedCharacter == selected && !actor.root.activeSelf, "Configure changed selection/activation.");
                var currentObjects = SceneObjects(scene); var current = Serialized(currentObjects);
                var added = Names(current).Except(Names(before)).ToArray(); Need(added.Length == 1 && added[0] == configured.GetInstanceID().ToString(), "Configure added/removed unrelated scene objects.");
                Need(!Names(before).Except(Names(current)).Any(), "Configure deleted an original scene object.");
                Need(camera.gameObject.GetComponents<Component>().Select(x => x.GetInstanceID()).SequenceEqual(cameraComponents.Concat(new[] { configured.GetInstanceID() })), "Only one appended camera component is allowed.");
                foreach (var pair in before)
                {
                    JObject a = (JObject)pair.Value["serialized"].DeepClone(), b = (JObject)current[pair.Key]["serialized"].DeepClone();
                    if (pair.Key == cameraKey) { a.Remove("m_Component"); b.Remove("m_Component"); }
                    Need(JToken.DeepEquals(a, b), "Configure changed an original serialized object/PPtr before save: " + pair.Key + " " + pair.Value["name"]);
                    JObject oldRefs = (JObject)pair.Value["objectReferences"], newRefs = (JObject)current[pair.Key]["objectReferences"];
                    foreach (var reference in oldRefs.Properties()) Need(JToken.DeepEquals(reference.Value, newRefs[reference.Name]), "Configure retargeted an original PPtr: " + pair.Key + "/" + reference.Name);
                    if (pair.Key != cameraKey) Need(JToken.DeepEquals(oldRefs, newRefs), "Configure added an unrelated PPtr: " + pair.Key);
                }
                string configuredObjectPath = Output + "/objects-after-configure-" + attempt + ".json";
                ImmutableJson(configuredObjectPath, current); report["configuredObjectSnapshot"] = FileProof(configuredObjectPath);
                Need(!AssetDifferences(assets).HasValues, "Configure changed existing asset bytes before the scene save.");
                // Prior read-only GPU controls can leave Material caches dirty
                // after restoring their values. Scene saves also flush those
                // caches, materializing unrelated shader defaults. This hidden
                // session owns those controls; keep the audited disk assets.
                var revoked = new JArray();
                foreach (string path in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath))
                {
                    var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (material != null && EditorUtility.IsDirty(material)) { revoked.Add(path); EditorUtility.ClearDirty(material); }
                }
                report["restoredDiagnosticMaterialCachesNotSaved"] = revoked;
                EditorSceneManager.MarkSceneDirty(scene); Need(EditorSceneManager.SaveScene(scene), "Typed canonical scene save failed."); saved = true;
                report["saved"] = true;
                JObject diskAudit = AuditDisk(original, File.ReadAllBytes(ScenePath)); report["diskAudit"] = diskAudit;
                JObject changes = AssetDifferences(assets); report["assetDifferences"] = changes; Need(!changes.HasValues, "An existing scoped asset changed during scene save.");
                report["afterScene"] = FileProof(ScenePath); report["typedComponentFingerprint"] = Fingerprint(configured);
                report["selectedCharacterBefore"] = selected; report["selectedCharacterAfter"] = viewer.selectedCharacter; report["ardeliaActive"] = actor.root.activeSelf;
                report["serializedOriginalObjectsChecked"] = before.Count; report["originalInMemoryPPtrCount"] = before.Properties().Sum(x => ((JObject)x.Value["objectReferences"]).Count);
                report["assetFilesChecked"] = assets.Count; report["assetScope"] = AssetScope;
                report["passed"] = true; Write(Output + "/scene-deployment.json", report);
                VerifySavedFromOriginalDisk();
                report["savedReopenTypedValidationPassed"] = true; Debug.Log("ZMD_ARDELIA_OUTLINE_ENTRY_DEPLOYMENT_PASS objects=885->886");
            }
            catch (Exception error) { report["error"] = error.ToString(); report["passed"] = false; report["savedBeforeFailure"] = saved; throw; }
            finally { Write(Output + "/scene-deployment.json", report); }
        }

        public static void VerifySavedFromOriginalDisk()
        {
            var report = BaseReport("endfield-ardelia-outline-entry-saved-reopen-v1");
            try
            {
                RequireCleanCanonicalScene(); JObject deployment = Read(Output + "/scene-deployment.json");
                Need(deployment.Value<bool>("passed") && deployment.Value<bool>("saved"), "Require a passing strict typed deployment first.");
                Need(HashFile(ScenePath) == deployment["afterScene"].Value<string>("sha256"), "Saved scene changed since deployment.");
                var before = File.ReadAllBytes(Output + "/scene-before.unity.txt"); report["diskAudit"] = AuditDisk(before, File.ReadAllBytes(ScenePath));
                var assets = Read(Output + "/assets-before.json"); var changed = AssetDifferences(assets); report["assetDifferences"] = changed; Need(!changed.HasValues, "Existing scoped assets changed after deployment.");
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include); Need(viewer != null, "Saved Viewer missing.");
                var actor = viewer.characters.Single(x => x?.definition?.characterId == EndfieldArdeliaNativePreGB.CharacterId);
                var component = actor.controls.previewCamera.GetComponent<EndfieldNativeOutlineEntry>();
                Need(component != null && !actor.root.activeSelf && viewer.selectedCharacter == deployment.Value<int>("selectedCharacterBefore"), "Saved actor/selection/component identity differs.");
                EndfieldArdeliaNativeOutlineEntry.Validate(actor);
                JObject fingerprint = Fingerprint(component); Need(JToken.DeepEquals(fingerprint, deployment["typedComponentFingerprint"]), "Reopened typed component field or PPtr fingerprint differs.");
                Need(!scene.isDirty && HashFile(ScenePath) == deployment["afterScene"].Value<string>("sha256"), "Read-only reopen validation dirtied or rewrote the scene.");
                report["typedComponentFingerprint"] = fingerprint; report["scene"] = FileProof(ScenePath); report["passed"] = true;
            }
            catch (Exception error) { report["error"] = error.ToString(); throw; }
            finally { Write(Output + "/saved-reopen-audit.json", report); }
        }

        static JObject BaseReport(string schema) => new JObject { ["schema"] = schema, ["passed"] = false,
            ["scope"] = "Typed Configure and targeted canonical scene persistence only; exactly one camera component/PPtr,885->886. Existing serialized objects/PPtrs and scoped asset bytes are strict preservation gates. Never selects/activates/samples/resets a character, saves assets, renders, or claims saved-reopen GPU/original-frame parity. Dirty loaded scenes are rejected; Root must explicitly reopen the authored disk scene first." };
        static void RequireCleanCanonicalScene()
        {
            Need(Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode, "Require the sole background Viewer in Edit Mode.");
            Need(SceneManager.sceneCount == 1 && SceneManager.GetActiveScene().path == ScenePath && !SceneManager.GetActiveScene().isDirty,
                "Loaded scene has unsaved/transient state or is not the sole canonical scene. Root must explicitly ReopenSaved; this helper will not silently discard or persist runtime poses.");
        }
        static Object[] SceneObjects(Scene scene)
        {
            var objects = new List<Object>();
            foreach (var root in scene.GetRootGameObjects()) foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            { objects.Add(transform.gameObject); foreach (var component in transform.GetComponents<Component>()) { Need(component != null, "Original scene contains a missing-script component."); objects.Add(component); } }
            return objects.ToArray();
        }
        static JObject Serialized(Object[] objects)
        {
            var result = new JObject(); foreach (var item in objects)
            {
                var refs = new JObject(); var so = new SerializedObject(item); var property = so.GetIterator();
                while (property.Next(true)) if (property.propertyType == SerializedPropertyType.ObjectReference) refs[property.propertyPath] = property.objectReferenceInstanceIDValue;
                result[item.GetInstanceID().ToString()] = new JObject { ["name"] = item.name, ["type"] = item.GetType().FullName,
                    ["serialized"] = JObject.Parse(EditorJsonUtility.ToJson(item)), ["objectReferences"] = refs };
            }
            return result;
        }
        static JObject Fingerprint(EndfieldNativeOutlineEntry value)
        {
            string ID(Object x) => x == null ? "null" : GlobalObjectId.GetGlobalObjectIdSlow(x).ToString();
            var actors = new JArray(value.actors.Select(x => new JObject { ["event"] = x.sourceEvent, ["renderer"] = ID(x.renderer), ["material"] = ID(x.material),
                ["slot"] = x.materialSlot, ["vertexProgram"] = x.sourceVertexProgram, ["pixelProgram"] = x.sourcePixelProgram, ["outlineMask"] = ID(x.outlineMask) }));
            return new JObject { ["component"] = ID(value), ["cameraGameObject"] = ID(value.gameObject), ["subject"] = ID(value.subject), ["sourceDepth"] = ID(value.sourceDepth),
                ["wallMesh"] = ID(value.wallMesh), ["wallObjectToSourceFloat32Bits"] = new JArray(Enumerable.Range(0, 16).Select(i => BitConverter.SingleToInt32Bits(value.wallObjectToSource[i]).ToString("x8"))),
                ["enabled"] = value.enabled, ["sourceEvidence"] = value.sourceEvidence, ["actors"] = actors,
                ["previewAdapter"] = value.previewRasterDepthForDiagnostics, ["omittedEvent"] = value.omitSourceEventForDiagnostics };
        }
        static JObject AssetInventory()
        {
            var result = new JObject(); foreach (string path in Directory.GetFiles("Assets", "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            {
                string extension = Path.GetExtension(path); bool selected = SelectedExtensions.Contains(extension);
                if (extension.Equals(".asset", StringComparison.OrdinalIgnoreCase))
                { using (var stream = File.OpenRead(path)) { var header = new byte[Math.Min(8192, (int)Math.Min(stream.Length, 8192))]; stream.Read(header, 0, header.Length); selected = !Regex.IsMatch(Encoding.UTF8.GetString(header), @"(?m)^--- !u!28 &"); } }
                if (selected && !SamePath(path, ScenePath)) result[path.Replace('\\', '/')] = FileProof(path);
            }
            return result;
        }
        static JObject AssetDifferences(JObject before)
        {
            JObject after = AssetInventory(); var changed = new JObject();
            foreach (var item in before.Properties()) if (after[item.Name] == null || !JToken.DeepEquals(item.Value, after[item.Name])) changed[item.Name] = "missing or bytes/hash changed";
            foreach (var item in after.Properties()) if (before[item.Name] == null) changed[item.Name] = "new scoped asset";
            return changed;
        }
        static Dictionary<string, Doc> Documents(byte[] bytes)
        {
            string text = Encoding.UTF8.GetString(bytes); var matches = Header.Matches(text).Cast<Match>().ToArray(); var result = new Dictionary<string, Doc>();
            for (int i = 0; i < matches.Length; i++) { Match m = matches[i]; string id = m.Groups[2].Value; Need(!result.ContainsKey(id), "Duplicate YAML object ID."); result.Add(id, new Doc { id = id, kind = m.Groups[1].Value, stripped = m.Groups[3].Value, text = text.Substring(m.Index, (i + 1 == matches.Length ? text.Length : matches[i + 1].Index) - m.Index) }); }
            return result;
        }
        static JObject AuditDisk(byte[] original, byte[] actual)
        {
            Need(Hash(original) == BeforeSHA, "Before-scene snapshot is not the frozen885-object original."); var before = Documents(original); var after = Documents(actual);
            Need(before.Count == 885 && after.Count == 886 && !before.Keys.Except(after.Keys).Any(), "Require exactly885->886 objects with no deleted identities.");
            string[] added = after.Keys.Except(before.Keys).ToArray(); Need(added.Length == 1 && after[added[0]].kind == "114" && after[added[0]].stripped == "", "Only one full MonoBehaviour document may be added.");
            string componentID = added[0], component = after[componentID].text; string guid = AssetDatabase.AssetPathToGUID(ComponentScript);
            Need(!string.IsNullOrEmpty(guid) && component.Contains("m_Script: {fileID: 11500000, guid: " + guid + ", type: 3}"), "Added document is not the typed OutlineEntry component.");
            Match owner = Regex.Match(component, @"(?m)^  m_GameObject: \{fileID: (-?\d+)\}\r?$"); Need(owner.Success, "Added component has no canonical scene camera PPtr."); string cameraID = owner.Groups[1].Value;
            Need(before.ContainsKey(cameraID) && before[cameraID].kind == "1", "New component owner is not an original camera GameObject.");
            string pointerPattern = @"(?m)^  - component: \{fileID: " + Regex.Escape(componentID) + @"\}\r?\n";
            Need(Regex.Matches(after[cameraID].text, pointerPattern).Count == 1, "Camera must contain exactly one new component pointer.");
            foreach (var item in before)
            {
                string normalized = item.Key == cameraID ? Regex.Replace(after[item.Key].text, pointerPattern, "") : after[item.Key].text;
                Need(item.Value.text == normalized && item.Value.kind == after[item.Key].kind && item.Value.stripped == after[item.Key].stripped,
                    "Existing scene document/PPtr/format changed beyond the authorized camera pointer: fileID=" + item.Key + " class=" + item.Value.kind);
            }
            int beforeHeader = Header.Match(Encoding.UTF8.GetString(original)).Index, afterHeader = Header.Match(Encoding.UTF8.GetString(actual)).Index;
            Need(Encoding.UTF8.GetString(original).Substring(0, beforeHeader) == Encoding.UTF8.GetString(actual).Substring(0, afterHeader), "Scene YAML prelude changed.");
            return new JObject { ["passed"] = true, ["beforeObjects"] = 885, ["afterObjects"] = 886, ["newComponentFileID"] = componentID, ["cameraGameObjectFileID"] = cameraID,
                ["originalDocumentsByteIdenticalExceptOnePointer"] = true, ["originalPPtrOccurrencesChecked"] = before.Values.Sum(x => Regex.Matches(x.text, @"\{fileID:").Count), ["afterSceneSHA256"] = Hash(actual) };
        }
        static void RequirePassed(string path, JObject report, string key, int renders = -1) { JObject value = Read(path); Need(value.Value<bool>("passed") && (renders < 0 || value.Value<int>("renders") == renders), "Production gate failed: " + path); report[key] = FileProof(path); }
        static JObject Read(string path) => JObject.Parse(File.ReadAllText(path));
        static IEnumerable<string> Names(JObject value) => value.Properties().Select(x => x.Name);
        static void Write(string path, JObject data) { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, data.ToString(Formatting.Indented) + "\n"); }
        static void ImmutableBytes(string path, byte[] bytes) { Directory.CreateDirectory(Path.GetDirectoryName(path)); if (File.Exists(path)) Need(File.ReadAllBytes(path).SequenceEqual(bytes), "Existing immutable before snapshot differs: " + path); else File.WriteAllBytes(path, bytes); }
        static void ImmutableJson(string path, JObject value) => ImmutableBytes(path, Encoding.UTF8.GetBytes(value.ToString(Formatting.Indented) + "\n"));
        static JObject FileProof(string path) => new JObject { ["path"] = Path.GetFullPath(path), ["bytes"] = new FileInfo(path).Length, ["sha256"] = HashFile(path) };
        static bool SamePath(string a, string b) => string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        static string HashFile(string path) { using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
