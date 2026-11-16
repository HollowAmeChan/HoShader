using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Disposable typed source transport and finite-simulation probe.
    /// Does not publish a prefab, register a cue, save a scene, or render assets.</summary>
    public static class EndfieldEndministratorEffectProbe
    {
        const string Original = "Assets/EndfieldLocal/Endministrator/Effects/Original";
        static readonly HashSet<string> NativeTypes = new HashSet<string>(StringComparer.Ordinal)
            { "ParticleSystem", "ParticleSystemRenderer", "MeshFilter", "MeshRenderer", "ParticleSystemForceField" };
        static readonly float[] SampleTimes = { 1f, 3f, 6f };
        [Serializable] sealed class Root { public string identity, name; }
        [Serializable] sealed class Node
        {
            public string root, identity, transformIdentity, parentTransformIdentity, name, path;
            public int sourceSiblingIndex, layer;
            public bool active;
            public float[] position, rotation, scale;
        }
        [Serializable] sealed class Pointer { public string path, targetIdentity; public int token; }
        [Serializable] sealed class SourceComponent
        {
            public string identity, root, nodeIdentity, transformIdentity, path, type, scriptClass, serializedTemplate;
            public Pointer[] pointerTokens;
            public string[] enabledModules;
        }
        [Serializable] sealed class Source
        { public string schema, coordinateSpace; public Root[] roots; public Node[] nodes; public SourceComponent[] components; }
        [Serializable] sealed class Identity { public string key, name; }
        [Serializable] sealed class Schedule
        {
            public string root, rootName, componentIdentity, scopeTransformIdentity, relativeTo, source, curveAsset;
            public Identity clipIdentity;
        }
        [Serializable] sealed class Sequence { public string schema; public Schedule[] clipSchedules; }
        [Serializable] sealed class CurveScope { public string rootIdentity, relativeTo, scopeTransformIdentity; }
        [Serializable] sealed class CurveKey { public float time, value; public float[] coefficients; }
        [Serializable] sealed class Channel { public string source; public int lane; public float value; public CurveKey[] keys; }
        [Serializable] sealed class Binding
        {
            public int bindingIndex, classId, dimension;
            public bool pathResolved, targetIdentityResolved;
            public string resolvedPath, pathHash, property, targetIdentity;
            public string[] targetIdentityCandidates;
            public Channel[] channels;
        }
        [Serializable] sealed class Curves
        { public string schema; public Identity clipIdentity; public CurveScope sourceScope; public float duration; public int bindingCount; public Binding[] bindings; }
        [Serializable] sealed class PointerResult
        {
            public string path, targetIdentity, disposition, nativePropertyPath;
            public int nativeInstanceId, globalLookupInstanceId, readbackNativeInstanceId, publicApiInstanceId;
            public bool nativePointerReadbackPassed;
        }
        [Serializable] sealed class ComponentResult
        {
            public string identity, root, path, type, scriptClass, snapshot, sourceTemplateSha256, error, exclusion;
            public bool instantiated, particleMainReadbackPassed, forceFieldReadbackPassed;
            public int nativePropertiesAssigned;
            public string[] absentNativeProperties, unsupportedNativeProperties, enabledSourceModules;
            public List<PointerResult> pointers = new List<PointerResult>();
        }
        [Serializable] sealed class ForceFieldResult
        {
            public string identity, root, path;
            public bool enabled, sourceMainReadbackPassed, vectorFieldBound, externalForcesAssociationEdited;
            public int shape;
            public float startRange, endRange, length, gravityFocus, gravityConstant;
        }
        [Serializable] sealed class CurveResult
        {
            public string root, relativeTo, source, clip, input, inputSha256;
            public int sourceBindings, acceptedBindings, acceptedScalarChannels;
            public List<string> excludedBindings = new List<string>();
        }
        [Serializable] sealed class Sample
        {
            public string root;
            public float seconds, simulationStep = 1f / 60f;
            public int particles, activeSystems, finiteTransformCount, steps;
            public bool finiteParticles, finiteTransforms, renderersDisabled;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-endministrator-native-effect-probe-v1", utc, unityVersion, input, inputSha256, sequence, sequenceSha256, error;
            public string sourcePropertyTransport = "EndfieldNativeSerializedJson.Apply via current SerializedObject/SerializedProperty; no unversioned native JSON overwrite";
            public string boundary = "Disposable source-space typed transport and finite simulation only. All renderers are disabled; mesh/material/vector-field assets can remain explicitly unbound. Source cue delay/lifetime, nested Animator speed/state policy, actor attachment, native trail/post scripts, material curves, original external-force behavior and final rendering are not certified. No cue, prefab, material or saved scene is published.";
            public bool passed, hierarchyReadbackPassed, renderersDisabled, previewSceneClosed, loadedSceneSetupUnchanged;
            public bool nativeSchemaCoverageComplete, curveCoverageComplete, sourceSchemaVersionMigrationVerified, nativeShaderPortVerified, renderParityVerified, viewerRegistered;
            public bool externalForcesAssociationsEdited;
            public int rootCount, nodeCount, particleSystemCount, nativeComponentCount, particleMainReadbacks, forceFieldCount, errorLogCount, nonzeroParticleSamples;
            public List<ComponentResult> components = new List<ComponentResult>();
            public List<ForceFieldResult> forceFields = new List<ForceFieldResult>();
            public List<CurveResult> curves = new List<CurveResult>();
            public List<Sample> samples = new List<Sample>();
            public List<string> runtimeErrors = new List<string>();
        }
        sealed class Track { public Schedule schedule; public Curves curves; public Binding[] accepted; }
        [Serializable] sealed class CurveInput { public int minMaxState; public float scalar; }
        [Serializable] sealed class InitialInput { public CurveInput startLifetime, startSpeed; }
        [Serializable] sealed class ParticleMainInput
        {
            public float lengthInSec, simulationSpeed;
            public bool looping, autoRandomSeed;
            public uint randomSeed;
            public int scalingMode;
            public CurveInput startDelay;
            public InitialInput InitialModule;
        }
        [Serializable] sealed class ForceFieldInput { public int m_Enabled; public ForceFieldParameters m_Parameters; }
        [Serializable] sealed class ForceFieldParameters
        { public int m_Shape; public float m_StartRange, m_EndRange, m_Length, m_GravityFocus; public CurveInput m_GravityCurve; }

        [MenuItem("HoShader/Endfield/Probe Endministrator exact effect sources")]
        public static void Run() { if (!Execute()) throw new InvalidDataException("Endministrator effect source probe failed; inspect its report."); }
        public static void RunBatch() { bool passed = Execute(); if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1); }

        static bool Execute()
        {
            string input = Path.GetFullPath(Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_FX_INPUTS") ?? Original + "/source-reconstruction.json");
            string sequencePath = Path.GetFullPath(Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_FX_SEQUENCE") ?? Path.Combine(Path.GetDirectoryName(input), "sequence-evidence.json"));
            string output = Path.GetFullPath(Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_FX_RESULTS") ?? "TestResults/EndministratorEffects/NativeProbe");
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
            { Debug.LogError("Refusing nonempty Endministrator probe output: " + output); return false; }
            Directory.CreateDirectory(Path.Combine(output, "Snapshots"));
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), unityVersion = Application.unityVersion, input = input, sequence = sequencePath };
            Scene preview = default;
            string beforeScenes = SceneSetup();
            var roots = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var native = new Dictionary<string, Dictionary<string, Object>>(StringComparer.Ordinal);
            void ErrorLog(string message, string stack, LogType type)
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
                report.errorLogCount++;
                if (report.runtimeErrors.Count < 24 && !report.runtimeErrors.Contains(message)) report.runtimeErrors.Add(message);
            }
            Application.logMessageReceived += ErrorLog;
            try
            {
                byte[] inputBytes = File.ReadAllBytes(input), sequenceBytes = File.ReadAllBytes(sequencePath);
                report.inputSha256 = Hash(inputBytes); report.sequenceSha256 = Hash(sequenceBytes);
                var source = JsonUtility.FromJson<Source>(Encoding.UTF8.GetString(inputBytes));
                var sequence = JsonUtility.FromJson<Sequence>(Encoding.UTF8.GetString(sequenceBytes));
                Require(source.schema == "endfield-endministrator-native-effect-sources-v1" && source.roots?.Length == 8 && source.nodes?.Length == 139,
                    "Require the complete exact eight-root / 139-node Endministrator source staging.");
                Require(sequence.schema == "endfield-endministrator-effect-sequence-sources-v1" && sequence.clipSchedules?.Length == 5,
                    "Require all five exact referenced clip schedules; do not schedule the unused P_actor clip.");
                report.rootCount = source.roots.Length; report.nodeCount = source.nodes.Length;
                preview = EditorSceneManager.NewPreviewScene();
                foreach (var root in source.roots) native.Add(root.identity, new Dictionary<string, Object>(StringComparer.Ordinal));
                foreach (var node in source.nodes)
                {
                    var go = new GameObject(node.name) { hideFlags = HideFlags.HideAndDontSave };
                    go.SetActive(false); SceneManager.MoveGameObjectToScene(go, preview);
                    native[node.root].Add(node.identity, go); native[node.root].Add(node.transformIdentity, go.transform);
                    if (node.identity == node.root) roots.Add(node.root, go);
                }
                Require(roots.Count == 8, "Each selected root needs its exact source root GameObject.");
                foreach (var node in source.nodes)
                {
                    var go = (GameObject)native[node.root][node.identity];
                    if (!string.IsNullOrEmpty(node.parentTransformIdentity))
                        go.transform.SetParent((Transform)native[node.root][node.parentTransformIdentity], false);
                    RestoreNode(node, go); if (node.identity == node.root) go.SetActive(false);
                }
                foreach (var node in source.nodes.OrderBy(n => n.sourceSiblingIndex))
                    if (!string.IsNullOrEmpty(node.parentTransformIdentity)) ((GameObject)native[node.root][node.identity]).transform.SetSiblingIndex(node.sourceSiblingIndex);
                report.hierarchyReadbackPassed = source.nodes.All(node => HierarchyMatches(node, native[node.root]));
                Require(report.hierarchyReadbackPassed, "Identity-parented hierarchy/TRS/sibling read-back failed.");
                foreach (var row in source.components.Where(c => c.type == "ParticleSystem"))
                {
                    var ps = ((GameObject)native[row.root][row.nodeIdentity]).AddComponent<ParticleSystem>();
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    native[row.root].Add(row.identity, ps); report.particleSystemCount++;
                }
                foreach (var row in source.components.Where(c => NativeTypes.Contains(c.type) && c.type != "ParticleSystem"))
                {
                    var go = (GameObject)native[row.root][row.nodeIdentity];
                    Object created = row.type == "ParticleSystemRenderer" ? (Object)go.GetComponent<ParticleSystemRenderer>()
                        : row.type == "MeshFilter" ? go.AddComponent<MeshFilter>()
                        : row.type == "MeshRenderer" ? go.AddComponent<MeshRenderer>()
                        : row.type == "ParticleSystemForceField" ? go.AddComponent<ParticleSystemForceField>() : null;
                    Require(created != null, "Cannot create exact native component: " + row.identity);
                    native[row.root].Add(row.identity, created);
                    if (created is Renderer renderer) renderer.enabled = false;
                }
                foreach (var row in source.components)
                {
                    var result = new ComponentResult { identity = row.identity, root = row.root, path = row.path, type = row.type,
                        scriptClass = row.scriptClass, enabledSourceModules = row.enabledModules,
                        sourceTemplateSha256 = Hash(Encoding.UTF8.GetBytes(row.serializedTemplate)) };
                    report.components.Add(result);
                    if (!NativeTypes.Contains(row.type))
                    { result.exclusion = "Not instantiated: native Animator scheduling is probed through exact identity curves; game EffectSetting, trail and post scripts remain source-only."; continue; }
                    report.nativeComponentCount++; result.instantiated = true;
                    Object target = native[row.root][row.identity];
                    try
                    {
                        string payload = row.serializedTemplate;
                        foreach (var pointer in row.pointerTokens ?? Array.Empty<Pointer>())
                        {
                            int id = native[row.root].TryGetValue(pointer.targetIdentity ?? "", out var mapped) ? mapped.GetInstanceID() : 0;
                            payload = payload.Replace("\"instanceID\":" + pointer.token.ToString(CultureInfo.InvariantCulture), "\"instanceID\":" + id.ToString(CultureInfo.InvariantCulture));
                            result.pointers.Add(new PointerResult { path = pointer.path, targetIdentity = pointer.targetIdentity, nativeInstanceId = id,
                                globalLookupInstanceId = id != 0 && EditorUtility.InstanceIDToObject(id) != null ? EditorUtility.InstanceIDToObject(id).GetInstanceID() : 0,
                                disposition = id != 0 ? "exact-source-native-identity" : "unbound-source-asset-or-unmigrated-component; no fallback" });
                        }
                        var transfer = EndfieldNativeSerializedJson.Apply(payload, target);
                        result.nativePropertiesAssigned = transfer.assigned;
                        result.absentNativeProperties = transfer.absent.ToArray(); result.unsupportedNativeProperties = transfer.unsupported.ToArray();
                        Require(transfer.assigned > 0, "No typed native property was transferred.");
                        VerifyInternalPointers(target, result);
                        if (target is ParticleSystem system)
                        { VerifyParticleMain(payload, system); result.particleMainReadbackPassed = true; report.particleMainReadbacks++; }
                        if (target is ParticleSystemForceField force)
                        {
                            VerifyForceField(payload, force); result.forceFieldReadbackPassed = true; report.forceFieldCount++;
                            report.forceFields.Add(new ForceFieldResult { identity = row.identity, root = row.root, path = row.path,
                                enabled = force.enabled, shape = (int)force.shape, startRange = force.startRange, endRange = force.endRange,
                                length = force.length, gravityFocus = force.gravityFocus, gravityConstant = force.gravity.constant,
                                vectorFieldBound = force.vectorField != null, sourceMainReadbackPassed = true, externalForcesAssociationEdited = false });
                        }
                    }
                    catch (Exception error) { result.error = error.ToString(); }
                    finally
                    {
                        if (target is Renderer renderer) renderer.enabled = false;
                        result.snapshot = "Snapshots/" + Safe(row.root + "_" + row.identity) + ".json";
                        File.WriteAllText(Path.Combine(output, result.snapshot), EditorJsonUtility.ToJson(target, true));
                    }
                }
                Require(report.components.All(c => string.IsNullOrEmpty(c.error)), "Typed component migration recorded failures; simulation is withheld.");
                var tracks = new List<Track>();
                foreach (var schedule in sequence.clipSchedules)
                {
                    string curvePath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(input), schedule.curveAsset));
                    Require(curvePath.StartsWith(Path.GetDirectoryName(input) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), "Curve asset escaped the local source directory.");
                    byte[] curveBytes = File.ReadAllBytes(curvePath);
                    var curves = JsonUtility.FromJson<Curves>(Encoding.UTF8.GetString(curveBytes));
                    Require(curves.schema == "endfield-original-effect-curve-channels-v1" && curves.clipIdentity.key == schedule.clipIdentity.key
                        && curves.sourceScope.rootIdentity == schedule.root && curves.sourceScope.relativeTo == schedule.relativeTo
                        && curves.sourceScope.scopeTransformIdentity == schedule.scopeTransformIdentity && curves.bindings.Length == curves.bindingCount,
                        "Scoped curve identity/relative Animator scope differs from its exact schedule.");
                    var result = new CurveResult { root = schedule.rootName, relativeTo = schedule.relativeTo, source = schedule.source,
                        clip = curves.clipIdentity.name, input = curvePath, inputSha256 = Hash(curveBytes), sourceBindings = curves.bindingCount };
                    report.curves.Add(result);
                    var accepted = new List<Binding>();
                    foreach (var binding in curves.bindings)
                    {
                        string label = binding.bindingIndex + ":" + binding.pathHash + ":" + binding.property;
                        if (!binding.pathResolved || !binding.targetIdentityResolved)
                        { result.excludedBindings.Add(label + " [unresolved/ambiguous exact source target]"); continue; }
                        bool transform = binding.classId == 4 && new[] { "m_LocalPosition", "m_LocalRotation", "m_LocalScale", "localEulerAnglesRaw" }.Contains(binding.property);
                        bool activation = binding.classId == 1 && binding.property == "m_IsActive";
                        if (!transform && !activation)
                        { result.excludedBindings.Add(label + " [material/script/custom property not migrated]"); continue; }
                        Require(native[schedule.root].TryGetValue(binding.targetIdentity, out var target)
                            && (transform ? target is Transform : target is GameObject), "Resolved curve target is absent or has a different native class.");
                        Require(binding.channels != null && binding.channels.Length == binding.dimension, "Incomplete scalar channel closure.");
                        accepted.Add(binding); result.acceptedBindings++; result.acceptedScalarChannels += binding.channels.Length;
                    }
                    tracks.Add(new Track { schedule = schedule, curves = curves, accepted = accepted.ToArray() });
                }
                foreach (var root in source.roots)
                {
                    var rest = source.nodes.Where(n => n.root == root.identity).ToArray();
                    var systems = native[root.identity].Values.OfType<ParticleSystem>().ToArray();
                    foreach (float seconds in SampleTimes)
                    {
                        roots[root.identity].SetActive(false);
                        foreach (var node in rest) RestoreNode(node, (GameObject)native[root.identity][node.identity]);
                        roots[root.identity].SetActive(true);
                        foreach (var system in systems) system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                        ApplyTracks(root.identity, 0, tracks, native[root.identity]);
                        var previous = new Dictionary<ParticleSystem, bool>();
                        foreach (var system in systems)
                        {
                            bool active = system.gameObject.activeInHierarchy; previous[system] = active;
                            if (active) { system.Play(false); system.Simulate(0, false, true, false); }
                        }
                        int steps = Mathf.CeilToInt(seconds * 60f);
                        for (int step = 1; step <= steps; step++)
                        {
                            float from = Mathf.Min((step - 1) / 60f, seconds), to = Mathf.Min(step / 60f, seconds);
                            ApplyTracks(root.identity, to, tracks, native[root.identity]);
                            Require(rest.All(n => Finite(((GameObject)native[root.identity][n.identity]).transform)), "A scoped curve produced a nonfinite source transform.");
                            foreach (var system in systems)
                            {
                                bool active = system.gameObject.activeInHierarchy;
                                if (active && !previous[system]) { system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); system.Play(false); system.Simulate(0, false, true, false); }
                                if (!active && previous[system]) system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                                if (active) system.Simulate(to - from, false, false, false);
                                previous[system] = active;
                            }
                        }
                        var sample = new Sample { root = root.name, seconds = seconds, steps = steps, finiteParticles = true,
                            finiteTransforms = rest.All(n => Finite(((GameObject)native[root.identity][n.identity]).transform)), finiteTransformCount = rest.Length,
                            renderersDisabled = native[root.identity].Values.OfType<Renderer>().All(r => !r.enabled) };
                        foreach (var system in systems)
                        {
                            if (!system.gameObject.activeInHierarchy) continue;
                            sample.activeSystems++;
                            var particles = new ParticleSystem.Particle[Math.Max(1, system.main.maxParticles)];
                            int count = system.GetParticles(particles); sample.particles += count;
                            for (int i = 0; i < count; i++) sample.finiteParticles &= Finite(particles[i].position) && Finite(particles[i].velocity);
                        }
                        if (sample.particles > 0) report.nonzeroParticleSamples++;
                        report.samples.Add(sample); roots[root.identity].SetActive(false);
                    }
                }
                report.renderersDisabled = native.Values.SelectMany(map => map.Values).OfType<Renderer>().All(r => !r.enabled);
                report.curveCoverageComplete = report.curves.All(curve => curve.excludedBindings.Count == 0);
                report.nativeSchemaCoverageComplete = report.components.Where(c => c.instantiated).All(c => c.absentNativeProperties.Length == 0 && c.unsupportedNativeProperties.Length == 0);
                Require(report.particleSystemCount == 100 && report.particleMainReadbacks == 100 && report.forceFieldCount == 6 && report.nativeComponentCount == 214,
                    "Native component/read-back counts differ from the exact source closure.");
                Require(report.components.All(c => string.IsNullOrEmpty(c.error)), "Typed component migration recorded failures.");
                Require(report.samples.Count == 24 && report.samples.All(s => s.finiteParticles && s.finiteTransforms && s.renderersDisabled)
                    && report.nonzeroParticleSamples > 0 && report.renderersDisabled, "Finite simulation/disabled-renderer smoke checks failed.");
                Require(report.errorLogCount == 0, "Unity recorded errors during typed source probing.");
                report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); report.passed = false; }
            finally
            {
                Application.logMessageReceived -= ErrorLog;
                if (preview.IsValid() && preview.isLoaded) EditorSceneManager.ClosePreviewScene(preview);
                report.previewSceneClosed = !preview.IsValid() || !preview.isLoaded;
                report.loadedSceneSetupUnchanged = SceneSetup() == beforeScenes;
                report.passed &= report.previewSceneClosed && report.loadedSceneSetupUnchanged;
                File.WriteAllText(Path.Combine(output, "probe-report.json"), JsonUtility.ToJson(report, true));
            }
            if (report.passed) Debug.Log("Endministrator native source probe passed its limited read-back/finite checks: " + output);
            else Debug.LogError("Endministrator native source probe failed: " + report.error + "\n" + output);
            return report.passed;
        }

        static void ApplyTracks(string root, float seconds, IEnumerable<Track> tracks, Dictionary<string, Object> objects)
        {
            foreach (var track in tracks.Where(t => t.schedule.root == root))
                foreach (var binding in track.accepted)
                {
                    float time = Mathf.Clamp(seconds, 0, track.curves.duration);
                    if (binding.classId == 1) { ((GameObject)objects[binding.targetIdentity]).SetActive(Evaluate(binding.channels[0], time) >= .5f); continue; }
                    var values = new float[binding.channels.Length];
                    foreach (var channel in binding.channels) { Require(channel.lane >= 0 && channel.lane < values.Length, "Invalid scalar lane."); values[channel.lane] = Evaluate(channel, time); }
                    var target = (Transform)objects[binding.targetIdentity];
                    if (binding.property == "m_LocalPosition") target.localPosition = Vector(values);
                    else if (binding.property == "m_LocalScale") target.localScale = Vector(values);
                    else if (binding.property == "m_LocalRotation") target.localRotation = new Quaternion(values[0], values[1], values[2], values[3]);
                    else if (binding.property == "localEulerAnglesRaw") target.localEulerAngles = Vector(values);
                }
        }
        static float Evaluate(Channel channel, float time)
        {
            if (channel.source == "constant") return channel.value;
            Require(channel.source == "streamed-cubic" && channel.keys?.Length > 0, "Unsupported or empty scalar source channel.");
            CurveKey key = channel.keys[0];
            foreach (var candidate in channel.keys) { if (candidate.time > time) break; key = candidate; }
            Require(key.coefficients?.Length == 4, "Original cubic coefficients are absent.");
            double dt = Math.Max(0, (double)time - key.time); var c = key.coefficients;
            float value = (float)(((c[0] * dt + c[1]) * dt + c[2]) * dt + c[3]);
            Require(IsFinite(value), "A source scalar evaluated nonfinite."); return value;
        }
        static void RestoreNode(Node node, GameObject go)
        {
            go.transform.localPosition = Vector(node.position); go.transform.localScale = Vector(node.scale);
            go.transform.localRotation = new Quaternion(node.rotation[0], node.rotation[1], node.rotation[2], node.rotation[3]);
            go.layer = node.layer; go.SetActive(node.active);
        }
        static bool HierarchyMatches(Node node, Dictionary<string, Object> objects)
        {
            var go = (GameObject)objects[node.identity]; var t = go.transform;
            Transform parent = string.IsNullOrEmpty(node.parentTransformIdentity) ? null : (Transform)objects[node.parentTransformIdentity];
            return t.parent == parent && (parent == null || t.GetSiblingIndex() == node.sourceSiblingIndex)
                && (t.localPosition - Vector(node.position)).sqrMagnitude < 1e-12f && (t.localScale - Vector(node.scale)).sqrMagnitude < 1e-12f
                && RotationClose(t.localRotation, new Quaternion(node.rotation[0], node.rotation[1], node.rotation[2], node.rotation[3]));
        }
        static void VerifyParticleMain(string source, ParticleSystem system)
        {
            var input = JsonUtility.FromJson<ParticleMainInput>(source); var main = system.main;
            Require(input != null && Close(main.duration, input.lengthInSec) && Close(main.simulationSpeed, input.simulationSpeed)
                && main.loop == input.looping && system.useAutoRandomSeed == input.autoRandomSeed && (int)main.scalingMode == input.scalingMode
                && (input.autoRandomSeed || system.randomSeed == input.randomSeed)
                && (input.startDelay?.minMaxState != 0 || Close(main.startDelay.constant, input.startDelay.scalar))
                && (input.InitialModule?.startLifetime?.minMaxState != 0 || Close(main.startLifetime.constant, input.InitialModule.startLifetime.scalar))
                && (input.InitialModule?.startSpeed?.minMaxState != 0 || Close(main.startSpeed.constant, input.InitialModule.startSpeed.scalar)),
                "Native particle main values failed read-back (duration/speed/loop/scaling/seed/delay/lifetime/startSpeed).");
        }
        static void VerifyInternalPointers(Object target, ComponentResult result)
        {
            var serialized = new SerializedObject(target); serialized.Update();
            foreach (var pointer in result.pointers.Where(p => p.nativeInstanceId != 0))
            {
                pointer.nativePropertyPath = pointer.path.TrimStart('.').Replace("[", ".Array.data[");
                var property = serialized.FindProperty(pointer.nativePropertyPath);
                if (property != null && property.propertyType == SerializedPropertyType.ObjectReference)
                    pointer.readbackNativeInstanceId = property.objectReferenceValue != null ? property.objectReferenceValue.GetInstanceID() : 0;
                if (target is ParticleSystem system)
                {
                    int open = pointer.path.IndexOf('['), close = pointer.path.IndexOf(']');
                    Require(open >= 0 && close > open && int.TryParse(pointer.path.Substring(open + 1, close - open - 1), out _), "Invalid exact native pointer array index.");
                    int index = int.Parse(pointer.path.Substring(open + 1, close - open - 1), CultureInfo.InvariantCulture);
                    Object publicTarget = pointer.path.StartsWith(".ExternalForcesModule.influenceList[", StringComparison.Ordinal)
                        && index < system.externalForces.influenceCount ? system.externalForces.GetInfluence(index)
                        : pointer.path.StartsWith(".SubModule.subEmitters[", StringComparison.Ordinal)
                        && index < system.subEmitters.subEmittersCount ? system.subEmitters.GetSubEmitterSystem(index) : null;
                    pointer.publicApiInstanceId = publicTarget != null ? publicTarget.GetInstanceID() : 0;
                }
                pointer.nativePointerReadbackPassed = pointer.readbackNativeInstanceId == pointer.nativeInstanceId
                    && pointer.publicApiInstanceId == pointer.nativeInstanceId;
                Require(pointer.nativePointerReadbackPassed, "Exact internal component pointer failed SerializedProperty/public API read-back: " + pointer.path);
            }
        }
        static void VerifyForceField(string source, ParticleSystemForceField field)
        {
            var input = JsonUtility.FromJson<ForceFieldInput>(source); var p = input?.m_Parameters;
            Require(p != null && field.enabled == (input.m_Enabled != 0) && (int)field.shape == p.m_Shape
                && Close(field.startRange, p.m_StartRange) && Close(field.endRange, p.m_EndRange) && Close(field.length, p.m_Length)
                && Close(field.gravityFocus, p.m_GravityFocus) && (p.m_GravityCurve?.minMaxState != 0 || Close(field.gravity.constant, p.m_GravityCurve.scalar)),
                "Native ForceField main scalar values failed read-back.");
        }
        static string SceneSetup() => string.Join("|", EditorSceneManager.GetSceneManagerSetup().Select(s => s.path + ":" + s.isLoaded + ":" + s.isActive));
        static bool Finite(Transform value) => Finite(value.localPosition) && Finite(value.localScale) && Finite(value.position)
            && IsFinite(value.localRotation.x) && IsFinite(value.localRotation.y) && IsFinite(value.localRotation.z) && IsFinite(value.localRotation.w);
        static bool Finite(Vector3 value) => IsFinite(value.x) && IsFinite(value.y) && IsFinite(value.z);
        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Close(float a, float b) => Mathf.Abs(a - b) <= Mathf.Max(2e-6f * Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)), 2e-7f);
        static bool RotationClose(Quaternion a, Quaternion b)
        {
            var x = new Vector4(a.x, a.y, a.z, a.w); var y = new Vector4(b.x, b.y, b.z, b.w);
            return Mathf.Min((x - y).sqrMagnitude, (x + y).sqrMagnitude) < 1e-10f;
        }
        static Vector3 Vector(float[] value) { Require(value?.Length >= 3, "Incomplete source vector."); return new Vector3(value[0], value[1], value[2]); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static string Safe(string value) => string.Concat(value.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
        static string Hash(byte[] bytes) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
    }
}
