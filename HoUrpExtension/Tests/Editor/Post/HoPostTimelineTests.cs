using System;
using System.Collections.Generic;
using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Track = HoUrpExtension.PostProcessing.HoPostTimeline.Track;
using Clip = HoUrpExtension.PostProcessing.HoPostTimeline.Clip;

namespace HoUrpExtension.Tests
{
    public sealed class HoPostTimelineTests
    {
        HoPostLayer first, second;
        HoPostVolume volume;
        Camera a, b;

        [SetUp]
        public void SetUp()
        {
            volume = ScriptableObject.CreateInstance<HoPostVolume>();
            first = HoPostLayer.Create(HoPostEffect.Glow);
            first.intensity = .2f;
            second = first.Duplicate();
            volume.layers.Override(new List<HoPostLayer> { first, second });
            a = new GameObject("post A").AddComponent<Camera>();
            b = new GameObject("post B").AddComponent<Camera>();
            a.enabled = b.enabled = false;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(a.gameObject);
            Object.DestroyImmediate(b.gameObject);
            Object.DestroyImmediate(volume);
        }

        static Clip Key(string id, float value, int start = 0, int end = 120, int fadeIn = 0, int fadeOut = 0) =>
            new() { id = id, start = start, end = end, fadeIn = fadeIn, fadeOut = fadeOut, value = new[] { value } };

        Track Curve(string id, string field, params Clip[] clips) => new()
        {
            id = id, layerId = first.Id, effect = first.effect.ToString(), field = field, clips = clips
        };

        static HoPostTimeline Timeline(params Track[] tracks) => new() { tracks = tracks };

        Vector4 Read(HoPostPlan plan, string field, double frame)
        {
            Assert.IsTrue(plan.TryEvaluate(frame, first.Id, field, out var value));
            return value;
        }

        [Test]
        public void PostLightingKeepsIndependentIdsAndExposesModeSpecificParameters()
        {
            first = HoPostLayer.Create(HoPostEffect.PostLighting);
            second = first.Duplicate();
            volume.layers.Override(new List<HoPostLayer> { second, first });
            Assert.IsTrue(HoPostFields.ActiveInMode(first, "gradientWidth"));
            Assert.IsFalse(HoPostFields.ActiveInMode(first, "center"));
            second.parameters0.x = 1;
            Assert.IsFalse(HoPostFields.ActiveInMode(second, "angle"));
            Assert.IsTrue(HoPostFields.ActiveInMode(second, "center"));
            var angle = Curve("direction", "angle", Key("left", -30));
            var light = Curve("second", "brightness", Key("boost", 3));
            light.layerId = second.Id;
            var plan = Timeline(angle, light).Compile(volume);
            Assert.That(Read(plan, "angle", 1).x, Is.EqualTo(-30).Within(.001f));
            Assert.IsTrue(plan.TryEvaluate(1, second.Id, "brightness", out var brightness));
            Assert.That(brightness.x, Is.EqualTo(3));
            Assert.IsFalse(plan.TryEvaluate(1, first.Id, "brightness", out _));
            Assert.That(first.parameters1.x, Is.EqualTo(90));
            first.parameters0.x = 2;
            Assert.IsTrue(HoPostFields.ActiveInMode(first, "matcapFocus"));
            Assert.IsFalse(HoPostFields.ActiveInMode(first, "gradientWidth"));
        }

        [Test]
        public void AdvertisedDefaultsCanBeCompiledAndReadBackByName()
        {
            var layers = new List<HoPostLayer>();
            var tracks = new List<Track>();
            foreach (var info in HoPostCatalog.All)
            {
                if (!info.InBrowser) continue;
                var layer = HoPostLayer.Create(info.Effect);
                layers.Add(layer);
                var names = new HashSet<string>();
                foreach (var field in HoPostFields.For(layer))
                {
                    Assert.IsTrue(names.Add(field.name), info.Effect + "." + field.name);
                    var key = Key("default", 0);
                    var v = field.Read(layer);
                    key.value = new float[field.Size];
                    for (int j = 0; j < field.Size; ++j) key.value[j] = v[j];
                    tracks.Add(new Track { id = info.Effect + "." + field.name, layerId = layer.Id,
                        effect = info.Effect.ToString(), field = field.name, clips = new[] { key } });
                }
                if (info.Stage == HoPostStage.BeforeTransparents ||
                    info.Effect is HoPostEffect.CustomMaterial or HoPostEffect.SurfaceMaterial)
                    Assert.AreEqual(0, names.Count, info.Label);
                else
                    Assert.IsTrue(names.Contains("intensity"), info.Label);
            }
            volume.Enable.Override(true);
            volume.layers.Override(layers);
            var json = JsonUtility.ToJson(Timeline(tracks.ToArray()), true);
            var plan = HoPostTimeline.Parse(json).Compile(volume);
            foreach (var track in tracks)
            {
                Assert.IsTrue(plan.TryEvaluate(0, track.layerId, track.field, out var sample), track.id);
                var expected = track.clips[0].value;
                for (int j = 0; j < expected.Length; ++j)
                    Assert.That(sample[j], Is.EqualTo(expected[j]).Within(1e-5f), track.id);
            }
            var destination = Environment.GetEnvironmentVariable("HO_POST_INVENTORY_DIR");
            if (string.IsNullOrEmpty(destination)) return;
            System.IO.Directory.CreateDirectory(destination);
            System.IO.File.WriteAllText(System.IO.Path.Combine(destination, "inventory.json"), HoPostTimeline.Describe(volume));
            System.IO.File.WriteAllText(System.IO.Path.Combine(destination, "defaults.json"), json);
        }

        [Test]
        public void InventoryAndJsonUseStableIdsAndRequireVersionAndFrameRate()
        {
            string inventory = HoPostTimeline.Describe(volume);
            StringAssert.Contains(first.Id, inventory);
            StringAssert.Contains(second.Id, inventory);
            StringAssert.Contains("starAngle", inventory);
            StringAssert.DoesNotContain("parameters0", inventory);
            var curve = Curve("exposure", "gain", Key("intro", 2));
            var json = JsonUtility.ToJson(Timeline(curve));
            var plan = HoPostTimeline.Parse(json).Compile(volume);
            Assert.That(Read(plan, "gain", 2).x, Is.EqualTo(2));
            Assert.Throws<FormatException>(() => HoPostTimeline.Parse("  "));
            foreach (string name in new[] { "version", "fpsNum", "fpsDen", "tracks", "effect", "layerId", "field", "value" })
                Assert.Throws<FormatException>(() => HoPostTimeline.Parse(json.Replace("\"" + name + "\"", "\"bad\"")).Compile(volume), name);
        }

        [Test]
        public void ExplicitZeroWeightAndMissingWeightAreDistinctInJson()
        {
            const string json = @"{""version"":1,""fpsNum"":30,""fpsDen"":1,""tracks"":[{
                ""id"":""one"",""layerId"":""GLOW"",""effect"":""Glow"",""field"":""intensity"",""clips"":[
                {""id"":""zero"",""start"":0,""end"":10,""weight"":0,""value"":[1]},
                {""id"":""full"",""start"":10,""end"":20,""value"":[1]},
                {""id"":""half"",""start"":20,""end"":30,""weight"":0.5,""value"":[1]}]}]}";
            var timeline = HoPostTimeline.Parse(json.Replace("GLOW", first.Id));
            var plan = timeline.Compile(volume);
            Assert.AreEqual(.2f, Read(plan, "intensity", 1).x);
            Assert.AreEqual(1, Read(plan, "intensity", 11).x);
            Assert.AreEqual(.6f, Read(plan, "intensity", 21).x, 1e-6f);
            timeline.tracks[0].clips[0].weight = float.NaN;
            Assert.Throws<FormatException>(() => timeline.Compile(volume));
        }

        [Test]
        public void OverlapsArePerParameterAndSeekingUsesOnlyTheAbsoluteFrame()
        {
            var fade = Curve("fade", "intensity", Key("b", 1, 60, 180, 60), Key("a", 0, 0, 120, 0, 60));
            var top = Curve("top", "intensity", Key("c", 0, 75, 135, 30, 15));
            top.priority = 5;
            var gain = Curve("glow", "gain", Key("ramp", 1, 0, 180));
            gain.clips[0].to = new[] { 5f };
            var plan = Timeline(top, gain, fade).Compile(volume);
            fade.clips[0].value[0] = 0;
            gain.clips[0].to[0] = 0;
            for (int i = 0; i < 4; i++)
            {
                Assert.That(Read(plan, "intensity", 90).x, Is.EqualTo(.25f).Within(1e-6f));
                Assert.That(Read(plan, "gain", 90).x, Is.EqualTo(3).Within(1e-6f));
                Assert.That(Read(plan, "intensity", 180).x, Is.EqualTo(.2f));
                Assert.That(Read(plan, "intensity", 179.99).x, Is.EqualTo(1));
                Assert.That(Read(plan, "intensity", 105).x, Is.Zero);
                Assert.That(Read(plan, "intensity", 75).x, Is.EqualTo(.25f).Within(1e-6f));
                Assert.That(Read(plan, "intensity", 60).x, Is.Zero);
            }
            Assert.IsFalse(plan.TryEvaluate(74, second.Id, "intensity", out _));
            Assert.IsFalse(plan.TryEvaluate(74, first.Id, "threshold", out _));
            Assert.That(first.intensity, Is.EqualTo(.2f));
        }

        [Test]
        public void MultipleOverlapsAndLongNestedClipAgreeWithBruteForceInRandomOrder()
        {
            var random = new System.Random(86);
            var keys = new Clip[1369];
            keys[0] = Key("long", .55f, 0, 5000);
            for (int i = 1; i < keys.Length; ++i)
            {
                int start = random.Next(4500);
                keys[i] = Key(i.ToString(), (float)random.NextDouble(), start, start + random.Next(14, 130), 7, 7);
            }
            var plan = Timeline(Curve("fan", "intensity", keys)).Compile(volume);
            for (int i = 0; i < 1000; i++)
            {
                double t = random.NextDouble() * 5100;
                double sum = 0, total = 0;
                foreach (var key in keys)
                {
                    if (t < key.start || t >= key.end) continue;
                    double weight = key.fadeIn == 0 ? 1 : Math.Min(1, Math.Min(t - key.start, key.end - t) / 7);
                    sum += weight * key.value[0];
                    total += weight;
                }
                Assert.That(Read(plan, "intensity", t).x, Is.EqualTo(total > 0 ? sum / total : first.intensity).Within(2e-6));
            }
        }

        [Test]
        public void StepAngleSmoothAndLinearColorHaveDifferentMixingRules()
        {
            var low = Curve("Z", "starCount", Key("n", 2));
            var high = Curve("A", "starCount", Key("n", 6));
            high.order = 2;
            var angle = Curve("angle", "starAngle", Key("cross", 350));
            angle.clips[0].to = new[] { 10f };
            var fade = Curve("ease", "gain", Key("smooth", 0));
            fade.clips[0].smooth = true;
            fade.clips[0].to = new[] { 1f };
            var tint = Curve("light", "tintLinear", Key("a", 0), Key("b", 0));
            tint.clips[0].value = new[] { 0f, .1f, 1f };
            tint.clips[1].value = new[] { 2f, .3f, 3f };
            var plan = Timeline(low, angle, high, fade, tint).Compile(volume);
            Assert.That(Read(plan, "starCount", 4).x, Is.EqualTo(6));
            Assert.That(Read(plan, "starAngle", 60).x, Is.EqualTo(0).Within(.001));
            Assert.That(Read(plan, "gain", 30).x, Is.EqualTo(.15625f).Within(1e-6));
            Assert.That(Read(plan, "tintLinear", 30).z, Is.EqualTo(2).Within(1e-6));
            using var binding = plan.Bind(a);
            var frame = new HoPostSampleFrame();
            var copy = frame.Capture(first, binding.IndexLayers().ForLayer(first));
            Assert.That(copy.color.g, Is.EqualTo(.2f).Within(.0001));
            Assert.That(copy.color.b, Is.EqualTo(2).Within(.0001));
            Assert.That(copy.color.a, Is.EqualTo(first.color.a));
            Assert.That(copy.parameters2.x, Is.EqualTo(6));
            frame.Reset();
        }

        [Test]
        public void InvalidInputFailsBeforeBinding()
        {
            var curve = Curve("o", "intensity", Key("intro", .1f));
            var source = Timeline(curve);
            void Reject() => Assert.Throws<FormatException>(() => source.Compile(volume));
            source.version = 3;
            Reject();
            source.version = 1;
            source.fpsNum = 0;
            Reject();
            source.fpsNum = 30000;
            source.fpsDen = -1;
            Reject();
            source.fpsDen = 1001;
            foreach (var key in new[] { null, Key("", 0), Key("a", 0, 1, 1), Key("a", 1, -1), Key("n", float.NaN),
                Key("n", float.PositiveInfinity), Key("n", -.1f), Key("n", 1.1f), Key("f", 0, 0, 10, 9, 2),
                Key("overflow", 0, 0, int.MaxValue, int.MaxValue, 100) })
            {
                curve.clips = new[] { key };
                Reject();
            }
            curve.clips = new[] { Key("q", 0), Key("q", .9f) };
            Reject();
            curve.clips = new[] { Key("nice", .5f) };
            Assert.Throws<FormatException>(() => Timeline(curve, curve).Compile(volume));
            foreach (var field in new[] { "starCount", "tintLinear", "thresholdTypo", "enabled", "maskSource", "parameters0" })
            {
                curve.field = field;
                Reject();
            }
            curve.field = "starCount";
            curve.clips = new[] { Key("s", 1) };
            curve.clips[0].to = new[] { 2f };
            Reject();
            curve.field = "intensity";
            curve.clips[0].to = null;
            first.passIndex = 3;
            Reject();
            first.passIndex = 0;
            volume.layers.value.Add(first);
            Reject();
            volume.layers.value.RemoveAt(2);
            foreach (var effect in new[] { HoPostEffect.RTDI, HoPostEffect.RTGI, HoPostEffect.CustomMaterial, HoPostEffect.SurfaceMaterial })
            {
                first.effect = effect;
                curve.effect = effect.ToString();
                Reject();
            }
        }

        [Test]
        public void LocalNotesDoNotChangeIdentityOrMakeNamesIntoSelectors()
        {
            const string note = "窗边 / 主镜 💡";
            first.bindingKey = "  " + note + " ";
            second.name = first.name = note;
            second.bindingKey = "灯饰";
            second.intensity = .7f;
            var cue = Curve("lift", "intensity", Key("a", 1.5f));
            cue.bindingKey = note;
            cue.layerId = null;
            cue.clips[0].op = "multiply";
            var timeline = Timeline(cue);
            timeline.version = 2;
            string json = JsonUtility.ToJson(timeline);
            var plan = HoPostTimeline.Parse(json).Compile(volume);
            StringAssert.Contains("窗边 / 主镜", HoPostTimeline.Describe(volume));
            Assert.That(Read(plan, "intensity", 9).x, Is.EqualTo(.3f).Within(1e-6f));
            Assert.False(plan.TryEvaluate(9, second.Id, "intensity", out _));

            var other = Object.Instantiate(volume);
            try
            {
                var lamp = second.Duplicate();
                var lens = first.Duplicate();
                Assert.IsEmpty(lens.bindingKey);
                Assert.AreNotEqual(lens.Id, first.Id);
                lens.bindingKey = note;
                lens.intensity = .5f;
                other.layers.Override(new List<HoPostLayer> { lamp, lens });
                var otherPlan = HoPostTimeline.Parse(json).Compile(other);
                Assert.True(otherPlan.TryEvaluate(9, lens.Id, "intensity", out var value));
                Assert.That(value.x, Is.EqualTo(.75f).Within(1e-6f));
                Assert.False(otherPlan.TryEvaluate(9, lamp.Id, "intensity", out _));
                Assert.That(lens.intensity, Is.EqualTo(.5f));
            }
            finally { Object.DestroyImmediate(other); }

            // Edits cannot redirect a previously bound track to somebody else's layer.
            volume.layers.value.Reverse();
            first.bindingKey = "renamed";
            second.bindingKey = note;
            first.intensity = .4f;
            Assert.That(Read(plan, "intensity", 9).x, Is.EqualTo(.6f).Within(1e-6f));
            Assert.False(plan.TryEvaluate(9, second.Id, "intensity", out _));
            Assert.True(timeline.Compile(volume).TryEvaluate(9, second.Id, "intensity", out var rebound));
            Assert.AreEqual(1, rebound.x);
        }

        [Test]
        public void OnlyMissingOptionalLayersAreSkipped()
        {
            var cue = Curve("lift", "intensity", Key("a", .3f));
            var timeline = Timeline(cue);
            timeline.version = 2;
            first.bindingKey = second.bindingKey = "Same";
            second.enabled = false;
            Assert.DoesNotThrow(() => timeline.Compile(volume)); // direct ID ignores unrelated notes
            void Reject() => Assert.Throws<FormatException>(() => timeline.Compile(volume));
            cue.bindingKey = "Same";
            Reject(); // two selectors
            cue.layerId = null;
            cue.optional = true;
            Reject(); // ambiguous even when one layer is muted
            cue.bindingKey = " ";
            Reject();
            cue.bindingKey = "same";
            var absent = timeline.Compile(volume);
            Assert.That(absent.SkippedTrackIds, Is.EqualTo(new[] { "lift" }));
            using (absent.Bind(a))
                Assert.IsNull(HoPostPlayback.Resolve(a, volume));
            cue.optional = false;
            Reject();
            cue.optional = true;
            cue.clips[0].op = "mulitply";
            Reject();
            cue.clips[0].op = "add";
            cue.field = "missingField";
            Reject();
            cue.field = "intensity";
            second.bindingKey = "same";
            cue.effect = "Gradient";
            Reject();
            cue.effect = "Glow";
            second.passIndex = 7;
            Reject();
            second.passIndex = 0;
            Assert.IsEmpty(timeline.Compile(volume).SkippedTrackIds);
            Assert.False(second.enabled);
            timeline.version = 1;
            Reject();
            cue.layerId = first.Id;
            cue.bindingKey = null;
            cue.optional = false;
            Reject(); // v1 readers must never take deltas as absolute keys
        }

        [Test]
        public void WeightedRelativeClipsUseCurrentInputPerPriorityWithoutCompounding()
        {
            first.bindingKey = "lens";
            first.intensity = .4f;
            var swell = Curve("swell", "intensity", Key("mul", 1.5f, 0, 60, 10, 10));
            swell.layerId = null;
            swell.bindingKey = "lens";
            swell.clips[0].op = "multiply";
            var accent = Curve("beat", "intensity", Key("rise", .2f, 20, 30));
            accent.clips[0].op = "add";
            accent.priority = 10;
            var dip = Curve("dip", "intensity", Key("fall", .1f, 30, 40));
            dip.clips[0].op = "subtract";
            dip.priority = 10;
            var table = Timeline(dip, accent, swell);
            table.version = 2;
            var plan = table.Compile(volume);
            foreach (var (frame, expected) in new[] { (20, .8f), (30, .5f), (5, .5f), (40, .6f),
                (60, .4f), (25, .8f), (0, .4f), (55, .5f), (20, .8f) })
                Assert.That(Read(plan, "intensity", frame).x, Is.EqualTo(expected).Within(1e-6f), "frame " + frame);

            accent.priority = 0; // peers average their targets, independently of array order
            accent.clips[0].value[0] = -.2f;
            var a = table.Compile(volume);
            Array.Reverse(table.tracks);
            var b = table.Compile(volume);
            Assert.That(Read(a, "intensity", 25).x, Is.EqualTo(.4f).Within(1e-6f));
            Assert.AreEqual(Read(a, "intensity", 25), Read(b, "intensity", 25));
            Assert.That(Read(plan, "intensity", 25).x, Is.EqualTo(.8f).Within(1e-6f));
            first.intensity = .1f;
            Assert.That(Read(plan, "intensity", 25).x, Is.EqualTo(.35f).Within(1e-6f));
            Assert.That(Read(plan, "intensity", 60).x, Is.EqualTo(.1f));
        }

        [Test]
        public void RelativeOperandsInterpolateBeforeClampingAndPreserveOtherComponents()
        {
            var key = Key("rise", 1);
            key.op = "multiply";
            key.to = new[] { 3f };
            var tint = Key("rgb", 0);
            tint.op = "add";
            tint.value = new[] { -.5f, .5f, 2f };
            var rotate = Key("turn", 35);
            rotate.op = "add";
            var table = Timeline(Curve("gain", "intensity", key), Curve("tint", "tintLinear", tint),
                Curve("turn", "starAngle", rotate));
            table.version = 2;
            first.intensity = .4f;
            first.color = new Color(.1f, .75f, 63f, .27f);
            first.parameters2.y = 340;
            var plan = table.Compile(volume);
            Assert.That(Read(plan, "intensity", 60).x, Is.EqualTo(.8f).Within(1e-6f));
            Assert.AreEqual(1, Read(plan, "intensity", 100).x);
            Assert.That(Read(plan, "starAngle", 20).x, Is.EqualTo(15).Within(.001f));
            using var player = plan.Bind(a);
            player.SetFrame(60);
            var frame = new HoPostSampleFrame();
            var snapshot = frame.Capture(first, player.IndexLayers().ForLayer(first));
            Assert.AreEqual(new Color(0, 1.25f, 64, .27f), snapshot.color);
            Assert.AreEqual(new Color(.1f, .75f, 63f, .27f), first.color);
            key.value[0] = -float.MaxValue;
            key.to[0] = float.MaxValue;
            Assert.That(Read(table.Compile(volume), "intensity", 60).x, Is.Zero);
            key.value[0] = float.PositiveInfinity;
            Assert.Throws<FormatException>(() => table.Compile(volume));
        }

        [Test]
        public void RelativeOperationsRejectDiscreteControlsAndMalformedOperands()
        {
            var key = Key("clip", 2);
            var curve = Curve("effect", "starCount", key);
            var table = Timeline(curve);
            table.version = 2;
            foreach (string op in new[] { "add", "multiply", "subtract", "typo" })
            {
                key.op = op;
                Assert.Throws<FormatException>(() => table.Compile(volume));
            }
            key.op = "set";
            Assert.AreEqual(2, Read(table.Compile(volume), "starCount", 0).x);
            curve.field = "intensity";
            Assert.Throws<FormatException>(() => table.Compile(volume));
            key.op = "subtract";
            Assert.AreEqual(0, Read(table.Compile(volume), "intensity", 0).x);
            curve.field = "tintLinear";
            Assert.Throws<FormatException>(() => table.Compile(volume));
        }

        [Test]
        public void NoteBasedReplacementIsAtomicAndKeepsThePlaybackPosition()
        {
            first.bindingKey = "key";
            var original = Curve("effect", "intensity", Key("x", .7f));
            using var player = Timeline(original).Compile(volume).Bind(a);
            player.SetFrame(42);
            original.layerId = null;
            original.bindingKey = "gone";
            original.clips[0].op = "multiply";
            var replacement = Timeline(original);
            replacement.version = 2;
            Assert.Throws<FormatException>(() => player.Replace(replacement));
            Assert.That(player.IndexLayers().ForLayer(first).Intensity(first), Is.EqualTo(.7f));
            original.bindingKey = "key";
            player.Replace(replacement);
            Assert.That(player.Frame, Is.EqualTo(42));
            Assert.That(player.IndexLayers().ForLayer(first).Intensity(first), Is.EqualTo(.14f).Within(1e-6f));
        }

        [Test]
        public void TwoCamerasSnapshotTheirOwnFramesAndRestoreOnDispose()
        {
            var key = Key("a", 0, 0, 100);
            key.to = new[] { 1f };
            var timeline = Timeline(Curve("intensity", "intensity", key));
            timeline.fpsNum = 30000;
            timeline.fpsDen = 1001;
            var plan = timeline.Compile(volume);
            using var one = plan.Bind(a);
            using var two = plan.Bind(b);
            Assert.Throws<InvalidOperationException>(() => plan.Bind(a));
            one.Sample(30 * 1001d / 30000);
            two.SetFrame(75);
            Assert.AreEqual(30, one.Frame);
            Assert.AreEqual(75 * 1001d / 30000, two.Seconds);
            Assert.Throws<ArgumentOutOfRangeException>(() => one.Sample(double.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => one.SetFrame(double.PositiveInfinity));
            var earlier = one.IndexLayers().ForLayer(first);
            one.SetFrame(-2);
            Assert.That(one.Frame, Is.Zero);
            Assert.Throws<FormatException>(() => one.Replace(Timeline(Curve("broken", "noSuchField", key))));
            Assert.IsTrue(one.IsBound);
            Assert.That(one.IndexLayers().ForLayer(first).Intensity(first), Is.Zero);
            one.Sample(1);
            one.Replace(Timeline(Curve("short", "intensity", Key("now", .7f))));
            Assert.AreEqual(30, one.Frame);
            var snapshots = new HoPostSampleFrame();
            var previous = snapshots.Capture(first, earlier);
            var current = snapshots.Capture(first, one.IndexLayers().ForLayer(first));
            var other = snapshots.Capture(first, two.IndexLayers().ForLayer(first));
            Assert.AreEqual(.3f, previous.intensity, 1e-6f);
            Assert.AreEqual(.7f, current.intensity);
            Assert.AreEqual(.75f, other.intensity);
            Assert.AreEqual(.2f, first.intensity);
            Assert.AreEqual(first.Id, previous.Id);
            Assert.AreSame(first.ramp, previous.ramp);
            snapshots.Reset();
            Assert.IsNull(previous.ramp);
            Assert.AreSame(previous, snapshots.Capture(first, earlier));
            snapshots.Reset();
            one.Dispose();
            Assert.IsFalse(one.IsBound);
            using var replacement = plan.Bind(a);
            one.Dispose();
            Assert.IsTrue(replacement.IsBound);
            Assert.Throws<ObjectDisposedException>(() => one.Sample(0));
        }

        [Test]
        public void ResetOrReorderRetainsTheIdButInvalidTargetsFailClosed()
        {
            var plan = Timeline(Curve("glow", "gain", Key("a", 5))).Compile(volume);
            using var binding = plan.Bind(a);
            volume.layers.value.Reverse();
            first = volume.layers.value[1] = first.WithDefaultValues(false);
            Assert.That(Read(plan, "gain", 30).x, Is.EqualTo(5));
            Assert.IsTrue(binding.IndexLayers().ForLayer(first).Bound);
            Assert.IsFalse(binding.IndexLayers().ForLayer(second).Bound);
            var original = first.effect;
            first.effect = HoPostEffect.RTDI;
            Assert.IsFalse(binding.IndexLayers().ForLayer(first).Bound);
            first.effect = original;
            volume.layers.value.Add(first);
            Assert.IsFalse(plan.TryEvaluate(0, first.Id, "gain", out _));
            Assert.IsFalse(binding.IndexLayers().ForLayer(first).Bound);
            volume.layers.value.RemoveAll(x => x.Id == first.Id);
            Assert.IsFalse(plan.TryEvaluate(0, first.Id, "gain", out _));
        }

        [Test]
        public void DiscreteNoiseAndHoldBoundariesAreSnappedBeforeConversionToFloat()
        {
            foreach (int rate in new[] { 12, 24, 30, 60 })
                for (int i = 0; i < 24003; i += 29)
                {
                    var clock = new HoPostClock(this, (double)i / rate);
                    Assert.AreEqual(i, clock.Bucket(rate));
                }
            Assert.AreEqual(Vector4.zero, default(HoPostClock).ShaderValue);
            Assert.AreEqual(new Vector4(0, 0, 0, 1), new HoPostClock(this, 0).ShaderValue);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SteadyStateSeekAndSnapshotDoNotAllocateManagedMemory(bool relative)
        {
            var curve = Curve("glow", "gain", Key("a", 5));
            var timeline = Timeline(curve);
            if (relative)
            {
                first.bindingKey = "optional note";
                curve.layerId = null;
                curve.bindingKey = first.bindingKey;
                curve.clips[0].op = "multiply";
                timeline.version = 2;
            }
            var plan = timeline.Compile(volume);
            using var binding = plan.Bind(a);
            var snapshots = new HoPostSampleFrame();
            void Tick(int t)
            {
                binding.SetFrame(t);
                var sample = binding.IndexLayers().ForLayer(first);
                snapshots.Capture(first, sample);
                snapshots.Reset();
            }
            for (int i = 0; i < 200; i++) Tick(i);
            var before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) Tick(i);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.That(allocated, Is.Zero);
        }


        [Test]
        public void InventorySeparatesAuthoringAccessFromCurrentMode()
        {
            StringAssert.Contains("\"activeInMode\":", HoPostTimeline.Describe(volume));
            Assert.IsNotNull(HoPostFields.Find(first, "starLengthPx"));
            first.parameters0.w = 0;
            Assert.IsFalse(HoPostFields.ActiveInMode(first, "starAngle"));
            first.parameters0.w = 2;
            Assert.IsTrue(HoPostFields.ActiveInMode(first, "starAngle"));
            Assert.IsFalse(HoPostFields.ActiveInMode(first, "starLengthPx"));
            first.parameters3.x = 1;
            Assert.IsTrue(HoPostFields.ActiveInMode(first, "starLengthPx"));
            var dof = HoPostLayer.Create(HoPostEffect.DepthOfField);
            Assert.IsTrue(HoPostFields.ActiveInMode(dof, "focalLength"));
            Assert.IsFalse(HoPostFields.ActiveInMode(dof, "focusOffset"));
            dof.parameters0.x = 2;
            dof.parameters6.x = 1;
            Assert.IsTrue(HoPostFields.ActiveInMode(dof, "focusOffset"));
            Assert.IsTrue(HoPostFields.ActiveInMode(dof, "nearFalloff"));
            Assert.IsFalse(HoPostFields.ActiveInMode(dof, "foregroundBoost"));
            Assert.IsFalse(HoPostFields.ActiveInMode(dof, "aperture"));
            dof.parameters0.x = 0;
            Assert.IsTrue(HoPostFields.ActiveInMode(dof, "gaussianEnd"));
            Assert.IsTrue(HoPostFields.ActiveInMode(dof, "cocGain"));
            Assert.IsFalse(HoPostFields.ActiveInMode(dof, "nearFalloff"));
            Assert.IsFalse(HoPostFields.ActiveInMode(dof, "bladeAngle"));
            var fog = HoPostLayer.Create(HoPostEffect.DepthFog);
            Assert.IsFalse(HoPostFields.ActiveInMode(fog, "heightBase"));
            Assert.IsTrue(HoPostFields.ActiveInMode(fog, "density"));
            fog.parameters0.y = 0;
            Assert.IsFalse(HoPostFields.ActiveInMode(fog, "density"));
            Assert.IsTrue(HoPostFields.ActiveInMode(fog, "endDistance"));
            var noise = HoPostLayer.Create(HoPostEffect.GlitchArt);
            noise.parameters2.x = 1;
            Assert.IsTrue(HoPostFields.ActiveInMode(noise, "waveCycles"));
            Assert.IsFalse(HoPostFields.ActiveInMode(noise, "channelOffset"));
            Assert.IsFalse(HoPostFields.ActiveInMode(noise, "tear"));
            noise.parameters2.x = 2;
            Assert.IsTrue(HoPostFields.ActiveInMode(noise, "channelOffset"));
            Assert.IsFalse(HoPostFields.ActiveInMode(noise, "waveCycles"));
        }

        [Test]
        public void SignedLensAngleStaysInsideItsDeclaredRangeAcrossTheSeam()
        {
            first = HoPostLayer.Create(HoPostEffect.DepthOfField);
            volume.layers.Override(new List<HoPostLayer> { first });
            var angle = Curve("spin", "bladeAngle", Key("lens", -170));
            angle.clips[0].to = new[] { 170f };
            var plan = Timeline(angle).Compile(volume);
            Assert.That(Read(plan, "bladeAngle", 0).x, Is.EqualTo(-170).Within(.001));
            Assert.That(Read(plan, "bladeAngle", 30).x, Is.EqualTo(-175).Within(.001));
            Assert.That(Read(plan, "bladeAngle", 90).x, Is.EqualTo(175).Within(.001));
            for (int i = 0; i < 120; i++)
                Assert.That(Read(plan, "bladeAngle", i).x, Is.InRange(-180, 180));
        }



        [Test]
        public void OneSubmissionResolvesRepeatedEffectsByIdAndRejectsEvenMutedDuplicates()
        {
            const int count = 64;
            var layers = new List<HoPostLayer>();
            var tracks = new List<Track>();
            for (int i = 0; i < count; ++i)
            {
                var l = first.Duplicate();
                l.name = "Glow";
                layers.Add(l);
                var track = Curve("dial" + i, "intensity", Key("clip", (i + 1f) / count));
                track.layerId = l.Id;
                tracks.Add(track);
            }
            volume.layers.Override(layers);
            var plan = Timeline(tracks.ToArray()).Compile(volume);
            using var aShot = plan.Bind(a);
            using var bShot = plan.Bind(b);
            var firstMap = aShot.IndexLayers();
            bShot.SetFrame(120);
            var secondMap = bShot.IndexLayers();
            for (int i = 0; i < count; i++)
            {
                var layer = layers[i];
                Assert.AreEqual((i + 1f) / count, firstMap.ForLayer(layer).Intensity(layer));
                Assert.AreEqual(layer.intensity, secondMap.ForLayer(layer).Intensity(layer));
            }
            var original = layers[10];
            var duplicate = original.WithDefaultValues(false);
            duplicate.enabled = false;
            layers.Add(duplicate);
            layers.Reverse();
            var indexed = aShot.IndexLayers();
            Assert.IsFalse(indexed.ForLayer(original).Bound);
            Assert.IsFalse(indexed.ForLayer(duplicate).Bound);
            Assert.AreEqual(1f, indexed.ForLayer(layers[1]).Intensity(layers[1]));
            layers.Remove(original);
            duplicate.enabled = true;
            Assert.AreEqual(11f / count, aShot.IndexLayers().ForLayer(duplicate).Intensity(duplicate));
            layers.Clear();
            Assert.IsFalse(aShot.IndexLayers().ForLayer(duplicate).Bound);
        }

        [Test]
        public void RepeatedBindAndReleaseLeaveNoCameraOwner()
        {
            var plan = Timeline(Curve("entry", "intensity", Key("clip", 1))).Compile(volume);
            for (int i = 0; i < 100; ++i)
            {
                var shot = plan.Bind(a);
                Assert.AreSame(shot, HoPostPlayback.Resolve(a, volume));
                var index = shot.IndexLayers();
                Assert.IsTrue(index.ForLayer(first).Bound);
                shot.Dispose();
                Assert.IsNull(HoPostPlayback.Resolve(a, volume));
                Assert.IsFalse(index.ForLayer(first).Bound);
            }
        }

    }
}
