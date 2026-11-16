using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.Universal;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>Opt-in local fixture: the saved Viewer drives real PlayerLoop FX.</summary>
    public sealed class EndfieldEffectPlayerProbe : MonoBehaviour
    {
        [Serializable] sealed class Sample
        {
            public float normalized, motionSeconds, maximumDelta;
            public int frame, cues, particles, enabledRenderers, changedPixels, renderCount;
            public bool finite, featureExecuted, expectedActive, sourceCurveValuesVerified, sourceParticleInputsVerified, shaderClockVerified;
            public string image, status;
            public Vector3 curveLocalPosition, curveLocalScale;
            public float curveTextureOffsetY, curveTintAlpha;
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-viewer-effect-player-v1", utc, unity, api, characterId, scene, variant, error;
            public string boundary = "Saved scene, real Viewer controls, natural PlayerLoop and explicit current-camera HDR render requests. Visible FX contribution and transport integration do not certify original spawn basis, shader phase or full source sequence parity.";
            public bool passed, editor, apiOverride, naturalPlayback, loopRestarted, pausedStable, rewindStable, motionSwitchClears, characterSwitchClears, curveActivationChanged;
            public bool propertyCurvesRequired, originalParticleDelayVerified;
            public int expectedCueCount, naturalFrames, naturalParticleFrames, nonzeroSamples, errorCount;
            public List<Sample> samples = new List<Sample>();
            public List<string> errors = new List<string>();
        }
        Report report;
        string output;
        RenderTexture target;
        Texture2D hdr, png;
        bool IsEndministrator => report.characterId == "chr_0003_endminf";
        bool IsOverview03 => IsEndministrator && report.variant == "overview03";
        string MotionId => IsEndministrator ? "A_actor_endminf_ui_overview_start" : "A_actor_seraph_ui_overview_start";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            if (Environment.GetCommandLineArgs().Contains("--zmd-viewer-effects-check"))
                new GameObject("ZMD effect Player verification").AddComponent<EndfieldEffectPlayerProbe>();
        }

        IEnumerator Start()
        {
            string[] args = Environment.GetCommandLineArgs();
            output = Argument(args, "--zmd-viewer-effects-output", Path.Combine(Application.persistentDataPath, "ViewerEffects"));
            report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                api = SystemInfo.graphicsDeviceType.ToString(), editor = Application.isEditor,
                characterId = Argument(args, "--zmd-viewer-effects-character", "chr_0011_seraph"),
                variant = Argument(args, "--zmd-viewer-effects-variant", "overview04"),
                scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path,
                apiOverride = args.Any(a => a.StartsWith("-force-", StringComparison.OrdinalIgnoreCase) || a == "-nographics") };
            report.propertyCurvesRequired = !IsEndministrator;
            report.expectedCueCount = IsEndministrator ? 2 : 4;
            Directory.CreateDirectory(output);
            Application.logMessageReceived += OnLog;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            double deadline = Time.realtimeSinceStartupAsDouble + 240;
            var checks = Check();
            while (true)
            {
                object instruction;
                try
                {
                    Need(Time.realtimeSinceStartupAsDouble < deadline, "Effect Player verification exceeded 240 seconds.");
                    if (!checks.MoveNext()) break;
                    instruction = checks.Current;
                }
                catch (Exception error) { report.error = error.ToString(); break; }
                yield return instruction;
            }
            (checks as IDisposable)?.Dispose();
            report.passed = string.IsNullOrEmpty(report.error) && report.errors.Count == 0 && report.naturalPlayback
                && report.loopRestarted && report.pausedStable && report.rewindStable && report.motionSwitchClears
                && report.characterSwitchClears && (report.propertyCurvesRequired ? report.curveActivationChanged : report.originalParticleDelayVerified)
                && report.nonzeroSamples >= 3 && report.samples.Count == (IsEndministrator ? 7 : 5)
                && report.samples.All(s => s.finite && s.featureExecuted && s.shaderClockVerified && (s.expectedActive ? s.cues == 1
                    && (report.propertyCurvesRequired ? s.sourceCurveValuesVerified : s.sourceParticleInputsVerified) : s.cues == 0));
            File.WriteAllText(Path.Combine(output, "effect-player.json"), JsonUtility.ToJson(report, true));
            Application.logMessageReceived -= OnLog;
            if (target != null) { target.Release(); Destroy(target); }
            if (hdr != null) Destroy(hdr); if (png != null) Destroy(png);
            Debug.Log("ZMD_VIEWER_EFFECT_PLAYER " + (report.passed ? "PASS" : "FAIL") + " output=" + output);
            Application.Quit(report.passed ? 0 : 1);
        }

        IEnumerator Check()
        {
            for (int i = 0; i < 10; i++) yield return null;
            Need(!Application.isEditor && Application.platform == RuntimePlatform.WindowsPlayer, "Require a standalone Windows Player.");
            Need(report.api == "Direct3D11" && !report.apiOverride, "Require the saved D3D11 startup setting.");
            Need(IsEndministrator || report.characterId == "chr_0011_seraph", "No audited effect probe profile for this character.");
            var viewer = FindFirstObjectByType<EndfieldViewerController>();
            Need(viewer != null && viewer.enabled, "Saved Viewer is missing.");
            int actorIndex = Array.FindIndex(viewer.characters, c => c?.definition?.characterId == report.characterId);
            Need(actorIndex >= 0 && viewer.SelectCharacter(actorIndex), "Viewer could not select the audited actor.");
            viewer.SetInterfaceVisible(false);
            var actor = viewer.Character;
            var timeline = actor.root.GetComponent<EndfieldEffectTimeline>();
            var binding = actor.root.GetComponent<EndfieldEffectBinding>();
            var camera = actor.controls.previewCamera;
            var stage = camera.GetComponent<EndfieldEffectStage>();
            Need(binding != null && binding.IsValid && timeline != null && stage != null && stage.visualEnabled, "Persisted effect binding/stage is missing.");
            Need(timeline.cues.Length == report.expectedCueCount, "Saved cue count differs from this exact character profile.");
            if (IsEndministrator)
            {
                int variantIndex = Array.IndexOf(timeline.VariantIds, report.variant);
                Need(variantIndex >= 0 && timeline.SetVariant(variantIndex), "Saved Endministrator FX variant is unavailable: " + report.variant);
            }
            int motion = Array.FindIndex(actor.definition.motions, m => m != null && m.id == MotionId);
            Need(motion >= 0 && viewer.PlayMotion(motion), "Viewer could not play the effect body motion.");
            viewer.loop = true; viewer.SetSpeed(1f); viewer.SetPaused(false);
            float previous = actor.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            int began = Time.frameCount;
            float deadline = Time.realtimeSinceStartup + actor.definition.motions[motion].clip.length + 1.5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                float now = actor.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                if (now + .1f < previous) report.loopRestarted = true;
                if (timeline.ActiveCueCount == 1 && timeline.ActiveParticleCount > 0) report.naturalParticleFrames++;
                previous = now;
            }
            report.naturalFrames = Time.frameCount - began;
            report.naturalPlayback = report.naturalFrames >= 30 && report.naturalParticleFrames >= 10;
            Need(report.naturalPlayback && report.loopRestarted, "Natural effect playback or Viewer loop restart failed.");
            viewer.loop = false; viewer.SetPaused(true);
            target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGBHalf) { name = "ZMD Player effect HDR proof", antiAliasing = 1 };
            target.Create(); camera.targetTexture = target;
            hdr = new Texture2D(1280, 720, TextureFormat.RGBAFloat, false);
            png = new Texture2D(1280, 720, TextureFormat.RGBA32, false);
            foreach (float normalized in IsEndministrator ? new[] { .1f, .4f, .5f, .6f, .7f, .8f, .95f } : new[] { .05f, .25f, .5f, .75f, .95f })
            {
                viewer.Seek(normalized);
                for (int i = 0; i < 3; i++) yield return null;
                stage.visualEnabled = true;
                int before = stage.ExecutedRenderCount;
                Render(camera); Render(camera);
                Color[] on = Read();
                string label = normalized.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
                string filename = Path.Combine(output, "effect-" + label + ".png");
                Save(filename);
                var sample = new Sample { normalized = normalized, motionSeconds = normalized * actor.definition.motions[motion].clip.length,
                    expectedActive = normalized * actor.definition.motions[motion].clip.length < timeline.cues[IsOverview03 ? 1 : 0].duration,
                    frame = Time.frameCount, cues = timeline.ActiveCueCount,
                    particles = timeline.ActiveParticleCount, enabledRenderers = timeline.effectContainer.GetComponentsInChildren<Renderer>().Count(r => r.enabled),
                    renderCount = stage.ExecutedRenderCount, featureExecuted = stage.ExecutedRenderCount > before
                        && stage.LastExecutedFrame == Time.frameCount && stage.LastExecutedCameraInstanceId == camera.GetInstanceID(),
                    image = filename, status = timeline.LastStatus, finite = on.All(Finite), shaderClockVerified = SourceClockMatches(timeline) };
                if (sample.expectedActive)
                {
                    if (report.propertyCurvesRequired) VerifySourceCurves(timeline, sample);
                    else sample.sourceParticleInputsVerified = IsOverview03 ? Overview03SourceInputs(timeline) : EndministratorSourceInputs(timeline);
                }
                stage.visualEnabled = false;
                Render(camera); Render(camera);
                Color[] off = Read(); Save(Path.Combine(output, "no-effect-" + label + ".png"));
                sample.finite &= off.All(Finite);
                for (int i = 0; i < on.Length; i++)
                {
                    float delta = Mathf.Max(Mathf.Abs(on[i].r - off[i].r), Mathf.Max(Mathf.Abs(on[i].g - off[i].g), Mathf.Abs(on[i].b - off[i].b)));
                    if (delta > .002f) sample.changedPixels++;
                    sample.maximumDelta = Mathf.Max(sample.maximumDelta, delta);
                }
                if (sample.changedPixels > 8 && sample.particles > 0) report.nonzeroSamples++;
                report.samples.Add(sample); stage.visualEnabled = true;
            }
            report.curveActivationChanged = report.samples.Where(s => s.expectedActive).Select(s => s.enabledRenderers).Distinct().Count() > 1;
            if (IsEndministrator && !IsOverview03) report.originalParticleDelayVerified = report.samples.Where(s => s.motionSeconds < 2.57f).All(s => s.particles == 0 && s.changedPixels == 0)
                && report.samples.Count(s => s.motionSeconds >= 2.57f && s.particles > 0 && s.changedPixels > 8) >= 3;
            if (IsOverview03) report.originalParticleDelayVerified = report.samples.Count(s => s.expectedActive && s.particles > 0 && s.changedPixels > 8) >= 3;
            viewer.Seek(.5f); for (int i = 0; i < 3; i++) yield return null;
            string half = ParticleState(timeline);
            for (int i = 0; i < 5; i++) yield return null;
            report.pausedStable = viewer.Controls.paused && half == ParticleState(timeline);
            viewer.Seek(.8f); for (int i = 0; i < 3; i++) yield return null;
            viewer.Seek(.5f); for (int i = 0; i < 3; i++) yield return null;
            report.rewindStable = half == ParticleState(timeline);
            int other = Array.FindIndex(actor.definition.motions, m => m != null && m.IsPlayable && m.id != actor.definition.motions[motion].id);
            Need(other >= 0 && viewer.PlayMotion(other), "No alternative motion could be selected.");
            for (int i = 0; i < 3; i++) yield return null;
            report.motionSwitchClears = timeline.ActiveCueCount == 0 && timeline.cues.All(c => !c.root.activeSelf);
            Need(viewer.PlayMotion(motion), "Cannot restart effect motion before actor cleanup check.");
            viewer.SetPaused(true); viewer.Seek(IsEndministrator ? .6f : .5f);
            for (int i = 0; i < 3; i++) yield return null;
            Need(timeline.ActiveCueCount == 1 && timeline.ActiveParticleCount > 0,
                "Actor cleanup check requires a live restarted effect, not an already empty timeline.");
            int otherActor = Array.FindIndex(viewer.characters, c => c != actor && c != null && c.IsAvailable);
            Need(otherActor >= 0 && viewer.SelectCharacter(otherActor), "Cannot verify actor switch cleanup.");
            yield return null;
            report.characterSwitchClears = !actor.root.activeInHierarchy && timeline.ActiveCueCount == 0 && timeline.cues.All(c => !c.root.activeInHierarchy);
            camera.targetTexture = null;
        }

        void Render(Camera camera) => RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
        public static bool EndministratorSourceInputs(EndfieldEffectTimeline timeline)
        {
            // Independent constants from exact original PS -3912588250474548086.
            // The source root has no property clip; no curve assertion is waived
            // for Seraph by choosing this separate, explicitly named profile.
            if (timeline?.cues == null || timeline.cues.Length == 0) return false;
            var cue = timeline.cues.FirstOrDefault(c => c != null && c.previewEnabled && c.variantId == "overview04");
            if (cue == null) return false;
            if (cue.root == null || cue.root.name != "P_fxui_endminm003_overview_04" || cue.effectClip != null
                || Mathf.Abs(cue.delay) > .00001f || Mathf.Abs(cue.duration - 10f) > .00001f) return false;
            var node = cue.root.transform.Find("1/Particle System (1)");
            var ps = node != null ? node.GetComponent<ParticleSystem>() : null;
            var renderer = node != null ? node.GetComponent<ParticleSystemRenderer>() : null;
            if (ps == null || renderer == null || renderer.mesh == null || renderer.mesh.vertexCount != 300) return false;
            var main = ps.main;
            return cue.root.GetComponentsInChildren<ParticleSystem>(true).Length == 13
                && cue.root.GetComponentsInChildren<Renderer>(true).Length == 13
                && main.startDelay.mode == ParticleSystemCurveMode.Constant && Mathf.Abs(main.startDelay.constant - 2.57f) < .00001f
                && Mathf.Abs(main.duration - 5f) < .00001f && !main.loop
                && main.startLifetime.mode == ParticleSystemCurveMode.Constant && Mathf.Abs(main.startLifetime.constant - 1.8f) < .00001f
                && !ps.useAutoRandomSeed && ps.randomSeed == 5834u
                && renderer.renderMode == ParticleSystemRenderMode.Mesh && renderer.mesh.normals.Length == 300
                && cue.root.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m => m != null
                    && m.shader != null && m.shader.name == "HoShader/Endfield/URP/Effect" && m.GetFloat("_EffectContractValid") > .5f));
        }
        public static bool Overview03SourceInputs(EndfieldEffectTimeline timeline)
        {
            if (timeline?.cues == null) return false;
            var cue = timeline.cues.FirstOrDefault(c => c != null && c.previewEnabled && c.variantId == "overview03");
            return cue != null && cue.root != null && cue.root.name == "P_fxui_endminm003_overview_03"
                && cue.root.GetComponentsInChildren<ParticleSystem>(true).Length == 6
                && cue.root.GetComponentsInChildren<Renderer>(true).Length == 6
                && cue.root.GetComponentsInChildren<Renderer>(true).All(r => r.sharedMaterials.All(m => m != null && m.HasProperty("_EffectContractValid") && m.GetFloat("_EffectContractValid") > .5f));
        }
        public static bool SourceClockMatches(EndfieldEffectTimeline timeline)
        {
            if (timeline?.animator == null || timeline.cues == null) return false;
            float normalized = timeline.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            var block = new MaterialPropertyBlock(); int id = Shader.PropertyToID("_EffectTime");
            foreach (var cue in timeline.cues.Where(c => c != null && c.previewEnabled && c.root != null && c.root.activeSelf))
            {
                float progress = cue.motion.isLooping ? Mathf.Repeat(normalized, 1f) : Mathf.Clamp01(normalized);
                float expected = cue.shaderTimeOffset + progress * cue.motion.length - cue.delay;
                foreach (var renderer in cue.root.GetComponentsInChildren<Renderer>(true))
                {
                    block.Clear(); renderer.GetPropertyBlock(block);
                    if (!block.HasProperty(id) || Mathf.Abs(block.GetFloat(id) - expected) > .00001f) return false;
                }
            }
            return true;
        }
        static void VerifySourceCurves(EndfieldEffectTimeline timeline, Sample sample)
        {
            // Independent source-curve plateaus from the converted original
            // _04 clip; renderer counts alone cannot prove UV/tint sampling.
            var cue = timeline.cues.Single(c => c.root.name == "P_fxui_seraph_overview_start_04");
            var node = cue.root.transform.Find("all/4/S_words (1)");
            Need(node != null, "Original curve sentinel node is missing.");
            var renderer = node.GetComponent<Renderer>();
            Need(renderer != null && renderer.sharedMaterial != null, "Original curve sentinel material is missing.");
            var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
            int st = Shader.PropertyToID("_MainTex_ST"), alpha = Shader.PropertyToID("_TintColorAlpha");
            sample.curveLocalPosition = node.localPosition; sample.curveLocalScale = node.localScale;
            sample.curveTextureOffsetY = block.HasProperty(st) ? block.GetVector(st).w : renderer.sharedMaterial.GetTextureOffset("_MainTex").y;
            sample.curveTintAlpha = block.HasProperty(alpha) ? block.GetFloat(alpha) : renderer.sharedMaterial.GetFloat(alpha);
            bool early = sample.normalized < .1f;
            var position = early ? new Vector3(-.072046f, .010695f, -.00014108f) : new Vector3(-.072199f, .11517f, -.00024545f);
            var scale = early ? Vector3.zero : new Vector3(10.01707f, 4.9527636f, 1.9876659f);
            float expectedOffset = early ? 0f : sample.normalized < .4f ? .52f : sample.normalized < .6f ? 1.42f : 2.4f;
            float expectedAlpha = sample.normalized < .6f ? 1f : 0f;
            sample.sourceCurveValuesVerified = Vector3.Distance(sample.curveLocalPosition, position) < .0001f
                && Vector3.Distance(sample.curveLocalScale, scale) < .0001f
                && Mathf.Abs(sample.curveTextureOffsetY - expectedOffset) < .0001f
                && Mathf.Abs(sample.curveTintAlpha - expectedAlpha) < .0001f;
        }
        Color[] Read()
        {
            var old = RenderTexture.active;
            try { RenderTexture.active = target; hdr.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); hdr.Apply(false, false); return hdr.GetPixels(); }
            finally { RenderTexture.active = old; }
        }
        void Save(string path)
        {
            var old = RenderTexture.active;
            try { RenderTexture.active = target; png.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); png.Apply(false, false); File.WriteAllBytes(path, png.EncodeToPNG()); }
            finally { RenderTexture.active = old; }
        }
        static string ParticleState(EndfieldEffectTimeline timeline)
        {
            var state = new System.Text.StringBuilder();
            foreach (var system in timeline.effectContainer.GetComponentsInChildren<ParticleSystem>(true))
            {
                var particles = new ParticleSystem.Particle[system.particleCount];
                int count = system.GetParticles(particles); state.Append(system.name).Append(':').Append(count);
                for (int i = 0; i < count; i++) state.Append('|').Append(particles[i].randomSeed).Append(',')
                    .Append(particles[i].position.ToString("R")).Append(',').Append(particles[i].remainingLifetime.ToString("R"));
            }
            var block = new MaterialPropertyBlock();
            foreach (var renderer in timeline.effectContainer.GetComponentsInChildren<Renderer>(true))
            {
                block.Clear(); renderer.GetPropertyBlock(block);
                state.Append("|clock:").Append(renderer.GetInstanceID()).Append(':').Append(block.GetFloat("_EffectTime").ToString("R"));
            }
            return state.ToString();
        }
        static bool Finite(Color c) => Finite(c.r) && Finite(c.g) && Finite(c.b) && Finite(c.a);
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static string Argument(string[] args, string key, string fallback) { int i = Array.IndexOf(args, key); return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback; }
        static void Need(bool condition, string error) { if (!condition) throw new InvalidOperationException(error); }
        void OnLog(string message, string trace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                report.errorCount++;
                if (report.errors.Count < 32 && !report.errors.Contains(message)) report.errors.Add(message);
            }
        }
    }
}
