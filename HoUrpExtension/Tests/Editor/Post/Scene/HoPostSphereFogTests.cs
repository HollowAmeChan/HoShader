using System.Collections.Generic;
using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HoUrpExtension.Tests
{
    public sealed partial class HoPostPipelineTests
    {
        [TestCase(false), TestCase(true)]
        public void SphereFogClipsToTheFirstVisibleSurfaceOrExplicitSkyDistance(bool orthographic)
        {
            var layer = HoPostLayer.Create(HoPostEffect.SphereFog);
            layer.color = Color.white;
            layer.parameters0 = new Vector4(0, 0, 0, 2);
            layer.parameters1 = new Vector4(.4f, 1, 0, 0);
            var stack = PostStack(layer);
            var runtime = new HoPostRuntimeLayer(layer, null);
            Assert.AreEqual(HoPostInputs.Scene | HoPostInputs.CameraDepth, runtime.inputs);
            camera.orthographic = orthographic;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 100;
            camera.backgroundColor = Color.black;
            stack.Enable.Override(true);
            int center = Height / 2 * Width + Width / 2;
            void Check(float length, string label)
            {
                float expected = Mathf.Min(layer.parameters1.y, 1 - Mathf.Exp(-.4f * length));
                var result = Render()[center];
                Assert.That(result.r, Is.EqualTo(expected).Within(.005f), label);
                Assert.That(result.g, Is.EqualTo(result.r).Within(.001f));
                Assert.That(result.b, Is.EqualTo(result.r).Within(.001f));
            }
            Check(0, "Skip sky");
            layer.parameters1.w = 10;
            Check(4, "Full diameter");
            layer.parameters1.w = 5;
            Check(2, "Stop at sky distance");
            layer.parameters1.w = 10;
            layer.parameters1.y = .3f;
            Check(4, "Opacity cap");
            layer.parameters1.y = 1;
            layer.parameters0.z = -5;
            Check(2, "Camera inside sphere");
            layer.parameters0.z = -9;
            Check(0, "Sphere behind camera");
            layer.parameters0.z = 0;
            layer.parameters0.x = 2.1f;
            Check(0, "Miss sphere");
            layer.parameters0.x = 0;
            layer.parameters1.w = 0;
            var wall = Keep(UnityEngine.GameObject.CreatePrimitive(PrimitiveType.Quad));
            SceneManager.MoveGameObjectToScene(wall, testScene);
            wall.layer = TestLayer;
            wall.transform.localScale = Vector3.one * 4;
            var material = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            material.SetColor("_BaseColor", Color.black);
            wall.GetComponent<Renderer>().sharedMaterial = material;
            wall.transform.position = new Vector3(0, 0, -3);
            Check(0, "Occluder before sphere");
            wall.transform.position = Vector3.zero;
            Check(2, "Occluder through sphere center");
            wall.transform.position = new Vector3(0, 0, 3);
            Check(4, "Occluder behind sphere");
            using (var clock = new HoPostTimeline { tracks = new[] { PostTrack(layer, "centerWS", 10, 0, 0) } }.Compile(stack).Bind(camera))
            {
                clock.SetFrame(40);
                Check(0, "Moved off ray");
                clock.SetFrame(0);
                Check(4, "Static position restored");
            }
            layer.useMask = true;
            layer.invertMask = true;
            Check(0, "No region producer");
        }

        [Test]
        public void TwoSphereFogLayersRespectOrderAndDoNotRequireOtherFeatures()
        {
            var red = HoPostLayer.Create(HoPostEffect.SphereFog);
            red.color = Color.red;
            red.parameters0 = new Vector4(0, 0, 0, 2);
            red.parameters1 = new Vector4(.4f, .5f, 0, 10);
            var blue = red.Duplicate();
            blue.color = Color.blue;
            var stack = PostStack(red, blue);
            stack.Enable.Override(true);
            camera.backgroundColor = Color.black;
            int center = Height / 2 * Width + Width / 2;
            var first = Render()[center];
            Assert.That(first.r, Is.EqualTo(.25f).Within(.005f));
            Assert.That(first.b, Is.EqualTo(.5f).Within(.005f));
            stack.layers.Override(new List<HoPostLayer> { blue, red });
            var second = Render()[center];
            Assert.That(second.r, Is.EqualTo(.5f).Within(.005f));
            Assert.That(second.b, Is.EqualTo(.25f).Within(.005f));
        }

        [Test]
        public void SphereFogWithoutDepthAndZeroRadiusPreserveHdrAndAlpha()
        {
            var layer = Material("SphereFog");
            layer.SetVector("_LayerParams0", new Vector4(0, 0, 0, 50));
            layer.SetVector("_LayerParams1", new Vector4(1, 1, 0, 100));
            var original = Solid(new Color(2, .3f, 4, .375f));
            var empty = Solid(Color.clear);
            SameImage(original.GetPixels(), Draw(layer, original, empty, empty, empty), "No depth");
            layer.SetVector("_LayerParams0", Vector4.zero);
            SameImage(original.GetPixels(), Draw(layer, original, empty, empty, empty, cameraDepthValid: true), "No radius");
        }
    }
}
