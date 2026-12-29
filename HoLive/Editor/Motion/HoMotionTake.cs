using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace HoLive.Motion
{
    // Motion-only FBX interchange for the optional Blender adapter. The .anim remains the editable master.
    public static class HoMotionTake
    {
        public static void Write(AnimationClip clip, GameObject model, string path, float fps = 0, Func<float, bool> cancel = null)
        {
            if (!clip || clip.length <= 0 || !model) throw new ArgumentException("请选择动画和源骨架。");
            if (fps == 0) fps = clip.frameRate;
            if (!(fps >= 1 && fps <= 240)) throw new ArgumentException("采样帧率应位于 1–240 fps。");
            using var rig = new HoMotionRig(model, clip);
            var human = rig.Body.ToDictionary(p => p.Value, p => p.Key.ToString());
            var joints = rig.Joints;
            var names = joints.Select(t => rig.Human ? human[t] : t.name).ToArray();
            if (names.Distinct(StringComparer.Ordinal).Count() != names.Length)
                throw new ArgumentException("FBX 骨架中存在重名骨骼，请先消除同名映射。");
            if (!rig.Human)
            {
                foreach (var binding in AnimationUtility.GetCurveBindings(clip))
                    if (binding.type == typeof(Transform) && binding.path.Length > 0 && !rig.Root.Find(binding.path))
                        throw new ArgumentException("骨架缺少动画节点 " + binding.path);
            }
            if (rig.Human) RestoreAvatar(rig);

            int n = Math.Max(1, Mathf.RoundToInt(clip.length * fps));
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            using var writer = new BinaryWriter(file, new UTF8Encoding(false));
            writer.Write(Encoding.ASCII.GetBytes("HOTAKE01"));
            writer.Write(joints.Length);
            writer.Write(n + 1);
            writer.Write(n / clip.length);
            for (int i = 0; i < joints.Length; i++)
            {
                byte[] name = Encoding.UTF8.GetBytes(names[i]);
                writer.Write(name.Length);
                writer.Write(name);
                writer.Write(rig.Parents[i]);
                Frame(writer, joints[i]);
            }
            for (int frame = 0; frame <= n; frame++)
            {
                if (frame % 30 == 0 && cancel != null && cancel((float)frame / n)) throw new OperationCanceledException("已取消骨架采样。");
                rig.Sample(clip, clip.length * ((float)frame / n));
                foreach (var joint in joints) Frame(writer, joint);
            }
        }

        internal static void RestoreAvatar(HoMotionRig rig)
        {
            // Use the Avatar rest description when available, even if previewing a posed instance.
            var skeleton = rig.Animator.avatar.humanDescription.skeleton;
            if (skeleton == null || skeleton.Length == 0) return;
            var rest = skeleton.GroupBy(b => b.name).Where(g => g.Count() == 1).ToDictionary(g => g.Key, g => g.First());
            foreach (var t in rig.Root.GetComponentsInChildren<Transform>(true))
                if (t != rig.Root && rest.TryGetValue(t.name, out var node))
                {
                    t.SetLocalPositionAndRotation(node.position, node.rotation);
                    t.localScale = node.scale;
                }
        }

        static void Frame(BinaryWriter writer, Transform tr)
        {
            tr.GetPositionAndRotation(out var p, out var q);
            if (!float.IsFinite(p.sqrMagnitude) || !float.IsFinite(Quaternion.Dot(q, q)))
                throw new ArgumentException("骨架中出现非有限变换 " + tr.name);
            writer.Write(p.x); writer.Write(p.y); writer.Write(p.z);
            writer.Write(q.x); writer.Write(q.y); writer.Write(q.z); writer.Write(q.w);
        }
    }
}
