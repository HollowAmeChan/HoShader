using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Explicit source checks for the sole local Endministrator preview.</summary>
    public static class EndfieldEndministratorEffectPlaybackChecks
    {
        [Serializable] sealed class Sample
        {
            public float normalized, seconds, maximumDelta;
            public int cues, particles, enabledRenderers, changedPixels;
            public bool finite, featureExecuted, sourceInputsVerified;
            public string image, status;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-endministrator-overview04-playback-v1", error;
            public string scene = EndfieldEndministratorEffectSetup.ScenePath;
            public string boundary = "Saved normal Viewer, overview04 only. Exact source PS delays and native materials/meshes; explicit Viewer attachment/clock adapters. Not original whole-frame, full source-sequence or native post parity.";
            public bool passed, savedBindingValid, pausedStable, rewindStable, motionSwitchClears, characterSwitchClears, originalParticleDelayVerified, materialCoverageComplete;
            public int visibleSamples;
            public float bodyDuration;
            public List<Sample> samples = new List<Sample>();
            public List<MaterialCoverage> materialCoverage = new List<MaterialCoverage>();
        }
        [Serializable] sealed class MaterialCoverage
        {
            public string asset, name, bestOmissionImage;
            public int renderers, samplesWithParticles, nonzeroSamples, maximumChangedPixels;
            public float maximumDelta, bestTime;
        }

        public static void SourcesBatch()
        {
            try
            {
                EndfieldEndministratorEffectProbe.Run();
                EndfieldEndministratorEffectMaterials.RunBatch();
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1); else throw;
            }
        }

        public static void InstallCheckAndBuildBatch()
        {
            try
            {
                string output = Results();
                if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any())
                    throw new IOException("Preserve existing Endministrator validation evidence; choose a new directory.");
                Directory.CreateDirectory(output);
                if (!EndfieldEffectTimelineProbe.Check()) throw new InvalidDataException("Effect adapter regression failed.");
                var assets = EndfieldEndministratorEffectAssets.Build(Path.Combine(output, "AssetBuild"));
                EndfieldEndministratorEffectSetup.Install(assets.prefabPath, Path.Combine(output, "SceneSetup"));
                if (!Check(output)) { if (Application.isBatchMode) EditorApplication.Exit(1); return; }
                HoShader.ZMD.Tests.EndfieldPlayerBuild.Build();
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1); else throw;
            }
        }

        public static void RunBatch()
        {
            string output = Results();
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any()) throw new IOException("Use an empty validation output.");
            Directory.CreateDirectory(output);
            bool passed = Check(output);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        static string Results() => Path.GetFullPath(Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_EFFECT_PLAYBACK_RESULTS")
            ?? "TestResults/EndministratorEffects/Overview04Playback");

        static bool Check(string output)
        {
            var report = new Report();
            var errors = new List<string>();
            void OnLog(string message, string trace, LogType type)
            { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) errors.Add(message); }
            Application.logMessageReceived += OnLog;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Require the saved D3D11 configuration.");
                var scene = EditorSceneManager.OpenScene(EndfieldEndministratorEffectSetup.ScenePath, OpenSceneMode.Single);
                var viewer = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<EndfieldViewerController>(true)).Single();
                int index = Array.FindIndex(viewer.characters, a => a?.definition?.characterId == EndfieldEndministratorEffectSetup.CharacterId);
                Need(index >= 0 && viewer.SelectCharacter(index), "Normal Viewer cannot select Endministrator.");
                var actor = viewer.Character;
                var timeline = actor.root.GetComponent<EndfieldEffectTimeline>();
                var binding = actor.root.GetComponent<EndfieldEffectBinding>();
                var camera = actor.controls.previewCamera;
                var stage = camera.GetComponent<EndfieldEffectStage>();
                report.savedBindingValid = binding != null && binding.IsValid && timeline != null && timeline.cues.Length == 2
                    && timeline.cues.Count(c => c != null && c.previewEnabled) == 1
                    && stage != null && stage.visualEnabled && EndfieldEffectPlayerProbe.EndministratorSourceInputs(timeline)
                    && EndfieldEndministratorEffectSetup.RendererData(camera).rendererFeatures.OfType<EndfieldEffectRendererFeature>().Count() == 1;
                Need(report.savedBindingValid, "Saved exact source binding/stage/Feature contract missing.");
                int motion = Array.FindIndex(actor.definition.motions, m => m?.id == EndfieldEndministratorEffectSetup.MotionId);
                Need(motion >= 0 && viewer.PlayMotion(motion), "Normal Viewer cannot play overview body motion.");
                viewer.SetPaused(true);
                report.bodyDuration = actor.definition.motions[motion].clip.length;
                var late = typeof(EndfieldEffectTimeline).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?? throw new MissingMethodException("Effect timeline update missing.");
                var target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGBHalf) { name = "Endministrator normal Viewer FX proof", antiAliasing = 1 };
                var hdr = new Texture2D(960, 540, TextureFormat.RGBAFloat, false);
                var png = new Texture2D(960, 540, TextureFormat.RGBA32, false);
                var old = camera.targetTexture; var active = RenderTexture.active;
                try
                {
                    camera.targetTexture = target;
                    // Burst-only source: include its short live window and
                    // retain two pre-delay and two post-lifetime empty samples.
                    foreach (float normalized in new[] { .1f, .4f, .5f, .6f, .7f, .8f, .95f })
                    {
                        viewer.Seek(normalized); late.Invoke(timeline, null); stage.visualEnabled = true;
                        int before = stage.ExecutedRenderCount;
                        Render(camera, target); Render(camera, target);
                        var on = Read(target, hdr);
                        string label = normalized.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                        string image = Path.Combine(output, "effect-" + label + ".png"); Save(target, png, image);
                        var sample = new Sample { normalized = normalized, seconds = normalized * report.bodyDuration,
                            cues = timeline.ActiveCueCount, particles = timeline.ActiveParticleCount,
                            enabledRenderers = timeline.effectContainer.GetComponentsInChildren<Renderer>().Count(r => r.enabled),
                            finite = on.All(Finite), featureExecuted = stage.ExecutedRenderCount > before && stage.LastExecutedCameraInstanceId == camera.GetInstanceID(),
                            sourceInputsVerified = EndfieldEffectPlayerProbe.EndministratorSourceInputs(timeline) && EndfieldEffectPlayerProbe.SourceClockMatches(timeline), image = image, status = timeline.LastStatus };
                        stage.visualEnabled = false; Render(camera, target); Render(camera, target);
                        var off = Read(target, hdr); Save(target, png, Path.Combine(output, "no-effect-" + label + ".png"));
                        sample.finite &= off.All(Finite);
                        for (int i = 0; i < on.Length; i++)
                        {
                            float delta = Mathf.Max(Mathf.Abs(on[i].r - off[i].r), Mathf.Max(Mathf.Abs(on[i].g - off[i].g), Mathf.Abs(on[i].b - off[i].b)));
                            if (delta > .002f) sample.changedPixels++;
                            sample.maximumDelta = Mathf.Max(sample.maximumDelta, delta);
                        }
                        report.samples.Add(sample); stage.visualEnabled = true;
                    }
                    CheckMaterialContributions(viewer, timeline, late, camera, target, hdr, png, report, output);
                    viewer.Seek(.6f); late.Invoke(timeline, null); string half = ParticleState(timeline);
                    late.Invoke(timeline, null); report.pausedStable = actor.controls.paused && half == ParticleState(timeline);
                    viewer.Seek(.85f); late.Invoke(timeline, null); viewer.Seek(.6f); late.Invoke(timeline, null);
                    report.rewindStable = half == ParticleState(timeline);
                    int otherMotion = Array.FindIndex(actor.definition.motions, m => m != null && m.IsPlayable && m.id != EndfieldEndministratorEffectSetup.MotionId);
                    Need(otherMotion >= 0 && viewer.PlayMotion(otherMotion), "Alternative body motion unavailable.");
                    viewer.SetPaused(true); late.Invoke(timeline, null);
                    report.motionSwitchClears = timeline.ActiveCueCount == 0 && timeline.cues.All(c => !c.root.activeSelf);
                    Need(viewer.PlayMotion(motion), "Cannot restart effect motion before actor cleanup check.");
                    viewer.SetPaused(true); viewer.Seek(.6f); late.Invoke(timeline, null);
                    Need(timeline.ActiveCueCount == 1 && timeline.ActiveParticleCount > 0, "Actor cleanup check requires a live restarted effect.");
                    int otherActor = Array.FindIndex(viewer.characters, a => a != actor && a != null && a.IsAvailable);
                    Need(otherActor >= 0 && viewer.SelectCharacter(otherActor), "Alternative actor unavailable.");
                    // A disabled actor makes descendants inactive in hierarchy;
                    // their authored activeSelf values remain serialized.
                    report.characterSwitchClears = !actor.root.activeInHierarchy && timeline.ActiveCueCount == 0 && timeline.cues.All(c => !c.root.activeInHierarchy);
                }
                finally
                {
                    stage.visualEnabled = true; camera.targetTexture = old; RenderTexture.active = active;
                    Object.DestroyImmediate(hdr); Object.DestroyImmediate(png); target.Release(); Object.DestroyImmediate(target);
                }
                report.visibleSamples = report.samples.Count(s => s.changedPixels > 8 && s.particles > 0);
                report.originalParticleDelayVerified = report.samples.Where(s => s.seconds < 2.57f).All(s => s.particles == 0 && s.changedPixels == 0)
                    && report.samples.Count(s => s.seconds >= 2.57f && s.particles > 0 && s.changedPixels > 8) >= 3;
                report.materialCoverageComplete = report.materialCoverage.Count == 11 && report.materialCoverage.Sum(m => m.renderers) == 13
                    && report.materialCoverage.All(m => m.samplesWithParticles > 0 && m.nonzeroSamples > 0);
                report.passed = report.savedBindingValid && report.samples.Count == 7 && report.visibleSamples >= 3 && report.originalParticleDelayVerified
                    && report.materialCoverageComplete && report.pausedStable && report.rewindStable && report.motionSwitchClears && report.characterSwitchClears
                    && report.samples.All(s => s.finite && s.featureExecuted && s.cues == 1 && s.sourceInputsVerified) && errors.Count == 0;
                if (errors.Count != 0) report.error = string.Join("\n", errors.Distinct());
            }
            catch (Exception error) { report.error = error.ToString(); }
            File.WriteAllText(Path.Combine(output, "endministrator-effect-playback.json"), JsonUtility.ToJson(report, true));
            Debug.Log("ENDFIELD_ENDMINISTRATOR_EFFECT_PLAYBACK " + (report.passed ? "PASS" : "FAIL"));
            Application.logMessageReceived -= OnLog;
            return report.passed;
        }
        static void Render(Camera c, RenderTexture t) => RenderPipeline.SubmitRenderRequest(c, new UniversalRenderPipeline.SingleCameraRequest { destination = t });
        static void CheckMaterialContributions(EndfieldViewerController viewer, EndfieldEffectTimeline timeline, MethodInfo late,
            Camera camera, RenderTexture target, Texture2D hdr, Texture2D png, Report report, string output)
        {
            var renderers = timeline.cues.Where(c => c != null && c.previewEnabled && c.root != null)
                .SelectMany(c => c.root.GetComponentsInChildren<Renderer>(true)).ToArray();
            Need(renderers.All(r => r.sharedMaterials.Length == 1), "Per-material omission requires exact single-slot source renderers.");
            var materials = renderers.Select(r => r.sharedMaterial).Distinct().ToArray();
            var rows = materials.ToDictionary(m => m, m => new MaterialCoverage { asset = AssetDatabase.GetAssetPath(m), name = m.name,
                renderers = renderers.Count(r => r.sharedMaterial == m) });
            foreach (float seconds in new[] { 2.62f, 2.82f, 2.92f, 3.02f, 3.12f, 3.32f, 3.62f, 4.02f, 4.52f, 5.02f, 5.52f })
            {
                viewer.Seek(seconds / report.bodyDuration); late.Invoke(timeline, null);
                Render(camera, target); Render(camera, target); var all = Read(target, hdr);
                Need(all.All(Finite), "Non-finite full material-coverage sample.");
                foreach (var material in materials)
                {
                    var row = rows[material];
                    var group = renderers.Where(r => r.sharedMaterial == material && r.enabled && r.gameObject.activeInHierarchy).ToArray();
                    if (!group.Any(r => r.GetComponent<ParticleSystem>()?.particleCount > 0)) continue;
                    row.samplesWithParticles++;
                    try
                    {
                        foreach (var r in group) r.enabled = false;
                        Render(camera, target); Render(camera, target); var omitted = Read(target, hdr);
                        Need(omitted.All(Finite), "Non-finite omitted material-coverage sample.");
                        int changed = 0; float maximum = 0;
                        for (int i = 0; i < all.Length; i++)
                        {
                            float delta = Mathf.Max(Mathf.Abs(all[i].r - omitted[i].r), Mathf.Max(Mathf.Abs(all[i].g - omitted[i].g), Mathf.Abs(all[i].b - omitted[i].b)));
                            if (delta > .002f) changed++; maximum = Mathf.Max(maximum, delta);
                        }
                        if (changed > 0) row.nonzeroSamples++;
                        row.maximumDelta = Mathf.Max(row.maximumDelta, maximum);
                        if (changed > row.maximumChangedPixels)
                        {
                            row.maximumChangedPixels = changed; row.bestTime = seconds;
                            row.bestOmissionImage = Path.Combine(output, "omit-" + AssetDatabase.AssetPathToGUID(row.asset) + ".png");
                            Save(target, png, row.bestOmissionImage);
                        }
                    }
                    finally { foreach (var r in group) r.enabled = true; }
                }
            }
            report.materialCoverage = materials.Select(m => rows[m]).ToList();
        }
        static Color[] Read(RenderTexture target, Texture2D read)
        { RenderTexture.active = target; read.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); read.Apply(false, false); return read.GetPixels(); }
        static void Save(RenderTexture target, Texture2D png, string path)
        { RenderTexture.active = target; png.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); png.Apply(false, false); File.WriteAllBytes(path, png.EncodeToPNG()); }
        static bool Finite(Color c) => Finite(c.r) && Finite(c.g) && Finite(c.b) && Finite(c.a);
        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        static string ParticleState(EndfieldEffectTimeline timeline)
        {
            var result = new System.Text.StringBuilder();
            foreach (var system in timeline.effectContainer.GetComponentsInChildren<ParticleSystem>(true))
            {
                var particles = new ParticleSystem.Particle[system.particleCount]; int count = system.GetParticles(particles);
                result.Append(system.GetInstanceID()).Append(':').Append(count);
                for (int i = 0; i < count; i++) result.Append('|').Append(particles[i].randomSeed).Append(',')
                    .Append(particles[i].position.ToString("R")).Append(',').Append(particles[i].remainingLifetime.ToString("R"));
            }
            var block = new MaterialPropertyBlock();
            foreach (var renderer in timeline.effectContainer.GetComponentsInChildren<Renderer>(true))
            {
                block.Clear(); renderer.GetPropertyBlock(block);
                result.Append("|clock:").Append(renderer.GetInstanceID()).Append(':').Append(block.GetFloat("_EffectTime").ToString("R"));
            }
            return result.ToString();
        }
        static void Need(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }
    }
}
