using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldRigCompare
    {
        [MenuItem("HoShader/Endfield Viewer/Compare formal rig instances")]
        public static void RunBatch()
        {
            var output = "TestResults/RigDiagnostics/instance-compare.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            using var writer = new StreamWriter(output, false);
            Compare(writer, "Laevatain", "Assets/EndfieldLocal/Laevatain/model.fbx", "Assets/EndfieldLocal/Laevatain/Laevatain.prefab", "interact_sit_end");
            Compare(writer, "Yvonne", "Assets/EndfieldLocal/Yvonne/model.fbx", "Assets/EndfieldLocal/Yvonne/YvonneFormal.prefab", "ui_equip_to_overview");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Compare(StreamWriter w, string id, string sourcePath, string prefabPath, string clipNeedle)
        {
            var sourceAsset = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            var prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            var clip = AssetDatabase.FindAssets("t:AnimationClip", new[] { sourcePath.Replace("/model.fbx", "/RawMotions") })
                .Select(g => AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(c => c != null && c.name.IndexOf(clipNeedle, StringComparison.OrdinalIgnoreCase) >= 0);
            using var source = new Scope(Object.Instantiate(sourceAsset));
            using var formal = new Scope(Object.Instantiate(prefabAsset));
            var nativeAvatar = AssetDatabase.LoadAllAssetsAtPath(sourcePath).OfType<Avatar>().FirstOrDefault(a => a != null && a.isValid);
            using var native = new Scope(Object.Instantiate(prefabAsset));
            var sourceAnimator = source.Root.GetComponentInChildren<Animator>(true);
            var formalAnimator = formal.Root.GetComponentInChildren<Animator>(true);
            var nativeAnimator = native.Root.GetComponentInChildren<Animator>(true);
            var formalNativeRest = new Pose(formal.Root);
            w.WriteLine(id + " animators=" + string.Join("|", formal.Root.GetComponentsInChildren<Animator>(true).Select(a => AnimationUtility.CalculateTransformPath(a.transform, formal.Root.transform) + ":enabled=" + a.enabled + ":controller=" + (a.runtimeAnimatorController == null ? "<null>" : a.runtimeAnimatorController.name))));
            sourceAnimator.enabled = false;
            formalAnimator.enabled = false;
            nativeAnimator.enabled = false;
            nativeAnimator.avatar = nativeAvatar; nativeAnimator.Rebind(); nativeAnimator.Update(0);
            w.WriteLine(id + " hierarchy source=" + source.Root.GetComponentsInChildren<Transform>(true).Length + " formal=" + formal.Root.GetComponentsInChildren<Transform>(true).Length);
            w.WriteLine(id + " avatar source=" + Describe(sourceAnimator) + " formal=" + Describe(formalAnimator) + " native=" + Describe(nativeAnimator));
            Dump(w, id + "/source-rest", source.Root);
            Dump(w, id + "/formal-rest", formal.Root);
            Dump(w, id + "/native-rest", native.Root);
            w.WriteLine(id + " rest-baked-vertex-error=" + BakedVertexError(source.Root, formal.Root));
            formalAnimator.enabled = true; formalAnimator.Rebind(); formalAnimator.Update(0f);
            w.WriteLine(id + " formal-controller=" + (formalAnimator.runtimeAnimatorController == null ? "<null>" : formalAnimator.runtimeAnimatorController.name)
                + " hasClipState=" + (clip != null && formalAnimator.HasState(0, Animator.StringToHash("Base Layer." + clip.name)))
                + " current=" + (formalAnimator.GetCurrentAnimatorStateInfo(0).shortNameHash));
            Dump(w, id + "/formal-enabled-rest", formal.Root);
            if (clip != null)
            {
                clip.SampleAnimation(source.Root, clip.length * .5f);
                Dump(w, id + "/source-played-mid", source.Root);
                formalAnimator.enabled = false;
                formalNativeRest.Restore();
                clip.SampleAnimation(formal.Root, clip.length * .5f);
                Dump(w, id + "/formal-sampled-root-mid", formal.Root);
                w.WriteLine(id + " direct-baked-vertex-error=" + BakedVertexError(source.Root, formal.Root));
                w.WriteLine(id + " direct-bone-error=" + BoneTransformError(source.Root, formal.Root));
                foreach (var path in new[] { "Root/Bip001/Bip001_Pelvis/Bip001_Spine/Bip001_Spine1/Bip001_Spine2/Bip001_R_Clavicle/Bip001_R_UpperArm/Bip001_R_Forearm" })
                {
                    var sourceBone = source.Root.transform.Find(path); var formalBone = formal.Root.transform.Find(path);
                    if (sourceBone != null && formalBone != null) w.WriteLine(id + " forearm-source=" + sourceBone.localRotation + " formal=" + formalBone.localRotation
                        + " curves=" + string.Join("|", AnimationUtility.GetCurveBindings(clip).Where(b => b.path == path).Select(b => b.propertyName)));
                }
                clip.SampleAnimation(formalAnimator.gameObject, clip.length * .5f);
                Dump(w, id + "/formal-sampled-animator-mid", formal.Root);
                formalAnimator.enabled = true; formalAnimator.Rebind(); formalAnimator.Update(0f);
                formalAnimator.Play("Base Layer." + clip.name, 0, .5f); formalAnimator.Update(Mathf.Max(.0001f, clip.length * .001f));
                var info = formalAnimator.GetCurrentAnimatorStateInfo(0);
                w.WriteLine(id + " formal-state-after-play=" + info.shortNameHash + " normalized=" + info.normalizedTime
                    + " clips=" + string.Join("|", formalAnimator.GetCurrentAnimatorClipInfo(0).Select(c => c.clip == null ? "<null>" : c.clip.name)));
                Dump(w, id + "/formal-played-mid", formal.Root);
            }
            formalAnimator.enabled = false;
            clip.SampleAnimation(source.Root, clip.length - .001f);
            clip.SampleAnimation(formal.Root, clip.length - .001f);
            nativeAnimator.Play(clip.name, 0, 0.999f); nativeAnimator.Update(.0001f);
            Dump(w, id + "/source-end", source.Root);
            Dump(w, id + "/formal-end", formal.Root);
            Dump(w, id + "/native-end", native.Root);
        }

        static string Describe(Animator a) => a == null ? "<null>" : (a.avatar == null ? "avatar=<null>" : (a.avatar.name + ":" + a.avatar.GetInstanceID())) + ",controller=" + (a.runtimeAnimatorController == null ? "<null>" : a.runtimeAnimatorController.name);
        static string BakedVertexError(GameObject source, GameObject formal)
        {
            var formalRenderers = formal.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .ToDictionary(r => AnimationUtility.CalculateTransformPath(r.transform, formal.transform), StringComparer.Ordinal);
            float max = 0f; string worst = "<none>";
            foreach (var sourceRenderer in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string path = AnimationUtility.CalculateTransformPath(sourceRenderer.transform, source.transform);
                if (!formalRenderers.TryGetValue(path, out var formalRenderer)) continue;
                var sourceMesh = new Mesh(); var formalMesh = new Mesh();
                sourceRenderer.BakeMesh(sourceMesh); formalRenderer.BakeMesh(formalMesh);
                if (sourceMesh.vertexCount != formalMesh.vertexCount) { max = float.PositiveInfinity; worst = path + ":vertex-count"; }
                else for (int i = 0; i < sourceMesh.vertexCount; i++)
                {
                    float error = Vector3.Distance(sourceMesh.vertices[i], formalMesh.vertices[i]);
                    if (error > max) { max = error; worst = path + ":v" + i; }
                }
                Object.DestroyImmediate(sourceMesh); Object.DestroyImmediate(formalMesh);
            }
            return max.ToString("R") + " @ " + worst;
        }
        static string BoneTransformError(GameObject source, GameObject formal)
        {
            var formalBones = formal.GetComponentsInChildren<Transform>(true)
                .ToDictionary(t => AnimationUtility.CalculateTransformPath(t, formal.transform), StringComparer.Ordinal);
            float max = 0f; string worst = "<none>";
            foreach (var sourceBone in source.GetComponentsInChildren<Transform>(true))
            {
                string path = AnimationUtility.CalculateTransformPath(sourceBone, source.transform);
                if (!formalBones.TryGetValue(path, out var formalBone)) continue;
                float position = Vector3.Distance(sourceBone.localPosition, formalBone.localPosition);
                float rotation = Quaternion.Angle(sourceBone.localRotation, formalBone.localRotation);
                float error = Mathf.Max(position, rotation / 180f);
                if (error > max) { max = error; worst = path + " pos=" + position.ToString("R") + " rotDeg=" + rotation.ToString("R"); }
            }
            return max.ToString("R") + " @ " + worst;
        }
        static void Dump(StreamWriter w, string label, GameObject root)
        {
            var all = root.GetComponentsInChildren<Renderer>(true);
            var skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var bounds = new Bounds(root.transform.position, Vector3.zero); foreach (var r in all) bounds.Encapsulate(r.bounds);
            var baked = new Bounds(root.transform.position, Vector3.zero); bool bakedAny = false;
            foreach (var skin in skins)
            {
                if (skin.sharedMesh == null) continue;
                var mesh = new Mesh(); skin.BakeMesh(mesh);
                foreach (var vertex in mesh.vertices)
                {
                    var world = skin.transform.TransformPoint(vertex);
                    if (!bakedAny) { baked = new Bounds(world, Vector3.zero); bakedAny = true; }
                    else baked.Encapsulate(world);
                }
                Object.DestroyImmediate(mesh);
            }
            w.WriteLine(label + " renderers=" + all.Length + " skins=" + skins.Length + " bounds=" + bounds.size + " baked=" + (bakedAny ? baked.size.ToString() : "<none>"));
            foreach (var r in skins.OrderBy(r => r.name, StringComparer.Ordinal)) w.WriteLine("  " + AnimationUtility.CalculateTransformPath(r.transform, root.transform) + " active=" + r.gameObject.activeSelf + " enabled=" + r.enabled + " mesh=" + (r.sharedMesh == null ? "<null>" : r.sharedMesh.name) + " localBounds=" + r.localBounds + " bounds=" + r.bounds.size + " root=" + (r.rootBone == null ? "" : AnimationUtility.CalculateTransformPath(r.rootBone, root.transform)));
            foreach (var n in new[] { "Bip001", "Bip001_Pelvis", "Bip001_Spine", "Bip001_Head", "Bip001_L_Thigh", "Bip001_R_Thigh" })
            {
                var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);
                if (t != null) w.WriteLine("  bone " + n + " local=" + t.localPosition + " rot=" + t.localRotation + " scale=" + t.localScale);
            }
        }
        sealed class Scope : IDisposable { public readonly GameObject Root; public Scope(GameObject root) { Root = root; } public void Dispose() { Object.DestroyImmediate(Root); } }
        sealed class Pose
        {
            readonly Transform[] transforms; readonly Vector3[] positions; readonly Quaternion[] rotations; readonly Vector3[] scales;
            public Pose(GameObject root)
            {
                transforms = root.GetComponentsInChildren<Transform>(true);
                positions = transforms.Select(t => t.localPosition).ToArray();
                rotations = transforms.Select(t => t.localRotation).ToArray();
                scales = transforms.Select(t => t.localScale).ToArray();
            }
            public void Restore() { for (int i = 0; i < transforms.Length; i++) { transforms[i].localPosition = positions[i]; transforms[i].localRotation = rotations[i]; transforms[i].localScale = scales[i]; } }
        }
    }
}
