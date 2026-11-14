using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Offline-capture camera composition and an explicit unshadowed source-Rim preview.</summary>
    public static class EndfieldCapturedPreviewChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string CopyPath = "Assets/EndfieldPreview/EndministratorCapture061736.unity";
        [Serializable] sealed class Identity { public string path, sha256; }
        [Serializable] sealed class Inputs { public string schema; public Identity camera; }
        [Serializable] sealed class CameraPose
        {
            public string schema, capture;
            public float[] sourcePosition, sourceForward, sourceUp, projectionJitterPixels;
            public float aspect, verticalFov, nearClip, farClip;
            public Identity evidence;
        }
        [Serializable] sealed class Row
        {
            public string name, candidate, png, pngSha256, inputSha256, encodedSha256;
            public bool capturedPose, unshadowedRimOverride;
            public int changedFromPreviousCandidate0, nonfinite, originalShadowDependentLights, unshadowedRimLights;
            public float aspect, fov, maximumChange;
            public Vector3 position, forward, up;
            public string punctualStatus;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-captured-preview-checks-v1", output, error, inputsSha256, cameraSha256, evidenceSha256;
            public string sourceSceneSha256Before, sourceSceneSha256After, capturedScene, capturedSceneSha256;
            public string boundary = "Unjittered captured camera pose and explicit visibility=1 source-Rim study override. Original304 noBloom LUT candidates; original shadow/AO, Hair depth, native352 Bloom, DoF, GUI presentation and game-frame parity are not accepted here. Saved source animation pose is held fixed, not claimed to be true rest or exact game-frame animation.";
            public bool passed, sourceFilesUnchanged, cameraRestorationPassed, defaultRimGuardPreserved, rimOverrideRoundtripPassed, sceneCopyRequested;
            public List<string> checks = new List<string>();
            public List<Row> rows = new List<Row>();
        }

        static Report report;
        static EndfieldNativeDisplaySession session;
        static EndfieldNativeDisplayProfile profile;
        static EndfieldPreviewControls controls;
        static EndfieldSourceOverviewCamera overview;
        static EndfieldPunctualPublisher publisher;
        static Camera camera;
        static CameraPose pose;
        static Dictionary<string, string> sourceHashes;
        static int phase, ticks;
        static float[] previousCandidate0;
        static string bonePose;

        static void Require(bool value, string reason)
        {
            if (!value) throw new InvalidDataException(reason);
            report.checks.Add(reason);
        }
        static string Hash(string path) => EndfieldNativeDisplayImport.Hash(path);
        static string Arg(string[] args, string key)
        {
            int i = Array.IndexOf(args, key);
            if (i < 0 || i + 1 >= args.Length) throw new ArgumentException("Supply " + key);
            return Path.GetFullPath(args[i + 1]);
        }
        static Vector3 Vec(float[] v)
        {
            if (v?.Length != 3 || v.Any(x => !float.IsFinite(x))) throw new InvalidDataException("Invalid source vector.");
            return new Vector3(v[0], v[1], v[2]);
        }
        static string PoseHash()
        {
            var values = controls.animator.GetComponentsInChildren<Transform>(true).Select(t => new {
                t.name, p = t.localPosition, q = t.localRotation, s = t.localScale
            }).Select(t => t.name + ":" + t.p.ToString("R") + t.q.ToString("R") + t.s.ToString("R"));
            return string.Join("\n", values);
        }

        public static void Run()
        {
            try
            {
                var args = Environment.GetCommandLineArgs();
                string output = Arg(args, "-endfieldCapturedPreviewOutput");
                if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Preserve prior output: " + output);
                Directory.CreateDirectory(output); report = new Report { output = output, sceneCopyRequested = !args.Contains("-endfieldCapturedPreviewNoSave") };
                string manifest = Arg(args, "-endfieldCapturedPreviewManifest");
                report.inputsSha256 = Hash(manifest);
                var inputs = JsonUtility.FromJson<Inputs>(File.ReadAllText(manifest));
                Require(inputs?.schema == "endfield-captured-preview-inputs-v1" && inputs.camera != null
                    && Hash(inputs.camera.path) == inputs.camera.sha256, "pinned local captured-camera DTO");
                report.cameraSha256 = Hash(inputs.camera.path);
                pose = JsonUtility.FromJson<CameraPose>(File.ReadAllText(inputs.camera.path));
                Require(pose?.schema == "endfield-captured-camera-pose-v1" && pose.evidence != null
                    && Hash(pose.evidence.path) == pose.evidence.sha256, "unchanged captured camera CB evidence");
                report.evidenceSha256 = Hash(pose.evidence.path);
                Require(Mathf.Abs(pose.aspect - 1.6f) < 2e-6f && Mathf.Abs(pose.verticalFov - 22.1698358f) < 1e-4f
                    && pose.nearClip == .1f && pose.farClip == 50f, "061736 measured capture projection contract");
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear,
                    "actual D3D11 Linear GPU");
                if (report.sceneCopyRequested)
                    Require(!File.Exists(CopyPath) && AssetDatabase.LoadMainAssetAtPath(CopyPath) == null, "preserve any earlier captured-scene copy");
                EditorSceneManager.OpenScene(ScenePath);
                report.sourceSceneSha256Before = Hash(ScenePath);
                sourceHashes = Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).ToDictionary(p => p, Hash);
                controls = Object.FindFirstObjectByType<EndfieldPreviewControls>(); camera = Camera.main;
                Require(controls != null && controls.animator != null && camera != null, "existing real character and camera");
                overview = controls.sourceOverview; publisher = controls.animator.GetComponentInParent<EndfieldPunctualPublisher>();
                if (publisher == null) publisher = Object.FindFirstObjectByType<EndfieldPunctualPublisher>();
                Require(overview != null && overview.targetCamera == camera && publisher != null, "existing original camera and native-light adapters");
                Require(controls.animator.GetComponentsInChildren<Renderer>(true).All(r => r.shadowCastingMode == ShadowCastingMode.Off)
                    && Object.FindObjectsByType<Light>(FindObjectsSortMode.None).All(l => l.shadows == LightShadows.None), "cast shadows remain disabled");
                Require(publisher.lights.Count(e => e.requiresShadow && e.nprKind == EndfieldPunctualPublisher.NprKind.Rim) == 2,
                    "exactly two source Rim identities retain their original shadow requirement");
                Require(!publisher.disableRimShadowOcclusionForPreview, "saved source keeps default producer-required Rim policy");
                profile = EndfieldNativeDisplayImport.Prepare(report.output);
                controls.animator.enabled = false; bonePose = PoseHash();
                overview.capturedSourcePosition = Vec(pose.sourcePosition);
                overview.capturedSourceForward = Vec(pose.sourceForward);
                overview.capturedSourceUp = Vec(pose.sourceUp);
                Require(Mathf.Abs(overview.capturedSourceForward.magnitude - 1) < 1e-5f
                    && Mathf.Abs(overview.capturedSourceUp.magnitude - 1) < 1e-5f
                    && Mathf.Abs(Vector3.Dot(overview.capturedSourceForward, overview.capturedSourceUp)) < 1e-5f, "captured pose has an orthonormal basis");
                overview.capturedPoseAvailable = true;
                overview.capturedPoseEvidence = pose.capture + "; DTO SHA256=" + report.cameraSha256 + "; CB SHA256=" + report.evidenceSha256 + "; unjittered pose only";
                session = new EndfieldNativeDisplaySession();
                phase = ticks = 0; EditorApplication.update += Tick;
            }
            catch (Exception e) { Finish(e); }
        }

        static Vector4[] Metadata()
        {
            publisher.Apply(camera); var block = new MaterialPropertyBlock();
            publisher.targetRenderers.First(r => r != null).GetPropertyBlock(block);
            return block.GetVectorArray("_EndfieldPunctualMetadata");
        }

        static void Tick()
        {
            try
            {
                if (++ticks < 3) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                int group = phase / 2, candidate = phase % 2;
                overview.useCapturedPose = group > 0; publisher.disableRimShadowOcclusionForPreview = group == 2;
                overview.Apply(pose.aspect);
                Require(Mathf.Abs(camera.fieldOfView - pose.verticalFov) < 1e-4f, "aspect-adapted FOV agrees with captured unjittered diagonal, frame " + phase);
                if (group > 0)
                {
                    Require(Vector3.Distance(camera.transform.position, overview.sourceToPreview.MultiplyPoint3x4(Vec(pose.sourcePosition))) < 1e-6f
                        && Vector3.Dot(camera.transform.forward, overview.sourceToPreview.MultiplyVector(Vec(pose.sourceForward))) > .999999f,
                        "captured position and orientation applied, frame " + phase);
                }
                var metadata = Metadata();
                Require(publisher.LastPublishedCount == 12 && publisher.LastShadowDependentCount == 2
                    && publisher.LastPreviewUnshadowedRimCount == (group == 2 ? 2 : 0), "source light count and explicit override count, frame " + phase);
                if (phase == 0)
                {
                    var guarded = metadata.Select(v => v).ToArray();
                    publisher.disableRimShadowOcclusionForPreview = true; var unshadowed = Metadata();
                    int changed = 0;
                    for (int i = 0; i < guarded.Length; i++)
                    {
                        bool rim = i < publisher.LastPublishedCount && guarded[i].z == (float)EndfieldPunctualPublisher.NprKind.Rim && guarded[i].x > .5f;
                        Require(unshadowed[i].y == guarded[i].y && unshadowed[i].z == guarded[i].z && unshadowed[i].w == guarded[i].w
                            && unshadowed[i].x == (rim ? 0 : guarded[i].x), "preview override changes only required Rim visibility flag " + i);
                        if (rim) changed++;
                    }
                    Require(changed == 2, "two source Rim flags change, no other light changes");
                    publisher.disableRimShadowOcclusionForPreview = false;
                    Require(Metadata().SequenceEqual(guarded), "default metadata restores exactly after override");
                    report.defaultRimGuardPreserved = report.rimOverrideRoundtripPassed = true;
                }
                session.Render(camera, profile, candidate, 1280, 800);
                Require(session.SourceStateRestored, "display restores camera state, frame " + phase);
                report.cameraRestorationPassed = true;
                var row = new Row { name = new[] { "authored-pose-guarded", "captured-pose-guarded", "captured-pose-unshadowed-rim" }[group] + "-" + candidate,
                    candidate = profile.candidates[candidate].label, capturedPose = group > 0, unshadowedRimOverride = group == 2,
                    aspect = camera.aspect, fov = camera.fieldOfView, position = camera.transform.position, forward = camera.transform.forward, up = camera.transform.up,
                    originalShadowDependentLights = publisher.LastShadowDependentCount, unshadowedRimLights = publisher.LastPreviewUnshadowedRimCount,
                    punctualStatus = publisher.LastPublicationStatus };
                var input = Read(session.NativeInput, null, false, out _); row.inputSha256 = input.Item1;
                Require(input.Item2 == 0, "finite HDR input frame " + phase);
                var encoded = Read(session.EncodedOutput, Path.Combine(report.output, row.name + ".png"), true, out var pixels);
                row.encodedSha256 = encoded.Item1; row.nonfinite = encoded.Item2;
                row.png = Path.Combine(report.output, row.name + ".png"); row.pngSha256 = Hash(row.png);
                Require(row.nonfinite == 0, "finite encoded frame " + phase);
                if (candidate == 0)
                {
                    if (previousCandidate0 != null)
                    {
                        float max = 0; int changed = 0;
                        for (int i = 0; i < pixels.Length; i++) { float delta = Mathf.Abs(pixels[i] - previousCandidate0[i]); max = Mathf.Max(max, delta); if (delta > 1e-6f) changed++; }
                        row.maximumChange = max; row.changedFromPreviousCandidate0 = changed;
                        Require(changed > 0, "actual pixels respond to " + (group == 1 ? "captured pose" : "source Rim override"));
                    }
                    previousCandidate0 = pixels;
                }
                else Require(report.rows.Last().inputSha256 == row.inputSha256, "both LUT candidates use identical current HDR");
                Require(PoseHash() == bonePose, "saved animation pose held fixed, frame " + phase);
                report.rows.Add(row); phase++; ticks = 0;
                if (phase == 6)
                {
                    session.Dispose(); session = null;
                    if (report.sceneCopyRequested)
                    {
                        overview.useCapturedPose = true; overview.Apply(pose.aspect); controls.useSourceOverview = true;
                        publisher.disableRimShadowOcclusionForPreview = true; controls.animator.enabled = true;
                        Require(EditorSceneManager.SaveScene(camera.gameObject.scene, CopyPath), "save separately named captured-camera scene");
                        report.capturedScene = CopyPath; report.capturedSceneSha256 = Hash(CopyPath);
                    }
                    Finish(null); return;
                }
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception e) { Finish(e); }
        }

        static Tuple<string, int> Read(RenderTexture target, string png, bool encodePng, out float[] values)
        {
            var active = RenderTexture.active; var texture = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
            try
            {
                RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); texture.Apply(false, false);
                byte[] raw = texture.GetRawTextureData<byte>().ToArray(); values = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, values, 0, raw.Length);
                string hash; using (var sha = System.Security.Cryptography.SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", "");
                if (encodePng)
                {
                    // Existing D3D11 ReadPixels marker checks establish physical top-down rows for this surface.
                    var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false, true);
                    try { var src = texture.GetPixels(); var dst = new Color[src.Length]; for (int y = 0; y < target.height; y++) Array.Copy(src, y * target.width, dst, (target.height - 1 - y) * target.width, target.width); image.SetPixels(dst); image.Apply(); File.WriteAllBytes(png, image.EncodeToPNG()); }
                    finally { Object.DestroyImmediate(image); }
                }
                return Tuple.Create(hash, values.Count(x => !float.IsFinite(x)));
            }
            finally { RenderTexture.active = active; Object.DestroyImmediate(texture); }
        }

        static void Finish(Exception error)
        {
            EditorApplication.update -= Tick; session?.Dispose(); session = null;
            if (report == null) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            report.error = error?.ToString() ?? "";
            if (sourceHashes != null)
            {
                report.sourceFilesUnchanged = sourceHashes.All(p => File.Exists(p.Key) && Hash(p.Key) == p.Value);
                report.sourceSceneSha256After = Hash(ScenePath);
            }
            report.passed = error == null && report.rows.Count == 6 && report.sourceFilesUnchanged && report.cameraRestorationPassed
                && report.defaultRimGuardPreserved && report.rimOverrideRoundtripPassed && (!report.sceneCopyRequested || !string.IsNullOrEmpty(report.capturedSceneSha256));
            File.WriteAllText(Path.Combine(report.output, "captured-preview-checks.json"), JsonUtility.ToJson(report, true));
            if (error != null) Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }
    }
}
