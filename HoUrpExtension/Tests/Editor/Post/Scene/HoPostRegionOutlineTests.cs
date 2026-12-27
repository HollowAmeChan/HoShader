using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;

namespace HoUrpExtension.Tests
{
    public sealed partial class HoPostPipelineTests
    {
        Color[] OutlineImage(Color[] coverage, Vector4 widths, Color input)
        {
            var material = Keep(new Material(Shader.Find(HoPostCatalog.Get(HoPostEffect.RegionOutline).ShaderName)));
            material.SetVector("_LayerParams0", widths);
            material.SetVector("_LayerParams1", new Vector4(.25f, .5f, 4, 1));
            material.SetVector("_LayerColor", new Vector4(2, .5f, .125f, 1));
            material.SetFloat("_Intensity", 1);
            material.SetFloat("_LayerBlendMode", 0);
            var clear = Texture2D.blackTexture;
            var rows = Draw(material, Texture(coverage), clear, clear, clear, passIndex: 1);
            material.SetTexture("_HoPostContourRows", Texture(rows));
            return Draw(material, Solid(input), clear, clear, clear, passIndex: 2);
        }

        [Test]
        public void RegionOutlineResolvesSeparateInnerAndOuterBandsInPixelsWithoutFrameEdges()
        {
            var pixels = new Color[Width * Height];
            Color input = new Color(.125f, 2, .5f, .25f);
            Color main = new Color(2, .5f, .125f, input.a), second = new Color(.25f, .5f, 4, input.a);
            for (int i = 0; i < pixels.Length; ++i)
                pixels[i] = i % Width < 64 ? Color.white : Color.black;
            var actual = OutlineImage(pixels, new Vector4(2, -1, 4, 2), input);
            var expected = new Color[pixels.Length];
            for (int i = 0; i < pixels.Length; ++i)
            {
                int x = i % Width;
                expected[i] = x >= 62 && x < 64 ? main : x >= 64 && x < 68 ? second : input;
            }
            SameImage(expected, actual, "Inside two pixels and outside four pixels");
            for (int i = 0; i < pixels.Length; ++i)
            {
                pixels[i] = i / Width < 64 ? Color.white : Color.black;
                expected[i] = i / Width is 63 or 64 ? main : input;
            }
            SameImage(expected, OutlineImage(pixels, new Vector4(2, 0, 2, 0), input), "Main above secondary");
        }

        [Test]
        public void RegionOutlineCoversDiagonalDistanceFractionalEdgesAndUniformMasks()
        {
            var pixels = new Color[Width * Height];
            var input = new Color(.25f, .5f, .75f, .5f);
            int origin = 64 * Width + 80;
            var settings = new Vector4(1, 4.5f, 0, 0);
            var expected = new Color[pixels.Length];
            System.Array.Fill(expected, input);
            SameImage(expected, OutlineImage(pixels, settings, input), "No mask");
            pixels[origin] = Color.white;
            var radial = OutlineImage(pixels, settings, input);
            for (int y = 0; y < Height; ++y)
            for (int x = 0; x < Width; ++x)
            {
                float d = new Vector2(x - 80, y - 64).magnitude;
                float amount = Mathf.Clamp01(1 - Mathf.Abs(d - 5));
                expected[y * Width + x] = Color.Lerp(input, new Color(2, .5f, .125f, input.a), amount);
            }
            SameImage(expected, radial, "One-pixel ring through the 3,4,5 triangle", .002f);
            pixels[origin] = new Color(.25f, 0, 0, 1);
            var soft = OutlineImage(pixels, new Vector4(1, 0, 0, 0), input);
            Assert.That(soft[origin].r, Is.EqualTo(Mathf.Lerp(input.r, 2, .75f)).Within(.002));
            System.Array.Fill(pixels, Color.white);
            System.Array.Fill(expected, input);
            SameImage(expected, OutlineImage(pixels, new Vector4(16, -8, 16, 8), input), "No frame border");
        }

        [Test]
        public void RegionOutlineWithoutRegionInputsDoesNotChangeTheCamera()
        {
            var layer = HoPostLayer.Create(HoPostEffect.RegionOutline);
            var stack = PostStack(layer);
            var baseline = Render();
            stack.Enable.Override(true);
            SameImage(baseline, Render(), "Region feature missing");
            layer.invertMask = true;
            SameImage(baseline, Render(), "Inversion cannot create coverage");
            layer.useMask = false;
            Assert.IsFalse(layer.IsActive);
            SameImage(baseline, Render(), "Mask switch off");
        }
    }
}
