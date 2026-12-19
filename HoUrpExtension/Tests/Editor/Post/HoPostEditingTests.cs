using System;
using System.Collections.Generic;
using System.Linq;
using HoUrpExtension.Editor.PostProcessing;
using HoUrpExtension.PostProcessing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoUrpExtension.Tests.Post
{
    public sealed class HoPostEditingTests
    {
        private HoPostVolume volume;
        private HoPostVolumeEditor inspector;
        private List<HoPostLayer> Layers => volume.layers.value;
        private SerializedProperty Items => inspector.serializedObject.FindProperty("layers.m_Value");

        [SetUp]
        public void SetUp()
        {
            volume = ScriptableObject.CreateInstance<HoPostVolume>();
            inspector = (HoPostVolumeEditor)UnityEditor.Editor.CreateEditor(volume);
            Undo.IncrementCurrentGroup();
        }

        [TearDown]
        public void TearDown()
        {
            Undo.FlushUndoRecordObjects();
            Undo.ClearUndo(volume);
            Object.DestroyImmediate(inspector);
            Object.DestroyImmediate(volume);
        }

        private void Add(params HoPostEffect[] effects)
        {
            foreach (var effect in effects) inspector.AddLayer(effect);
            inspector.ApplyLayerListChanges();
        }

        [Test]
        public void BrowserAddsEachDefinitionWithStableIdLabelHeightAndMaskPolicy()
        {
            var definitions = HoPostCatalog.All;
            CollectionAssert.AreEquivalent(Enum.GetValues(typeof(HoPostEffect)), definitions.Select(d => d.Effect));
            var visible = definitions.Where(d => d.InBrowser).ToArray();
            Assert.AreEqual(49, visible.Length);
            Add(visible.Select(d => d.Effect).ToArray());
            var expected = visible.OrderByDescending(d => d.Stage == HoPostStage.BeforeTransparents).ToArray();
            var ids = new HashSet<string>();
            for (int i = 0; i < visible.Length; i++)
            {
                var layer = Layers[i];
                Assert.AreEqual(expected[i].Effect, layer.effect);
                Assert.AreEqual(expected[i].Label, layer.name, layer.effect.ToString());
                Assert.IsTrue(Guid.TryParse(layer.Id, out _) && ids.Add(layer.Id), layer.name);
                var element = Items.GetArrayElementAtIndex(i);
                element.isExpanded = true;
                Assert.Greater(inspector.GetElementHeight(i), 24f, layer.name);
                bool mask = expected[i].Mask != HoPostMask.None && layer.effect != HoPostEffect.SurfaceMaterial;
                Assert.AreEqual(mask, layer.SupportsMask, layer.name);
                Assert.AreEqual(mask, HoPostVolumeEditor.CanDrawMask(element), layer.name);
            }
            Assert.IsFalse(volume.IsActive());
            volume.Enable.Override(true);
            Assert.IsTrue(volume.IsActive());
        }

        [Test]
        public void InterleavedFiltersAndLightingRespectTheTransparentBoundaryAndKeepTheirIds()
        {
            Add(HoPostEffect.Glow, HoPostEffect.RTGI, HoPostEffect.DepthFog, HoPostEffect.RTDI, HoPostEffect.LevelAdjustment);
            var ids = Layers.Select(l => l.Id).ToArray();
            CollectionAssert.AreEqual(new[] { HoPostEffect.RTGI, HoPostEffect.RTDI, HoPostEffect.Glow,
                HoPostEffect.DepthFog, HoPostEffect.LevelAdjustment }, Layers.Select(l => l.effect));
            var items = Items;
            foreach (var move in new[] { (0, 1, false), (3, 2, false), (1, 4, true), (3, 0, true) })
            {
                items.MoveArrayElement(move.Item1, move.Item2);
                Assert.AreEqual(move.Item3, HoPostVolumeEditor.RestoreInvalidMove(items, move.Item1, move.Item2));
            }
            inspector.ApplyLayerListChanges();
            CollectionAssert.AreEqual(new[] { ids[1], ids[0], ids[3], ids[2], ids[4] }, Layers.Select(l => l.Id));
        }

        [Test]
        public void CopyIsIndependentAndUndoRedoRestoreTheSameLayerIdentity()
        {
            Add(HoPostEffect.GradientMap, HoPostEffect.RTDI);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            inspector.InsertCopy(Layers[0]);
            Undo.FlushUndoRecordObjects();
            string id = Layers[1].Id;
            Assert.AreEqual(HoPostEffect.RTDI, Layers[1].effect);
            Assert.AreNotEqual(Layers[0].Id, id);
            Undo.PerformUndo();
            Assert.AreEqual(2, Layers.Count);
            Undo.PerformRedo();
            Assert.AreEqual(3, Layers.Count);
            Assert.AreEqual(id, Layers[1].Id);
            inspector.serializedObject.Update();
            inspector.InsertCopy(Layers[2]);
            Assert.AreNotSame(Layers[2].ramp, Layers[3].ramp);
            Assert.AreNotEqual(Layers[2].Id, Layers[3].Id);
            inspector.RemoveLayerAt(2);
            Assert.AreEqual(HoPostEffect.GradientMap, Layers[2].effect);
        }

        [Test]
        public void PresetRoundTripKeepsSettingsWithoutSceneObjectReferences()
        {
            string path = AssetDatabase.GenerateUniqueAssetPath("Assets/HoPostPresetTest.asset");
            var subject = new GameObject("Focus");
            var preset = ScriptableObject.CreateInstance<HoPostLayerPreset>();
            try
            {
                Add(HoPostEffect.DepthOfField);
                var layer = Layers[0];
                layer.depthOfFieldFocusTarget = layer.bokehZoomFocusTarget = subject.transform;
                layer.maskSemanticName = "Hair";
                layer.useMask = true;
                preset.Capture(layer);
                AssetDatabase.CreateAsset(preset, path);
                AssetDatabase.SaveAssetIfDirty(preset);
                Resources.UnloadAsset(preset);
                preset = AssetDatabase.LoadAssetAtPath<HoPostLayerPreset>(path);
                Assert.IsTrue(preset.IsValid);
                var copy = preset.InstantiateLayer();
                Assert.AreEqual(layer.effect, copy.effect);
                Assert.AreNotEqual(layer.Id, copy.Id);
                Assert.IsTrue(copy.MaskEnabled);
                Assert.AreEqual("Hair", copy.maskSemanticName);
                Assert.IsNull(copy.depthOfFieldFocusTarget);
                Assert.IsNull(copy.bokehZoomFocusTarget);
                Assert.AreSame(subject.transform, layer.depthOfFieldFocusTarget);
            }
            finally
            {
                AssetDatabase.DeleteAsset(path);
                if (preset != null) Object.DestroyImmediate(preset);
                Object.DestroyImmediate(subject);
            }
        }

        [TestCase(HoPostEffect.Glow)]
        [TestCase(HoPostEffect.IrisBlur)]
        [TestCase(HoPostEffect.RGBBlurV2)]
        [TestCase(HoPostEffect.Distortion)]
        public void UnsupportedEffectsHideMaskAndIgnoreStaleFields(HoPostEffect effect)
        {
            Add(effect);
            var layer = Layers[0];
            layer.useMask = layer.debugMask = layer.invertMask = true;
            inspector.serializedObject.Update();
            Assert.IsFalse(HoPostVolumeEditor.CanDrawMask(Items.GetArrayElementAtIndex(0)));
            Assert.IsFalse(layer.NeedsMask || layer.MaskEnabled || layer.PreviewMask);
            Assert.IsFalse(new HoPostRuntimeLayer(layer, null).sceneInputs);
            var copy = layer.Duplicate();
            Assert.IsFalse(copy.useMask || copy.debugMask || copy.invertMask);
        }

        [Test]
        public void RampCacheReusesAnUnchangedGradientAndReleasesItsOwnTextures()
        {
            var layer = new HoPostLayer { effect = HoPostEffect.GradientMap };
            using var first = new HoPostGradientRampCache();
            using var second = new HoPostGradientRampCache();
            var ramp = first.GetRamp(layer);
            Assert.AreSame(ramp, first.GetRamp(layer));
            var other = second.GetRamp(layer);
            layer.ramp.mode = GradientMode.Fixed;
            var changed = first.GetRamp(layer);
            Assert.IsTrue(ramp == null);
            Assert.IsTrue(changed != null);
            first.Dispose();
            Assert.IsTrue(changed == null);
            Assert.IsTrue(other != null);
        }

        [Test]
        public void MaterialInstancesAreIsolatedPerDrawAndDoNotChangeTheSource()
        {
            var info = HoPostCatalog.Get(HoPostEffect.LevelAdjustment);
            var source = new Material(Shader.Find(info.ShaderName));
            try
            {
                using var materials = new HoPostMaterials();
                var settings = new HoPostSettings();
                var layer = new HoPostLayer { effect = info.Effect, materialOverride = source };
                var a = materials.Resolve(layer, info, settings, 0);
                var b = materials.Resolve(layer, info, settings, 1);
                a.enableInstancing = true;
                Assert.AreNotSame(a, b);
                Assert.IsFalse(b.enableInstancing || source.enableInstancing);
                layer.materialOverride = null;
                layer.useMask = true;
                Assert.IsTrue(materials.Resolve(layer, info, settings, 0).IsKeywordEnabled("HO_POST_REGION"));
                Assert.IsFalse(source.IsKeywordEnabled("HO_POST_REGION"));
                layer.useMask = false;
                Assert.IsFalse(materials.Resolve(layer, info, settings, 0).IsKeywordEnabled("HO_POST_REGION"));
                materials.Trim(1);
                Assert.IsTrue(b == null);
            }
            finally { Object.DestroyImmediate(source); }
        }

        [Test]
        public void FrameHoldTracksLayerAndCameraAndPrunesRetiredTextures()
        {
            var a = new GameObject("First").AddComponent<Camera>();
            var b = new GameObject("Second").AddComponent<Camera>();
            try
            {
                using var effects = new ColorEffects();
                var descriptor = new RenderTextureDescriptor(48, 32, RenderTextureFormat.ARGBHalf, 0);
                Add(HoPostEffect.ChangeFrameRate, HoPostEffect.ChangeFrameRate);
                var one = effects.GetChangeFrameRateState(a, Layers[0].Id, descriptor);
                var two = effects.GetChangeFrameRateState(a, Layers[1].Id, descriptor);
                var other = effects.GetChangeFrameRateState(b, Layers[0].Id, descriptor);
                Assert.AreNotSame(one.frozenTexture, two.frozenTexture);
                Assert.AreNotSame(one.frozenTexture, other.frozenTexture);
                Assert.AreSame(one, effects.GetChangeFrameRateState(a, Layers[0].Id, descriptor));
                var beforeResize = one.frozenTexture;
                one.isValid = true;
                descriptor.width = 64;
                var resized = effects.GetChangeFrameRateState(a, Layers[0].Id, descriptor);
                Assert.IsFalse(resized.isValid);
                Assert.AreNotSame(beforeResize, resized.frozenTexture);
                Assert.AreEqual(64, resized.frozenTexture.rt.width);
                effects.Prune(a, new List<HoPostRuntimeLayer> { new(Layers[1], null) });
                Assert.IsNull(one.frozenTexture);
                Assert.IsNotNull(two.frozenTexture);
                Assert.IsNotNull(other.frozenTexture);
                effects.Prune(a, null);
                Assert.IsNull(two.frozenTexture);
            }
            finally
            {
                Object.DestroyImmediate(a.gameObject);
                Object.DestroyImmediate(b.gameObject);
            }
        }
    }
}
