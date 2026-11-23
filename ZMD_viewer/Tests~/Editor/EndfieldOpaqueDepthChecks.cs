using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldOpaqueDepthChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Output = "TestResults/ViewerRenderRegressions";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string DepthTest = "_ZTest";
        const int Width = 960;
        const int Height = 540;

        public static void RunBatch()
        {
            bool previousAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
                    throw new InvalidOperationException("Use the Viewer project's D3D11 camera configuration.");
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Output);
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                if (viewer.document != null) viewer.document.enabled = false;
                bool camerasValid = CheckCameraReset(viewer);
                Check(viewer, "chr_0017_yvonne");
                Check(viewer, "chr_0016_laevat");
                CheckHair(viewer);
                foreach (string id in new[] { "chr_0004_pelica", "chr_0013_aglina", "chr_0025_ardelia", "chr_0009_azrila", "chr_0019_karin" })
                {
                    var actor = Select(viewer, id);
                    Render(actor.controls.previewCamera, id + "-overlay-isolated.png");
                }
                EditorApplication.Exit(camerasValid ? 0 : 1);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
            finally { ShaderUtil.allowAsyncCompilation = previousAsync; }
        }

        static EndfieldViewerCharacter Select(EndfieldViewerController viewer, string id)
        {
            int index = Array.FindIndex(viewer.characters, entry => entry?.definition?.characterId == id);
            if (!viewer.SelectCharacter(index)) throw new InvalidDataException("Viewer selection failed for " + id);
            viewer.ResetCamera();
            return viewer.Character;
        }

        static bool CheckCameraReset(EndfieldViewerController viewer)
        {
            bool valid = true;
            foreach (var entry in viewer.characters.Where(entry => entry?.IsAvailable == true))
            {
                var actor = Select(viewer, entry.definition.characterId);
                var camera = actor.controls.previewCamera;
                Vector3 position = camera.transform.position;
                Quaternion rotation = camera.transform.rotation;
                camera.transform.SetPositionAndRotation(position + Vector3.right, Quaternion.Euler(0f, 180f, 0f) * rotation);
                viewer.ResetCamera();
                bool restored = Vector3.Distance(position, camera.transform.position) < 1e-4f
                    && Quaternion.Angle(rotation, camera.transform.rotation) < .05f;
                var target = actor.root.transform;
                float front = Vector3.Dot(Vector3.ProjectOnPlane(-target.forward, Vector3.up).normalized,
                    Vector3.ProjectOnPlane(camera.transform.position - target.position, Vector3.up).normalized);
                bool formal = actor.materialPreviewOnly && (!actor.controls.useSourceOverview || actor.controls.sourceOverview == null);
                Debug.Log($"ZMD_CAMERA_RESET {actor.definition.characterId} restored={restored} formal={formal} front={front:R}");
                valid &= restored && (!formal || front > 0f);
            }
            return valid;
        }

        static void Check(EndfieldViewerController viewer, string id)
        {
            var actor = Select(viewer, id);
            var camera = actor.controls.previewCamera;

            var bindings = actor.root.GetComponentsInChildren<Renderer>()
                .Where(renderer => renderer.enabled && !renderer.forceRenderingOff)
                .Select(renderer => (renderer, saved: renderer.sharedMaterials))
                .Where(binding => binding.saved.Any(IsPreviewOpaque)).ToArray();
            var clones = new Dictionary<Material, Material>();
            var shadow = camera.GetComponent<EndfieldCharacterShadow>();
            var exclusions = shadow == null ? null : shadow.excludedCasterMaterials;
            try
            {
                foreach (var (renderer, saved) in bindings)
                {
                    var materials = (Material[])saved.Clone();
                    for (int slot = 0; slot < materials.Length; slot++)
                    {
                        Material material = materials[slot];
                        if (!IsPreviewOpaque(material)) continue;
                        if (!clones.TryGetValue(material, out var replacement))
                        {
                            replacement = new Material(material) { name = material.name, hideFlags = HideFlags.HideAndDontSave };
                            clones.Add(material, replacement);
                        }
                        materials[slot] = replacement;
                    }
                    renderer.sharedMaterials = materials;
                }
                if (exclusions != null)
                    shadow.excludedCasterMaterials = RemapExclusions(exclusions, clones);
                if (clones.Count == 0)
                    throw new InvalidDataException(id + " has no saved regular opaque preview materials.");
                Debug.Log($"ZMD_OPAQUE_DEPTH {id} materials={string.Join(",", clones.Keys.Select(material => material.name))}");
                Compare(camera, clones.Values, id + "-initial");

                var motion = actor.definition.motions.Select((entry, index) => (entry, index))
                    .First(pair => pair.entry?.IsPlayable == true && pair.entry.id.EndsWith("_equip_to_overview", StringComparison.OrdinalIgnoreCase));
                if (!viewer.PlayMotion(motion.index)) throw new InvalidDataException("Viewer playback failed for " + motion.entry.id);
                viewer.SetPaused(true);
                viewer.Seek(.5f);
                viewer.ResetCamera();
                Debug.Log($"ZMD_OPAQUE_DEPTH {id} motion={motion.entry.id} seconds={motion.entry.clip.length * .5f:R}");
                Compare(camera, clones.Values, id + "-overview");
            }
            finally
            {
                foreach (var (renderer, saved) in bindings) renderer.sharedMaterials = saved;
                if (shadow != null) shadow.excludedCasterMaterials = exclusions;
                foreach (var material in clones.Values) Object.DestroyImmediate(material);
            }
        }

        static bool IsPreviewOpaque(Material material) => material != null && material.shader != null
            && material.shader.name == CharacterShader && material.renderQueue <= (int)RenderQueue.GeometryLast
            && material.GetFloat("_Surface") < .5f && material.GetFloat("_MaterialType") < 4.5f
            && material.GetFloat("_ZWrite") > .5f && material.GetFloat(DepthTest) == (float)CompareFunction.LessEqual
            && material.GetShaderPassEnabled("UniversalForwardOnly") && material.GetShaderPassEnabled("ForwardLit");

        static void CheckHair(EndfieldViewerController viewer)
        {
            var actor = Select(viewer, "chr_0015_lifeng");
            var camera = actor.controls.previewCamera;
            var shadow = camera.GetComponent<EndfieldCharacterShadow>();
            var renderer = actor.root.GetComponentsInChildren<Renderer>().Single(value => value.name.Contains("_hair_01_"));
            var saved = renderer.sharedMaterials;
            var clones = saved.Where(material => material != null).Distinct().ToDictionary(material => material,
                material => new Material(material) { name = material.name, hideFlags = HideFlags.HideAndDontSave });
            var exclusions = shadow.excludedCasterMaterials;
            bool rimEnabled = shadow.enablePunctualShadows;
            try
            {
                renderer.sharedMaterials = RemapExclusions(saved, clones);
                if (exclusions != null) shadow.excludedCasterMaterials = RemapExclusions(exclusions, clones);
                Render(camera);
                var baseline = Render(camera, "lifeng-hair-baseline.png");
                var hairT = clones.Values.Single(material => material.GetFloat("_Surface") == 1f);
                if (hairT.GetFloat("_LateHairOutlineNativeAlpha") != 1f)
                    throw new InvalidDataException("Lifeng HairT outline alpha was not saved.");
                hairT.SetFloat("_LateHairOutlineNativeAlpha", 0f);
                var oldOutline = Render(camera, "lifeng-hairt-alpha-before.png");
                hairT.SetFloat("_LateHairOutlineNativeAlpha", 1f);
                var overlay = camera.GetComponent<EndfieldCharacterOverlay>();
                bool overlayEnabled = overlay.visualEnabled;
                viewer.SetFeature("Overlay", false);
                var noOverlay = Render(camera, "lifeng-overlay-off.png");
                viewer.SetFeature("Overlay", overlayEnabled);
                shadow.enablePunctualShadows = false;
                var noRimShadow = Render(camera, "lifeng-hair-rim-shadow-off.png");
                shadow.enablePunctualShadows = rimEnabled;
                var opaque = clones.Values.Single(material => material.GetFloat("_Surface") == 0f);
                float opaqueStrength = opaque.GetFloat("_OutlineStrength");
                opaque.SetFloat("_OutlineStrength", 0f);
                var noOpaqueOutline = Render(camera, "lifeng-opaque-outline-off.png");
                opaque.SetFloat("_OutlineStrength", opaqueStrength);
                hairT.SetFloat("_OutlineStrength", 0f);
                var noHairTOutline = Render(camera, "lifeng-hairt-outline-off.png");
                int overlayChanged = Changed(baseline, noOverlay);
                Debug.Log($"ZMD_HAIR_LIFENG alphaChanged={Changed(baseline, oldOutline)} overlayChanged={overlayChanged} rimShadowChanged={Changed(baseline, noRimShadow)} opaqueOutlineChanged={Changed(baseline, noOpaqueOutline)} hairTOutlineChanged={Changed(baseline, noHairTOutline)}");
                if (!overlayEnabled || overlayChanged == 0)
                    throw new InvalidDataException("The configured dedicated Overlay must still affect the scene.");
            }
            finally
            {
                shadow.enablePunctualShadows = rimEnabled;
                shadow.excludedCasterMaterials = exclusions;
                renderer.sharedMaterials = saved;
                foreach (var material in clones.Values) Object.DestroyImmediate(material);
            }
        }

        static Material[] RemapExclusions(Material[] source, Dictionary<Material, Material> replacements) => source
            .Select(material => material != null && replacements.TryGetValue(material, out var clone) ? clone : material).ToArray();

        static void Compare(Camera camera, IEnumerable<Material> materials, string prefix)
        {
            Render(camera);
            Color[] lessEqual = Render(camera, prefix + "-less-equal.png");
            SetDepth(CompareFunction.Equal);
            Color[] equal = Render(camera, prefix + "-equal.png");
            SetDepth(CompareFunction.Never);
            // This state deliberately suppresses the forward draw while keeping all other passes.
            Color[] never = Render(camera);
            SetDepth(CompareFunction.Equal);
            Color[] equalRepeat = Render(camera);
            SetDepth(CompareFunction.LessEqual);
            Color[] lessEqualRepeat = Render(camera);
            int recovered = Changed(equal, lessEqual), absent = Changed(equal, never);
            int oldRepeat = Changed(equal, equalRepeat), savedRepeat = Changed(lessEqual, lessEqualRepeat);
            Debug.Log($"ZMD_OPAQUE_DEPTH {prefix} lessEqualChanged={recovered} neverChanged={absent} repeatChanged={oldRepeat} savedRepeat={savedRepeat}");
            if (recovered <= 1000 || absent >= recovered / 20 || oldRepeat != 0 || savedRepeat != 0)
                throw new InvalidDataException("Saved forward depth did not consistently recover the missing opaque surface: " + prefix);

            void SetDepth(CompareFunction comparison)
            {
                foreach (var material in materials) material.SetFloat(DepthTest, (float)comparison);
            }
        }

        static int Changed(Color[] baseline, Color[] comparison)
        {
            int count = 0;
            for (int index = 0; index < baseline.Length; index++)
            {
                Color delta = comparison[index] - baseline[index];
                if (!float.IsFinite(delta.r) || !float.IsFinite(delta.g) || !float.IsFinite(delta.b))
                    throw new InvalidDataException("A depth comparison produced a nonfinite color.");
                if (Mathf.Abs(delta.r) > .003f || Mathf.Abs(delta.g) > .003f || Mathf.Abs(delta.b) > .003f) count++;
            }
            return count;
        }

        static Color[] Render(Camera camera, string file = null)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var image = new Texture2D(Width, Height, TextureFormat.RGBAHalf, false, true);
            var previous = RenderTexture.active;
            try
            {
                target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                Color[] pixels = image.GetPixels();
                if (file != null)
                {
                    var png = new Texture2D(Width, Height, TextureFormat.RGB24, false, true);
                    try
                    {
                        png.SetPixels(pixels.Select(pixel => (pixel / (1f + Mathf.Max(0f, pixel.maxColorComponent))).gamma).ToArray());
                        png.Apply();
                        File.WriteAllBytes(Path.Combine(Output, file), png.EncodeToPNG());
                    }
                    finally { Object.DestroyImmediate(png); }
                }
                return pixels;
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }
        }
    }
}
