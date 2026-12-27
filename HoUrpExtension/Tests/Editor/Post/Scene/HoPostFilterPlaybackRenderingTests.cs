using System;
using System.Collections.Generic;
using HoUrpExtension.GeometryBuffer;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Track = HoUrpExtension.PostProcessing.HoPostTimeline.Track;

namespace HoUrpExtension.Tests
{
    public sealed partial class HoPostPipelineTests
    {
        // One diagonally split subject, a real coverage buffer and a visible background.
        HoPostVolume FilterTestStack()
        {
            var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
            AddGeometryBuffer(renderer);
            renderer.rendererFeatures.Add(Keep(ScriptableObject.CreateInstance<HoObjectBufferRendererFeature>()));
            renderer.rendererFeatures.Add(Keep(ScriptableObject.CreateInstance<HoPostRendererFeature>()));
            SetPipeline(renderer);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.42f, .36f, .83f, 1);
            var actor = Keep(UnityEngine.GameObject.CreatePrimitive(PrimitiveType.Quad));
            actor.layer = TestLayer;
            SceneManager.MoveGameObjectToScene(actor, testScene);
            var subject = actor.GetComponent<Renderer>();
            subject.sharedMaterial = Keep(new Material(Shader.Find("Hidden/HoUrpExtension/Tests/OutlineHandoffSubject")));
            var group = GameObject("Subject").AddComponent<HoObjectBufferGroup>();
            group.useExplicitSurfaceScope = true;
            group.surfaceScope = new[] { subject };
            group.Apply();
            var owner = GameObject("Post filter tracks").AddComponent<Volume>();
            owner.isGlobal = true;
            owner.sharedProfile = Keep(ScriptableObject.CreateInstance<VolumeProfile>());
            var stack = owner.sharedProfile.Add<HoPostVolume>(true);
            stack.Enable.Override(true);
            return stack;
        }

        static float PeakChange(Color[] a, Color[] b)
        {
            float peak = 0;
            for (int i = 0; i < a.Length; ++i)
                peak = Mathf.Max(peak, Vector4.Distance(a[i], b[i]));
            return peak;
        }

        // Compare against independently hand-set values. Pin both clocks to the same
        // frame, so changing noise, particles or film weave cannot pass as a response.
        void CheckFilter(HoPostVolume stack, HoPostEffect effect, string field, float value,
            Action<HoPostLayer> manual, Action<HoPostLayer> setup = null)
        {
            var layer = HoPostLayer.Create(effect);
            layer.enabled = true;
            layer.intensity = 1;
            setup?.Invoke(layer);
            stack.layers.Override(new List<HoPostLayer> { layer });
            var original = new HoPostLayer();
            original.CopyFrom(layer);
            string key = effect + "." + field;
            Color[] before, after, idle;
            var control = new HoPostTimeline { tracks = new[] { PostTrack(layer, "intensity", 1) } };
            using (var clock = control.Compile(stack).Bind(camera))
            {
                clock.SetFrame(60);
                idle = Render();
                clock.SetFrame(40);
                before = Render();
                manual(layer);
                after = Render();
                layer.CopyFrom(original);
            }
            var script = new HoPostTimeline { tracks = new[] { PostTrack(layer, field, value) } };
            using var binding = script.Compile(stack).Bind(camera);
            binding.SetFrame(40);
            SameImage(after, Render(), key + " manual vs sampled");
            binding.SetFrame(60);
            SameImage(idle, Render(), key + " exclusive end");
            binding.SetFrame(40);
            SameImage(after, Render(), key + " rewind");
            Assert.That(PeakChange(before, after), Is.GreaterThan(.001f), key + " had no visible effect");
        }

        [Test]
        public void SceneFilterTracksMatchManuallyAuthoredFrames()
        {
            var stack = FilterTestStack();
            surfacesForTest.sky.Override(true);
            CheckFilter(stack, HoPostEffect.EdgeLight, "brightness", 0, l => l.parameters0.y = 0,
                l => { l.parameters1.z = 4; l.parameters1.w = 1; l.parameters2.w = 0; });
            CheckFilter(stack, HoPostEffect.Outline, "widthPx", 4, l => l.parameters0.x = 4);
            CheckFilter(stack, HoPostEffect.SkyTyndall, "angle", 0, l => l.parameters4 = new Vector4(1, 0, 0, 1),
                l => { l.parameters4.w = 1; l.parameters0 = new Vector4(1, .05f, .1f, 2); });
            CheckFilter(stack, HoPostEffect.DropShadow, "distance", .85f, l => l.parameters0.x = .85f);
            CheckFilter(stack, HoPostEffect.BokehZoomBlur, "zoom", .45f, l => l.parameters1.x = .45f,
                l => { l.parameters1 = new Vector4(0, 0, 0, 1); l.parameters0.w = 1; l.parameters3.x = 8; });
        }

        [Test]
        public void ColorAndPrintTracksMatchManuallyAuthoredFrames()
        {
            var stack = FilterTestStack();
            CheckFilter(stack, HoPostEffect.SharpenBefore, "sharpen", 1, l => l.parameters0.x = 1);
            CheckFilter(stack, HoPostEffect.LevelAdjustment, "gamma", 2, l => l.parameters0.z = 2);
            CheckFilter(stack, HoPostEffect.Gradient, "startAlpha", 0, l => l.parameters3.w = 0);
            CheckFilter(stack, HoPostEffect.CenterColorCorrection, "hue", -100, l => l.parameters2.y = -100);
            CheckFilter(stack, HoPostEffect.Kuwahara, "posterSteps", 3, l => l.parameters0.z = 3);
            CheckFilter(stack, HoPostEffect.DitheringCustom, "mode", 1, l => l.parameters0.x = 1);
            CheckFilter(stack, HoPostEffect.BlueNoise, "cellSizePx", 45, l => l.parameters0.z = 45);
            CheckFilter(stack, HoPostEffect.GradientMap, "invert", 1, l => l.parameters6.y = 1);
            CheckFilter(stack, HoPostEffect.Halftone, "mode", 3, l => l.parameters0.x = 3);
        }

        [Test]
        public void OverlayTracksMatchManuallyAuthoredFrames()
        {
            var stack = FilterTestStack();
            CheckFilter(stack, HoPostEffect.LogoOverlay, "logo8Size", .52f, l => l.parameters7.z = .52f,
                l => l.logoTexture7 = Texture2D.whiteTexture);
            CheckFilter(stack, HoPostEffect.Weather, "spawnRate", 0, l => l.parameters0.y = 0);
            CheckFilter(stack, HoPostEffect.Particle, "size", .42f, l => l.parameters4.x = .42f,
                l => l.logoTexture0 = Texture2D.whiteTexture);
            CheckFilter(stack, HoPostEffect.SpeedLines, "coverage", 0, l => l.parameters0.w = 0);
            CheckFilter(stack, HoPostEffect.SkyGodRays, "exposure", 0, l => l.parameters0.w = 0);
            CheckFilter(stack, HoPostEffect.CinematicBars, "crop", .24f, l => l.parameters0.y = .24f);
        }

        [Test]
        public void OpticsTracksMatchManuallyAuthoredFrames()
        {
            var stack = FilterTestStack();
            CheckFilter(stack, HoPostEffect.PrismFracture, "dispersion", 0, l => l.parameters1.y = 0);
            CheckFilter(stack, HoPostEffect.FilmBreathGateWeave, "grain", 1, l => l.parameters1.x = 1);
            CheckFilter(stack, HoPostEffect.Tube, "motionTrail", 1, l => l.parameters0.w = 1);
            CheckFilter(stack, HoPostEffect.CRTEffects, "resolutionScale", .1f, l => l.parameters0.y = .1f);
            CheckFilter(stack, HoPostEffect.IrisBlur, "radius", 8, l => l.parameters1.x = 8);
            CheckFilter(stack, HoPostEffect.RGBBlurV2, "greenBlur", 1, l => l.parameters0.y = 1);
            CheckFilter(stack, HoPostEffect.LensFlare, "starCount", 2, l => l.parameters1.w = 2);
            CheckFilter(stack, HoPostEffect.GrainCustom, "amount", 0, l => l.parameters0.x = 0);
            CheckFilter(stack, HoPostEffect.Pixelize, "resolutionScale", .03f, l => l.parameters0.w = .03f);
            CheckFilter(stack, HoPostEffect.Distortion, "flowStrength", 1, l => l.parameters0.w = 1);
            CheckFilter(stack, HoPostEffect.Glass, "shape", 2, l => l.parameters1.y = 2);
        }

        [Test]
        public void ZoomFocusCanSwitchToAnExistingTargetAndSeekBack()
        {
            var stack = FilterTestStack();
            var layer = HoPostLayer.Create(HoPostEffect.BokehZoomBlur);
            layer.enabled = true;
            layer.intensity = 1;
            layer.bokehZoomFocusTarget = GameObject("Focus target at five metres").transform;
            layer.parameters0 = new Vector4(0, 3, 50, 1);
            layer.parameters1 = new Vector4(.45f, 0, 0, 1);
            layer.parameters3.x = 8;
            stack.layers.Override(new List<HoPostLayer> { layer });
            var focused = Render();
            layer.parameters0.y = 1;
            var manual = Render();
            Assert.That(PeakChange(manual, focused), Is.GreaterThan(.01f));
            var timeline = new HoPostTimeline
            {
                tracks = new[] { PostTrack(layer, "focusMode", 1), PostTrack(layer, "focusOffset", -2) }
            };
            using var binding = timeline.Compile(stack).Bind(camera);
            binding.SetFrame(40);
            SameImage(focused, Render(), "Target distance + local offset");
            binding.SetFrame(0);
            SameImage(manual, Render(), "Manual distance after a seek");
            Assert.Zero(layer.parameters0.x);
            Assert.Zero(layer.bokehZoomFocusOffset);
        }

        [Test]
        public void ACornerAnchorAndZeroShaderControlsDoNotRevertToLegacyDefaults()
        {
            var stack = FilterTestStack();
            surfacesForTest.sky.Override(true);
            void Check(HoPostEffect effect, Action<HoPostLayer> setup, params string[] fields)
            {
                var layer = HoPostLayer.Create(effect);
                layer.enabled = true;
                layer.intensity = 1;
                setup?.Invoke(layer);
                stack.layers.Override(new List<HoPostLayer> { layer });
                var tracks = new List<Track>();
                foreach (string field in fields)
                {
                    float[] key = field == "center" ? new[] { -1f, -1f }
                        : field == "tintLinear" ? new[] { 0f, 0f, 0f } : new[] { 0f };
                    tracks.Add(PostTrack(layer, field, key));
                }
                var control = new HoPostTimeline { tracks = new[] { PostTrack(layer, "intensity", 1) } };
                Color[] reference;
                using (var clock = control.Compile(stack).Bind(camera))
                {
                    clock.SetFrame(40);
                    reference = Render();
                }
                var timeline = new HoPostTimeline { tracks = tracks.ToArray() };
                using var binding = timeline.Compile(stack).Bind(camera);
                binding.SetFrame(40);
                var active = Render();
                Assert.That(PeakChange(active, reference), Is.GreaterThan(.001f), effect.ToString());
                binding.SetFrame(60);
                Render();
                binding.SetFrame(40);
                SameImage(active, Render(), effect + " repeated sample");
            }
            Check(HoPostEffect.IrisBlur, l => { l.parameters1.x = 8; l.parameters2.z = .52f; }, "center");
            Check(HoPostEffect.EdgeLight, null, "surfaceWeight", "depthWeight", "depthSensitivity", "directionInfluence");
            Check(HoPostEffect.GrainCustom, null, "luminanceContribution");
            Check(HoPostEffect.SkyTyndall, l =>
            {
                l.parameters0 = new Vector4(1, .05f, .1f, 2);
                l.parameters2.z = 6;
                l.parameters5.z = 1;
            }, "dither");
            Check(HoPostEffect.SkyGodRays, null, "tintLinear");
            Check(HoPostEffect.Weather, null, "drift", "shimmer", "verticalVariation", "depthSpread");
        }

        [Test]
        public void ExplicitZeroIrisRadiusAndRayAlphaLeaveTheOriginalImageIntact()
        {
            var stack = FilterTestStack();
            stack.Enable.Override(false);
            var baseline = Render();
            stack.Enable.Override(true);
            foreach (var effect in new[] { HoPostEffect.IrisBlur, HoPostEffect.SkyGodRays })
            {
                var layer = HoPostLayer.Create(effect);
                layer.enabled = true;
                layer.intensity = 1;
                stack.layers.Override(new List<HoPostLayer> { layer });
                string field = effect == HoPostEffect.IrisBlur ? "radius" : "tintAlpha";
                var timeline = new HoPostTimeline { tracks = new[] { PostTrack(layer, field, 0) } };
                using var clock = timeline.Compile(stack).Bind(camera);
                clock.SetFrame(15);
                var on = Render();
                Assert.That(PeakChange(on, baseline), Is.GreaterThan(.001f), field);
                clock.SetFrame(35);
                SameImage(baseline, Render(), field + " at zero");
                clock.SetFrame(15);
                SameImage(on, Render(), field + " after rewind");
            }
        }
    }
}
