// Compiled only in the private scratch project created by ho_motion.py.
// One local writer, one Unity process, no scene loading, ports or persistent service registration.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using HoLive.Motion;
using Object = UnityEngine.Object;
using Debug = UnityEngine.Debug;

namespace HoLive.Offline
{
    public static class HoMotionWorker
    {
#pragma warning disable 0649
        [Serializable] sealed class Job
        {
            public string id, action, source, take, rig, target, plan, reference, referenceTake, model, name, bind, outputRig;
            public float[] times, from, range, anchor;
            public float at, fade, strength;
            public int stride, confidenceFrames;
            public float confidenceFps;
            public bool fbx, draft;
            public float pad, sampleFps;
        }
#pragma warning restore 0649
        [Serializable] sealed class ClipInfo
        {
            public string name, rig;
            public float fps, seconds;
            public int bindings;
            public string[] targets;
        }
        [Serializable] sealed class Point { public float seconds; public float[] values; }
        [Serializable] sealed class Result
        {
            public string id, error, take;
            public ClipInfo[] clips;
            public Point[] samples;
            public string[] changed;
            public int events, preserved, layers;
            public long preservedKeys, elapsedMs;
            public bool verified;
            public float[] sourceRange;
            public float maxChange, maxOutside, peakTime, roundTripMm, roundTripDegrees;
        }
        static readonly Encoding Utf8 = new UTF8Encoding(false);
        static readonly Dictionary<string, string> Imported = new Dictionary<string, string>();
        static string exchange, ready, request, reply;
        static double last, pulse, next, idle;
        static bool busy, done;

        public static void Run()
        {
            var root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            if (!Application.isBatchMode || !File.Exists(Path.Combine(root, ".holive-motion-host")) ||
                File.ReadAllText(Path.Combine(root, ".holive-motion-host")).Trim() != "HOLIVE_MOTION_V1")
                throw new InvalidOperationException("Expected a disposable HoLive motion host.");
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string[] args = Environment.GetCommandLineArgs();
            string GetArg(string flag) => args[Array.IndexOf(args, flag) + 1];
            idle = Math.Max(5, Math.Min(1800, int.Parse(GetArg("-hoIdle"))));
            exchange = Path.Combine(root, "Exchange");
            ready = Path.Combine(exchange, "ready");
            request = Path.Combine(exchange, "request.json");
            reply = Path.Combine(exchange, "reply.json");
            last = pulse = EditorApplication.timeSinceStartup;
            AssetDatabase.DisallowAutoRefresh();
            EditorApplication.update += Tick;
            File.WriteAllText(ready, GetArg("-hoSession"), Utf8);
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (busy || done || now < next) return;
            next = now + .02;
            if (File.Exists(Path.Combine(exchange, "stop")) || (now - last >= idle && !File.Exists(request)))
            {
                done = true;
                EditorApplication.update -= Tick;
                File.Delete(ready);
                AssetDatabase.AllowAutoRefresh();
                EditorApplication.Exit(0);
                return;
            }
            if (now - pulse >= 1) { File.SetLastWriteTimeUtc(ready, DateTime.UtcNow); pulse = now; }
            if (!File.Exists(request) || File.Exists(reply)) return;
            busy = true;
            var watch = Stopwatch.StartNew();
            var result = new Result();
            try
            {
                string data = File.ReadAllText(request, Utf8);
                File.Delete(request);
                var job = JsonUtility.FromJson<Job>(data);
                if (job == null || !Guid.TryParseExact(job.id, "N", out _)) throw new ArgumentException("Invalid job id.");
                result.id = job.id;
                Execute(job, result);
            }
            catch (Exception ex) { result.error = ex.Message; Debug.LogWarning(ex.ToString()); }
            finally
            {
                result.elapsedMs = watch.ElapsedMilliseconds;
                File.WriteAllText(reply + ".next", JsonUtility.ToJson(result), Utf8);
                File.Move(reply + ".next", reply);
                last = EditorApplication.timeSinceStartup;
                busy = false;
            }
        }

        static void Import(string path, string rig, string bind = null, bool rest = false)
        {
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("Assets/Inputs/", StringComparison.Ordinal)
                || path.Contains('\\') || path.Contains(':') || path.Split('/').Any(p => p == ".." || p == "." || p == "")
                || !File.Exists(path) || !(path.EndsWith(".anim") || path.EndsWith(".fbx")))
                throw new ArgumentException("Invalid staged animation.");
            string mode = rig + (rest ? "-rest" : "") + (string.IsNullOrEmpty(bind) ? "" : "-" + Path.GetFileNameWithoutExtension(bind));
            if (Imported.TryGetValue(path, out var previous) && previous == mode) return;
            if (AssetImporter.GetAtPath(path) == null)
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            if (path.EndsWith(".fbx"))
            {
                var fi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (!fi) throw new IOException("FBX import failed " + path);
                var kind = rig == "generic" ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.Human;
                if (fi.userData != "holive-motion-2-" + mode || fi.animationType != kind)
                {
                    fi.importAnimation = !rest;
                    fi.materialImportMode = ModelImporterMaterialImportMode.None;
                    fi.importCameras = fi.importLights = false;
                    fi.animationType = kind;
                    fi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    fi.animationCompression = ModelImporterAnimationCompression.Off;
                    fi.resampleCurves = true;
                    fi.optimizeGameObjects = false;
                    var clips = fi.defaultClipAnimations;
                    foreach (var c in clips)
                    {
                        c.keepOriginalOrientation = c.keepOriginalPositionXZ = c.keepOriginalPositionY = true;
                        c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = c.loopTime = c.loopPose = false;
                    }
                    if (!rest) fi.clipAnimations = clips;
                    if (!string.IsNullOrEmpty(bind))
                    {
                        if (rig != "human" || rest || path == bind || !bind.EndsWith(".fbx"))
                            throw new ArgumentException("Supply a separate Humanoid bind FBX.");
                        Import(bind, "human", null, true);
                        var template = AssetDatabase.LoadAssetAtPath<GameObject>(bind);
                        var animator = template ? template.GetComponentInChildren<Animator>(true) : null;
                        if (!animator || !animator.avatar || !animator.avatar.isValid || !animator.avatar.isHuman)
                            throw new ArgumentException("Invalid bind Avatar.");
                        var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                        HashSet<string> Paths(GameObject model) => model.GetComponentsInChildren<Transform>(true)
                            .Select(t => AnimationUtility.CalculateTransformPath(t, model.transform)).ToHashSet();
                        if (!source || !Paths(template).SetEquals(Paths(source)))
                            throw new ArgumentException("Bind FBX must have the source skeleton hierarchy.");
                        var desc = ((ModelImporter)AssetImporter.GetAtPath(bind)).humanDescription;
                        if (desc.skeleton == null || desc.skeleton.Length == 0)
                            throw new ArgumentException("The bind FBX has no Humanoid rest pose.");
                        desc.skeleton = desc.skeleton.Select((s, i) => new SkeletonBone
                        {
                            name = i == 0 ? Path.GetFileNameWithoutExtension(path) : s.name,
                            position = s.position, rotation = s.rotation, scale = s.scale
                        }).ToArray();
                        fi.humanDescription = desc;
                    }
                    fi.userData = "holive-motion-2-" + mode;
                    fi.SaveAndReimport();
                }
            }
            Imported[path] = mode;
        }

        static AnimationClip Select(AnimationClip[] clips, string name)
        {
            var found = clips.Where(c => string.IsNullOrEmpty(name) || c.name == name).ToArray();
            if (found.Length != 1) throw new ArgumentException("Select one take with --take. Choices " +
                string.Join(", ", clips.Select(c => c.name)));
            return found[0];
        }

        static ClipInfo Describe(AnimationClip clip, bool list) => new ClipInfo
        {
            name = clip.name, rig = clip.humanMotion ? "human" : "generic",
            seconds = clip.length, fps = clip.frameRate, bindings = AnimationUtility.GetCurveBindings(clip).Length,
            targets = list ? HoMotionTargets.List(clip) : null
        };

        static HoMotionPlan Plan(Job job, AnimationClip clip)
        {
            if (job.action == "borrow")
            {
                Import(job.reference, job.rig);
                var reference = Select(HoMotionBatch.Clips(job.reference), job.referenceTake);
                if (reference.humanMotion != clip.humanMotion) throw new ArgumentException("Cannot mix Humanoid and Generic.");
                var pose = new HoMotionLayer {
                    name = "Borrow " + job.target, target = job.target, mode = "pose",
                    start = job.range[0], end = job.range[1], fade = job.fade, strength = job.strength,
                    keys = HoMotionEdit.Borrow(reference, job.target, job.from[0], job.from[1], job.stride)
                };
                return new HoMotionPlan { layers = new[] { pose } };
            }
            var doc = HoMotionPlan.Parse(job.plan);
            if (job.anchor != null && job.anchor.Length > 0)
            {
                if (doc.layers.Length != 1 || doc.layers[0].mode != "heal" || !HoMotionTargets.IsDigits(doc.layers[0].target))
                    throw new ArgumentException("One finger repair is required to pin a hand shape.");
                var pose = HoMotionEdit.PinRepair(clip, doc, 0, job.at);
                pose.keys[1].values = HoMotionHands.Muscles(job.anchor);
                doc.layers[0] = pose;
            }
            return doc;
        }

        static void Verify(AnimationClip source, AnimationClip edited, AnimationClip saved, EditorCurveBinding[] edits, Result result)
        {
            if (!saved || source.humanMotion != saved.humanMotion || Mathf.Abs(source.length - saved.length) > .0001f ||
                Mathf.Abs(source.frameRate - saved.frameRate) > .0001f)
                throw new InvalidOperationException("Clip length, rig, or frame rate changed.");
            var before = AnimationUtility.GetAnimationEvents(source);
            var after = AnimationUtility.GetAnimationEvents(saved);
            result.events = before.Length;
            if (!before.Select(e => (e.time, e.functionName, e.stringParameter, e.floatParameter, e.intParameter, e.messageOptions))
                .SequenceEqual(after.Select(e => (e.time, e.functionName, e.stringParameter, e.floatParameter, e.intParameter, e.messageOptions))))
                throw new InvalidOperationException("An animation event changed.");
            var changed = new HashSet<EditorCurveBinding>(edits);
            var union = new HashSet<EditorCurveBinding>(AnimationUtility.GetCurveBindings(source));
            union.UnionWith(changed);
            if (!union.SetEquals(AnimationUtility.GetCurveBindings(saved))) throw new InvalidOperationException("Binding set changed.");
            foreach (var b in union)
            {
                bool modify = changed.Contains(b);
                var expected = AnimationUtility.GetEditorCurve(modify ? edited : source, b);
                var actual = AnimationUtility.GetEditorCurve(saved, b);
                if (expected == null || actual == null || expected.length != actual.length || !expected.keys.SequenceEqual(actual.keys))
                    throw new InvalidOperationException("Verification failed for " + b.path + "/" + b.propertyName);
                if (!modify) { result.preserved++; result.preservedKeys += expected.length; }
            }
            result.verified = true;
        }

        static void Difference(AnimationClip source, AnimationClip edited, HoMotionPlan plan,
            EditorCurveBinding[] writes, Result report)
        {
            float start = report.sourceRange[0];
            var active = plan.layers.Where(l => !l.muted && l.strength > 0)
                .Select(l => (l.start, l.end, bindings: HoMotionTargets.Bindings(l.target))).ToArray();
            int count = Mathf.CeilToInt(edited.length * edited.frameRate);
            foreach (var b in writes)
            {
                var before = AnimationUtility.GetEditorCurve(source, b);
                var after = AnimationUtility.GetEditorCurve(edited, b);
                var intervals = active.Where(a => a.bindings.Contains(b)).ToArray();
                for (int i = 0; i <= count; i++)
                {
                    float local = Mathf.Min(i / edited.frameRate, edited.length);
                    float t = start + local;
                    float delta = Mathf.Abs(after.Evaluate(local) - (before?.Evaluate(local) ?? 0));
                    if (!float.IsFinite(delta)) throw new InvalidDataException("Non-finite edited sample.");
                    if (delta > report.maxChange) { report.maxChange = delta; report.peakTime = t; }
                    bool inside = false;
                    foreach (var interval in intervals)
                        if (interval.start - .00002f <= t && t <= interval.end + .00002f) { inside = true; break; }
                    if (!inside) report.maxOutside = Mathf.Max(report.maxOutside, delta);
                }
            }
            if (report.maxOutside > .001f) throw new InvalidDataException(
                $"Out-of-range curve change {report.maxOutside:G5}. Check the source clock and tangents.");
        }

        static HoMotionAvatar Target(Job job, AnimationClip src, out GameObject model)
        {
            string path = string.IsNullOrEmpty(job.model) ? job.source : job.model;
            if (path.EndsWith(".horig", StringComparison.Ordinal))
            {
                if (!src.humanMotion || !System.Text.RegularExpressions.Regex.IsMatch(path,
                    @"\AExchange/[0-9a-f]{64}_profile\.horig\z"))
                    throw new ArgumentException("Invalid Humanoid profile.");
                var rig = new HoMotionAvatar(Path.Combine(exchange, Path.GetFileName(path)));
                model = rig.Model;
                return rig;
            }
            if (!path.EndsWith(".fbx")) throw new ArgumentException("Choose a .fbx or .horig target.");
            if (path != job.source) Import(path, src.humanMotion ? "human" : "generic");
            model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            return null;
        }

        static void Contact(Job job, AnimationClip src, string basePath, Result result)
        {
            using var profile = Target(job,src,out var model);
            string path = basePath + ".hotake";
            string asset = "Assets/" + job.id + ".anim";
            AnimationClip excerpt = null, output = null;
            try
            {
                if (job.range?.Length == 2) excerpt = HoMotionEdit.Excerpt(src, job.range[0], job.range[1]);
                var binding = excerpt ? excerpt : src;
                bool human = job.outputRig == "human";
                if (!human && job.outputRig != "generic") throw new ArgumentException("Unknown contact output rig");
                output = human ? HoMotionContactClip.BakeHuman(binding, model, path) :
                                 HoMotionContactClip.Bake(binding, model, path);
                output.name = job.name;
                var created = HoMotionBatch.Save(output, asset);
                created.name = job.name;
                EditorUtility.SetDirty(created);
                AssetDatabase.SaveAssetIfDirty(created);
                AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(asset);
                var error = HoMotionContactClip.Measure(binding, model, path, saved);
                result.roundTripMm = error.mm;
                result.roundTripDegrees = error.degrees;
                result.verified = true;
                if (human)
                    HoMotionTake.Write(saved, model, basePath + ".played", saved.frameRate);
                File.Copy(asset, basePath + ".anim");
            }
            finally
            {
                if (output) Object.DestroyImmediate(output);
                if (excerpt) Object.DestroyImmediate(excerpt);
                if (File.Exists(asset)) AssetDatabase.DeleteAsset(asset);
            }
        }

        static void Execute(Job job, Result result)
        {
            Import(job.source, job.rig, job.bind);
            var clips = HoMotionBatch.Clips(job.source);
            if (clips.Length == 0) throw new ArgumentException("No animation found. Check the rig or try --rig generic.");
            result.clips = clips.Select(c => Describe(c, job.action == "inspect")).ToArray();
            if (job.action == "inspect" && (job.times == null || job.times.Length == 0) && string.IsNullOrEmpty(job.take)) return;
            var src = Select(clips, job.take);
            result.take = src.name;
            if (job.action == "inspect")
            {
                result.samples = (job.times ?? Array.Empty<float>()).Select(t => new Point {
                    seconds = t, values = HoMotionEdit.Capture(src, job.target, t)
                }).ToArray();
                return;
            }
            if (job.source.EndsWith(".fbx") && src.humanMotion != (job.rig == "human"))
                throw new ArgumentException("FBX rig does not match --rig. Inspect the model or try --rig generic.");
            if (AnimationUtility.GetObjectReferenceCurveBindings(src).Length != 0 ||
                AnimationUtility.GetAnimationEvents(src).Any(e => e.objectReferenceParameter))
                throw new ArgumentException("Use HoMotionBatch in the source project to preserve external object references.");
            if (job.confidenceFrames > 0 && (Mathf.Abs(job.confidenceFps - src.frameRate) > .001f ||
                job.confidenceFrames != Mathf.RoundToInt(src.frameRate * src.length) + 1))
                throw new ArgumentException("Confidence CSV frame count or frame rate does not match the selected take.");
            string basePath = Path.Combine(exchange, job.id);
            if (job.action == "contact")
            {
                Contact(job, src, basePath, result);
                return;
            }
            var plan = Plan(job, src);
            result.layers = plan.layers.Length;
            var edited = HoMotionEdit.Bake(src, plan, out var writes);
            string asset = "Assets/" + job.id + ".anim";
            AnimationClip excerpt = null;
            try
            {
                if (writes.Length == 0 && job.action != "export") throw new ArgumentException("No enabled edits.");
                result.changed = writes.Select(b => b.path + "/" + b.propertyName).ToArray();
                result.sourceRange = new[] { 0f, src.length };
                bool trim = job.action == "export" && job.range?.Length == 2;
                if (job.draft || trim)
                {
                    var active = plan.layers.Where(l => !l.muted && l.strength > 0).ToArray();
                    float a = trim ? job.range[0] : Mathf.Max(0, Mathf.Floor((active.Min(l => l.start) - job.pad) * src.frameRate) / src.frameRate);
                    float b = trim ? job.range[1] : Mathf.Min(src.length, Mathf.Ceil((active.Max(l => l.end) + job.pad) * src.frameRate) / src.frameRate);
                    result.sourceRange = new[] { a, b };
                    excerpt = HoMotionEdit.Excerpt(src, a, b);
                    var shortClip = HoMotionEdit.Excerpt(edited, a, b);
                    Object.DestroyImmediate(edited);
                    edited = shortClip;
                }
                var saved = HoMotionBatch.Save(edited, asset);
                saved.name = job.name;
                EditorUtility.SetDirty(saved);
                AssetDatabase.SaveAssetIfDirty(saved);
                AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                saved = AssetDatabase.LoadAssetAtPath<AnimationClip>(asset);
                Verify(excerpt ? excerpt : src, edited, saved, writes, result);
                Difference(excerpt ? excerpt : src, saved, plan, writes, result);
                if (job.fbx)
                {
                    using var profile = Target(job,src,out var model);
                    HoMotionTake.Write(saved, model, basePath + ".hotake", job.sampleFps);
                }
                File.WriteAllText(basePath + ".json", plan.Json(), Utf8);
                File.Copy(asset, basePath + ".anim");
            }
            finally
            {
                Object.DestroyImmediate(edited);
                if (excerpt) Object.DestroyImmediate(excerpt);
                if (File.Exists(asset)) AssetDatabase.DeleteAsset(asset);
            }
        }
    }
}
