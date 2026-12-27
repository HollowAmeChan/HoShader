using System.Collections.Generic;
using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Track = HoUrpExtension.PostProcessing.HoPostTimeline.Track;
using Clip = HoUrpExtension.PostProcessing.HoPostTimeline.Clip;

namespace HoUrpExtension.Tests
{
    public sealed partial class HoPostPipelineTests
    {
        HoPostVolume PostStack(params HoPostLayer[] layers) => PostStack(out _, layers);

        HoPostVolume PostStack(out HoPostRendererFeature feature, params HoPostLayer[] layers)
        {
            var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
            feature = Keep(ScriptableObject.CreateInstance<HoPostRendererFeature>());
            renderer.rendererFeatures.Add(feature);
            SetPipeline(renderer);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.38f, .42f, .52f, 1);
            var owner = GameObject("Post playback source").AddComponent<Volume>();
            owner.isGlobal = true;
            owner.sharedProfile = Keep(ScriptableObject.CreateInstance<VolumeProfile>());
            var stack = owner.sharedProfile.Add<HoPostVolume>(true);
            stack.layers.Override(new List<HoPostLayer>(layers));
            return stack;
        }

        static Track PostTrack(HoPostLayer layer, string field, params float[] value) => new()
        {
            id = layer.Id + "." + field, layerId = layer.Id, field = field, effect = layer.effect.ToString(),
            clips = new[] { new Clip { id = "on", start = 30, end = 60, value = value } }
        };

        static void SameImage(Color[] expected, Color[] result, string message, float tolerance = .001f)
        {
            Assert.AreEqual(expected.Length, result.Length);
            float max = 0;
            for (int i = 0; i < result.Length; ++i)
                max = Mathf.Max(max, Vector4.Distance(expected[i], result[i]));
            Assert.That(max, Is.LessThan(tolerance), message);
        }

        [Test]
        public void PostClockControlsUntrackedGrainAndRepeatsArbitraryFrames()
        {
            var grade = HoPostLayer.Create(HoPostEffect.StageGrade);
            var grain = HoPostLayer.Create(HoPostEffect.GrainCustom);
            grain.parameters0 = new Vector4(1, 1, .1f, 1);
            grain.intensity = 1;
            var stack = PostStack(grade, grain);
            stack.Enable.Override(true);
            var script = new HoPostTimeline { tracks = new[] { PostTrack(grade, "exposureEV", 0) } };
            using var clock = script.Compile(stack).Bind(camera);
            clock.SetFrame(0);
            var frame0 = Render();
            clock.SetFrame(15);
            var frame15 = Render();
            float worst = 0;
            for (int i = 0; i < frame0.Length; i++)
                worst = Mathf.Max(worst, Vector4.Distance(frame0[i], frame15[i]));
            Assert.That(worst, Is.GreaterThan(.01f), "An untracked grain layer must advance with the same clock");
            clock.Sample(0);
            SameImage(frame0, Render(), "Rewind", 1e-6f);
            clock.Sample(.5);
            SameImage(frame15, Render(), "Seconds and frames", 1e-6f);
        }

        [Test]
        public void PostClockHoldUsesAbsoluteIntervalsAndRefreshesOnCutSeekAndUnbind()
        {
            var hold = HoPostLayer.Create(HoPostEffect.ChangeFrameRate);
            hold.parameters0.x = 12;
            hold.intensity = 1;
            var stack = PostStack(hold);
            stack.Enable.Override(true);
            var script = new HoPostTimeline { tracks = new[] { PostTrack(hold, "intensity", 1) } };
            using var clock = script.Compile(stack).Bind(camera);
            camera.backgroundColor = Color.red;
            var red = Render();
            Assert.That(red[0].r, Is.GreaterThan(.9f));
            camera.backgroundColor = Color.blue;
            clock.Sample(.08);
            SameImage(red, Render(), "Hold in the first interval");
            clock.Sample(1.0 / 12);
            var blue = Render();
            Assert.That(blue[0].b, Is.GreaterThan(.9f));
            camera.backgroundColor = Color.red;
            clock.Sample(.15);
            SameImage(blue, Render(), "Keep frame until next interval");
            clock.Sample(.1);
            SameImage(red, Render(), "Rewind within interval");
            camera.backgroundColor = Color.blue;
            CameraOutput.HoCameraHistory.Cut(camera);
            SameImage(blue, Render(), "Cut at the same time");
            camera.backgroundColor = Color.red;
            clock.Replace(script);
            SameImage(red, Render(), "New plan at the same time");
            camera.backgroundColor = Color.blue;
            clock.Dispose();
            SameImage(blue, Render(), "Return to live time");
        }

        [Test]
        public void StageGradeRetainsHdrAndAlphaAndBothLampsHaveIndependentCenters()
        {
            var layer = HoPostLayer.Create(HoPostEffect.StageGrade);
            Assert.IsFalse(layer.NeedsMask);
            var material = Keep(new Material(Shader.Find(HoPostCatalog.Get(layer.effect).ShaderName)));
            var clear = Solid(Color.clear);
            Color[] Grade(Texture source)
            {
                ColorEffects.ApplyLayerProperties(layer, material);
                return Draw(material, source, clear, clear, clear);
            }
            int left = Height / 2 * Width + Width / 4;
            int right = Height / 2 * Width + Width * 3 / 4;
            var hdr = Solid(new Color(4, 2, .5f, .25f));
            SameImage(hdr.GetPixels(), Grade(hdr), "Neutral HDR");
            layer.parameters0.x = 1;
            var bright = Grade(hdr)[left];
            Assert.That(bright.r, Is.EqualTo(8).Within(.001));
            Assert.That(bright.g, Is.EqualTo(4).Within(.001));
            Assert.That(bright.a, Is.EqualTo(.25f).Within(.0001));
            layer.parameters0.x = 0;
            layer.parameters4 = new Vector4(.25f, .5f, .12f, .12f);
            layer.parameters5 = new Vector4(.75f, .5f, .12f, .12f);
            layer.parameters6 = new Vector4(1, 0, 0, 2);
            layer.parameters8 = new Vector4(0, 0, 1, 3);
            var light = Grade(clear);
            Assert.That(light[left].r, Is.GreaterThan(1.95f));
            Assert.That(light[left].b, Is.LessThan(.0001));
            Assert.That(light[right].r, Is.LessThan(.0001));
            Assert.That(light[right].b, Is.GreaterThan(2.95f));
            Assert.That(light[left].a, Is.Zero);
            layer.parameters10.z = 1;
            SameImage(hdr.GetPixels(), Grade(hdr), "Protect existing peaks");
            layer.parameters6.w = layer.parameters8.w = 0;
            layer.parameters1.x = 2;
            layer.parameters2.y = 3;
            layer.parameters3.z = 4;
            var low = Grade(Solid(new Color(.005f, .005f, .005f)))[left];
            var mid = Grade(Solid(new Color(.195f, .195f, .195f)))[left];
            var high = Grade(Solid(Color.white))[left];
            Assert.That(low.r, Is.EqualTo(.01f).Within(.0001));
            Assert.That(mid.g, Is.EqualTo(.585f).Within(.0001));
            Assert.That(high.b, Is.EqualTo(4).Within(.0001));
        }

        [Test]
        public void StageGradeSamplesNamedParametersAndUnmaskedPassNeedsNoSceneData()
        {
            var layer = HoPostLayer.Create(HoPostEffect.StageGrade);
            var runtime = new HoPostRuntimeLayer(layer, null);
            Assert.That(runtime.inputs, Is.EqualTo(HoPostInputs.None));
            var stack = PostStack(layer);
            stack.Enable.Override(true);
            var baseline = Render();
            var timeline = new HoPostTimeline
            {
                tracks = new[] { PostTrack(layer, "exposureEV", -.6f), PostTrack(layer, "lightAInner", 1, .2f, .1f),
                    PostTrack(layer, "lightAInnerGain", .45f), PostTrack(layer, "lightBCenter", .8f, .2f),
                    PostTrack(layer, "lightBOuterGain", .15f), PostTrack(layer, "shadows", 1, 2, .8f) }
            };
            Color[] animated;
            using (var binding = timeline.Compile(stack).Bind(camera))
            {
                binding.SetFrame(35);
                animated = Render();
                Assert.That(Vector4.Distance(animated[Height / 2 * Width + Width / 4],
                    baseline[Height / 2 * Width + Width / 4]), Is.GreaterThan(.04f));
                binding.SetFrame(0);
                SameImage(baseline, Render(), "Unwritten frame");
            }
            layer.parameters0.x = -.6f;
            layer.parameters6 = new Vector4(1, .2f, .1f, .45f);
            layer.parameters5.x = .8f;
            layer.parameters5.y = .2f;
            layer.parameters9.w = .15f;
            layer.parameters1.y = 2;
            layer.parameters1.z = .8f;
            SameImage(animated, Render(), "Named fields vs static layer");
            layer.useMask = true;
            layer.parameters10.w = 1;
            Assert.IsTrue(new HoPostRuntimeLayer(layer, null).Uses(HoPostInputs.Coverage));
            SameImage(baseline, Render(), "Missing region producer");
        }

        [Test]
        public void LinearTintRemainsLinearAtThePixel()
        {
            var layer = HoPostLayer.Create(HoPostEffect.AutoWhiteBalance);
            layer.parameters0 = Vector4.zero;
            var stack = PostStack(layer);
            stack.Enable.Override(true);
            var original = Render()[0];
            var script = new HoPostTimeline { tracks = new[] { PostTrack(layer, "tintLinear", .25f, .5f, 1.5f) } };
            using var play = script.Compile(stack).Bind(camera);
            play.SetFrame(30);
            var actual = Render()[0];
            Assert.That(actual.r / original.r, Is.EqualTo(.25f).Within(.02f), actual.ToString("F5"));
            Assert.That(actual.g / original.g, Is.EqualTo(.5f).Within(.02f));
            Assert.That(actual.b / original.b, Is.EqualTo(1.5f).Within(.04f));
        }

        [TestCase(0), TestCase(1)]
        public void VignetteGeometryAndExplicitZeroCenterSurviveSeek(int passIndex)
        {
            var layer = HoPostLayer.Create(HoPostEffect.VignetteCustom);
            layer.passIndex = passIndex;
            layer.parameters0 = new Vector4(.5f, .5f, .4f, .05f);
            layer.parameters1 = Vector4.zero;
            layer.color = Color.black;
            layer.intensity = 1;
            var stack = PostStack(layer);
            stack.Enable.Override(true);
            var round = Render();
            int sample = Width / 2 + Width * 3 / 10 + Height / 2 * Width;
            Assert.That(round[sample].r, Is.LessThan(.001f));
            layer.parameters1.z = 1;
            var wide = Render();
            Assert.That(wide[sample].r, Is.GreaterThan(.05f));
            layer.parameters0.x = layer.parameters0.y = 0;
            SameImage(wide, Render(), "Original zero sentinel");
            var script = new HoPostTimeline { tracks = new[] { PostTrack(layer, "center", 0, 0) } };
            using var play = script.Compile(stack).Bind(camera);
            play.SetFrame(30);
            var corner = Render();
            Assert.That(corner[Height / 2 * Width + Width / 2].r, Is.LessThan(.001f));
            Assert.That(Mathf.Max(corner[0].r, corner[(Height - 1) * Width].r), Is.GreaterThan(.05f));
            play.SetFrame(70);
            SameImage(wide, Render(), "Return to original zero sentinel");
        }

        [Test]
        public void StageGradeReferenceAspectKeepsTheLampCenterInImageHeightUnits()
        {
            var layer = HoPostLayer.Create(HoPostEffect.StageGrade);
            var material = Keep(new Material(Shader.Find(HoPostCatalog.Get(layer.effect).ShaderName)));
            var clear = Solid(Color.clear);
            int PeakX(float aspect)
            {
                layer.parameters3.w = aspect;
                ColorEffects.ApplyLayerProperties(layer, material);
                var pixels = Draw(material, clear, clear, clear, clear);
                int peak = 0;
                for (int j = 1; j < pixels.Length; ++j)
                    if (pixels[j].r > pixels[peak].r) peak = j;
                return peak % Width;
            }
            layer.parameters4 = new Vector4(.75f, .5f, .15f, .2f);
            layer.parameters6.w = 1;
            Assert.AreEqual(.75f * Width, PeakX(0), 1);
            Assert.AreEqual(.5f * Width + .25f * Height, PeakX(1), 1);
            Assert.AreEqual(.5f * Width + .25f * Height * (16f / 9), PeakX(16f / 9), 1);
        }

        [Test]
        public void ColorWheelExtremesNeverEmitNanOrInfinityOnHdr()
        {
            var layer = HoPostLayer.Create(HoPostEffect.ColorGradingCustom);
            var material = Keep(new Material(Shader.Find(HoPostCatalog.Get(layer.effect).ShaderName)));
            var black = Solid(Color.black);
            layer.parameters1.w = -1;
            layer.parameters6 = new Vector4(1, 0, 0, 0);
            ColorEffects.ApplyLayerProperties(layer, material);
            var frame = Draw(material, Solid(new Color(4, 2, 16, .5f)), black, black, black);
            Assert.IsTrue(float.IsFinite(frame[0].r) && float.IsFinite(frame[0].g) && float.IsFinite(frame[0].b));
            Assert.AreEqual(.5f, frame[0].a, .0001f);
        }

        [Test]
        public void DepthFogMetricCanBeIndependentOfDesaturation()
        {
            var material = Material("DepthFog");
            material.SetColor("_LayerColor", Color.white);
            material.SetVector("_LayerParams0", new Vector4(1, 0, 0, 2));
            material.SetVector("_LayerParams2", Vector4.zero);
            material.SetVector("_LayerParams5", new Vector4(0, 1, 1, 0));
            Shader.SetGlobalTexture("_CameraDepthTexture", Texture2D.whiteTexture);
            var black = Solid(Color.black);
            Color[] Fog(float metric, float desaturation)
            {
                material.SetVector("_LayerParams6", new Vector4(metric, 0, 0, 0));
                material.SetVector("_LayerParams1", new Vector4(.05f, 1, 0, desaturation));
                return Draw(material, black, black, black, black, geometry: false, cameraDepthValid: true);
            }
            var eye = Fog(1, 0);
            var radial = Fog(2, 0);
            Assert.Greater(Mathf.Abs(eye[0].r - radial[0].r), .1f);
            SameImage(eye, Fog(1, 1), "Eye distance");
            SameImage(radial, Fog(2, 1), "Radial distance");
            SameImage(eye, Fog(0, .49f), "Original profile below .5");
            SameImage(radial, Fog(0, .51f), "Original profile above .5");
        }

        [Test]
        public void PostPlaybackMatchesStaticValuesAndRespectsCameraListAndActivation()
        {
            var chosen = HoPostLayer.Create(HoPostEffect.AutoWhiteBalance);
            chosen.parameters0 = Vector4.zero;
            chosen.intensity = 0;
            chosen.enabled = true;
            var twin = chosen.Duplicate();
            var stack = PostStack(twin, chosen);
            var baseline = Render();
            stack.Enable.Override(true);
            chosen.parameters0.x = 95;
            chosen.intensity = 1;
            var warm = Render();
            Assert.That(Vector4.Distance(warm[10], baseline[10]), Is.GreaterThan(.01f));
            chosen.intensity = 0;
            chosen.parameters0.x = 0;
            var timeline = new HoPostTimeline
            {
                tracks = new[] { PostTrack(chosen, "intensity", 1), PostTrack(chosen, "temperature", 95) }
            };
            var alternate = GameObject("Other camera").AddComponent<Camera>();
            alternate.CopyFrom(camera);
            alternate.scene = testScene;
            alternate.enabled = false;
            var data = alternate.GetUniversalAdditionalCameraData();
            data.volumeLayerMask = 1 << TestLayer;
            data.renderPostProcessing = true;
            using (var binding = timeline.Compile(stack).Bind(camera))
            {
                binding.Sample(1);
                SameImage(warm, Render(), "Entry from zero intensity");
                Assert.AreEqual(0, chosen.intensity);
                Assert.AreEqual(0, chosen.parameters0.x);
                binding.SetFrame(60);
                SameImage(baseline, Render(), "Exclusive end");
                binding.SetFrame(30);
                stack.layers.value.Reverse();
                SameImage(warm, Render(), "Reverse seek after reorder");
                var original = camera;
                camera = alternate;
                try { SameImage(baseline, Render(), "Other camera"); }
                finally { camera = original; }
                chosen.enabled = false;
                SameImage(baseline, Render(), "Muted layer");
                chosen.enabled = true;
                stack.Enable.Override(false);
                SameImage(baseline, Render(), "Disabled volume");
                stack.Enable.Override(true);
                var other = GameObject("Higher priority profile").AddComponent<Volume>();
                other.isGlobal = true;
                other.priority = 150;
                other.sharedProfile = Keep(ScriptableObject.CreateInstance<VolumeProfile>());
                var replacement = other.sharedProfile.Add<HoPostVolume>(true);
                replacement.Enable.Override(true);
                replacement.layers.Override(new List<HoPostLayer> { chosen, twin });
                SameImage(baseline, Render(), "Foreign list containing identical layer IDs");
                other.weight = 0;
                SameImage(warm, Render(), "Original owner restored");
            }
            SameImage(baseline, Render(), "Disposed binding");
        }


        void CheckMovingStageProtection(HoPostVolume stack, HoPostLayer query, Color[] shell)
        {
            var previous = stack.layers.value;
            var grade = HoPostLayer.Create(HoPostEffect.StageGrade);
            grade.maskSource = query.maskSource;
            grade.maskSemanticName = query.maskSemanticName;
            grade.useMask = true;
            grade.debugMask = true;
            grade.invertMask = false;
            stack.layers.Override(new List<HoPostLayer> { grade });
            try
            {
                var coverage = Render();
                grade.debugMask = false;
                grade.invertMask = true;
                grade.parameters12.w = 1;
                grade.parameters0.x = -.5f;
                grade.parameters4 = grade.parameters5 = new Vector4(.5f, .5f, 2, 2);
                grade.parameters10.z = 0;
                grade.intensity = 0;
                var input = Render();
                grade.intensity = 1;
                var onlyGrade = Render();
                grade.parameters6 = grade.parameters7 = new Vector4(.18f, .1f, .04f, 1);
                grade.parameters8 = grade.parameters9 = new Vector4(.05f, .15f, .3f, 1);
                var onlyLampsMasked = Render();
                grade.parameters10.w = 1;
                var bothMasked = Render();
                int protectedShell = 0, background = 0;
                float leak = 0;
                for (int i = 0; i < coverage.Length; i++)
                {
                    if (coverage[i].r > 0)
                    {
                        if (shell[i].r > .99f) protectedShell++;
                        leak = Mathf.Max(leak, Vector4.Distance(onlyLampsMasked[i], onlyGrade[i]));
                        leak = Mathf.Max(leak, Vector4.Distance(bothMasked[i], input[i]));
                    }
                    else if (Vector4.Distance(onlyLampsMasked[i], onlyGrade[i]) > .05f)
                        background++;
                }
                Assert.That(protectedShell, Is.GreaterThan(8), "Named selection includes the expanded outline");
                Assert.That(background, Is.GreaterThan(100), "Soft lights must still reach the surroundings");
                Assert.That(leak, Is.LessThanOrEqualTo(1f / 255), "Moving protected subject and outline");
            }
            finally { stack.layers.Override(previous); }
        }



        [Test]
        public void PulsingLayerDoesNotRebuildTheFollowingMaterialsOrDrawWhileZero()
        {
            var pulse = HoPostLayer.Create(HoPostEffect.StageGrade);
            pulse.intensity = 0;
            var following = HoPostLayer.Create(HoPostEffect.AutoWhiteBalance);
            var stack = PostStack(out var feature, pulse, following);
            stack.Enable.Override(true);
            var script = new HoPostTimeline { tracks = new[] { PostTrack(pulse, "intensity", 1) } };
            var field = typeof(HoPostRendererFeature).GetField("runtimeLayers",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var recorded = (List<HoPostRuntimeLayer>)field.GetValue(feature);
            using (var playback = script.Compile(stack).Bind(camera))
            {
                Render();
                Assert.AreEqual(1, recorded.Count);
                var stable = recorded[0].material;
                playback.SetFrame(42);
                Render();
                Assert.AreEqual(2, recorded.Count);
                var blink = recorded[0].material;
                Assert.AreSame(stable, recorded[1].material);
                playback.SetFrame(60);
                Render();
                Assert.AreEqual(1, recorded.Count);
                Assert.AreSame(stable, recorded[0].material);
                playback.SetFrame(31);
                Render();
                Assert.AreSame(blink, recorded[0].material);
                Assert.IsTrue(blink && stable);
            }
            Render();
            Assert.AreEqual(1, recorded.Count);
            Assert.AreSame(following, recorded[0].settings);
        }

    }
}
