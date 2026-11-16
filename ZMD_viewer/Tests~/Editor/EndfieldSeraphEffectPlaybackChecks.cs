using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HoShader.ZMD.Viewer;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Runs the saved Viewer actor through its real effect timeline and camera.</summary>
    public static class EndfieldSeraphEffectPlaybackChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        static readonly float[] Samples = { .05f, .25f, .5f, .75f, .95f };

        [Serializable]
        sealed class Sample
        {
            public float normalized, motionSeconds;
            public int activeCues, activeParticles, enabledRenderers, nonBlackPixels, stageFrame, effectChangedPixels;
            public float maximumEffectDelta;
            public bool finite, featureExecuted, expectedActive;
            public string image, status;
        }

        [Serializable]
        sealed class Report
        {
            public string schema = "zmd-seraph-effect-playback-v1", scene = ScenePath, error;
            public bool passed, bindingValid, stageValid, featureValid, pausedStable, rewindStable, motionSwitchClears, dualStageSelectionVerified;
            public int samples, nonBlackSampleCount, visibleEffectSampleCount;
            public int beforeDoFChangedPixels, afterDoFChangedPixels;
            public int compiledEffectPasses;
            public float dualStageMaximumDelta, wrongStageMaximumDelta;
            public float bodyDuration, effectDuration;
            public List<Sample> observations = new List<Sample>();
        }

        static UniversalRendererData RendererData(Camera camera)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (pipeline == null) throw new InvalidDataException("Require the saved URP asset.");
            var pipelineSerialized = new SerializedObject(pipeline);
            var additional = new SerializedObject(camera.GetUniversalAdditionalCameraData());
            int selected = additional.FindProperty("m_RendererIndex").intValue;
            if (selected < 0) selected = pipelineSerialized.FindProperty("m_DefaultRendererIndex").intValue;
            var list = pipelineSerialized.FindProperty("m_RendererDataList");
            if (list == null || selected < 0 || selected >= list.arraySize) throw new InvalidDataException("Camera renderer index is invalid.");
            return list.GetArrayElementAtIndex(selected).objectReferenceValue as UniversalRendererData
                ?? throw new InvalidDataException("Camera renderer data is missing.");
        }
        public static void InstallAndRunBatch()
        {
            try
            {
                HoShader.ZMD.Viewer.Editor.EndfieldSeraphEffectSetup.InstallMenu();
                RunBatch();
            }
            catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); else throw; }
        }
        public static void RunBatch() => Run(true);

        public static void CheckAndBuildBatch()
        {
            try
            {
                if (!Run(false)) { EditorApplication.Exit(1); return; }
                HoShader.ZMD.Tests.EndfieldPlayerBuild.Build();
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); else throw; }
        }

        public static void InstallCheckAndBuildBatch()
        {
            try
            {
                HoShader.ZMD.Viewer.Editor.EndfieldSeraphEffectSetup.InstallMenu();
                CheckAndBuildBatch();
            }
            catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); else throw; }
        }

        public static void CheckSourcesAndBuildBatch()
        {
            try
            {
                EndfieldEndministratorEffectProbe.Run();
                if (!EndfieldEffectTimelineProbe.Check()) { EditorApplication.Exit(1); return; }
                CheckAndBuildBatch();
            }
            catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); else throw; }
        }

        static bool Run(bool exit)
        {
            string requested = Environment.GetEnvironmentVariable("ENDFIELD_SERAPH_EFFECT_PLAYBACK_RESULTS");
            string output = Path.GetFullPath(string.IsNullOrWhiteSpace(requested) ? "TestResults/SeraphIntegration/EffectsPlayback" : requested);
            var report = new Report();
            try
            {
                Directory.CreateDirectory(output);
                if (Directory.EnumerateFileSystemEntries(output).Any()) throw new IOException("Use a new empty playback result directory.");
                report.compiledEffectPasses = CompileEffectVariants();
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<EndfieldViewerController>(true)).Single();
                int actorIndex = Array.FindIndex(viewer.characters, x => x?.definition != null && x.definition.characterId == "chr_0011_seraph");
                if (!viewer.SelectCharacter(actorIndex)) throw new InvalidDataException("Formal Viewer could not select Seraph.");
                var actor = viewer.characters.Single(x => x?.definition != null && x.definition.characterId == "chr_0011_seraph");
                var binding = actor.root.GetComponent<EndfieldEffectBinding>();
                var timeline = actor.root.GetComponent<EndfieldEffectTimeline>();
                var camera = actor.controls.previewCamera;
                var stage = camera.GetComponent<EndfieldEffectStage>();
                report.bindingValid = binding != null && binding.IsValid && timeline != null && timeline.cues.Length == 4;
                report.stageValid = stage != null && stage.visualEnabled && !string.IsNullOrWhiteSpace(stage.stageEvidence);
                var savedRendererData = RendererData(camera);
                report.featureValid = savedRendererData.rendererFeatures.OfType<EndfieldEffectRendererFeature>().Count() == 1;
                if (!report.bindingValid || !report.stageValid || !report.featureValid) throw new InvalidDataException("Saved Seraph effect binding/stage/feature is incomplete.");

                var lateUpdate = typeof(EndfieldEffectTimeline).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?? throw new MissingMethodException("Effect timeline LateUpdate is missing.");
                int motionIndex = Array.FindIndex(actor.definition.motions, x => x != null && x.id == "A_actor_seraph_ui_overview_start");
                if (motionIndex < 0) throw new InvalidDataException("Published Seraph overview start motion is missing.");
                report.bodyDuration = actor.definition.motions[motionIndex].clip.length;
                report.effectDuration = timeline.cues[0].duration;
                var oldTarget = camera.targetTexture;
                var target = new RenderTexture(800, 450, 24, RenderTextureFormat.ARGBHalf) { name = "SeraphEffectPlaybackTarget", antiAliasing = 1 };
                var read = new Texture2D(800, 450, TextureFormat.RGBA32, false);
                var hdr = new Texture2D(800, 450, TextureFormat.RGBAFloat, false);
                var previousActive = RenderTexture.active;
                try
                {
                    camera.targetTexture = target;
                    if (!viewer.PlayMotion(motionIndex)) throw new InvalidDataException("Formal Viewer could not play the effect motion.");
                    viewer.SetPaused(true);
                    foreach (float normalized in Samples)
                    {
                        viewer.Seek(normalized);
                        timeline.visualEnabled = true;
                        lateUpdate.Invoke(timeline, null);
                        int before = stage.ExecutedRenderCount;
                        Render(camera, target);
                        Render(camera, target);
                        RenderTexture.active = target;
                        hdr.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        hdr.Apply(false, false);
                        bool finite = hdr.GetPixels().All(p => Finite(p.r) && Finite(p.g) && Finite(p.b) && Finite(p.a));
                        read.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                        read.Apply(false, false);
                        var pixels = read.GetPixels32();
                        int nonBlack = 0;
                        for (int i = 0; i < pixels.Length; i++)
                        {
                            var p = pixels[i];
                            nonBlack += p.r > 2 || p.g > 2 || p.b > 2 ? 1 : 0;
                        }
                        string label = normalized.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                        string image = Path.Combine(output, "seraph-effect-" + label + ".png");
                        File.WriteAllBytes(image, read.EncodeToPNG());
                        bool featureExecuted = stage.ExecutedRenderCount > before && stage.LastExecutedCameraInstanceId == camera.GetInstanceID()
                            && !string.IsNullOrWhiteSpace(stage.LastStatus) && stage.LastStatus.IndexOf("drawn", StringComparison.OrdinalIgnoreCase) >= 0;
                        var sample = new Sample { normalized = normalized, motionSeconds = normalized * report.bodyDuration,
                            expectedActive = normalized * report.bodyDuration < report.effectDuration, activeCues = timeline.ActiveCueCount,
                            activeParticles = timeline.ActiveParticleCount, nonBlackPixels = nonBlack, finite = finite,
                            enabledRenderers = timeline.effectContainer.GetComponentsInChildren<Renderer>(false).Count(r => r.enabled),
                            stageFrame = stage.LastExecutedFrame, featureExecuted = featureExecuted, image = image, status = timeline.LastStatus };
                        timeline.visualEnabled = false;
                        lateUpdate.Invoke(timeline, null);
                        Render(camera, target); Render(camera, target);
                        RenderTexture.active = target;
                        read.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); read.Apply(false, false);
                        var baseline = read.GetPixels32();
                        for (int i = 0; i < baseline.Length; i++)
                        {
                            int delta = Mathf.Max(Mathf.Abs(pixels[i].r - baseline[i].r), Mathf.Max(Mathf.Abs(pixels[i].g - baseline[i].g), Mathf.Abs(pixels[i].b - baseline[i].b)));
                            if (delta > 2) sample.effectChangedPixels++;
                            sample.maximumEffectDelta = Mathf.Max(sample.maximumEffectDelta, delta / 255f);
                        }
                        File.WriteAllBytes(Path.Combine(output, "seraph-no-effect-" + label + ".png"), read.EncodeToPNG());
                        report.observations.Add(sample);
                    }
                    timeline.visualEnabled = true;
                    viewer.Seek(.25f); lateUpdate.Invoke(timeline, null);
                    CheckStages(camera, target, hdr, stage, timeline, report, output);
                    viewer.Seek(.5f); lateUpdate.Invoke(timeline, null);
                    int halfParticles = timeline.ActiveParticleCount;
                    string halfState = ParticleState(timeline);
                    lateUpdate.Invoke(timeline, null);
                    report.pausedStable = actor.controls.paused && actor.animator.speed == 0f && halfState == ParticleState(timeline);
                    viewer.Seek(.8f); lateUpdate.Invoke(timeline, null);
                    viewer.Seek(.5f); lateUpdate.Invoke(timeline, null);
                    report.rewindStable = halfParticles == timeline.ActiveParticleCount && halfState == ParticleState(timeline);
                    int otherMotion = Array.FindIndex(actor.definition.motions, x => x != null && x.IsPlayable && x.id != "A_actor_seraph_ui_overview_start");
                    if (otherMotion >= 0 && viewer.PlayMotion(otherMotion))
                    {
                        viewer.SetPaused(true); lateUpdate.Invoke(timeline, null);
                        report.motionSwitchClears = timeline.ActiveCueCount == 0 && timeline.cues.All(c => !c.root.activeSelf);
                    }
                }
                finally
                {
                    camera.targetTexture = oldTarget;
                    RenderTexture.active = previousActive;
                    UnityEngine.Object.DestroyImmediate(read);
                    UnityEngine.Object.DestroyImmediate(hdr);
                    target.Release(); UnityEngine.Object.DestroyImmediate(target);
                }
                report.samples = report.observations.Count;
                report.nonBlackSampleCount = report.observations.Count(x => x.nonBlackPixels > 0);
                report.visibleEffectSampleCount = report.observations.Count(x => x.effectChangedPixels > 8 && x.enabledRenderers > 0 && x.activeParticles > 0);
                report.passed = report.compiledEffectPasses == 26 && report.bindingValid && report.stageValid && report.featureValid && report.samples == Samples.Length
                    && report.nonBlackSampleCount == Samples.Length && report.visibleEffectSampleCount >= 3
                    && report.pausedStable && report.rewindStable && report.motionSwitchClears && report.dualStageSelectionVerified
                    && report.observations.All(x => x.finite && (x.expectedActive ? x.activeCues == 4 : x.activeCues == 0) && x.featureExecuted);
            }
            catch (Exception error) { report.error = error.ToString(); }
            File.WriteAllText(Path.Combine(output, "seraph-effect-playback.json"), JsonUtility.ToJson(report, true));
            Debug.Log("ENDFIELD_SERAPH_EFFECT_PLAYBACK " + (report.passed ? "PASS" : "FAIL") + " samples=" + report.samples);
            if (exit && Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            return report.passed;
        }

        static void Render(Camera camera, RenderTexture target)
            => RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });

        static int CompileEffectVariants()
        {
            var shader = Shader.Find("HoShader/Endfield/URP/Effect");
            if (shader == null || shader.passCount != 2) throw new InvalidDataException("The two source-qualified effect passes are missing.");
            string[][] variants = {
                Array.Empty<string>(), new[] { "_ENDFIELD_EFFECT_SAMPLE0" }, new[] { "_ENDFIELD_EFFECT_SAMPLE01" },
                new[] { "_ENDFIELD_EFFECT_SAMPLE012" }, new[] { "_ENDFIELD_EFFECT_POLAR01" },
                new[] { "_ENDFIELD_EFFECT_POLAR0" }, new[] { "_ENDFIELD_EFFECT_SAMPLE0123" }, new[] { "_ENDFIELD_EFFECT_POLAR0123" },
                new[] { "_ENDFIELD_EFFECT_SOFT" }, new[] { "_ENDFIELD_EFFECT_SAMPLE01", "_ENDFIELD_EFFECT_SOFT" },
                new[] { "_ENDFIELD_EFFECT_POLAR0", "_ENDFIELD_EFFECT_SOFT" }, new[] { "_ENDFIELD_EFFECT_FRESNEL" },
                new[] { "_ENDFIELD_EFFECT_SAMPLE012", "_ENDFIELD_EFFECT_VERTEX_OFFSET" }
            };
            int count = 0;
            foreach (var keywords in variants)
            {
                var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    foreach (string keyword in keywords) material.EnableKeyword(keyword);
                    for (int pass = 0; pass < shader.passCount; pass++) { ShaderUtil.CompilePass(material, pass, true); count++; }
                    if (ShaderUtil.ShaderHasError(shader))
                        throw new InvalidDataException("An exact effect shader variant failed: " + string.Join(",", keywords));
                }
                finally { UnityEngine.Object.DestroyImmediate(material); }
            }
            return count;
        }

        static void CheckStages(Camera camera, RenderTexture target, Texture2D read, EndfieldEffectStage stage,
            EndfieldEffectTimeline timeline, Report report, string output)
        {
            bool oldBefore = stage.beforeDoFEnabled, oldAfter = stage.afterDoFEnabled;
            var originals = timeline.effectContainer.GetComponentsInChildren<Renderer>(true).ToDictionary(r => r, r => r.sharedMaterials);
            var clones = new Dictionary<Material, Material>();
            Color[] Snapshot(string label)
            {
                Render(camera, target); Render(camera, target);
                var old = RenderTexture.active;
                try
                {
                    RenderTexture.active = target;
                    read.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); read.Apply(false, false);
                    File.WriteAllBytes(Path.Combine(output, label + ".png"), read.EncodeToPNG());
                    return read.GetPixels();
                }
                finally { RenderTexture.active = old; }
            }
            (int pixels, float maximum) Difference(Color[] a, Color[] b)
            {
                int count = 0; float maximum = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    float d = Mathf.Max(Mathf.Abs(a[i].r - b[i].r), Mathf.Max(Mathf.Abs(a[i].g - b[i].g), Mathf.Abs(a[i].b - b[i].b)));
                    if (d > .002f) count++; maximum = Mathf.Max(maximum, d);
                }
                return (count, maximum);
            }
            try
            {
                stage.beforeDoFEnabled = false; stage.afterDoFEnabled = false;
                var baseline = Snapshot("stage-disabled");
                stage.afterDoFEnabled = true;
                int beforeCount = stage.BeforeDoFExecutedRenderCount, afterCount = stage.AfterDoFExecutedRenderCount;
                var after = Snapshot("stage-source-after-dof");
                bool onlyAfter = stage.BeforeDoFExecutedRenderCount == beforeCount && stage.AfterDoFExecutedRenderCount > afterCount;
                foreach (var original in originals)
                    original.Key.sharedMaterials = original.Value.Select(m => {
                        if (m == null) return null;
                        if (!clones.TryGetValue(m, out var clone))
                        {
                            clone = new Material(m) { hideFlags = HideFlags.HideAndDontSave };
                            clone.SetFloat("_RenderTransparentAfterDOF", 0f); clones.Add(m, clone);
                        }
                        return clone;
                    }).ToArray();
                stage.beforeDoFEnabled = true; stage.afterDoFEnabled = false;
                beforeCount = stage.BeforeDoFExecutedRenderCount; afterCount = stage.AfterDoFExecutedRenderCount;
                var before = Snapshot("stage-synthetic-before-dof");
                bool onlyBefore = stage.BeforeDoFExecutedRenderCount > beforeCount && stage.AfterDoFExecutedRenderCount == afterCount;
                stage.afterDoFEnabled = true;
                var both = Snapshot("stage-synthetic-both-enabled");
                stage.beforeDoFEnabled = false;
                var wrongStage = Snapshot("stage-synthetic-wrong-stage");
                report.beforeDoFChangedPixels = Difference(before, baseline).pixels;
                report.afterDoFChangedPixels = Difference(after, baseline).pixels;
                report.dualStageMaximumDelta = Difference(before, both).maximum;
                report.wrongStageMaximumDelta = Difference(wrongStage, baseline).maximum;
                report.dualStageSelectionVerified = onlyBefore && onlyAfter && report.beforeDoFChangedPixels > 8
                    && report.afterDoFChangedPixels > 8 && report.dualStageMaximumDelta < .0001f && report.wrongStageMaximumDelta < .0001f;
            }
            finally
            {
                foreach (var original in originals) if (original.Key != null) original.Key.sharedMaterials = original.Value;
                foreach (var clone in clones.Values) UnityEngine.Object.DestroyImmediate(clone);
                stage.beforeDoFEnabled = oldBefore; stage.afterDoFEnabled = oldAfter;
            }
        }

        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        static string ParticleState(EndfieldEffectTimeline timeline)
        {
            // Compare the complete live particle state at identical animation time,
            // independent of the order in which the Viewer scrubber reached it.
            var values = new System.Text.StringBuilder();
            foreach (var system in timeline.effectContainer.GetComponentsInChildren<ParticleSystem>(true))
            {
                var particles = new ParticleSystem.Particle[system.particleCount];
                int count = system.GetParticles(particles); values.Append(system.name).Append(':').Append(count);
                for (int i = 0; i < count; i++)
                {
                    var p = particles[i];
                    values.Append('|').Append(p.randomSeed).Append(',').Append(p.position.ToString("R"))
                        .Append(',').Append(p.velocity.ToString("R")).Append(',').Append(p.remainingLifetime.ToString("R"));
                }
            }
            return values.ToString();
        }
    }
}
