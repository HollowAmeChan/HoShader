using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoLive.Motion
{
    /// <summary>Batch and UI share loading, validation, bake and non-overwriting save.</summary>
    public static class HoMotionBatch
    {
        public static AnimationClip[] Clips(string path) =>
            AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .Where(x => !x.name.StartsWith("__preview__", StringComparison.Ordinal)).ToArray();

        public static AnimationClip Save(AnimationClip clip, string path)
        {
            if (!clip) throw new ArgumentNullException(nameof(clip));
            path = path?.Replace('\\', '/');
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase) ||
                path.Split('/').Any(p => p == "" || p == "." || p == "..") ||
                !AssetDatabase.IsValidFolder(path.Substring(0, path.LastIndexOf('/'))))
                throw new ArgumentException("请选择 Assets 下已有文件夹中的 .anim 新路径。");
            if (File.Exists(path) || File.Exists(path + ".meta") || AssetDatabase.LoadMainAssetAtPath(path))
                throw new IOException("已存在同名资产，请另存为新文件。");
            var copy = Object.Instantiate(clip);
            try
            {
                copy.hideFlags = HideFlags.None;
                copy.name = Path.GetFileNameWithoutExtension(path);
                AssetDatabase.CreateAsset(copy, path);
                if (!AssetDatabase.Contains(copy)) throw new IOException("Unity 未能创建动画资产 " + path);
                AssetDatabase.SaveAssetIfDirty(copy);
                return copy;
            }
            finally { if (copy && !AssetDatabase.Contains(copy)) Object.DestroyImmediate(copy); }
        }

        [Serializable] sealed class Entry
        {
            public string name;
            public bool human;
            public float length, fps;
            public string[] targets;
        }
        [Serializable] sealed class Report
        {
            public string source, output;
            public Entry[] clips;
            public string[] changed;
            public string target;
            public Sample[] samples;
        }

        [Serializable] sealed class Sample
        {
            public float seconds;
            public float[] values;
        }

        static string Arg(string name, bool required = false)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-hoMotion" + name);
            if (i >= 0 && i + 1 < args.Length) return args[i + 1];
            if (required) throw new ArgumentException("缺少参数 -hoMotion" + name);
            return null;
        }

        static AnimationClip Select(AnimationClip[] clips)
        {
            string name = Arg("Clip");
            var matches = clips.Where(c => string.IsNullOrEmpty(name) || name == c.name).ToArray();
            if (matches.Length != 1) throw new ArgumentException("请用 -hoMotionClip 指定唯一的 Take，可用 " +
                string.Join(", ", clips.Select(c => c.name)));
            return matches[0];
        }

        static Report InspectSource(out AnimationClip[] clips)
        {
            string path = Arg("Source", true);
            clips = Clips(path);
            if (clips.Length == 0) throw new ArgumentException("资产中没有动画 " + path);
            return new Report
            {
                source = path, clips = clips.Select(c => new Entry {
                    name = c.name, human = c.humanMotion, length = c.length, fps = c.frameRate,
                    targets = HoMotionTargets.List(c)
                }).ToArray()
            };
        }

        static void Write(Report report)
        {
            string json = JsonUtility.ToJson(report, true);
            string path = Arg("Report");
            if (string.IsNullOrEmpty(path)) { Debug.Log(json); return; }
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            using var stream = new StreamWriter(file, new UTF8Encoding(false));
            stream.WriteLine(json);
        }

        public static void Inspect()
        {
            var report = InspectSource(out var clips);
            string target = Arg("Target");
            if (!string.IsNullOrEmpty(target))
            {
                var clip = Select(clips);
                var seconds = Arg("Times", true).Split(',').Select(s =>
                    float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                if (seconds.Any(t => !(t >= 0 && t <= clip.length))) throw new ArgumentException("采样时间超出动画时长。");
                report.target = target;
                report.samples = seconds.Select(t => new Sample {
                    seconds = t, values = HoMotionEdit.Capture(clip, target, t)
                }).ToArray();
            }
            Write(report);
        }

        static float[] ReadPair(string argument)
        {
            var parts = Arg(argument, true).Split(',');
            if (parts.Length != 2) throw new ArgumentException("-hoMotion" + argument + " 需要两个以逗号分隔的秒数。");
            return parts.Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        }

        /// <summary>Author a standalone, editable pose layer from a single take or subclip.</summary>
        public static void Borrow()
        {
            InspectSource(out var clips);
            var clip = Select(clips);
            var target = Arg("Target", true);
            var from = ReadPair("Times");
            var to = ReadPair("Range");
            int stride = int.Parse(Arg("Stride") ?? "1", System.Globalization.CultureInfo.InvariantCulture);
            var layer = new HoMotionLayer
            {
                name = clip.name + " · " + target, target = target, mode = "pose",
                start = to[0], end = to[1], fade = Mathf.Min(.12f, (to[1] - to[0]) * .2f),
                keys = HoMotionEdit.Borrow(clip, target, from[0], from[1], stride)
            };
            string json = new HoMotionPlan { layers = new[] { layer } }.Json();
            _ = HoMotionPlan.Parse(json);
            string path = Arg("Out", true);
            if (!path.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("取姿方案应另存为 .json 文件。");
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            using var output = new StreamWriter(file, new UTF8Encoding(false));
            output.WriteLine(json);
            Debug.Log($"HoLive Motion 取姿 {target}，共 {layer.keys.Length} 键。");
        }

        public static void ExportTake()
        {
            InspectSource(out var clips);
            var clip = Select(clips);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Arg("Model") ?? AssetDatabase.GetAssetPath(clip));
            HoMotionTake.Write(clip, model, Arg("Out", true));
            Debug.Log("HoLive Motion sampled " + clip.name);
        }

        public static void Bake()
        {
            var report = InspectSource(out var clips);
            var source = Select(clips);
            var plan = HoMotionPlan.Parse(File.ReadAllText(Arg("Plan", true)));
            string reportPath = Arg("Report");
            if (!string.IsNullOrEmpty(reportPath) && (File.Exists(reportPath) ||
                !Directory.Exists(Path.GetDirectoryName(Path.GetFullPath(reportPath)))))
                throw new IOException("报告路径已存在或目录无效 " + reportPath);
            var clip = HoMotionEdit.Bake(source, plan, out var bindings);
            try
            {
                if (bindings.Length == 0) throw new ArgumentException("没有启用任何编辑。");
                report.changed = bindings.Select(b => b.path + "/" + b.propertyName).ToArray();
                report.output = Arg("Out", true);
                Save(clip, report.output);
                Write(report);
                Debug.Log($"HoLive Motion {source.name} → {report.output}，写入 {bindings.Length} 条曲线。");
            }
            finally { Object.DestroyImmediate(clip); }
        }
    }
}
