using System.Collections.Generic;
using HoUrpExtension.PlanarReflection;
using HoUrpExtension.Editor.PlanarReflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.Tests
{
    public sealed class PlanarReflectionTests
    {
        private const int Layer = 28;
        private readonly List<Object> owned = new();

        private T Keep<T>(T obj) where T : Object
        {
            owned.Add(obj);
            return obj;
        }

        [TearDown]
        public void ReleaseResources()
        {
            for (int i = owned.Count - 1; i >= 0; i--)
                if (owned[i]) Object.DestroyImmediate(owned[i]);
            owned.Clear();
        }

        private static int CountPixels(RenderTexture target, System.Func<Color, bool> match)
        {
            var old = RenderTexture.active;
            var buffer = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
            try
            {
                RenderTexture.active = target;
                buffer.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                return System.Array.FindAll(buffer.GetPixels(), p => match(p)).Length;
            }
            finally
            {
                RenderTexture.active = old;
                Object.DestroyImmediate(buffer);
            }
        }

        [Test]
        public void ShadowLimitsBelongToIndividualProbesAndDefaultToAll()
        {
            Assert.That(default(HoPlanarReflectionCaptureSettings).shadows, Is.EqualTo(SingleCameraShadowMode.All));
            Assert.That(new UniversalRenderPipeline.SingleCameraRequest().shadowMode, Is.EqualTo(SingleCameraShadowMode.All));
            var first = Keep(new GameObject("Floor")).AddComponent<HoPlanarReflectionProbe>();
            var second = Keep(new GameObject("Water")).AddComponent<HoPlanarReflectionProbe>();
            var original = first.CaptureSettings;
            Assert.That(original.shadows, Is.EqualTo(SingleCameraShadowMode.All));
            using var so = new SerializedObject(first);
            var mode = so.FindProperty("captureSettings.shadows");
            foreach (var value in new[] { SingleCameraShadowMode.MainLightOnly, SingleCameraShadowMode.None, SingleCameraShadowMode.All })
            {
                mode.intValue = (int)value;
                so.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(first.CaptureSettings.shadows, Is.EqualTo(value));
                Assert.That(first.CaptureSettings.Equals(original), Is.EqualTo(value == SingleCameraShadowMode.All));
                Assert.That(second.CaptureSettings.shadows, Is.EqualTo(SingleCameraShadowMode.All));
            }
        }

        [Test]
        public void NewReceiverStartsVisibleAndExistingZeroStrengthSurvivesRedraw()
        {
            var probe = Keep(new GameObject("Receiver settings")).AddComponent<HoPlanarReflectionProbe>();
            using var so = new SerializedObject(probe);
            var receivers = so.FindProperty("receivers");
            receivers.arraySize = 1;
            HoPlanarReflectionProbeEditor.InitializeNewReceivers(receivers, 0);
            var material = receivers.GetArrayElementAtIndex(0).FindPropertyRelative("reflection");
            var strength = material.FindPropertyRelative("strength");
            Assert.That(strength.floatValue, Is.EqualTo(1f));
            Assert.That(material.FindPropertyRelative("tint").colorValue, Is.EqualTo(Color.white));
            strength.floatValue = 0;
            HoPlanarReflectionProbeEditor.InitializeNewReceivers(receivers, 1);
            Assert.That(strength.floatValue, Is.Zero);
        }

        [Test]
        public void ReflectionRendersSceneAndRestoresTheReceiverForOtherCameras()
        {
            var pipeline = UniversalRenderPipeline.asset;
            Assert.That(pipeline, Is.Not.Null);
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            bool inverted = GL.invertCulling;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var viewer = Keep(new GameObject("Reflection viewer")).AddComponent<Camera>();
                viewer.enabled = false;
                viewer.clearFlags = CameraClearFlags.SolidColor;
                viewer.backgroundColor = Color.black;
                viewer.transform.position = new Vector3(0, 2, -4);
                viewer.transform.LookAt(Vector3.zero);
                viewer.cullingMask = 1 << Layer;
                viewer.allowMSAA = false;
                var target = Keep(new RenderTexture(128, 96, 24, RenderTextureFormat.ARGBHalf));
                target.Create();
                viewer.aspect = (float)target.width / target.height;
                var plane = Keep(GameObject.CreatePrimitive(PrimitiveType.Plane));
                plane.layer = Layer;
                var renderer = plane.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = Keep(new Material(Shader.Find("Hidden/HoUrpExtension/Tests/Reflection Receiver")));
                var cube = Keep(GameObject.CreatePrimitive(PrimitiveType.Cube));
                cube.layer = Layer;
                cube.transform.position = new Vector3(0, 1, 1);
                var red = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
                red.SetColor("_BaseColor", Color.red);
                cube.GetComponent<MeshRenderer>().sharedMaterial = red;
                var probe = Keep(new GameObject("Planar reflection")).AddComponent<HoPlanarReflectionProbe>();
                using (var so = new SerializedObject(probe))
                {
                    var receivers = so.FindProperty("receivers");
                    receivers.arraySize = 1;
                    HoPlanarReflectionProbeEditor.InitializeNewReceivers(receivers, 0);
                    receivers.GetArrayElementAtIndex(0).FindPropertyRelative("targetRenderer").objectReferenceValue = renderer;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                var request = new UniversalRenderPipeline.StandardRequest { destination = target };
                RenderPipeline.SubmitRenderRequest(viewer, request);
                Assert.That(CountPixels(target, c => c.g > .5f && c.r < .15f), Is.GreaterThan(4), "The receiver must see the reflection binding on this camera.");
                Assert.That(HoPlanarReflectionPreview.TryGetProbeTexture(viewer, probe, out var reflection), Is.True, "The capture should stay valid for the same view and projection.");
                Assert.That(CountPixels(reflection, c => c.r > .5f && c.g < .15f), Is.GreaterThan(4), "The reflection must contain the red cube.");
                Assert.That(GL.invertCulling, Is.EqualTo(inverted));
                Assert.That(renderer.forceRenderingOff, Is.False);
                Assert.That(viewer.targetTexture, Is.Null);

                var properties = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(properties, 0);
                Assert.That(properties.GetFloat("_HoPLRCaptureValid"), Is.Zero, "Per-view binding must be restored.");

                using (var so = new SerializedObject(probe))
                {
                    so.FindProperty("captureSettings.halfCameraResolution").boolValue = true;
                    so.FindProperty("captureSettings.gaussianCoverage").boolValue = true;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                var wide = Keep(new RenderTexture(256, 128, 24, RenderTextureFormat.ARGBHalf));
                wide.Create();
                viewer.aspect = (float)wide.width / wide.height;
                RenderPipeline.SubmitRenderRequest(viewer, new UniversalRenderPipeline.StandardRequest { destination = wide });
                Assert.That(HoPlanarReflectionPreview.TryGetProbeTexture(viewer, probe, out reflection), Is.True);
                Assert.That(reflection.width, Is.EqualTo(wide.width / 2));
                Assert.That(reflection.height, Is.EqualTo(wide.height / 2));
                Assert.That(reflection.mipmapCount, Is.EqualTo(3));
                Assert.That(CountPixels(reflection, c => c.r > .5f && c.g < .15f), Is.GreaterThan(4));
                Assert.That(viewer.targetTexture, Is.Null);
                viewer.aspect = (float)target.width / target.height;

                probe.enabled = false;
                RenderPipeline.SubmitRenderRequest(viewer, request);
                Assert.That(CountPixels(target, c => c.g > .5f && c.r < .15f), Is.Zero);
                Assert.That(HoPlanarReflectionPreview.TryGetProbeTexture(viewer, probe, out _), Is.False);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                GL.invertCulling = inverted;
            }
        }
    }
}
