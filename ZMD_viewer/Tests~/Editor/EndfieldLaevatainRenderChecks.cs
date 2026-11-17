using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Editor-only render proof for the formal Laevatain body actor.</summary>
    public static class EndfieldLaevatainRenderChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string CharacterId = "chr_0016_laevat";
        const string Output = "TestResults/LaevatainIntegration";

        [Serializable] sealed class MotionProof
        {
            public string id, category, image, error;
            public float length, sampleTime, poseDelta;
            public bool stateFinite, poseChanged, rendered;
        }

        [Serializable] sealed class Report
        {
            public string schema = "zmd-laevatain-render-check-v1";
            public string utc, unity, scene, error;
            public bool passed, actorAvailable, cameraIndependent, shaderAvailable, skinningValid, bindPoseConsistent;
            public int renderers, materialSlots, playableMotions, nonBlackPixels, magentaPixels;
            public string[] shaderNames = Array.Empty<string>();
            public string[] skinningFailures = Array.Empty<string>();
            public EndfieldSkinningAudit.Record[] skinning = Array.Empty<EndfieldSkinningAudit.Record>();
            public MotionProof[] motions = Array.Empty<MotionProof>();
        }

        [MenuItem("HoShader/Endfield Viewer/Check Laevatain material preview render")]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion, scene = ScenePath };
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                var actor = viewer?.characters?.FirstOrDefault(c => c?.definition?.characterId == CharacterId);
                if (actor == null || actor.root == null || actor.animator == null || actor.controls?.previewCamera == null)
                    throw new InvalidDataException("Laevatain material-preview actor or camera is missing.");
                report.actorAvailable = actor.IsAvailable;
                report.cameraIndependent = viewer.characters.Count(c => c?.controls?.previewCamera == actor.controls.previewCamera) == 1;
                var renderers = actor.root.GetComponentsInChildren<Renderer>(true);
                report.renderers = renderers.Length;
                report.materialSlots = renderers.Sum(r => (r.sharedMaterials ?? Array.Empty<Material>()).Count(m => m != null));
                report.shaderNames = renderers.SelectMany(r => r.sharedMaterials ?? Array.Empty<Material>())
                    .Where(m => m != null).Select(m => m.shader != null ? m.shader.name : "<null>")
                    .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
                report.shaderAvailable = report.shaderNames.Contains("HoShader/Endfield/URP/Character", StringComparer.Ordinal);
                if (!report.actorAvailable || !report.cameraIndependent || report.renderers == 0 || report.materialSlots == 0 || !report.shaderAvailable)
                    throw new InvalidDataException("Laevatain material-preview contract is incomplete.");
                var skinning = EndfieldSkinningAudit.Inspect(actor.root);
                report.skinningValid = skinning.structureValid;
                report.bindPoseConsistent = skinning.bindPoseConsistent;
                report.skinningFailures = skinning.failures;
                report.skinning = skinning.records;
                if (!skinning.structureValid)
                    throw new InvalidDataException("Laevatain skinning structure failed: " + string.Join(", ", report.skinningFailures));

                Directory.CreateDirectory(Output);
                var selected = actor.definition.motions.Where(m => m != null && m.IsPlayable)
                    .OrderBy(m => Rank(m.id)).ThenBy(m => m.id, StringComparer.Ordinal).Take(3).ToArray();
                report.playableMotions = actor.definition.motions.Count(m => m != null && m.IsPlayable);
                var proofs = new List<MotionProof>();
                foreach (var motion in selected)
                {
                    var proof = new MotionProof { id = motion.id, category = motion.category, length = motion.clip.length };
                    try
                    {
                        var before = PoseHash(actor.root.transform);
                        var playbackRoot = actor.animator.transform;
                        Debug.Log("LAE_MOTION_ROOT actor=" + actor.root.name + " animator=" + playbackRoot.name
                            + " path=" + AnimationUtility.CalculateTransformPath(playbackRoot, actor.root.transform));
                        motion.clip.SampleAnimation(playbackRoot.gameObject, 0f);
                        var start = PoseHash(playbackRoot);
                        float time = Mathf.Clamp(motion.clip.length * .5f, .01f, Mathf.Max(.01f, motion.clip.length - .001f));
                        motion.clip.SampleAnimation(playbackRoot.gameObject, time);
                        var end = PoseHash(playbackRoot);
                        Debug.Log("LAE_MOTION_BOUNDS " + motion.id + " " + end.bounds);
                        proof.sampleTime = time;
                        proof.poseDelta = Vector3.Distance(start.position, end.position) + Quaternion.Angle(start.rotation, end.rotation) * .01f
                            + Mathf.Abs(start.bounds.size.magnitude - end.bounds.size.magnitude);
                        proof.poseChanged = proof.poseDelta > .00001f;
                        proof.stateFinite = time > 0f && !float.IsNaN(time) && !float.IsInfinity(time);
                        string file = CharacterId + "-" + Safe(motion.id) + ".png";
                        Render(actor.controls.previewCamera, Output + "/" + file, report);
                        proof.image = file;
                        proof.rendered = report.nonBlackPixels > 0 && report.magentaPixels == 0;
                    }
                    catch (Exception error) { proof.error = error.ToString(); }
                    proofs.Add(proof);
                }
                report.motions = proofs.ToArray();
                report.passed = report.actorAvailable && report.cameraIndependent && report.shaderAvailable
                    && skinning.structureValid
                    && report.playableMotions >= 12 && proofs.Count == 3
                    && proofs.All(p => p.stateFinite && p.poseChanged && p.rendered && string.IsNullOrEmpty(p.error));
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            catch (Exception error) { report.error = error.ToString(); }
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/render-check.json", JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_LAEVAT_RENDER_CHECK_OK" : "ZMD_LAEVAT_RENDER_CHECK_REJECTED") + " report=" + Output + "/render-check.json");
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static int Rank(string id)
        {
            if (id.IndexOf("overview", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
            if (id.IndexOf("relax", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
            if (id.IndexOf("interact", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            return 3;
        }

        static string Safe(string value) => string.Concat((value ?? "motion").Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_'));

        struct Pose { public Vector3 position; public Quaternion rotation; public Bounds bounds; }

        static Pose PoseHash(Transform root)
        {
            var transforms = root.GetComponentsInChildren<Transform>(true);
            var bounds = new Bounds(root.position, Vector3.zero);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) bounds.Encapsulate(renderer.bounds);
            return new Pose { position = transforms.Aggregate(Vector3.zero, (v, t) => v + t.localPosition), rotation = transforms.Aggregate(Quaternion.identity, (q, t) => q * t.localRotation), bounds = bounds };
        }

        static void Render(Camera camera, string path, Report report)
        {
            var target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            target.Create();
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var old = RenderTexture.active;
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, true);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply(false, false);
                var pixels = image.GetPixels();
                report.nonBlackPixels = pixels.Count(c => c.maxColorComponent > .01f);
                report.magentaPixels = pixels.Count(c => c.r > .8f && c.b > .8f && c.g < .15f);
                File.WriteAllBytes(path, image.EncodeToPNG());
                Object.DestroyImmediate(image);
                RenderTexture.active = old;
            }
            finally { target.Release(); Object.DestroyImmediate(target); }
        }
    }
}
