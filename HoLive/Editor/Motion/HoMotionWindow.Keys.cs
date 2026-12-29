using System;
using System.Linq;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace HoLive.Motion
{
    public sealed partial class HoMotionWindow
    {
        Toggle candidateSwitch;
        AnimationClip referenceClip;
        float referenceTime, referenceEnd = -1;
        int referenceStride = 2;

        void DrawKeys(HoMotionLayer l)
        {
            if (l.keys == null || l.keys.Length == 0)
            {
                ButtonIn(details, "重建控制键", () => { Seed(l); Commit(true); });
                return;
            }
            var heading = Row(details, "group");
            Add(heading, new Label("关键帧"), "heading grow");
            ButtonIn(heading, "在此 K 帧", () => Insert(l, false)).tooltip = "保留此刻的插值，插入控制键";
            if (l.mode == "pose") ButtonIn(heading, "取原姿", () => Insert(l, true)).tooltip = "把原片此刻的姿态记为绝对键";
            ButtonIn(heading, "删键", () =>
            {
                l.keys = l.keys.Where((_, i) => i != keyIndex).ToArray();
                l.useCandidate = false;
                Commit(true);
            }, "compact remove").SetEnabled(l.keys.Length > 1);

            keyIndex = Mathf.Clamp(keyIndex, 0, l.keys.Length - 1);
            var key = l.keys[keyIndex];
            var strip = Row(details, "wrap keys");
            int first = Mathf.Clamp(keyIndex - 5, 0, Mathf.Max(0, l.keys.Length - 12));
            for (int i = first; i < Mathf.Min(l.keys.Length, first + 12); i++)
            {
                int j = i;
                var t = Mathf.Lerp(l.start, l.end, l.keys[i].u);
                var chip = ButtonIn(strip, $"{Mathf.RoundToInt(t * Rate)} F", () =>
                {
                    Stop();
                    keyIndex = j;
                    At(t);
                    DrawDetails();
                });
                chip.EnableInClassList("chosen", i == keyIndex);
                chip.tooltip = $"第 {i + 1} 键  ·  {t:0.###} 秒";
            }

            var placement = Row(details);
            float seconds = Mathf.Lerp(l.start, l.end, key.u);
            var clock = Add(placement, new FloatField("键位 s")
                { isDelayed = true, formatString = "0.###", value = seconds }, "range grow");
            clock.RegisterValueChangedCallback(e => Try(() => MoveKey(l, key, e.newValue)));
            ButtonIn(placement, "移至当前帧", () => MoveKey(l, key, time));
            ButtonIn(placement, "定位", () => { Stop(); At(seconds); });
            if (l.mode == "hand" || l.mode == "pose" && HoMotionTargets.IsDigits(l.target))
            {
                var presets = Row(details, "wrap pad");
                foreach (var item in Gestures)
                    ButtonIn(presets, item.Value, () =>
                    {
                        var shape = HoMotionHands.Preset(item.Key);
                        key.values = l.mode == "hand" ? shape : HoMotionHands.Muscles(shape);
                        l.useCandidate = false;
                        Stop();
                        At(seconds);
                        Commit(true);
                    });
            }
            else
            {
                Add(details, new Label(HoMotionTargets.IsBone(l.target)
                    ? l.mode == "pose" ? "绝对局部四元数 XYZW，求值时归一化。" : "相对原姿态的局部欧拉角，单位为度。"
                    : l.mode == "pose" ? "绝对肌肉值，取原姿保留导入的原始范围。" : "相对于下方输入动画的肌肉增量。"), "hints");
            }
            if (l.mode == "pose") Reference(l, key);
            candidateSwitch = null;
            DrawCandidate(l);

            string[] channels = l.mode == "hand" ? new[] { "拇指", "食指", "中指", "无名指", "小指", "分指" } :
                HoMotionTargets.IsBone(l.target) ? new[] { "X", "Y", "Z", "W" } : HoMotionTargets.Channels(l.target);
            var region = Add(details, new VisualElement(), "group");
            for (int i = 0; i < key.values.Length; i++)
            {
                int j = i;
                string channel = channels[j];
                string title = ShortName(channel);
                float limit = HoMotionTargets.IsBone(l.target) && l.mode == "offset" ? 180 : 1;
                limit = Mathf.Max(limit, Mathf.Abs(key.values[j]));
                Control(region, title, key.values[j], l.mode == "hand" ? 0 : -limit, limit, value =>
                {
                    key.values[j] = value;
                    l.useCandidate = false;
                    if (candidateSwitch != null)
                    {
                        candidateSwitch.SetValueWithoutNotify(false);
                        candidateSwitch.SetEnabled(false);
                    }
                });
                region.ElementAt(region.childCount - 1).tooltip = channel;
            }
        }

        void Reference(HoMotionLayer layer, HoMotionKey key)
        {
            var box = Add(details, new Foldout { text = "从参考片取姿或借一段", value = false, viewDataKey = "HoMotion.Reference" }, "solve");
            var clipField = Add(box, new ObjectField("参考动画") {
                objectType = typeof(AnimationClip), allowSceneObjects = false, value = referenceClip
            }, "wide");
            float duration = referenceClip ? referenceClip.length : Duration;
            referenceTime = Mathf.Clamp(referenceTime, 0, duration);
            referenceEnd = Mathf.Clamp(referenceEnd < 0 ? referenceTime + layer.end - layer.start : referenceEnd, 0, duration);
            var slider = Add(box, new Slider("起点 s", 0, duration) {
                showInputField = true, value = referenceTime
            }, "wide");
            var end = new Slider("终点 s", 0, duration) { showInputField = true, value = referenceEnd };
            clipField.RegisterValueChangedCallback(e =>
            {
                referenceClip = e.newValue as AnimationClip;
                end.highValue = slider.highValue = referenceClip ? referenceClip.length : Duration;
                referenceTime = slider.value = 0;
                referenceEnd = end.value = Mathf.Min(Mathf.Max(0, layer.end - layer.start), end.highValue);
            });
            slider.RegisterValueChangedCallback(e => referenceTime = e.newValue);
            Add(box, new Label("留空时取当前原片。只复制所选通道的值，Generic 必须同路径、同静置轴。"), "hints");
            ButtonIn(box, "把起点姿态写入所选键", () =>
            {
                var clip = referenceClip ? referenceClip : source;
                if (clip.humanMotion != source.humanMotion)
                    throw new ArgumentException("参考片与目标片需同为 Humanoid 或同为 Generic。");
                key.values = HoMotionEdit.Capture(clip, layer.target, Mathf.Clamp(referenceTime, 0, clip.length));
                layer.useCandidate = false;
                Stop();
                At(Mathf.Lerp(layer.start, layer.end, key.u));
                Commit(true);
            });
            end.RegisterValueChangedCallback(e => referenceEnd = e.newValue);
            Add(box, end, "wide");
            var spacing = Add(box, new SliderInt("间隔 F", 1, 30) { showInputField = true, value = referenceStride }, "wide");
            spacing.RegisterValueChangedCallback(e => referenceStride = e.newValue);
            Add(box, new Label("把参考段的本组动作缩放到本层选区。终点早于起点时倒放。替换这一层的键，可撤销。"), "hints");
            ButtonIn(box, "借一段到本层", () => BorrowInto(layer));
        }

        void BorrowInto(HoMotionLayer layer)
        {
            var clip = referenceClip ? referenceClip : source;
            if (!HasRange || !clip || layer.mode != "pose" || clip.humanMotion != source.humanMotion ||
                !targets.Contains(layer.target))
                throw new ArgumentException("请检查取姿层、选区和两段动画的通道类型。");
            var keys = HoMotionEdit.Borrow(clip, layer.target, referenceTime, referenceEnd, referenceStride);
            Stop();
            layer.keys = keys;
            layer.candidate = null;
            layer.useCandidate = false;
            keyIndex = keys.Length / 2;
            At(Mathf.Lerp(layer.start, layer.end, keys[keyIndex].u));
            Commit(true);
        }

        static string ShortName(string channel)
        {
            string[] parts = channel.Split('.');
            if (parts.Length == 3)
            {
                int finger = Array.IndexOf(HoMotionTargets.Digits, parts[1]);
                if (finger >= 0)
                    return new[] { "拇", "食", "中", "无名", "小" }[finger] + "指 " +
                        (parts[2] == "Spread" ? "分" : parts[2].Substring(0, 1));
            }
            if (channel.Contains("Nod")) return "俯仰";
            if (channel.Contains("Tilt")) return "侧倾";
            if (channel.Contains("Twist") || channel.Contains("Turn")) return "转动";
            if (channel.Contains("Down-Up")) return "上下";
            if (channel.Contains("Front-Back")) return "前后";
            if (channel.Contains("Left-Right")) return "左右";
            if (channel.Contains("In-Out")) return "内外";
            if (channel.Contains("Stretch")) return "伸展";
            return channel.Length > 9 ? "数值" : channel;
        }

        void DrawCandidate(HoMotionLayer l)
        {
            bool enabled = l.candidate != null && l.candidate.Matches(l);
            bool supported = l.mode == "hand" || l.target == "RightWrist" || l.target == "LeftWrist" ||
                l.target == "Head" || l.target == "Neck";
            if (!enabled && !supported) return;
            var row = Row(details, "pad");
            if (enabled || l.useCandidate)
            {
                candidateSwitch = Add(row, new Toggle(enabled ? "使用 " + l.candidate.solver : "候选已过期")
                    { value = l.useCandidate }, "flag grow");
                candidateSwitch.RegisterValueChangedCallback(e => { l.useCandidate = e.newValue; Commit(); });
            }
            else Add(row, new Label("本地关键帧插值"), "subtle grow");
            if (supported)
            {
                var button = ButtonIn(row, running == null ? "Ajian 试算" : "计算中…", () => Solve(l));
                button.SetEnabled(running == null);
                button.tooltip = "选定本机 Ajian 项目和 Python 后，只为这一层生成可切换的候选。";
            }
        }

        void MoveKey(HoMotionLayer l, HoMotionKey key, float seconds)
        {
            if (!(seconds >= l.start && seconds <= l.end)) throw new ArgumentException("键位必须在选区内。");
            float u = Mathf.InverseLerp(l.start, l.end, seconds);
            if (l.keys.Any(k => k != key && Mathf.Abs(k.u - u) < .0001f))
                throw new ArgumentException("此时刻已有关键帧。");
            key.u = u;
            l.keys = l.keys.OrderBy(k => k.u).ToArray();
            keyIndex = Array.IndexOf(l.keys, key);
            l.useCandidate = false;
            Stop();
            At(seconds);
            Commit(true);
        }

        void Insert(HoMotionLayer l, bool capture)
        {
            if (time < l.start || time > l.end) throw new ArgumentException("请先在选区内定位。");
            Stop();
            float u = Mathf.InverseLerp(l.start, l.end, time);
            var found = l.keys.FirstOrDefault(k => Mathf.Abs(k.u - u) < .0001f);
            if (found != null && !capture) { keyIndex = Array.IndexOf(l.keys, found); DrawDetails(); return; }
            var sample = capture ? HoMotionEdit.Capture(source, l.target, time)
                : new HoMotionControls(l, l.useCandidate ? l.candidate.samples : l.keys).Evaluate(u);
            if (found == null)
            {
                found = new HoMotionKey(u, (float[])sample.Clone());
                l.keys = l.keys.Append(found).OrderBy(k => k.u).ToArray();
            }
            else found.values = sample;
            l.useCandidate = false;
            keyIndex = Array.IndexOf(l.keys, found);
            Commit(true);
        }
    }
}
