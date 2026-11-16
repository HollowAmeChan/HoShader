using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests
{
    // A disposable source-space probe, never a substitute for a validated VFX
    // prefab. In particular it cannot draw HGRP materials with a default shader.
    public static class EndfieldSeraphEffectProbe
    {
        [Serializable] sealed class Root { public string identity, name; }
        [Serializable] sealed class Node
        {
            public string root, identity, transformIdentity, name, path;
            public bool active;
            public float[] position, rotation, scale;
        }
        [Serializable] sealed class Pointer
        {
            public string path, targetIdentity, sourcePathId;
            public int token, sourceFileId;
        }
        [Serializable] sealed class ComponentInput
        {
            public string identity, root, path, type, scriptClass, serializedTemplate;
            public bool nativeProbeSupported;
            public string[] enabledModules;
            public Pointer[] pointerTokens;
        }
        [Serializable] sealed class Document
        {
            public string schema, rawClipAsset, coordinateSpace;
            public Root[] roots;
            public Node[] nodes;
            public ComponentInput[] components;
            public float[] sampleTimes;
        }
        [Serializable] sealed class CurveKey
        {
            public float time, value, inTangent, outTangent;
            public bool inTangentIsStep;
        }
        [Serializable] sealed class CurveChannel
        {
            public string source;
            public int channel, lane;
            public float value;
            public CurveKey[] keys;
        }
        [Serializable] sealed class CurveBinding
        {
            public bool pathResolved;
            public string resolvedPath, pathHash, property;
            public int classId, bindingIndex, dimension;
            public CurveChannel[] channels;
        }
        [Serializable] sealed class CurveDocument
        {
            public string schema;
            public float duration, sampleRate;
            public int bindingCount, channelCount;
            public CurveBinding[] bindings;
        }
        [Serializable] sealed class ComponentResult
        {
            public string identity, root, path, type, snapshot, sourceTemplateSha256;
            public string serializerRoot;
            public int nativePropertiesAssigned;
            public string[] absentNativeProperties, unsupportedNativeProperties;
            public string error;
            public string[] enabledSourceModules, unresolvedPointers;
        }
        [Serializable] sealed class Sample
        {
            public string root;
            public float time;
            public int activeParticles, activeSystems;
            public bool finitePositions;
        }
        [Serializable] sealed class ClipResult
        {
            public string root;
            public int transformAndActivationCurves;
            public string[] excludedBindings;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-fx-native-source-probe-v1";
            public string input, inputSha256, exactCurveInput, exactCurveInputSha256, unityVersion, coordinateSpace, boundary;
            public bool sourceSchemaVersionMigrationVerified, nativeShaderPortVerified, renderParityVerified;
            public bool nativeClassEnvelopeUsed;
            public string sourcePropertyTransport;
            public int rootCount, nodeCount, particleSystemCount;
            public List<ComponentResult> components = new List<ComponentResult>();
            public List<ClipResult> clips = new List<ClipResult>();
            public List<Sample> samples = new List<Sample>();
        }

        [MenuItem("HoShader/Endfield/Probe Seraph effect source migration")]
        public static void Run()
        {
            string input = Environment.GetEnvironmentVariable("ENDFIELD_FX_INPUTS")
                ?? "Assets/EndfieldLocal/Seraph/Effects/Original/source-reconstruction.json";
            string output = Environment.GetEnvironmentVariable("ENDFIELD_FX_RESULTS")
                ?? Path.Combine("..", "..", "Results", "SeraphEffectProbe");
            output = Path.GetFullPath(output);
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                throw new IOException("Use a new empty effect probe output directory.");
            var document = JsonUtility.FromJson<Document>(File.ReadAllText(input));
            if (document.schema != "endfield-fx-native-reconstruction-inputs-v1")
                throw new InvalidDataException("Unexpected effect reconstruction input schema.");
            if (document.roots == null || document.roots.Length != 4 || document.nodes == null || document.nodes.Length != 111)
                throw new InvalidDataException("This probe expects the exact audited four-root source hierarchy.");
            string curveInput = Environment.GetEnvironmentVariable("ENDFIELD_FX_CURVES")
                ?? "Assets/EndfieldLocal/Seraph/Effects/Original/exact-curve-channels.json";
            var curveDocument = JsonUtility.FromJson<CurveDocument>(File.ReadAllText(curveInput));
            if (curveDocument.schema != "endfield-original-effect-curve-channels-v1"
                || curveDocument.bindingCount != 204 || curveDocument.channelCount != 260
                || curveDocument.bindings == null || curveDocument.bindings.Length != 204)
                throw new InvalidDataException("Require the complete exact 204-binding/260-channel original effect curve export.");
            Directory.CreateDirectory(output);
            Directory.CreateDirectory(Path.Combine(output, "Snapshots"));
            var report = new Report
            {
                input = Path.GetFullPath(input), inputSha256 = Hash(File.ReadAllBytes(input)),
                exactCurveInput = Path.GetFullPath(curveInput), exactCurveInputSha256 = Hash(File.ReadAllBytes(curveInput)),
                unityVersion = Application.unityVersion, coordinateSpace = document.coordinateSpace,
                nativeClassEnvelopeUsed = false,
                sourcePropertyTransport = "SerializedObject/SerializedProperty; no unversioned native JSON overwrite",
                rootCount = document.roots.Length, nodeCount = document.nodes.Length,
                boundary = "Disposable original-source-space hierarchy. Native serializer snapshots require independent field comparison. "
                    + "All renderers are disabled: original HGRP material and post-process ports, unknown paths and actor attachment basis remain unverified."
            };
            var objects = new Dictionary<string, Object>(StringComparer.Ordinal);
            var nodes = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var sourceRoots = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var clips = new List<AnimationClip>();
            try
            {
                foreach (var root in document.roots)
                {
                    var go = new GameObject(root.name) { hideFlags = HideFlags.HideAndDontSave };
                    go.SetActive(false);
                    sourceRoots.Add(root.identity, go);
                }
                foreach (var n in document.nodes.OrderBy(n => n.path.Count(c => c == '/')).ThenBy(n => n.path.Length))
                {
                    var root = sourceRoots[n.root];
                    var go = string.IsNullOrEmpty(n.path) ? root : new GameObject(n.name) { hideFlags = HideFlags.HideAndDontSave };
                    if (!string.IsNullOrEmpty(n.path))
                    {
                        int slash = n.path.LastIndexOf('/');
                        string parentPath = slash < 0 ? "" : n.path.Substring(0, slash);
                        go.transform.SetParent(nodes[n.root + "|" + parentPath].transform, false);
                    }
                    go.transform.localPosition = Vector(n.position);
                    go.transform.localRotation = new Quaternion(n.rotation[0], n.rotation[1], n.rotation[2], n.rotation[3]);
                    go.transform.localScale = Vector(n.scale);
                    if (!string.IsNullOrEmpty(n.path)) go.SetActive(n.active);
                    nodes.Add(n.root + "|" + n.path, go);
                    objects.Add(n.identity, go);
                    objects.Add(n.transformIdentity, go.transform);
                }
                // ParticleSystem automatically creates its renderer, so create
                // systems first and map original renderer identities afterward.
                foreach (var c in document.components.Where(c => c.type == "ParticleSystem"))
                {
                    var ps = nodes[c.root + "|" + c.path].AddComponent<ParticleSystem>();
                    ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                    objects.Add(c.identity, ps);
                    report.particleSystemCount++;
                }
                foreach (var c in document.components.Where(c => c.nativeProbeSupported && c.type != "ParticleSystem"))
                {
                    var go = nodes[c.root + "|" + c.path];
                    Object component = c.type == "ParticleSystemRenderer" ? (Object)go.GetComponent<ParticleSystemRenderer>()
                        : c.type == "MeshRenderer" ? go.AddComponent<MeshRenderer>()
                        : c.type == "MeshFilter" ? go.AddComponent<MeshFilter>() : null;
                    if (component == null) throw new InvalidDataException("Cannot create native source component " + c.identity);
                    objects.Add(c.identity, component);
                }
                foreach (var c in document.components.Where(c => c.nativeProbeSupported))
                {
                    var result = new ComponentResult
                    {
                        identity = c.identity, root = c.root, path = c.path, type = c.type,
                        enabledSourceModules = c.enabledModules, sourceTemplateSha256 = Hash(System.Text.Encoding.UTF8.GetBytes(c.serializedTemplate))
                    };
                    report.components.Add(result);
                    try
                    {
                        var unresolved = new List<string>();
                        string payload = c.serializedTemplate;
                        foreach (var p in c.pointerTokens)
                        {
                            int instanceId = objects.TryGetValue(p.targetIdentity ?? "", out var target) ? target.GetInstanceID() : 0;
                            payload = payload.Replace("\"instanceID\":" + p.token.ToString(CultureInfo.InvariantCulture),
                                "\"instanceID\":" + instanceId.ToString(CultureInfo.InvariantCulture));
                            if (instanceId == 0) unresolved.Add(p.path + " -> " + p.targetIdentity);
                        }
                        result.unresolvedPointers = unresolved.ToArray();
                        var transfer = EndfieldNativeSerializedJson.Apply(payload, objects[c.identity]);
                        result.nativePropertiesAssigned = transfer.assigned;
                        result.absentNativeProperties = transfer.absent.ToArray();
                        result.unsupportedNativeProperties = transfer.unsupported.ToArray();
                        result.serializerRoot = c.type;
                        string filename = Safe(c.identity) + ".json";
                        result.snapshot = "Snapshots/" + filename;
                        File.WriteAllText(Path.Combine(output, result.snapshot), EditorJsonUtility.ToJson(objects[c.identity], true));
                        if (objects[c.identity] is ParticleSystem imported)
                            VerifyParticleMain(payload, imported);
                    }
                    catch (Exception error) { result.error = error.ToString(); }
                    finally { if (objects[c.identity] is Renderer renderer) renderer.enabled = false; }
                }
                foreach (var root in document.roots)
                {
                    var clone = new AnimationClip { name = root.name + "_source_transform_probe", frameRate = curveDocument.sampleRate };
                    clips.Add(clone);
                    var excluded = new List<string>();
                    int accepted = 0;
                    foreach (var binding in curveDocument.bindings)
                    {
                        string label = binding.pathResolved ? binding.resolvedPath : "path_" + binding.pathHash;
                        if (!binding.pathResolved || !nodes.ContainsKey(root.identity + "|" + binding.resolvedPath))
                        { excluded.Add(label + ":" + binding.property + " [not in this source root]"); continue; }
                        bool transform = binding.classId == 4;
                        bool activation = binding.classId == 1 && binding.property == "m_IsActive";
                        if (!transform && !activation)
                        { excluded.Add(label + ":" + binding.property + " [material/post component port pending]"); continue; }
                        foreach (var channel in binding.channels)
                        {
                            string property = binding.property + (transform ? "." + "xyzw"[channel.lane] : "");
                            var curve = new AnimationCurve();
                            if (channel.source == "constant")
                                curve.keys = new[] { new Keyframe(0, channel.value), new Keyframe(curveDocument.duration, channel.value) };
                            else
                                curve.keys = channel.keys.Select(k => new Keyframe(k.time, k.value,
                                    k.inTangentIsStep ? float.PositiveInfinity : k.inTangent, k.outTangent)).ToArray();
                            var editorBinding = activation
                                ? EditorCurveBinding.DiscreteCurve(binding.resolvedPath, typeof(GameObject), property)
                                : EditorCurveBinding.FloatCurve(binding.resolvedPath, typeof(Transform), property);
                            AnimationUtility.SetEditorCurve(clone, editorBinding, curve);
                            accepted++;
                        }
                    }
                    report.clips.Add(new ClipResult { root = root.name, transformAndActivationCurves = accepted, excludedBindings = excluded.ToArray() });
                    var go = sourceRoots[root.identity];
                    go.SetActive(true);
                    foreach (float time in document.sampleTimes)
                    {
                        clone.SampleAnimation(go, time);
                        var systems = go.GetComponentsInChildren<ParticleSystem>(true);
                        int count = 0, active = 0;
                        bool finite = true;
                        foreach (var system in systems)
                        {
                            system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                            if (!system.gameObject.activeInHierarchy) continue;
                            system.Simulate(time, false, true, true);
                            active++;
                            var particles = new ParticleSystem.Particle[Math.Max(1, system.main.maxParticles)];
                            int alive = system.GetParticles(particles);
                            count += alive;
                            for (int i = 0; i < alive; i++)
                            {
                                Vector3 v = particles[i].position;
                                finite &= IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
                            }
                        }
                        report.samples.Add(new Sample { root = root.name, time = time, activeParticles = count, activeSystems = active, finitePositions = finite });
                    }
                    go.SetActive(false);
                }
            }
            finally
            {
                File.WriteAllText(Path.Combine(output, "probe-report.json"), JsonUtility.ToJson(report, true));
                foreach (var clip in clips) if (clip != null) Object.DestroyImmediate(clip);
                foreach (var root in sourceRoots.Values) if (root != null) Object.DestroyImmediate(root);
            }
            if (report.components.Any(c => !string.IsNullOrEmpty(c.error)) || report.samples.Any(s => !s.finitePositions))
                throw new InvalidDataException("Original effect source probe recorded component failures or nonfinite simulation. Inspect " + output);
            Debug.Log("Seraph original effect migration probe wrote " + output + "; rendering remains uncertified.");
        }

        static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        [Serializable] sealed class ParticleMainInput
        {
            public float lengthInSec, simulationSpeed;
            public bool looping, autoRandomSeed;
            public uint randomSeed;
            public int scalingMode;
            public CurveInput startDelay;
            public InitialInput InitialModule;
        }
        [Serializable] sealed class CurveInput { public int minMaxState; public float scalar; }
        [Serializable] sealed class InitialInput { public CurveInput startLifetime, startSpeed; public int maxNumParticles; }
        static void VerifyParticleMain(string source, ParticleSystem system)
        {
            var input = JsonUtility.FromJson<ParticleMainInput>(source);
            var main = system.main;
            bool close(float a, float b) => Mathf.Abs(a - b) <= Mathf.Max(2e-6f * Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)), 2e-7f);
            if (input == null || !close(main.duration, input.lengthInSec)
                || !close(main.simulationSpeed, input.simulationSpeed)
                || main.loop != input.looping || system.useAutoRandomSeed != input.autoRandomSeed
                || (int)main.scalingMode != input.scalingMode
                || (!input.autoRandomSeed && system.randomSeed != input.randomSeed)
                || (input.startDelay?.minMaxState == 0 && !close(main.startDelay.constant, input.startDelay.scalar))
                || (input.InitialModule?.startLifetime?.minMaxState == 0 && !close(main.startLifetime.constant, input.InitialModule.startLifetime.scalar))
                || (input.InitialModule?.startSpeed?.minMaxState == 0 && !close(main.startSpeed.constant, input.InitialModule.startSpeed.scalar)))
                throw new InvalidDataException("Native particle overwrite did not preserve source main parameters; simulation is not evidence of migration.");
        }
        static Vector3 Vector(float[] value) => new Vector3(value[0], value[1], value[2]);
        static string Safe(string value) => string.Concat(value.Select(c => char.IsLetterOrDigit(c) || c == '-' ? c : '_'));
        static string Hash(byte[] bytes)
        {
            using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
