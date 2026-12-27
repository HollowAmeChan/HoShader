using System;
using System.Collections.Generic;
using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;
using Track = HoUrpExtension.PostProcessing.HoPostTimeline.Track;
using Clip = HoUrpExtension.PostProcessing.HoPostTimeline.Clip;
using Kind = HoUrpExtension.PostProcessing.HoPostField.Kind;

namespace HoUrpExtension.Tests
{
    public sealed class HoPostFilterChannelTests
    {
        HoPostVolume volume;
        Camera camera;
        readonly HoPostSampleFrame snapshots = new();

        [SetUp]
        public void SetUp()
        {
            volume = ScriptableObject.CreateInstance<HoPostVolume>();
            camera = new GameObject("Filter channel tests").AddComponent<Camera>();
            camera.enabled = false;
        }

        [TearDown]
        public void TearDown()
        {
            snapshots.Reset();
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(volume);
        }

        static Track Set(HoPostLayer layer, string field, params float[] value) => new()
        {
            id = layer.Id + "." + field, layerId = layer.Id, effect = layer.effect.ToString(), field = field,
            clips = new[] { new Clip { id = "cue", start = 10, end = 30, value = value } }
        };

        HoPostPlan Compile(List<HoPostLayer> layers, params Track[] tracks)
        {
            volume.layers.Override(layers);
            return new HoPostTimeline { tracks = tracks }.Compile(volume);
        }

        HoPostLayer Sample(HoPostPlayback binding, HoPostLayer source, int frame)
        {
            binding.SetFrame(frame);
            return snapshots.Capture(source, binding.IndexLayers().ForLayer(source));
        }

        static HoPostField Field(HoPostLayer l, string name) => HoPostFields.Find(l, name);

        [Test]
        public void EveryWritableFilterCanSampleAllChannelsTogetherInEitherDirection()
        {
            var layers = new List<HoPostLayer>();
            var tracks = new List<Track>();
            var originals = new List<string>();
            foreach (var info in HoPostCatalog.All)
            {
                if (!info.InBrowser) continue;
                var layer = HoPostLayer.Create(info.Effect);
                if (!HoPostFields.Supported(layer)) continue;
                layers.Add(layer);
                originals.Add(JsonUtility.ToJson(layer));
                int before = tracks.Count;
                foreach (var field in HoPostFields.For(layer))
                {
                    var start = new float[field.Size];
                    var end = new float[field.Size];
                    for (int i = 0; i < field.Size; ++i)
                    {
                        start[i] = Mathf.Lerp(field.min, field.max, .17f + i * .1f);
                        end[i] = Mathf.Lerp(field.min, field.max, .72f + i * .1f);
                    }
                    var track = Set(layer, field.name, start);
                    if (field.kind == Kind.Step)
                        start[0] = field.Read(layer).x == field.min ? field.max : field.min;
                    else
                        track.clips[0].to = end;
                    tracks.Add(track);
                }
                Assert.That(tracks.Count - before, Is.GreaterThan(1), layer.effect.ToString());
            }
            Assert.That(layers.Count, Is.GreaterThanOrEqualTo(50));
            var plan = Compile(layers, tracks.ToArray());
            using var binding = plan.Bind(camera);
            foreach (int frame in new[] { 10, 21, 30, 29, 0, 21 })
            {
                binding.SetFrame(frame);
                var index = binding.IndexLayers();
                foreach (var source in layers)
                {
                    var copy = snapshots.Capture(source, index.ForLayer(source));
                    foreach (var field in HoPostFields.For(source))
                    {
                        string key = source.effect + "." + field.name;
                        Assert.IsTrue(plan.TryEvaluate(frame, source.Id, field.name, out var expected), key);
                        Vector4 value = field.Read(copy);
                        for (int i = 0; i < field.Size; ++i)
                            Assert.That(value[i], Is.EqualTo(expected[i]).Within(.0001f), key + "[" + i + "]");
                    }
                    if (frame < 10 || frame >= 30)
                    {
                        Assert.AreEqual(Vector4.zero, copy.explicitValues);
                        Assert.AreEqual(JsonUtility.ToJson(source), JsonUtility.ToJson(copy));
                    }
                }
                snapshots.Reset();
            }
            for (int i = 0; i < layers.Count; ++i)
                Assert.AreEqual(originals[i], JsonUtility.ToJson(layers[i]), layers[i].effect.ToString());

            void Tick(int frame)
            {
                binding.SetFrame(frame);
                var index = binding.IndexLayers();
                foreach (var layer in layers) snapshots.Capture(layer, index.ForLayer(layer));
                snapshots.Reset();
            }
            for (int i = 0; i < 32; ++i) Tick(i);
            long startBytes = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 128; ++i) Tick(i % 32);
            long allocated = GC.GetAllocatedBytesForCurrentThread() - startBytes;
            Assert.Zero(allocated);
        }

        [Test]
        public void WritingEitherLimitOfOneFieldPreservesEveryOtherChannel()
        {
            var copy = new HoPostLayer();
            foreach (var info in HoPostCatalog.All)
            {
                if (!info.InBrowser) continue;
                var source = HoPostLayer.Create(info.Effect);
                var fields = new List<HoPostField>(HoPostFields.For(source));
                foreach (var field in fields)
                foreach (float limit in new[] { field.min, field.max })
                {
                    copy.CopyFrom(source);
                    field.Write(copy, Vector4.one * limit);
                    foreach (var sibling in fields)
                    {
                        Vector4 expected = sibling.Read(source);
                        if (sibling == field)
                            for (int i = 0; i < field.Size; ++i) expected[i] = limit;
                        Assert.That(Vector4.Distance(sibling.Read(copy), expected), Is.LessThan(.0001f),
                            info.Effect + "." + field.name + " -> " + sibling.name);
                    }
                }
            }
        }

        [Test]
        public void DirectionAndLogoChannelsPreserveAdjacentFieldsAndIndependentSlots()
        {
            var sky = HoPostLayer.Create(HoPostEffect.SkyTyndall);
            var logo = HoPostLayer.Create(HoPostEffect.LogoOverlay);
            logo.logoTexture0 = logo.logoTexture7 = Texture2D.whiteTexture;
            Assert.True(HoPostFields.ActiveInMode(logo, "logo8Order"));
            Assert.False(HoPostFields.ActiveInMode(logo, "logo7Size"));
            Assert.False(HoPostFields.ActiveInMode(sky, "angle"));
            var angle = Set(sky, "angle", 170);
            angle.clips[0].to = new[] { -170f };
            var plan = Compile(new() { sky, logo }, Set(sky, "fixedDirection", 1), angle,
                Set(logo, "logo1Center", -.2f, 1.2f), Set(logo, "logo1Order", 7),
                Set(logo, "logo8Order", 0), Set(logo, "logo8Opacity", .75f), Set(logo, "logo8Size", .8f),
                Set(logo, "tintAlpha", .5f), Set(logo, "tintLinear", 2, .1f, .25f));
            using var binding = plan.Bind(camera);
            var rays = Sample(binding, sky, 20);
            Assert.That(Vector4.Distance(rays.parameters4, new Vector4(-1, 0, 180, 1)), Is.LessThan(.001f));
            Assert.True(HoPostFields.ActiveInMode(rays, "angle"));
            Assert.False(HoPostFields.ActiveInMode(rays, "center"));
            var result = Sample(binding, logo, 20);
            Assert.AreEqual(new Vector4(-.2f, 1.2f, .2f, 1), result.parameters0);
            Assert.AreEqual(new Vector4(.5f, .5f, .8f, .75f), result.parameters7);
            Assert.AreEqual(new Vector4(7, 1, 2, 3), result.parameters8);
            Assert.AreEqual(new Vector4(4, 5, 6, 0), result.parameters9);
            Assert.AreEqual(logo.parameters10, result.parameters10);
            Assert.AreEqual(new Color(2, .1f, .25f, .5f), result.color);
            Assert.AreSame(logo.logoTexture7, result.logoTexture7);
        }

        [Test]
        public void ExplicitZeroIsIndependentOfLegacyDefaultsAndPooledGraphCopies()
        {
            var iris = HoPostLayer.Create(HoPostEffect.IrisBlur);
            var rays = HoPostLayer.Create(HoPostEffect.SkyGodRays);
            var rim = HoPostLayer.Create(HoPostEffect.EdgeLight);
            var weather = HoPostLayer.Create(HoPostEffect.Weather);
            var grain = HoPostLayer.Create(HoPostEffect.GrainCustom);
            var sky = HoPostLayer.Create(HoPostEffect.SkyTyndall);
            iris.parameters1 = iris.parameters2 = rays.parameters0 = rim.parameters2 = weather.parameters3 = default;
            rays.color = default;
            grain.parameters0.z = sky.parameters5.w = 0;
            Assert.AreEqual(1, Field(iris, "radius").Read(iris).x);
            Assert.AreEqual(.99f, Field(sky, "dither").Read(sky).x);
            Assert.AreEqual(.9f, Field(grain, "luminanceContribution").Read(grain).x);
            var plan = Compile(new() { iris, rays, rim, weather, grain, sky },
                Set(iris, "radius", 0), Set(iris, "center", -1, -1), Set(iris, "centerSize", 0), Set(iris, "softness", 0),
                Set(rays, "tintAlpha", 0), Set(rays, "tintLinear", 0, 0, 0), Set(rays, "exposure", 0),
                Set(rim, "surfaceWeight", 0), Set(weather, "drift", 0),
                Set(grain, "luminanceContribution", 0), Set(sky, "dither", 0));
            using var binding = plan.Bind(camera);
            var sampled = Sample(binding, iris, 10);
            Assert.Zero(sampled.IrisRadius);
            Assert.Zero(sampled.IrisCenterSize);
            Assert.Zero(sampled.IrisSoftness);
            Assert.AreEqual(Vector2.zero, sampled.IrisCenter);
            var lit = Sample(binding, rays, 10);
            Assert.AreEqual(new Vector4(1.22f, .99f, 181, 0), lit.parameters0);
            Assert.AreEqual(Vector4.zero, Field(lit, "tintLinear").Read(lit));
            Assert.Zero(Field(lit, "tintAlpha").Read(lit).x);
            Assert.AreEqual(new Vector4(0, .65f, .45f, 1), Sample(binding, rim, 10).parameters2);
            Assert.AreEqual(new Vector4(1, 1, 1, 0), Sample(binding, weather, 10).parameters3);
            Assert.Zero(Field(grain, "luminanceContribution").Read(Sample(binding, grain, 10)).x);
            Assert.Zero(Field(sky, "dither").Read(Sample(binding, sky, 10)).x);
            snapshots.Reset();
            var reset = Sample(binding, iris, 30);
            Assert.AreSame(sampled, reset);
            Assert.AreEqual(new Vector2(.5f, .5f), reset.IrisCenter);
            Assert.AreEqual(1, reset.IrisRadius);
            Assert.AreEqual(.8f, reset.IrisCenterSize);
            Assert.AreEqual(.1f, reset.IrisSoftness);
        }

        [Test]
        public void ModeHintsFollowTheSnapshotAndDoNotRejectSimultaneousTracks()
        {
            var levels = HoPostLayer.Create(HoPostEffect.LevelAdjustment);
            var gradient = HoPostLayer.Create(HoPostEffect.Gradient);
            var glass = HoPostLayer.Create(HoPostEffect.Glass);
            var print = HoPostLayer.Create(HoPostEffect.Halftone);
            var particle = HoPostLayer.Create(HoPostEffect.Particle);
            var zoom = HoPostLayer.Create(HoPostEffect.BokehZoomBlur);
            Assert.True(HoPostFields.ActiveInMode(levels, "gamma"));
            Assert.False(HoPostFields.ActiveInMode(levels, "channelGamma"));
            Assert.False(HoPostFields.ActiveInMode(gradient, "endOffset"));
            Assert.False(HoPostFields.ActiveInMode(glass, "polygonSides"));
            Assert.False(HoPostFields.ActiveInMode(print, "bayerSizeIndex"));
            Assert.AreEqual(1, Field(particle, "blendMode").Read(particle).x);
            Assert.False(HoPostFields.ActiveInMode(zoom, "focusOffset"));
            var plan = Compile(new() { levels, gradient, glass, print, particle, zoom },
                Set(levels, "channel", 2), Set(levels, "channelGamma", 1.8f),
                Set(gradient, "mode", 6), Set(gradient, "endOffset", -.6f, .3f),
                Set(gradient, "startColor", .9f, .6f, .2f), Set(gradient, "startAlpha", .1f),
                Set(glass, "shape", 2), Set(glass, "polygonSides", 7), Set(glass, "size", .23f, .68f),
                Set(print, "mode", 0), Set(print, "bayerSizeIndex", 1),
                Set(particle, "directionMode", 1), Set(particle, "center", -.2f, 1.3f),
                Set(zoom, "focusMode", 1), Set(zoom, "focusOffset", -2));
            using var binding = plan.Bind(camera);
            var channel = Sample(binding, levels, 15);
            Assert.True(HoPostFields.ActiveInMode(channel, "channelGamma"));
            Assert.False(HoPostFields.ActiveInMode(channel, "gamma"));
            Assert.AreEqual(1.8f, channel.parameters2.z);
            Assert.AreEqual(levels.parameters0, channel.parameters0);
            var fill = Sample(binding, gradient, 15);
            Assert.True(HoPostFields.ActiveInMode(fill, "endOffset"));
            Assert.True(HoPostFields.ActiveInMode(fill, "ellipseAspect"));
            Assert.AreEqual(new Vector4(.9f, .6f, .2f, .1f), fill.parameters3);
            Assert.AreEqual(new Vector4(-.6f, .3f, 1, 0), fill.parameters4);
            var shape = Sample(binding, glass, 15);
            Assert.True(HoPostFields.ActiveInMode(shape, "polygonSides"));
            Assert.AreEqual(new Vector4(.5f, .5f, .23f, .68f), shape.parameters0);
            Assert.AreEqual(7, shape.parameters1.w);
            Assert.True(HoPostFields.ActiveInMode(Sample(binding, print, 15), "bayerSizeIndex"));
            Assert.True(HoPostFields.ActiveInMode(Sample(binding, particle, 15), "center"));
            var focus = Sample(binding, zoom, 15);
            Assert.True(HoPostFields.ActiveInMode(focus, "focusOffset"));
            Assert.AreEqual(-2, focus.bokehZoomFocusOffset);
        }

        [Test]
        public void LegacyUnsetSlotsDescribeTheValuesActuallyUsedForRendering()
        {
            var gradient = HoPostLayer.Create(HoPostEffect.Gradient);
            var logo = HoPostLayer.Create(HoPostEffect.LogoOverlay);
            var sky = HoPostLayer.Create(HoPostEffect.SkyTyndall);
            gradient.parameters2 = gradient.parameters5 = logo.parameters7 = default;
            sky.parameters5.y = 2;
            Assert.AreEqual(.0001f, Field(logo, "logo8Size").Read(logo).x);
            Assert.AreEqual(.01f, Field(gradient, "resolutionScale").Read(gradient).x);
            Assert.AreEqual(.05f, Field(gradient, "ellipseAspect").Read(gradient).x);
            Assert.AreEqual(new Vector4(.0001f, .0001f, 0, 0), Field(gradient, "scale").Read(gradient));
            var blur = Set(sky, "blurPx", .5f);
            blur.clips[0].fadeIn = 10;
            var plan = Compile(new() { sky }, blur);
            Assert.True(plan.TryEvaluate(15, sky.Id, "blurPx", out Vector4 midway));
            Assert.AreEqual(1, midway.x);
            Assert.AreEqual(2, sky.parameters5.y);
            Assert.IsNull(Field(logo, "logo9Size"));
        }

        [Test]
        public void BadDiscreteKeysAndStructuralSettingsFailBeforeBinding()
        {
            var layer = HoPostLayer.Create(HoPostEffect.Glass);
            var list = new List<HoPostLayer> { layer };
            foreach (var invalid in new[] { Set(layer, "polygonSides", 3.5f), Set(layer, "shape", 3),
                         Set(layer, "size", .1f), Set(layer, "quality", 0), Set(layer, "passIndex", 1) })
                Assert.Throws<FormatException>(() => Compile(list, invalid));
            var step = Set(layer, "shape", 0);
            step.clips[0].to = new[] { 2f };
            Assert.Throws<FormatException>(() => Compile(list, step));
        }
    }
}
