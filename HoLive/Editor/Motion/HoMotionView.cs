using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HoLive.Motion
{
    internal sealed class HoMotionDrag : PointerManipulator
    {
        readonly Action<Vector2, Vector2> move;
        readonly Action<float> zoom;
        int id = -1;
        Vector2 previous;

        public HoMotionDrag(Action<Vector2, Vector2> move, Action<float> zoom = null)
        {
            this.move = move;
            this.zoom = zoom;
        }

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(Down);
            target.RegisterCallback<PointerMoveEvent>(Move);
            target.RegisterCallback<PointerUpEvent>(Up);
            target.RegisterCallback<PointerCaptureOutEvent>(Out);
            if (zoom != null) target.RegisterCallback<WheelEvent>(Wheel);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(Down);
            target.UnregisterCallback<PointerMoveEvent>(Move);
            target.UnregisterCallback<PointerUpEvent>(Up);
            target.UnregisterCallback<PointerCaptureOutEvent>(Out);
            if (zoom != null) target.UnregisterCallback<WheelEvent>(Wheel);
        }

        void Down(PointerDownEvent e)
        {
            if (id >= 0 || e.button != 0) return;
            id = e.pointerId;
            target.CapturePointer(id);
            previous = e.localPosition;
            move(previous, Vector2.zero);
            e.StopPropagation();
        }

        void Move(PointerMoveEvent e)
        {
            if (id != e.pointerId) return;
            Vector2 p = e.localPosition;
            move(p, p - previous);
            previous = p;
        }

        void Up(PointerUpEvent e)
        {
            if (id != e.pointerId) return;
            target.ReleasePointer(id);
            id = -1;
        }

        void Out(PointerCaptureOutEvent e) => id = -1;
        void Wheel(WheelEvent e) { zoom(e.delta.y); e.StopPropagation(); }
    }

    internal sealed class HoMotionView : IDisposable
    {
        readonly VisualElement viewport, skeleton;
        readonly Image image;
        readonly Label empty;
        HoMotionRig rig;
        HoMotionSkin skin;
        Vector3[] basePose, editedPose;
        float yaw, pitch, zoom = 1, modelHeight;
        Vector3 center;
        Quaternion orbit;
        float height;
        bool showGhost, showSkin;
        public bool Available => skin?.Available == true;
        public Dictionary<string, bool> Groups => skin?.Groups;

        public HoMotionView(VisualElement root, Action refresh)
        {
            empty = root.Q<Label>("empty");
            image = root.Q<Image>("skin");
            image.scaleMode = ScaleMode.StretchToFill;
            viewport = root.Q("viewport");
            skeleton = root.Q("skeleton");
            skeleton.generateVisualContent += Bones;
            root.Q("grid").generateVisualContent += Grid;
            viewport.RegisterCallback<GeometryChangedEvent>(_ => refresh());
            viewport.AddManipulator(new HoMotionDrag((_, d) =>
            {
                yaw += .5f * d.x;
                pitch = Mathf.Clamp(pitch - .5f * d.y, -89, 89);
                refresh();
            }, y =>
            {
                zoom = Mathf.Clamp(zoom * Mathf.Exp(.06f * y), .18f, 5);
                refresh();
            }));
        }

        public void SetOrbit(float horizontal, float vertical, float scale = 1)
        {
            yaw = horizontal;
            pitch = Mathf.Clamp(vertical, -89, 89);
            zoom = Mathf.Clamp(scale, .18f, 5);
        }

        public void Reset() => SetOrbit(0, 0);

        public void Load(GameObject model, AnimationClip clip, Shader shader)
        {
            Dispose();
            if (!clip || !model)
            {
                empty.text = !clip ? "在上方放入 FBX 或 AnimationClip" : "指定预览角色，可使用原始 FBX 或带 Avatar 的角色。";
                return;
            }
            try
            {
                rig = new HoMotionRig(model, clip);
                skin = new HoMotionSkin(rig, shader);
                basePose = new Vector3[rig.Joints.Length];
                editedPose = new Vector3[basePose.Length];
                var bounds = new Bounds(rig.Joints[0].position, Vector3.zero);
                foreach (var tr in rig.Joints) bounds.Encapsulate(tr.position);
                modelHeight = Mathf.Max(.01f, bounds.size.y, bounds.size.x * .7f);
                empty.text = "";
            }
            catch (Exception ex)
            {
                Dispose();
                empty.text = ex.Message;
            }
        }

        public void Draw(AnimationClip a, AnimationClip b, float time, string target, int focus, bool mesh, bool ghost)
        {
            Vector2 size = viewport.contentRect.size;
            if (rig == null || !a || !(size.x > 1 && size.y > 1)) return;
            showSkin = mesh && Available;
            showGhost = ghost && b && a != b;
            void Read(AnimationClip clip, Vector3[] pose)
            {
                rig.Sample(clip, time);
                for (int i = 0; i < pose.Length; i++) pose[i] = rig.Joints[i].position;
            }
            if (showGhost) Read(a, basePose);
            Read(b ? b : a, editedPose);

            var bounds = new Bounds(editedPose[0], Vector3.zero);
            foreach (var p in editedPose) bounds.Encapsulate(p);
            center = bounds.center + Vector3.up * modelHeight * .056f;
            height = modelHeight * 1.3f;
            orbit = Quaternion.Euler(pitch, yaw, 0);
            if (rig.Human)
            {
                var head = rig.Body[HumanBodyBones.Head].position;
                Vector3 hip = rig.Body[HumanBodyBones.Hips].position;
                if (focus == 1)
                {
                    center = Vector3.Lerp(hip, head, .72f);
                    height = modelHeight * .71f;
                }
                if (focus == 2)
                {
                    center = head + Vector3.up * modelHeight * .07f;
                    height = modelHeight * .4f;
                }
                if (focus == 3 || focus == 4)
                {
                    bool right = focus == 3;
                    var wrist = rig.Body[right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand];
                    center = wrist.position;
                    height = modelHeight * .26f;
                    if (rig.Body.TryGetValue(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal, out var finger))
                    {
                        center = Vector3.Lerp(wrist.position, finger.position, .92f);
                        height = Mathf.Max(.0001f, (wrist.position - finger.position).magnitude * 4.4f);
                    }
                }
            }
            else if (focus != 0 && HoMotionTargets.IsBone(target))
            {
                var bone = rig.Root.Find(target.Substring(HoMotionTargets.Bone.Length));
                if (bone) { center = bone.position; height = modelHeight * .32f; }
            }
            height *= zoom * Mathf.Max(1, size.y / size.x);
            image.image = showSkin ? skin.Draw(center, orbit, height, size) : null;
            skeleton.MarkDirtyRepaint();
        }

        static void Grid(MeshGenerationContext ctx)
        {
            var r = ctx.visualElement.contentRect;
            var p = ctx.painter2D;
            p.strokeColor = new Color(.43f, .53f, .67f, .115f);
            p.lineWidth = 1;
            p.BeginPath();
            for (float x = r.center.x % 42; x < r.width; x += 42) { p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, r.height)); }
            for (float y = r.center.y % 42; y < r.height; y += 42) { p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(r.width, y)); }
            p.Stroke();
        }

        void Bones(MeshGenerationContext ctx)
        {
            if (rig == null || height <= 0) return;
            var r = skeleton.contentRect;
            var painter = ctx.painter2D;
            var inverse = Quaternion.Inverse(orbit);
            Vector2 Point(Vector3 point)
            {
                var v = inverse * (point - center);
                return r.center - new Vector2(v.x, v.y) * (r.height / height);
            }
            void Lines(Vector3[] positions, Color color, float width)
            {
                painter.strokeColor = color;
                painter.lineWidth = width;
                painter.lineCap = LineCap.Round;
                painter.BeginPath();
                for (int i = 0; i < positions.Length; i++)
                {
                    int parent = rig.Parents[i];
                    if (parent < 0) continue;
                    painter.MoveTo(Point(positions[parent]));
                    painter.LineTo(Point(positions[i]));
                }
                painter.Stroke();
            }
            if (showGhost) Lines(basePose, new Color(1, .65f, .27f, .87f), 2.5f);
            if (!showSkin || showGhost)
            {
                Lines(editedPose, new Color(.36f, .93f, .83f, .94f), showSkin ? 1.3f : 3);
                if (!showSkin)
                {
                    painter.fillColor = new Color(.85f, .98f, 1);
                    foreach (var v in editedPose)
                    {
                        painter.BeginPath();
                        painter.Arc(Point(v), 2.4f, Angle.Degrees(0), Angle.Degrees(360));
                        painter.Fill();
                    }
                }
            }
        }

        public void Dispose()
        {
            image.image = null;
            skin?.Dispose();
            rig?.Dispose();
            skin = null;
            rig = null;
            height = 0;
            skeleton.MarkDirtyRepaint();
        }
    }
}
