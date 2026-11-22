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
    /// <summary>Editor-only render proof for the material-preview Yvonne actor.</summary>
    public static class EndfieldYvonneRenderChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string CharacterId = "chr_0017_yvonne";
        const string Output = "TestResults/YvonneIntegration";
        const string MaterialRefreshReport = Output + "/formal-import.materials.json";
        const string FormalImportReport = Output + "/formal-import.json";

        [Serializable] sealed class MotionProof
        {
            public string id, category, image, error;
            public float length, sampleTime, poseDelta;
            public bool stateFinite, poseChanged, rendered;
        }

        [Serializable] sealed class Report
        {
            public string schema = "zmd-yvonne-render-check-v3";
            public string utc, unity, scene, error;
            public bool passed, actorAvailable, cameraIndependent, shaderAvailable, materialContractValid, skinningValid, bindPoseConsistent;
            public bool formalImportValid;
            public int sourceMaterialCount, targetMaterialCount, formalMappedTextureCount,
                formalUnsupportedTextureCount, formalMissingTextureCount;
            public int renderers, materialSlots, playableMotions, nonBlackPixels, magentaPixels;
            public string[] shaderNames = Array.Empty<string>();
            public string[] materialContractFailures = Array.Empty<string>();
            public string[] skinningFailures = Array.Empty<string>();
            public EndfieldSkinningAudit.Record[] skinning = Array.Empty<EndfieldSkinningAudit.Record>();
            public MotionProof[] motions = Array.Empty<MotionProof>();
        }

        [Serializable] sealed class FormalImportEvidence
        {
            public string schema;
            public bool passed;
            public int sourceMaterialCount, targetMaterialCount;
            public int optionalMotionBindingCount;
            public string[] materialBindings = Array.Empty<string>();
            public string[] mappedTextureSlots = Array.Empty<string>();
            public string[] unsupportedTextureSlots = Array.Empty<string>();
            public string[] missingTextureFiles = Array.Empty<string>();
            public string[] optionalMotionBindingPaths = Array.Empty<string>();
        }

        [MenuItem("HoShader/Endfield Viewer/Check Yvonne material preview render")]
        public static void RunMenu() => RunBatch();

        public static void RunBatch()
        {
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion, scene = ScenePath };
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                var actor = viewer?.characters?.FirstOrDefault(c => c?.definition?.characterId == CharacterId);
                if (actor == null || actor.root == null || actor.animator == null || actor.controls?.previewCamera == null)
                    throw new InvalidDataException("Yvonne material-preview actor or camera is missing.");
                report.actorAvailable = actor.IsAvailable;
                report.cameraIndependent = viewer.characters.Count(c => c?.controls?.previewCamera == actor.controls.previewCamera) == 1;
                report.renderers = actor.root.GetComponentsInChildren<Renderer>(true).Length;
                report.materialSlots = actor.root.GetComponentsInChildren<Renderer>(true)
                    .Sum(r => (r.sharedMaterials ?? Array.Empty<Material>()).Count(m => m != null));
                report.shaderNames = actor.root.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(r => r.sharedMaterials ?? Array.Empty<Material>())
                    .Where(m => m != null).Select(m => m.shader != null ? m.shader.name : "<null>")
                    .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToArray();
                report.shaderAvailable = report.shaderNames.Contains("HoShader/Endfield/URP/Character", StringComparer.Ordinal);
                if (!report.actorAvailable || !report.cameraIndependent || report.renderers == 0 || report.materialSlots == 0 || !report.shaderAvailable)
                    throw new InvalidDataException("Yvonne basic material-preview contract is incomplete.");
                var skinning = EndfieldSkinningAudit.Inspect(actor.root);
                report.skinningValid = skinning.structureValid;
                report.bindPoseConsistent = skinning.bindPoseConsistent;
                report.skinningFailures = skinning.failures;
                report.skinning = skinning.records;
                if (!skinning.structureValid)
                    throw new InvalidDataException("Yvonne skinning structure failed: " + string.Join(", ", report.skinningFailures));

                ValidateFormalImportEvidence(report);

                var materials = actor.root.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(r => r.sharedMaterials ?? Array.Empty<Material>())
                    .Where(m => m != null)
                    .GroupBy(m => m.name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
                var materialFailures = new List<string>();
                void RequireFloat(string materialName, string property, float minimum)
                {
                    if (!materials.TryGetValue(materialName, out var material) || !material.HasProperty(property)
                        || material.GetFloat(property) < minimum)
                        materialFailures.Add(materialName + ":" + property + "<" + minimum.ToString("R"));
                }
                void RequireFloatAtMost(string materialName, string property, float maximum)
                {
                    if (!materials.TryGetValue(materialName, out var material) || !material.HasProperty(property)
                        || material.GetFloat(property) > maximum)
                        materialFailures.Add(materialName + ":" + property + ">" + maximum.ToString("R"));
                }
                void RequireTexture(string materialName, string property)
                {
                    if (!materials.TryGetValue(materialName, out var material) || !material.HasProperty(property)
                        || material.GetTexture(property) == null)
                        materialFailures.Add(materialName + ":" + property + " missing");
                }
                RequireFloat("M_actor_yvonne_body_01", "_SkinLutStrength", .5f);
                RequireFloat("M_actor_yvonne_body_01", "_UseDiffRamp", .5f);
                RequireTexture("M_actor_yvonne_body_01", "_BaseMap");
                RequireTexture("M_actor_yvonne_body_01", "_BumpMap");
                RequireTexture("M_actor_yvonne_body_01", "_DiffRampMap");
                RequireTexture("M_actor_yvonne_body_01", "_SkinShadowLUT");
                RequireFloat("M_actor_yvonne_cloth_01", "_UsePackedMap", .5f);
                RequireFloat("M_actor_yvonne_cloth_01", "_UseSpecRamp", .5f);
                RequireTexture("M_actor_yvonne_cloth_01", "_PackedMap");
                RequireTexture("M_actor_yvonne_cloth_01", "_SpecRampMap");
                RequireFloat("M_actor_yvonne_face_01", "_UseEmotionMap", .5f);
                RequireFloat("M_actor_yvonne_face_01", "_UseNativeHighlight", .5f);
                RequireFloat("M_actor_yvonne_face_01", "_OutlineMaskEnable", .5f);
                RequireTexture("M_actor_yvonne_face_01", "_BaseMap");
                RequireTexture("M_actor_yvonne_face_01", "_DiffRampMap");
                RequireTexture("M_actor_yvonne_face_01", "_EmotionMap");
                RequireTexture("M_actor_yvonne_face_01", "_FaceLipMap");
                RequireTexture("M_actor_yvonne_face_01", "_SDFLightmap");
                RequireTexture("M_actor_yvonne_face_01", "_SDFMask");
                RequireFloat("M_actor_yvonne_hair_01", "_UsePackedMap", .5f);
                RequireFloat("M_actor_yvonne_hair_01", "_UseDiffRamp", .5f);
                RequireFloat("M_actor_yvonne_hair_01", "_UseSpecRamp", .5f);
                RequireFloat("M_actor_yvonne_hair_01", "_UseLineMap", .5f);
                RequireFloat("M_actor_yvonne_hair_01", "_SpecularLine", .5f);
                RequireFloat("M_actor_yvonne_hair_01", "_AnisotropyValue", .5f);
                RequireFloat("M_actor_yvonne_hair_01", "_AnisotropyValue2", .7f);
                RequireFloat("M_actor_yvonne_hair_01", "_AnisotropyEdgeFade", 2.4f);
                RequireFloat("M_actor_yvonne_hair_01", "_AnisotropyIntensity", 1.7f);
                RequireFloat("M_actor_yvonne_hair_01", "_HairDrawUnderBrow", .5f);
                RequireFloatAtMost("M_actor_yvonne_hairt_01", "_HairDrawUnderBrow", .5f);
                foreach (string name in new[] { "M_actor_yvonne_hair_01", "M_actor_yvonne_hairt_01" })
                {
                    if (!materials.TryGetValue(name, out var hair)
                        || Vector2.Distance(hair.GetTextureScale("_HairLineMap"), new Vector2(7.18f, 1)) > .00001f
                        || Vector2.Distance(hair.GetTextureOffset("_HairLineMap"), new Vector2(-.9f, 0)) > .00001f)
                        materialFailures.Add(name + ": hair line ST differs from source");
                }
                if (!materials.TryGetValue("M_actor_yvonne_hairt_01", out var hairT) || hairT.renderQueue != 2985)
                    materialFailures.Add("HairT source render queue 2985 is missing");
                if (!materials.TryGetValue("M_eyeshadow_common_02", out var eyeShadow)
                    || eyeShadow.GetTexture("_BaseMap")?.name != "T_actor_common_eyeshadow_02_M")
                    materialFailures.Add("Second eye shadow layer is missing its source mask");
                if (report.renderers != 12 || report.materialSlots != 14)
                    materialFailures.Add("Scene contains a different renderer/material slot count from the source prefab");
                RequireTexture("M_actor_yvonne_hair_01", "_BaseMap");
                RequireTexture("M_actor_yvonne_hair_01", "_BumpMap");
                RequireTexture("M_actor_yvonne_hair_01", "_PackedMap");
                RequireTexture("M_actor_yvonne_hair_01", "_SpecRampMap");
                RequireTexture("M_actor_yvonne_hair_01", "_HairLineMap");
                RequireTexture("M_actor_yvonne_hair_01", "_HairStrokeMap");
                RequireFloat("M_actor_yvonne_iris_01", "_EyeNative", .5f);
                RequireFloat("M_actor_yvonne_iris_01", "_EyeMatcapStrength", .5f);
                RequireFloat("M_actor_yvonne_iris_01", "_EyeHighlightStrength", .5f);
                RequireFloat("M_actor_yvonne_iris_01", "_UseDiffRamp", .5f);
                RequireTexture("M_actor_yvonne_iris_01", "_EyeMatcap");
                RequireTexture("M_actor_yvonne_iris_01", "_BaseMap");
                RequireTexture("M_actor_yvonne_iris_01", "_DiffRampMap");
                report.materialContractFailures = materialFailures.ToArray();
                report.materialContractValid = materialFailures.Count == 0;
                if (!report.materialContractValid)
                    throw new InvalidDataException("Yvonne source-backed material contract failed: " + string.Join(", ", materialFailures));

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
                        motion.clip.SampleAnimation(actor.root, 0f);
                        var start = PoseHash(actor.root.transform);
                        float time = Mathf.Clamp(motion.clip.length * .5f, .01f, Mathf.Max(.01f, motion.clip.length - .001f));
                        motion.clip.SampleAnimation(actor.root, time);
                        var end = PoseHash(actor.root.transform);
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
                    && skinning.structureValid && report.formalImportValid && report.materialContractValid
                    && report.playableMotions >= 19 && proofs.Count == 3 && proofs.All(p => p.stateFinite && p.poseChanged && p.rendered && string.IsNullOrEmpty(p.error));
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            catch (Exception error) { report.error = error.ToString(); }
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/render-check.json", JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_YVONNE_RENDER_CHECK_OK" : "ZMD_YVONNE_RENDER_CHECK_REJECTED") + " report=" + Output + "/render-check.json");
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static void ValidateFormalImportEvidence(Report report)
        {
            string path = File.Exists(MaterialRefreshReport) ? MaterialRefreshReport : FormalImportReport;
            if (!File.Exists(path))
                throw new InvalidDataException("Yvonne formal import evidence is missing: " + path);
            var evidence = JsonUtility.FromJson<FormalImportEvidence>(File.ReadAllText(path));
            report.formalImportValid = evidence != null
                && evidence.schema == "zmd-yvonne-formal-import-v3"
                && evidence.passed
                && evidence.sourceMaterialCount == 14
                && evidence.targetMaterialCount == 14
                && evidence.materialBindings != null
                && evidence.materialBindings.Length == 14
                && evidence.mappedTextureSlots != null
                && evidence.mappedTextureSlots.Length > 60
                && evidence.unsupportedTextureSlots != null
                && evidence.missingTextureFiles != null
                && evidence.missingTextureFiles.Length == 0
                && evidence.optionalMotionBindingPaths != null;
            if (evidence != null)
            {
                report.sourceMaterialCount = evidence.sourceMaterialCount;
                report.targetMaterialCount = evidence.targetMaterialCount;
                report.formalMappedTextureCount = evidence.mappedTextureSlots?.Length ?? 0;
                report.formalUnsupportedTextureCount = evidence.unsupportedTextureSlots?.Length ?? 0;
                report.formalMissingTextureCount = evidence.missingTextureFiles?.Length ?? 0;
            }
            if (!report.formalImportValid)
                throw new InvalidDataException("Yvonne formal import evidence is incomplete or stale.");
        }

        static int Rank(string id)
        {
            if (id.IndexOf("overview", StringComparison.OrdinalIgnoreCase) >= 0) return 0;
            if (id.IndexOf("relax", StringComparison.OrdinalIgnoreCase) >= 0) return 1;
            if (id.IndexOf("gacha", StringComparison.OrdinalIgnoreCase) >= 0) return 2;
            return 3;
        }

        static string Safe(string value) => string.Concat((value ?? "motion").Select(c => char.IsLetterOrDigit(c) || c == '_' || c == '-' ? c : '_'));

        struct Pose
        {
            public Vector3 position;
            public Quaternion rotation;
            public Bounds bounds;
        }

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
