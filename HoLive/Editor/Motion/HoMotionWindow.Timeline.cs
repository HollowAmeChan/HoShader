using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace HoLive.Motion
{
    public sealed partial class HoMotionWindow
    {
        void Timeline()
        {
            ruler = rootVisualElement.Q("ruler");
            counter = Get<Label>("counter");
            seek = Get<Slider>("seek");
            timeField = Get<FloatField>("time");
            play = Click("play", () =>
            {
                if (playing) { Stop(); return; }
                if (!source) return;
                Range(out var a, out var b);
                if (time < a || time >= b - .0001f) At(a);
                lastTick = EditorApplication.timeSinceStartup;
                playing = true;
                play.text = "暂停";
            });
            Click("prev", () => Step(-1));
            Click("next", () => Step(1));
            var speeds = Get<DropdownField>("speed");
            speeds.choices = new List<string> { "0.25×", "0.5×", "1×", "1.5×" };
            speeds.index = 2;
            speeds.RegisterValueChangedCallback(_ => speed = new[] { .25f, .5f, 1, 1.5f }[speeds.index]);
            var looping = Get<Toggle>("loop");
            looping.value = loop;
            looping.RegisterValueChangedCallback(e => { loop = e.newValue; ruler.MarkDirtyRepaint(); });
            timeField.RegisterValueChangedCallback(e => { Stop(); At(e.newValue); });
            seek.RegisterValueChangedCallback(e => { Stop(); At(e.newValue); });
            Get<Label>("timeIn").text = "0";
            seek.tooltip = "整段动画";
            ruler.tooltip = "当前编辑层和相邻帧。拖动定位，浅黄色圆点为手动关键帧。";
            ruler.generateVisualContent += DrawRuler;
            ruler.AddManipulator(new HoMotionDrag((p, _) =>
            {
                Stop();
                Visible(out var start, out var end);
                float w = Mathf.Max(1, ruler.contentRect.width);
                float t = Mathf.Lerp(start, end, p.x / w);
                var l = Layer;
                if (l != null && l.UsesKeys && l.keys != null)
                {
                    for (int j = 0; j < l.keys.Length; j++)
                    {
                        float k = Mathf.Lerp(l.start, l.end, l.keys[j].u);
                        if (Mathf.Abs(k - t) * w < 5 * (end - start))
                        {
                            if (keyIndex != j) { keyIndex = j; DrawDetails(); }
                            At(k);
                            return;
                        }
                    }
                }
                At(t);
            }));
        }

        void Stop()
        {
            playing = false;
            if (play != null) play.text = "播放";
        }

        void Step(int offset)
        {
            Stop();
            At((Mathf.Round(time * Rate) + offset) / Rate);
        }

        void At(float seconds)
        {
            time = Mathf.Clamp(float.IsFinite(seconds) ? seconds : 0, 0, Duration);
            if (timeField == null) return;
            timeField.SetValueWithoutNotify(time);
            counter.text = $"秒   {Mathf.RoundToInt(time * Rate)} F";
            seek.SetValueWithoutNotify(time);
            ruler.MarkDirtyRepaint();
            redraw = true;
        }

        void Advance()
        {
            double tick = EditorApplication.timeSinceStartup;
            float next = time + (float)(tick - lastTick) * speed;
            lastTick = tick;
            Range(out var a, out var b);
            if (next >= b)
            {
                if (loop && b > a) next = a + Mathf.Repeat(next - a, b - a);
                else { Stop(); next = b; }
            }
            At(Mathf.Clamp(next, a, b));
        }

        bool HasRange => Layer != null && Layer.start >= 0 && Layer.end <= Duration && Layer.start < Layer.end;

        void Range(out float a, out float b)
        {
            bool trim = loop && HasRange;
            a = trim ? Layer.start : 0;
            b = trim ? Layer.end : Duration;
        }

        void Visible(out float start, out float end)
        {
            start = 0;
            end = Duration;
            if (!HasRange) return;
            float extra = Mathf.Max(2 / Rate, (Layer.end - Layer.start) * .15f);
            start = Mathf.Max(0, Layer.start - extra);
            end = Mathf.Min(Duration, Layer.end + extra);
        }

        void DrawRuler(MeshGenerationContext ctx)
        {
            if (!source) return;
            var p = ctx.painter2D;
            var r = ruler.contentRect;
            Visible(out float start, out float end);
            float X(float t) => Mathf.InverseLerp(start, end, t) * r.width;
            void Line(float x, float y, float xx, float yy, Color color, float width)
            {
                p.lineWidth = width;
                p.strokeColor = color;
                p.BeginPath();
                p.MoveTo(new Vector2(x, y));
                p.LineTo(new Vector2(xx, yy));
                p.Stroke();
            }
            int stride = Mathf.Max(1, Mathf.CeilToInt((end - start) * Rate * 5 / Mathf.Max(1, r.width)));
            for (int i = Mathf.CeilToInt(start * Rate / stride); i * stride / Rate <= end; i++)
            {
                float x = X(i * stride / Rate);
                Line(x, 0, x, i % 5 == 0 ? 11 : 6, new Color(.45f, .55f, .66f, .7f), 1);
            }
            var l = Layer;
            if (HasRange)
            {
                var accent = l.muted ? Color.gray : new Color(.42f, .90f, .79f);
                float x = X(l.start), y = X(l.end);
                Line(x, 33, y, 33, new Color(accent.r, accent.g, accent.b, .15f), 32);
                float blend = l.mode == "heal" ? 0 : Mathf.Clamp(l.fade, 0, (l.end - l.start) / 2);
                float high = 48 - Mathf.Clamp01(l.strength) * 29;
                float a = X(l.start + blend), b = X(l.end - blend);
                Line(x, 48, a, high, accent, 1.5f);
                Line(a, high, b, high, accent, 1.5f);
                Line(b, high, y, 48, accent, 1.5f);
                if (l.UsesKeys && l.keys != null)
                    for (int j = 0; j < l.keys.Length; j++)
                    {
                        var key = l.keys[j];
                        if (key == null) continue;
                        p.fillColor = j == keyIndex ? Color.white : new Color(1, .78f, .42f);
                        p.BeginPath();
                        p.Arc(new Vector2(X(Mathf.Lerp(l.start, l.end, key.u)), 34),
                            j == keyIndex ? 5 : 3.5f, Angle.Degrees(0), Angle.Degrees(360));
                        p.Fill();
                    }
            }
            if (time >= start && time <= end) Line(X(time), 0, X(time), r.height, new Color(1, .63f, .52f), 2);
        }
    }
}
