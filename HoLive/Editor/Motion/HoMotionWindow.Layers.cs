using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HoLive.Motion
{
    public sealed partial class HoMotionWindow
    {
        static readonly Dictionary<string, string> Modes = new Dictionary<string, string>
        {
            ["hand"] = "手型", ["offset"] = "微调", ["pose"] = "取姿", ["heal"] = "补帧",
            ["smooth"] = "平滑", ["limit"] = "限幅"
        };
        static readonly Dictionary<string, string> Gestures = new Dictionary<string, string>
        {
            ["soft"] = "放松", ["open"] = "张手", ["point"] = "指向",
            ["peace"] = "剪刀手", ["fist"] = "握拳", ["thumb"] = "伸拇指"
        };

        static string LabelOf(string target)
        {
            if (HoMotionTargets.IsBone(target)) return target.Substring(target.LastIndexOf('/') + 1).Replace("bone:", "");
            switch (target)
            {
                case "LeftDigits": return "左手指";
                case "RightDigits": return "右手指";
                case "LeftWrist": return "左手腕";
                case "RightWrist": return "右手腕";
                case "LeftShoulder": return "左肩";
                case "RightShoulder": return "右肩";
                case "LeftForearm": return "左前臂";
                case "RightForearm": return "右前臂";
                case "Head": return "头部";
                case "Neck": return "颈部";
                case "Chest": return "胸部";
                default: return target;
            }
        }

        static T Add<T>(VisualElement parent, T child, string classes = "") where T : VisualElement
        {
            foreach (var c in classes.Split(' ')) if (c != "") child.AddToClassList(c);
            parent.Add(child);
            return child;
        }

        static VisualElement Row(VisualElement parent, string classes = "") => Add(parent, new VisualElement(), "row " + classes);
        Button ButtonIn(VisualElement parent, string text, Action action, string classes = "compact")
            => Add(parent, new Button(() => Try(action)) { text = text }, classes);

        void DrawLayers()
        {
            var group = rootVisualElement.Q("layers");
            var modes = rootVisualElement.Q("addModes");
            group.Clear();
            modes.Clear();
            if (plan.layers.Length == 0)
                Add(group, new Label("在时间轴定位，再添加局部编辑。各层从上到下依次计算。"), "hints");
            for (int i = 0; i < plan.layers.Length; i++)
            {
                int j = i;
                var l = plan.layers[i];
                var row = Row(group);
                var toggle = Add(row, new Toggle { value = !l.muted, tooltip = "启用这一层" });
                toggle.RegisterValueChangedCallback(e => { l.muted = !e.newValue; Commit(); });
                string title = string.IsNullOrWhiteSpace(l.name) ? LabelOf(l.target) : l.name;
                string op = Modes.TryGetValue(l.mode ?? "", out var value) ? value : "?";
                var pick = ButtonIn(row, $"{j + 1}   {op}  /  {title}", () =>
                {
                    keyIndex = 0;
                    layerIndex = j;
                    Stop();
                    At((l.start + l.end) * .5f);
                    DrawLayers();
                }, "layer-name");
                pick.EnableInClassList("chosen", i == layerIndex);
                pick.tooltip = $"{l.target}  ·  {l.start:0.###} – {l.end:0.###} s";
                ButtonIn(row, "↑", () => MoveLayer(j, -1)).SetEnabled(i > 0);
                ButtonIn(row, "↓", () => MoveLayer(j, 1)).SetEnabled(i + 1 < plan.layers.Length);
                ButtonIn(row, "×", () =>
                {
                    plan.layers = plan.layers.Where((_, index) => index != j).ToArray();
                    layerIndex = Mathf.Max(0, Mathf.Min(layerIndex, plan.layers.Length - 1));
                    keyIndex = 0;
                    Commit(true);
                }, "compact remove").tooltip = "删除此层，可撤销";
            }
            foreach (var pair in Modes)
            {
                if (source && !source.humanMotion && (pair.Key == "hand" || pair.Key == "limit")) continue;
                ButtonIn(modes, "+ " + pair.Value, () => NewLayer(pair.Key)).SetEnabled(source && targets.Length > 0);
            }
            DrawDetails();
        }

        void MoveLayer(int index, int delta)
        {
            layerIndex = index + delta;
            var list = plan.layers;
            (list[index], list[layerIndex]) = (list[layerIndex], list[index]);
            keyIndex = 0;
            Commit(true);
        }

        void NewLayer(string mode)
        {
            if (!source || targets.Length == 0) return;
            var l = new HoMotionLayer { mode = mode };
            string last = Layer?.target;
            if (mode == "hand" || mode == "limit") l.target = last?.StartsWith("Left", StringComparison.Ordinal) == true ? "LeftDigits" : "RightDigits";
            else if (!source.humanMotion)
                l.target = targets.Contains(last) ? last : targets.FirstOrDefault(t => t.EndsWith("/RightHand", StringComparison.Ordinal)) ?? targets[0];
            else if (mode == "offset" && HoMotionTargets.IsDigits(last)) l.target = last.Replace("Digits", "Wrist");
            else if (targets.Contains(last)) l.target = last;
            else l.target = targets.Contains("Head") ? "Head" : targets[0];

            float length = Mathf.Min(Duration, mode == "heal" ? .24f : mode == "hand" ? 2 : 1);
            l.start = Mathf.Clamp(time - length * .5f, 0, Duration - length);
            l.end = Mathf.Min(l.start + length, Duration);
            l.fade = Mathf.Min(.18f, length / 4);
            if (mode == "smooth") l.strength = .65f;
            Seed(l);
            plan.layers = plan.layers.Append(l).ToArray();
            layerIndex = plan.layers.Length - 1;
            keyIndex = l.keys.Length / 2;
            Stop();
            if (l.UsesKeys) At(Mathf.Lerp(l.start, l.end, l.keys[keyIndex].u));
            else At((l.start + l.end) * .5f);
            if (l.mode == "hand") cameraField.index = l.target == "RightDigits" ? 3 : 4;
            Commit(true);
        }

        void Seed(HoMotionLayer l)
        {
            if (l.mode == "hand")
                l.keys = new[] { new HoMotionKey(0, HoMotionHands.Preset("soft")),
                    new HoMotionKey(.5f, HoMotionHands.Preset("open")), new HoMotionKey(1, HoMotionHands.Preset("soft")) };
            else if (l.mode == "pose")
                l.keys = new[] { new HoMotionKey(Mathf.InverseLerp(l.start, l.end, time), HoMotionEdit.Capture(source, l.target, time)) };
            else if (l.mode == "offset")
            {
                int n = HoMotionControls.Width(l);
                var delta = new float[n];
                delta[0] = HoMotionTargets.IsBone(l.target) ? 5 : -.085f;
                l.keys = new[] { new HoMotionKey(0, new float[n]), new HoMotionKey(.5f, delta), new HoMotionKey(1, new float[n]) };
            }
        }

        void DrawDetails()
        {
            details.Clear();
            var l = Layer;
            if (l == null || !source || targets.Length == 0) return;
            var label = Add(details, new TextField("图层名") { value = l.name ?? "", isDelayed = true }, "range");
            label.RegisterValueChangedCallback(e => { l.name = e.newValue; Commit(true); });
            var options = targets.Where(t => (l.mode != "hand" && l.mode != "limit") || HoMotionTargets.IsDigits(t)).ToList();
            if (options.Count == 0)
            {
                Add(details, new Label("当前片段没有兼容通道。请停用这一层，或换回具有手指肌肉的 Humanoid。"), "hints");
                return;
            }
            var names = options.Select(t => HoMotionTargets.IsBone(t) ? t.Substring(5) : LabelOf(t)).ToList();
            var target = Add(details, new DropdownField("目标", names, Math.Max(0, options.IndexOf(l.target))), "range");
            if (!options.Contains(l.target)) target.SetValueWithoutNotify("请重选目标");
            target.tooltip = l.target + "   ·   切换维数会重建本层控制键";
            target.RegisterValueChangedCallback(_ => Try(() =>
            {
                if (target.index < 0 || target.index >= options.Count) return;
                var prior = l.target;
                l.target = options[target.index];
                l.useCandidate = false;
                if (l.mode == "pose" || (l.UsesKeys && HoMotionTargets.IsBone(prior) != HoMotionTargets.IsBone(l.target)) || (l.UsesKeys && (l.keys == null || l.keys.Length == 0 ||
                    l.keys[0].values.Length != HoMotionControls.Width(l)))) Seed(l);
                if (l.target != prior && HoMotionTargets.IsDigits(l.target)) cameraField.index = l.target == "RightDigits" ? 3 : 4;
                Commit(true);
            }));

            var range = Row(details, "pad");
            void TimeField(string title, float initial, Action<float> set)
            {
                var inputTime = Add(range, new FloatField(title) { value = initial, isDelayed = true, formatString = "0.###" }, "range grow");
                inputTime.RegisterValueChangedCallback(e =>
                {
                    if (!float.IsFinite(e.newValue)) { inputTime.SetValueWithoutNotify(initial); return; }
                    set(Mathf.Clamp(e.newValue, 0, Duration));
                    Commit(true);
                });
                ButtonIn(range, "取帧", () => { set(time); Commit(true); }).tooltip = "采用当前播放时间";
            }
            TimeField("起点 s", l.start, t => l.start = t);
            TimeField("终点 s", l.end, t => l.end = t);
            Control(details, "强度", l.strength, 0, 1, v => l.strength = v);
            if (l.mode != "heal") Control(details, "淡化 s", l.fade, 0, Mathf.Max(0, (l.end - l.start) / 2), v => l.fade = v);
            if (l.mode == "smooth")
            {
                var radius = Add(details, new SliderInt("半径 F", 1, 30) { value = l.radius, showInputField = true }, "wide");
                radius.RegisterValueChangedCallback(e => { l.radius = e.newValue; Commit(); });
                Add(details, new Label("只对该层选中的通道做对称平滑。快速起落时先试 1–2 帧。"), "hints");
            }
            if (l.mode == "heal")
            {
                Add(details, new Label("用两侧可信帧做端点。强度 1 时替换中间坏帧。若还知道一个手型或姿态，可把播放头移到那里，再转成三键取姿层。"), "hints");
                ButtonIn(details, "保留两端，在当前帧加一键", () =>
                {
                    plan.layers[layerIndex] = HoMotionEdit.PinRepair(source, plan, layerIndex, time);
                    Stop();
                    keyIndex = 1;
                    Commit(true);
                }).tooltip = "这会把补帧层改为取姿层，选中中间键。接着可点预设、取原姿或借姿。Ctrl+Z 恢复。";
            }
            if (l.mode == "limit") Add(details, new Label("将所选手指肌肉值限制到 −1 … 1。先看叠加对照，原动作也可能有意超出范围。"), "hints");
            if (l.UsesKeys) DrawKeys(l);
        }

        void Control(VisualElement parent, string name, float value, float low, float high, Action<float> set)
        {
            var slider = Add(parent, new Slider(name, low, high) { value = value, showInputField = true }, "wide");
            slider.RegisterValueChangedCallback(e => { set(e.newValue); Commit(); });
        }
    }
}
