using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HoLive.Motion
{
    public sealed partial class HoMotionWindow : EditorWindow
    {
        const string Title = "HoLive 动作处理";
        [SerializeField] AnimationClip source;
        [SerializeField] GameObject model;
        [SerializeField] string document;
        [SerializeField] int layerIndex, keyIndex;
        [SerializeField] float time;
        [SerializeField] bool original, loop = true, showMesh = true, showGhost;
        [SerializeField] int focus = 1;
        [SerializeField] List<string> hidden = new List<string>();

        HoMotionPlan plan;
        AnimationClip preview;
        HoMotionView view;
        string[] targets;
        VisualElement ruler, details;
        ObjectField input, character;
        DropdownField take, cameraField;
        Slider seek;
        FloatField timeField;
        Toggle mesh;
        Label counter, status;
        Button save, play, raw, edit;
        bool playing, dirty, redraw;
        double lastTick, bakeAt;
        float speed = 1;
        string directory;
        HoMotionLayer Layer => plan != null && layerIndex >= 0 && layerIndex < plan.layers.Length ? plan.layers[layerIndex] : null;
        float Rate => source && source.frameRate > 0 ? source.frameRate : 30;
        float Duration => source ? source.length : 0;
        T Get<T>(string name) where T : VisualElement => rootVisualElement.Q<T>(name);
        Button Click(string id, Action action)
        {
            var b = Get<Button>(id);
            b.clicked += () => Try(action);
            return b;
        }

        [MenuItem("Tools/HoLive/动作处理")]
        public static HoMotionWindow Open()
        {
            var win = GetWindow<HoMotionWindow>(Title);
            if (!win.source && Selection.activeObject &&
                (Selection.activeObject is AnimationClip || Selection.activeObject is GameObject))
            {
                var clips = HoMotionBatch.Clips(AssetDatabase.GetAssetPath(Selection.activeObject));
                if (clips.Length > 0) win.SetSource(Selection.activeObject as AnimationClip ?? clips[0]);
            }
            return win;
        }

        // For a shot picker, test harness or another editor extension. No writes to the supplied assets.
        public void Load(AnimationClip clip, GameObject actor, HoMotionPlan edits)
        {
            if (edits == null) throw new ArgumentNullException(nameof(edits));
            string json = edits.Json();
            _ = HoMotionPlan.Parse(json);
            Stop();
            original = false;
            model = actor;
            source = clip;
            document = json;
            layerIndex = keyIndex = 0;
            hidden.Clear();
            Reload();
            if (Layer != null) At(.5f * (Layer.start + Layer.end));
        }

        void OnEnable()
        {
            titleContent = new GUIContent(Title);
            minSize = new Vector2(820, 550);
            Undo.undoRedoPerformed += Reload;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= Reload;
            playing = false;
            view?.Dispose();
            view = null;
            DropPreview();
            StopSolver();
            StopExport();
        }

        public void CreateGUI()
        {
            directory = Path.GetDirectoryName(AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this)))?.Replace('\\', '/');
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(directory + "/HoMotionWindow.uxml");
            view?.Dispose();
            var root = rootVisualElement;
            root.Clear();
            if (!tree) { root.Add(new Label("缺少 HoMotionWindow.uxml，请检查安装包。")); return; }
            tree.CloneTree(root);
            status = Get<Label>("status");
            details = root.Q("details");
            input = Get<ObjectField>("source");
            input.objectType = typeof(Object);
            input.tooltip = "从 Project 拖入 .fbx 主资产、动画子片段或 .anim";
            input.RegisterValueChangedCallback(e => Try(() =>
            {
                if (!e.newValue) { SetSource(null); return; }
                if (e.newValue is AnimationClip clip) { SetSource(clip); return; }
                var clips = HoMotionBatch.Clips(AssetDatabase.GetAssetPath(e.newValue));
                if (clips.Length == 0)
                {
                    input.SetValueWithoutNotify(source);
                    throw new ArgumentException("所选资产没有动画。请检查 FBX 的 Import Animation。");
                }
                SetSource(clips[0]);
            }));
            character = Get<ObjectField>("model");
            character.objectType = typeof(GameObject);
            character.RegisterValueChangedCallback(e => Try(() =>
            {
                model = e.newValue as GameObject;
                hidden.Clear();
                LoadRig();
            }));
            take = Get<DropdownField>("take");
            take.RegisterValueChangedCallback(_ => Try(() =>
            {
                var clips = HoMotionBatch.Clips(AssetDatabase.GetAssetPath(source));
                if (take.index >= 0 && take.index < clips.Length) SetSource(clips[take.index]);
            }));
            Click("readPlan", Read);
            Click("writePlan", Write);
            save = Click("save", Save);
            raw = Click("raw", () => SelectOriginal(true));
            edit = Click("edit", () => SelectOriginal(false));
            Click("reset", () => { view.Reset(); redraw = true; });
            mesh = Get<Toggle>("mesh");
            mesh.RegisterValueChangedCallback(e => { showMesh = e.newValue; redraw = true; });
            var ghost = Get<Toggle>("ghost");
            ghost.value = showGhost;
            ghost.RegisterValueChangedCallback(e => { showGhost = e.newValue; redraw = true; });
            ghost.tooltip = "橙色为原片，薄荷色为编辑后。";
            cameraField = Get<DropdownField>("focus");
            cameraField.RegisterValueChangedCallback(_ => { focus = cameraField.index; view.Reset(); redraw = true; });
            view = new HoMotionView(root, () => redraw = true);
            Timeline();
            SolverSettings();
            ExportSettings();
            Reload();
        }

        void LoadRig()
        {
            if (view == null) return;
            character.SetValueWithoutNotify(model);
            view.Load(model, source, AssetDatabase.LoadAssetAtPath<Shader>(directory + "/HoMotionPreview.shader"));
            bool hasMesh = view.Available;
            mesh.SetValueWithoutNotify(hasMesh && showMesh);
            mesh.SetEnabled(hasMesh);
            var clothes = Get<Foldout>("clothes");
            clothes.Clear();
            clothes.EnableInClassList("off", !hasMesh);
            if (hasMesh)
            {
                foreach (var name in view.Groups.Keys.ToArray())
                {
                    var toggle = new Toggle(name) { value = !hidden.Contains(name) };
                    view.Groups[name] = toggle.value;
                    toggle.AddToClassList("flag");
                    toggle.RegisterValueChangedCallback(e =>
                    {
                        view.Groups[name] = e.newValue;
                        hidden.Remove(name);
                        if (!e.newValue) hidden.Add(name);
                        redraw = true;
                    });
                    clothes.Add(toggle);
                }
            }
            redraw = true;
        }

        void SetSource(AnimationClip clip)
        {
            Stop();
            var prior = source ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(source)) : null;
            source = clip;
            if (!model || model == prior)
            {
                model = clip ? AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(clip)) : null;
                hidden.Clear();
            }
            time = 0;
            Reload();
        }

        void Reload()
        {
            if (view == null) return;
            Stop();
            // Undo may restore a half-entered time range. Draw it so it can be fixed.
            // External documents are validated in Load/Read before replacing this state.
            plan = string.IsNullOrEmpty(document) ? new HoMotionPlan() : JsonUtility.FromJson<HoMotionPlan>(document);
            layerIndex = Mathf.Clamp(layerIndex, 0, Mathf.Max(0, plan.layers.Length - 1));
            input.SetValueWithoutNotify(source);
            var clips = source ? HoMotionBatch.Clips(AssetDatabase.GetAssetPath(source)) : Array.Empty<AnimationClip>();
            take.choices = clips.Select((c, i) => $"{i + 1}   {c.name}").ToList();
            int index = Array.IndexOf(clips, source);
            take.SetValueWithoutNotify(index < 0 ? "无片段" : take.choices[index]);
            take.SetEnabled(clips.Length > 1);
            Get<Label>("clipInfo").text = source
                ? $"{(source.humanMotion ? "Humanoid" : "Generic")}     {Rate:0.##} fps     {Duration:0.###} s" : "FBX  /  AnimationClip";
            targets = source ? HoMotionTargets.List(source) : Array.Empty<string>();
            cameraField.choices = source && !source.humanMotion
                ? new List<string> { "全身", "选中骨骼" }
                : new List<string> { "全身", "半身", "头颈", "右手", "左手" };
            focus = Mathf.Clamp(focus, 0, cameraField.choices.Count - 1);
            cameraField.SetValueWithoutNotify(cameraField.choices[focus]);
            LoadRig();
            seek.highValue = Duration;
            Get<Label>("timeOut").text = $"{Duration:0.##} s";
            At(time);
            SelectOriginal(original);
            DrawLayers();
            QueueBake(true);
        }

        void SelectOriginal(bool value)
        {
            original = value;
            raw.EnableInClassList("chosen", value);
            edit.EnableInClassList("chosen", !value);
            redraw = true;
        }

        void Commit(bool layout = false)
        {
            Undo.RegisterCompleteObjectUndo(this, "编辑动作");
            document = plan.Json();
            SelectOriginal(false);
            if (layout) DrawLayers();
            QueueBake(false);
        }

        void QueueBake(bool immediate)
        {
            save.SetEnabled(false);
            bakeAt = EditorApplication.timeSinceStartup + (immediate ? 0 : .14);
            dirty = true;
            ruler.MarkDirtyRepaint();
        }

        void DropPreview()
        {
            if (preview) DestroyImmediate(preview);
            preview = null;
        }

        void Bake()
        {
            dirty = false;
            DropPreview();
            redraw = true;
            save.SetEnabled(false);
            if (!source) { Message("从 Project 选择动画，支持 FBX 内的多个 Take 和独立 .anim。"); return; }
            if (targets.Length == 0)
            {
                Message("没有可用的肌肉或局部四元数轨。Generic 请启用 Resample Curves，并检查骨骼路径。", true);
                return;
            }
            if (plan.layers.All(l => l.muted || l.strength == 0))
            {
                Message("请选择要编辑的区间，添加手势、局部动作或修补层。");
                return;
            }
            preview = HoMotionEdit.Bake(source, plan, out var writes);
            preview.hideFlags = HideFlags.HideAndDontSave;
            save.SetEnabled(writes.Length > 0);
            Message($"已预览 {writes.Length} 条曲线   ·   保留原片   ·   {plan.layers.Count(l => !l.muted && l.useCandidate)} 层使用候选。");
        }

        void Update()
        {
            if (view == null || plan == null) return;
            TickSolver();
            TickExport();
            if (dirty && EditorApplication.timeSinceStartup >= bakeAt) Try(Bake);
            if (playing) Advance();
            if (!redraw) return;
            redraw = false;
            Try(() => view.Draw(source, original ? null : preview, time, Layer?.target, focus, showMesh, showGhost));
        }

        void Read()
        {
            string path = EditorUtility.OpenFilePanel("载入动作方案", "", "json");
            if (string.IsNullOrEmpty(path)) return;
            var loaded = HoMotionPlan.Parse(File.ReadAllText(path));
            if (loaded.layers.Length == 0) throw new ArgumentException("所选方案没有动作层。");
            Stop();
            plan = loaded;
            layerIndex = keyIndex = 0;
            Commit(true);
            At((Layer.start + Layer.end) * .5f);
        }

        void Write()
        {
            string path = EditorUtility.SaveFilePanel("保存编辑方案", "", source ? source.name + ".motion" : "HoLive.motion", "json");
            if (string.IsNullOrEmpty(path)) return;
            string json = plan.Json();
            _ = HoMotionPlan.Parse(json);
            File.WriteAllText(path, json, new System.Text.UTF8Encoding(false));
            Message("已保存方案 " + Path.GetFileName(path));
        }

        void Save()
        {
            if (dirty) Bake();
            if (!preview) throw new ArgumentException("请先完成一个有效的编辑层。");
            string path = EditorUtility.SaveFilePanelInProject("另存动画", preview.name, "anim", "选择一个新的动画文件。");
            if (string.IsNullOrEmpty(path)) return;
            var saved = HoMotionBatch.Save(preview, path);
            EditorGUIUtility.PingObject(saved);
            Message("已保存 " + path);
        }

        void Message(string text, bool error = false)
        {
            status.text = status.tooltip = text;
            status.EnableInClassList("error", error);
        }

        void Try(Action action)
        {
            try { action(); }
            catch (Exception ex) { Message(ex.Message, true); }
        }
    }
}
