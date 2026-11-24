using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldAkekuriFurChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Output = "TestResults/AkekuriFurNative";
        const string Character = "chr_0019_karin";
        const string FurKeyword = "_CHARACTER_FUR";
        const int Width = 960;
        const int Height = 720;
        static bool useOpenedScene;

        public static void InstallCapturedInputsAndRunBatch()
        {
            try
            {
                string capture = Environment.GetEnvironmentVariable("ENDFIELD_AKEKURI_CAPTURE");
                Need(!string.IsNullOrWhiteSpace(capture), "Set ENDFIELD_AKEKURI_CAPTURE to the original 031607 directory.");
                EndfieldFurMaterialProbe.Run();
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                int index = Array.FindIndex(viewer.characters, entry => entry?.definition?.characterId == Character);
                Need(viewer.SelectCharacter(index), "The saved Akekuri actor is unavailable.");
                HoShader.ZMD.Viewer.Editor.EndfieldAkekuriCapturedLighting.Configure(viewer.Character, capture);
                HoShader.ZMD.Viewer.Editor.EndfieldAkekuriCapturedOverlay.Configure(viewer.Character, capture);
                HoShader.ZMD.Viewer.Editor.EndfieldAkekuriCapturedShadows.Configure(viewer.Character, capture);
                const string evidence = "Akekuri capture2: source CP0-16, seven active lamps, ordered three Overlay helpers, role9 and two Rim8 caster sets; transparent fur resolves role and Spot visibility at carrier geometry.";
                if (!(viewer.Character.renderContractEvidence ?? "").Contains(evidence))
                    viewer.Character.renderContractEvidence = (viewer.Character.renderContractEvidence + " " + evidence).Trim();
                EditorUtility.SetDirty(viewer);
                EditorSceneManager.MarkSceneDirty(scene);
                Need(EditorSceneManager.SaveScene(scene), "Akekuri input configuration could not save its original scene.");
                AssetDatabase.SaveAssets();
                useOpenedScene = true;
                RunBatch();
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
            finally { useOpenedScene = false; }
        }

        public static void CompileSavedForwardBatch()
        {
            int result = 1;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Compile the fur variant on D3D11.");
                var shell = AssetDatabase.LoadAssetAtPath<Material>(
                    "Assets/EndfieldLocal/Akekuri/Materials/M_actor_karin_fur_01.mat");
                Need(shell != null && shell.IsKeywordEnabled(FurKeyword), "The saved shell variant is missing.");
                int pass = shell.FindPass("ForwardLit");
                Need(pass >= 0, "The fur surface has no ForwardLit pass.");
                ShaderUtil.CompilePass(shell, pass, true);
                var messages = ShaderUtil.GetShaderMessages(shell.shader);
                Need(messages.All(m => m.severity.ToString() != "Error"),
                    string.Join("\n", messages.Select(m => m.message)));
                Debug.Log("ZMD_AKEKURI_FUR_FORWARD_COMPILED");
                result = 0;
            }
            catch (Exception error) { Debug.LogException(error); }
            if (Application.isBatchMode) EditorApplication.Exit(result);
        }

        public static void RunInOpenedSceneBatch()
        {
            bool previous = useOpenedScene;
            useOpenedScene = true;
            try { RunBatch(); }
            finally { useOpenedScene = previous; }
        }

        public static void RunBatch()
        {
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            int result = 1;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Run the saved Viewer scene on D3D11.");
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Output);
                var forward = AssetDatabase.LoadAssetAtPath<Material>("Assets/EndfieldLocal/Akekuri/Materials/M_actor_karin_fur_01.mat");
                Need(forward != null, "The saved Fur material is unavailable.");
                ShaderUtil.CompilePass(forward,forward.FindPass("ForwardLit"),true);
                CheckShaderErrors(forward.shader);
                if (!useOpenedScene) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                if (viewer.document != null) viewer.document.enabled = false;
                int index = Array.FindIndex(viewer.characters, entry => entry?.definition?.characterId == Character);
                Need(viewer.SelectCharacter(index), "Akekuri is not available in the saved Viewer.");
                viewer.SetPaused(true);
                viewer.ResetCamera();
                var actor = viewer.Character;
                var renderers = actor.root.GetComponentsInChildren<SkinnedMeshRenderer>();
                var fur = renderers.Single(renderer => renderer.name == "S_actor_karin_fur_01_lod0");
                var hair = renderers.Single(renderer => renderer.name == "S_actor_karin_hair_01_lod0");
                Material[] saved = fur.sharedMaterials;
                CheckAssets(fur, hair, saved);
                var illumination = actor.root.GetComponent<EndfieldIlluminationPublisher>();
                Need(illumination != null && illumination.profile != null && illumination.profile.nativeSurfaceMipBiasEnabled
                    && illumination.profile.nativeSurfaceMipBias == -1f && saved[1].GetFloat("_NativeIllumination") == 1f,
                    "The configured fur material requires its exact native illumination and sample bias profile.");

                var camera = actor.controls.previewCamera;
                Vector3 oldPosition = camera.transform.position;
                Quaternion oldRotation = camera.transform.rotation;
                float oldFov = camera.fieldOfView;
                var withoutFur = new Material(saved[1]) { hideFlags = HideFlags.HideAndDontSave };
                withoutFur.DisableKeyword(FurKeyword);
                withoutFur.SetFloat("_UseCharacterFur", 0f);
                try
                {
                    var (ears, tail) = GetCloseupBounds(fur);
                    Vector3 front = Vector3.ProjectOnPlane(oldPosition - actor.root.transform.position, Vector3.up).normalized;
                    Need(front.sqrMagnitude > .5f, "Preview camera has no horizontal front direction.");
                    Vector3 side = Vector3.Cross(Vector3.up, front);
                    var earsShadow = Compare(camera, fur, saved, withoutFur, ears, front + .35f * side + .12f * Vector3.up, "ears");
                    var tailShadow = Compare(camera, fur, saved, withoutFur, tail, -front + .7f * side + .2f * Vector3.up, "tail");
                    Need(earsShadow.role + tailShadow.role > 0 && earsShadow.punctual + tailShadow.punctual > 0,
                        "Role and Rim source shadows must each change actual pixels across the two fur views.");
                    CompareNoiseMipVariants(camera, fur, saved, AssetDatabase.LoadAssetAtPath<Texture2D>(
                        "Assets/EndfieldLocal/Akekuri/SourceTextures/T_actor_karin_fur_01_M.asset"), tail);
                    CheckResidentMipBytes(saved[1]);
                    CheckCloth02ForwardAlphaClip(camera, renderers);
                    CompareNativeInputs(viewer, renderers, hair, camera);
                    CompareOverlayDepth(hair, renderers, camera);
                }
                finally
                {
                    camera.fieldOfView = oldFov;
                    camera.transform.SetPositionAndRotation(oldPosition, oldRotation);
                    fur.sharedMaterials = saved;
                    Object.DestroyImmediate(withoutFur);
                }
                Debug.Log("ZMD_AKEKURI_FUR_PASS");
                result = 0;
            }
            catch (Exception error) { Debug.LogException(error); }
            finally { ShaderUtil.allowAsyncCompilation = oldAsync; }
            if (Application.isBatchMode) EditorApplication.Exit(result);
        }

        static void CompareNativeInputs(EndfieldViewerController viewer, SkinnedMeshRenderer[] renderers,
            SkinnedMeshRenderer hair, Camera camera)
        {
            viewer.ResetCamera();
            Vector3 head = hair.bounds.center;
            camera.fieldOfView = 30f;
            Vector3 direction = Vector3.ProjectOnPlane(camera.transform.position - viewer.Character.root.transform.position, Vector3.up).normalized;
            camera.transform.SetPositionAndRotation(head + direction * 1.4f, Quaternion.LookRotation(-direction, Vector3.up));
            CheckOpaqueHairDepthEquality(hair, camera);
            Color[] native = Render(camera, "head-native-inputs-overlay-on.png");
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>();
            Need(overlay != null && overlay.visualEnabled, "Akekuri Overlay must be saved and enabled.");
            int nativeDraws = overlay.LastExecutedDrawCount;
            int nativePreDepthDraws = overlay.LastPreDepthDrawCount;
            bool enabled = overlay.visualEnabled;
            try
            {
                overlay.visualEnabled = false;
                Color[] off = Render(camera, "head-native-inputs-overlay-off.png");
                int changed = 0;
                for (int i = 0; i < native.Length; i++)
                    if (Mathf.Max(Mathf.Abs(native[i].r - off[i].r), Mathf.Abs(native[i].g - off[i].g),
                        Mathf.Abs(native[i].b - off[i].b)) > .003f) changed++;
                Debug.Log($"ZMD_AKEKURI_NATIVE_OVERLAY changedPixels={changed}; draws={nativeDraws}; preDepth={nativePreDepthDraws}");
                Need(changed > 50, "The saved Akekuri Overlay does not visibly compose the source helpers.");
                Need(nativeDraws == 3 && nativePreDepthDraws == 1, "Akekuri Overlay must execute exactly three source color helpers and one PreDepth.");
            }
            finally { overlay.visualEnabled = enabled; }
            var block = new MaterialPropertyBlock();
            var fur = renderers.Single(renderer => renderer.name == "S_actor_karin_fur_01_lod0");
            fur.GetPropertyBlock(block, 1);
            if (block.isEmpty) fur.GetPropertyBlock(block);
            Vector4 sampling = block.GetVector("_EndfieldNativeSurfaceSampling");
            Need(sampling.x == 1f && sampling.y == -1f, "The actual shell draw lost its source SampleBias publication.");
            Debug.Log("ZMD_AKEKURI_NATIVE_SAMPLING " + sampling);
        }

        static void CheckOpaqueHairDepthEquality(SkinnedMeshRenderer hair, Camera camera)
        {
            var saved = hair.sharedMaterials;
            Need(saved[0].GetFloat("_HairNativeDepthEquality") == 1f
                && saved[0].GetFloat("_HairDrawUnderBrow") == 1f,
                "The captured opaque Hair must use its selective PreGB equality.");
            var legacy = new Material(saved[0]) { hideFlags = HideFlags.HideAndDontSave };
            var hiddenHairT = new Material(saved[1]) { hideFlags = HideFlags.HideAndDontSave };
            foreach (string pass in new[] { "ForwardLit", "UniversalForwardOnly", "CharacterOutline", "SRPDefaultUnlit" })
                hiddenHairT.SetShaderPassEnabled(pass, false);
            legacy.SetFloat("_HairNativeDepthEquality", 0);
            try
            {
                Color[] native = Render(camera, "head-hair-source-receiver-equal.png");
                using (new ShadowMaterialReferenceScope(camera, saved[0], legacy))
                {
                    hair.sharedMaterials = new[] { legacy, saved[1] };
                    Color[] old = Render(camera, "head-hair-legacy-opaque-lequal.png");
                    int changed = native.Where((pixel, i) => Mathf.Max(Mathf.Abs(pixel.r - old[i].r),
                        Mathf.Abs(pixel.g - old[i].g), Mathf.Abs(pixel.b - old[i].b)) > .003f).Count();
                    Debug.Log("ZMD_AKEKURI_OPAQUE_HAIR_EQUAL changedPixels=" + changed);
                }
                // A source mask may retain every currently visible hair pixel.
                // Force an empty PreGB hair mask on the actual source mesh to
                // prove that equality really prevents its ordinary Forward.
                using (new ShadowMaterialReferenceScope(camera, saved[0], legacy))
                using (new ShadowMaterialReferenceScope(camera, saved[1], hiddenHairT))
                {
                    legacy.SetTexture("_HairBrowMask", Texture2D.blackTexture);
                    hair.sharedMaterials = new[] { legacy, hiddenHairT };
                    legacy.SetFloat("_HairNativeDepthEquality", 1);
                    Color[] selective = Render(camera, "head-hair-black-predepth-mask-equal.png");
                    legacy.SetFloat("_HairNativeDepthEquality", 0);
                    Color[] bypass = Render(camera, "head-hair-black-predepth-mask-lequal.png");
                    int controlled = selective.Where((pixel, i) => Mathf.Max(Mathf.Abs(pixel.r - bypass[i].r),
                        Mathf.Abs(pixel.g - bypass[i].g), Mathf.Abs(pixel.b - bypass[i].b)) > .003f).Count();
                    Debug.Log("ZMD_AKEKURI_OPAQUE_HAIR_EQUAL_BLACK_MASK changedPixels=" + controlled);
                    Need(controlled > 100, "The selective Hair equality failed its black-PreGB-mask positive control.");
                }
            }
            finally { hair.sharedMaterials = saved; Object.DestroyImmediate(legacy); Object.DestroyImmediate(hiddenHairT); }
        }

        [Serializable] sealed class OverlayDepthReport
        {
            public bool transportPassed, hairTDependencyObserved;
            public bool capturedHairTParityVerified = false;
            public int preDepthChangedPixels, preDepthChangedDepth, noPreDepthChangedPixels, noPreDepthChangedDepth;
            public int noHairTChangedPixels, hairTDependentPixels;
            public float preDepthMaxDepthDelta, noPreDepthMaxDepthDelta;
            public string evidence;
        }

        static void CompareOverlayDepth(SkinnedMeshRenderer hair, SkinnedMeshRenderer[] renderers, Camera camera)
        {
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>();
            Need(overlay != null && overlay.visualEnabled && overlay.PublishEarlyPreDepth,
                "Akekuri must retain the shared early PreDepth contract in its saved camera.");
            string evidence = new SerializedObject(overlay).FindProperty("earlyPreDepthEvidence").stringValue;
            var card = renderers.Single(value => value.name == "S_actor_karin_hairshadow_01_lod0").sharedMaterials.Single();
            float originalPreDepth = card.GetFloat("_EnablePreDepthPass");
            var savedHair = hair.sharedMaterials;
            var hiddenHairT = new Material(savedHair[1]) { hideFlags = HideFlags.HideAndDontSave };
            foreach (string pass in new[] { "ForwardLit", "UniversalForwardOnly", "CharacterOutline", "SRPDefaultUnlit" })
                hiddenHairT.SetShaderPassEnabled(pass, false);
            using var probe = EndfieldOverlayDepthProbe.Attach(camera);
            try
            {
                card.SetFloat("_EnablePreDepthPass", 1);
                overlay.suppressEarlyDepthPublicationForDiagnostics = true;
                Color[] oldColor = Read("head-card-private-depth.png", out var oldDepth);
                overlay.suppressEarlyDepthPublicationForDiagnostics = false;
                Color[] sourceColor = Read("head-card-shared-depth.png", out var sourceDepth);
                Need(overlay.LastDepthBridgeDrawCount == 2 && overlay.LastPreDepthDrawCount == 1,
                    "The early sequence did not seed and publish its card depth exactly once.");

                card.SetFloat("_EnablePreDepthPass", 0);
                overlay.suppressEarlyDepthPublicationForDiagnostics = true;
                Color[] noPreOld = Read("head-no-predepth-private.png", out var noPreOldDepth);
                overlay.suppressEarlyDepthPublicationForDiagnostics = false;
                Color[] noPreSource = Read("head-no-predepth-shared.png", out var noPreSourceDepth);
                Need(overlay.LastPreDepthDrawCount == 0 && overlay.LastDepthBridgeDrawCount == 2,
                    "The no-PreDepth negative control must still execute both depth bridges.");

                card.SetFloat("_EnablePreDepthPass", 1);
                Color[] noHairOld, noHairSource;
                using (new ShadowMaterialReferenceScope(camera, savedHair[1], hiddenHairT))
                {
                    hair.sharedMaterials = new[] { savedHair[0], hiddenHairT };
                    overlay.suppressEarlyDepthPublicationForDiagnostics = true;
                    noHairOld = Render(camera, "head-card-private-depth-no-hairt.png");
                    overlay.suppressEarlyDepthPublicationForDiagnostics = false;
                    noHairSource = Render(camera, "head-card-shared-depth-no-hairt.png");
                }
                var report = new OverlayDepthReport {
                    preDepthChangedPixels = Changed(oldColor, sourceColor),
                    preDepthChangedDepth = ChangedDepth(oldDepth, sourceDepth, out float maxDepth),
                    noPreDepthChangedPixels = Changed(noPreOld, noPreSource),
                    noPreDepthChangedDepth = ChangedDepth(noPreOldDepth, noPreSourceDepth, out float maxNoPreDepth),
                    noHairTChangedPixels = Changed(noHairOld, noHairSource),
                    preDepthMaxDepthDelta = maxDepth, noPreDepthMaxDepthDelta = maxNoPreDepth,
                    evidence = "Capture2 draw93-100 share DSV c5057d7e. Read back actual current-camera main depth before ordinary transparents; no-PreDepth bridge A/B is the negative control. Current Unity geometry/camera, not original-frame parity."
                };
                for (int i = 0; i < oldColor.Length; i++)
                    if (Delta((sourceColor[i] - oldColor[i]) - (noHairSource[i] - noHairOld[i]), Color.clear) > .003f)
                        report.hairTDependentPixels++;
                report.hairTDependencyObserved = report.hairTDependentPixels > 0;
                report.transportPassed = report.preDepthChangedDepth > 0
                    && report.noPreDepthChangedDepth == 0 && report.noPreDepthChangedPixels == 0;
                File.WriteAllText(Path.Combine(Output, "overlay-depth-contract.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"ZMD_AKEKURI_EARLY_DEPTH transportPassed={report.transportPassed} depth={report.preDepthChangedDepth} color={report.preDepthChangedPixels} HairT={report.hairTDependentPixels} noPreDepth={report.noPreDepthChangedDepth}/{report.noPreDepthChangedPixels}");
                Need(report.transportPassed, "The shared early card main-depth transport or its negative control failed; inspect overlay-depth-contract.json. HairT image parity remains a separate unverified boundary.");
            }
            finally
            {
                card.SetFloat("_EnablePreDepthPass", originalPreDepth);
                overlay.SetEarlyPreDepthContract(true, evidence);
                overlay.suppressEarlyDepthPublicationForDiagnostics = false;
                hair.sharedMaterials = savedHair;
                Object.DestroyImmediate(hiddenHairT);
            }

            Color[] Read(string path, out float[] depth)
            {
                probe.Request();
                Color[] color = Render(camera, path);
                AsyncGPUReadback.WaitAllRequests();
                var readback = probe.Latest;
                Need(readback != null && readback.error == null && readback.cameraInstanceId == camera.GetInstanceID()
                    && readback.width == Width && readback.height == Height && readback.data?.Length == Width * Height,
                    "The actual main depth readback failed: " + readback?.error);
                depth = readback.data;
                return color;
            }
            static int Changed(Color[] a, Color[] b) => a.Where((color, index) => Delta(color, b[index]) > .003f).Count();
            static float Delta(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
            static int ChangedDepth(float[] a, float[] b, out float max)
            {
                int count = 0; max = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    Need(float.IsFinite(a[i]) && float.IsFinite(b[i]), "Non-finite actual main depth.");
                    float delta = Mathf.Abs(a[i] - b[i]);
                    max = Mathf.Max(max, delta);
                    if (delta > 1e-7f) count++;
                }
                return count;
            }
        }

        static void CheckAssets(SkinnedMeshRenderer fur, SkinnedMeshRenderer hair, Material[] slots)
        {
            Need(fur.enabled && hair.enabled && !fur.forceRenderingOff && !hair.forceRenderingOff, "Fur and hair must render.");
            Need(slots.Select(m => m.name).SequenceEqual(new[] { "M_actor_karin_fur_02", "M_actor_karin_fur_01" }),
                "Fur base and shell slots differ from the source order.");
            Need(!slots[0].IsKeywordEnabled(FurKeyword) && slots[1].IsKeywordEnabled(FurKeyword)
                && slots[1].GetFloat("_UseCharacterFur") > .5f, "Only the shell must use the fur variant.");
            Need(slots[0].renderQueue == 2000 && slots[1].renderQueue == 3015
                && slots[1].GetFloat("_Surface") == 1f && slots[1].GetFloat("_ZWrite") == 1f
                && slots[1].GetFloat("_ZTest") == (float)CompareFunction.LessEqual
                && slots[1].GetFloat("_Cull") == (float)CullMode.Back
                && slots[1].GetFloat("_SrcBlend") == (float)BlendMode.SrcAlpha
                && slots[1].GetFloat("_DstBlend") == (float)BlendMode.OneMinusSrcAlpha, "Fur render state differs from source.");
            CheckTexture(slots[1], "_FurDirMap", "T_actor_karin_hair_01_M", 512, 10);
            var noise = slots[1].GetTexture("_FurMap") as Texture2D;
            Need(noise != null && noise.name == "T_actor_karin_fur_01_M_Stream32_SourceMip2", "The captured-size resident mip source is not bound to the shell.");
            CheckTexture(slots[1], "_FurMap", "T_actor_karin_fur_01_M_Stream32_SourceMip2", 32, 6);
            Need(slots[1].GetTextureScale("_FurMap") == new Vector2(100f, 100f), "Fur noise tiling differs from source.");
            var originalNoise = AssetDatabase.LoadAssetAtPath<Texture2D>(
                "Assets/EndfieldLocal/Akekuri/SourceTextures/T_actor_karin_fur_01_M.asset");
            Need(originalNoise != null && originalNoise.width == 128 && originalNoise.mipmapCount == 8,
                "The complete original FurMap was not preserved beside its resident mip window.");

            var mesh = fur.sharedMesh;
            Need(mesh.vertexCount == 10400 && mesh.subMeshCount == 2 && mesh.GetIndexCount(0) == 2862
                && mesh.GetIndexCount(1) == 54378, "The saved fur mesh lost its authored submeshes.");
            var uv1 = new List<Vector2>();
            mesh.GetUVs(1, uv1);
            Need(uv1.Count == mesh.vertexCount, "The saved fur mesh lost its TEXCOORD1 layer stream.");
            var layers = new int[20];
            foreach (Vector2 uv in uv1)
            {
                int layer = Mathf.RoundToInt(uv.x * 19f);
                Need(layer >= 0 && layer < layers.Length && Mathf.Abs(uv.x - layer / 19f) < 1e-5f
                    && Mathf.Abs(uv.x - uv.y) < 1e-5f, "Invalid fur shell layer.");
                layers[layer]++;
            }
            Need(layers.All(count => count == 520) && mesh.GetIndices(0).All(v => uv1[v].x == 0f)
                && mesh.GetIndices(1).All(v => uv1[v].x > 0f), "Base and 19 fur layers no longer bind to separate submeshes.");

            Material[] head = hair.sharedMaterials;
            Need(head.Select(m => m.name).SequenceEqual(new[] { "M_actor_karin_hair_01", "M_actor_karin_hairt_01" }),
                "Hair/HairT slots differ from the source order.");
            Need(head[0].renderQueue == 2450 && head[1].renderQueue == 2985
                && head[1].GetFloat("_ZTest") == (float)CompareFunction.Less && head[1].GetFloat("_ZWrite") == 1f,
                "Saved Hair/HairT queue or depth state differs from source.");
            Need(head[0].GetFloat("_HairNativeDepthEquality") == 1f && head[1].GetFloat("_HairNativeDepthEquality") == 0f,
                "Only the native opaque Hair must retain its source selective-PreGB depth equality.");
            Need(head[1].GetShaderPassEnabled("UniversalForwardOnly") && !head[1].GetShaderPassEnabled("ShadowCaster")
                && !head[1].GetShaderPassEnabled("DepthOnly") && !head[1].GetShaderPassEnabled("DepthNormalsOnly"),
                "HairT must keep Forward and exclude the generic depth and shadow routes.");
            var cloth02 = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/EndfieldLocal/Akekuri/Materials/M_actor_karin_cloth_02.mat");
            Need(cloth02 != null && cloth02.GetFloat("_AlphaClip") == 1f && cloth02.GetFloat("_ForwardAlphaClip") == 0f
                && !cloth02.GetShaderPassEnabled("DepthOnly") && !cloth02.GetShaderPassEnabled("DepthNormalsOnly")
                && !cloth02.GetShaderPassEnabled("CharacterOutline") && !cloth02.GetShaderPassEnabled("SRPDefaultUnlit"),
                "Akekuri Cloth02 must preserve source cutout in shadow/depth routes while disabling the source-disabled Forward/outline clips.");
            Need(!slots[1].GetShaderPassEnabled("DepthOnly") && !slots[1].GetShaderPassEnabled("DepthNormalsOnly")
                && !slots[1].GetShaderPassEnabled("CharacterOutline") && !slots[1].GetShaderPassEnabled("SRPDefaultUnlit"),
                "Akekuri fur shell must not draw source-disabled depth/outline routes.");
            Debug.Log($"ZMD_AKEKURI_FUR_ASSETS shells=19 vertices={mesh.vertexCount} dir=512/10 noise={noise.width}/{noise.mipmapCount} hairQueue=2450/2985");
        }

        static void CheckTexture(Material material, string property, string name, int size, int mips)
        {
            var map = material.GetTexture(property) as Texture2D;
            Need(map != null && map.name.StartsWith(name, StringComparison.Ordinal) && map.width == size && map.height == size
                && map.mipmapCount == mips && map.graphicsFormat == GraphicsFormat.RGBA_BC7_UNorm
                && map.wrapModeU == TextureWrapMode.Repeat && map.wrapModeV == TextureWrapMode.Repeat,
                property + " is not the saved linear BC7 fur texture contract.");
        }

        static (Bounds ears, Bounds tail) GetCloseupBounds(SkinnedMeshRenderer renderer)
        {
            var baked = new Mesh();
            try
            {
                renderer.BakeMesh(baked);
                Vector3[] vertices = baked.vertices;
                Vector3[] root = renderer.sharedMesh.GetIndices(0).Distinct()
                    .Select(index => renderer.transform.TransformPoint(vertices[index])).OrderBy(p => p.y).ToArray();
                int split = Enumerable.Range(1, root.Length - 1).OrderByDescending(i => root[i].y - root[i - 1].y).First();
                Need(split > 10 && root.Length - split > 10 && root[split].y - root[split - 1].y > .04f,
                    "Ear and tail carrier geometry do not form distinct height clusters in the preview pose.");
                return (Fit(root.Skip(split)), Fit(root.Take(split)));
            }
            finally { Object.DestroyImmediate(baked); }

            static Bounds Fit(IEnumerable<Vector3> points)
            {
                var bounds = new Bounds(points.First(), Vector3.zero);
                foreach (Vector3 point in points) bounds.Encapsulate(point);
                return bounds;
            }
        }

        [Serializable] sealed class FurRoleFilterReport
        {
            public string view;
            public int roleChangedPixels, punctualChangedPixels, legacyFilterChangedPixels, repeatChangedPixels;
            public int blackWhiteControlChangedPixels, currentWhiteChangedPixels;
            public float legacyFilterMaxHDRDelta;
            public bool cameraGlobalsCleared;
            public string scope = "Current saved Viewer scene, original nine-comparison role filter versus legacy Gather16 in continuous float; the legacy control deliberately does not reproduce the removed RG8 quantization. Not original-frame image parity.";
        }

        static (int role, int punctual, int filter) Compare(Camera camera, SkinnedMeshRenderer renderer, Material[] original, Material control,
            Bounds bounds, Vector3 direction, string view)
        {
            const float fov = 30f;
            camera.fieldOfView = fov;
            float distance = Mathf.Max(.8f, (bounds.extents.magnitude + .05f) / Mathf.Tan(fov * Mathf.Deg2Rad * .5f));
            Vector3 position = bounds.center + direction.normalized * distance;
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(bounds.center - position, Vector3.up));
            renderer.sharedMaterials = original;
            Color[] on = Render(camera, view + "-fur-on.png");
            var shadow = camera.GetComponent<EndfieldCharacterShadow>();
            Need(shadow != null && shadow.LastRoleMaskValid && shadow.LastPunctualVisibilityValid
                && shadow.LastRoleCasterDrawCount == 9 && shadow.LastPunctualCasterDrawCount == 16
                && shadow.LastResolvedLights == 2 && shadow.LastHairTReceiverDrawCount == 1,
                "The source role/Rim caster and transparent receiver counts did not publish: " + shadow?.LastStatus);
            Debug.Log($"ZMD_AKEKURI_NATIVE_SHADOWS {view} role={shadow.LastRoleCasterDrawCount} punctual={shadow.LastPunctualCasterDrawCount} lights={shadow.LastResolvedLights} transparent={shadow.LastHairTReceiverDrawCount}");
            int roleChanged, punctualChanged, filterChanged;
            try
            {
                shadow.furRoleFilterForDiagnostics = 1;
                Color[] legacy = Render(camera, view + "-role-legacy-gather16-float.png");
                shadow.furRoleFilterForDiagnostics = 2;
                Color[] black = Render(camera, view + "-role-forced-black-control.png");
                shadow.furRoleFilterForDiagnostics = 3;
                Color[] white = Render(camera, view + "-role-forced-white-control.png");
                int blackWhiteChanged = Changes(black,white), currentWhiteChanged = Changes(on,white);
                Need(blackWhiteChanged > 0,"The actual Fur Forward did not consume the black/white role visibility positive control.");
                shadow.furRoleFilterForDiagnostics = 0;
                shadow.enableRoleShadows = false;
                Color[] roleOff = Render(camera, view + "-role-shadow-off.png");
                Need(!shadow.LastRoleMaskValid && shadow.LastRoleCasterDrawCount == 0,
                    "Role-off control reused a previous role product.");
                shadow.enableRoleShadows = true;
                shadow.enablePunctualShadows = false;
                Color[] punctualOff = Render(camera, view + "-rim-shadow-off.png");
                Need(shadow.LastPunctualCasterDrawCount == 0, "Rim-off control still submitted source punctual casters.");
                shadow.enablePunctualShadows = true;
                Color[] repeated = Render(camera, view + "-all-shadows-repeat.png");
                roleChanged = Changes(on, roleOff); punctualChanged = Changes(on, punctualOff);
                int repeatedChanged = Changes(on, repeated);
                filterChanged = 0; float filterMax = 0;
                for (int i = 0; i < on.Length; i++)
                {
                    float delta = Mathf.Max(Mathf.Abs(on[i].r - legacy[i].r), Mathf.Abs(on[i].g - legacy[i].g), Mathf.Abs(on[i].b - legacy[i].b));
                    filterMax = Mathf.Max(filterMax, delta);
                    if (delta > 1e-6f) filterChanged++;
                }
                File.WriteAllText(Path.Combine(Output, view + "-role9-filter-contract.json"), JsonUtility.ToJson(new FurRoleFilterReport {
                    view = view, roleChangedPixels = roleChanged, punctualChangedPixels = punctualChanged,
                    legacyFilterChangedPixels = filterChanged, legacyFilterMaxHDRDelta = filterMax,
                    blackWhiteControlChangedPixels = blackWhiteChanged, currentWhiteChangedPixels = currentWhiteChanged,
                    repeatChangedPixels = repeatedChanged, cameraGlobalsCleared = true
                }, true));
                Debug.Log($"ZMD_AKEKURI_SHADOW_AB {view} role={roleChanged} Rim={punctualChanged} Role9vsGather16={filterChanged} maxHDR={filterMax:R} blackWhite={blackWhiteChanged} currentWhite={currentWhiteChanged} repeat={repeatedChanged}");
                Need(repeatedChanged == 0, "Restoring the original shadow switches did not reproduce the same HDR pixels.");
            }
            finally { shadow.enableRoleShadows = shadow.enablePunctualShadows = true; shadow.furRoleFilterForDiagnostics = 0; }
            Color[] off;
            using (new ShadowMaterialReferenceScope(camera, original[1], control))
            {
                renderer.sharedMaterials = new[] { original[0], control };
                off = Render(camera, view + "-fur-off.png");
            }
            int changed = 0;
            for (int i = 0; i < on.Length; i++)
            {
                Color delta = on[i] - off[i];
                if (Mathf.Max(Mathf.Abs(delta.r), Mathf.Abs(delta.g), Mathf.Abs(delta.b)) > .003f) changed++;
            }
            Debug.Log($"ZMD_AKEKURI_FUR_VIEW {view} changedPixels={changed}/{on.Length}");
            Need(changed >= 100, "The saved fur branch did not visibly change " + view + ".");
            return (roleChanged, punctualChanged, filterChanged);

            static int Changes(Color[] a, Color[] b) => a.Where((value, index) =>
                Mathf.Max(Mathf.Abs(value.r - b[index].r), Mathf.Abs(value.g - b[index].g), Mathf.Abs(value.b - b[index].b)) > .003f).Count();
        }

        static void CompareNoiseMipVariants(Camera camera, SkinnedMeshRenderer renderer, Material[] original,
            Texture2D full, Bounds tail)
        {
            Vector3 front = Vector3.ProjectOnPlane(camera.transform.position - tail.center, Vector3.up).normalized;
            camera.fieldOfView = 30f;
            float distance = Mathf.Max(.8f, (tail.extents.magnitude + .05f) / Mathf.Tan(15f * Mathf.Deg2Rad));
            camera.transform.SetPositionAndRotation(tail.center + front * distance,
                Quaternion.LookRotation(tail.center - (tail.center + front * distance), Vector3.up));
            var resident = new Material(original[1]) { hideFlags = HideFlags.HideAndDontSave };
            using var remap = new ShadowMaterialReferenceScope(camera, original[1], resident);
            try
            {
                renderer.sharedMaterials = new[] { original[0], resident };
                Color[] sliced = Render(camera, "tail-resident-source-mips-2-7.png");
                resident.SetTexture("_FurMap", full);
                Color[] fullMipChain = Render(camera, "tail-full-source-mip-chain.png");
                int changed = 0;
                for (int i = 0; i < sliced.Length; i++)
                    if (Mathf.Max(Mathf.Abs(sliced[i].r - fullMipChain[i].r), Mathf.Abs(sliced[i].g - fullMipChain[i].g),
                        Mathf.Abs(sliced[i].b - fullMipChain[i].b)) > .003f) changed++;
                Debug.Log($"ZMD_AKEKURI_FUR_MIP_WINDOW changedPixels={changed}/{sliced.Length}; source mip slice bytes=1392 sha256=7BE044A124B667CECCDEDD62CEFCD60102CAED180A319005CFABB0A5DFA322D1");
            }
            finally
            {
                renderer.sharedMaterials = original;
                Object.DestroyImmediate(resident);
            }
        }

        sealed class ShadowMaterialReferenceScope : IDisposable
        {
            readonly EndfieldCharacterShadow shadow;
            readonly Material[] excluded, punctual;
            public ShadowMaterialReferenceScope(Camera camera, Material original, Material replacement)
            {
                shadow = camera.GetComponent<EndfieldCharacterShadow>();
                if (shadow == null) return;
                excluded = shadow.excludedCasterMaterials;
                punctual = shadow.punctualExcludedCasterMaterials;
                shadow.excludedCasterMaterials = Remap(excluded);
                shadow.punctualExcludedCasterMaterials = Remap(punctual);
                Material[] Remap(Material[] values) => values?.Select(material => material == original ? replacement : material).ToArray();
            }
            public void Dispose()
            {
                if (shadow == null) return;
                shadow.excludedCasterMaterials = excluded;
                shadow.punctualExcludedCasterMaterials = punctual;
            }
        }

        static void CheckResidentMipBytes(Material shell)
        {
            const string originalPath = "Assets/EndfieldLocal/Akekuri/SourceTextures/T_actor_karin_fur_01_M.asset";
            var original = AssetDatabase.LoadAssetAtPath<Texture2D>(originalPath);
            var resident = shell.GetTexture("_FurMap") as Texture2D;
            Need(original != null && resident != null && original.isReadable && resident.isReadable,
                "The original and resident FurMap must remain readable for source byte verification.");
            Need(original.width == 128 && original.height == 128 && original.mipmapCount == 8
                && original.graphicsFormat == GraphicsFormat.RGBA_BC7_UNorm, "The original full BC7 FurMap was changed.");
            Need(resident.width == 32 && resident.height == 32 && resident.mipmapCount == 6
                && resident.graphicsFormat == GraphicsFormat.RGBA_BC7_UNorm, "The resident FurMap has the wrong dimensions or format.");
            byte[] fullBytes = original.GetRawTextureData<byte>().ToArray();
            byte[] slicedBytes = resident.GetRawTextureData<byte>().ToArray();
            Need(fullBytes.Length == 21872 && slicedBytes.Length == 1392
                && slicedBytes.SequenceEqual(fullBytes.Skip(20480)), "The saved resident FurMap is not a byte-preserved source mip 2–7 slice.");
            string originalHash = Hash(fullBytes);
            string residentHash = Hash(slicedBytes);
            Need(originalHash == "9EAB6076C307B4F2480715C77BBD600838B52BDE7DFD4D1F1FDD5EF92C822790"
                && residentHash == "7BE044A124B667CECCDEDD62CEFCD60102CAED180A319005CFABB0A5DFA322D1",
                "The original or resident FurMap SHA-256 differs from the audited source chain.");
            Debug.Log($"ZMD_AKEKURI_FUR_MIP_BYTES full={fullBytes.Length}/{originalHash} resident={slicedBytes.Length}/{residentHash}");

            static string Hash(byte[] bytes)
            {
                using var hash = System.Security.Cryptography.SHA256.Create();
                return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", string.Empty);
            }
        }

        static void CheckCloth02ForwardAlphaClip(Camera camera, SkinnedMeshRenderer[] actorRenderers)
        {
            const string materialName = "M_actor_karin_cloth_02";
            var renderer = actorRenderers.Single(value => value.sharedMaterials.Any(material => material != null && material.name == materialName));
            var savedMaterials = renderer.sharedMaterials;
            Material source = savedMaterials.Single(material => material != null && material.name == materialName);
            Need(source.GetFloat("_AlphaClip") == 1f && source.GetFloat("_ForwardAlphaClip") == 0f
                && source.GetShaderPassEnabled("ShadowCaster"), "Cloth02 must retain source alpha test and shadow casting while bypassing Forward clipping.");
            Vector3 position = camera.transform.position;
            Quaternion rotation = camera.transform.rotation;
            float fov = camera.fieldOfView;
            var enabled = actorRenderers.Select(value => value.enabled).ToArray();
            var probe = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            var alphaZero = new Texture2D(2, 2, TextureFormat.RGBA32, false, true)
            {
                name = "Cloth02 synthetic zero-alpha Forward probe",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var baked = new Mesh();
            try
            {
                alphaZero.SetPixels(Enumerable.Repeat(new Color(1f, 1f, 1f, 0f), 4).ToArray());
                alphaZero.Apply(false, false);
                probe.SetTexture("_BaseMap", alphaZero);
                probe.SetColor("_BaseColor", new Color(.1f, .85f, .2f, 1f));
                probe.SetFloat("_DebugMode", 1f);
                probe.SetFloat("_Cutoff", .5f);
                probe.SetFloat("_ForwardAlphaClip", 0f);
                Need(probe.GetFloat("_AlphaClip") == 1f && probe.GetShaderPassEnabled("ShadowCaster"),
                    "The probe changed Cloth02's source alpha-test or shadow route.");
                for (int i = 0; i < actorRenderers.Length; i++) actorRenderers[i].enabled = actorRenderers[i] == renderer;
                renderer.sharedMaterials = savedMaterials.Select(material => material == source ? probe : material).ToArray();
                renderer.BakeMesh(baked);
                Vector3[] vertices = baked.vertices.Select(renderer.transform.TransformPoint).ToArray();
                Need(vertices.Length > 0, "Cloth02 has no baked surface for the Forward clip probe.");
                var bounds = new Bounds(vertices[0], Vector3.zero);
                foreach (var vertex in vertices) bounds.Encapsulate(vertex);
                Vector3 front = Vector3.ProjectOnPlane(position - bounds.center, Vector3.up).normalized;
                Need(front.sqrMagnitude > .5f, "Cloth02 probe has no usable camera direction.");
                camera.fieldOfView = 30f;
                float distance = Mathf.Max(.8f, (bounds.extents.magnitude + .05f) / Mathf.Tan(15f * Mathf.Deg2Rad));
                Vector3 probePosition = bounds.center + front * distance;
                camera.transform.SetPositionAndRotation(probePosition, Quaternion.LookRotation(bounds.center - probePosition, Vector3.up));
                Color[] unclipped = Render(camera, "cloth02-forward-gate0-alpha0.png");
                probe.SetFloat("_ForwardAlphaClip", 1f);
                Color[] clipped = Render(camera, "cloth02-forward-gate1-alpha0.png");
                probe.SetFloat("_ForwardAlphaClip", 0f);
                Color[] repeat = Render(camera, "cloth02-forward-gate0-alpha0-repeat.png");
                int changed = 0, repeatChanged = 0;
                for (int i = 0; i < unclipped.Length; i++)
                {
                    if (Difference(unclipped[i], clipped[i]) > .003f) changed++;
                    if (Difference(unclipped[i], repeat[i]) > .003f) repeatChanged++;
                }
                Need(changed > 1000 && repeatChanged == 0, "Cloth02's Forward-only alpha gate did not independently control the zero-alpha surface.");
                Need(source.GetFloat("_AlphaClip") == 1f && source.GetFloat("_ForwardAlphaClip") == 0f
                    && source.GetShaderPassEnabled("ShadowCaster"), "The alpha probe modified the saved Cloth02 contract.");
                Debug.Log($"ZMD_AKEKURI_CLOTH02_FORWARD_CLIP changedPixels={changed}/{unclipped.Length} repeatChanged={repeatChanged} sourceAlphaClip=1 sourceShadowCaster=true");
            }
            finally
            {
                renderer.sharedMaterials = savedMaterials;
                for (int i = 0; i < actorRenderers.Length; i++) actorRenderers[i].enabled = enabled[i];
                camera.fieldOfView = fov;
                camera.transform.SetPositionAndRotation(position, rotation);
                Object.DestroyImmediate(baked);
                Object.DestroyImmediate(alphaZero);
                Object.DestroyImmediate(probe);
            }

            static float Difference(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
        }

        static Color[] Render(Camera camera, string path)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            var image = new Texture2D(Width, Height, TextureFormat.RGBAHalf, false, true);
            var old = RenderTexture.active;
            try
            {
                target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                CheckShaderErrors(Shader.Find("HoShader/Endfield/URP/Character"));
                Need(Shader.GetGlobalFloat("_EndfieldFurRoleShadowValid") == 0
                    && Shader.GetGlobalFloat("_EndfieldFurLegacyRoleForDiagnostics") == 0,
                    "Fur role resources leaked beyond the current camera in " + path);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                Color[] pixels = image.GetPixels();
                foreach (Color pixel in pixels)
                {
                    Need(float.IsFinite(pixel.r) && float.IsFinite(pixel.g) && float.IsFinite(pixel.b), "Non-finite HDR pixel in " + path);
                    Need(!(pixel.r > .9f && pixel.b > .9f && pixel.g < .02f && Mathf.Abs(pixel.r - pixel.b) < .02f),
                        "Possible magenta error shader in " + path);
                }
                var png = new Texture2D(Width, Height, TextureFormat.RGB24, false, true);
                try
                {
                    png.SetPixels(pixels.Select(pixel => (pixel / (1f + Mathf.Max(0f, pixel.maxColorComponent))).gamma).ToArray());
                    png.Apply();
                    File.WriteAllBytes(Path.Combine(Output, path), png.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(png); }
                return pixels;
            }
            finally
            {
                RenderTexture.active = old;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }
        }

        static void Need(bool enabled, string message)
        {
            if (!enabled) throw new InvalidDataException(message);
        }
        static void CheckShaderErrors(Shader shader)
        {
            Need(shader != null,"Character shader is unavailable.");
            var errors = ShaderUtil.GetShaderMessages(shader).Where(message => message.severity.ToString() == "Error")
                .Select(message => message.file + ":" + message.line + ": " + message.message).ToArray();
            Need(errors.Length == 0,"Character shader compilation failed: " + string.Join("\n",errors));
        }
    }
}
