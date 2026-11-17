using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldHumanoidProbe
    {
        static readonly (string bone, string human)[] Bones = {
            ("Bip001", "Hips"), ("Bip001_L_Thigh", "LeftUpperLeg"), ("Bip001_R_Thigh", "RightUpperLeg"),
            ("Bip001_L_Calf", "LeftLowerLeg"), ("Bip001_R_Calf", "RightLowerLeg"), ("Bip001_L_Foot", "LeftFoot"),
            ("Bip001_R_Foot", "RightFoot"), ("Bip001_Spine", "Spine"), ("Bip001_Spine1", "Chest"),
            ("Bip001_Neck", "Neck"), ("Bip001_Head", "Head"), ("Bip001_L_Clavicle", "LeftShoulder"),
            ("Bip001_R_Clavicle", "RightShoulder"), ("Bip001_L_UpperArm", "LeftUpperArm"),
            ("Bip001_R_UpperArm", "RightUpperArm"), ("Bip001_L_Forearm", "LeftLowerArm"),
            ("Bip001_R_Forearm", "RightLowerArm"), ("Bip001_L_Hand", "LeftHand"), ("Bip001_R_Hand", "RightHand"),
            ("Bip001_L_Toe0", "LeftToes"), ("Bip001_R_Toe0", "RightToes"), ("Bip001_Spine2", "UpperChest")
        };
        [MenuItem("HoShader/Endfield Viewer/Probe humanoid actor binding")]
        public static void RunBatch()
        {
            string output = "TestResults/RigDiagnostics/humanoid-probe.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            using var w = new StreamWriter(output, false);
            try { Probe(w, "Laevatain", "Assets/EndfieldLocal/Laevatain/Laevatain.prefab", "Assets/EndfieldLocal/Laevatain/RawMotions/A_actor_laevat_interact_sit_end_3059298301442706566.anim"); }
            catch (Exception e) { w.WriteLine("Laevatain ERROR " + e); }
            try { Probe(w, "Yvonne", "Assets/EndfieldLocal/Yvonne/YvonneFormal.prefab", "Assets/EndfieldLocal/Yvonne/RawMotions/A_actor_yvonne_ui_equip_to_overview_-2418453633568344397.anim"); }
            catch (Exception e) { w.WriteLine("Yvonne ERROR " + e); }
            w.Flush();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        static void Probe(StreamWriter w, string id, string prefabPath, string clipPath)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            foreach (bool withSkeleton in new[] { true, false })
            {
                var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath));
                var animator = root.GetComponentInChildren<Animator>(true);
                var transforms = root.GetComponentsInChildren<Transform>(true);
                var p = transforms.Select(t => t.localPosition).ToArray(); var q = transforms.Select(t => t.localRotation).ToArray(); var s = transforms.Select(t => t.localScale).ToArray();
                var avatar = Build(root, withSkeleton);
                w.WriteLine(id + " skeleton=" + withSkeleton + " built=" + (avatar == null ? "null" : avatar.name + " valid=" + avatar.isValid + " human=" + avatar.isHuman));
                if (avatar != null && avatar.isValid)
                {
                    animator.avatar = avatar; animator.Rebind(); animator.Update(0); w.WriteLine(id + " skeleton=" + withSkeleton + " after-rebind=" + Measure(root));
                    animator.Play(clip.name, 0, .5f); animator.Update(.001f); w.WriteLine(id + " skeleton=" + withSkeleton + " played=" + Measure(root));
                    for (int i = 0; i < transforms.Length; i++) { transforms[i].localPosition = p[i]; transforms[i].localRotation = q[i]; transforms[i].localScale = s[i]; }
                    animator.Play(clip.name, 0, .5f); animator.Update(.001f); w.WriteLine(id + " skeleton=" + withSkeleton + " restored-played=" + Measure(root));
                }
                Object.DestroyImmediate(avatar); Object.DestroyImmediate(root);
            }
        }
        static string Measure(GameObject root)
        {
            var b = new Bounds(root.transform.position, Vector3.zero); foreach (var r in root.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
            return "bounds=" + b.size + " head=" + root.transform.Find("Root/Bip001/Bip001_Pelvis/Bip001_Spine/Bip001_Spine1/Bip001_Spine2/Bip001_Neck/Bip001_Head").localPosition;
        }
        static Avatar Build(GameObject root, bool withSkeleton)
        {
            var humans = Bones.Select(pair => new HumanBone { boneName = FindBone(root, pair.bone), humanName = pair.human, limit = new HumanLimit { useDefaultValues = true } }).ToArray();
            if (humans.Any(h => string.IsNullOrEmpty(h.boneName))) return null;
            var skeleton = root.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone {
                name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray();
            var description = new HumanDescription { human = humans, skeleton = withSkeleton ? skeleton : Array.Empty<SkeletonBone>(), armStretch = .05f, legStretch = .05f, upperLegTwist = .5f, feetSpacing = 0, hasTranslationDoF = true };
            return AvatarBuilder.BuildHumanAvatar(root, description);
        }
        static string FindBone(GameObject root, string name)
        {
            var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            return t == null ? "" : t.name;
        }
    }
}
