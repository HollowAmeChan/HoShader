using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>Publishes and renders an explicitly partial original effect
    /// closure in the sole local project. Never registers an uncertified cue in
    /// the viewer or saves the preview scene.</summary>
    public static class EndfieldSeraphEffects
    {
        const string Local = "Assets/EndfieldLocal/Seraph/Effects";
        const string Original = Local + "/Original";
        const string Generated = Local + "/Generated";
        [Serializable] sealed class Root { public string identity, name; }
        [Serializable] sealed class Node
        { public string root, identity, transformIdentity, name, path; public bool active; public float[] position, rotation, scale; }
        [Serializable] sealed class Pointer { public string path, targetIdentity; public int token; }
        [Serializable] sealed class ComponentInput
        { public string identity, root, path, type, serializedTemplate; public bool nativeProbeSupported; public Pointer[] pointerTokens; }
        [Serializable] sealed class Source { public string schema; public Root[] roots; public Node[] nodes; public ComponentInput[] components; }
        [Serializable] sealed class Uv { public int index, components; public float[] values; }
        [Serializable] sealed class Submesh { public int firstVertex, vertexCount, indexCount, baseVertex; public string topology; }
        [Serializable] sealed class MeshInput
        { public string identity, name; public int vertexCount; public float[] positions, colors; public Uv[] uv; public int[] indices; public Submesh[] submeshes; }
        [Serializable] sealed class Proof { public string path, sha256; }
        [Serializable] sealed class MeshDocument { public string schema; public Proof sourceManifest; public MeshInput[] meshes; }
        [Serializable] sealed class Key { public float time, value, inTangent, outTangent; public bool inTangentIsStep; }
        [Serializable] sealed class Channel { public string source; public int channel, lane; public float value; public Key[] keys; }
        [Serializable] sealed class Binding
        { public bool pathResolved; public string resolvedPath, pathHash, property; public int classId, bindingIndex; public Channel[] channels; }
        [Serializable] sealed class CurveDocument { public string schema; public float duration, sampleRate; public int bindingCount, channelCount; public Binding[] bindings; }
        [Serializable] sealed class RendererRecord
        { public string identity, root, path, type; public bool enabled; public string[] withheldPointers, vertexStreams; public int sourceMaterialSlots; }
        [Serializable] sealed class RootRecord
        { public string identity, name, prefab, clip; public int acceptedScalarCurves, withheldBindings, enabledRenderers; public string[] exclusions; }
        [Serializable] sealed class RenderRecord
        {
            public float time, maximumAbsoluteDifference, meanAbsoluteDifference, particleMaximumAbsoluteDifference;
            public string enabledImage, disabledImage, particleEnabledImage, particleDisabledImage, featureStatus;
            public int changedPixels, particleChangedPixels, enabledRenderers, visibleParticles, simulatedParticles, cameraInstanceId, featureCameraInstanceId, featureFrame;
            public bool requiredAcceptanceSample, finite, finiteParticlePositions = true, featureExecuted, nonzeroEffectContribution, nonzeroParticleContribution;
            public ParticleRecord[] particles;
        }
        [Serializable] sealed class MaterialContribution
        {
            public string identity, name, omittedImage;
            public int nativeEntry, referencingRenderers, activeRenderers, activeMaterialSlots, activeParticles, changedPixels;
            public float time, maximumAbsoluteDifference, meanAbsoluteDifference;
            public bool finite, nonzeroContribution;
        }
        [Serializable] sealed class MaterialCoverage
        {
            public string identity, name;
            public int nativeEntry, sampledTimes;
            public bool hasSourceRendererBinding, everNonzeroAtSampledTimes;
            public float maximumAbsoluteDifference;
            public float[] nonzeroTimes;
        }
        [Serializable] sealed class ParticleRecord
        { public string root; public int activeSystems, simulatedParticles, visibleParticles, enabledParticleRenderers; public bool finitePositions = true; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-seraph-partial-effect-render-v1", error, sourceSha256, curveSha256, meshSha256, migrationProbeSha256;
            public bool passed, renderParityVerified, fullSequenceVerified, actorAttachmentBasisVerified, sceneSaved;
            public string boundary = "Partial overview effect closure only. Five observed material variants are imported; active ScreenUV/second-disturb, unknown path bindings, native post scripts, original shader-clock phase and actor spawn-frame attachment remain withheld. Source-space roots are rendered beneath an explicit M*C preview wrapper; this is not a certified in-game spawn transform. No viewer cue is registered and the saved scene is untouched.";
            public List<RendererRecord> renderers = new List<RendererRecord>();
            public List<RootRecord> roots = new List<RootRecord>();
            public List<RenderRecord> renders = new List<RenderRecord>();
            public bool extendedSamplingRequested;
            public float[] sampleTimes = new[] { 1f, 3f };
            public List<MaterialContribution> additionalMaterialContributions = new List<MaterialContribution>();
            public List<MaterialCoverage> additionalMaterialCoverage = new List<MaterialCoverage>();
            public string[] shaderMessages;
            public float sourceClockForValidation;
        }
        sealed class RootState { public Root source; public GameObject go; public AnimationClip clip; public Node[] rest; }
        [Serializable] sealed class MigrationComponent { public string error; public int nativePropertiesAssigned; }
        [Serializable] sealed class MigrationProbe
        { public string schema, inputSha256, sourcePropertyTransport; public MigrationComponent[] components; }

        public static void Run()
        {
            string output = Environment.GetEnvironmentVariable("ENDFIELD_FX_RENDER_RESULTS") ?? "TestResults/SeraphIntegration/Effects1";
            output = Path.GetFullPath(output);
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any()) throw new IOException("Use a new empty effect validation output.");
            Directory.CreateDirectory(output);
            var report = new Report();
            GameObject wrapper = null;
            EndfieldEffectStage stage = null;
            UniversalRendererData rendererData = null;
            EndfieldEffectRendererFeature feature = null;
            bool createdFeature = false, createdStage = false, previousFeatureActive = false, previousStageEnabled = false;
            string previousStageEvidence = null;
            try
            {
                string extraTimes = Environment.GetEnvironmentVariable("ENDFIELD_FX_ADDITIONAL_TIMES");
                report.extendedSamplingRequested = !string.IsNullOrWhiteSpace(extraTimes);
                report.sampleTimes = SampleTimes(extraTimes);
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new InvalidOperationException("Require the original D3D11 validation configuration.");
                AssetDatabase.ImportAsset("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldEffect.shader", ImportAssetOptions.ForceUpdate);
                var shader = Shader.Find(EndfieldOriginalEffectMaterials.ShaderName);
                if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidDataException("The native effect port did not compile.");
                byte[] sourceBytes = File.ReadAllBytes(Original + "/source-reconstruction.json"); report.sourceSha256 = Sha(sourceBytes);
                var source = JsonUtility.FromJson<Source>(System.Text.Encoding.UTF8.GetString(sourceBytes));
                if (source.schema != "endfield-fx-native-reconstruction-inputs-v1" || source.roots.Length != 4 || source.nodes.Length != 111)
                    throw new InvalidDataException("Require all four original overview roots.");
                string migrationPath = Environment.GetEnvironmentVariable("ENDFIELD_FX_MIGRATION_PROBE")
                    ?? "TestResults/SeraphIntegration/FxMigration3/probe-report.json";
                byte[] migrationBytes = File.ReadAllBytes(migrationPath); report.migrationProbeSha256 = Sha(migrationBytes);
                var migration = JsonUtility.FromJson<MigrationProbe>(System.Text.Encoding.UTF8.GetString(migrationBytes));
                if (migration.schema != "endfield-fx-native-source-probe-v1" || migration.inputSha256.ToUpperInvariant() != report.sourceSha256
                    || migration.sourcePropertyTransport == null || !migration.sourcePropertyTransport.StartsWith("SerializedObject/SerializedProperty", StringComparison.Ordinal)
                    || migration.components == null || migration.components.Any(c => !string.IsNullOrEmpty(c.error) || c.nativePropertiesAssigned == 0))
                    throw new InvalidDataException("The original component source has no passing typed-property migration read-back.");
                string materialInputs = Environment.GetEnvironmentVariable("ENDFIELD_FX_MATERIAL_INPUTS") ?? Local + "/MaterialInputsV3";
                var materials = EndfieldOriginalEffectMaterials.Import(materialInputs, Generated, output + "/material-import.json");
                if (report.extendedSamplingRequested && materials.report.materials.Count(m => m.imported
                    && (m.nativeEntry == 2155 || m.nativeEntry == 2159 || m.nativeEntry == 2182)) != 6)
                    throw new InvalidDataException("The optional material contribution audit requires all six observed extension materials.");
                report.sourceClockForValidation = materials.report.capturedVfxTime;
                var objects = new Dictionary<string, Object>(StringComparer.Ordinal);
                foreach (var item in materials.materials) objects.Add(item.Key, item.Value);
                foreach (var item in materials.textures) objects.Add(item.Key, item.Value);
                ImportMeshes(objects, report);
                byte[] curveBytes = File.ReadAllBytes(Original + "/exact-curve-channels.json"); report.curveSha256 = Sha(curveBytes);
                var curves = JsonUtility.FromJson<CurveDocument>(System.Text.Encoding.UTF8.GetString(curveBytes));
                if (curves.schema != "endfield-original-effect-curve-channels-v1" || curves.bindingCount != 204 || curves.channelCount != 260)
                    throw new InvalidDataException("Require the original exact 204-binding / 260-channel effect export.");

                EditorSceneManager.OpenScene("Assets/EndfieldPreview/EndministratorPreview.unity", OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                var actor = viewer.characters.Single(c => c.definition != null && c.definition.characterId == "chr_0011_seraph");
                foreach (var character in viewer.characters) { character.root.SetActive(character == actor); character.controls.enabled = false; character.controls.previewCamera.enabled = false; }
                var camera = actor.controls.previewCamera;
                wrapper = new GameObject("Partial original Seraph overview effects (uncertified attachment)");
                wrapper.transform.SetParent(actor.root.transform, false);
                wrapper.transform.localRotation = Quaternion.Euler(0, 180, 0); // Explicit original native TRS C=diag(-1,1,-1), no FBX mesh mapping.
                var nodes = new Dictionary<string, GameObject>(StringComparer.Ordinal);
                var rendererMaterialIdentities = new Dictionary<Renderer, string[]>();
                var roots = new List<RootState>();
                foreach (var root in source.roots)
                {
                    var go = new GameObject(root.name); go.transform.SetParent(wrapper.transform, false); go.SetActive(false);
                    roots.Add(new RootState { source = root, go = go, rest = source.nodes.Where(n => n.root == root.identity).ToArray() });
                }
                foreach (var node in source.nodes.OrderBy(n => n.path.Count(c => c == '/')).ThenBy(n => n.path.Length))
                {
                    var root = roots.Single(r => r.source.identity == node.root);
                    var go = node.path.Length == 0 ? root.go : new GameObject(node.name);
                    if (node.path.Length != 0)
                    {
                        int slash = node.path.LastIndexOf('/'); string parent = slash < 0 ? "" : node.path.Substring(0, slash);
                        go.transform.SetParent(nodes[node.root + "|" + parent].transform, false);
                    }
                    Pose(node, go); if (node.path.Length != 0) go.SetActive(node.active);
                    nodes.Add(node.root + "|" + node.path, go); objects.Add(node.identity, go); objects.Add(node.transformIdentity, go.transform);
                }
                foreach (var c in source.components.Where(c => c.type == "ParticleSystem"))
                { var ps = nodes[c.root + "|" + c.path].AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); objects.Add(c.identity, ps); }
                foreach (var c in source.components.Where(c => c.nativeProbeSupported && c.type != "ParticleSystem"))
                {
                    var go = nodes[c.root + "|" + c.path];
                    Object component = c.type == "ParticleSystemRenderer" ? (Object)go.GetComponent<ParticleSystemRenderer>()
                        : c.type == "MeshRenderer" ? go.AddComponent<MeshRenderer>() : c.type == "MeshFilter" ? go.AddComponent<MeshFilter>() : null;
                    if (component == null) throw new InvalidDataException("Unknown source native component."); objects.Add(c.identity, component);
                }
                foreach (var c in source.components.Where(c => c.nativeProbeSupported))
                {
                    var unresolved = new List<string>(); string payload = c.serializedTemplate;
                    foreach (var pointer in c.pointerTokens)
                    {
                        int instance = objects.TryGetValue(pointer.targetIdentity ?? "", out var target) ? target.GetInstanceID() : 0;
                        payload = payload.Replace("\"instanceID\":" + pointer.token.ToString(CultureInfo.InvariantCulture), "\"instanceID\":" + instance.ToString(CultureInfo.InvariantCulture));
                        if (instance == 0) unresolved.Add(pointer.path + " -> " + pointer.targetIdentity);
                    }
                    var applied = EndfieldNativeSerializedJson.Apply(payload, objects[c.identity]);
                    if (applied.unsupported.Count != 0) throw new InvalidDataException("Unported native property types: " + string.Join(",", applied.unsupported));
                    if (objects[c.identity] is Renderer renderer)
                    {
                        renderer.enabled &= unresolved.Count == 0;
                        var record = new RendererRecord { identity = c.identity, root = c.root, path = c.path, type = c.type,
                            enabled = renderer.enabled, withheldPointers = unresolved.ToArray(), sourceMaterialSlots = renderer.sharedMaterials.Length };
                        if (renderer is ParticleSystemRenderer particles)
                        {
                            var streams = new List<ParticleSystemVertexStream>(); particles.GetActiveVertexStreams(streams);
                            record.vertexStreams = streams.Select(x => x.ToString()).ToArray();
                            bool ordinary = streams.SequenceEqual(new[] { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV });
                            bool custom = streams.SequenceEqual(new[] { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color,
                                ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.Custom1XYZW });
                            if (!ordinary && !custom) { renderer.enabled = record.enabled = false; record.withheldPointers = record.withheldPointers.Concat(new[] { "Unverified particle vertex stream packing." }).ToArray(); }
                        }
                        if (renderer.enabled && renderer.sharedMaterials.Any(m => m == null || m.shader != shader || m.GetFloat("_EffectContractValid") < .5f))
                            throw new InvalidDataException("Enabled effect renderer has no exact supported source material.");
                        if (renderer.enabled && report.extendedSamplingRequested) rendererMaterialIdentities.Add(renderer, renderer.sharedMaterials
                            .Select(m => materials.materials.Single(pair => pair.Value == m).Key).ToArray());
                        report.renderers.Add(record);
                    }
                    else if (unresolved.Count != 0) throw new InvalidDataException("Unresolved non-renderer pointer: " + string.Join(",", unresolved));
                }
                Directory.CreateDirectory(Generated + "/Clips"); Directory.CreateDirectory(Generated + "/Prefabs"); AssetDatabase.Refresh();
                foreach (var root in roots)
                {
                    var record = new RootRecord { identity = root.source.identity, name = root.source.name };
                    report.roots.Add(record);
                    root.clip = CreateClip(root, curves, nodes, record);
                    record.clip = Generated + "/Clips/" + root.source.name + "_partial.anim";
                    SaveObject(root.clip, record.clip); root.clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(record.clip);
                    foreach (var renderer in root.go.GetComponentsInChildren<Renderer>(true))
                        if (!report.renderers.Single(r => r.root == root.source.identity && r.path == PathOf(root.go.transform, renderer.transform)).enabled) renderer.enabled = false;
                    record.enabledRenderers = root.go.GetComponentsInChildren<Renderer>(true).Count(r => r.enabled);
                    record.prefab = Generated + "/Prefabs/" + root.source.name + "_partial_source_space.prefab";
                    PrefabUtility.SaveAsPrefabAsset(root.go, record.prefab);
                }
                stage = camera.GetComponent<EndfieldEffectStage>();
                if (stage == null) { stage = camera.gameObject.AddComponent<EndfieldEffectStage>(); createdStage = true; }
                previousStageEnabled = stage.visualEnabled; previousStageEvidence = stage.stageEvidence;
                stage.stageEvidence = "Capture VFXBaseV2 ForwardOnly 2149/2152/2155/2159/2182 and RenderTransparentAfterDOF=1; partial native source components, raw source mesh identity and explicit C wrapper; attachment and full sequence uncertified.";
                stage.visualEnabled = true;
                rendererData = RendererData(camera);
                feature = rendererData.rendererFeatures.OfType<EndfieldEffectRendererFeature>().SingleOrDefault();
                if (feature == null)
                {
                    feature = ScriptableObject.CreateInstance<EndfieldEffectRendererFeature>(); feature.name = "Endfield original effect after DoF (validation)";
                    rendererData.rendererFeatures.Add(feature); createdFeature = true;
                }
                previousFeatureActive = feature.isActive;
                feature.SetActive(true); feature.Create(); rendererData.SetDirty();
                foreach (float time in report.sampleTimes)
                {
                    foreach (var root in roots) Sample(root, time, nodes, report);
                    var nativeFrames = actor.root.GetComponentsInChildren<HoShader.ZMDURP.EndfieldSkinReferenceFrame>(true);
                    foreach (var frame in nativeFrames) frame.Apply();
                    foreach (var frame in actor.root.GetComponentsInChildren<HoShader.ZMDURP.EndfieldHairReferenceFrame>(true)) frame.Apply();
                    actor.root.GetComponent<HoShader.ZMDURP.EndfieldIlluminationPublisher>()?.Apply(camera);
                    actor.root.GetComponent<HoShader.ZMDURP.EndfieldPunctualPublisher>()?.Apply(camera);
                    string timeLabel = time.ToString("0.######", CultureInfo.InvariantCulture);
                    var record = new RenderRecord { time = time, requiredAcceptanceSample = time == 1f || time == 3f,
                        enabledImage = output + "/effects-" + timeLabel + "-on.png",
                        disabledImage = output + "/effects-" + timeLabel + "-off.png", cameraInstanceId = camera.GetInstanceID(),
                        enabledRenderers = report.renderers.Count(r => r.enabled), particles = roots.Select(ParticleSnapshot).ToArray() };
                    record.visibleParticles = record.particles.Sum(p => p.visibleParticles);
                    record.simulatedParticles = record.particles.Sum(p => p.simulatedParticles);
                    record.finiteParticlePositions = record.particles.All(p => p.finitePositions);
                    stage.visualEnabled = false; var off = Render(camera, record.disabledImage);
                    stage.visualEnabled = true; var on = Render(camera, record.enabledImage);
                    record.featureFrame = stage.LastExecutedFrame; record.featureCameraInstanceId = stage.LastExecutedCameraInstanceId;
                    record.featureStatus = stage.LastStatus; record.featureExecuted = feature.LastExecutedFrame == Time.frameCount && stage.LastExecutedCameraInstanceId == camera.GetInstanceID();
                    double sum = 0; int changed = 0; float maximum = 0;
                    for (int i = 0; i < on.Length; i++)
                    {
                        float delta = Mathf.Max(Mathf.Abs(on[i].r - off[i].r), Mathf.Max(Mathf.Abs(on[i].g - off[i].g), Mathf.Abs(on[i].b - off[i].b)));
                        maximum = Mathf.Max(maximum, delta); sum += delta; if (delta > 1e-5f) changed++;
                    }
                    record.changedPixels = changed; record.maximumAbsoluteDifference = maximum; record.meanAbsoluteDifference = (float)(sum / on.Length);
                    record.finite = on.Concat(off).All(c => Finite(c.r) && Finite(c.g) && Finite(c.b) && Finite(c.a));
                    record.nonzeroEffectContribution = changed > 0 && maximum > 1e-5f;
                    // Mesh cards alone can satisfy the general color A/B while
                    // every particle is stopped or invisible. Isolate original
                    // ParticleSystemRenderers for a separate contribution gate.
                    var meshRenderers = roots.SelectMany(r => r.go.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
                    var meshEnabled = meshRenderers.Select(r => r.enabled).ToArray();
                    try
                    {
                        foreach (var renderer in meshRenderers) renderer.enabled = false;
                        record.particleEnabledImage = output + "/particles-" + timeLabel + "-on.png";
                        record.particleDisabledImage = output + "/particles-" + timeLabel + "-off.png";
                        stage.visualEnabled = false; var particleOff = Render(camera, record.particleDisabledImage);
                        stage.visualEnabled = true; var particleOn = Render(camera, record.particleEnabledImage);
                        for (int i = 0; i < particleOn.Length; i++)
                        {
                            float delta = Mathf.Max(Mathf.Abs(particleOn[i].r - particleOff[i].r), Mathf.Max(Mathf.Abs(particleOn[i].g - particleOff[i].g), Mathf.Abs(particleOn[i].b - particleOff[i].b)));
                            record.particleMaximumAbsoluteDifference = Mathf.Max(record.particleMaximumAbsoluteDifference, delta);
                            if (delta > 1e-5f) record.particleChangedPixels++;
                        }
                        record.finite &= particleOn.Concat(particleOff).All(c => Finite(c.r) && Finite(c.g) && Finite(c.b) && Finite(c.a));
                        record.nonzeroParticleContribution = record.particleChangedPixels > 0 && record.particleMaximumAbsoluteDifference > 1e-5f;
                    }
                    finally { for (int i = 0; i < meshRenderers.Length; i++) meshRenderers[i].enabled = meshEnabled[i]; }
                    report.renders.Add(record);
                    if (report.extendedSamplingRequested)
                        foreach (var material in materials.report.materials.Where(m => m.imported && (m.nativeEntry == 2155 || m.nativeEntry == 2159 || m.nativeEntry == 2182)))
                            report.additionalMaterialContributions.Add(MeasureMaterialContribution(material, time, timeLabel, output, camera, on, rendererMaterialIdentities));
                }
                foreach (var group in report.additionalMaterialContributions.GroupBy(m => m.identity))
                    report.additionalMaterialCoverage.Add(new MaterialCoverage { identity = group.Key, name = group.First().name,
                        nativeEntry = group.First().nativeEntry, sampledTimes = group.Count(), hasSourceRendererBinding = group.Any(m => m.referencingRenderers > 0),
                        everNonzeroAtSampledTimes = group.Any(m => m.nonzeroContribution), maximumAbsoluteDifference = group.Max(m => m.maximumAbsoluteDifference),
                        nonzeroTimes = group.Where(m => m.nonzeroContribution).Select(m => m.time).ToArray() });
                report.shaderMessages = ShaderUtil.GetShaderMessages(shader).Select(m => m.severity + ": " + m.message).ToArray();
                if (ShaderUtil.ShaderHasError(shader) || report.renders.Any(r => !r.finite || !r.finiteParticlePositions || !r.featureExecuted
                    || r.requiredAcceptanceSample && (!r.nonzeroEffectContribution || r.visibleParticles == 0 || !r.nonzeroParticleContribution))
                    || report.additionalMaterialContributions.Any(m => !m.finite))
                    throw new InvalidDataException("The partial effect renderer failed compilation, current-camera execution, finite HDR/particles, visible particle count or isolated on/off contribution checks.");
                report.passed = true;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                if (wrapper != null) Object.DestroyImmediate(wrapper);
                if (stage != null)
                {
                    if (createdStage) Object.DestroyImmediate(stage);
                    else { stage.visualEnabled = previousStageEnabled; stage.stageEvidence = previousStageEvidence; }
                }
                if (createdFeature && rendererData != null && feature != null) { rendererData.rendererFeatures.Remove(feature); rendererData.SetDirty(); Object.DestroyImmediate(feature); }
                else if (feature != null) { feature.SetActive(previousFeatureActive); rendererData?.SetDirty(); }
                File.WriteAllText(output + "/effects-report.json", JsonUtility.ToJson(report, true));
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static float[] SampleTimes(string additional)
        {
            var result = new List<float> { 1f, 3f };
            if (!string.IsNullOrWhiteSpace(additional))
                foreach (string token in additional.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!float.TryParse(token.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float time)
                        || !Finite(time) || time < 0 || time > 6)
                        throw new InvalidDataException("Additional effect times require finite invariant seconds in the original 0..6 duration.");
                    result.Add(time);
                }
            if (result.Count > 34) throw new InvalidDataException("Limit the optional effect audit to 32 additional samples.");
            return result.Distinct().OrderBy(t => t).ToArray();
        }

        static MaterialContribution MeasureMaterialContribution(EndfieldOriginalEffectMaterials.MaterialRecord source, float time, string timeLabel,
            string output, Camera camera, Color[] enabled, Dictionary<Renderer, string[]> identities)
        {
            var record = new MaterialContribution { identity = source.identity, name = source.name, nativeEntry = source.nativeEntry, time = time,
                omittedImage = output + "/material-" + IdentityKey(source.identity) + "-" + timeLabel + "-omitted.png" };
            var originals = new Dictionary<Renderer, Material[]>(); var disabled = new List<Material>();
            try
            {
                foreach (var pair in identities.Where(p => p.Value.Contains(source.identity)))
                {
                    var renderer = pair.Key; record.referencingRenderers++;
                    var slots = renderer.sharedMaterials;
                    if (slots.Length != pair.Value.Length) throw new InvalidDataException("Effect material slot identity changed during sampling.");
                    originals.Add(renderer, slots); var replacement = slots.ToArray();
                    bool active = renderer.enabled && renderer.gameObject.activeInHierarchy;
                    if (active)
                    {
                        record.activeRenderers++;
                        if (renderer is ParticleSystemRenderer particle) record.activeParticles += particle.GetComponent<ParticleSystem>()?.particleCount ?? 0;
                    }
                    for (int i = 0; i < slots.Length; i++) if (pair.Value[i] == source.identity)
                    {
                        if (active) record.activeMaterialSlots++;
                        var material = new Material(slots[i]) { name = slots[i].name + "_ValidationOmitted" };
                        material.SetFloat("_EffectContractValid", 0); disabled.Add(material); replacement[i] = material;
                    }
                    renderer.sharedMaterials = replacement;
                }
                var omitted = Render(camera, record.omittedImage); double sum = 0;
                for (int i = 0; i < enabled.Length; i++)
                {
                    float delta = Mathf.Max(Mathf.Abs(enabled[i].r - omitted[i].r), Mathf.Max(Mathf.Abs(enabled[i].g - omitted[i].g), Mathf.Abs(enabled[i].b - omitted[i].b)));
                    sum += delta; record.maximumAbsoluteDifference = Mathf.Max(record.maximumAbsoluteDifference, delta);
                    if (delta > 1e-5f) record.changedPixels++;
                }
                record.meanAbsoluteDifference = (float)(sum / enabled.Length);
                record.finite = enabled.Concat(omitted).All(c => Finite(c.r) && Finite(c.g) && Finite(c.b) && Finite(c.a));
                record.nonzeroContribution = record.changedPixels > 0 && record.maximumAbsoluteDifference > 1e-5f;
                return record;
            }
            finally
            {
                foreach (var pair in originals) pair.Key.sharedMaterials = pair.Value;
                foreach (var material in disabled) Object.DestroyImmediate(material);
            }
        }

        static void ImportMeshes(Dictionary<string, Object> objects, Report report)
        {
            byte[] raw = File.ReadAllBytes(Original + "/source-meshes.json"); report.meshSha256 = Sha(raw);
            var document = JsonUtility.FromJson<MeshDocument>(System.Text.Encoding.UTF8.GetString(raw));
            if (document.schema != "endfield-original-effect-meshes-v1" || document.meshes.Length != 3
                || Sha(File.ReadAllBytes(document.sourceManifest.path)) != document.sourceManifest.sha256)
                throw new InvalidDataException("Require the three identity-distinct original FX meshes.");
            Directory.CreateDirectory(Generated + "/Meshes"); AssetDatabase.Refresh();
            foreach (var input in document.meshes)
            {
                if (input.positions.Length != input.vertexCount * 3 || input.submeshes.Length != 1 || input.submeshes[0].topology != "Triangles"
                    || input.submeshes[0].indexCount != input.indices.Length || input.indices.Any(i => i < 0 || i >= input.vertexCount))
                    throw new InvalidDataException("Original unlit effect mesh layout changed.");
                var mesh = new Mesh { name = input.name + "_OriginalSourceSpace" };
                mesh.vertices = Enumerable.Range(0, input.vertexCount).Select(i => new Vector3(input.positions[i * 3], input.positions[i * 3 + 1], input.positions[i * 3 + 2])).ToArray();
                if (input.colors.Length != 0 && input.colors.Length != input.vertexCount * 4) throw new InvalidDataException("Unsupported original color channel.");
                mesh.colors = Enumerable.Range(0, input.vertexCount).Select(i => input.colors.Length == 0 ? Color.white
                    : new Color(input.colors[i * 4], input.colors[i * 4 + 1], input.colors[i * 4 + 2], input.colors[i * 4 + 3])).ToArray();
                foreach (var uv in input.uv)
                {
                    if (uv.components != 2 || uv.values.Length != input.vertexCount * 2) throw new InvalidDataException("Require exact original 2D FX UV channel.");
                    mesh.SetUVs(uv.index, Enumerable.Range(0, input.vertexCount).Select(i => new Vector2(uv.values[i * 2], uv.values[i * 2 + 1])).ToArray());
                }
                mesh.SetIndices(input.indices, MeshTopology.Triangles, 0); mesh.RecalculateBounds();
                string path = Generated + "/Meshes/" + IdentityKey(input.identity) + ".asset"; SaveObject(mesh, path);
                objects.Add(input.identity, AssetDatabase.LoadAssetAtPath<Mesh>(path));
            }
        }
        static AnimationClip CreateClip(RootState root, CurveDocument document, Dictionary<string, GameObject> nodes, RootRecord record)
        {
            var clip = new AnimationClip { name = root.source.name + "_partial_original_curves", frameRate = document.sampleRate, legacy = true };
            var exclusions = new List<string>();
            var instances = new Dictionary<Renderer, Material>();
            foreach (var binding in document.bindings)
            {
                string label = binding.bindingIndex + ":" + (binding.pathResolved ? binding.resolvedPath : "path_" + binding.pathHash) + ":" + binding.property;
                if (!binding.pathResolved || !nodes.TryGetValue(root.source.identity + "|" + binding.resolvedPath, out var target)) { exclusions.Add(label + " [not resolved in this root]"); continue; }
                Type type = binding.classId == 4 ? typeof(Transform) : binding.classId == 1 ? typeof(GameObject)
                    : binding.classId == 23 ? typeof(MeshRenderer) : binding.classId == 199 ? typeof(ParticleSystemRenderer) : null;
                if (type == null) { exclusions.Add(label + " [native post-script port withheld]"); continue; }
                string property = binding.property;
                if (binding.classId == 23 || binding.classId == 199)
                {
                    var renderer = target.GetComponent<Renderer>();
                    if (renderer == null || !renderer.enabled) { exclusions.Add(label + " [renderer/material withheld]"); continue; }
                    if (!property.StartsWith("material.", StringComparison.Ordinal)) { exclusions.Add(label + " [unported renderer property]"); continue; }
                    string name = property.Substring("material.".Length).Split('.')[0];
                    bool mainTransform = name == "_MainTex_ST" && renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty("_MainTex");
                    if (renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial == null || !mainTransform && !renderer.sharedMaterial.HasProperty(name)) { exclusions.Add(label + " [unported material property]"); continue; }
                    // Every animated renderer receives its own source-initialized
                    // instance, including scalar/ST-only curves. Shared source
                    // material identities must not cross-contaminate animation.
                    if (!instances.TryGetValue(renderer, out var instance))
                    {
                        string asset = Generated + "/Materials/renderer_" + IdentityKey(root.source.identity + "|" + binding.resolvedPath) + ".mat";
                        instance = Object.Instantiate(renderer.sharedMaterial); instance.name += "_SourceCurveInstance";
                        SaveObject(instance, asset); instance = AssetDatabase.LoadAssetAtPath<Material>(asset);
                        renderer.sharedMaterial = instance; instances.Add(renderer, instance);
                    }
                    if (new[] { "_TintColor", "_BlendTint", "_DissolveEmissiveColor" }.Contains(name))
                    {
                        instance.SetFloat(name + "UsesSourceCurve", 1); EditorUtility.SetDirty(instance);
                        string suffix = property.Substring(("material." + name).Length);
                        if (suffix.Length != 2 || "rgba".IndexOf(suffix[1]) < 0) throw new InvalidDataException("Unverified source color animation lane: " + property);
                        suffix = "." + "xyzw"["rgba".IndexOf(suffix[1])];
                        property = "material." + name + "SourceGamma" + suffix;
                    }
                }
                foreach (var channel in binding.channels)
                {
                    var curve = channel.source == "constant" ? new AnimationCurve(new Keyframe(0, channel.value), new Keyframe(document.duration, channel.value))
                        : new AnimationCurve(channel.keys.Select(k => new Keyframe(k.time, k.value, k.inTangentIsStep ? float.PositiveInfinity : k.inTangent, k.outTangent)).ToArray());
                    string attribute = property + (binding.classId == 4 ? "." + "xyzw"[channel.lane] : "");
                    var bind = binding.classId == 1 ? EditorCurveBinding.DiscreteCurve(binding.resolvedPath, type, attribute) : EditorCurveBinding.FloatCurve(binding.resolvedPath, type, attribute);
                    AnimationUtility.SetEditorCurve(clip, bind, curve); record.acceptedScalarCurves++;
                }
            }
            record.withheldBindings = exclusions.Count; record.exclusions = exclusions.ToArray(); AssetDatabase.SaveAssets(); return clip;
        }
        static void Sample(RootState root, float time, Dictionary<string, GameObject> nodes, Report report)
        {
            root.go.SetActive(false);
            foreach (var node in root.rest) { var go = nodes[node.root + "|" + node.path]; Pose(node, go); if (node.path.Length != 0) go.SetActive(node.active); }
            var systems = root.go.GetComponentsInChildren<ParticleSystem>(true);
            foreach (var system in systems) system.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            root.go.SetActive(true); root.clip.SampleAnimation(root.go, 0);
            foreach (var system in systems)
            {
                // Initialize the emission state explicitly. StopClear followed
                // only by restart:false Simulate advances a stopped system
                // without emission on this native Unity transport.
                system.Simulate(0, false, true, false);
                system.Pause(false);
            }
            int steps = Mathf.FloorToInt((time + .0000001f) / .02f);
            for (int tick = 1; tick <= steps; tick++)
            {
                root.clip.SampleAnimation(root.go, tick * .02f);
                foreach (var system in systems) if (system.gameObject.activeInHierarchy)
                { system.Pause(false); system.Simulate(.02f, false, false, false); }
            }
            float remainder = time - steps * .02f;
            if (remainder > .000001f)
            {
                root.clip.SampleAnimation(root.go, time);
                foreach (var system in systems) if (system.gameObject.activeInHierarchy)
                { system.Pause(false); system.Simulate(remainder, false, false, false); }
            }
            root.clip.SampleAnimation(root.go, time);
            foreach (var system in systems) if (system.gameObject.activeInHierarchy) system.Pause(false);
            foreach (var renderer in root.go.GetComponentsInChildren<Renderer>(true))
            {
                var record = report.renderers.Single(r => r.root == root.source.identity && r.path == PathOf(root.go.transform, renderer.transform));
                renderer.enabled = record.enabled;
                var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block); block.SetFloat("_EffectTime", report.sourceClockForValidation + time); renderer.SetPropertyBlock(block);
            }
        }
        static ParticleRecord ParticleSnapshot(RootState root)
        {
            var result = new ParticleRecord { root = root.source.name };
            foreach (var system in root.go.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (!system.gameObject.activeInHierarchy) continue;
                result.activeSystems++; result.simulatedParticles += system.particleCount;
                var renderer = system.GetComponent<ParticleSystemRenderer>();
                if (renderer != null && renderer.enabled) { result.enabledParticleRenderers++; result.visibleParticles += system.particleCount; }
                var particles = new ParticleSystem.Particle[Mathf.Max(1, system.particleCount)];
                int alive = system.GetParticles(particles);
                for (int i = 0; i < alive; i++)
                { var v = particles[i].position; result.finitePositions &= Finite(v.x) && Finite(v.y) && Finite(v.z); }
            }
            return result;
        }
        static Color[] Render(Camera camera, string path)
        {
            var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); target.Create();
            var read = new Texture2D(1600, 900, TextureFormat.RGBAFloat, false, true); var previous = RenderTexture.active; Texture2D png = null;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; read.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); read.Apply(); var colors = read.GetPixels();
                png = new Texture2D(1600, 900, TextureFormat.RGB24, false); png.SetPixels(colors.Select(c => c.gamma).ToArray()); png.Apply(); File.WriteAllBytes(path, png.EncodeToPNG());
                return colors;
            }
            finally { RenderTexture.active = previous; if (png != null) Object.DestroyImmediate(png); Object.DestroyImmediate(read); target.Release(); Object.DestroyImmediate(target); }
        }
        static UniversalRendererData RendererData(Camera camera)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) throw new InvalidDataException("Require URP.");
            var data = new SerializedObject(pipeline); var additional = new SerializedObject(camera.GetUniversalAdditionalCameraData());
            int selected = additional.FindProperty("m_RendererIndex").intValue;
            if (selected < 0) selected = data.FindProperty("m_DefaultRendererIndex").intValue;
            return data.FindProperty("m_RendererDataList").GetArrayElementAtIndex(selected).objectReferenceValue as UniversalRendererData ?? throw new InvalidDataException("Require the camera's renderer data.");
        }
        static void Pose(Node node, GameObject go)
        { go.transform.localPosition = V3(node.position); go.transform.localRotation = new Quaternion(node.rotation[0], node.rotation[1], node.rotation[2], node.rotation[3]); go.transform.localScale = V3(node.scale); }
        static Vector3 V3(float[] value) => new Vector3(value[0], value[1], value[2]);
        static string PathOf(Transform root, Transform target) => target == root ? "" : AnimationUtility.CalculateTransformPath(target, root);
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static string Sha(byte[] value) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(value)).Replace("-", ""); }
        static string IdentityKey(string value) => Sha(System.Text.Encoding.UTF8.GetBytes(value)).Substring(0, 24).ToLowerInvariant();
        static void SaveObject(Object value, string path)
        { var existing = AssetDatabase.LoadAssetAtPath<Object>(path); if (existing == null) AssetDatabase.CreateAsset(value, path); else { EditorUtility.CopySerialized(value, existing); Object.DestroyImmediate(value); EditorUtility.SetDirty(existing); } AssetDatabase.SaveAssets(); }
    }
}
