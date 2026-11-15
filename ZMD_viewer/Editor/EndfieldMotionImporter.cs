using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>
    /// Imports the user's multi-take FBX into the current character's verified bind space.
    /// The optional, local research adapter is resolved at runtime: the distributable
    /// viewer package does not depend on game files or Assembly-CSharp-Editor.
    /// </summary>
    public static class EndfieldMotionImporter
    {
        const string SourcePath = "Assets/EndfieldLocal/ENDMINF/Anim/chr_0003_endminf_uimodel.fbx";
        const string TargetPath = "Assets/EndfieldLocal/Original/endminf.fbx";
        const string ProfilePath = "Assets/EndfieldPreview/Viewer/Endministrator.asset";
        const string Destination = "Assets/EndfieldPreview/Viewer/Motions";
        const string ControllerPath = "Assets/EndfieldPreview/PreviewAnimation.controller";
        const string ReportPath = "TestResults/ViewerAnimations/motion-catalog.json";
        static readonly string[] BaselineNames = {
            "A_actor_endminf_ui_overview_loop", "A_actor_endminf_ui_relax_sp_02", "A_actor_endminf_uiteam_idle_01"
        };

        [Serializable] public sealed class MotionRecord
        {
            public string id, name, category, sourceClipPath, outputClipPath, bindingStatus, retargetAuditJson, outputSha256;
            public bool loop, reusedBaseline, reusedVerifiedDerived;
            public float duration, frameRate, maximumVertexTravel, maximumBoundsDiagonal, bakeFrameRate;
            public int curves, sampledPoses, densityRetryCount;
        }
        [Serializable] public sealed class Exclusion { public string name, reason; }
        [Serializable] public sealed class ImportReport
        {
            public string schema = "zmd-viewer-motion-catalog-v1";
            public string unity, source, target, sourceSha256, sourceBuild, publicationStatus;
            public string targetSha256, sourceImporterSha256, targetImporterSha256, retargetAdapterSha256, importerSha256;
            public string evidenceBoundary = "Real original-source FBX takes, with measured rest-delta retargeting. Original IK/LookAt/Timeline scheduling is not restored by a clip. Current-only corrective bones retain audited rest-local fallback. Native VFS exports remain separate until source-rest conversion is verified.";
            public string profilePath = ProfilePath;
            public int sourceClipCount, playableClipCount, candidateClipCount, newClipCount, reusedDerivedClipCount;
            public List<MotionRecord> motions = new List<MotionRecord>();
            public List<Exclusion> excluded = new List<Exclusion>();
            public List<Exclusion> failed = new List<Exclusion>();
        }
        sealed class PendingClip
        {
            public string path;
            public AnimationClip clip;
            public EndfieldMotionEntry entry;
        }

        [MenuItem("HoShader/Endfield Viewer/Import original Endministrator motions")]
        public static ImportReport Import()
        {
            var sourcePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SourcePath);
            var targetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TargetPath);
            if (sourcePrefab == null || targetPrefab == null)
                throw new InvalidOperationException("The local original character model and animation FBX must be imported first. No proprietary assets are bundled with ZMD_viewer.");
            var helper = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("HoShader.ZMD.Tests.EndfieldRestDeltaRetargeter", false)).FirstOrDefault(t => t != null);
            var bake = helper?.GetMethod("Bake", BindingFlags.Public | BindingFlags.Static);
            if (bake == null) throw new InvalidOperationException("The verified local rest-delta adapter is unavailable. Install the existing EndfieldRestDeltaRetargeter and EndfieldAssetPreparation validation sources in this local project's Assets/Editor. The viewer never falls back to copying incompatible FBX local curves.");
            var auditType = bake.GetParameters()[4].ParameterType;
            Directory.CreateDirectory(Destination);
            AssetDatabase.Refresh();
            var report = new ImportReport {
                unity = Application.unityVersion, source = SourcePath, target = TargetPath,
                sourceSha256 = Sha256(SourcePath), targetSha256 = Sha256(TargetPath),
                sourceImporterSha256 = Sha256(SourcePath + ".meta"), targetImporterSha256 = Sha256(TargetPath + ".meta"),
                retargetAdapterSha256 = Sha256("Assets/Editor/EndfieldRestDeltaRetargeter.cs") + ":" + Sha256("Assets/Editor/EndfieldAssetPreparation.cs"),
                importerSha256 = Sha256(Path.Combine(UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(EndfieldMotionImporter).Assembly).resolvedPath, "Editor/EndfieldMotionImporter.cs")),
                sourceBuild = "user-supplied historical animation archive; exact original game build not established"
            };
            ImportReport previous = null;
            if (File.Exists(ReportPath))
            {
                try { previous = JsonUtility.FromJson<ImportReport>(File.ReadAllText(ReportPath)); }
                catch (Exception error) { Debug.LogWarning("ZMD_VIEWER_MOTION_CACHE_IGNORED " + error.Message); }
            }
            bool sameInputs = previous != null && previous.unity == report.unity
                && previous.sourceSha256 == report.sourceSha256 && previous.targetSha256 == report.targetSha256
                && previous.sourceImporterSha256 == report.sourceImporterSha256 && previous.targetImporterSha256 == report.targetImporterSha256
                && previous.retargetAdapterSha256 == report.retargetAdapterSha256 && previous.importerSha256 == report.importerSha256;
            var sourceClips = AssetDatabase.LoadAllAssetsAtPath(SourcePath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).OrderBy(c => c.name).ToArray();
            report.sourceClipCount = sourceClips.Length;
            var sourceRig = Object.Instantiate(sourcePrefab);
            var targetRig = Object.Instantiate(targetPrefab);
            sourceRig.hideFlags = targetRig.hideFlags = HideFlags.HideAndDontSave;
            foreach (var a in sourceRig.GetComponentsInChildren<Animator>(true).Concat(targetRig.GetComponentsInChildren<Animator>(true))) a.enabled = false;
            var entries = new List<EndfieldMotionEntry>();
            var pending = new List<PendingClip>();
            try
            {
                foreach (var source in sourceClips)
                {
                    if (!source.name.StartsWith("A_actor_endminf_", StringComparison.Ordinal) || source.name.IndexOf("additive", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        report.excluded.Add(new Exclusion { name = source.name, reason = "Additive layers or other actors are not standalone character motions." });
                        continue;
                    }
                    AnimationClip generated = null;
                    try
                    {
                        string existingPath = BaselineNames.Contains(source.name)
                            ? "Assets/EndfieldLocal/PreparedOriginal/" + source.name + ".anim" : null;
                        var clip = existingPath != null ? AssetDatabase.LoadAssetAtPath<AnimationClip>(existingPath) : null;
                        bool reused = clip != null;
                        string adapterAudit = "Existing validated baseline asset preserved byte-for-byte.";
                        string path = reused ? existingPath : Destination + "/" + source.name + ".anim";
                        MotionRecord cached = sameInputs ? previous.motions.FirstOrDefault(m => m.id == source.name && m.outputClipPath == path) : null;
                        bool reusedDerived = !reused && cached != null && !string.IsNullOrEmpty(cached.outputSha256)
                            && File.Exists(path) && Sha256(path) == cached.outputSha256;
                        int retries = 0;
                        float bakeFrameRate = source.frameRate;
                        if (reusedDerived)
                        {
                            clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                            if (clip == null) throw new InvalidOperationException("Cached animation no longer imports: " + path);
                            adapterAudit = cached.retargetAuditJson;
                            bakeFrameRate = cached.bakeFrameRate;
                            retries = cached.densityRetryCount;
                            report.reusedDerivedClipCount++;
                        }
                        else if (!reused)
                        {
                            generated = BakeAccurately(bake, auditType, source, sourceRig, targetRig,
                                out adapterAudit, out bakeFrameRate, out retries);
                            CopyNonTransformCurves(source, generated, targetRig);
                            var settings = AnimationUtility.GetAnimationClipSettings(source);
                            settings.loopTime = IsLoop(source.name);
                            AnimationUtility.SetAnimationClipSettings(generated, settings);
                            generated.EnsureQuaternionContinuity();
                            // Keep all generated clips transient until the complete batch passes.
                            // One rejected take must not dirty a previously verified clip through
                            // an existing profile/controller reference, even before SaveAssets.
                            Validate(generated, targetRig);
                            clip = generated;
                            report.newClipCount++;
                        }
                        var record = Validate(clip, targetRig);
                        record.id = source.name;
                        record.name = DisplayName(source.name);
                        record.category = Category(source.name);
                        record.sourceClipPath = SourcePath;
                        record.outputClipPath = path;
                        record.loop = IsLoop(source.name);
                        record.reusedBaseline = reused;
                        record.reusedVerifiedDerived = reusedDerived;
                        record.bakeFrameRate = bakeFrameRate;
                        record.densityRetryCount = retries;
                        record.retargetAuditJson = adapterAudit;
                        report.motions.Add(record);
                        var entry = new EndfieldMotionEntry {
                            id = source.name, displayName = record.name, category = record.category,
                            source = SourcePath, provenance = report.sourceBuild + "; SHA256=" + report.sourceSha256,
                            bindingStatus = record.bindingStatus, clip = clip, loop = record.loop
                        };
                        entries.Add(entry);
                        if (generated != null)
                        {
                            pending.Add(new PendingClip { path = path, clip = generated, entry = entry });
                            generated = null;
                        }
                    }
                    catch (Exception error)
                    {
                        Exception detail = error is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : error;
                        report.failed.Add(new Exclusion { name = source.name, reason = detail.ToString() });
                        Debug.LogWarning("ZMD_VIEWER_MOTION_REJECTED " + source.name + ": " + detail.Message);
                    }
                    finally { if (generated != null) Object.DestroyImmediate(generated); }
                }
                report.candidateClipCount = entries.Count;
                if (entries.Count < 12)
                    report.failed.Add(new Exclusion { name = "[batch]", reason = "Fewer than the existing minimum of 12 validated standalone motions; published assets were preserved." });
                if (report.failed.Count > 0)
                {
                    report.publicationStatus = "rejected-batch-existing-profile-controller-clips-and-successful-catalog-preserved";
                    // A rejected attempt is evidence, not the next successful cache manifest.
                    string rejected = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(ReportPath), "Rejected"));
                    Directory.CreateDirectory(rejected);
                    string path = Path.Combine(rejected, "motion-catalog-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + ".json");
                    File.WriteAllText(path, JsonUtility.ToJson(report, true));
                    Debug.LogWarning("ZMD_VIEWER_MOTION_BATCH_REJECTED candidates=" + entries.Count + " failed=" + report.failed.Count + "; verified assets unchanged; report=" + path);
                    return report;
                }
                // Preserve the existing successful publication path and GUIDs, but only
                // after every candidate has passed the original validation contract.
                foreach (var item in pending)
                {
                    var retained = AssetDatabase.LoadAssetAtPath<AnimationClip>(item.path);
                    if (retained != null)
                    {
                        EditorUtility.CopySerialized(item.clip, retained);
                        EditorUtility.SetDirty(retained);
                    }
                    else
                    {
                        retained = item.clip;
                        AssetDatabase.CreateAsset(retained, item.path);
                        item.clip = null; // Persistent asset ownership passed to AssetDatabase.
                    }
                    item.entry.clip = retained;
                }
            }
            finally
            {
                foreach (var item in pending) if (item.clip != null) Object.DestroyImmediate(item.clip);
                Object.DestroyImmediate(sourceRig); Object.DestroyImmediate(targetRig);
            }
            var profile = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
            if (profile == null) { profile = ScriptableObject.CreateInstance<EndfieldCharacterDefinition>(); AssetDatabase.CreateAsset(profile, ProfilePath); }
            profile.characterId = "chr_0003_endminf";
            profile.displayName = "女管理员 / Endministrator";
            profile.sourceEvidence = "Original current model; user-supplied original animation archive. See TestResults/ViewerAnimations/motion-catalog.json for binding, geometry, and provenance evidence.";
            profile.motions = entries.OrderBy(e => e.id == BaselineNames[0] ? 0 : 1).ThenBy(e => e.category).ThenBy(e => e.id).ToArray();
            EditorUtility.SetDirty(profile);
            ExtendController(profile.motions);
            AssetDatabase.SaveAssets();
            report.publicationStatus = "published-complete-validated-batch";
            foreach (var record in report.motions) record.outputSha256 = Sha256(record.outputClipPath);
            report.playableClipCount = entries.Count;
            string output = Path.GetFullPath(ReportPath);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            if (File.Exists(output))
            {
                string history = Path.Combine(Path.GetDirectoryName(output), "History");
                Directory.CreateDirectory(history);
                File.Copy(output, Path.Combine(history, "motion-catalog-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff") + ".json"));
            }
            File.WriteAllText(output, JsonUtility.ToJson(report, true));
            Debug.Log("ZMD_VIEWER_MOTION_IMPORT playable=" + report.playableClipCount + " new=" + report.newClipCount + " cached=" + report.reusedDerivedClipCount + " excluded=" + report.excluded.Count + " failed=" + report.failed.Count + " report=" + output);
            return report;
        }

        public static void ImportAll()
        {
            try { var report = Import(); if (Application.isBatchMode) EditorApplication.Exit(report.playableClipCount >= 12 && report.failed.Count == 0 ? 0 : 1); }
            catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); else throw; }
        }

        static AnimationClip BakeAccurately(MethodInfo bake, Type auditType, AnimationClip original,
            GameObject sourceRig, GameObject targetRig, out string auditJson, out float frameRate, out int retries)
        {
            auditJson = null; frameRate = Mathf.Max(original.frameRate, 30f); retries = 0;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                AnimationClip denserSource = null;
                try
                {
                    // Changing only the temporary clip's sampling metadata preserves
                    // every authored source key. The existing adapter still applies
                    // its exact 5 mm off-grid validation threshold at every density.
                    var input = original;
                    frameRate = Mathf.Max(original.frameRate, 30f) * (1 << attempt);
                    if (attempt > 0) { denserSource = Object.Instantiate(original); denserSource.frameRate = frameRate; input = denserSource; }
                    var audit = Activator.CreateInstance(auditType);
                    var result = (AnimationClip)bake.Invoke(null, new[] { (object)input, sourceRig, targetRig, original.name, audit });
                    auditJson = JsonUtility.ToJson(audit, false);
                    retries = attempt;
                    return result;
                }
                catch (TargetInvocationException invocation) when (attempt < 2
                    && invocation.InnerException is InvalidOperationException
                    && invocation.InnerException.Message.StartsWith("Baked rest-delta clip disagrees with source deformation by ", StringComparison.Ordinal))
                {
                    Debug.Log("ZMD_VIEWER_MOTION_DENSITY_RETRY " + original.name + " nextFps=" + (frameRate * 2f)
                        + "; original 5mm tolerance unchanged; " + invocation.InnerException.Message);
                }
                finally { if (denserSource != null) Object.DestroyImmediate(denserSource); }
            }
            throw new InvalidOperationException("Unreachable motion sampling state.");
        }

        static void CopyNonTransformCurves(AnimationClip source, AnimationClip target, GameObject rig)
        {
            var paths = rig.GetComponentsInChildren<Transform>(true).Select(t => AnimationUtility.CalculateTransformPath(t, rig.transform)).ToArray();
            foreach (var b in AnimationUtility.GetCurveBindings(source).Where(b => b.type != typeof(Transform)))
            {
                string path = UniqueSuffix(b.path, paths);
                if (path == null) throw new InvalidOperationException("Unbound non-Transform animation channel: " + b.path + "/" + b.propertyName);
                var mapped = b; mapped.path = path;
                AnimationUtility.SetEditorCurve(target, mapped, AnimationUtility.GetEditorCurve(source, b));
            }
            if (AnimationUtility.GetObjectReferenceCurveBindings(source).Length > 0)
                throw new InvalidOperationException("Object-reference animation requires an explicitly audited material/object binding adapter.");
        }

        static MotionRecord Validate(AnimationClip clip, GameObject rig)
        {
            if (clip == null || !float.IsFinite(clip.length) || clip.length <= 0f) throw new InvalidOperationException("Empty animation.");
            var transforms = rig.GetComponentsInChildren<Transform>(true);
            var paths = new HashSet<string>(transforms.Select(t => AnimationUtility.CalculateTransformPath(t, rig.transform)));
            var bindings = AnimationUtility.GetCurveBindings(clip);
            if (bindings.Length == 0) throw new InvalidOperationException("Animation has no curves.");
            foreach (var binding in bindings)
            {
                if (!paths.Contains(binding.path)) throw new InvalidOperationException("Unresolved target curve path: " + binding.path);
                var transform = string.IsNullOrEmpty(binding.path) ? rig.transform : rig.transform.Find(binding.path);
                if (binding.type != typeof(Transform) && transform.GetComponent(binding.type) == null)
                    throw new InvalidOperationException("Missing target component for curve: " + binding.type + " at " + binding.path);
                foreach (var key in AnimationUtility.GetEditorCurve(clip, binding).keys)
                    if (!float.IsFinite(key.time) || !float.IsFinite(key.value)) throw new InvalidOperationException("Nonfinite curve value: " + binding.path);
            }
            var positions = transforms.Select(t => t.localPosition).ToArray();
            var rotations = transforms.Select(t => t.localRotation).ToArray();
            var scales = transforms.Select(t => t.localScale).ToArray();
            var renderers = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).ToArray();
            if (renderers.Length == 0) throw new InvalidOperationException("No skinned geometry for motion validation.");
            var meshes = renderers.Select(_ => new Mesh()).ToArray();
            Vector3[][] first = null;
            var record = new MotionRecord { duration = clip.length, frameRate = clip.frameRate, curves = bindings.Length,
                bindingStatus = "verified: exact target paths/components; finite curves; seven evaluated skinned poses; rest-delta adapter off-grid checks" };
            try
            {
                for (int sample = 0; sample < 7; sample++)
                {
                    Restore(transforms, positions, rotations, scales);
                    clip.SampleAnimation(rig, clip.length * sample / 7f);
                    if (sample == 0) first = new Vector3[renderers.Length][];
                    var bounds = new Bounds(); bool any = false;
                    for (int i = 0; i < renderers.Length; i++)
                    {
                        renderers[i].BakeMesh(meshes[i]);
                        var vertices = meshes[i].vertices;
                        if (sample == 0) first[i] = vertices;
                        for (int v = 0; v < vertices.Length; v++)
                        {
                            var world = renderers[i].transform.TransformPoint(vertices[v]);
                            if (!float.IsFinite(world.x) || !float.IsFinite(world.y) || !float.IsFinite(world.z)) throw new InvalidOperationException("Nonfinite animated skinned vertex.");
                            if (!any) { bounds = new Bounds(world, Vector3.zero); any = true; } else bounds.Encapsulate(world);
                            if (sample > 0) record.maximumVertexTravel = Mathf.Max(record.maximumVertexTravel, Vector3.Distance(vertices[v], first[i][v]));
                        }
                    }
                    record.maximumBoundsDiagonal = Mathf.Max(record.maximumBoundsDiagonal, bounds.size.magnitude);
                    if (bounds.size.magnitude > 10f || bounds.size.magnitude < .2f) throw new InvalidOperationException("Animated body bounds are outside measured metre-space sanity limits: " + bounds);
                    record.sampledPoses++;
                }
                if (record.maximumVertexTravel < .00001f) throw new InvalidOperationException("Animation produces no evaluated skinned motion.");
                return record;
            }
            finally { Restore(transforms, positions, rotations, scales); foreach (var mesh in meshes) Object.DestroyImmediate(mesh); }
        }

        static void Restore(Transform[] transforms, Vector3[] positions, Quaternion[] rotations, Vector3[] scales)
        { for (int i = 0; i < transforms.Length; i++) { transforms[i].localPosition = positions[i]; transforms[i].localRotation = rotations[i]; transforms[i].localScale = scales[i]; } }
        static string UniqueSuffix(string source, string[] paths)
        {
            if (paths.Contains(source)) return source;
            var segments = source.Split('/');
            for (int i = 0; i < segments.Length; i++) { string suffix = string.Join("/", segments.Skip(i)); var matches = paths.Where(p => p == suffix || p.EndsWith("/" + suffix, StringComparison.Ordinal)).ToArray(); if (matches.Length == 1) return matches[0]; }
            return null;
        }
        static void ExtendController(EndfieldMotionEntry[] motions)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) return;
            var machine = controller.layers[0].stateMachine;
            foreach (var motion in motions)
            {
                var state = machine.states.FirstOrDefault(s => s.state.name == motion.clip.name).state;
                if (state == null) state = machine.AddState(motion.clip.name);
                state.motion = motion.clip;
            }
            EditorUtility.SetDirty(controller);
        }
        static bool IsLoop(string name) => name.IndexOf("loop", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0;
        static string Category(string name)
        {
            if (name.Contains("_to_") || name.EndsWith("_start", StringComparison.Ordinal)) return "Transition";
            if (name.Contains("uiteam")) return "Team";
            if (name.Contains("relax")) return "Relax";
            if (name.Contains("weapon")) return "Weapon";
            if (name.Contains("skill")) return "Skill";
            if (name.Contains("equip")) return "Equipment";
            if (name.Contains("upgrade")) return "Upgrade";
            return "Overview";
        }
        static string DisplayName(string name) => name.Replace("A_actor_endminf_", "").Replace('_', ' ');
        static string Sha256(string path) { using (var sha = System.Security.Cryptography.SHA256.Create()) using (var stream = File.OpenRead(path)) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
    }
}
