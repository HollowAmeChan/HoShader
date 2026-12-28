using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine;

namespace HoUrpExtension.Tests
{
    public sealed partial class HoPostPipelineTests
    {
        [Test]
        public void OpticalPipeline_PackedColorRequiresBothOptInAndPackedInput()
        {
            var volume = Keep(ScriptableObject.CreateInstance<HoPostVolume>());
            Assert.False(volume.PreservePackedHdr.value);
            var desc = new TextureDesc(192, 128) { colorFormat = GraphicsFormat.B10G11R11_UFloatPack32 };
            HoPostTextures.EnsureHdrTextureDesc(ref desc, true);
            Assert.That(desc.colorFormat, Is.EqualTo(GraphicsFormat.B10G11R11_UFloatPack32));
            HoPostTextures.EnsureHdrTextureDesc(ref desc);
            Assert.That(desc.colorFormat, Is.EqualTo(GraphicsFormat.R16G16B16A16_SFloat));
            desc.colorFormat = GraphicsFormat.R8G8B8A8_UNorm;
            HoPostTextures.EnsureHdrTextureDesc(ref desc, true);
            Assert.That(desc.colorFormat, Is.EqualTo(GraphicsFormat.R16G16B16A16_SFloat));
        }

        [Test]
        public void OpticalPipeline_DiscRadiusKeepsPhysicalSignWithoutChangingClassicFilter()
        {
            var lens = BandLens();
            lens.DisableKeyword("HO_POST_FOCUS_BAND");
            lens.SetVector("_LayerParams3", Vector4.one);
            var empty = Solid(Color.clear);
            var depths = new Color[Width * Height];
            for (int i = 0; i < depths.Length; ++i)
                depths[i] = new Color(.5f, .5f, 1, 5 * (1 + i % 3));
            var depth = Texture(depths);
            var classic = Draw(lens, empty, depth, empty, empty, passIndex: 1);
            Assert.Greater(classic[0].r, 0);
            Assert.That(classic[1].r, Is.EqualTo(0).Within(.0001f));
            Assert.Greater(classic[2].r, 0);
            lens.SetVector("_LayerParams8", new Vector4(1, 0, 0, 0));
            var split = Draw(lens, empty, depth, empty, empty, passIndex: 1);
            Assert.That(split[0].r, Is.EqualTo(-classic[0].r).Within(.0001f));
            Assert.That(split[1].r, Is.EqualTo(0).Within(.0001f));
            Assert.That(split[2].r, Is.EqualTo(classic[2].r).Within(.0001f));
            Assert.AreEqual(7, lens.FindPass("Ho Post DoF Disc Compose"));

            // The cached conventional path is also the fallback for missing MRT.
            var pattern = new Color[depths.Length];
            for (int i = 0; i < depths.Length; ++i)
                pattern[i] = (i % Width) % 3 == 0 ? Color.red : Color.blue;
            var source = Texture(pattern);
            lens.SetTexture("_HoPostDofRadius", Texture(split));
            var fallback = Draw(lens, source, depth, empty, empty, passIndex: 2);
            lens.SetVector("_LayerParams8", Vector4.zero);
            lens.SetTexture("_HoPostDofRadius", Texture(classic));
            SameImage(Draw(lens, source, depth, empty, empty, passIndex: 2), fallback, "Unsigned compatibility", LeakTolerance);
        }

        [Test]
        public void OpticalPipeline_CalibratedRadiusUsesObjectDistanceAndNearMagnification()
        {
            var lens = BandLens();
            lens.SetVector("_LayerParams8", new Vector4(1, .5f, 1.5f, 0));
            var depths = new Color[Width * Height];
            float[] metres = { 1, 5, 10, 20 };
            float[] expected = { -1, -.75f, 0, .25f };
            for (int i = 0; i < depths.Length; ++i)
                depths[i] = new Color(.5f, .5f, 1, metres[i % metres.Length]);
            var depth = Texture(depths);
            var empty = Solid(Color.clear);
            var result = Draw(lens, empty, depth, empty, empty, passIndex: 1);
            for (int i = 0; i < expected.Length; ++i)
                Assert.That(result[i].r, Is.EqualTo(expected[i]).Within(.0001f));
            lens.SetVector("_LayerParams4", Vector4.one);
            var conventional = Draw(lens, empty, depth, empty, empty, passIndex: 1);
            Assert.That(conventional[3].r, Is.EqualTo(1).Within(.0001f));
        }

        [Test]
        public void OpticalPipeline_DefaultsAndTimelineOnlyExposeActiveControls()
        {
            var dof = HoPostLayer.Create(HoPostEffect.DepthOfField);
            Assert.That(dof.parameters8, Is.EqualTo(Vector4.zero));
            Assert.False(HoPostLayer.Create(HoPostEffect.DepthFog).fogBeforeTransparents);
            Assert.False(HoPostLayer.Create(HoPostEffect.SphereFog).fogBeforeTransparents);
            dof.parameters0.x = 1;
            dof.parameters6.x = 1;
            Assert.True(HoPostFields.ActiveInMode(dof, "foregroundSpreadPx"));
            dof.parameters8.x = 1;
            Assert.False(HoPostFields.ActiveInMode(dof, "foregroundSpreadPx"));
            Assert.True(HoPostFields.ActiveInMode(dof, "nearClear"));
            dof.parameters8.y = .25f;
            Assert.False(HoPostFields.ActiveInMode(dof, "nearClear"));
            Assert.False(HoPostFields.ActiveInMode(dof, "blurCurve"));
            Assert.True(HoPostFields.ActiveInMode(dof, "maxRadius"));
            dof.parameters4.x = 1;
            Assert.True(HoPostFields.ActiveInMode(dof, "nearClear"));
            var glow = HoPostLayer.Create(HoPostEffect.Glow);
            glow.parameters0.w = 3;
            Assert.False(HoPostFields.ActiveInMode(glow, "starCount"));
            Assert.True(HoPostFields.ActiveInMode(glow, "diffusionEV"));
        }

        [Test]
        public void OpticalPipeline_ExplicitPreGlowUsesOnlyUniqueEarlierSourcesInThisCamera()
        {
            var first = HoPostLayer.Create(HoPostEffect.Glow);
            first.parameters0 = new Vector4(0, 0, 12, 3);
            first.parameters1 = new Vector4(.25f, 0, 0, 1);
            first.parameters2 = new Vector4(0, 0, 0, 1);
            first.color = Color.white;
            first.intensity = 1;
            first.bindingKey = "key";
            var second = first.Duplicate();
            second.bindingKey = "fill";
            var lens = HoPostLayer.Create(HoPostEffect.StageGrade);
            lens.useMask = false;
            lens.intensity = 1;
            lens.shaderOverride = Shader.Find("Hidden/HoUrpExtension/Tests/PreGlow");
            Assert.IsNotNull(lens.shaderOverride);
            var stack = PostStack(lens);
            stack.Enable.Override(true);
            camera.backgroundColor = new Color(.5f, .5f, .5f, 1);
            int center = Width * (Height / 2) + Width / 2;
            float original = Render()[center].r;
            Assert.Greater(original, .1f);
            stack.layers.Override(new System.Collections.Generic.List<HoPostLayer> { first, second, lens });
            Color adjacent = Render()[center];
            Assert.That(adjacent.g, Is.EqualTo(original * 1.25f).Within(.008f));
            lens.preGlowKey = first.bindingKey;
            Color named = Render()[center];
            Assert.That(named.g, Is.EqualTo(original).Within(.003f));
            Assert.That(named.r, Is.EqualTo(adjacent.r).Within(.003f));
            Assert.That(named.b, Is.GreaterThan(adjacent.b));
            lens.preGlowKey = "missing";
            Assert.That(Render()[center].b, Is.EqualTo(0).Within(.002f), "No adjacent fallback");
            lens.preGlowKey = first.bindingKey;
            second.bindingKey = first.bindingKey;
            Assert.That(Render()[center].b, Is.EqualTo(0).Within(.002f), "Duplicate producers");
            second.bindingKey = "fill";
            stack.layers.Override(new System.Collections.Generic.List<HoPostLayer> { second, lens, first });
            // The two channels match when the source is unavailable. The last
            // additive pass changes both equally and leaves the difference zero.
            Assert.That(Render()[center].b, Is.EqualTo(0).Within(.002f), "A later layer cannot produce a prior input");
            stack.layers.Override(new System.Collections.Generic.List<HoPostLayer> { lens });
            Assert.That(Render()[center].b, Is.EqualTo(0).Within(.002f), "No stale handle");
        }

        [Test]
        public void OpticalPipeline_PyramidAddsEachLevelOnceAndHonoursHardThreshold()
        {
            var glow = HoPostLayer.Create(HoPostEffect.Glow);
            glow.parameters0 = new Vector4(0, 0, 12, 3);
            glow.parameters1 = new Vector4(.25f, 0, 0, 1);
            glow.parameters2 = new Vector4(0, 0, 0, 1);
            glow.color = Color.white;
            glow.intensity = 0;
            var stack = PostStack(glow);
            camera.backgroundColor = new Color(.5f, .5f, .5f, 1);
            stack.Enable.Override(true);
            var index = Width * (Height / 2) + Width / 2;
            var input = Render()[index];
            Assert.Greater(input.r, .1f);
            glow.intensity = 1;
            var one = Render()[index];
            glow.parameters2.w = 3;
            var three = Render()[index];
            Assert.That(one.r, Is.EqualTo(input.r * 1.25f).Within(.008f));
            Assert.That(three.r, Is.EqualTo(input.r * 1.75f).Within(.012f));
            Assert.That(three.a, Is.EqualTo(input.a).Within(.001f));
            glow.parameters0.x = 1;
            Assert.That(Render()[index].r, Is.EqualTo(input.r).Within(.001f));
        }
    }
}
