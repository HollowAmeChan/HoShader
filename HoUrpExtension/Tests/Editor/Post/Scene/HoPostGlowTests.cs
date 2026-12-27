using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;

namespace HoUrpExtension.Tests
{
    public sealed partial class HoPostPipelineTests
    {
        [TestCase(1, 0), TestCase(3, 17), TestCase(6, 105)]
        public void StarProfileKeepsChannelEnergyAndNeutralGray(int axes, int angle)
        {
            var layer = HoPostLayer.Create(HoPostEffect.Glow);
            layer.parameters0.w = 2;
            layer.parameters2 = new Vector4(axes, angle, 0, 0);
            layer.parameters3 = new Vector4(1, 24, 2, 0);
            var lens = Keep(new Material(Shader.Find(HoPostCatalog.Get(layer.effect).ShaderName)));
            lens.EnableKeyword("HO_POST_STAR_PROFILE");
            var impulse = new Color[Width * Height];
            int center = Width / 2 + (Height / 2) * Width;
            impulse[center] = new Color(16, 16, 16, 1);
            var input = Texture(impulse);
            var empty = Solid(Color.clear);
            Color[] Rays(float decay, float dispersion)
            {
                layer.parameters3.z = decay;
                layer.parameters3.w = dispersion;
                ColorEffects.ApplyLayerProperties(layer, lens);
                lens.SetFloat("_Radius", layer.parameters3.y);
                return Draw(lens, input, empty, empty, empty, passIndex: 2);
            }
            Vector3 Measure(Color[] pixels, bool gray)
            {
                Vector3 energy = default, moment = default;
                float chroma = 0;
                for (int i = 0; i < pixels.Length; ++i)
                {
                    Color pixel = pixels[i];
                    var rgb = new Vector3(pixel.r, pixel.g, pixel.b);
                    float x = i % Width - Width / 2;
                    float y = i / Width - Height / 2;
                    energy += rgb;
                    moment += rgb * (x * x + y * y);
                    chroma = Mathf.Max(chroma, Mathf.Max(Mathf.Abs(pixel.r - pixel.g), Mathf.Abs(pixel.b - pixel.g)));
                }
                for (int c = 0; c < 3; ++c)
                    Assert.AreEqual(16, energy[c], 16 * .02f, "Integrated channel " + c);
                if (gray) Assert.That(chroma, Is.LessThan(.0001f));
                else Assert.That(chroma, Is.GreaterThan(.01f));
                return moment;
            }
            var longTail = Measure(Rays(0, 0), true);
            var shortTail = Measure(Rays(8, 0), true);
            Assert.Greater(longTail.x, shortTail.x * 2);
            var spectrum = Measure(Rays(2, 1), false);
            Assert.Greater(spectrum.x, spectrum.y);
            Assert.Greater(spectrum.y, spectrum.z);
            layer.parameters3.y = 0;
            var zero = Rays(2, 1);
            for (int i = 0; i < zero.Length; ++i)
                if (Mathf.Abs(zero[i].r - impulse[i].r) > .001f || Mathf.Abs(zero[i].b - impulse[i].b) > .001f)
                    Assert.Fail("Zero length must sample only the center at " + i);
        }

        [Test]
        public void StarEnhancementCanBeSwitchedOffAndSampledWithoutChangingTheOriginalLayer()
        {
            var layer = HoPostLayer.Create(HoPostEffect.Glow);
            layer.intensity = 1;
            layer.parameters0 = new Vector4(0, .05f, 2, 2);
            layer.parameters1 = new Vector4(1, 0, 0, 1);
            var light = HoPostLayer.Create(HoPostEffect.StageGrade);
            light.parameters4 = new Vector4(.5f, .5f, .04f, .04f);
            light.parameters6.w = 4;
            var stack = PostStack(light, layer);
            camera.backgroundColor = Color.black;
            stack.Enable.Override(true);
            var original = Render();
            layer.parameters3.x = 1;
            var enhanced = Render();
            int center = Width / 2 + (Height / 2) * Width;
            Assert.That(Vector4.Distance(original[center], enhanced[center]), Is.GreaterThan(.01f));
            var script = new HoPostTimeline
            {
                tracks = new[] { PostTrack(layer, "starLengthPx", 10), PostTrack(layer, "starDispersion", 1),
                    PostTrack(layer, "starAttenuation", 1), PostTrack(layer, "diffusionEV", -1) }
            };
            using (var clock = script.Compile(stack).Bind(camera))
            {
                clock.SetFrame(45);
                var animated = Render();
                Assert.Greater(Vector4.Distance(animated[center], enhanced[center]), .01f);
                clock.SetFrame(5);
                SameImage(enhanced, Render(), "Seek back to the enhanced defaults");
                Assert.AreEqual(0, layer.parameters3.w);
            }
            layer.parameters3.x = 0;
            SameImage(original, Render(), "Original star profile restored", .0001f);
        }


        [TestCase(.5f)]
        [TestCase(2f)]
        public void CameraKeepsGlowLengthAndDiffusionIndependentOfTheLastCompositeRadius(float radius)
        {
            var light = HoPostLayer.Create(HoPostEffect.StageGrade);
            light.parameters4 = new Vector4(.5f, .5f, .03125f, .03125f);
            light.parameters6.w = 6;
            var halo = HoPostLayer.Create(HoPostEffect.Glow);
            halo.parameters0 = new Vector4(.3f, 0, radius, 2);
            halo.parameters1.x = 1;
            halo.parameters2 = new Vector4(1, 0, 0, 0);
            halo.parameters3 = new Vector4(1, 0, 1.5f, 0);
            halo.intensity = 0;
            var stack = PostStack(light, halo);
            camera.backgroundColor = Color.black;
            stack.Enable.Override(true);
            var source = Render();
            halo.intensity = 1;
            Vector2 Variance()
            {
                var pixels = Render();
                Vector2 moment = default;
                float total = 0;
                for (int i = 0; i < source.Length; ++i)
                {
                    float delta = Mathf.Max(0, pixels[i].r - source[i].r);
                    float x = i % Width + .5f - Width * .5f, y = i / Width + .5f - Height * .5f;
                    moment += new Vector2(x * x, y * y) * delta;
                    total += delta;
                }
                Assert.Greater(total, 1);
                return moment / total;
            }
            var dot = Variance();
            var script = new HoPostTimeline { tracks = new[] { PostTrack(halo, "starLengthPx", 40) } };
            using var playback = script.Compile(stack).Bind(camera);
            playback.SetFrame(30);
            var streak = Variance();
            Assert.That(streak.x - dot.x, Is.GreaterThan(100), "40px horizontal streak");
            Assert.That(streak.y, Is.EqualTo(dot.y).Within(1), "Length must not change the perpendicular spread");
            playback.SetFrame(60);
            Assert.That(Vector2.Distance(Variance(), dot), Is.LessThan(.01f));
            halo.parameters0.w = 0;
            playback.Replace(new HoPostTimeline { tracks = new[] { PostTrack(halo, "diffusionEV", 1) } });
            var ordinary = Variance();
            playback.SetFrame(30);
            var wider = Variance();
            Assert.That(wider.x, Is.GreaterThan(ordinary.x + 1));
            Assert.That(wider.y, Is.GreaterThan(ordinary.y + 1));
            Assert.AreEqual(0, halo.parameters2.z);
            Assert.AreEqual(0, halo.parameters3.y);
        }

    }
}
