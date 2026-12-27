using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;

namespace HoUrpExtension.Tests
{
    public sealed partial class HoPostPipelineTests
    {
        Color[] DrawColor(HoPostLayer settings, Texture source, double seconds = 0)
        {
            var shader = Shader.Find(HoPostCatalog.Get(settings.effect).ShaderName);
            var material = Keep(new Material(shader));
            ColorEffects.ApplyLayerProperties(settings, material);
            if (HoPostClock.UsesShaderTime(settings.effect))
                material.SetVector(ColorShaderIDs.ClockId, new HoPostClock(this, seconds).ShaderValue);
            return Draw(material, source, Texture2D.blackTexture, Texture2D.blackTexture, Texture2D.blackTexture);
        }

        Texture2D CoordinateRamp()
        {
            var pixels = new Color[Width * Height];
            for (int i = 0; i < pixels.Length; ++i)
            {
                float u = (i % Width + .5f) / Width;
                float v = (i / Width + .5f) / Height;
                pixels[i] = new Color(u, v, u, v);
            }
            return Texture(pixels);
        }

        [Test]
        public void ChannelMixerSupportsNegativeRowsHdrAndAnIdentityMatrix()
        {
            var mixer = HoPostLayer.Create(HoPostEffect.RGBChannelSeparator);
            mixer.parameters0.x = 5;
            var input = Solid(new Color(2, .5f, .25f, .375f));
            SameImage(input.GetPixels(), DrawColor(mixer, input), "Identity");
            mixer.parameters1 = new Vector4(0, 1, -.5f, 0);
            mixer.parameters2 = new Vector4(0, 0, -1, 0);
            mixer.parameters3 = new Vector4(2, 0, 0, 0);
            var pixel = DrawColor(mixer, input)[0];
            Assert.That(pixel.r, Is.EqualTo(.375f).Within(.0001));
            Assert.That(pixel.g, Is.EqualTo(-.25f).Within(.0001));
            Assert.That(pixel.b, Is.EqualTo(4).Within(.0001));
            Assert.That(pixel.a, Is.EqualTo(.375f).Within(.0001));
            mixer.parameters0.x = 4;
            Assert.That(DrawColor(mixer, input)[0].b, Is.EqualTo(.375f).Within(.0001), "Original alpha mode");
        }

        [Test]
        public void SignedRadialLensKeepsItsOffCenterAnchorAndBothWarpDirections()
        {
            var lens = HoPostLayer.Create(HoPostEffect.Fisheye);
            lens.parameters1.z = 1;
            var input = CoordinateRamp();
            int center = Height / 2 * Width + Width / 4;
            int probe = center + 30;
            lens.parameters2 = new Vector4(input.GetPixels()[center].r, input.GetPixels()[center].g, 0, 1);
            var neutral = DrawColor(lens, input);
            SameImage(input.GetPixels(), neutral, "Zero strength");
            lens.parameters2.z = -.75f;
            var inward = DrawColor(lens, input);
            lens.parameters2.z = 1;
            var outward = DrawColor(lens, input);
            Assert.That(inward[probe].r, Is.LessThan(neutral[probe].r - .01f));
            Assert.That(outward[probe].r, Is.GreaterThan(neutral[probe].r + .01f));
            Assert.AreEqual(neutral[center].r, outward[center].r, .001f);
            Assert.AreEqual(neutral[center].r, inward[center].r, .001f);
            Assert.AreEqual(neutral[probe + Width * 10].a, outward[probe + Width * 10].a, .001f);
        }

        [TestCase(.0f, .1f, .6f, 2, 1)]
        [TestCase(.02f, .4f, .25f, 4, 4)]
        [TestCase(.0f, .0f, .95f, 1, .25f)]
        public void AdjustableToneCurveIsMonotoneAndPreservesRatios(float black, float toe, float shoulder, float dark, float bright)
        {
            var tone = HoPostLayer.Create(HoPostEffect.ToonMap);
            tone.parameters0.x = 3;
            tone.parameters1 = new Vector4(black, toe, shoulder, dark);
            tone.parameters2.x = bright;
            var ramp = new Color[Width * Height];
            for (int i = 0; i < ramp.Length; ++i)
            {
                int x = i % Width;
                float value = x <= 100 ? x / 100f : (x - 100) * .5f + 1;
                ramp[i] = new Color(value, value * .5f + black * .5f, value * .25f + black * .75f, .375f);
            }
            var outputPixels = DrawColor(tone, Texture(ramp));
            float last = 0;
            for (int i = 0; i < Width; ++i)
            {
                var result = outputPixels[i];
                Assert.That(result.r, Is.InRange(last - .0005f, 1.0001f));
                Assert.AreEqual(result.r * .5f, result.g, .001f);
                Assert.AreEqual(result.r * .25f, result.b, .001f);
                Assert.AreEqual(.375f, result.a, .0001f);
                float linear = ramp[i].r - black;
                if (linear >= toe && linear <= shoulder)
                    Assert.AreEqual(linear, result.r, .001f);
                if (linear <= 0) Assert.AreEqual(0, result.r, .001f);
                last = result.r;
            }
            Assert.Greater(last, shoulder);
        }

        static float MaxDifference(Color[] first, Color[] second)
        {
            float max = 0;
            for (int i = 0; i < first.Length; ++i)
                max = Mathf.Max(max, Vector4.Distance(first[i], second[i]));
            return max;
        }

        [Test]
        public void ThreeWaySplitHasIndependentVectorsAndGatedTiming()
        {
            var split = HoPostLayer.Create(HoPostEffect.RGBSplit);
            split.parameters0 = new Vector4(2, 1, 0, 0);
            split.parameters1 = new Vector4(0, 90, 180, 2);
            split.parameters2 = new Vector4(3, .5f, 0, 8);
            var input = CoordinateRamp();
            var pixels = input.GetPixels();
            int center = Width / 2 + Height / 2 * Width;
            var result = DrawColor(split, input);
            Assert.AreEqual(pixels[center + 8].r, result[center].r, .0005f);
            Assert.AreEqual(pixels[center + 8 * Width].g, result[center].g, .0005f);
            Assert.AreEqual(pixels[center - 8].b, result[center].b, .0005f);
            Assert.AreEqual(pixels[center].a, result[center].a, .0005f);
            SameImage(pixels, DrawColor(split, input, .25), "End of duty cycle");
            split.parameters2.z = 150;
            var second = DrawColor(split, input, .51);
            Assert.Greater(MaxDifference(result, second), .01f);
            SameImage(second, DrawColor(split, input, .51), "Same time and seed", 1e-6f);
            split.parameters2.x += 1;
            Assert.Greater(MaxDifference(second, DrawColor(split, input, .51)), .001f);
            split.parameters0.x = 1;
            var radial = DrawColor(split, input, .51);
            split.parameters2 = Vector4.zero;
            SameImage(radial, DrawColor(split, input, 4), "Static radial mode");
        }

        [TestCase(1), TestCase(2)]
        public void GlitchModesAreRepeatableAtAnyTimeAndPreserveAlpha(int mode)
        {
            var glitch = HoPostLayer.Create(HoPostEffect.GlitchArt);
            glitch.parameters2 = new Vector4(mode, 4, .5f, 5);
            glitch.intensity = 1;
            var input = CoordinateRamp();
            var pixels = input.GetPixels();
            var active = DrawColor(glitch, input, .51);
            Assert.Greater(MaxDifference(active, pixels), .015f);
            Assert.Greater(MaxDifference(active, DrawColor(glitch, input, 0)), .005f);
            SameImage(pixels, DrawColor(glitch, input, .7), "Silent portion of the interval");
            SameImage(active, DrawColor(glitch, input, .51), "Seek back to the same seed", 1e-6f);
            glitch.parameters2.w = 41;
            Assert.Greater(MaxDifference(active, DrawColor(glitch, input, .51)), .001f);
            for (int i = 0; i < active.Length; ++i)
                if (Mathf.Abs(active[i].a - pixels[i].a) > .001f) Assert.Fail("Unexpected alpha shift at " + i);
            if (mode == 2)
            {
                glitch.parameters5.x = 0;
                var noDecay = DrawColor(glitch, input, .1);
                glitch.parameters5.x = 5;
                Assert.Greater(MaxDifference(noDecay, pixels), 4 * MaxDifference(DrawColor(glitch, input, .1), pixels));
            }
            glitch.parameters2 = Vector4.zero;
            var original = DrawColor(glitch, input, 1.25);
            glitch.parameters3 = glitch.parameters4 = glitch.parameters5 = Vector4.zero;
            SameImage(original, DrawColor(glitch, input, 1.25), "Existing combined glitch");
        }

        [Test]
        public void SoftDiffusionSmoothsLowContrastPreservesHardBoundariesAndHasNoImplicitMask()
        {
            var layer = HoPostLayer.Create(HoPostEffect.SoftDiffusion);
            layer.parameters0 = new Vector4(3, .3f, 1, 1);
            layer.parameters1.x = 0;
            layer.useMask = true;
            Assert.IsFalse(layer.SupportsMask);
            Assert.AreEqual(HoPostInputs.None, new HoPostRuntimeLayer(layer, null).inputs);
            int center = Width * Height / 2 + Width / 4;
            var pixels = new Color[Width * Height];
            for (int i = 0; i < pixels.Length; ++i)
            {
                float value = i % Width < Width / 2 ? .2f : 4;
                pixels[i] = new Color(value, value, value, .25f);
            }
            pixels[center] = new Color(.25f, .25f, .25f, .25f);
            var input = Texture(pixels);
            var result = DrawColor(layer, input);
            Assert.That(result[center].r, Is.InRange(.2f, .23f));
            Assert.AreEqual(.25f, result[center].a, .0001f);
            Assert.AreEqual(.2f, result[Width / 2 - 1].r, .001f);
            Assert.AreEqual(4, result[Width / 2].r, .001f);
            layer.parameters1.x = 1;
            Assert.Greater(DrawColor(layer, input)[center].r, result[center].r);
            layer.parameters0.x = 0;
            SameImage(pixels, DrawColor(layer, input), "Zero radius");
            layer.parameters0.x = 5;
            layer.parameters0.w = 0;
            SameImage(pixels, DrawColor(layer, input), "Zero mix");
            layer.parameters0.w = 1;
            layer.parameters0.y = 0;
            SameImage(pixels, DrawColor(layer, input), "Zero threshold");
        }


        [Test]
        public void EmissiveScanlinesPreserveHdrAlphaMeanEnergyAndRegion()
        {
            var layer = HoPostLayer.Create(HoPostEffect.VHS);
            layer.parameters0.x = 3;
            layer.parameters2 = new Vector4(8, .1875f, -2, 2);
            layer.color = new Color(.5f, .25f, 0, 1);
            var input = Solid(new Color(2, 1, 4, .375f));
            var frame = DrawColor(layer, input);
            foreach (double time in new[] { 0, .1, .19375, .5 })
            {
                var image = DrawColor(layer, input, time);
                float mean = 0;
                for (int y = 0; y < Height; ++y)
                {
                    var c = image[y * Width];
                    mean += c.r - 2;
                    Assert.That(c.g, Is.EqualTo(.5f * c.r).Within(.001));
                    Assert.That(c.b, Is.EqualTo(4).Within(.001));
                    Assert.That(c.a, Is.EqualTo(.375f).Within(.001));
                }
                Assert.That(mean / Height, Is.EqualTo(.1875f).Within(.001));
                if (time == .5) SameImage(frame, image, "One cycle");
            }
            layer.parameters3 = new Vector4(.25f, .75f, .05f, 0);
            var limited = DrawColor(layer, input);
            for (int y = 0; y < Height; ++y)
                if (y < Height / 4 || y >= Height * 3 / 4)
                    Assert.That(limited[y * Width].r, Is.EqualTo(2));
            layer.parameters2.w = 0;
            SameImage(input.GetPixels(), DrawColor(layer, input), "No extra light");
        }

        [Test]
        public void StageScreenRecipeRetimesFourLayersAndReturnsToTheUntouchedSource()
        {
            var scan = HoPostLayer.Create(HoPostEffect.VHS);
            scan.parameters0.x = 3;
            var glow = HoPostLayer.Create(HoPostEffect.Glow);
            var split = HoPostLayer.Create(HoPostEffect.RGBSplit);
            split.parameters0.x = 2;
            var noise = HoPostLayer.Create(HoPostEffect.GlitchArt);
            noise.parameters2.x = 2;
            scan.intensity = glow.intensity = split.intensity = noise.intensity = 0;
            var stack = PostStack(scan, glow, split, noise);
            stack.Enable.Override(true);
            var baseline = Render();
            var script = new HoPostTimeline { tracks = new[]
            {
                PostTrack(scan, "intensity", 1), PostTrack(scan, "tintLinear", .2f, .6f, 1),
                PostTrack(scan, "pitchPx", 8), PostTrack(scan, "emission", 1.5f), PostTrack(scan, "speed", 1),
                PostTrack(glow, "intensity", .4f), PostTrack(glow, "threshold", .7f),
                PostTrack(glow, "diffusionEV", .5f), PostTrack(glow, "tintLinear", .3f, .7f, 1),
                PostTrack(split, "intensity", .2f), PostTrack(split, "distancePx", 6),
                PostTrack(noise, "intensity", .12f), PostTrack(noise, "seed", 17)
            }};
            using var playback = HoPostTimeline.Parse(JsonUtility.ToJson(script)).Compile(stack).Bind(camera);
            playback.SetFrame(30);
            var first = Render();
            playback.SetFrame(40);
            var moved = Render();
            float change = 0, motion = 0;
            for (int i = 0; i < first.Length; i++)
            {
                change = Mathf.Max(change, Vector4.Distance(first[i], baseline[i]));
                motion = Mathf.Max(motion, Vector4.Distance(first[i], moved[i]));
            }
            Assert.That(change, Is.GreaterThan(.05f));
            Assert.That(motion, Is.GreaterThan(.05f));
            playback.SetFrame(60);
            SameImage(baseline, Render(), "Disabled after shot");
            playback.Sample(1);
            SameImage(first, Render(), "Seek to the same exact shot");
            Assert.That(scan.intensity, Is.Zero);
            Assert.That(glow.intensity, Is.Zero);
            Assert.That(split.intensity, Is.Zero);
            Assert.That(noise.intensity, Is.Zero);
        }

    }
}
