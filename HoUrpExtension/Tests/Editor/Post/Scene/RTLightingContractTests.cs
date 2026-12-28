using System.IO;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using SerializedObject = UnityEditor.SerializedObject;
using UnityEditor.PackageManager;
using UnityEngine;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.PostProcessing;
using HoUrpExtension.RTDI;
using HoUrpExtension.RTGI;
using HoUrpExtension.RTShadow;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.Tests
{
    public sealed class RTLightingContractTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
        private static HoLightingMix[] Snapshot(params HoPostLayer[] layers)
        {
            var result = new List<HoLightingMix>();
            foreach (var layer in layers)
                if (HoLightingMix.TryCreate(layer, out var mix)) result.Add(mix);
            return result.ToArray();
        }

        [Test]
        public void OpticalPipeline_SpotCookiesKeepGeometricShadowEligibility()
        {
            var go = new GameObject("RT shadow source");
            try
            {
                var light = go.AddComponent<Light>();
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.type = LightType.Spot;
                light.cookie = Texture2D.whiteTexture;
                Assert.True(HoRTShadowProducer.SupportsSource(light));
                light.cullingMask = 1;
                Assert.False(HoRTShadowProducer.SupportsSource(light));
                light.cullingMask = -1;
                light.lightmapBakeType = LightmapBakeType.Baked;
                Assert.False(HoRTShadowProducer.SupportsSource(light));
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.type = LightType.Directional;
                light.cookie = Texture2D.whiteTexture;
                Assert.False(HoRTShadowProducer.SupportsSource(light));
                light.cookie = null;
                Assert.True(HoRTShadowProducer.SupportsSource(light));
                light.type = LightType.Point;
                Assert.True(HoRTShadowProducer.SupportsSource(light));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ConsumerSnapshotsPreserveOrderDuplicatesAndDoNotFollowVolumeMutations()
        {
            var gi = new HoPostLayer { effect = HoPostEffect.RTGI, intensity = .25f };
            var di = new HoPostLayer { effect = HoPostEffect.RTDI, intensity = .6f };
            var snapshot = Snapshot(gi, di, gi, null, new HoPostLayer { enabled = false });
            Assert.That(snapshot.Length, Is.EqualTo(3));
            Assert.That(snapshot[0].indirect, Is.True);
            Assert.That(snapshot[1].indirect, Is.False);
            Assert.That(snapshot[2].indirect, Is.True);
            gi.intensity = 1; gi.rtGain = 10;
            Assert.That(snapshot[0].blend.y, Is.EqualTo(.25f));
            Assert.That(snapshot[0].blend.z, Is.EqualTo(1));
        }

        [Test]
        public void RTLayersSnapshotSeparateRegionQueriesAndExcludeMaskPreviews()
        {
            var di = new HoPostLayer { effect = HoPostEffect.RTDI, useMask = true,
                maskSource = HoACQueryKind.Group, maskId = 7, invertMask = true, rtDepthRange = new Vector2(1, 30) };
            var gi = new HoPostLayer { effect = HoPostEffect.RTGI, useMask = true,
                maskSource = HoACQueryKind.Identity, maskId = 513, maskDomain = HoACMaskDomain.Geometry };
            var preview = new HoPostLayer { effect = HoPostEffect.RTGI, debugMask = true };
            var unmasked = new HoPostLayer { effect = HoPostEffect.RTDI, invertMask = true };
            var snapshot = Snapshot(di, gi, preview, unmasked);
            di.maskId = 3;
            di.invertMask = false;
            gi.useMask = false;
            Assert.That(snapshot.Length, Is.EqualTo(3));
            var group = snapshot[0].maskQuery;
            Assert.That(group.ShaderValue, Is.EqualTo(new Vector4(2, 7, 0, 1)));
            Assert.That(snapshot[0].depthRange, Is.EqualTo(new Vector4(1, 30, 1, 1)));
            var identity = snapshot[1].maskQuery;
            Assert.That(identity.ShaderValue, Is.EqualTo(new Vector4(3, 513, 2, 1)));
            Assert.That(snapshot[1].depthRange.w, Is.Zero);
            Assert.That(snapshot[1].useMask, Is.True);
            Assert.That(snapshot[2].useMask, Is.False);
            Assert.That(snapshot[2].depthRange, Is.EqualTo(Vector4.zero));
        }

        [Test]
        public void StrictExclusionOnlyChangesInvertedRTMasks()
        {
            var layer = new HoPostLayer { effect = HoPostEffect.RTDI, useMask = true,
                maskSource = HoACQueryKind.Group, maskId = 1, rtStrictExclusion = true };
            float Mode() => Snapshot(layer)[0].depthRange.w;
            Assert.That(Mode(), Is.Zero);
            layer.invertMask = true;
            Assert.That(Mode(), Is.EqualTo(2f));
            layer.effect = HoPostEffect.RTGI;
            Assert.That(Mode(), Is.EqualTo(2f));
            layer.rtStrictExclusion = false;
            Assert.That(Mode(), Is.EqualTo(1f));
            layer.useMask = false;
            Assert.That(Mode(), Is.Zero);
        }

        [TestCase(HoPostEffect.RTDI, 11)]
        [TestCase(HoPostEffect.RTGI, 10)]
        public void RTInspectorReservesMaskRowsAndPresetsKeepExclusions(HoPostEffect effect, int baseRows)
        {
            var stack = ScriptableObject.CreateInstance<HoPostVolume>();
            try
            {
                stack.layers.value.Add(new HoPostLayer { effect = effect, maskSource = HoACQueryKind.Group,
                    maskId = 7, maskDomain = HoACMaskDomain.Geometry, rtGain = 3 });
                using var serialized = new SerializedObject(stack);
                var element = serialized.FindProperty("layers.m_Value").GetArrayElementAtIndex(0);
                var editor = Type.GetType(
                    "HoUrpExtension.Editor.PostProcessing.HoPostVolumeEditor, HoUrpExtension.Editor", true);
                int Rows() => (int)editor.GetMethod("GetSceneLineCount", Hidden).Invoke(null, new object[] { element });
                Assert.That(Rows(), Is.EqualTo(baseRows));
                element.FindPropertyRelative("useMask").boolValue = true;
                Assert.That(Rows(), Is.EqualTo(baseRows + 3));
                element.FindPropertyRelative("invertMask").boolValue = true;
                element.FindPropertyRelative("rtStrictExclusion").boolValue = true;
                Assert.That(Rows(), Is.EqualTo(baseRows + 4));
                HoUrpExtension.Editor.PostProcessing.HoPostVolumeEditor.ApplyLayerDefaultPreset(element, effect);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var result = stack.layers.value[0];
                Assert.That(result.rtGain, Is.EqualTo(1));
                Assert.That(result.useMask && result.invertMask && result.rtStrictExclusion, Is.True);
                Assert.That(result.maskSource, Is.EqualTo(HoACQueryKind.Group));
                Assert.That(result.maskDomain, Is.EqualTo(HoACMaskDomain.Geometry));
                Assert.That(result.maskId, Is.EqualTo(7));
            }
            finally { UnityEngine.Object.DestroyImmediate(stack); }
        }

        [Test]
        public void InvalidInvertedRegionIsNotTreatedAsUnmasked()
        {
            var layer = new HoPostLayer { effect = HoPostEffect.RTGI, useMask = true,
                maskSource = HoACQueryKind.Group, maskId = 0, invertMask = true };
            var snapshot = Snapshot(layer)[0];
            Assert.That(snapshot.useMask, Is.True);
            Assert.That(snapshot.maskQuery.IsValid, Is.False);
        }

        [Test]
        public void GiLayersStartAdditiveWithNeutralDefaults()
        {
            var layer = new HoPostLayer { effect = HoPostEffect.RTGI, intensity = .25f };
            Assert.That(layer.rtGain, Is.EqualTo(1));
            Assert.That(layer.rtTint, Is.EqualTo(Color.white));
            Assert.That(layer.rtIndirectMode, Is.EqualTo(HoLightingBlendMode.Additive));
            Vector4 blend = Snapshot(layer)[0].blend;
            Assert.That(blend.x, Is.EqualTo(1));
            Assert.That(blend.y, Is.EqualTo(.25f));
        }

        [Test]
        public void ConsumerSanitizesInvalidSettingsAndAppliesExposureOutsideOpacity()
        {
            var layer = new HoPostLayer
            {
                effect = HoPostEffect.RTDI, intensity = .5f, rtGain = 2, rtExposure = 2,
                rtDiffuseWeight = float.NaN, rtSpecularWeight = -1,
                rtLightingMode = (HoLightingBlendMode)99
            };
            var snapshot = Snapshot(layer)[0];
            Assert.That(snapshot.blend, Is.EqualTo(new Vector4(0, .5f, 8, 0)));
            Assert.That(snapshot.components.x, Is.Zero);
            Assert.That(snapshot.components.y, Is.Zero);
            Assert.That(Snapshot(new HoPostLayer { effect = HoPostEffect.RTDI, intensity = float.NaN }).Length, Is.Zero);
        }
        private static string ReadPackageFile(string relativePath)
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(HoPostRendererFeature).Assembly);
            Assert.That(package, Is.Not.Null, "Runtime package metadata is unavailable.");
            string path = Path.Combine(package.assetPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.That(File.Exists(path), Is.True, "Missing contract source: " + relativePath);
            return File.ReadAllText(path);
        }

        [Test]
        public void ProducersPublishTypedProductsBeforeOpaqueAndOwnNoCompositePass()
        {
            Assert.AreEqual(RenderPassEvent.BeforeRenderingOpaques, new HoRTDIPass().renderPassEvent);
            Assert.AreEqual(RenderPassEvent.BeforeRenderingOpaques, new HoRTGIPass().renderPassEvent);
            string di = ReadPackageFile("Runtime/RayTracing/Direct/HoRTDIRendererFeature.cs")
                + ReadPackageFile("Runtime/RayTracing/Direct/HoRTDIPass.cs");
            string gi = ReadPackageFile("Runtime/RayTracing/Indirect/HoRTGIRendererFeature.cs")
                + ReadPackageFile("Runtime/RayTracing/Indirect/HoRTGIPass.cs");

            StringAssert.Contains("HoLightingProducts", di);
            StringAssert.Contains("HoLightingProducts", gi);
            StringAssert.Contains("PublishDirect", di);
            StringAssert.Contains("PublishIndirect", gi);
            StringAssert.Contains("PublishDirectProduct", di);
            StringAssert.Contains("PublishIndirectProduct", gi);
            StringAssert.DoesNotContain("compositePass", di);
            StringAssert.DoesNotContain("compositeShader", di);
            StringAssert.DoesNotContain("compositePass", gi);
            StringAssert.DoesNotContain("compositeShader", gi);
        }

        [Test]
        public void LightingPassUsesFrameProductsBeforeTransparents()
        {
            var pass = new HoLightingPass();
            Assert.AreEqual(UnityEngine.Rendering.Universal.RenderPassEvent.BeforeRenderingTransparents, pass.renderPassEvent);
            Assert.Less((int)pass.renderPassEvent, (int)HoPostEvents.Filters);
            var products = new HoLightingProducts { directEnabled = true, indirectEnabled = true };
            products.Reset();
            Assert.IsFalse(products.directEnabled || products.indirectEnabled || products.HasAnyProduct);
            Assert.IsFalse(products.directDiffuse.IsValid() || products.directSpecular.IsValid() || products.indirectDiffuse.IsValid());
        }

        [Test]
        public void ConsumerShaderKeepsReceiverDepthAndLinearHdrProductGates()
        {
            string shader = ReadPackageFile("Runtime/Post/Resources/HoPost/Scene/RTLighting.shader");

            StringAssert.Contains("_HoSPRTDirectDiffuse", shader);
            StringAssert.Contains("_HoSPRTDirectSpecular", shader);
            StringAssert.Contains("_HoSPRTIndirectDiffuse", shader);
            StringAssert.Contains("HoRTTryLoadPrimarySurfaceAtUV", shader);
            StringAssert.Contains("_CameraDepthTexture", shader);
            StringAssert.Contains("MixFogColor", shader);
            StringAssert.Contains("UNITY_COLORSPACE_GAMMA", shader);
        }

        [Test]
        public void OnlyTheTwoLightingEffectsRunBeforeTransparents()
        {
            var early = new List<HoPostEffect>();
            foreach (var entry in HoPostCatalog.All)
                if (entry.Stage == HoPostStage.BeforeTransparents) early.Add(entry.Effect);
            CollectionAssert.AreEquivalent(new[] { HoPostEffect.RTDI, HoPostEffect.RTGI }, early);
            Assert.That(HoPostCatalog.Get(HoPostEffect.RTDI).Label, Is.EqualTo("RTDI 直接光"));
            Assert.That(HoPostCatalog.Get(HoPostEffect.RTGI).Label, Is.EqualTo("RTGI 间接光"));
            StringAssert.DoesNotContain("合成到画面", ReadPackageFile("Editor/RayTracing/Direct/HoRTDIVolumeEditor.cs"));
            StringAssert.DoesNotContain("合成到场景", ReadPackageFile("Editor/RayTracing/Indirect/HoRTGIVolumeEditor.cs"));
        }
    }
}
