using System;
using System.Collections.Generic;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HoUrpExtension.Tests
{
    public sealed partial class HoPostPipelineTests
    {
        [Test]
        public void MotionLayerOnlyRequestsTheActiveInputs()
        {
            var blur = HoPostLayer.Create(HoPostEffect.MotionBlur);
            var copy = blur.Duplicate();
            Assert.AreNotEqual(blur.Id, copy.Id);
            Assert.IsFalse(blur.SupportsMask);
            Assert.AreEqual(new Vector4(40, 8, 32, 0), blur.parameters0);
            var basic = HoPostInputs.Motion | HoPostInputs.CameraDepth;
            HoPostInputs Inputs() => new HoPostRuntimeLayer(blur, null).inputs;
            Assert.AreEqual(basic, Inputs() & ~HoPostInputs.Scene);
            var pass = new HoPostPass();
            try
            {
                pass.Setup(null, Inputs(), null, null);
                Assert.AreEqual(ScriptableRenderPassInput.Motion | ScriptableRenderPassInput.Depth, pass.input);
                blur.parameters0.w = 1;
                Assert.That((Inputs() & HoPostInputs.FaceProtection) != 0);
                Assert.AreEqual((1 << 1) | (1 << 3), HoPostMotion.ProtectedTags);
                blur.parameters0.x = 0;
                Assert.IsFalse(blur.IsActive);
                Assert.AreEqual(HoPostInputs.None, Inputs());
                pass.Setup(null, Inputs(), null, null);
                Assert.AreEqual(ScriptableRenderPassInput.None, pass.input);
                blur.parameters1.w = 1;
                Assert.IsTrue(blur.IsActive);
                Assert.AreEqual(HoPostInputs.Motion | HoPostInputs.Preview, Inputs() & ~HoPostInputs.Scene);
                blur.parameters1.w = 2;
                Assert.AreEqual(HoPostInputs.FaceProtection | HoPostInputs.Preview, Inputs() & ~HoPostInputs.Scene);
                blur.parameters1.w = 0;
                blur.parameters0.x = 90;
                blur.parameters0.z = 0;
                Assert.AreEqual(HoPostInputs.None, Inputs());
            }
            finally { pass.Dispose(); }
        }

        [Test]
        public void MotionTimeUsesPoseDeltaAndResetsAcrossDiscontinuities()
        {
            var h = new HoPostMotion.History();
            object stream = new();
            double Step(int frame, double seconds, uint cut = 0, int w = 192, bool ortho = false)
                => h.Advance(frame, seconds, stream, cut, w, 128, ortho);
            Assert.Zero(Step(0, 0));
            Assert.That(Step(1, .1), Is.EqualTo(.1).Within(1e-8));
            Assert.That(Step(1, .1), Is.EqualTo(.1).Within(1e-8));
            Assert.Zero(Step(1, .11), "Changing poses without advancing Unity");
            Assert.Zero(Step(2, .11), "Paused");
            Assert.Zero(Step(3, .10), "Rewind");
            Assert.Zero(Step(4, .65), "Skip");
            Assert.Zero(Step(5, .68, 1), "Cut");
            Assert.Zero(Step(6, .71, 1, 321), "Resize");
            Assert.Zero(Step(7, .74, 1, 321, true), "Projection");
            Assert.Zero(Step(9, .77, 1, 321, true), "Camera missed a frame");
            stream = new object();
            Assert.Zero(Step(10, .80, 1, 321, true), "Timeline replaced");
            Assert.That(Step(11, .84, 1, 321, true), Is.EqualTo(.04).Within(1e-8));
            var clock = new HoPostClock(stream, .84, 1001.0 / 30000);
            Assert.AreEqual(1001.0 / 30000, HoPostMotion.OutputStep(clock, 0, 1f / 30));
            Assert.AreEqual(1.0 / 60, HoPostMotion.OutputStep(clock, 60, 1f / 30));
            Assert.AreEqual(1f / 24, HoPostMotion.OutputStep(default, 0, 1f / 24));
            Assert.AreEqual(1.0 / 30, HoPostMotion.OutputStep(default, 0, 0));
        }

        [Test]
        public void MotionKeepsSlowContinuousPreviewButRejectsClockJumps()
        {
            var h = new HoPostMotion.History();
            object stream = new();
            double Step(int index, double time, object binding, double step, double dt)
                => h.Advance(index, time, binding, 0, 192, 128, false, step, dt);
            Assert.Zero(Step(0, 0, null, 0, .2));
            Assert.AreEqual(.2, Step(1, .2, null, 0, .2), 1e-8, "5 fps game");
            Assert.Zero(Step(2, .4, stream, .2, .02), "Binding changed");
            Assert.AreEqual(.2, Step(3, .6, stream, .2, .02), 1e-8, "5 fps export");
            Assert.AreEqual(.2, Step(4, .8, stream, 1d / 30, .2), 1e-8, "Real-time playback on a slow game frame");
            Assert.Zero(Step(5, 1, stream, 1d / 30, .02), "Seek");
        }

        [Test]
        public void MotionTimelineSamplesBeforeDemandAndDoesNotWrapTheShutter()
        {
            var blur = HoPostLayer.Create(HoPostEffect.MotionBlur);
            var copy = blur.Duplicate();
            var stack = PostStack(blur, copy);
            stack.Enable.Override(true);
            var shutter = PostTrack(blur, "shutterAngle", 0);
            shutter.clips[0].to = new[] { 360f };
            var track = PostTrack(blur, "sampleCount", 12);
            var script = new HoPostTimeline { tracks = new[] { shutter, track, PostTrack(blur, "faceProtection", .75f) } };
            var plan = script.Compile(stack);
            using var binding = plan.Bind(camera);
            binding.SetFrame(30);
            var sample = binding.IndexLayers().ForLayer(blur);
            Assert.AreEqual(HoPostInputs.None, HoPostMotion.Inputs(blur, sample));
            binding.SetFrame(45);
            var index = binding.IndexLayers();
            var runtime = new HoPostRuntimeLayer(blur, null, sample: index.ForLayer(blur));
            Assert.IsTrue(runtime.Uses(HoPostInputs.FaceProtection));
            Assert.IsFalse(new HoPostRuntimeLayer(copy, null, sample: index.ForLayer(copy)).Uses(HoPostInputs.FaceProtection));
            binding.SetFrame(70);
            using var context = new UnityEngine.Rendering.ContextContainer();
            var frozen = runtime.ForGraph(context);
            Assert.AreEqual(new Vector4(180, 12, 32, .75f), frozen.settings.parameters0);
            Assert.AreEqual(new Vector4(40, 8, 32, 0), blur.parameters0);
            Assert.IsFalse(HoPostMotion.Inputs(blur, binding.IndexLayers().ForLayer(blur)).HasFlag(HoPostInputs.FaceProtection));
            track.clips[0].to = new[] { 14f };
            Assert.Throws<FormatException>(() => script.Compile(stack));
            track.clips[0].to = null;
            track.clips[0].value = new[] { 4.5f };
            Assert.Throws<FormatException>(() => script.Compile(stack));
        }

        [TestCase(1)]
        [TestCase(4)]
        public void MotionPreviewFindsFaceAndEyesWithoutCharacterLightingAndClearsMissingInputs(int samples)
        {
            var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
            AddGeometryBuffer(renderer);
            renderer.rendererFeatures.Add(Keep(ScriptableObject.CreateInstance<HoObjectBufferRendererFeature>()));
            renderer.rendererFeatures.Add(Keep(ScriptableObject.CreateInstance<HoPostRendererFeature>()));
            SetPipeline(renderer, samples);
            output.Release();
            output.antiAliasing = samples;
            output.Create();

            var group = GameObject("Motion regions").AddComponent<HoObjectBufferGroup>();
            void Surface(string name, float x, RegionFixtureRole role)
            {
                var go = Keep(UnityEngine.GameObject.CreatePrimitive(PrimitiveType.Quad));
                go.layer = TestLayer;
                SceneManager.MoveGameObjectToScene(go, testScene);
                go.transform.position = new Vector3(x, 0, 0);
                go.transform.localScale = Vector3.one * .68f;
                var part = go.GetComponent<Renderer>();
                part.sharedMaterial = SpecializedOutline("Cloth", 0, Color.black);
                RegionFixture.Add(group, new RegionFixture
                {
                    name = name, roles = RegionFixtureRole.Subject | role,
                    renderers = new UnityEngine.Object[] { part }
                });
            }
            Surface("Face", -1, RegionFixtureRole.Face);
            Surface("Eye", 0, RegionFixtureRole.Eye);
            Surface("Hair", 1, RegionFixtureRole.FrontHair);
            group.Apply();

            var owner = GameObject("Motion preview").AddComponent<Volume>();
            owner.isGlobal = true;
            var profile = Keep(ScriptableObject.CreateInstance<VolumeProfile>());
            owner.sharedProfile = profile;
            var region = profile.Add<HoObjectBufferVolume>();
            region.enable.Override(true);
            var post = profile.Add<HoPostVolume>();
            var blur = HoPostLayer.Create(HoPostEffect.MotionBlur);
            blur.parameters0.x = 0;
            blur.parameters1.w = 2;
            post.Enable.Override(true);
            post.layers.Override(new List<HoPostLayer> { blur });

            int mid = Height / 2 * Width;
            var preview = Render();
            Assert.Greater(preview[mid + 32].r, .99f, "Face");
            Assert.Greater(preview[mid + 96].r, .99f, "Eye");
            Assert.Less(preview[mid + 160].r, .001f, "Front hair is still moving");
            Assert.Less(preview[5].r, .001f, "Background");
            region.enable.Override(false);
            foreach (var pixel in Render()) Assert.Less(pixel.r, .001f, "Previous camera data cannot leak");
            blur.parameters1.w = 0;
            var disabled = Render();
            post.Enable.Override(false);
            SameImage(disabled, Render(), "Zero shutter returns the same view as disabling the volume");
        }

        Material MotionMaterial()
        {
            var material = Keep(new Material(Shader.Find(HoPostCatalog.Get(HoPostEffect.MotionBlur).ShaderName)));
            material.SetVector("_HoMotionSize", new Vector4(Width, Height, 1f / Width, 1f / Height));
            material.SetInteger("_HoMotionFaceQuery", 0);
            return material;
        }

        Color[] MotionDraw(Material m, Texture tex, string pass)
        {
            var black = Texture2D.blackTexture;
            return Draw(m, tex, black, black, black, passIndex: m.FindPass(pass));
        }

        [Test]
        public void MotionExposureConvertsVectorUnitsPreservesSignAndLimitsFullLength()
        {
            var m = MotionMaterial();
            m.SetTexture("_HoMotionVectors", Solid(new Color(24f / Width, -8f / Height, 0, 0)));
            m.SetTexture("_HoMotionDepth", Solid(Color.white));
            Color Input(float scale, float limit, float threshold)
            {
                m.SetVector("_HoMotionExposure", new Vector4(scale, limit, threshold, 1));
                return MotionDraw(m, Texture2D.blackTexture, "Exposure")[0];
            }
            var full = Input(.5f, 32, .5f);
            Assert.That(full.r, Is.EqualTo(6).Within(.001f));
            Assert.That(full.g, Is.EqualTo(-2).Within(.001f));
            Assert.Zero(full.a, "Unavailable Face cannot protect the entire scene");
            var slow = Input(.5f / 3, 32, .5f);
            Assert.That(slow.r, Is.EqualTo(2).Within(.001f), "10 fps motion on a 30 fps output");
            var limited = Input(1, 12, .5f);
            Assert.That(new Vector2(limited.r, limited.g).magnitude, Is.EqualTo(6).Within(.001f));
            Assert.Zero(Input(.01f, 32, .5f).r);
        }

        [Test]
        public void MotionBlurPreservesHdrAlphaAndProtectsForegroundWhileRevealingMotion()
        {
            var m = MotionMaterial();
            m.SetVector("_HoMotionFilter", new Vector4(16, .02f, 1, 1));
            var pixels = new Color[Width * Height];
            var data = new Color[pixels.Length];
            var left = new Color(4, 0, 0, .25f);
            var right = new Color(0, 0, 2, .75f);
            int edge = (Height / 2) * Width + Width / 2;
            for (int i = 0; i < pixels.Length; i++) pixels[i] = i % Width < Width / 2 ? left : right;
            var source = Texture(pixels);
            Color[] Filter(Color a, Color b)
            {
                for (int i = 0; i < data.Length; i++) data[i] = i % Width < Width / 2 ? a : b;
                m.SetTexture("_HoMotionData", Texture(data));
                m.SetTexture("_HoMotionNeighbours", Solid(new Color(8, 0, 0, 0)));
                return MotionDraw(m, source, "Blur");
            }
            var moving = new Color(8, 0, 4, 0);
            var image = Filter(moving, moving);
            Assert.That(image[edge].r, Is.GreaterThan(1.5f).And.LessThan(2.1f));
            Assert.That(image[edge].b, Is.GreaterThan(.95f));
            Assert.That(image[edge + 8], Is.EqualTo(right));
            Assert.That(image[edge - 9], Is.EqualTo(left));
            Assert.That(image[edge].a, Is.EqualTo(right.a));
            Assert.That(image[edge - 1].a, Is.EqualTo(left.a));
            var stationary = new Color(0, 0, 1, 0);
            image = Filter(stationary, moving);
            Assert.That(image[edge - 1], Is.EqualTo(left), "Moving background cannot cross a still foreground");
            image = Filter(moving, new Color(0, 0, 10, 0));
            Assert.Greater(image[edge + 1].r, .2f, "Fast foreground must reach the still background");
            image = Filter(new Color(0, 0, 4, 1), moving);
            Assert.That(image[edge - 1], Is.EqualTo(left), "Full face protection");
            Assert.That(image[edge], Is.EqualTo(right), "Do not drag a protected face into its neighbour");

            // At 32 samples a radius of eight includes quarter-pixel taps. A distant
            // moving neighbour must not make two stationary surfaces blur together.
            m.SetVector("_HoMotionFilter", new Vector4(32, .02f, 1, 1));
            image = Filter(stationary, stationary);
            Assert.That(image[edge - 1], Is.EqualTo(left), "Still foreground");
            Assert.That(image[edge], Is.EqualTo(right), "Still background");
            image = Filter(new Color(0, 8, 1, 0), new Color(0, 0, 10, 0));
            Assert.That(image[edge + 2], Is.EqualTo(right), "Vertical motion cannot reach sideways");

            var shortShutter = new Color(4, 0, 4, 0);
            var halfFace = new Color(4, 0, 4, .5f);
            SameImage(Filter(shortShutter, shortShutter), Filter(halfFace, halfFace),
                "Inside the face the shutter is shortened once without double attenuation");

            m.SetVector("_HoMotionFilter", new Vector4(7, .02f, 1, 1));
            image = Filter(moving, moving);
            Assert.That(image[edge].r / left.r, Is.EqualTo(image[edge - 1].b / right.b).Within(.002f),
                "An odd number of samples still gives a centered shutter");
        }
    }
}
