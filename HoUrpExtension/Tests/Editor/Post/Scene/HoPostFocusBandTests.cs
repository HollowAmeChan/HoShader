using NUnit.Framework;
using UnityEngine;

namespace HoUrpExtension.Tests
{
    public sealed partial class HoPostPipelineTests
    {
        Material BandLens()
        {
            Material lens = Material("DepthOfField");
            lens.EnableKeyword("HO_POST_FOCUS_BAND");
            lens.SetVector("_LayerParams0", new Vector4(1, 10, 50, 5));
            lens.SetVector("_LayerParams1", new Vector4(4, 18, 8, 1));
            lens.SetVector("_LayerParams6", new Vector4(1, 1, 2, 0));
            lens.SetVector("_LayerParams7", new Vector4(2, 4, .75f, 1));
            return lens;
        }

        [Test]
        public void FocusBandDistancesBoundSignedRadiusOnBothSides()
        {
            var lens = BandLens();
            var depths = new Color[Width * Height];
            float[] distances = { 2, 7, 8, 9, 10, 11, 12, 13, 14, 16, 25 };
            float[] expected = { -.75f, -.75f, -.375f, 0, 0, 0, 0, .25f, .5f, 1, 1 };
            for (int i = 0; i < depths.Length; i++)
                depths[i] = new Color(.5f, .5f, 1, distances[i % Width % distances.Length]);
            var depth = Texture(depths);
            var empty = Solid(Color.clear);
            var radius = Draw(lens, empty, depth, empty, empty, passIndex: 1);
            for (int i = 0; i < expected.Length; i++)
                Assert.That(radius[i].r, Is.EqualTo(expected[i]).Within(.0001), "Depth " + distances[i]);
            lens.SetVector("_LayerParams7", new Vector4(0, 0, 0, 0));
            var disabled = Draw(lens, empty, depth, empty, empty, passIndex: 1);
            for (int i = 0; i < expected.Length; i++)
                Assert.That(disabled[i].r, Is.Zero);
        }

        [TestCase(false), TestCase(true)]
        public void FocusBandForegroundCoversOnlyMoreDistantPixelsWithinItsExtent(bool cached)
        {
            var lens = BandLens();
            var depths = new Color[Width * Height];
            var colors = new Color[depths.Length];
            var empty = Solid(Color.clear);
            int edge = Width / 2;
            for (int i = 0; i < depths.Length; i++)
            {
                int x = i % Width;
                depths[i] = new Color(.5f, .5f, 1, x < edge ? 3 : x < edge + 6 ? 10 : 40);
                colors[i] = x < edge ? Color.red : x < edge + 6 ? Color.green : Color.blue;
                colors[i].a = .375f;
            }
            var depth = Texture(depths);
            var source = Texture(colors);
            if (cached)
                lens.SetTexture("_HoPostDofRadius", Texture(Draw(lens, source, depth, empty, empty, passIndex: 1)));
            Color[] Filter(float extent)
            {
                lens.SetVector("_LayerParams6", new Vector4(1, 1, 2, extent));
                return Draw(lens, source, depth, empty, empty, passIndex: cached ? 2 : 0);
            }
            var original = Filter(0);
            SameImage(colors, original, "No crossing when disabled");
            var extended = Filter(3);
            int center = Height / 2 * Width + edge;
            Assert.That(extended[center].r, Is.InRange(.1f, .5f));
            Assert.Greater(extended[center].r, extended[center + 2].r);
            Assert.That(extended[center + 2].r, Is.GreaterThan(.01f));
            Assert.That(extended[center + 3].r, Is.LessThan(.0001f));
            Assert.That(extended[center + 5].b, Is.LessThan(.0001f), "Far blur crossed sharp band");
            Assert.That(extended[center - 1].g + extended[center - 1].b, Is.LessThan(.0001f));
            Assert.That(extended[center].a, Is.EqualTo(.375f).Within(.0001f));
            SameImage(original, Filter(0), "Disabled after use");
        }

        [TestCase(0f), TestCase(.375f)]
        public void FocusBandPreservesFocusedOutlineInDirectAndCachedPath(float slope)
        {
            var lens = BandLens();
            lens.SetVector("_LayerParams0", new Vector4(1, 3, 50, 5));
            lens.SetVector("_LayerParams6", new Vector4(1, .5f, 1, 3));
            Inputs(slope, out var colors, out var depth, out var outline);
            var source = Texture(colors);
            var empty = Solid(Color.clear);
            var direct = Draw(lens, source, depth, outline, empty);
            var radius = Draw(lens, source, depth, outline, empty, passIndex: 1);
            lens.SetTexture("_HoPostDofRadius", Texture(radius));
            var cached = Draw(lens, source, depth, outline, empty, passIndex: 2);
            AssertNoLeak(colors, direct);
            AssertNoLeak(colors, cached);
            SameImage(direct, cached, "Ho Post signed CoC paths", LeakTolerance);
        }
    }
}
