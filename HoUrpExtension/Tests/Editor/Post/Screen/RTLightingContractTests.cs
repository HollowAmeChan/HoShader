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

namespace HoUrpExtension.Tests
{
    public sealed class RTLightingContractTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
        private static Array Snapshot(params ScreenProcessLayer[] layers)
        {
            Type type = typeof(ScreenProcessRendererFeature).Assembly.GetType(
                "HoUrpExtension.PostProcessing.ScreenProcessRTLightingConsumerSettings", true);
            object value = type.GetMethod("FromLayers", Hidden).Invoke(null, new object[] { new List<ScreenProcessLayer>(layers) });
            return (Array)type.GetField("layers", Hidden).GetValue(value);
        }
        private static T Field<T>(object value, string field) =>
            (T)value.GetType().GetField(field, Hidden).GetValue(value);

        [Test]
        public void ConsumerSnapshotsPreserveOrderDuplicatesAndDoNotFollowVolumeMutations()
        {
            var gi = new ScreenProcessLayer { effect = ScreenProcessEffect.RTGI, intensity = .25f };
            var di = new ScreenProcessLayer { effect = ScreenProcessEffect.RTDI, intensity = .6f };
            Array snapshot = Snapshot(gi, di, gi, null, new ScreenProcessLayer { enabled = false });
            Assert.That(snapshot.Length, Is.EqualTo(3));
            Assert.That(Field<bool>(snapshot.GetValue(0), "indirect"), Is.True);
            Assert.That(Field<bool>(snapshot.GetValue(1), "indirect"), Is.False);
            Assert.That(Field<bool>(snapshot.GetValue(2), "indirect"), Is.True);
            gi.intensity = 1; gi.rtGain = 10;
            Assert.That(Field<Vector4>(snapshot.GetValue(0), "blend").y, Is.EqualTo(.25f));
            Assert.That(Field<Vector4>(snapshot.GetValue(0), "blend").z, Is.EqualTo(1));
        }

        [Test]
        public void RTLayersSnapshotSeparateRegionQueriesAndExcludeMaskPreviews()
        {
            var di = new ScreenProcessLayer { effect = ScreenProcessEffect.RTDI, useMask = true,
                maskSource = HoACQueryKind.Group, maskId = 7, invertMask = true, rtDepthRange = new Vector2(1, 30) };
            var gi = new ScreenProcessLayer { effect = ScreenProcessEffect.RTGI, useMask = true,
                maskSource = HoACQueryKind.Identity, maskId = 513, maskDomain = HoACMaskDomain.Geometry };
            var preview = new ScreenProcessLayer { effect = ScreenProcessEffect.RTGI, debugMask = true };
            var unmasked = new ScreenProcessLayer { effect = ScreenProcessEffect.RTDI, invertMask = true };
            Array snapshot = Snapshot(di, gi, preview, unmasked);
            di.maskId = 3;
            di.invertMask = false;
            gi.useMask = false;
            Assert.That(snapshot.Length, Is.EqualTo(3));
            var group = Field<HoACQueryDescriptor>(snapshot.GetValue(0), "maskQuery");
            Assert.That(group.ShaderValue, Is.EqualTo(new Vector4(2, 7, 0, 1)));
            Assert.That(Field<Vector4>(snapshot.GetValue(0), "depthRange"), Is.EqualTo(new Vector4(1, 30, 1, 1)));
            var identity = Field<HoACQueryDescriptor>(snapshot.GetValue(1), "maskQuery");
            Assert.That(identity.ShaderValue, Is.EqualTo(new Vector4(3, 513, 2, 1)));
            Assert.That(Field<Vector4>(snapshot.GetValue(1), "depthRange").w, Is.Zero);
            Assert.That(Field<bool>(snapshot.GetValue(1), "useMask"), Is.True);
            Assert.That(Field<bool>(snapshot.GetValue(2), "useMask"), Is.False);
            Assert.That(Field<Vector4>(snapshot.GetValue(2), "depthRange"), Is.EqualTo(Vector4.zero));
        }

        [Test]
        public void StrictExclusionOnlyChangesInvertedRTMasks()
        {
            var layer = new ScreenProcessLayer { effect = ScreenProcessEffect.RTDI, useMask = true,
                maskSource = HoACQueryKind.Group, maskId = 1, rtStrictExclusion = true };
            float Mode() => Field<Vector4>(Snapshot(layer).GetValue(0), "depthRange").w;
            Assert.That(Mode(), Is.Zero);
            layer.invertMask = true;
            Assert.That(Mode(), Is.EqualTo(2f));
            layer.effect = ScreenProcessEffect.RTGI;
            Assert.That(Mode(), Is.EqualTo(2f));
            layer.rtStrictExclusion = false;
            Assert.That(Mode(), Is.EqualTo(1f));
            layer.useMask = false;
            Assert.That(Mode(), Is.Zero);
        }

        [TestCase(ScreenProcessEffect.RTDI, 11)]
        [TestCase(ScreenProcessEffect.RTGI, 10)]
        public void RTInspectorReservesMaskRowsAndPresetsKeepExclusions(ScreenProcessEffect effect, int baseRows)
        {
            var stack = ScriptableObject.CreateInstance<ScreenProcessStackVolume>();
            try
            {
                stack.layers.value.Add(new ScreenProcessLayer { effect = effect, maskSource = HoACQueryKind.Group,
                    maskId = 7, maskDomain = HoACMaskDomain.Geometry, rtGain = 3 });
                using var serialized = new SerializedObject(stack);
                var element = serialized.FindProperty("layers.m_Value").GetArrayElementAtIndex(0);
                var editor = Type.GetType(
                    "HoUrpExtension.Editor.PostProcessing.ScreenProcessStackVolumeEditor, HoUrpExtension.Editor", true);
                int Rows() => (int)editor.GetMethod("GetElementLineCount", Hidden).Invoke(null, new object[] { element });
                Assert.That(Rows(), Is.EqualTo(baseRows));
                element.FindPropertyRelative("useMask").boolValue = true;
                Assert.That(Rows(), Is.EqualTo(baseRows + 3));
                element.FindPropertyRelative("invertMask").boolValue = true;
                element.FindPropertyRelative("rtStrictExclusion").boolValue = true;
                Assert.That(Rows(), Is.EqualTo(baseRows + 4));
                editor.GetMethod("ApplyScreenProcessDefaultPreset", Hidden).Invoke(null, new object[] { element, effect });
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
            var layer = new ScreenProcessLayer { effect = ScreenProcessEffect.RTGI, useMask = true,
                maskSource = HoACQueryKind.Group, maskId = 0, invertMask = true };
            object snapshot = Snapshot(layer).GetValue(0);
            Assert.That(Field<bool>(snapshot, "useMask"), Is.True);
            Assert.That(Field<HoACQueryDescriptor>(snapshot, "maskQuery").IsValid, Is.False);
        }

        [Test]
        public void LegacyGiAssetsRemainAdditiveAndNewFieldsHaveNeutralDefaults()
        {
            var legacy = JsonUtility.FromJson<ScreenProcessLayer>(
                "{\"effect\":10,\"rtLightingMode\":0,\"intensity\":0.25}");
            Assert.That(legacy.rtGain, Is.EqualTo(1));
            Assert.That(legacy.rtTint, Is.EqualTo(Color.white));
            Assert.That(legacy.rtIndirectMode, Is.EqualTo(ScreenProcessRTLightingMode.Additive));
            Vector4 blend = Field<Vector4>(Snapshot(legacy).GetValue(0), "blend");
            Assert.That(blend.x, Is.EqualTo(1));
            Assert.That(blend.y, Is.EqualTo(.25f));
        }

        [Test]
        public void ConsumerSanitizesInvalidSettingsAndAppliesExposureOutsideOpacity()
        {
            var layer = new ScreenProcessLayer
            {
                effect = ScreenProcessEffect.RTDI, intensity = .5f, rtGain = 2, rtExposure = 2,
                rtDiffuseWeight = float.NaN, rtSpecularWeight = -1,
                rtLightingMode = (ScreenProcessRTLightingMode)99
            };
            object snapshot = Snapshot(layer).GetValue(0);
            Assert.That(Field<Vector4>(snapshot, "blend"), Is.EqualTo(new Vector4(0, .5f, 8, 0)));
            Assert.That(Field<Vector4>(snapshot, "components").x, Is.Zero);
            Assert.That(Field<Vector4>(snapshot, "components").y, Is.Zero);
            Assert.That(Snapshot(new ScreenProcessLayer { intensity = float.NaN }).Length, Is.Zero);
        }
        private static string ReadPackageFile(string relativePath)
        {
            PackageInfo package = PackageInfo.FindForAssembly(typeof(ScreenProcessRendererFeature).Assembly);
            Assert.That(package, Is.Not.Null, "Runtime package metadata is unavailable.");
            string path = Path.Combine(package.assetPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.That(File.Exists(path), Is.True, "Missing contract source: " + relativePath);
            return File.ReadAllText(path);
        }

        [Test]
        public void ProducersPublishTypedProductsBeforeOpaqueAndOwnNoCompositePass()
        {
            string di = ReadPackageFile("Runtime/RayTracing/Direct/HoRTDIRendererFeature.cs");
            string gi = ReadPackageFile("Runtime/RayTracing/Indirect/HoRTGIRendererFeature.cs");

            StringAssert.Contains("pass.renderPassEvent=RenderPassEvent.BeforeRenderingOpaques", di);
            StringAssert.Contains("pass.renderPassEvent=RenderPassEvent.BeforeRenderingOpaques", gi);
            StringAssert.Contains("ScreenProcessRTLightingResources", di);
            StringAssert.Contains("ScreenProcessRTLightingResources", gi);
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
        public void ScreenProcessConsumerUsesFrameProductsBeforeTransparents()
        {
            string events = ReadPackageFile("Runtime/Post/Screen/ScreenProcessRenderPassEvents.cs");
            string pass = ReadPackageFile("Runtime/Post/Screen/ScreenProcessRTLightingPass.cs");
            string resources = ReadPackageFile("Runtime/Post/Screen/ScreenProcessRTLightingResources.cs");

            StringAssert.Contains(
                "RTLightingComposite = RenderPassEvent.BeforeRenderingTransparents",
                events);
            StringAssert.Contains("GetOrCreate<ScreenProcessRTLightingResources>()", pass);
            StringAssert.Contains("builder.UseTexture(data.directDiffuse", pass);
            StringAssert.Contains("resourceData.cameraColor = destination", pass);
            StringAssert.Contains("ContextItem", resources);
            StringAssert.Contains("public override void Reset()", resources);
            StringAssert.Contains("directDiffuse = TextureHandle.nullHandle", resources);
            StringAssert.Contains("directSpecular = TextureHandle.nullHandle", resources);
            StringAssert.Contains("indirectDiffuse = TextureHandle.nullHandle", resources);
            StringAssert.DoesNotContain("Dictionary<Camera", resources);
        }

        [Test]
        public void ConsumerShaderKeepsReceiverDepthAndLinearHdrProductGates()
        {
            string shader = ReadPackageFile("Runtime/Post/Screen/Shaders/ScreenProcess/RTLighting.shader");

            StringAssert.Contains("_HoSPRTDirectDiffuse", shader);
            StringAssert.Contains("_HoSPRTDirectSpecular", shader);
            StringAssert.Contains("_HoSPRTIndirectDiffuse", shader);
            StringAssert.Contains("HoRTTryLoadPrimarySurfaceAtUV", shader);
            StringAssert.Contains("_CameraDepthTexture", shader);
            StringAssert.Contains("MixFogColor", shader);
            StringAssert.Contains("UNITY_COLORSPACE_GAMMA", shader);
        }

        [Test]
        public void ScreenProcessOwnsRTLayerNamesAndRTVolumesDoNotExposeCompositionUi()
        {
            string effects = ReadPackageFile("Runtime/Post/Screen/ScreenProcessEffect.cs");
            string layer = ReadPackageFile("Runtime/Post/Screen/ScreenProcessLayer.cs");
            string renderer = ReadPackageFile("Runtime/Post/Screen/ScreenProcessRendererFeature.cs");
            string stackEditor = ReadPackageFile("Editor/Post/Screen/ScreenProcessStackVolumeEditor.cs");
            string volume = ReadPackageFile("Runtime/RayTracing/Direct/HoRTDIVolume.cs");
            string giVolume = ReadPackageFile("Runtime/RayTracing/Indirect/HoRTGIVolume.cs");
            string diEditor = ReadPackageFile("Editor/RayTracing/Direct/HoRTDIVolumeEditor.cs");
            string giEditor = ReadPackageFile("Editor/RayTracing/Indirect/HoRTGIVolumeEditor.cs");

            StringAssert.Contains("RTDI = 9", effects);
            StringAssert.Contains("RTGI = 10", effects);
            StringAssert.Contains("rtLightingMode", layer);
            StringAssert.Contains("RTDI 直接光", stackEditor);
            StringAssert.Contains("RTGI 间接光", stackEditor);
            StringAssert.Contains("runtimeRTLightingLayers.Clear()", renderer);
            StringAssert.Contains("runtimeLayers.Count == 0 && !rtSettings.HasAny", renderer);
            StringAssert.DoesNotContain("合成到画面", diEditor);
            StringAssert.DoesNotContain("合成到场景", giEditor);
            StringAssert.Contains("[HideInInspector]", volume);
            StringAssert.Contains("[HideInInspector]", giVolume);
        }
    }
}
