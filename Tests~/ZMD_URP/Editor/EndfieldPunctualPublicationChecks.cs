using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Independent raw-source publication checks. Never runs Configure or saves the scene.</summary>
    public static class EndfieldPunctualPublicationChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string ModelPath = "Assets/EndfieldLocal/Original/endminf.fbx";
        const float Tolerance = 3e-5f;
        static readonly int State = Shader.PropertyToID("_EndfieldPunctualState");
        static readonly int Records = Shader.PropertyToID("_EndfieldPunctualRecords");
        static readonly int Metadata = Shader.PropertyToID("_EndfieldPunctualMetadata");
        static readonly int Foreign = Shader.PropertyToID("_EndfieldPunctualAuditForeign");
        static readonly List<Object> owned = new List<Object>();
        static Report report;

        [Serializable] sealed class Check { public string name, detail; public bool passed; }
        [Serializable] sealed class Sample
        {
            public string clip, camera;
            public float time, maximumRecordError;
            public int checkedMpbLevels;
            public string[] identityOrder;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-punctual-publication-checks-v2", unity, error, runnerSha256, publisherSha256;
            public string sourceSha256, colorsSha256, referenceSourceSha256, axisFixtureSha256;
            public string boundary = "Decoded numeric-NPR transport, raw source PPtr/value checks, independent FBX-rest/native-source frame closure, actual saved renderer/material-index MPBs and synthetic lifecycle/negative controls. Legacy packed NPR subnormal bits are diagnostic only; CPU survival did not imply fragment constant-buffer survival. Animation poses are sampled by Unity and read from actual transforms; independent animation-curve evaluation belongs to SavedSkinningBindingAudit. Explicit Apply(camera), no GPU/camera-event or image-parity claim. No scene saved.";
            public bool passed;
            public int sourceLightCount, sourceFollowerCount, savedRendererCount, sampledRendererCameraFrames, numericComparisons, numericNprComparisons, legacyRawNprMatchingBitCount, legacyRawNprZeroBitCount, negativeControls;
            public float maximumRecordError, maximumCorrectionError;
            public List<Check> checks = new List<Check>();
            public List<Sample> samples = new List<Sample>();
        }
        [Serializable] sealed class BitProbeRow
        { public string stage; public int nprKind, expectedRawBits, actualRawBits; public float numericMetadata; public bool rawBitsSurvived, numericSurvived; }
        [Serializable] sealed class BitProbeReport
        {
            public string schema = "endfield-punctual-cpu-mpb-bit-probe-v1", unity, error;
            public string boundary = "Minimal CPU MaterialPropertyBlock.Set/GetVectorArray and actual Renderer whole/material-index Set/GetPropertyBlock. Exact IEEE-754 bits recorded as integers. No GPU constant-buffer consumption or fragment shader execution is tested; CPU bit survival does not establish shader bit survival.";
            public bool rawBitsSurvived, numericMetadataSurvived;
            public List<BitProbeRow> rows = new List<BitProbeRow>();
        }
#pragma warning disable CS0649
        [Serializable] sealed class PreparedEntry
        { public string name, sourceCab, referenceName, referencePathId; public Vector3 parentEuler; public EndfieldPunctualPublisher.Entry settings; }
        [Serializable] sealed class Prepared
        { public string schema, source, sha256, colorsSource, colorsSha256; public PreparedEntry[] entries; }
        [Serializable] sealed class SourceTransform { public float[] prefabRootRelativePosition, authoredForwardPlusZ; }
        [Serializable] sealed class Npr { public int type; public bool characterOnly; public float falloffExponent; public float[] packedFloat4AtSteadyGroupAlpha1; }
        [Serializable] sealed class Cull { public int m_LightPriority; public bool m_EnableOBBCullingBox, m_ShadowOnly, m_UseCullingDistance; }
        [Serializable] sealed class Platform { public int defaultParam; }
        [Serializable] sealed class Shadow { public Platform m_PlatformSpecificType; }
        [Serializable] sealed class Follow
        {
            public bool enabled, targetScaleUsed; public int followType;
            public string targetNodeName, targetSourceTransformPathId;
            public float[] positionOffsetWorld, localPositionRotatedByTargetQuaternion, localRotationEulerDegrees;
        }
        [Serializable] sealed class SourceLight
        {
            public string name, lightPathId, sourceAsset; public int nativeLightType, index;
            public float range, sourceSpecularIntensity, spotAngleDegrees, innerSpotAngleDegrees;
            public SourceTransform sourceTransform; public Npr NPR; public Cull cullingSource; public Shadow shadowSource; public Follow follow;
        }
        [Serializable] sealed class Source { public string schema; public int lightCount; public SourceLight[] lights; }
        [Serializable] sealed class ColorEntry { public string name, lightPathId; public float[] publishedRGBAtSourceSteadyAlpha1; }
        [Serializable] sealed class Colors { public string schema, status, sourceIdentitySha256; public ColorEntry[] lights; }
        [Serializable] sealed class ReferenceInput { public string schema, source, sha256; }
        [Serializable] sealed class RawNode { public string path, pathId, cab; public float[] nativeWorldPosition, nativeWorldColumnX, nativeWorldColumnY, nativeWorldColumnZ; }
        [Serializable] sealed class RawReferences { public string schema; public int transformCount; public RawNode[] transforms; }
        [Serializable] sealed class AxisFit { public float maximumMeters; public float[] nativeWorldToDisplayedWorldColumnMajor; }
        [Serializable] sealed class Axes { public string schema, sourceSha256; public int commonNodeCount; public AxisFit fourAnchorFit; }
#pragma warning restore CS0649
        sealed class Binding
        {
            public SourceLight raw; public ColorEntry color; public EndfieldPunctualPublisher.Entry entry;
            public int identityIndex; public Transform reference; public Matrix4x4 correction;
        }
        sealed class Resolved
        { public Binding binding; public Vector3 position, forward; public float distance; }
        sealed class Blocks { public Renderer renderer; public MaterialPropertyBlock whole; public MaterialPropertyBlock[] slots; }
        sealed class LocalPose { public Vector3 position, scale; public Quaternion rotation; }

        [MenuItem("HoShader/Endfield/Check punctual source publication")]
        public static void Run()
        {
            report = new Report { unity = Application.unityVersion }; owned.Clear();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            Blocks[] saved = null;
            string root = Path.GetFullPath("TestResults/PunctualPublicationChecks");
            string output = Path.Combine(root, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            try
            {
                report.runnerSha256 = Hash("Assets/Editor/EndfieldPunctualPublicationChecks.cs");
                report.publisherSha256 = Hash("../../../ZMD_URP/Runtime/EndfieldPunctualPublisher.cs");
                SavedSourceChecks(out saved);
                SyntheticChecks();
            }
            catch (Exception error) { report.error = error.ToString(); }
            finally
            {
                try
                {
                    if (saved != null) foreach (var item in saved)
                    {
                        if (item.renderer == null) continue;
                        item.renderer.SetPropertyBlock(item.whole);
                        for (int i = 0; i < item.slots.Length; i++) item.renderer.SetPropertyBlock(item.slots[i], i);
                    }
                    foreach (var item in owned.AsEnumerable().Reverse()) if (item != null) Object.DestroyImmediate(item);
                    owned.Clear();
                    if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
                }
                catch (Exception error) { report.error = (report.error ?? "") + "\nCleanup: " + error; }
            }
            report.passed = string.IsNullOrEmpty(report.error) && report.sourceLightCount == 12 && report.sourceFollowerCount == 5
                && report.savedRendererCount == 12 && report.samples.Count == 24 && report.sampledRendererCameraFrames == 288
                && report.numericComparisons > 100000 && report.numericNprComparisons > 5000 && report.negativeControls >= 14
                && report.checks.Count >= 40 && report.checks.All(c => c.passed);
            try
            {
                Directory.CreateDirectory(output);
                string json = JsonUtility.ToJson(report, true);
                File.WriteAllText(Path.Combine(output, "punctual-publication-checks.json"), json);
                File.WriteAllText(Path.Combine(root, "punctual-publication-checks.json"), json);
            }
            catch (Exception error) { report.passed = false; report.error = (report.error ?? "") + "\nReport: " + error; }
            string summary = "ZMD_PUNCTUAL_PUBLICATION_CHECKS " + (report.passed ? "PASS " : "FAIL ") + output + " " + report.error;
            if (report.passed) Debug.Log(summary); else Debug.LogError(summary);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        [MenuItem("HoShader/Endfield/Probe punctual CPU MPB payload bits")]
        public static void RunBitProbe()
        {
            var probe = new BitProbeReport { unity = Application.unityVersion };
            string root = Path.GetFullPath("TestResults/PunctualMpbBitProbe");
            string output = Path.Combine(root, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
            GameObject owner = null; Material material = null;
            try
            {
                var shader = Shader.Find("HoShader/Endfield/URP/Character"); Require(shader != null, "Production shader missing.");
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                owner = new GameObject("Punctual minimal CPU bit probe") { hideFlags = HideFlags.HideAndDontSave };
                var renderer = owner.AddComponent<MeshRenderer>(); renderer.sharedMaterials = new[] { material, material };
                var payload = Enumerable.Range(0, 5).Select(i => new Vector4(.125f, -.25f, .5f, BitConverter.Int32BitsToSingle(i))).ToArray();
                var metadata = Enumerable.Range(0, 5).Select(i => new Vector4(0, i + .25f, i, i)).ToArray();
                var block = new MaterialPropertyBlock(); block.SetVectorArray(Records, payload); block.SetVectorArray(Metadata, metadata);
                Action<string, MaterialPropertyBlock> capture = (stage, actual) =>
                {
                    var records = actual.GetVectorArray(Records); var values = actual.GetVectorArray(Metadata);
                    Require(records.Length == 5 && values.Length == 5, "Minimal MPB probe array extent changed.");
                    for (int i = 0; i < 5; i++)
                    {
                        int bits = BitConverter.SingleToInt32Bits(records[i].w);
                        probe.rows.Add(new BitProbeRow { stage = stage, nprKind = i, expectedRawBits = i, actualRawBits = bits,
                            numericMetadata = values[i].z, rawBitsSurvived = bits == i, numericSurvived = values[i].z == i });
                    }
                };
                capture("direct MPB Set/GetVectorArray", block);
                renderer.SetPropertyBlock(block); capture("actual renderer whole MPB", Block(renderer, -1));
                renderer.SetPropertyBlock(block, 0); capture("actual renderer material-index MPB", Block(renderer, 0));
                probe.rawBitsSurvived = probe.rows.Count == 15 && probe.rows.All(r => r.rawBitsSurvived);
                probe.numericMetadataSurvived = probe.rows.Count == 15 && probe.rows.All(r => r.numericSurvived);
            }
            catch (Exception error) { probe.error = error.ToString(); }
            finally { if (owner != null) Object.DestroyImmediate(owner); if (material != null) Object.DestroyImmediate(material); }
            try
            {
                Directory.CreateDirectory(output); string json = JsonUtility.ToJson(probe, true);
                File.WriteAllText(Path.Combine(output, "punctual-cpu-mpb-bit-probe.json"), json);
                File.WriteAllText(Path.Combine(root, "punctual-cpu-mpb-bit-probe.json"), json);
            }
            catch (Exception error) { probe.error = (probe.error ?? "") + "\nReport: " + error; }
            bool passed = string.IsNullOrEmpty(probe.error) && probe.rawBitsSurvived && probe.numericMetadataSurvived;
            string summary = "ZMD_PUNCTUAL_CPU_MPB_BIT_PROBE " + (passed ? "PASS " : "FAIL ") + output + " " + probe.error;
            if (passed) Debug.Log(summary); else Debug.LogError(summary);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        static void SavedSourceChecks(out Blocks[] saved)
        {
            saved = null;
            var input = Read<Prepared>("ProjectSettings/EndfieldPunctualInputs.json");
            Require(input.schema == "endfield-isolated-punctual-inputs-v1" && input.entries?.Length == 12, "Incomplete punctual DTO.");
            report.sourceSha256 = Hash(input.source); report.colorsSha256 = Hash(input.colorsSource);
            Require(EqualHash(report.sourceSha256, input.sha256) && EqualHash(report.colorsSha256, input.colorsSha256), "Punctual source provenance changed.");
            var source = Read<Source>(input.source); var colors = Read<Colors>(input.colorsSource);
            Require(source.schema == "endfield-endmin-overview-lights-source-route-v1" && source.lightCount == 12 && source.lights?.Length == 12,
                "Incomplete original twelve-light source.");
            Require(colors.schema == "endfield-current-native-punctual-color-v1" && colors.status == "PASS" && colors.lights?.Length == 12
                && EqualHash(colors.sourceIdentitySha256, report.sourceSha256), "Native colors belong to a different source.");
            Require(source.lights.Select(l => l.lightPathId).Distinct().Count() == 12 && input.entries.Select(e => e.settings.sourceId).Distinct().Count() == 12
                && colors.lights.Select(l => l.lightPathId).Distinct().Count() == 12, "Source identities are not bijective.");
            var referenceInput = Read<ReferenceInput>("ProjectSettings/EndfieldSkinningFrames.json");
            report.referenceSourceSha256 = Hash(referenceInput.source);
            Require(referenceInput.schema == "endfield-isolated-skinning-frames-v1" && EqualHash(referenceInput.sha256, report.referenceSourceSha256), "Reference source changed.");
            var references = Read<RawReferences>(referenceInput.source);
            string axisPath = Path.Combine(Path.GetDirectoryName(referenceInput.source), "native_reference_axes_audit.json");
            report.axisFixtureSha256 = Hash(axisPath); var axes = Read<Axes>(axisPath);
            Require(references.schema == "endfield-endmin-native-palette-source-rest-frames-v2" && references.transformCount == 430 && references.transforms?.Length == 430
                && axes.schema == "endfield-native-reference-axes-audit-v1" && axes.commonNodeCount == 430 && EqualHash(axes.sourceSha256, report.referenceSourceSha256)
                && axes.fourAnchorFit != null && axes.fourAnchorFit.maximumMeters < 5e-6f, "Independent reference evidence is incomplete.");
            Matrix4x4 sourceMap = Matrix(axes.fourAnchorFit.nativeWorldToDisplayedWorldColumnMajor);
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var publishers = Object.FindObjectsByType<EndfieldPunctualPublisher>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Require(publishers.Length == 1, "Expected exactly one saved punctual publisher.");
            var publisher = publishers[0]; var actor = publisher.gameObject;
            var renderers = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Require(renderers.Length == 12 && publisher.targetRenderers?.Length == 12 && new HashSet<Renderer>(publisher.targetRenderers).SetEquals(renderers), "Saved renderer target coverage differs.");
            report.savedRendererCount = renderers.Length;
            Require(publisher.enabled && publisher.verifiedPriorityDistanceSort && publisher.lights?.Length == 12, "Saved publisher is incomplete or disabled.");
            Require(publisher.sourceEvidence != null && publisher.sourceEvidence.IndexOf(report.sourceSha256, StringComparison.OrdinalIgnoreCase) >= 0
                && publisher.sourceEvidence.IndexOf(report.colorsSha256, StringComparison.OrdinalIgnoreCase) >= 0 && !string.IsNullOrWhiteSpace(publisher.orderEvidence), "Saved source/order evidence omits hashes.");
            CheckThat("saved source mapping matches independent four-anchor fit", Difference(publisher.sourceToWorld, sourceMap) < 2e-5f);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath); Require(model != null, "Independent rest FBX missing.");
            var rest = Keep(Object.Instantiate(model)); rest.name = "Punctual audit independent FBX rest"; rest.hideFlags = HideFlags.HideAndDontSave;
            rest.transform.SetParent(actor.transform.parent, false); rest.SetActive(false);
            var restNodes = rest.GetComponentsInChildren<Transform>(true).ToDictionary(t => AnimationUtility.CalculateTransformPath(t, rest.transform));
            var actualNodes = actor.GetComponentsInChildren<Transform>(true).ToDictionary(t => AnimationUtility.CalculateTransformPath(t, actor.transform));
            Require(actualNodes.Keys.All(restNodes.ContainsKey), "Saved rig differs from rest FBX.");
            var restPose = restNodes.ToDictionary(p => p.Key, p => new LocalPose { position = p.Value.localPosition, rotation = p.Value.localRotation, scale = p.Value.localScale });
            var bindings = new List<Binding>();
            for (int i = 0; i < publisher.lights.Length; i++)
            {
                var e = publisher.lights[i]; var raw = source.lights.Single(l => l.lightPathId == e.sourceId);
                var prepared = input.entries.Single(l => l.settings.sourceId == e.sourceId); var color = colors.lights.Single(l => l.lightPathId == e.sourceId);
                Require(prepared.name == raw.name && prepared.sourceCab == raw.sourceAsset && color.name == raw.name, "Original CAB/PPtr/name mismatch.");
                Require(!raw.cullingSource.m_EnableOBBCullingBox && !raw.cullingSource.m_ShadowOnly && !raw.cullingSource.m_UseCullingDistance
                    && (raw.nativeLightType == 0 || raw.nativeLightType == 2), "Unsupported source light geometry.");
                Require(e.enabled && (int)e.kind == (raw.nativeLightType == 0 ? 0 : 1) && (int)e.nprKind == raw.NPR.type
                    && e.priority == raw.cullingSource.m_LightPriority && e.range == raw.range && e.falloffExponent == raw.NPR.falloffExponent
                    && e.specularMultiplier == raw.sourceSpecularIntensity && e.characterOnly == raw.NPR.characterOnly
                    && e.requiresShadow == (raw.shadowSource.m_PlatformSpecificType.defaultParam != 0) && e.shadowVisibilitySlice == raw.index
                    && Same(e.npr, raw.NPR.packedFloat4AtSteadyGroupAlpha1) && Same(e.publishedRGB, color.publishedRGBAtSourceSteadyAlpha1)
                    && Same(e.authoredSourcePosition, raw.sourceTransform.prefabRootRelativePosition) && Same(e.authoredSourceForward, raw.sourceTransform.authoredForwardPlusZ), "Saved settings changed: " + raw.name);
                if (raw.nativeLightType == 0)
                {
                    float outer = Mathf.Cos(raw.spotAngleDegrees / 360f * Mathf.PI), inner = Mathf.Cos(raw.innerSpotAngleDegrees / 360f * Mathf.PI);
                    Require(Mathf.Abs(e.cosineOuter - outer) < 2e-7f && Mathf.Abs(e.inverseCosineGap - 1 / (inner - outer)) < 1e-4f, "Source spot formula differs.");
                }
                var binding = new Binding { entry = e, raw = raw, color = color, identityIndex = i, correction = Matrix4x4.identity };
                bool follows = raw.follow != null && raw.follow.enabled;
                int follow = !follows ? 0 : raw.follow.followType + 1;
                Require((int)e.follow == follow && (!follows || !raw.follow.targetScaleUsed && raw.follow.followType >= 0 && raw.follow.followType <= 1), "Follower mode differs.");
                if (follows)
                {
                    var node = references.transforms.Single(n => n.pathId == raw.follow.targetSourceTransformPathId && n.path.EndsWith("/" + raw.follow.targetNodeName, StringComparison.Ordinal));
                    string relative = node.path.Substring(node.path.IndexOf('/') + 1);
                    Require(actualNodes.TryGetValue(relative, out var reference), "Exact current follower reference path missing.");
                    Require(restNodes.TryGetValue(relative, out var referenceRest), "Exact rest follower reference path missing.");
                    binding.reference = reference;
                    binding.correction = referenceRest.worldToLocalMatrix * sourceMap * RawMatrix(node);
                    float error = Difference(e.nativeToReference, binding.correction);
                    report.maximumCorrectionError = Mathf.Max(report.maximumCorrectionError, error);
                    Require(e.followedReference == reference && error < 2e-5f && prepared.referenceName == raw.follow.targetNodeName
                        && prepared.referencePathId == raw.follow.targetSourceTransformPathId, "Follower reference/correction differs from independent FBX/source closure: " + raw.name);
                    Require(Same(e.positionOffset, follow == 1 ? raw.follow.positionOffsetWorld : raw.follow.localPositionRotatedByTargetQuaternion), "Follower offset changed.");
                    if (follow == 2) Require(Quaternion.Angle(e.parentRotationOffset, SourceEuler(V3(raw.follow.localRotationEulerDegrees))) < .001f, "Follower local rotation differs.");
                    report.sourceFollowerCount++;
                }
                bindings.Add(binding);
                CheckThat("saved source CAB/PPtr/settings/frame " + raw.name, true);
            }
            report.sourceLightCount = bindings.Count;
            Require(bindings.Count == 12 && report.sourceFollowerCount == 5 && bindings.Count(b => b.entry.requiresShadow) == 2, "Original light/follower/shadow coverage differs.");
            var animator = actor.GetComponent<Animator>(); Require(animator != null && animator.runtimeAnimatorController != null, "Saved animator missing.");
            var clips = animator.runtimeAnimatorController.animationClips.Distinct().OrderBy(c => c.name).ToArray();
            Require(clips.Length == 3 && clips.All(c => c != null && c.length > 0), "Expected three real clips."); animator.enabled = false;
            saved = Capture(renderers);
            foreach (var renderer in renderers)
            {
                var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block); block.SetFloat(Foreign, 17.25f); renderer.SetPropertyBlock(block);
                for (int index = 0; index < renderer.sharedMaterials.Length; index++)
                {
                    renderer.GetPropertyBlock(block, index);
                    if (index != 0 && block.isEmpty) continue;
                    block.SetFloat(Foreign, 29.5f); renderer.SetPropertyBlock(block, index);
                }
            }
            var cameraA = Camera.main; Require(cameraA != null, "Saved main camera missing.");
            var cameraB = NewObject("Punctual distance ordering camera").AddComponent<Camera>(); cameraB.enabled = false;
            cameraB.transform.position = new Vector3(4.25f, 2.75f, -6.5f);
            var firstPositions = new Dictionary<string, Vector3>(); var largestMotion = bindings.ToDictionary(b => b.entry.sourceId, _ => 0f);
            bool reordered = false;
            foreach (var clip in clips) foreach (float fraction in new[] { 0f, .137f, .413f, .811f })
            {
                foreach (var node in actualNodes) { var p = restPose[node.Key]; node.Value.localPosition = p.position; node.Value.localRotation = p.rotation; node.Value.localScale = p.scale; }
                float time = clip.length * fraction; clip.SampleAnimation(actor, time);
                var orderA = Resolve(bindings, sourceMap, cameraA.transform.position);
                foreach (var row in orderA)
                {
                    if (!firstPositions.TryGetValue(row.binding.entry.sourceId, out var first)) firstPositions[row.binding.entry.sourceId] = row.position;
                    else largestMotion[row.binding.entry.sourceId] = Mathf.Max(largestMotion[row.binding.entry.sourceId], Vector3.Distance(first, row.position));
                }
                foreach (var camera in new[] { cameraA, cameraB })
                {
                    var rows = Resolve(bindings, sourceMap, camera.transform.position);
                    if (camera == cameraB) reordered |= !rows.Select(r => r.binding.entry.sourceId).SequenceEqual(orderA.Select(r => r.binding.entry.sourceId));
                    publisher.Apply(camera);
                    var sample = new Sample { clip = clip.name, camera = camera == cameraA ? "saved main" : "independent ordering camera", time = time,
                        identityOrder = rows.Select(r => r.binding.entry.sourceId).ToArray() };
                    foreach (var renderer in renderers)
                    {
                        foreach (var level in EffectiveBlocks(renderer))
                        {
                            float error = VerifyBlock(level.block, rows, level.index < 0 ? 17.25f : 29.5f);
                            sample.maximumRecordError = Mathf.Max(sample.maximumRecordError, error); sample.checkedMpbLevels++;
                        }
                        report.sampledRendererCameraFrames++;
                    }
                    report.maximumRecordError = Mathf.Max(report.maximumRecordError, sample.maximumRecordError); report.samples.Add(sample);
                }
            }
            CheckThat("camera movement changes native distance ordering", reordered);
            CheckThat("all five source followers move across real clips", bindings.Where(b => b.reference != null).All(b => largestMotion[b.entry.sourceId] > 1e-5f));
            CheckThat("all seven static source positions remain unchanged", bindings.Where(b => b.reference == null).All(b => largestMotion[b.entry.sourceId] == 0));
            CheckThat("source scene translation is consistently rebased", firstPositions.Values.All(p => p.magnitude < 10));
            CheckThat("three clips / two cameras / 288 renderer frames", report.samples.Count == 24 && report.sampledRendererCameraFrames == 288);
        }

        static List<Resolved> Resolve(IEnumerable<Binding> bindings, Matrix4x4 sourceMap, Vector3 camera)
        {
            var rows = new List<Resolved>();
            foreach (var b in bindings)
            {
                var raw = b.raw; Vector3 position, forward;
                if (b.reference == null)
                {
                    position = sourceMap.MultiplyPoint3x4(V3(raw.sourceTransform.prefabRootRelativePosition));
                    forward = sourceMap.MultiplyVector(V3(raw.sourceTransform.authoredForwardPlusZ));
                }
                else
                {
                    Matrix4x4 frame = b.reference.localToWorldMatrix * b.correction;
                    Vector3 origin = frame.GetColumn(3);
                    if (raw.follow.followType == 0)
                    {
                        position = origin + sourceMap.MultiplyVector(V3(raw.follow.positionOffsetWorld));
                        forward = sourceMap.MultiplyVector(V3(raw.sourceTransform.authoredForwardPlusZ));
                    }
                    else
                    {
                        // Independent normalized basis application; do not call the
                        // publisher's Matrix4x4.rotation or follower implementation.
                        position = origin + Basis(frame, V3(raw.follow.localPositionRotatedByTargetQuaternion));
                        forward = Basis(frame, SourceEuler(V3(raw.follow.localRotationEulerDegrees)) * Vector3.forward);
                    }
                }
                rows.Add(new Resolved { binding = b, position = position, forward = forward, distance = (position - camera).sqrMagnitude });
            }
            return rows.OrderByDescending(r => r.binding.raw.cullingSource.m_LightPriority).ThenBy(r => r.distance).ToList();
        }

        static float VerifyBlock(MaterialPropertyBlock block, List<Resolved> rows, float sentinel)
        {
            Require(block.GetFloat(Foreign) == sentinel, "Publisher erased a foreign MPB property.");
            Require(block.GetVector(State) == new Vector4(1, rows.Count, 1, rows.Count(r => r.binding.raw.shadowSource.m_PlatformSpecificType.defaultParam != 0)), "Published state differs.");
            var records = block.GetVectorArray(Records); var metadata = block.GetVectorArray(Metadata);
            Require(records.Length == 256 && metadata.Length == 32, "Published array capacity changed.");
            float maximum = 0;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i]; var raw = row.binding.raw;
                float outer = Mathf.Cos(raw.spotAngleDegrees / 360f * Mathf.PI), inner = Mathf.Cos(raw.innerSpotAngleDegrees / 360f * Mathf.PI);
                Vector2 axis = EncodeSourceAxis(row.forward);
                Vector3 rgb = V3(row.binding.color.publishedRGBAtSourceSteadyAlpha1);
                var expected = new[] {
                    new Vector4(rgb.x,rgb.y,rgb.z,raw.nativeLightType==0?0:1),
                    new Vector4(row.position.x,row.position.y,row.position.z,1/raw.range),
                    new Vector4(axis.x,axis.y,raw.nativeLightType==0?outer:-1,raw.nativeLightType==0?1/(inner-outer):0),
                    new Vector4(0,0,raw.NPR.characterOnly?1:0,0), V4(raw.NPR.packedFloat4AtSteadyGroupAlpha1),
                    Vector4.zero,new Vector4(0,0,0,raw.NPR.falloffExponent),new Vector4(0,0,raw.sourceSpecularIntensity,0)};
                for (int record = 0; record < 8; record++)
                {
                    Vector4 actual = records[i * 8 + record];
                    if (record == 3)
                    {
                        int legacyBits = BitConverter.SingleToInt32Bits(actual.w);
                        if (legacyBits == raw.NPR.type) report.legacyRawNprMatchingBitCount++;
                        if (legacyBits == 0) report.legacyRawNprZeroBitCount++;
                        Require(metadata[i].z == raw.NPR.type, "Decoded numeric NPR identity changed through actual renderer/index MPB.");
                        report.numericNprComparisons++; actual.w = 0;
                    }
                    maximum = Mathf.Max(maximum, VectorError(actual, expected[record])); report.numericComparisons += 4;
                }
                maximum = Mathf.Max(maximum, VectorError(metadata[i], new Vector4(raw.shadowSource.m_PlatformSpecificType.defaultParam != 0 ? 1 : 0, raw.index, raw.NPR.type, row.binding.identityIndex)));
                report.numericComparisons += 4;
            }
            for (int i = rows.Count * 8; i < records.Length; i++) { Require(records[i] == Vector4.zero, "Unused packed record contains stale data."); report.numericComparisons += 4; }
            for (int i = rows.Count; i < metadata.Length; i++) { Require(metadata[i] == Vector4.zero, "Unused metadata contains stale data."); report.numericComparisons += 4; }
            Require(maximum < Tolerance, "Published record/metadata differs from independent raw-source replay: " + maximum.ToString("R"));
            return maximum;
        }

        static void SyntheticChecks()
        {
            var shader = Shader.Find("HoShader/Endfield/URP/Character"); Require(shader != null, "Production shader missing.");
            var material = Keep(new Material(shader));
            var owner = NewObject("Punctual lifecycle fixture");
            var target = NewObject("Punctual three-slot fixture").AddComponent<MeshRenderer>(); target.sharedMaterials = new[] { material, material, material };
            var extra = NewObject("Punctual removed target").AddComponent<MeshRenderer>(); extra.sharedMaterials = new[] { material };
            Seed(target, -1, 51); Seed(target, 0, 62); Seed(target, 1, 73); Seed(extra, -1, 84);
            var camera = NewObject("Punctual lifecycle camera").AddComponent<Camera>(); camera.enabled = false;
            var reference = NewObject("Punctual generated reference").transform;
            reference.position = new Vector3(.25f, .5f, -.75f); reference.rotation = Quaternion.Euler(17, -36, 11);
            var publisher = owner.AddComponent<EndfieldPunctualPublisher>();
            publisher.sourceEvidence = "Generated independent numeric fixture"; publisher.orderEvidence = "Generated priority/distance fixture";
            publisher.verifiedPriorityDistanceSort = true; publisher.targetRenderers = new Renderer[] { target, extra };
            publisher.sourceToWorld = Matrix4x4.TRS(new Vector3(1.3f, -.4f, 2.1f), Quaternion.Euler(-13, 41, 9), Vector3.one);
            var lights = Enumerable.Range(0, 5).Select(i => new EndfieldPunctualPublisher.Entry { sourceId = "generated-" + i,
                kind = i % 2 == 0 ? EndfieldPunctualPublisher.Kind.Spot : EndfieldPunctualPublisher.Kind.Point,
                nprKind = (EndfieldPunctualPublisher.NprKind)i, priority = i % 2, publishedRGB = new Vector3(.11f + i * .07f, .23f, .31f),
                range = 2 + i, falloffExponent = -.25f + i * .5f, specularMultiplier = .4f + i, npr = new Vector4(.13f, .27f, .39f, .51f),
                cosineOuter = .7f, inverseCosineGap = 3.5f, characterOnly = i % 2 == 0, requiresShadow = i == 3,
                shadowVisibilitySlice = i, authoredSourcePosition = new Vector3(.3f * i, .2f * i, -.47f * i),
                authoredSourceForward = new Vector3(.3f, .2f, 1).normalized }).ToArray();
            publisher.lights = lights; publisher.Apply(camera);
            CheckThat("generated five-type publication reaches renderer and existing slots", EnabledAtAllLevels(target) && EnabledAtAllLevels(extra) && publisher.LastPublishedCount == 5);
            for (int level = -1; level <= 1; level++)
            {
                var block = Block(target, level); var records = block.GetVectorArray(Records); var metadata = block.GetVectorArray(Metadata);
                Require(metadata.Length == 32 && records.Length == 256, "Generated array transport missing.");
                for (int i = 0; i < 5; i++) Require(metadata[i].z == (int)lights[(int)metadata[i].w].nprKind, "Generated numeric NPR transport changed.");
            }
            CheckThat("all five numeric NPR identities survive actual MPB vector arrays", true);
            CheckThat("empty material-index slot remains empty", Block(target, 2).isEmpty);
            CheckForeign(target, extra);
            var firstOrder = CheckGeneratedSort(publisher, target, camera);
            camera.transform.position = new Vector3(8, 0, 10); publisher.Apply(camera);
            var secondOrder = CheckGeneratedSort(publisher, target, camera);
            CheckThat("generated nonzero priority remains ahead of nearer lower priority", true);
            CheckThat("generated current camera changes distance ordering", !firstOrder.SequenceEqual(secondOrder));
            camera.transform.position = Vector3.zero;
            var correction = Matrix4x4.TRS(new Vector3(.13f, -.21f, .34f), Quaternion.Euler(-7, 23, 16), Vector3.one);
            var follower = lights[0]; follower.followedReference = reference; follower.nativeToReference = correction;
            follower.positionOffset = new Vector3(.17f, -.29f, .43f); follower.parentRotationOffset = SourceEuler(new Vector3(13, -29, 7));
            follower.follow = EndfieldPunctualPublisher.FollowMode.ParentWithoutScale; publisher.Apply(camera);
            CheckGeneratedFollower(publisher, target, follower, reference, correction);
            reference.position += new Vector3(-.41f, .37f, .19f); reference.rotation = Quaternion.Euler(-19, 27, 43); publisher.Apply(camera);
            CheckGeneratedFollower(publisher, target, follower, reference, correction);
            CheckThat("parent follower consumes live pose and fixed source correction", true);
            follower.follow = EndfieldPunctualPublisher.FollowMode.FixedWorldOffset; publisher.Apply(camera);
            CheckGeneratedFollower(publisher, target, follower, reference, correction);
            reference.rotation = Quaternion.Euler(41, -72, -15); publisher.Apply(camera);
            CheckGeneratedFollower(publisher, target, follower, reference, correction);
            CheckThat("fixed-world follower rotates only its source-space offset mapping", true);
            follower.follow = EndfieldPunctualPublisher.FollowMode.Static; follower.followedReference = null;
            follower.nativeToReference = Matrix4x4.identity; follower.positionOffset = Vector3.zero; follower.parentRotationOffset = Quaternion.identity; publisher.Apply(camera);
            publisher.targetRenderers = new Renderer[] { target }; publisher.Apply(camera);
            CheckThat("removed target is explicitly cleared", Block(extra, -1).GetVector(State) == Vector4.zero && Block(extra, -1).GetFloat(Foreign) == 84);
            publisher.targetRenderers = new Renderer[] { target, extra }; publisher.Apply(camera);
            Action<string, Action, Action> reject = (name, mutate, restore) =>
            {
                try
                {
                    mutate(); publisher.Apply(camera);
                    CheckThat(name, !EnabledAtAllLevels(target) && !EnabledAtAllLevels(extra) && publisher.LastPublishedCount == 0);
                    Require(AllBlocks(target).All(b => b.GetVector(State) == Vector4.zero) && AllBlocks(extra).All(b => b.GetVector(State) == Vector4.zero), "Rejected publication left an effective MPB enabled.");
                    CheckForeign(target, extra); report.negativeControls++;
                }
                finally { restore(); publisher.Apply(camera); Require(EnabledAtAllLevels(target) && publisher.LastPublishedCount == 5, "Negative control did not recover: " + name); }
            };
            reject("duplicate identities fail closed", () => lights[1].sourceId = lights[0].sourceId, () => lights[1].sourceId = "generated-1");
            reject("empty identity fails closed", () => lights[0].sourceId = " ", () => lights[0].sourceId = "generated-0");
            reject("null source entry fails closed", () => publisher.lights = new EndfieldPunctualPublisher.Entry[] { null }, () => publisher.lights = lights);
            var rgb0 = lights[0].publishedRGB;
            reject("nonfinite native RGB fails closed", () => lights[0].publishedRGB = new Vector3(float.NaN, 1, 1), () => lights[0].publishedRGB = rgb0);
            reject("zero range fails closed", () => lights[0].range = 0, () => lights[0].range = 2);
            reject("invalid NPR identity fails closed", () => lights[0].nprKind = (EndfieldPunctualPublisher.NprKind)5, () => lights[0].nprKind = EndfieldPunctualPublisher.NprKind.Default);
            reject("missing source evidence fails closed", () => publisher.sourceEvidence = null, () => publisher.sourceEvidence = "Generated independent numeric fixture");
            reject("missing sort evidence fails closed", () => publisher.orderEvidence = null, () => publisher.orderEvidence = "Generated priority/distance fixture");
            reject("unverified sort fails closed", () => publisher.verifiedPriorityDistanceSort = false, () => publisher.verifiedPriorityDistanceSort = true);
            Matrix4x4 sourceMap = publisher.sourceToWorld;
            reject("reflected coordinate frame fails closed", () => publisher.sourceToWorld = Matrix4x4.Scale(new Vector3(-1, 1, 1)), () => publisher.sourceToWorld = sourceMap);
            reject("nonfinite coordinate frame fails closed", () => { var m = sourceMap; m.m03 = float.NaN; publisher.sourceToWorld = m; }, () => publisher.sourceToWorld = sourceMap);
            reject("over-capacity input fails closed", () => publisher.lights = Enumerable.Repeat(lights[0], 33).ToArray(), () => publisher.lights = lights);
            reject("missing follower fails closed", () => lights[0].follow = EndfieldPunctualPublisher.FollowMode.FixedWorldOffset, () => lights[0].follow = EndfieldPunctualPublisher.FollowMode.Static);
            reject("scaled follower frame fails closed", () => { lights[0].follow = EndfieldPunctualPublisher.FollowMode.ParentWithoutScale; lights[0].followedReference = reference; reference.localScale = new Vector3(2, 1, 1); },
                () => { reference.localScale = Vector3.one; lights[0].followedReference = null; lights[0].follow = EndfieldPunctualPublisher.FollowMode.Static; });
            reject("nonfinite follower offset fails closed", () => lights[0].positionOffset = new Vector3(float.PositiveInfinity, 0, 0), () => lights[0].positionOffset = Vector3.zero);
            publisher.Apply(null);
            CheckThat("missing current camera clears all effective MPBs", AllBlocks(target).All(b => b.GetVector(State) == Vector4.zero) && AllBlocks(extra).All(b => b.GetVector(State) == Vector4.zero));
            report.negativeControls++; publisher.Apply(camera);
            // Exact symmetric inputs exercise the unresolved Fog tie rejection,
            // without a floating-point rotation making the two distances unequal.
            publisher.sourceToWorld = Matrix4x4.identity; camera.transform.position = Vector3.zero;
            var tieA = new EndfieldPunctualPublisher.Entry { sourceId = "tie-fog", kind = EndfieldPunctualPublisher.Kind.Point,
                nprKind = EndfieldPunctualPublisher.NprKind.Fog, authoredSourcePosition = Vector3.left };
            var tieB = new EndfieldPunctualPublisher.Entry { sourceId = "tie-default", kind = EndfieldPunctualPublisher.Kind.Point,
                nprKind = EndfieldPunctualPublisher.NprKind.Default, authoredSourcePosition = Vector3.right };
            publisher.lights = new[] { tieA, tieB }; publisher.Apply(camera);
            CheckThat("equal-key Fog order is rejected rather than invented", AllBlocks(target).All(b => b.GetVector(State) == Vector4.zero) && publisher.LastPublicationStatus.Contains("Fog"));
            report.negativeControls++; publisher.lights = lights; publisher.sourceToWorld = sourceMap; publisher.Apply(camera);
            publisher.enabled = false;
            CheckThat("OnDisable clears actual renderer/index state", AllBlocks(target).All(b => b.GetVector(State) == Vector4.zero) && AllBlocks(extra).All(b => b.GetVector(State) == Vector4.zero)); CheckForeign(target, extra);
            publisher.enabled = true; publisher.Apply(camera);
            CheckThat("OnEnable permits clean republish", EnabledAtAllLevels(target) && EnabledAtAllLevels(extra));
            Object.DestroyImmediate(publisher);
            CheckThat("OnDestroy clears actual renderer/index state", AllBlocks(target).All(b => b.GetVector(State) == Vector4.zero) && AllBlocks(extra).All(b => b.GetVector(State) == Vector4.zero)); CheckForeign(target, extra);
            CheckThat("negative controls executed with recovery", report.negativeControls >= 17);
        }

        static int[] CheckGeneratedSort(EndfieldPunctualPublisher publisher, Renderer target, Camera camera)
        {
            var expected = publisher.lights.Select((entry, index) => new { entry, index,
                distance = (publisher.sourceToWorld.MultiplyPoint3x4(entry.authoredSourcePosition) - camera.transform.position).sqrMagnitude })
                .OrderByDescending(e => e.entry.priority).ThenBy(e => e.distance).Select(e => e.index).ToArray();
            foreach (var block in AllBlocks(target))
            {
                var metadata = block.GetVectorArray(Metadata); var records = block.GetVectorArray(Records);
                Require(metadata.Take(expected.Length).Select(m => (int)m.w).SequenceEqual(expected), "Generated priority/current-camera sort differs.");
                for (int i = 0; i < expected.Length; i++)
                {
                    var entry = publisher.lights[expected[i]];
                    var position = publisher.sourceToWorld.MultiplyPoint3x4(entry.authoredSourcePosition);
                    Require(VectorError(records[i * 8 + 1], new Vector4(position.x, position.y, position.z, 1 / entry.range)) < Tolerance,
                        "Generated rigid source-to-world position differs.");
                }
            }
            return expected;
        }

        static void CheckGeneratedFollower(EndfieldPunctualPublisher publisher, Renderer target, EndfieldPunctualPublisher.Entry entry,
            Transform reference, Matrix4x4 correction)
        {
            Matrix4x4 frame = reference.localToWorldMatrix * correction;
            Vector3 origin = frame.GetColumn(3);
            Vector3 expectedPosition = origin + (entry.follow == EndfieldPunctualPublisher.FollowMode.FixedWorldOffset
                ? publisher.sourceToWorld.MultiplyVector(entry.positionOffset) : Basis(frame, entry.positionOffset));
            Vector3 expectedForward = entry.follow == EndfieldPunctualPublisher.FollowMode.FixedWorldOffset
                ? publisher.sourceToWorld.MultiplyVector(entry.authoredSourceForward) : Basis(frame, entry.parentRotationOffset * Vector3.forward);
            Vector2 axis = EncodeSourceAxis(expectedForward);
            int identity = Array.IndexOf(publisher.lights, entry);
            foreach (var block in AllBlocks(target))
            {
                var metadata = block.GetVectorArray(Metadata); var records = block.GetVectorArray(Records);
                int index = Enumerable.Range(0, publisher.lights.Length).Single(i => (int)metadata[i].w == identity);
                Require(VectorError(records[index * 8 + 1], new Vector4(expectedPosition.x, expectedPosition.y, expectedPosition.z, 1 / entry.range)) < Tolerance
                    && Mathf.Abs(records[index * 8 + 2].x - axis.x) < Tolerance && Mathf.Abs(records[index * 8 + 2].y - axis.y) < Tolerance,
                    "Generated follower position/forward differs from independent normalized-basis replay.");
            }
        }

        static Vector3 Basis(Matrix4x4 frame, Vector3 value) => ((Vector3)frame.GetColumn(0)).normalized * value.x
            + ((Vector3)frame.GetColumn(1)).normalized * value.y + ((Vector3)frame.GetColumn(2)).normalized * value.z;
        static Quaternion SourceEuler(Vector3 degrees) => Quaternion.AngleAxis(degrees.y, Vector3.up) * Quaternion.AngleAxis(degrees.x, Vector3.right) * Quaternion.AngleAxis(degrees.z, Vector3.forward);
        static Vector2 EncodeSourceAxis(Vector3 f)
        {
            float denominator = Mathf.Abs(f.x) + Mathf.Abs(f.y) + Mathf.Abs(f.z);
            float x = f.x / denominator, y = f.y / denominator, z = f.z / denominator;
            float fold = Mathf.Min(1, Mathf.Max(0, (.5f - x * .5f) + y * .5f));
            return new Vector2(z >= 0 ? Mathf.Abs(fold) : -Mathf.Abs(fold), y + x);
        }
        static Blocks[] Capture(IEnumerable<Renderer> renderers) => renderers.Select(r =>
        {
            var result = new Blocks { renderer = r, whole = new MaterialPropertyBlock(), slots = new MaterialPropertyBlock[r.sharedMaterials.Length] };
            r.GetPropertyBlock(result.whole);
            for (int i = 0; i < result.slots.Length; i++) { result.slots[i] = new MaterialPropertyBlock(); r.GetPropertyBlock(result.slots[i], i); }
            return result;
        }).ToArray();
        static IEnumerable<(int index, MaterialPropertyBlock block)> EffectiveBlocks(Renderer renderer)
        {
            yield return (-1, Block(renderer, -1));
            for (int i = 0; i < renderer.sharedMaterials.Length; i++) { var b = Block(renderer, i); if (!b.isEmpty) yield return (i, b); }
        }
        static IEnumerable<MaterialPropertyBlock> AllBlocks(Renderer renderer) => EffectiveBlocks(renderer).Select(row => row.block);
        static MaterialPropertyBlock Block(Renderer renderer, int index)
        { var block = new MaterialPropertyBlock(); if (index < 0) renderer.GetPropertyBlock(block); else renderer.GetPropertyBlock(block, index); return block; }
        static void Seed(Renderer renderer, int index, float sentinel)
        { var block = new MaterialPropertyBlock(); block.SetFloat(Foreign, sentinel); if (index < 0) renderer.SetPropertyBlock(block); else renderer.SetPropertyBlock(block, index); }
        static bool EnabledAtAllLevels(Renderer renderer) => AllBlocks(renderer).All(b => b.GetVector(State).x == 1);
        static void CheckForeign(Renderer target, Renderer extra)
        {
            Require(Block(target, -1).GetFloat(Foreign) == 51 && Block(target, 0).GetFloat(Foreign) == 62 && Block(target, 1).GetFloat(Foreign) == 73
                && Block(extra, -1).GetFloat(Foreign) == 84 && Block(target, 2).isEmpty, "Publication/lifecycle changed foreign MPBs or empty slot.");
        }
        static Matrix4x4 RawMatrix(RawNode n) => new Matrix4x4(V4(n.nativeWorldColumnX, 0), V4(n.nativeWorldColumnY, 0), V4(n.nativeWorldColumnZ, 0), V4(n.nativeWorldPosition, 1));
        static Matrix4x4 Matrix(float[] a) { Require(a?.Length == 16, "Expected column-major float4x4."); var m = new Matrix4x4(); for (int i = 0; i < 16; i++) m[i] = a[i]; return m; }
        static Vector3 V3(float[] a) { Require(a?.Length == 3, "Expected float3."); return new Vector3(a[0], a[1], a[2]); }
        static Vector4 V4(float[] a) { Require(a?.Length == 4, "Expected float4."); return new Vector4(a[0], a[1], a[2], a[3]); }
        static Vector4 V4(float[] a, float w) { var v = V3(a); return new Vector4(v.x, v.y, v.z, w); }
        static bool Same(Vector3 v, float[] a) => a?.Length == 3 && v.x == a[0] && v.y == a[1] && v.z == a[2];
        static bool Same(Vector4 v, float[] a) => a?.Length == 4 && v.x == a[0] && v.y == a[1] && v.z == a[2] && v.w == a[3];
        static float VectorError(Vector4 a, Vector4 b)
        { float maximum = 0; for (int i = 0; i < 4; i++) { Require(Finite(a[i]) && Finite(b[i]), "Nonfinite numeric comparison."); maximum = Mathf.Max(maximum, Mathf.Abs(a[i] - b[i])); } return maximum; }
        static float Difference(Matrix4x4 a, Matrix4x4 b)
        { float maximum = 0; for (int i = 0; i < 16; i++) { Require(Finite(a[i]) && Finite(b[i]), "Nonfinite matrix comparison."); maximum = Mathf.Max(maximum, Mathf.Abs(a[i] - b[i])); } return maximum; }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static T Read<T>(string path) => JsonUtility.FromJson<T>(File.ReadAllText(path));
        static string Hash(string path) { using (var sha = SHA256.Create()) using (var file = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", ""); }
        static bool EqualHash(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        static T Keep<T>(T value) where T : Object { owned.Add(value); return value; }
        static GameObject NewObject(string name) => Keep(new GameObject(name) { hideFlags = HideFlags.HideAndDontSave });
        static void Require(bool condition, string reason) { if (!condition) throw new InvalidDataException(reason); }
        static void CheckThat(string name, bool passed, string detail = "") => report.checks.Add(new Check { name = name, passed = passed, detail = detail });
    }
}
