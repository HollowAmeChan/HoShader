using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoLive.Motion
{
    /// <summary>Turn a solved HOTAKE01 into a target-specific, absolute Transform animation.
    /// Use the same model and binding clip as HoMotionTake.Write. No prefab or scene is modified.</summary>
    public static class HoMotionContactClip
    {
        sealed class Track
        {
            public Transform joint;
            public string path;
            public int depth;
            public Vector3 bind;
            public Vector3[] position;
            public Quaternion[] rotation;
        }

        sealed class Samples
        {
            public Track[] tracks, sorted;
            public int count;
            public float fps;

            public Samples(string path, HoMotionRig rig, AnimationClip bindingClip)
            {
                using var file = File.OpenRead(path);
                using var read = new BinaryReader(file);
                if (Encoding.ASCII.GetString(read.ReadBytes(8)) != "HOTAKE01")
                    throw new InvalidDataException("Expected a HOTAKE01 file.");
                int n = read.ReadInt32();
                count = read.ReadInt32();
                fps = read.ReadSingle();
                if (n != rig.Joints.Length || n < 1 || count < 2 || !(fps > 0 && fps <= 500) ||
                    (long)count * n * 28 > file.Length)
                    throw new InvalidDataException("The selected skeleton or sample clock does not match the take.");
                // A changed arm length leaves the same Humanoid names and parents.
                // Compare against the same calibrated reference as HoMotionTake.Write.
                // Do not reset the rig used to localize curves. Its actual prefab bind offsets
                // may differ from the Avatar T-pose (in particular around eyes and fingers).
                using var calibrated = rig.Human ? new HoMotionRig(rig.Source.gameObject, bindingClip) : null;
                if (calibrated != null) HoMotionTake.RestoreAvatar(calibrated);
                var roles = rig.Body.ToDictionary(p => p.Value, p => p.Key.ToString());
                var map = rig.Joints.ToDictionary(t => rig.Human ? roles[t] : t.name, StringComparer.Ordinal);
                var parents = new int[n];
                tracks = new Track[n];
                for (int i = 0; i < n; i++)
                {
                    int bytes = read.ReadInt32();
                    if (bytes < 1 || bytes > 4096) throw new InvalidDataException("Invalid bone name length.");
                    string name = Encoding.UTF8.GetString(read.ReadBytes(bytes));
                    if (!map.Remove(name, out var t)) throw new InvalidDataException("Unknown or duplicate joint " + name);
                    parents[i] = read.ReadInt32();
                    var reference = new Vector3(read.ReadSingle(), read.ReadSingle(), read.ReadSingle());
                    var orientation = new Quaternion(read.ReadSingle(), read.ReadSingle(), read.ReadSingle(), read.ReadSingle());
                    Transform rest = calibrated == null ? t : calibrated.Body[Enum.Parse<HumanBodyBones>(name)];
                    var turn = Quaternion.Inverse(rest.rotation) * orientation;
                    if (!((rest.position-reference).sqrMagnitude <= 1e-8f &&
                          Mathf.Abs(Quaternion.Dot(orientation, orientation) - 1) < .0021f &&
                          turn.x*turn.x + turn.y*turn.y + turn.z*turn.z <= 1e-8f))
                        throw new InvalidDataException("Rest pose mismatch at " + name +
                            ". Sample and solve again with the final model and Avatar.");
                    string binding = AnimationUtility.CalculateTransformPath(t, rig.Root);
                    if (t == rig.Root || rig.Root.Find(binding) != t)
                        throw new InvalidDataException("Ambiguous Transform path " + binding);
                    tracks[i] = new Track { joint = t, path = binding, depth = binding.Count(c => c == '/'),
                        bind = t.localPosition, position = new Vector3[count], rotation = new Quaternion[count] };
                }
                if (file.Length - file.Position != (long)n * count * 28)
                    throw new InvalidDataException("Missing or trailing sample data.");
                for (int i = 0; i < n; i++)
                {
                    int p = rig.Parents[Array.IndexOf(rig.Joints, tracks[i].joint)];
                    if ((p < 0 ? -1 : Array.FindIndex(tracks, x => x.joint == rig.Joints[p])) != parents[i])
                        throw new InvalidDataException("Parent mismatch at " + tracks[i].path);
                }
                sorted = tracks.OrderBy(x => x.depth).ToArray();
                for (int k = 0; k < count; k++)
                    foreach (var t in tracks)
                    {
                        var v = new Vector3(read.ReadSingle(), read.ReadSingle(), read.ReadSingle());
                        var r = new Quaternion(read.ReadSingle(), read.ReadSingle(), read.ReadSingle(), read.ReadSingle());
                        if (!float.IsFinite(v.sqrMagnitude) || !(Math.Abs(Quaternion.Dot(r, r) - 1) < .0021f))
                            throw new InvalidDataException("Invalid sample at " + t.path);
                        t.position[k] = v;
                        t.rotation[k] = r.normalized;
                    }
            }

            public void Localize()
            {
                for (int f = 0; f < count; f++)
                    foreach (var track in sorted)
                    {
                        var t = track.joint;
                        t.SetPositionAndRotation(track.position[f], track.rotation[f]);
                        track.position[f] = t.localPosition;
                        Quaternion q = t.localRotation;
                        if (f > 0 && Quaternion.Dot(track.rotation[f - 1], q) < 0)
                            q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        track.rotation[f] = q;
                    }
            }

            public AnimationCurve Curve(Func<int, float> get, bool constant)
            {
                if (constant) return AnimationCurve.Constant(0, (count - 1) / fps, get(0));
                var keys = new Keyframe[count];
                for (int i = 0; i < count; i++)
                {
                    float v = get(i);
                    float left = i > 0 ? (v - get(i - 1)) * fps : 0;
                    float right = i + 1 < count ? (get(i + 1) - v) * fps : 0;
                    keys[i] = new Keyframe(i / fps, v, left, right);
                }
                return new AnimationCurve(keys);
            }
        }

        public static AnimationClip Bake(AnimationClip bindingClip, GameObject model, string take)
        {
            using var rig = new HoMotionRig(model, bindingClip);
            var data = new Samples(take, rig, bindingClip);
            data.Localize();
            var clip = new AnimationClip { frameRate = data.fps, name = Path.GetFileNameWithoutExtension(take) };
            try
            {
                var curves = new List<AnimationCurve>();
                var bindings = new List<EditorCurveBinding>();
                foreach (var t in data.tracks)
                {
                    bool still = t.position.All(p => (p - t.position[0]).sqrMagnitude < 1e-11f);
                    if (!still || (t.position[0] - t.bind).sqrMagnitude > 1e-11f)
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            bindings.Add(EditorCurveBinding.FloatCurve(t.path, typeof(Transform), "m_LocalPosition." + "xyz"[i]));
                            curves.Add(data.Curve(f => t.position[f][i], still));
                        }
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        bindings.Add(EditorCurveBinding.FloatCurve(t.path, typeof(Transform), "m_LocalRotation." + "xyzw"[i]));
                        curves.Add(data.Curve(f => t.rotation[f][i], false));
                    }
                }
                AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), curves.ToArray());
                clip.EnsureQuaternionContinuity();
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.startTime = 0;
                settings.stopTime = (data.count - 1) / data.fps;
                settings.loopTime = false;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                return clip;
            }
            catch
            {
                Object.DestroyImmediate(clip);
                throw;
            }
        }

        /// <summary>Convert the solved arms and legs back to Humanoid muscle curves on the same Avatar.
        /// Use the exact clip that was sampled, after hand and head edits. Recheck contact after playback.</summary>
        public static AnimationClip BakeHuman(AnimationClip bindingClip, GameObject model, string take)
        {
            if (!bindingClip || !bindingClip.humanMotion)
                throw new ArgumentException("Select the Humanoid clip used to sample the target model.");
            using var rig = new HoMotionRig(model, bindingClip);
            var data = new Samples(take, rig, bindingClip);
            if (Mathf.Abs(bindingClip.length - (data.count - 1) / data.fps) > .0001f)
                throw new InvalidDataException("The take duration must match the input clip.");
            using var handler = new HumanPoseHandler(rig.Animator.avatar, rig.Root);
            var before = new HumanPose();
            var after = new HumanPose();
            var bones = rig.Body.ToDictionary(p => p.Value, p => p.Key);
            // Preserve horizontal staging, spine, shoulders, unedited fingers, eyes and events.
            // A requested height trim and the change in the Avatar's center of mass both affect RootT.
            var pelvis = data.tracks.Single(t => bones[t.joint] == HumanBodyBones.Hips);
            int Chain(HumanBodyBones id)
            {
                switch (id)
                {
                    case HumanBodyBones.LeftUpperArm:
                    case HumanBodyBones.LeftLowerArm:
                    case HumanBodyBones.LeftHand: return 0;
                    case HumanBodyBones.RightUpperArm:
                    case HumanBodyBones.RightLowerArm:
                    case HumanBodyBones.RightHand: return 1;
                    case HumanBodyBones.LeftUpperLeg:
                    case HumanBodyBones.LeftLowerLeg:
                    case HumanBodyBones.LeftFoot: return 2;
                    case HumanBodyBones.RightUpperLeg:
                    case HumanBodyBones.RightLowerLeg:
                    case HumanBodyBones.RightFoot: return 3;
                    default:
                        int n = (int)id - (int)HumanBodyBones.LeftThumbProximal;
                        return n >= 0 && n < 30 && n % 3 == 0 ? 4 + n / 3 : -1;
                }
            }
            var knuckles = data.tracks.Where(t => Chain(bones[t.joint]) >= 4).ToArray();
            var output = new Dictionary<EditorCurveBinding, AnimationCurve>();
            var masks = new int[data.count];
            var moves = new Vector3[data.count];
            var channels = Enumerable.Range(0, HumanTrait.MuscleCount)
                .Select(i => (index:i, bone:HumanTrait.BoneFromMuscle(i)))
                .Where(c => c.bone >= 0 && Chain((HumanBodyBones)c.bone) >= 0)
                .ToDictionary(c => c.index, c => (chain:Chain((HumanBodyBones)c.bone), samples:new float[data.count]));
            for (int f = 0; f < data.count; f++)
            {
                float time = f / data.fps;
                rig.Sample(bindingClip, time);
                handler.GetHumanPose(ref before);
                if ((pelvis.position[f] - pelvis.joint.position).sqrMagnitude > 2.5e-11f)
                {
                    pelvis.joint.position = pelvis.position[f];
                    masks[f] |= 1 << 14;
                }
                foreach (var t in data.tracks)
                {
                    int chain = Chain(bones[t.joint]);
                    if (chain < 0 || chain >= 4) continue;
                    var delta = Quaternion.Inverse(t.joint.rotation) * t.rotation[f];
                    if ((t.joint.position - t.position[f]).sqrMagnitude > 2.5e-11f ||
                        delta.x*delta.x + delta.y*delta.y + delta.z*delta.z > 1e-10f)
                        masks[f] |= 1 << chain;
                }
                foreach (var t in data.sorted)
                {
                    int chain = Chain(bones[t.joint]);
                    if (chain >= 0 && chain < 4 && (masks[f] & (1 << chain)) != 0)
                        t.joint.SetPositionAndRotation(t.position[f], t.rotation[f]);
                }
                // Compare after the wrist moves, otherwise every rigidly transported
                // finger would appear to have changed its own curl and spread.
                foreach (var t in knuckles)
                {
                    var delta = Quaternion.Inverse(t.joint.rotation) * t.rotation[f];
                    if (delta.x*delta.x + delta.y*delta.y + delta.z*delta.z <= 1e-8f) continue;
                    masks[f] |= 1 << Chain(bones[t.joint]);
                    t.joint.rotation = t.rotation[f];
                }
                if (masks[f] == 0) continue;
                handler.GetHumanPose(ref after);
                moves[f] = after.bodyPosition - before.bodyPosition;
                foreach (var pair in channels)
                {
                    float v = after.muscles[pair.Key];
                    if (pair.Value.chain >= 4) v -= before.muscles[pair.Key];
                    if (!float.IsFinite(v)) throw new InvalidDataException("Invalid target muscle");
                    pair.Value.samples[f] = v;
                }
            }
            void Set(string property, Func<int, float, float> value, bool allowNew = false)
            {
                var b = EditorCurveBinding.FloatCurve("", typeof(Animator), property);
                var curve = AnimationUtility.GetEditorCurve(bindingClip, b);
                if (curve == null && !allowNew) throw new InvalidDataException("Missing Humanoid curve " + property);
                output[b] = data.Curve(f => value(f,curve?.Evaluate(f / data.fps) ?? 0f), false);
            }
            foreach (var channel in channels)
            {
                int mask = 1 << channel.Value.chain;
                if (masks.Any(x => (x & mask) != 0))
                {
                    bool finger = channel.Value.chain >= 4;
                    Set(HoMotionTargets.Muscle(channel.Key), (f,v) => (masks[f]&mask) == 0 ? v :
                        (finger ? v + channel.Value.samples[f] : channel.Value.samples[f]), finger);
                }
            }
            if (masks.Any(x => x != 0))
                for (int i = 0; i < 3; i++)
                    Set("RootT." + "xyz"[i], (f,v) => v + moves[f][i]);
            var clip = Object.Instantiate(bindingClip);
            try
            {
                clip.hideFlags = HideFlags.None;
                clip.frameRate = data.fps;
                var writes = output.Keys.ToArray();
                if (writes.Length != 0)
                {
                    AnimationUtility.SetEditorCurves(clip, writes, writes.Select(b => output[b]).ToArray());
                    // The projected muscles can shift the center of mass by a fraction of a
                    // millimetre. Correct only that residual so planted feet keep their anchors.
                    var scale = rig.Animator.humanScale;
                    if (!(scale > 0)) throw new InvalidDataException("The target has no usable human scale.");
                    for (int f = 0; f < data.count; f++)
                    {
                        if (masks[f] == 0) continue;
                        rig.Sample(clip, f / data.fps);
                        moves[f] += (pelvis.position[f] - pelvis.joint.position) / scale;
                    }
                    output.Clear();
                    for (int i = 0; i < 3; i++)
                        Set("RootT." + "xyz"[i], (f,v) => v + moves[f][i]);
                    writes = output.Keys.ToArray();
                    AnimationUtility.SetEditorCurves(clip, writes, writes.Select(b => output[b]).ToArray());
                }
                return clip;
            }
            catch
            {
                Object.DestroyImmediate(clip);
                throw;
            }
        }

        /// <summary>Check actual Unity playback on the selected model at every stored sample.</summary>
        public static (float mm, float degrees) Measure(AnimationClip bindingClip, GameObject model, string take, AnimationClip rendered)
        {
            using var rig = new HoMotionRig(model, bindingClip);
            var data = new Samples(take, rig, bindingClip);
            // A Humanoid Animator ignores plain Transform curves on its mapped joints.
            // Switch only the private transform copy to Generic sampling.
            if (rig.Animator && rendered && !rendered.humanMotion)
            {
                rig.Animator.avatar = null;
                rig.Animator.Rebind();
            }
            if (!rendered || rendered.humanMotion && !rig.Human || Mathf.Abs(rendered.frameRate - data.fps) > .001f ||
                Mathf.Abs(rendered.length - (data.count - 1) / data.fps) > .0001f)
                throw new InvalidDataException("Unexpected animation type or clock.");
            float peak = 0, angle = 0;
            for (int f = 0; f < data.count; f++)
            {
                rig.Sample(rendered, f / data.fps);
                foreach (var t in data.tracks)
                {
                    // Humanoid redistributes twist along the limb. Report the contact and
                    // pelvis errors there. Generic validation checks every joint and every axis.
                    if (rendered.humanMotion && t.joint != rig.Body[HumanBodyBones.Hips] &&
                        t.joint != rig.Body[HumanBodyBones.LeftHand] && t.joint != rig.Body[HumanBodyBones.RightHand] &&
                        t.joint != rig.Body[HumanBodyBones.LeftFoot] && t.joint != rig.Body[HumanBodyBones.RightFoot])
                        continue;
                    t.joint.GetPositionAndRotation(out var v, out var q);
                    var diff = Quaternion.Inverse(q) * t.rotation[f];
                    float e = 2 * Mathf.Atan2(new Vector3(diff.x, diff.y, diff.z).magnitude, Mathf.Abs(diff.w)) * Mathf.Rad2Deg;
                    float gap = (t.position[f] - v).magnitude * 1000;
                    if (!float.IsFinite(e + gap)) throw new InvalidDataException("Invalid pose at " + t.path);
                    peak = Mathf.Max(peak, gap);
                    angle = Mathf.Max(angle, e);
                }
            }
            return (peak, angle);
        }
    }
}
