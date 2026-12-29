using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Button = UnityEngine.UIElements.Button;

namespace HoLive.Motion
{
    public sealed partial class HoMotionWindow
    {
        string blender, exporter, takePath, temporaryFbx, destination;
        Process exporting;
        Task<string> blenderOutput, blenderError;
        double stopAt;
        Button fbx;

        void ExportSettings()
        {
            fbx = Click("fbx", ChooseFbx);
            fbx.tooltip = "用预览角色的骨架输出当前编辑结果。仅骨骼，不含模型、表情和事件。";
            var box = Get<Foldout>("fbxConfig");
            box.Clear();
            Add(box, new Label("选用 Blender 4.5 和技能内 scripts/export_fbx.py。按预览骨架烘焙，需换装或保留事件时另存 .anim。"), "hints");
            void Pick(string label, string key, string current, Action<string> set)
            {
                var row = Row(box, "entry");
                var field = Add(row, new TextField(label) { value = current, tooltip = current, isReadOnly = true }, "grow");
                ButtonIn(row, "选择", () =>
                {
                    string path = EditorUtility.OpenFilePanel("选择可信的本地文件", Path.GetDirectoryName(field.value), key == "blender" ? "" : "py");
                    if (string.IsNullOrEmpty(path)) return;
                    if (key == "exporter" && Path.GetFileName(path) != "export_fbx.py")
                        throw new ArgumentException("请选择 export_fbx.py");
                    field.value = field.tooltip = path;
                    set(path);
                    EditorPrefs.SetString(Pref + key, path);
                });
            }
            blender = EditorPrefs.GetString(Pref + "blender", "");
            exporter = EditorPrefs.GetString(Pref + "exporter", "");
            Pick("Blender", "blender", blender, p => blender = p);
            Pick("导出脚本", "exporter", exporter, p => exporter = p);
        }

        void ChooseFbx()
        {
            if (!model || !source) throw new ArgumentException("请指定源片和导出用的预览角色。");
            if (!File.Exists(blender) || !File.Exists(exporter))
            {
                var config = Get<Foldout>("fbxConfig");
                config.value = true;
                config.schedule.Execute(() => rootVisualElement.Q<ScrollView>().ScrollTo(config));
                throw new ArgumentException("请在 FBX 导出设置中选择 Blender 和技能的 export_fbx.py。");
            }
            if (dirty) Bake();
            if (!preview) throw new ArgumentException("请先启用有效的编辑层。");
            string file = EditorUtility.SaveFilePanel("导出动作骨架 FBX", "", preview.name, "fbx");
            if (!string.IsNullOrEmpty(file)) StartExport(file);
        }

        void StartExport(string file)
        {
            if (File.Exists(file) || !file.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                throw new IOException("请选择新的 .fbx 文件，不能覆盖已有资产。");
            if (exporting != null) throw new InvalidOperationException("正在导出另一份动作。");
            destination = file;
            var path = Path.GetFullPath("Library/HoLive/Motion");
            Directory.CreateDirectory(path);
            string id = Guid.NewGuid().ToString("N");
            takePath = Path.Combine(path, id + ".hotake");
            temporaryFbx = Path.Combine(path, id + ".fbx");
            Stop();
            try
            {
                HoMotionTake.Write(preview, model, takePath, 0,
                    u => EditorUtility.DisplayCancelableProgressBar(Title, "正在采样预览骨架", u));
                var info = new ProcessStartInfo(blender)
                {
                    UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                    RedirectStandardError = true, RedirectStandardOutput = true,
                    StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
                    Arguments = $"--background --factory-startup --python-exit-code 2 --python \"{exporter}\" -- \"{takePath}\" --out \"{temporaryFbx}\""
                };
                exporting = Process.Start(info);
                if (exporting == null) throw new IOException("无法启动 Blender。");
                blenderOutput = exporting.StandardOutput.ReadToEndAsync();
                blenderError = exporting.StandardError.ReadToEndAsync();
                stopAt = EditorApplication.timeSinceStartup + 600;
                fbx.SetEnabled(false);
                Message("Blender 正在导出骨架动画，请保持窗口开启。");
            }
            catch { StopExport(); throw; }
            finally { EditorUtility.ClearProgressBar(); }
        }

        void TickExport()
        {
            if (exporting == null) return;
            bool done = exporting.HasExited && blenderOutput.IsCompleted && blenderError.IsCompleted;
            if (!done && EditorApplication.timeSinceStartup < stopAt) return;
            Try(() =>
            {
                try
                {
                    if (!done) throw new TimeoutException("Blender 导出超时。");
                    if (exporting.ExitCode != 0 || !File.Exists(temporaryFbx))
                    {
                        string msg = (blenderOutput.Result + "\n" + blenderError.Result).Trim();
                        throw new IOException("导出失败  " + (msg.Length > 420 ? msg.Substring(msg.Length - 420) : msg));
                    }
                    File.Copy(temporaryFbx, destination, false);
                    string asset = FileUtil.GetProjectRelativePath(destination);
                    if (asset.StartsWith("Assets/", StringComparison.Ordinal)) AssetDatabase.ImportAsset(asset);
                    Message("已导出纯骨架动画 " + destination);
                }
                finally { StopExport(); }
            });
        }

        void StopExport()
        {
            try { if (exporting != null && !exporting.HasExited) exporting.Kill(); }
            catch (InvalidOperationException) { }
            finally { exporting?.Dispose(); exporting = null; }
            foreach (string path in new[] { takePath, temporaryFbx })
                if (!string.IsNullOrEmpty(path))
                    try { File.Delete(path); }
                    catch (IOException) { }
            takePath = temporaryFbx = null;
            fbx?.SetEnabled(true);
        }
    }
}
