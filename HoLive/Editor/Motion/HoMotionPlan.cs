using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoLive.Motion
{
    // Seconds are on the source clip clock. Keys are normalized within their own layer.
    [Serializable]
    public sealed class HoMotionPlan
    {
        public int version = 1;
        public HoMotionLayer[] layers = Array.Empty<HoMotionLayer>();

        [Serializable] sealed class Document
        {
            // A missing version must never silently pick up the authoring defaults.
            public int version = 0;
            public HoMotionLayer[] layers = null;
        }

        public static HoMotionPlan Parse(string json)
        {
            var doc = JsonUtility.FromJson<Document>(json);
            if (doc == null || doc.version != 1 || doc.layers == null)
                throw new ArgumentException("需要包含 version = 1 和 layers 数组的动作方案。");
            for (int i = 0; i < doc.layers.Length; i++)
            {
                var l = doc.layers[i];
                if (l == null) throw new ArgumentException($"第 {i + 1} 层为空。");
                try
                {
                    ValidateLayer(l);
                    if (l.UsesKeys) _ = new HoMotionControls(l, l.keys);
                    if (l.useCandidate) _ = new HoMotionControls(l, l.candidate.samples);
                }
                catch (ArgumentException ex)
                {
                    throw new ArgumentException($"第 {i + 1} 层「{l.name}」 {ex.Message}", ex);
                }
            }
            return new HoMotionPlan { layers = doc.layers };
        }

        internal static void ValidateLayer(HoMotionLayer l)
        {
            if (!(l.start >= 0 && l.start < l.end && float.IsFinite(l.end)))
                throw new ArgumentException("起止秒数无效，终点应晚于起点。");
            if (!(l.strength >= 0 && l.strength <= 1 && l.fade >= 0 && float.IsFinite(l.fade)))
                throw new ArgumentException("强度必须在 0 到 1 之间，淡化时间不能为负。");
            if (l.mode == "limit" && !HoMotionTargets.IsDigits(l.target)) throw new ArgumentException("限幅仅支持手指肌肉组。");
            if (!l.UsesKeys && l.mode != "heal" && l.mode != "smooth" && l.mode != "limit") throw new ArgumentException("未知编辑操作 " + l.mode);
            if (l.mode == "hand" && !HoMotionTargets.IsDigits(l.target)) throw new ArgumentException("手型需要 LeftDigits 或 RightDigits。");
            if (l.mode == "smooth" && (l.radius < 1 || l.radius > 30)) throw new ArgumentException("平滑半径应为 1 到 30 帧。");
            _ = HoMotionTargets.Channels(l.target);
            if (l.useCandidate && (!l.UsesKeys || l.candidate == null || !l.candidate.Matches(l)))
                throw new ArgumentException("候选与当前关键帧不匹配。请关闭候选或用新关键帧重新求解。");
        }

        public string Json() => JsonUtility.ToJson(this, true);
    }

    [Serializable]
    public sealed class HoMotionLayer
    {
        public string name = "";
        public bool muted;
        public string mode = "offset";
        public string target = "Head";
        public float start, end = 1, fade = .12f, strength = 1;
        public int radius = 2;
        public HoMotionKey[] keys = Array.Empty<HoMotionKey>();
        public HoMotionCandidate candidate;
        public bool useCandidate;
        public bool UsesKeys => mode == "offset" || mode == "pose" || mode == "hand";
    }

    [Serializable]
    public sealed class HoMotionCandidate
    {
        public string solver, target, mode;
        public HoMotionKey[] anchors, samples;
        public bool Matches(HoMotionLayer layer)
        {
            if (layer.target != target || layer.mode != mode || anchors == null || layer.keys == null ||
                anchors.Length != layer.keys.Length || samples == null || samples.Length < 2) return false;
            int j = 0;
            for (int i = 0; i < anchors.Length; i++)
            {
                var a = anchors[i];
                var b = layer.keys[i];
                if (a == null || b == null || a.u != b.u || a.values == null || b.values == null ||
                    !a.values.SequenceEqual(b.values)) return false;
                // A sidecar cannot silently replace the timing or values of an authored anchor.
                while (j < samples.Length && samples[j] != null && samples[j].u < a.u) j++;
                if (j >= samples.Length || samples[j]?.values == null || samples[j].u != a.u ||
                    !samples[j].values.SequenceEqual(a.values)) return false;
            }
            return true;
        }
    }

    [Serializable]
    public sealed class HoMotionKey
    {
        public float u;
        public float[] values;
        public HoMotionKey(float phase, params float[] controls) { u = phase; values = controls; }
    }

    public static class HoMotionTargets
    {
        public const string Bone = "bone:";
        internal static readonly string[] Digits = { "Thumb", "Index", "Middle", "Ring", "Little" };
        static readonly string[] Suffix = { "1 Stretched", "Spread", "2 Stretched", "3 Stretched" };
        static readonly Dictionary<string, string[]> Groups = MakeGroups();
        static readonly HashSet<string> Muscles = new HashSet<string>(Enumerable.Range(0, HumanTrait.MuscleCount).Select(Muscle));
        public static bool IsDigits(string s) => s == "LeftDigits" || s == "RightDigits";
        public static bool IsBone(string s) => s != null && s.StartsWith(Bone, StringComparison.Ordinal);

        // The FBX/AnimationClip finger binding differs from HumanTrait.MuscleName.
        internal static string Muscle(int i)
        {
            string n = HumanTrait.MuscleName[i];
            foreach (string side in new[] { "Left", "Right" })
                foreach (string digit in Digits)
                {
                    string prefix = side + " " + digit + " ";
                    if (n.StartsWith(prefix, StringComparison.Ordinal))
                        return side + "Hand." + digit + "." + n.Substring(prefix.Length);
                }
            return n;
        }

        static Dictionary<string, string[]> MakeGroups()
        {
            var g = new Dictionary<string, string[]>();
            foreach (string side in new[] { "Right", "Left" })
            {
                g.Add(side + "Digits", (from d in Digits from f in Suffix select side + "Hand." + d + "." + f).ToArray());
                g.Add(side + "Wrist", new[] { side + " Hand Down-Up", side + " Hand In-Out" });
                g.Add(side + "Forearm", new[] { side + " Forearm Stretch", side + " Forearm Twist In-Out" });
                g.Add(side + "Shoulder", new[] { side + " Shoulder Down-Up", side + " Shoulder Front-Back" });
            }
            foreach (string prefix in new[] { "Head", "Neck", "Chest", "UpperChest", "Spine" })
                g.Add(prefix, HumanTrait.MuscleName.Where(x => x.StartsWith(prefix + " ", StringComparison.Ordinal)).ToArray());
            return g;
        }

        public static string[] Channels(string target)
        {
            if (IsBone(target) && target.Length > Bone.Length)
                return new[] { "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z", "m_LocalRotation.w" };
            if (target != null && Groups.TryGetValue(target, out var g)) return (string[])g.Clone();
            if (Muscles.Contains(target)) return new[] { target };
            throw new ArgumentException($"无法识别目标「{target}」。请使用该动画的通道名或完整骨骼路径。");
        }

        internal static EditorCurveBinding[] Bindings(string target)
        {
            bool bone = IsBone(target);
            return Channels(target).Select(p => EditorCurveBinding.FloatCurve(
                bone ? target.Substring(Bone.Length) : "", bone ? typeof(Transform) : typeof(Animator), p)).ToArray();
        }

        public static string[] List(AnimationClip source)
        {
            var bindings = AnimationUtility.GetCurveBindings(source);
            if (source.humanMotion)
            {
                var names = new HashSet<string>(bindings.Where(b => b.type == typeof(Animator) && b.path == "").Select(b => b.propertyName));
                return Groups.Where(pair => pair.Value.All(names.Contains) || IsDigits(pair.Key)).Select(pair => pair.Key)
                    .Concat(Muscles.Where(names.Contains).OrderBy(s => s, StringComparer.Ordinal)).ToArray();
            }
            return bindings.Where(b => b.type == typeof(Transform) && b.path.Length != 0)
                .GroupBy(b => b.path).Where(group => Channels(Bone + group.Key).All(n => group.Any(b => b.propertyName == n)))
                .Select(group => Bone + group.Key).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        }
    }
}
