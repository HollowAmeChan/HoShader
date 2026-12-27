using HoUrpExtension.CharacterSpecialization;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.ReferenceFrame;
using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HoUrpExtension.Tests
{
    // Share the preview-scene camera harness with the other real Render Graph integration tests.
    public sealed partial class HoPostPipelineTests
    {
        HoCharacterSpecializationVolume LightingStage(int samples = 1)
        {
            var rd = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
            AddGeometryBuffer(rd);
            var mask = Keep(ScriptableObject.CreateInstance<HoObjectBufferRendererFeature>());
            mask.Settings.sampleCount = HoObjectBufferSampleCount.Four;
            rd.rendererFeatures.Add(mask);
            rd.rendererFeatures.Add(Keep(ScriptableObject.CreateInstance<HoCharacterSpecializationRendererFeature>()));
            SetPipeline(rd, samples);
            output.Release();
            output.antiAliasing = samples;
            output.Create();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.01f, .02f, .04f, .35f);
            var volume = GameObject("Character controls").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = Keep(ScriptableObject.CreateInstance<VolumeProfile>());
            var controls = volume.sharedProfile.Add<HoCharacterSpecializationVolume>(true);
            controls.enable.Override(true);
            controls.Effects.value.eyeRevealEnabled = false;
            controls.Effects.value.hairDropShadowEnabled = false;
            return controls;
        }

        HoCharacterLighting LightingActor(float x)
        {
            var root = GameObject("Actor " + x);
            root.transform.position = Vector3.right * x;
            var group = root.AddComponent<HoObjectBufferGroup>();
            Renderer Part(string name, float y, RegionFixtureRole role)
            {
                var part = Keep(UnityEngine.GameObject.CreatePrimitive(PrimitiveType.Quad));
                part.layer = TestLayer;
                SceneManager.MoveGameObjectToScene(part, testScene);
                part.transform.SetParent(root.transform, false);
                part.transform.localPosition = new Vector3(0, y, 0);
                part.transform.localScale = new Vector3(1f, .65f, 1f);
                var renderer = part.GetComponent<Renderer>();
                var mat = SpecializedOutline("Cloth", 0, Color.black);
                mat.SetColor("_BaseColor", Color.black);
                renderer.sharedMaterial = mat;
                RegionFixture.Add(group, new RegionFixture
                {
                    name = name, roles = RegionFixtureRole.Subject | role, renderers = new Object[] { renderer }
                });
                return renderer;
            }
            var face = Part("Face", .4f, RegionFixtureRole.Face);
            Part("Body", -.4f, 0);
            group.Apply();
            var head = root.AddComponent<HoReferenceFrame>();
            head.reference = face.transform;
            head.forwardAxis = HoReferenceAxis.Backward;
            head.targetRenderers.Add(face);
            var actor = root.AddComponent<HoCharacterLighting>();
            actor.Key.direction = GameObject("Key direction").transform;
            return actor;
        }

        [Category("MaterialPackageIntegration"), Test]
        public void HoCharacterLightingPlaybackSeeksPerCameraWithoutEditingActor()
        {
            var volume = LightingStage();
            volume.actorLighting.Override(true);
            var actor = LightingActor(-.75f);
            actor.Key.enabled = false;
            var fill = actor.AddFill("face");
            fill.color = Color.red;
            fill.normalInfluence = 0;
            fill.intensity = 0;
            var original = Render();
            var other = GameObject("Other camera").AddComponent<Camera>();
            other.CopyFrom(camera);
            other.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            other.scene = testScene;
            other.enabled = false;
            other.GetUniversalAdditionalCameraData().volumeLayerMask = 1 << TestLayer;
            other.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var curve = new HoPostTimeline.Track
            {
                id = "rise", layerId = fill.Id, effect = "CharacterLight", field = "intensity",
                clips = new[]
                {
                    new HoPostTimeline.Clip { id = "up", end = 30, value = new[] { 0f }, to = new[] { 1f } },
                    new HoPostTimeline.Clip { id = "overlap", start = 10, end = 20, value = new[] { 1f } }
                }
            };
            var timeline = new HoPostTimeline { tracks = new[] { curve } };
            var a = camera;
            using (var first = HoCharacterLightingPlayback.Bind(a, actor, timeline))
            using (var second = HoCharacterLightingPlayback.Bind(other, actor, timeline))
            {
                first.Sample(.5);
                second.SetFrame(6);
                curve.clips[0].to[0] = 0;
                var bright = Render();
                Assert.That(bright[LeftFace].r - original[LeftFace].r, Is.EqualTo(.75f).Within(.012f));
                camera = other;
                Assert.That(Render()[LeftFace].r - original[LeftFace].r, Is.EqualTo(.2f).Within(.012f));
                camera = a;
                first.SetFrame(30);
                SameImage(original, Render(), "Exclusive end");
                first.SetFrame(15);
                SameImage(bright, Render(), "Seek backwards");
                fill.enabled = false;
                SameImage(original, Render(), "Artist mute takes priority");
                fill.enabled = true;
                Assert.That(fill.intensity, Is.Zero);
            }
            SameImage(original, Render(), "Unbind");
        }

        [Category("MaterialPackageIntegration"), Test]
        public void HoCharacterLightingMovesTheHairMaskAcrossTheFace()
        {
            var volume = LightingStage();
            volume.actorLighting.Override(true);
            var fx = volume.Effects.value;
            fx.hairDropShadowEnabled = true;
            fx.hairShadowSoftnessPixels = 0;
            fx.hairShadowDistancePerspectiveStrength = 0;
            fx.hairShadowDistancePixels = 90;
            volume.debugMode.Override(HoCharacterSpecializationDebugMode.HairShadowMask);
            var actor = LightingActor(-.75f);
            var hair = Keep(UnityEngine.GameObject.CreatePrimitive(PrimitiveType.Quad));
            SceneManager.MoveGameObjectToScene(hair, testScene);
            hair.layer = TestLayer;
            hair.transform.SetParent(actor.transform, false);
            hair.transform.localPosition = new Vector3(0, .4f, -.05f);
            hair.transform.localScale = new Vector3(.125f, .45f, 1f);
            var mesh = hair.GetComponent<Renderer>();
            mesh.sharedMaterial = SpecializedOutline("Hair", 0, Color.black);
            RegionFixture.Add(actor.Owner, new RegionFixture
            {
                name = "Fringe", roles = RegionFixtureRole.FrontHair, renderers = new Object[] { mesh }
            });
            actor.Owner.Apply();
            actor.Key.direction.rotation = Quaternion.Euler(0, 35, 0);
            Color[] right = Render();
            actor.Key.direction.rotation = Quaternion.Euler(0, -35, 0);
            Color[] left = Render();
            Assert.That(right[LeftFace + 11].r, Is.GreaterThan(.85f));
            Assert.That(right[LeftFace - 11].r, Is.LessThan(.05f));
            Assert.That(left[LeftFace - 11].r, Is.GreaterThan(.85f));
            Assert.That(left[LeftFace + 11].r, Is.LessThan(.05f));
        }

        [Test]
        public void HoCharacterLightingIdsSurviveSerializationAndInvalidTracksCannotClaimCamera()
        {
            var actor = GameObject("Authored actor").AddComponent<HoCharacterLighting>();
            actor.AddFill("temporary");
            var id = actor.AddFill().Id;
            actor.RemoveFill("temporary");
            Assert.Throws<System.ArgumentException>(() => actor.AddFill(id));
            Assert.Throws<System.ArgumentException>(() => actor.AddFill(HoCharacterLighting.KeyId));
            var restored = GameObject("Reloaded actor").AddComponent<HoCharacterLighting>();
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(actor), restored);
            Assert.That(restored.Key.Id, Is.EqualTo("key"));
            Assert.That(restored.FindLight(id), Is.SameAs(restored.Fills[0]));
            var track = new HoPostTimeline.Track
            {
                id = "pan", layerId = id, effect = "CharacterLight", field = "azimuth",
                clips = new[] { new HoPostTimeline.Clip { id = "move", end = 30,
                    value = new[] { 170f }, to = new[] { -170f } } }
            };
            var timeline = new HoPostTimeline { tracks = new[] { track } };
            var fill = restored.FindLight(id);
            fill.direction = restored.transform;
            Assert.Throws<System.FormatException>(() => HoCharacterLightingPlayback.Bind(camera, restored, timeline));
            fill.direction = null;
            using var playback = HoCharacterLightingPlayback.Bind(camera, restored, timeline);
            Assert.Throws<System.InvalidOperationException>(() => HoCharacterLightingPlayback.Bind(camera, restored, timeline));
            playback.SetFrame(15);
            var pose = new HoCharacterLightingPlayback.Values(fill);
            playback.Apply(fill, ref pose);
            Assert.That(Mathf.Abs(pose.angles.x), Is.EqualTo(180).Within(.001f));
            Assert.That(fill.cameraAngles.x, Is.EqualTo(-35));
            playback.Dispose();
            Assert.Throws<System.ObjectDisposedException>(() => playback.Sample(1));
        }

        [Test]
        public void CharacterTracksKeepTheirOwnIdsAndShareRelativeOperations()
        {
            var actor = GameObject("Cue actor").AddComponent<HoCharacterLighting>();
            var fill = actor.AddFill("edge");
            fill.intensity = 2;
            var track = new HoPostTimeline.Track
            {
                id = "fill", effect = "CharacterLight", field = "intensity", bindingKey = "edge",
                clips = new[] { new HoPostTimeline.Clip { id = "accent", end = 10,
                    op = "multiply", value = new[] { 1.5f } } }
            };
            var cue = new HoPostTimeline { version = 2, tracks = new[] { track } };
            Assert.Throws<System.FormatException>(() => HoCharacterLightingPlayback.Bind(camera, actor, cue));
            track.bindingKey = null;
            track.layerId = fill.Id;
            using var play = HoCharacterLightingPlayback.Bind(camera, actor, cue);
            play.SetFrame(5);
            var pose = new HoCharacterLightingPlayback.Values(fill);
            play.Apply(fill, ref pose);
            Assert.AreEqual(3, pose.intensity);
            Assert.AreEqual(2, fill.intensity);
        }

        [Category("MaterialPackageIntegration"), Test]
        public void HoCharacterLightingRampAndTransformAffectOnlyContributions()
        {
            var controls = LightingStage();
            var actor = LightingActor(-.75f);
            actor.Key.intensity = .5f;
            var unlit = Render();
            controls.actorLighting.Override(true);
            actor.Key.direction.rotation = Quaternion.Euler(0, 180, 0);
            SameImage(unlit, Render(), "Back of the default ramp");
            actor.Key.direction.rotation = Quaternion.Euler(0, 90, 0);
            Assert.That(Render()[LeftFace].r - unlit[LeftFace].r, Is.EqualTo(.25f).Within(.02f));
            actor.Key.ramp.colorKeys = new[] { new GradientColorKey(Color.green, 0), new GradientColorKey(Color.green, 1) };
            actor.Key.ramp.alphaKeys = new[] { new GradientAlphaKey(.5f, 0), new GradientAlphaKey(.5f, 1) };
            Color delta = Render()[LeftFace] - unlit[LeftFace];
            Assert.That(delta.g, Is.EqualTo(.25f).Within(.01f));
            Assert.That(delta.r + delta.b, Is.EqualTo(0).Within(.001f));
            actor.Key.intensity = float.NaN;
            SameImage(unlit, Render(), "Bad intensity");
            actor.Key.intensity = -1;
            SameImage(unlit, Render(), "Negative intensity");
            actor.Key.enabled = false;
            for (int i = 0; i < 12; i++)
            {
                var fill = actor.AddFill();
                fill.normalInfluence = 0;
                fill.intensity = .125f;
            }
            Assert.That(Render()[LeftFace].r - unlit[LeftFace].r, Is.EqualTo(1.5f).Within(.02f));
            actor.Owner.enabled = false;
            SameImage(unlit, Render(), "Missing actor identity");
        }

        const int LeftFace = 89 * Width + 48, LeftBody = 39 * Width + 48, RightFace = 89 * Width + 144;

        [Category("MaterialPackageIntegration")]
        [TestCase(1), TestCase(4)]
        public void HoCharacterLightingOnlyAddsToActorAndLocalSelection(int samples)
        {
            var volume = LightingStage(samples);
            var left = LightingActor(-.75f);
            var right = LightingActor(.75f);
            left.Key.color = Color.red;
            right.Key.color = Color.green;
            var fill = left.AddFill("blue");
            fill.selectionId = "Face";
            fill.color = Color.blue;
            fill.normalInfluence = 0;
            fill.intensity = .5f;
            var before = Render();
            volume.actorLighting.Override(true);
            var after = Render();
            Color face = after[LeftFace] - before[LeftFace];
            Color body = after[LeftBody] - before[LeftBody];
            Color other = after[RightFace] - before[RightFace];
            Assert.That(face.r, Is.EqualTo(.25f).Within(.01f), $"Face {face:F4} Body {body:F4} Other {other:F4}");
            Assert.That(face.b, Is.EqualTo(.5f).Within(.01f));
            Assert.That(face.g, Is.EqualTo(0).Within(.001f));
            Assert.That(body.r, Is.EqualTo(.25f).Within(.01f));
            Assert.That(body.b, Is.EqualTo(0).Within(.001f));
            Assert.That(other.g, Is.EqualTo(.25f).Within(.01f));
            Assert.That(other.b + other.r, Is.EqualTo(0).Within(.001f));
            Assert.That(after[0], Is.EqualTo(before[0]));
            float minimum = 0, alphaChange = 0;
            for (int i = 0; i < after.Length; ++i)
            {
                Color delta = after[i] - before[i];
                minimum = Mathf.Min(minimum, Mathf.Min(delta.r, Mathf.Min(delta.g, delta.b)));
                alphaChange = Mathf.Max(alphaChange, Mathf.Abs(delta.a));
            }
            Assert.That(minimum, Is.GreaterThanOrEqualTo(-.0001f));
            Assert.That(alphaChange, Is.LessThan(.0001f));
            left.Key.intensity = 0;
            right.enabled = false;
            Color onlyFill = Render()[LeftFace] - before[LeftFace];
            Assert.That(onlyFill.r, Is.EqualTo(0).Within(.001f));
            Assert.That(onlyFill.b, Is.EqualTo(.5f).Within(.01f));
            fill.selectionId = "Deleted";
            SameImage(before, Render(), "A missing local selection must never light the entire actor.");
            fill.selectionId = null;
            fill.intensity = 2.5f;
            Assert.That(Render()[LeftBody].b, Is.GreaterThan(2.4f), "HDR");
            volume.actorLighting.Override(false);
            SameImage(before, Render(), "Feature disabled");
        }

        [Category("MaterialPackageIntegration"), Test]
        public void HoCharacterLightingWorksWithDefaultCompositeAndMsaaWithoutCameraDepthCopy()
        {
            var volume = LightingStage(4);
            camera.GetUniversalAdditionalCameraData().requiresDepthTexture = false;
            volume.Effects.value.eyeRevealEnabled = true;
            volume.Effects.value.hairDropShadowEnabled = true;
            var actor = LightingActor(-.75f);
            actor.Key.color = Color.green;
            var baseline = Render();
            volume.actorLighting.Override(true);
            var result = Render();
            Assert.That(result[LeftFace].g - baseline[LeftFace].g, Is.EqualTo(.25f).Within(.01f));
            volume.enable.Override(false);
            SameImage(baseline, Render(), "Master off");
        }

        [Category("MaterialPackageIntegration"), Test]
        public void HoCharacterLightingKeyControlsOnlyOwnHairAndRestoresManualDirection()
        {
            var volume = LightingStage();
            volume.Effects.value.hairShadowMainLightInfluence = 0;
            volume.Effects.value.hairShadowAngleDegrees = 90;
            volume.debugMode.Override(HoCharacterSpecializationDebugMode.HairShadowDirection);
            var left = LightingActor(-.75f);
            var right = LightingActor(.75f);
            left.Key.direction.rotation = Quaternion.Euler(0, 35f, 0);
            right.Key.direction.rotation = Quaternion.Euler(0, -35f, 0);
            var manual = Render();
            volume.actorLighting.Override(true);
            var directed = Render();
            Color a = directed[LeftFace], b = directed[RightFace];
            Assert.That(a.r, Is.GreaterThan(.9f), $"Manual {manual[LeftFace]:F4} A {a:F4} B {b:F4}");
            Assert.That(b.r, Is.LessThan(.1f));
            Assert.That(Mathf.Min(a.b, b.b), Is.GreaterThan(.9f));
            left.AddFill("fill").direction = right.Key.direction;
            left.Key.intensity = 0;
            Color[] one = Render();
            Assert.That(Vector4.Distance(one[LeftFace], manual[LeftFace]), Is.LessThan(.001f));
            Assert.That(Vector4.Distance(one[RightFace], b), Is.LessThan(.001f));
            left.Key.intensity = .25f;
            left.GetComponent<HoReferenceFrame>().enabled = false;
            Assert.That(Render()[LeftFace].r, Is.GreaterThan(.9f), "Screen projection without head");
            left.followKey = false;
            right.Key.enabled = false;
            SameImage(manual, Render(), "Fill lights must never steer hair shadows");
        }
    }
}
