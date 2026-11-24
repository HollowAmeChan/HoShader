using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Runs only in a scene already opened by the single original-project
    /// harness. No scene open/save, complete successful Configure, camera render
    /// or GPU readback is performed. Newly copied renderer assets are retained.</summary>
    public static class EndfieldAkekuriOutlineRollbackChecks
    {
        const string Output = "TestResults/AkekuriFurNative/";
        const string OrderedPath = "Assets/EndfieldPreview/Viewer/AkekuriRenderer.asset";
        const string DefaultPath = "Assets/EndfieldPreview/PreviewRenderer.asset";
        const string HairLayer = "Endfield Akekuri Late Hair";
        const string ProbeName = "_EndfieldRollbackProbeOnly";
        static readonly string[] Passes = { "CharacterOutline", "SRPDefaultUnlit", "EndfieldLateHairOutline" };
        static readonly string[] Checkpoints = { "after-native-publication", "after-early-off", "after-late-route", "after-material-state", "after-postconditions" };
        const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
        const BindingFlags PublicStatic = BindingFlags.Static | BindingFlags.Public;
        const BindingFlags PublicInstance = BindingFlags.Instance | BindingFlags.Public;

        sealed class InjectedFailure : Exception
        { public InjectedFailure(string checkpoint) : base("Expected Outline rollback fault: " + checkpoint) { } }
        sealed class Context
        {
            public EndfieldViewerCharacter entry;
            public GameObject actor;
            public Camera camera;
            public UniversalAdditionalCameraData cameraData;
            public SkinnedMeshRenderer hair;
            public Material material;
            public EndfieldCharacterOverlay overlay;
            public UniversalRenderPipelineAsset pipeline;
            public Type installer, snapshotType;
            public MethodInfo preflight, rollback, core, lateHelper;
        }
        [Serializable] sealed class State
        {
            public int cameraMask, rendererIndex, hairLayer;
            public bool early, orderedExists, globalProbeEmpty, slotProbeEmpty;
            public float nativeAlpha, nativeOutline, globalProbeValue, slotProbeValue;
            public string earlyEvidence, lateRenderer, lateEvidence;
            public int lateSlot, lateIndex;
            public bool[] materialPasses;
            public string[] rendererList, layers, materialValues, prefabOverrides, objectDirty;
            public string overlaySerialized, cameraSerialized, additionalCameraSerialized;
            public int[] orderedMasks, normalMasks;
        }
        [Serializable] sealed class Row
        {
            public string checkpoint, exception, beforeSHA256, afterSHA256, normalizedAfterSHA256;
            public bool checkpointReached, rollbackStateRestored, orderedExistedBefore, orderedExistsAfter;
            public bool retainedNewAsset, retainedUnregistered, retainedBaselineMasks, passed;
            public string[] differingFields;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-akekuri-outline-rollback-checks-v1", mode, scope, productionSourceSHA256;
            public bool passed, illegalInputPassed, fullNativeConfigureSucceeded, cameraRenderRequested;
            public bool newAssetRetentionExercised;
            public bool orderedAssetExistedAtStart, orderedAssetExistsAtEnd;
            public string[] retainedAssets;
            public List<Row> rows = new List<Row>();
        }

        /// <summary>Transaction-only unit behaviour. Uses the actual private
        /// snapshot and existing scheduler helper, with controlled mutations;
        /// does not call valid-input Configure or its native dependencies.</summary>
        public static void RunLoadedScene() => Run(false);

        /// <summary>Use only when Root has prepared all Configure dependencies.
        /// Calls the actual private ConfigureCore, always throwing at each of
        /// its five checkpoints. A successful configuration must never return.</summary>
        public static void RunCoreFaultsLoadedScene() => Run(true);

        static void Run(bool actualCore)
        {
            Need(Path.GetFullPath(Application.dataPath).TrimEnd('/', '\\').Equals(
                Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject/Assets").TrimEnd('/', '\\'),
                StringComparison.OrdinalIgnoreCase), "Run only in the original Viewer project.");
            Need(!Application.isPlaying, "Run the synchronous migration unit checks outside Play Mode/rendering.");
            Context c = LoadedContext();
            var report = new Report {
                mode = actualCore ? "ACTUAL_CORE_FORCED_FAILURES" : "TRANSACTION_ONLY_CONTROLLED_MUTATIONS",
                scope = actualCore
                    ? "Actual ConfigureCore attempts with five forced checkpoint failures. Each inner rollback is inspected before any emergency repair. Never returns a successful native configuration; no camera draw or save. This does not prove successful deployment, native rendering or aggregate PreDepth telemetry."
                    : "Private snapshot/preflight and existing late scheduler helper with deliberately controlled unit mutations. No valid-input Configure/native dependency publication, successful native configuration, camera draw or save. This verifies rollback fields and retained-file semantics only; it is not complete Configure or native consumer acceptance.",
                productionSourceSHA256 = HashFile("D:/Unity_Fork/HoShader/ZMD_viewer/Editor/EndfieldAkekuriCapturedOutline.cs"),
                orderedAssetExistedAtStart = File.Exists(OrderedPath)
            };
            try
            {
                var beforeIllegal = Capture(c);
                try
                {
                    c.installer.GetMethod("Configure", PublicStatic).Invoke(null, new object[] { null, "entry-guard-only" });
                    throw new InvalidDataException("Null entry was unexpectedly accepted.");
                }
                catch (TargetInvocationException e) when (e.InnerException is InvalidDataException)
                { report.illegalInputPassed = Diff(beforeIllegal, Capture(c)).Length == 0; }
                Need(report.illegalInputPassed, "Illegal-input rejection changed the existing configuration.");
                string capture = actualCore ? CaptureDirectory() : null;
                foreach (string checkpoint in Checkpoints) Check(checkpoint, capture);
                report.passed = report.rows.Count == 5 && report.rows.TrueForAll(r => r.passed) && report.illegalInputPassed;
                Need(report.passed, "Outline transaction rollback checks did not pass.");
                Debug.Log($"ZMD_AKEKURI_OUTLINE_ROLLBACK passed={report.passed} mode={report.mode} checkpoints={report.rows.Count} retentionExercised={report.newAssetRetentionExercised}; no render/save/successful Configure.");
            }
            finally
            {
                report.orderedAssetExistsAtEnd = File.Exists(OrderedPath);
                report.retainedAssets = !report.orderedAssetExistedAtStart && report.orderedAssetExistsAtEnd
                    ? new[] { OrderedPath } : Array.Empty<string>();
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + (actualCore ? "outline-core-rollback-checks.json" : "outline-transaction-unit-checks.json"), JsonUtility.ToJson(report, true));
            }

            void Check(string checkpoint, string capture)
            {
                State before = Capture(c);
                object safety = Snapshot(c);
                bool reached = false, innerRollbackInspected = false;
                Exception failure = null;
                var row = new Row { checkpoint = checkpoint, beforeSHA256 = Hash(before), orderedExistedBefore = before.orderedExists };
                report.rows.Add(row);
                try
                {
                    if (actualCore)
                    {
                        Action<string> inject = step => { if (step == checkpoint) { reached = true; throw new InjectedFailure(step); } };
                        try
                        {
                            c.core.Invoke(null, new object[] { c.entry, capture, inject });
                            report.fullNativeConfigureSucceeded = true;
                            throw new InvalidDataException("ConfigureCore returned instead of executing its requested failure checkpoint.");
                        }
                        catch (TargetInvocationException e) { failure = e.InnerException; }
                    }
                    else
                    {
                        try { MutateUnitStage(c, before, checkpoint); reached = true; throw new InjectedFailure(checkpoint); }
                        catch (Exception e) { failure = e; }
                        Exception[] errors = Rollback(c, safety);
                        Need(errors.Length == 0, "Controlled snapshot rollback failed: " + string.Join(" | ", errors.Select(e => e.Message)));
                    }
                    row.checkpointReached = reached;
                    row.exception = failure?.GetType().FullName + ": " + failure?.Message;
                    State after = Capture(c);
                    row.afterSHA256 = Hash(after);
                    row.orderedExistsAfter = after.orderedExists;
                    bool created = !before.orderedExists && after.orderedExists;
                    row.retainedNewAsset = created && (actualCore
                        ? failure?.Data.Contains("EndfieldRetainedRendererAsset") == true
                        : (bool)c.snapshotType.GetProperty("RetainedNewRendererAsset", PublicInstance).GetValue(safety));
                    row.retainedUnregistered = !created || !after.rendererList.Contains(Key(AssetDatabase.LoadMainAssetAtPath(OrderedPath)));
                    row.retainedBaselineMasks = !created || after.orderedMasks.SequenceEqual(before.normalMasks);
                    // A deliberately retained, unregistered new asset is the
                    // sole allowed persistent delta. Do not conceal a changed
                    // preexisting renderer or another configuration field.
                    State comparable = JsonUtility.FromJson<State>(JsonUtility.ToJson(after));
                    if (created && row.retainedNewAsset && row.retainedUnregistered && row.retainedBaselineMasks)
                    { comparable.orderedExists = before.orderedExists; comparable.orderedMasks = before.orderedMasks; }
                    row.differingFields = Diff(before, comparable);
                    row.normalizedAfterSHA256 = Hash(comparable);
                    row.rollbackStateRestored = row.differingFields.Length == 0;
                    row.passed = reached && failure is InjectedFailure && row.rollbackStateRestored
                        && (!created || row.retainedNewAsset && row.retainedUnregistered && row.retainedBaselineMasks);
                    innerRollbackInspected = true;
                    report.newAssetRetentionExercised |= row.retainedNewAsset;
                    Need(row.passed, "Rollback checkpoint " + checkpoint + " failed: " + row.exception
                        + "; changed=" + string.Join(",", row.differingFields));
                }
                finally
                {
                    // Safety restoration cannot turn a failed inner rollback
                    // into a passing result. Its state was already inspected.
                    if (!innerRollbackInspected || !row.passed)
                    {
                        var emergency = Rollback(c, safety);
                        if (emergency.Length != 0) Debug.LogError("Emergency rollback also failed: " + string.Join(" | ", emergency.Select(e => e.Message)));
                    }
                }
            }
        }

        static Context LoadedContext()
        {
            var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
            Need(viewer?.Character?.definition?.characterId == "chr_0019_karin" && viewer.Character.root != null
                && viewer.Character.root.activeInHierarchy, "Root must select the existing Akekuri in the already-loaded original scene first.");
            var c = new Context { entry = viewer.Character, actor = viewer.Character.root, camera = viewer.Character.controls.previewCamera };
            Need(c.camera != null, "The selected Akekuri camera is missing.");
            c.cameraData = c.camera.GetComponent<UniversalAdditionalCameraData>();
            c.hair = c.actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r => r.name == "S_actor_karin_hair_01_lod0");
            Need(c.hair.sharedMesh?.subMeshCount == 1 && c.hair.sharedMaterials.Length == 2, "Require the existing one-submesh/two-slot Hair renderer.");
            c.material = c.hair.sharedMaterials[1]; c.overlay = c.camera.GetComponent<EndfieldCharacterOverlay>();
            c.pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            Need(c.cameraData != null && c.material != null && c.overlay?.subject == c.actor.transform && c.pipeline != null, "Prepare the existing camera, Overlay and pipeline before this unit check.");
            c.installer = Find("HoShader.ZMD.Viewer.Editor.EndfieldAkekuriCapturedOutline");
            c.snapshotType = c.installer.GetNestedType("MigrationSnapshot", BindingFlags.NonPublic);
            c.preflight = c.snapshotType?.GetMethod("Preflight", PublicStatic); c.rollback = c.snapshotType?.GetMethod("Rollback", PublicInstance);
            c.core = c.installer.GetMethod("ConfigureCore", PrivateStatic);
            c.lateHelper = Find("HoShader.ZMD.Viewer.Editor.EndfieldLaevatainSceneSetup").GetMethod("ConfigureLateHairRenderer", PrivateStatic);
            Need(c.preflight != null && c.rollback != null && c.core != null && c.lateHelper != null, "Apply and compile the reviewed transaction source first.");
            return c;
        }

        static object Snapshot(Context c) => c.preflight.Invoke(null, new object[] { c.actor, c.camera, c.hair, c.material, c.overlay });
        static Exception[] Rollback(Context c, object snapshot) => ((System.Collections.IEnumerable)c.rollback.Invoke(snapshot, null)).Cast<Exception>().ToArray();
        static void MutateUnitStage(Context c, State before, string checkpoint)
        {
            int stage = Array.IndexOf(Checkpoints, checkpoint);
            var probe = new MaterialPropertyBlock(); c.hair.GetPropertyBlock(probe, 1);
            probe.SetFloat(ProbeName, before.slotProbeValue + .125f); c.hair.SetPropertyBlock(probe, 1);
            if (stage == 0) return;
            c.overlay.SetEarlyPreDepthContract(false, "Controlled rollback unit; no native acceptance.");
            if (stage == 1) return;
            c.lateHelper.Invoke(null, new object[] { c.camera, c.hair, 1, c.overlay, OrderedPath, HairLayer,
                "Controlled transaction-only rollback test; no native Outline acceptance." });
            if (stage == 2) return;
            // Invert every snapshotted material field even when the baseline
            // already has the same values as a successful configuration.
            c.material.SetFloat("_LateHairOutlineNativeAlpha", before.nativeAlpha + .25f);
            c.material.SetFloat("_OutlineNative", before.nativeOutline == 1f ? 0f : 1f);
            for (int i = 0; i < Passes.Length; i++) c.material.SetShaderPassEnabled(Passes[i], !before.materialPasses[i]);
            EditorUtility.SetDirty(c.material);
            if (stage == 3) return;
            var ordered = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(OrderedPath);
            int index = Array.FindIndex(c.pipeline.rendererDataList.ToArray(), value => value == ordered);
            int layer = 1 << c.hair.gameObject.layer;
            Need(ordered != null && index >= 0 && new SerializedObject(c.cameraData).FindProperty("m_RendererIndex").intValue == index
                && (ordered.transparentLayerMask.value & layer) == 0 && (ordered.opaqueLayerMask.value & layer) != 0
                && (ordered.prepassLayerMask.value & layer) != 0, "The controlled logical late-route postcondition failed.");
        }

        static State Capture(Context c)
        {
            var overlay = new SerializedObject(c.overlay);
            var list = new SerializedObject(c.pipeline).FindProperty("m_RendererDataList");
            var tag = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").First();
            var layers = new SerializedObject(tag).FindProperty("layers");
            var ordered = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(OrderedPath);
            var normal = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(DefaultPath);
            var common = new MaterialPropertyBlock(); var slot = new MaterialPropertyBlock();
            c.hair.GetPropertyBlock(common); c.hair.GetPropertyBlock(slot, 1);
            return new State {
                cameraMask = c.camera.cullingMask, rendererIndex = new SerializedObject(c.cameraData).FindProperty("m_RendererIndex").intValue,
                hairLayer = c.hair.gameObject.layer, early = overlay.FindProperty("publishEarlyPreDepth").boolValue,
                earlyEvidence = overlay.FindProperty("earlyPreDepthEvidence").stringValue,
                lateRenderer = Key(overlay.FindProperty("lateHairRenderer").objectReferenceValue),
                lateSlot = overlay.FindProperty("lateHairMaterialSlot").intValue, lateIndex = overlay.FindProperty("lateHairRendererIndex").intValue,
                lateEvidence = overlay.FindProperty("lateHairEvidence").stringValue,
                nativeAlpha = c.material.GetFloat("_LateHairOutlineNativeAlpha"), nativeOutline = c.material.GetFloat("_OutlineNative"),
                materialPasses = Passes.Select(c.material.GetShaderPassEnabled).ToArray(),
                materialValues = MaterialValues(c.material), overlaySerialized = EditorJsonUtility.ToJson(c.overlay),
                cameraSerialized = EditorJsonUtility.ToJson(c.camera), additionalCameraSerialized = EditorJsonUtility.ToJson(c.cameraData),
                rendererList = Enumerable.Range(0, list.arraySize).Select(i => Key(list.GetArrayElementAtIndex(i).objectReferenceValue)).ToArray(),
                layers = Enumerable.Range(0, layers.arraySize).Select(i => layers.GetArrayElementAtIndex(i).stringValue).ToArray(),
                orderedExists = File.Exists(OrderedPath), orderedMasks = Masks(ordered), normalMasks = Masks(normal),
                globalProbeEmpty = common.isEmpty, globalProbeValue = common.GetFloat(ProbeName), slotProbeEmpty = slot.isEmpty, slotProbeValue = slot.GetFloat(ProbeName),
                prefabOverrides = PrefabValues(c), objectDirty = new Object[] { c.camera, c.cameraData, c.hair.gameObject, c.material, c.overlay, c.pipeline, tag }
                    .Select(value => Key(value) + ":" + EditorUtility.IsDirty(value)).ToArray()
            };
        }

        static string[] MaterialValues(Material material)
        {
            var values = new List<string> { "queue=" + material.rawRenderQueue, "shader=" + Key(material.shader),
                "keywords=" + string.Join(",", material.shaderKeywords.OrderBy(k => k)), "instancing=" + material.enableInstancing,
                "GI=" + (int)material.globalIlluminationFlags, "doubleGI=" + material.doubleSidedGI };
            var shader = material.shader;
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                string name = shader.GetPropertyName(i);
                switch (shader.GetPropertyType(i))
                {
                    case ShaderPropertyType.Color: values.Add(name + "=" + Bits(material.GetColor(name))); break;
                    case ShaderPropertyType.Vector: values.Add(name + "=" + Bits(material.GetVector(name))); break;
                    case ShaderPropertyType.Texture:
                        Vector2 scale = material.GetTextureScale(name), offset = material.GetTextureOffset(name);
                        values.Add(name + "=" + Key(material.GetTexture(name)) + ":" + Bits(new Vector4(scale.x, scale.y, offset.x, offset.y))); break;
                    case ShaderPropertyType.Int: values.Add(name + "=" + material.GetInteger(name)); break;
                    default: values.Add(name + "=" + BitConverter.SingleToInt32Bits(material.GetFloat(name))); break;
                }
            }
            return values.ToArray();
        }
        static string[] PrefabValues(Context c) => new[] { c.camera.gameObject, c.hair.gameObject, c.overlay.gameObject }
            .Select(PrefabUtility.GetOutermostPrefabInstanceRoot).Where(root => root != null).Distinct()
            .SelectMany(root => (PrefabUtility.GetPropertyModifications(root) ?? Array.Empty<PropertyModification>())
                .Select(p => Key(root) + ":" + Key(p.target) + ":" + p.propertyPath + ":" + p.value + ":" + Key(p.objectReference)))
            .OrderBy(value => value, StringComparer.Ordinal).ToArray();
        static string Bits(Vector4 value) => string.Join(",", Enumerable.Range(0, 4).Select(i => BitConverter.SingleToInt32Bits(value[i])));
        static int[] Masks(UniversalRendererData value) => value == null ? Array.Empty<int>() : new[] { value.prepassLayerMask.value, value.opaqueLayerMask.value, value.transparentLayerMask.value };
        static string[] Diff(State before, State after) => typeof(State).GetFields(BindingFlags.Instance | BindingFlags.Public)
            .Where(field => !Equal(field.GetValue(before), field.GetValue(after))).Select(field => field.Name).ToArray();
        static bool Equal(object a, object b)
        {
            if (a is Array aa && b is Array bb) return aa.Cast<object>().SequenceEqual(bb.Cast<object>());
            return Equals(a, b);
        }
        static string Key(Object value)
        {
            if (value == null) return "null";
            string path = AssetDatabase.GetAssetPath(value);
            return value.GetType().FullName + ":" + (string.IsNullOrEmpty(path) ? value.GetInstanceID().ToString() : AssetDatabase.AssetPathToGUID(path) + ":" + value.name);
        }
        static Type Find(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(name)).First(t => t != null);
        static string CaptureDirectory()
        {
            string path = Environment.GetEnvironmentVariable("ENDFIELD_AKEKURI_CAPTURE");
            if (string.IsNullOrWhiteSpace(path)) path = Directory.GetDirectories("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI", "FrameAnalysis-2026-11-16-031607-*").Single();
            Need(File.Exists(Path.Combine(path, "log.txt")), "Require the existing Akekuri capture2 directory."); return path;
        }
        static string Hash(State value) { using var sha = SHA256.Create(); return Hex(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(value)))); }
        static string HashFile(string path) { using var sha = SHA256.Create(); return Hex(sha.ComputeHash(File.ReadAllBytes(path))); }
        static string Hex(byte[] value) => BitConverter.ToString(value).Replace("-", "").ToLowerInvariant();
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}
