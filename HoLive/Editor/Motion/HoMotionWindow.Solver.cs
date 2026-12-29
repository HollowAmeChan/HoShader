using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace HoLive.Motion
{
    public sealed partial class HoMotionWindow
    {
        const string Pref = "HoLive.Motion.";
        Process running;
        Task<string> stdout, stderr;
        string request, response, previousDocument;
        int solvingLayer;
        double deadline;
        string python, adapter, ajian;

        void SolverSettings()
        {
            var box = Get<Foldout>("external");
            box.Clear();
            Add(box, new Label("仅点击试算时执行选定的本机脚本。普通编辑和预览不需要安装 Python。"), "hints");
            void Pick(string label, string key, string display, Action<string> select)
            {
                var row = Row(box, "entry");
                var inputPath = Add(row, new TextField(label) { value = display, tooltip = display, isReadOnly = true }, "grow");
                ButtonIn(row, "选择", () =>
                {
                    string path = EditorUtility.OpenFilePanel("选择可信的本地文件", Path.GetDirectoryName(inputPath.value),
                        key == "python" ? "" : "py");
                    if (string.IsNullOrEmpty(path)) return;
                    if (key != "python" && Path.GetFileName(path) != (key == "adapter" ? "ajian_candidate.py" : "motion.py"))
                        throw new ArgumentException("请选择 " + (key == "adapter" ? "ajian_candidate.py" : "motion.py"));
                    inputPath.value = inputPath.tooltip = path;
                    select(path);
                    EditorPrefs.SetString(Pref + key, path);
                });
            }
            python = EditorPrefs.GetString(Pref + "python", "");
            ajian = EditorPrefs.GetString(Pref + "ajian", "");
            adapter = EditorPrefs.GetString(Pref + "adapter", "");
            Pick("Python", "python", python, p => python = p);
            Pick("motion.py", "ajian", ajian, p => ajian = p);
            Pick("适配脚本", "adapter", adapter, p => adapter = p);
            Add(box, new Label("适配脚本位于 ho-live-motion 技能的 scripts/ajian_candidate.py。首尾各放一键，共 3–21 键，长度 0.1–30 秒。"), "hints");
        }

        void Solve(HoMotionLayer layer)
        {
            if (running != null) return;
            if (!File.Exists(python) || !File.Exists(adapter) || !File.Exists(ajian))
            {
                Get<Foldout>("external").value = true;
                throw new ArgumentException("请在下方 Ajian 本机设置选择 Python、motion.py 和适配脚本。");
            }
            if (layer.keys.Length < 3 || layer.keys.Length > 21 || layer.keys[0].u != 0 || layer.keys[layer.keys.Length - 1].u != 1)
                throw new ArgumentException("试算需要 3–21 个控制键，且包括选区起点和终点。");
            if (!HasRange || layer.end - layer.start < .1f - .00002f || layer.end - layer.start > 30 + .00002f)
                throw new ArgumentException("试算选区需在动画内，时长为 0.1–30 秒。");
            var path = Path.GetFullPath("Library/HoLive/Motion");
            Directory.CreateDirectory(path);
            string id = Guid.NewGuid().ToString("N");
            request = Path.Combine(path, id + ".in.json");
            response = Path.Combine(path, id + ".out.json");
            previousDocument = plan.Json();
            solvingLayer = layerIndex;
            try
            {
                // Send just the control layer. Do not serialize avatars, clips, materials or hidden scene objects.
                File.WriteAllText(request, new HoMotionPlan { layers = new[] { layer } }.Json(), new UTF8Encoding(false));
                var folder = Path.GetDirectoryName(ajian);
                var info = new ProcessStartInfo(python)
                {
                    WorkingDirectory = folder,
                    UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                    RedirectStandardError = true, RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                    Arguments = $"\"{adapter}\" \"{request}\" --ajian \"{folder}\" --layer 1 --out \"{response}\""
                };
                info.EnvironmentVariables["PYTHONUTF8"] = "1";
                info.EnvironmentVariables["PYTHONDONTWRITEBYTECODE"] = "1";
                info.EnvironmentVariables["OPENBLAS_NUM_THREADS"] = "1";
                running = Process.Start(info);
                if (running == null) throw new IOException("无法启动本机 Python 进程。");
                stdout = running.StandardOutput.ReadToEndAsync();
                stderr = running.StandardError.ReadToEndAsync();
                deadline = EditorApplication.timeSinceStartup + 90;
                Message("正在本机计算候选。修改关键帧后旧候选将被丢弃。");
                DrawDetails();
            }
            catch { StopSolver(); throw; }
        }

        void TickSolver()
        {
            if (running == null) return;
            bool done = running.HasExited && stdout.IsCompleted && stderr.IsCompleted;
            if (!done && EditorApplication.timeSinceStartup < deadline) return;
            Try(() =>
            {
                try
                {
                    if (!done) throw new TimeoutException("本机试算超时，手动键仍然保留。");
                    if (running.ExitCode != 0 || !File.Exists(response))
                    {
                        string msg = (stderr.Result + "\n" + stdout.Result).Trim();
                        if (msg.Length > 420) msg = msg.Substring(msg.Length - 420);
                        throw new InvalidOperationException("Ajian 试算失败  " + msg);
                    }
                    if (plan.Json() != previousDocument)
                        throw new InvalidOperationException("当前方案已修改，未应用过期的候选。");
                    var next = HoMotionPlan.Parse(File.ReadAllText(response));
                    var layer = plan.layers[solvingLayer];
                    if (next.layers.Length != 1 || next.layers[0].candidate == null || !next.layers[0].candidate.Matches(layer))
                        throw new InvalidOperationException("返回候选与原始控制不匹配。");
                    var candidate = next.layers[0].candidate;
                    _ = new HoMotionControls(layer, candidate.samples);
                    layer.candidate = candidate;
                    layer.useCandidate = true;
                    Commit();
                }
                finally { StopSolver(); DrawDetails(); }
            });
        }

        void StopSolver()
        {
            try
            {
                if (running != null && !running.HasExited) running.Kill();
            }
            catch (InvalidOperationException) { }
            finally { running?.Dispose(); running = null; }
            foreach (string path in new[] { request, response })
                if (!string.IsNullOrEmpty(path))
                    try { File.Delete(path); }
                    catch (IOException) { }
            request = response = null;
        }
    }
}
