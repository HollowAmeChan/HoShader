using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// Transfers physical-world bone deformation, rather than absolute FBX
    /// local values. This cancels the source's centimetre/100-scale wrappers
    /// and its bone-axis conventions before applying the native bind frame.
    /// Imported rigs can have different physical-world forward axes. Derive
    /// their change of basis from anatomical rest positions, validate it on
    /// all matched primary bones, and conjugate the deformation by that basis.
    /// There is no guessed scale, quarter turn, or first-frame rest.
    /// </summary>
    public static class EndfieldRestDeltaRetargeter
    {
        sealed class RestPose
        {
            public Transform transform;
            public string path;
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;
            public Matrix4x4 world;
            public Matrix4x4 inverseWorld;
        }

        sealed class Track
        {
            public RestPose source;
            public RestPose target;
            public Matrix4x4 restCorrection;
            public bool auditedAlias;
            public readonly List<Vector3> positions = new List<Vector3>();
            public readonly List<Quaternion> rotations = new List<Quaternion>();
            public readonly List<Vector3> scales = new List<Vector3>();
        }

        public static AnimationClip Bake(AnimationClip sourceClip, GameObject sourceRig,
            GameObject targetRig, string name, EndfieldAssetPreparation.ClipResult report)
        {
            var sourceRest = Snapshot(sourceRig);
            var targetRest = Snapshot(targetRig);
            ApplySourceBindingReference(sourceRig, sourceRest, report);
            var targetPaths = targetRest.ToDictionary(p => p.path);
            var tracks = new Dictionary<string, Track>();
            foreach (var source in sourceRest)
            {
                string path = ResolveNativePath(source.path, targetPaths.Keys);
                if (path == null) continue;
                if (tracks.ContainsKey(path))
                    throw new InvalidOperationException("Ambiguous source transforms for native path: " + path);
                bool alias = source.path.Substring(source.path.LastIndexOf('/') + 1)
                    != path.Substring(path.LastIndexOf('/') + 1);
                tracks.Add(path, new Track { source = source, target = targetPaths[path], auditedAlias = alias,
                    restCorrection = source.inverseWorld * targetPaths[path].world });
                if (alias) report.auditedBoneAliases.Add(new EndfieldAssetPreparation.BindingResult
                {
                    source = source.path, target = path, property = "C*S(t)*inverse(Sreference)*inverse(C)*Trest",
                    type = "audited same-parent influence: bidirectional 100% weighted-vertex correspondence within 10um; raw_shader_alias_audit_v1"
                });
            }
            foreach (var binding in AnimationUtility.GetCurveBindings(sourceClip).Where(b => b.type == typeof(Transform)))
            {
                string target = ResolveNativePath(binding.path, targetPaths.Keys);
                if (target == null || !tracks.ContainsKey(target))
                    report.unmappedSourceTransformCurves++;
            }
            // Older motion exports contain corrective leaf bones absent from
            // the current rig. Their unmapped curves remain in the audit; an
            // absent leaf does not invalidate motion on matched descendants.
            // Current-only deform leaves keep their measured native local rest
            // and inherit their nearest matched ancestor. They are an explicit
            // motion-fidelity boundary, never a guessed corrective-bone alias.
            report.unmappedTargetDeformPolicy = "native rest-local; inherit nearest matched target ancestor; no invented source alias";
            foreach (var bone in targetRig.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .SelectMany(r => r.bones).Where(b => b != null).Distinct())
            {
                string path = AnimationUtility.CalculateTransformPath(bone, targetRig.transform);
                if (tracks.ContainsKey(path)) continue;
                report.unmappedTargetDeformBones.Add(path);
                var ancestor = bone.parent;
                while (ancestor != null && !tracks.ContainsKey(AnimationUtility.CalculateTransformPath(ancestor, targetRig.transform)))
                    ancestor = ancestor.parent;
                if (ancestor == null)
                    throw new InvalidOperationException("Native deform bone has no source or matched ancestor: " + path);
                report.unmappedTargetDeformAncestors.Add(path + " -> " + AnimationUtility.CalculateTransformPath(ancestor, targetRig.transform));
            }
            if (tracks.Count < 2) throw new InvalidOperationException("No usable source/native skeleton correspondence.");
            var head = tracks.Values.SingleOrDefault(t => t.target.transform.name == "Bip001_Head");
            var pelvis = tracks.Values.SingleOrDefault(t => t.target.transform.name == "Bip001_Pelvis");
            if (head == null || pelvis == null) throw new InvalidOperationException("Missing audited head/pelvis unit references.");
            report.sourceRestHeadWorldPosition = head.source.world.GetColumn(3);
            report.targetRestHeadWorldPosition = head.target.world.GetColumn(3);
            report.sourceRestPelvisToHeadMeters = Vector3.Distance(head.source.world.GetColumn(3), pelvis.source.world.GetColumn(3));
            report.targetRestPelvisToHeadMeters = Vector3.Distance(head.target.world.GetColumn(3), pelvis.target.world.GetColumn(3));
            float unitRatio = report.sourceRestPelvisToHeadMeters / report.targetRestPelvisToHeadMeters;
            if (float.IsNaN(unitRatio) || unitRatio < .5f || unitRatio > 2f)
                throw new InvalidOperationException("Source/native imported physical units disagree: pelvis-head ratio=" + unitRatio
                    + ". Verify the supplied animation FBX's measured useFileScale=false contract.");
            Matrix4x4 sourceToTarget = DeriveWorldBasis(tracks.Values, report);
            Matrix4x4 targetToSource = sourceToTarget.inverse;
            foreach (var track in tracks.Values)
                track.restCorrection = track.source.inverseWorld * targetToSource * track.target.world;

            // Include every original key time, as well as a uniform native-rate
            // grid. Rest-frame conversion is nonlinear for quaternion channels.
            float frameRate = Mathf.Max(sourceClip.frameRate, 30f);
            var times = new SortedSet<float> { 0f, sourceClip.length };
            int frames = Mathf.CeilToInt(sourceClip.length * frameRate);
            for (int f = 0; f <= frames; f++) times.Add(Mathf.Min(f / frameRate, sourceClip.length));
            foreach (var binding in AnimationUtility.GetCurveBindings(sourceClip).Where(b => b.type == typeof(Transform)))
                foreach (var key in AnimationUtility.GetEditorCurve(sourceClip, binding).keys)
                    if (key.time >= 0f && key.time <= sourceClip.length) times.Add(key.time);
            float[] sampleTimes = times.ToArray();
            var ordered = tracks.Values.OrderBy(t => Depth(t.target.transform)).ToArray();
            report.retargetMethod = "measured physical-world basis bind-reference delta: C * S(t) * inverse(S(reference)) * inverse(C) * T(rest); target-parent local TRS";
            report.retargetedTransforms = ordered.Length;
            report.retargetSampleCount = sampleTimes.Length;
            Debug.Log("ZMD_RETARGET_START " + name + " tracks=" + ordered.Length + " samples=" + sampleTimes.Length
                + " fps=" + frameRate + " duration=" + sourceClip.length + " unmappedDeform=" + report.unmappedTargetDeformBones.Count);
            try
            {
                Restore(sourceRest); Restore(targetRest);
                int sampleIndex = 0;
                foreach (float time in sampleTimes)
                {
                    // Sampling one fixed clip overwrites its animated channels.
                    // Unanimated source and unmatched target locals stay at the
                    // restored rest pose, so avoid thousands of redundant
                    // native Transform assignments for every sample.
                    sourceClip.SampleAnimation(sourceRig, time);
                    foreach (var track in ordered)
                    {
                        Matrix4x4 desired = sourceToTarget * track.source.transform.localToWorldMatrix
                            * track.restCorrection;
                        var transform = track.target.transform;
                        Matrix4x4 local = transform.parent == null ? desired
                            : transform.parent.worldToLocalMatrix * desired;
                        Vector3 position, scale; Quaternion rotation;
                        Decompose(local, out position, out rotation, out scale);
                        Matrix4x4 reconstructed = Matrix4x4.TRS(position, rotation, scale);
                        float localError = Error(local, reconstructed);
                        report.maximumLocalTRSReconstructionError = Mathf.Max(report.maximumLocalTRSReconstructionError, localError);
                        if (localError > .002f)
                            throw new InvalidOperationException("Rest-delta needs unrepresentable local shear at " + track.target.path
                                + " time=" + time + " matrix error=" + localError);
                        transform.localPosition = position;
                        transform.localRotation = rotation;
                        transform.localScale = scale;
                        float positionError = Vector3.Distance(desired.GetColumn(3), transform.position);
                        report.maximumBoneWorldPositionError = Mathf.Max(report.maximumBoneWorldPositionError, positionError);
                        report.maximumBoneWorldMatrixError = Mathf.Max(report.maximumBoneWorldMatrixError,
                            Error(desired, transform.localToWorldMatrix));
                        if (positionError > .002f)
                            throw new InvalidOperationException("Rest-delta bone world position mismatch at " + track.target.path
                                + " time=" + time + " distance=" + positionError + " m");
                        if (track.rotations.Count > 0 && Quaternion.Dot(track.rotations[track.rotations.Count - 1], rotation) < 0f)
                            rotation = new Quaternion(-rotation.x, -rotation.y, -rotation.z, -rotation.w);
                        track.positions.Add(position); track.rotations.Add(rotation); track.scales.Add(scale);
                    }
                    sampleIndex++;
                    if (sampleIndex % Math.Max(sampleTimes.Length / 8, 1) == 0)
                        Debug.Log("ZMD_RETARGET_SAMPLE " + name + " " + sampleIndex + "/" + sampleTimes.Length);
                }
                Debug.Log("ZMD_RETARGET_SAMPLED " + name + " localError=" + report.maximumLocalTRSReconstructionError
                    + " worldPositionError=" + report.maximumBoneWorldPositionError);
                var target = new AnimationClip { name = name, frameRate = frameRate, legacy = false };
                var curveBindings = new List<EditorCurveBinding>();
                var curves = new List<AnimationCurve>();
                foreach (var track in ordered)
                {
                    if (track.positions.Any(v => (v - track.target.position).sqrMagnitude > 1e-12f))
                        for (int axis = 0; axis < 3; axis++) AddCurve(track.target.path, "m_LocalPosition." + "xyz"[axis],
                            sampleTimes, track.positions.Select(v => v[axis]).ToArray(), curveBindings, curves, report);
                    if (track.rotations.Any(q => 1f - Mathf.Abs(Quaternion.Dot(q, track.target.rotation)) > 1e-8f)
                        || track.rotations.Any(q => QuaternionComponentsDiffer(q, track.target.rotation)))
                        for (int axis = 0; axis < 4; axis++) AddCurve(track.target.path, "m_LocalRotation." + "xyzw"[axis],
                            sampleTimes, track.rotations.Select(q => Component(q, axis)).ToArray(), curveBindings, curves, report);
                    if (track.scales.Any(v => (v - track.target.scale).sqrMagnitude > 1e-12f))
                        for (int axis = 0; axis < 3; axis++) AddCurve(track.target.path, "m_LocalScale." + "xyz"[axis],
                            sampleTimes, track.scales.Select(v => v[axis]).ToArray(), curveBindings, curves, report);
                }
                // One editor batch defers clip-wide binding/postprocessing
                // work until the dense rig's entire curve set is available.
                AnimationUtility.SetEditorCurves(target, curveBindings.ToArray(), curves.ToArray());
                Debug.Log("ZMD_RETARGET_CURVES " + name + " curves=" + report.bakedTransformCurves);
                target.EnsureQuaternionContinuity();
                // Read the generated curves back through Unity's animation
                // evaluator, including off-grid times. Solver residuals alone
                // cannot prove that serialized TRS/quaternion curves playback.
                for (int sample = 0; sample < 13; sample++)
                {
                    float time = sourceClip.length * (sample + .37f) / 13f;
                    Restore(sourceRest); Restore(targetRest);
                    sourceClip.SampleAnimation(sourceRig, time);
                    target.SampleAnimation(targetRig, time);
                    foreach (var track in ordered)
                    {
                        Matrix4x4 expected = sourceToTarget * track.source.transform.localToWorldMatrix
                            * track.restCorrection;
                        report.maximumBakedClipBonePositionError = Mathf.Max(report.maximumBakedClipBonePositionError,
                            Vector3.Distance(expected.GetColumn(3), track.target.transform.position));
                        report.maximumBakedClipBoneMatrixError = Mathf.Max(report.maximumBakedClipBoneMatrixError,
                            Error(expected, track.target.transform.localToWorldMatrix));
                    }
                    report.bakedClipValidationSamples++;
                }
                if (report.maximumBakedClipBonePositionError > .005f)
                    throw new InvalidOperationException("Baked rest-delta clip disagrees with source deformation by "
                        + report.maximumBakedClipBonePositionError + " m at off-grid validation samples.");
                Debug.Log("ZMD_RETARGET_VALIDATED " + name + " bakedPositionError=" + report.maximumBakedClipBonePositionError
                    + " bakedMatrixError=" + report.maximumBakedClipBoneMatrixError);
                return target;
            }
            finally { Restore(sourceRest); Restore(targetRest); }
        }

        static bool QuaternionComponentsDiffer(Quaternion a, Quaternion b)
        {
            if (Quaternion.Dot(a, b) < 0f) b = new Quaternion(-b.x, -b.y, -b.z, -b.w);
            return Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y), Mathf.Abs(a.z - b.z), Mathf.Abs(a.w - b.w)) > 1e-6f;
        }

        static void ApplySourceBindingReference(GameObject sourceRig, RestPose[] poses,
            EndfieldAssetPreparation.ClipResult report)
        {
            var byTransform = poses.ToDictionary(p => p.transform);
            var references = new Dictionary<Transform, Matrix4x4>();
            foreach (var renderer in sourceRig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = renderer.sharedMesh;
                if (mesh == null) continue;
                var binds = mesh.bindposes; var bones = renderer.bones;
                if (binds.Length != bones.Length) throw new InvalidOperationException("Source skin binding length mismatch: " + renderer.name);
                for (int i = 0; i < binds.Length; i++)
                {
                    var bone = bones[i];
                    if (bone == null || !byTransform.ContainsKey(bone))
                        throw new InvalidOperationException("Unresolved source skin bone: " + renderer.name + " index=" + i);
                    Matrix4x4 bindingWorld = renderer.transform.localToWorldMatrix * binds[i].inverse;
                    Error(bindingWorld, bindingWorld); // Finite-value audit.
                    Matrix4x4 previous;
                    if (references.TryGetValue(bone, out previous))
                    {
                        float conflict = Error(previous, bindingWorld);
                        report.sourceBindingSharedMatrixMaximumConflict = Mathf.Max(report.sourceBindingSharedMatrixMaximumConflict, conflict);
                        if (conflict > .0001f) throw new InvalidOperationException("Source skins disagree about bind frame: "
                            + byTransform[bone].path + " matrix difference=" + conflict);
                    }
                    else references.Add(bone, bindingWorld);
                }
            }
            if (references.Count < 100) throw new InvalidOperationException("Source motion asset lacks a complete auditable skin binding reference.");
            foreach (var reference in references)
            {
                var pose = byTransform[reference.Key];
                report.sourceDefaultToBindingMaximumMatrixDifference = Mathf.Max(report.sourceDefaultToBindingMaximumMatrixDifference,
                    Error(pose.world, reference.Value));
                report.sourceDefaultToBindingMaximumPositionDifference = Mathf.Max(report.sourceDefaultToBindingMaximumPositionDifference,
                    Vector3.Distance(pose.world.GetColumn(3), reference.Value.GetColumn(3)));
                // Keep the original prefab local TRS for absolute curve
                // sampling. Only the inverse deformation reference changes:
                // this supplied animation prefab's default cloth/face pose is
                // measurably not its mesh bind pose (cloth delta ~114 mm).
                pose.world = reference.Value;
                pose.inverseWorld = reference.Value.inverse;
            }
            report.sourceBindingReferenceBones = references.Count;
            report.sourceReferencePosePolicy = "weighted source bones: rendererWorld * inverse(mesh.bindpose); cross-mesh verified; unweighted fallback: prefab world; sampling locals remain original prefab defaults";
            Debug.Log("ZMD_RETARGET_SOURCE_BIND_REFERENCE bones=" + references.Count + " sharedConflict="
                + report.sourceBindingSharedMatrixMaximumConflict + " defaultPositionDifference="
                + report.sourceDefaultToBindingMaximumPositionDifference + " defaultMatrixDifference="
                + report.sourceDefaultToBindingMaximumMatrixDifference);
        }

        static Matrix4x4 DeriveWorldBasis(IEnumerable<Track> sourceTracks,
            EndfieldAssetPreparation.ClipResult report)
        {
            var tracks = sourceTracks.ToArray();
            Func<string, Track> named = name => tracks.SingleOrDefault(t => t.target.transform.name == name)
                ?? throw new InvalidOperationException("Missing anatomical world-basis anchor: " + name);
            var pelvis = named("Bip001_Pelvis"); var head = named("Bip001_Head");
            var left = named("Bip001_L_Clavicle"); var right = named("Bip001_R_Clavicle");
            Matrix4x4 sourceFrame = AnatomicalFrame(pelvis.source.world.GetColumn(3), head.source.world.GetColumn(3),
                left.source.world.GetColumn(3), right.source.world.GetColumn(3));
            Matrix4x4 targetFrame = AnatomicalFrame(pelvis.target.world.GetColumn(3), head.target.world.GetColumn(3),
                left.target.world.GetColumn(3), right.target.world.GetColumn(3));
            Matrix4x4 basis = targetFrame * sourceFrame.inverse;
            report.worldBasisAnchors = "pelvis origin; pelvis-to-head up; left-to-right clavicle projected right; right-handed cross-product forward; rigid/no inferred scale";
            report.sourceToTargetWorldMatrix = Enumerable.Range(0, 16).Select(i => basis[i]).ToArray();
            double squared = 0;
            foreach (var track in tracks.Where(t => !t.auditedAlias && t.target.transform.name.StartsWith("Bip", StringComparison.Ordinal)))
            {
                Vector3 expected = basis.MultiplyPoint3x4(track.source.world.GetColumn(3));
                float distance = Vector3.Distance(expected, track.target.world.GetColumn(3));
                squared += distance * distance;
                report.worldBasisRestPositionMaximum = Mathf.Max(report.worldBasisRestPositionMaximum, distance);
                report.worldBasisValidationBones++;
            }
            report.worldBasisRestPositionRms = (float)Math.Sqrt(squared / Math.Max(report.worldBasisValidationBones, 1));
            if (report.worldBasisValidationBones < 30 || report.worldBasisRestPositionMaximum > .001f)
                throw new InvalidOperationException("Measured anatomical world basis failed primary-rest validation: bones="
                    + report.worldBasisValidationBones + " rms=" + report.worldBasisRestPositionRms
                    + " max=" + report.worldBasisRestPositionMaximum + " m");
            Debug.Log("ZMD_RETARGET_WORLD_BASIS primaryBones=" + report.worldBasisValidationBones + " rms="
                + report.worldBasisRestPositionRms + " max=" + report.worldBasisRestPositionMaximum + " matrix=" + basis.ToString("F7"));
            return basis;
        }

        static Matrix4x4 AnatomicalFrame(Vector3 pelvis, Vector3 head, Vector3 leftClavicle, Vector3 rightClavicle)
        {
            Vector3 up = (head - pelvis).normalized;
            Vector3 right = rightClavicle - leftClavicle;
            right = (right - Vector3.Dot(right, up) * up).normalized;
            if (up.sqrMagnitude < .99f || right.sqrMagnitude < .99f)
                throw new InvalidOperationException("Degenerate anatomical world-basis anchors.");
            Vector3 forward = Vector3.Cross(right, up).normalized;
            up = Vector3.Cross(forward, right).normalized;
            return Matrix4x4.TRS(pelvis, Quaternion.LookRotation(forward, up), Vector3.one);
        }

        internal static string ResolveNativePath(string source, IEnumerable<string> candidates)
        {
            var paths = candidates as string[] ?? candidates.ToArray();
            string ordinary = EndfieldAssetPreparation.ResolvePath(source, paths);
            if (ordinary != null || string.IsNullOrEmpty(source)) return ordinary;
            int slash = source.LastIndexOf('/');
            string leaf = source.Substring(slash + 1), targetLeaf;
            // These are profile-specific, independently audited influence-group
            // aliases, not a generic corrective-prefix/number stripping rule.
            // Source/legacy/native weighted vertices match bidirectionally:
            // cape 158/158; each elbow 59/59, max weight difference <1e-5.
            // Elbow bind axes differ by 100.8/148.2 degrees, so only the full
            // measured-world rest-delta path may transfer their animations.
            if (leaf == "piaodai_back_R_0_skin_jnt1") targetLeaf = "piaodai_back_R_0_skin_jnt";
            else if (leaf == "corrective_Elbow_L_ty_plus") targetLeaf = "Bip001_L_Forearm_ty_plus";
            else if (leaf == "corrective_Elbow_R_ty_plus") targetLeaf = "Bip001_R_Forearm_ty_plus";
            else return null;
            return EndfieldAssetPreparation.ResolvePath(source.Substring(0, slash + 1) + targetLeaf, paths);
        }

        static RestPose[] Snapshot(GameObject rig)
        {
            return rig.GetComponentsInChildren<Transform>(true).Select(t => new RestPose
            {
                transform = t, path = AnimationUtility.CalculateTransformPath(t, rig.transform),
                position = t.localPosition, rotation = t.localRotation, scale = t.localScale,
                world = t.localToWorldMatrix, inverseWorld = t.worldToLocalMatrix
            }).ToArray();
        }

        static void Restore(IEnumerable<RestPose> poses)
        {
            foreach (var pose in poses)
            {
                pose.transform.localPosition = pose.position;
                pose.transform.localRotation = pose.rotation;
                pose.transform.localScale = pose.scale;
            }
        }

        static int Depth(Transform transform)
        {
            int result = 0;
            while (transform.parent != null) { result++; transform = transform.parent; }
            return result;
        }

        static float Component(Quaternion q, int axis)
        { return axis == 0 ? q.x : axis == 1 ? q.y : axis == 2 ? q.z : q.w; }

        static void AddCurve(string path, string property,
            float[] times, float[] values, List<EditorCurveBinding> bindings, List<AnimationCurve> curves,
            EndfieldAssetPreparation.ClipResult report)
        {
            var keys = new Keyframe[times.Length];
            for (int i = 0; i < times.Length; i++)
            {
                float incoming = i == 0 ? 0f : (values[i] - values[i - 1]) / (times[i] - times[i - 1]);
                float outgoing = i + 1 == times.Length ? 0f : (values[i + 1] - values[i]) / (times[i + 1] - times[i]);
                keys[i] = new Keyframe(times[i], values[i], incoming, outgoing);
            }
            var curve = new AnimationCurve(keys);
            // Direct segment slopes are exactly linear Hermite interpolation.
            // Per-key Editor tangent-mode setters repeatedly recalculate the
            // whole curve and make a dense full-rig bake quadratic.
            bindings.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), property));
            curves.Add(curve);
            report.bakedTransformCurves++;
        }

        static float Error(Matrix4x4 a, Matrix4x4 b)
        {
            float error = 0f;
            for (int i = 0; i < 16; i++)
            {
                float difference = Mathf.Abs(a[i] - b[i]);
                if (float.IsNaN(difference) || float.IsInfinity(difference)) throw new InvalidOperationException("Nonfinite retarget matrix.");
                error = Mathf.Max(error, difference);
            }
            return error;
        }

        static void Decompose(Matrix4x4 matrix, out Vector3 position, out Quaternion rotation, out Vector3 scale)
        {
            position = matrix.GetColumn(3);
            Vector3 x = matrix.GetColumn(0), y = matrix.GetColumn(1), z = matrix.GetColumn(2);
            scale = new Vector3(x.magnitude, y.magnitude, z.magnitude);
            if (Mathf.Min(scale.x, scale.y, scale.z) < 1e-8f)
                throw new InvalidOperationException("Degenerate rest-delta transform.");
            if (Vector3.Dot(Vector3.Cross(x, y), z) < 0f) scale.x = -scale.x;
            rotation = Quaternion.LookRotation(z / scale.z, y / scale.y);
        }
    }
}
