using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HoLive.Motion;
using Object = UnityEngine.Object;

// Copy under a host project's Editor directory. No external model or permanent assets are required.
public static class HoMotionChecks
{
    static void Need(bool yes, string message)
    {
        if (!yes) throw new Exception("HoLive Motion check failed: " + message);
    }

    static void Invalid(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new Exception("Invalid motion edit was accepted.");
    }

    static EditorCurveBinding Rotation(char axis) =>
        EditorCurveBinding.FloatCurve("Root/Wrist", typeof(Transform), "m_LocalRotation." + axis);

    static void Generic()
    {
        var src = new AnimationClip { frameRate = 30 };
        AnimationClip next = null;
        try
        {
            foreach (char axis in "xyzw")
                AnimationUtility.SetEditorCurve(src, Rotation(axis), AnimationCurve.Constant(0, 3, axis == 'w' ? 1 : 0));
            var face = EditorCurveBinding.FloatCurve("Face", typeof(SkinnedMeshRenderer), "blendShape.Smile");
            AnimationUtility.SetEditorCurve(src, face, AnimationCurve.Linear(0, 2, 3, 99));
            AnimationUtility.SetAnimationEvents(src, new[] { new AnimationEvent { time = 1.2f, functionName = "Beat" } });
            var l = new HoMotionLayer { target = "bone:Root/Wrist", start = .5f, end = 2.5f,
                keys = new[] { new HoMotionKey(.5f, 0, 15, 0) } };
            var plan = HoMotionPlan.Parse(new HoMotionPlan { layers = new[] { l } }.Json());
            next = HoMotionEdit.Bake(src, plan, out var edited);
            Need(edited.Length == 4 && next.frameRate == src.frameRate && src.length == next.length, "generic tracks");
            Need(AnimationUtility.GetAnimationEvents(next).Single().functionName == "Beat", "event");
            Need(AnimationUtility.GetEditorCurve(next, face).keys.SequenceEqual(AnimationUtility.GetEditorCurve(src, face).keys), "face");
            for (int i = 0; i <= 90; i++)
            {
                float t = i / 30f;
                float[] values = HoMotionEdit.Capture(next, l.target, t);
                var q = new Quaternion(values[0], values[1], values[2], values[3]);
                if (i == 45) Need(Quaternion.Angle(q, Quaternion.Euler(0, 15, 0)) < .05f, "local wrist");
                if (i <= 15 || i >= 75) Need(Quaternion.Angle(q, Quaternion.identity) < .05f, "outside selection");
            }
            Need(AnimationUtility.GetEditorCurve(src, Rotation('y')).Evaluate(1.5f) == 0, "input mutation");
            var shortClip = HoMotionEdit.Excerpt(next, .5f, 2.5f);
            try
            {
                Need(shortClip.length == 2 && shortClip.frameRate == 30, "excerpt clock");
                Need(Mathf.Abs(AnimationUtility.GetAnimationEvents(shortClip).Single().time - .7f) < 1e-6f, "excerpt event");
                Need(Mathf.Abs(AnimationUtility.GetAnimationEvents(next).Single().time - 1.2f) < 1e-6f, "source event");
                Need(Mathf.Abs(AnimationUtility.GetEditorCurve(shortClip, face).Evaluate(.4f) -
                    AnimationUtility.GetEditorCurve(next, face).Evaluate(.9f)) < .0001f, "excerpt value");
            }
            finally { Object.DestroyImmediate(shortClip); }
            var borrowed = HoMotionEdit.Borrow(next, l.target, 2, 1, 5);
            Need(borrowed.Length == 7 && borrowed[0].u == 0 && borrowed[6].u == 1, "reversed borrowed timing");
            Need(Mathf.Abs(borrowed[3].values[1] - Mathf.Sin(7.5f * Mathf.Deg2Rad)) < .0001f, "borrowed wrist quaternion");
            Invalid(() => HoMotionEdit.Borrow(next, l.target, 0, 1, 0));
            Invalid(() => HoMotionEdit.Borrow(next, "LeftDigits", 0, 1));
            Invalid(() => HoMotionEdit.Borrow(next, l.target, .4f, .4f));
            l.target = "bone:Root/Missing";
            Invalid(() => HoMotionEdit.Bake(src, new HoMotionPlan { layers = new[] { l } }));
            Invalid(() => HoMotionBatch.Save(next, "Assets/../Invalid.anim"));
        }
        finally { Object.DestroyImmediate(next); Object.DestroyImmediate(src); }
    }

    static void Human()
    {
        var src = new AnimationClip { frameRate = 60 };
        AnimationClip next = null;
        try
        {
            var b = EditorCurveBinding.FloatCurve("", typeof(Animator), "Head Nod Down-Up");
            var a = new Keyframe(0, -.3f, .2f, .55f, .15f, .16f) { weightedMode = WeightedMode.Both };
            var z = new Keyframe(3, .2f, .4f, .2f, .56f, .14f) { weightedMode = WeightedMode.Both };
            AnimationUtility.SetEditorCurve(src, b, new AnimationCurve(a, z));
            Need(src.humanMotion, "humanoid fixture");
            var l = new HoMotionLayer { target = b.propertyName, start = .357f, end = 2.104f,
                keys = new[] { new HoMotionKey(.4f, .1f) } };
            var hand = new HoMotionLayer { mode = "hand", target = "LeftDigits", start = .25f, end = 2.75f,
                keys = new[] { new HoMotionKey(0, HoMotionHands.Preset("soft")), new HoMotionKey(.5f, HoMotionHands.Preset("peace")),
                    new HoMotionKey(1, HoMotionHands.Preset("fist")) } };
            var plan = new HoMotionPlan { layers = new[] { l, hand } };
            next = HoMotionEdit.Bake(src, plan, out var edited);
            Need(edited.Length == 21, "finger binding count");
            var left = HoMotionEdit.Capture(next, hand.target, 1.5f);
            Need(left[4] > .6f && left[8] > .6f && left[12] < -.5f, "hand pose");
            var borrowed = HoMotionEdit.Borrow(next, "LeftDigits", 1, 2.01f, 6);
            Need(borrowed.Length == 12 && borrowed[5].values.SequenceEqual(left), "borrowed partial interval");
            Need(borrowed.Last().u == 1, "borrowed last pose");
            Invalid(() => HoMotionEdit.Borrow(src, "RightDigits", .5f, 1));
            var repair = new HoMotionLayer { mode = "heal", target = "LeftDigits", start = .5f, end = 2.5f, strength = .9f };
            var original = new HoMotionPlan { layers = new[] { hand, repair } };
            Invalid(() => HoMotionEdit.PinRepair(src, original, 1, .5f));
            var pinned = HoMotionEdit.PinRepair(src, original, 1, 1.5f);
            Need(pinned.mode == "pose" && pinned.fade == 0 && pinned.strength == .9f && pinned.keys.Length == 3, "convert repair");
            Need(pinned.keys[0].values.SequenceEqual(HoMotionEdit.Capture(next, repair.target, .5f)), "previous layer input");
            Need(pinned.keys[2].values.SequenceEqual(HoMotionEdit.Capture(next, repair.target, 2.5f)), "preserved end");
            Need(original.layers[1].mode == "heal", "original plan mutation");
            var old = AnimationUtility.GetEditorCurve(src, b);
            var changed = AnimationUtility.GetEditorCurve(next, b);
            float max = 0;
            for (int i = 0; i < 1000; i++)
            {
                float t = i * .003f;
                if (t < l.start || t > l.end) max = Mathf.Max(max, Mathf.Abs(old.Evaluate(t) - changed.Evaluate(t)));
            }
            Debug.Log("HoLive Motion weighted outside max " + max);
            Need(max < .0002f && Mathf.Abs(old.Evaluate(1) + .1f - changed.Evaluate(1)) < .0002f, "weighted split");
            hand.keys[1].u = 1;
            Invalid(() => HoMotionEdit.Bake(src, plan));
            hand.keys[1].u = .5f;
            hand.useCandidate = true;
            Invalid(() => HoMotionEdit.Bake(src, plan));
            hand.muted = true;
            l.strength = float.NaN;
            Invalid(() => HoMotionEdit.Bake(src, plan));
            l.strength = 1;
            l.end = 100;
            Invalid(() => HoMotionEdit.Bake(src, plan));
            l.end = 2;
            l.target = "RootT.x";
            Invalid(() => HoMotionEdit.Bake(src, plan));
        }
        finally { Object.DestroyImmediate(next); Object.DestroyImmediate(src); }
    }

    static void Documents()
    {
        Invalid(() => HoMotionPlan.Parse("{\"layers\":[]}"));
        Invalid(() => HoMotionPlan.Parse("{\"version\":1,\"layers\":[null]}"));
        Invalid(() => HoMotionPlan.Parse("{\"version\":1,\"layers\":[{\"mode\":\"hand\",\"target\":\"RightDigits\",\"start\":0,\"end\":2,\"keys\":[{\"u\":0,\"values\":[1]}]}]}"));
        var a = new HoMotionKey(0, 0, 0);
        var b = new HoMotionKey(1, .4f, .1f);
        var layer = new HoMotionLayer
        {
            name = "Wrist", mode = "offset", target = "RightWrist", keys = new[] { a, b },
            useCandidate = true, candidate = new HoMotionCandidate
            {
                solver = "test", mode = "offset", target = "RightWrist",
                anchors = new[] { a, b }, samples = new[] { a, new HoMotionKey(.5f, .1f, .1f), b }
            }
        };
        var plan = new HoMotionPlan { layers = new[] { layer } };
        var restored = HoMotionPlan.Parse(plan.Json()).layers[0];
        Need(restored.candidate.Matches(restored), "valid candidate");
        restored.keys[1].values[0] = .1f;
        Need(!restored.candidate.Matches(restored), "stale candidate");
        layer.candidate.samples[2] = new HoMotionKey(1, .25f, .1f);
        Invalid(() => HoMotionPlan.Parse(plan.Json()));
        layer.useCandidate = false;
        Need(!HoMotionPlan.Parse(plan.Json()).layers[0].useCandidate, "retained manual fallback");
    }

    static void ContactBinding()
    {
        var src = new AnimationClip { frameRate = 30 };
        var model = new GameObject("Actor");
        string file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".hotake");
        AnimationClip output = null;
        try
        {
            var upper = new GameObject("Root").transform;
            upper.SetParent(model.transform, false);
            var end = new GameObject("Wrist").transform;
            end.SetParent(upper, false);
            end.localPosition = new Vector3(.28f, .017f, .02f);
            foreach (char axis in "xyzw")
                AnimationUtility.SetEditorCurve(src, Rotation(axis),
                    AnimationCurve.Constant(0, 1, axis == 'w' ? 1 : 0));
            HoMotionTake.Write(src, model, file);
            output = HoMotionContactClip.Bake(src, model, file);
            var e = HoMotionContactClip.Measure(src, model, file, output);
            Need(e.mm < .01f && e.degrees < .01f, "replay on the original arm");
            end.localPosition *= .88f;
            bool rejected = false;
            try { HoMotionContactClip.Measure(src, model, file, output); }
            catch (System.IO.InvalidDataException ex) { rejected = ex.Message.Contains("Rest pose mismatch"); }
            Need(rejected, "wrong length on identically named wrist");
        }
        finally
        {
            if (output) Object.DestroyImmediate(output);
            Object.DestroyImmediate(model);
            Object.DestroyImmediate(src);
            if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
        }
    }

    static void DenseClip()
    {
        const int first = 2394, last = 2688;
        var source = new AnimationClip { frameRate = 30 };
        AnimationClip part = null;
        try
        {
            var keys = Enumerable.Range(0,last+7).Select(i =>
                new Keyframe(i*(1f/30), Mathf.Sin(i*.35f), i*.003f, -i*.004f)).ToArray();
            var axis = EditorCurveBinding.FloatCurve("Root",typeof(Transform),"m_LocalPosition.x");
            AnimationUtility.SetEditorCurve(source,axis,new AnimationCurve(keys));
            part = HoMotionEdit.Excerpt(source,first/30f,last/30f);
            var cropped = AnimationUtility.GetEditorCurve(part,axis).keys;
            var original = AnimationUtility.GetEditorCurve(source,axis).keys;
            Need(cropped.Length == last-first+1, "inclusive long crop");
            for (int j=0; j<cropped.Length; j++)
            {
                var a = original[first+j];
                var b = cropped[j];
                Need(Mathf.Abs(b.time-j/30f)<1e-6f && a.value==b.value &&
                     a.inTangent==b.inTangent && a.outTangent==b.outTangent, "preserve original sample " + j);
            }
        }
        finally
        {
            if (part) Object.DestroyImmediate(part);
            Object.DestroyImmediate(source);
        }
    }

    public static void Run()
    {
        ContactBinding();
        DenseClip();
        Documents();
        Invalid(() => HoMotionPlan.Parse("{\"version\":99,\"layers\":[]}"));
        Generic();
        Human();
        Debug.Log("HoLive Motion checks OK");
    }
}
