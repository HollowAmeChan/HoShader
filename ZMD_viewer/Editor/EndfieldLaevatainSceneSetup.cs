using System;
using System.IO;
using System.Linq;
using HoShader.ZMD.Tests;
using HoShader.ZMD.Viewer;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>
    /// Registers the imported Laevatain body as a material-preview actor in the
    /// existing saved stage. It intentionally does not synthesize native
    /// camera/lighting/feature evidence for a character without captures.
    /// </summary>
    public static class EndfieldLaevatainSceneSetup
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string PrefabPath = "Assets/EndfieldLocal/Laevatain/Laevatain.prefab";
        const string ProfilePath = "Assets/EndfieldPreview/Viewer/Laevatain.asset";
        const string ReportPath = "TestResults/LaevatainIntegration/scene-setup.json";
        const string RendererPath = "Assets/EndfieldPreview/PreviewRenderer.asset";
        const string LateHairRendererPath = "Assets/EndfieldPreview/Viewer/LaevatainRenderer.asset";
        const string LateHairLayer = "Endfield Late Hair";

        [Serializable] sealed class Report
        {
            public string schema = "zmd-laevatain-scene-setup-v1";
            public string utc, unity, scene, error, boundary;
            public bool passed, saved, reopened, materialPreviewOnly, actorAvailable, independentCamera;
            public int characters, motions, renderers, materials;
        }

        [MenuItem("HoShader/Endfield Viewer/Register Laevatain material preview")]
        public static void SetupMenu() => SetupBatch();

        public static void ApplyCapturedLighting(EndfieldViewerCharacter entry, string captureDirectory)
        {
            if (entry?.definition?.characterId != "chr_0016_laevat" || entry.root == null || entry.controls?.previewCamera == null)
                throw new ArgumentException("The saved Laevatain actor and its preview camera are required.", nameof(entry));
            EndfieldLaevatainCapturedLighting.Configure(entry.root, entry.controls.previewCamera, captureDirectory);
        }

        public static void ApplyCapturedRoleShadow(EndfieldViewerCharacter entry, string captureDirectory)
        {
            if (entry?.definition?.characterId != "chr_0016_laevat" || entry.root == null
                || entry.controls?.previewCamera == null || string.IsNullOrWhiteSpace(captureDirectory))
                throw new ArgumentException("Assign the saved Laevatain actor, its camera and capture 2.");
            var camera = entry.controls.previewCamera;
            var receiver = camera.GetComponent<EndfieldCharacterReceiver>();
            var lighting = entry.root.GetComponent<EndfieldPunctualPublisher>();
            if (receiver == null || receiver.subject != entry.root.transform || lighting == null)
                throw new InvalidDataException("Laevatain's captured receiver and light publisher are required.");
            if (lighting.lights.Length != 9 || lighting.lights.Any(light => light == null || light.requiresShadow))
                throw new InvalidDataException("Laevatain capture 2 requires nine punctual lights without shadow records.");
            var cloth = entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(mesh => mesh.name == "S_actor_laevat_cloth_03_lod0").sharedMaterial;
            if (cloth == null || cloth.name != "M_actor_laevat_cloth_03" || !cloth.HasProperty("_AtlasCasterDitherAlpha"))
                throw new InvalidDataException("Laevatain Cloth03 requires the captured dithered atlas caster.");
            string pool = Path.Combine(captureDirectory, "deduped", "2032999e.buf");
            byte[] bytes = EndfieldCapturedLightingInputs.ReadWindow(pool, 140800, 6400,
                "9230d455de827507d9b058f70c8ed0dd3eedd583cc456e603e7cd124c82f9143");
            var shadow = camera.GetComponent<EndfieldCharacterShadow>() ?? camera.gameObject.AddComponent<EndfieldCharacterShadow>();
            shadow.subject = entry.root.transform;
            shadow.punctualPublisher = lighting;
            shadow.enableRoleShadows = true;
            shadow.enablePunctualShadows = false;
            shadow.SetCapturedRoleContract(bytes, lighting.sourceToWorld,
                "Laevatain capture 2, resolve draw 55 PS b3 and role caster draws 14-23; cloth03 stochastic alpha.");
            shadow.enabled = true;
            cloth.SetFloat("_AtlasCasterDitherAlpha", 1);
            EditorUtility.SetDirty(shadow);
            EditorUtility.SetDirty(cloth);
        }

        public static void ApplyCapturedEyeOverlay(EndfieldViewerCharacter entry, string captureDirectory)
        {
            if (entry?.definition?.characterId != "chr_0016_laevat" || entry.root == null
                || entry.controls?.previewCamera == null || string.IsNullOrWhiteSpace(captureDirectory))
                throw new ArgumentException("Assign the saved Laevatain actor, its camera, and capture 2.");
            var lighting = entry.root.GetComponent<EndfieldPunctualPublisher>();
            if (lighting == null)
                throw new InvalidDataException("Install Laevatain's captured illumination before the eye Overlay.");
            string pool = Path.Combine(captureDirectory, "deduped", "2032999e.buf");
            byte[] globals = EndfieldCapturedLightingInputs.ReadWindow(pool, 66048, 3328, "2c5e63adb1d129a170d23a901d8ededbff7d3089767ea545a12602fb83d3fea2");
            byte[] direction = EndfieldCapturedLightingInputs.ReadWindow(pool, 21760, 33024, "8d5809c632d9c719174d3ec1e08e50e36c6c6ff6b000dca8004ba6381b87eb53");
            var eye = entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(renderer => renderer.name == "S_actor_laevat_eyeshadow_01_lod0");
            var materials = eye.sharedMaterials;
            if (materials.Length != 2) throw new InvalidDataException("Expected two source eye Overlay slots.");
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                string name = i == 0 ? "M_eyewhiteshadow_common_01" : "M_eyeshadow_common_02";
                if (material == null || material.name != name || material.rawRenderQueue != -1
                    || material.GetTexture("_BaseMap")?.name != "T_actor_common_eyeshadow_0" + (i + 1) + "_M"
                    || material.GetFloat("_OverlayStencilRef") != (i == 0 ? 4 : 20)
                    || material.GetFloat("_EnablePreDepthPass") != 0 || material.GetFloat("_UseGrayAsAlpha") != 1
                    || material.FindPass("EndfieldOverlay") < 0)
                    throw new InvalidDataException("Laevatain eye Overlay differs from captured slot " + i + ".");
            }
            var camera = entry.controls.previewCamera;
            var receiver = camera.GetComponent<EndfieldCharacterReceiver>() ?? camera.gameObject.AddComponent<EndfieldCharacterReceiver>();
            receiver.subject = entry.root.transform;
            receiver.generateReceivers = true;
            receiver.enabled = true;
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>() ?? camera.gameObject.AddComponent<EndfieldCharacterOverlay>();
            overlay.subject = entry.root.transform;
            overlay.sourceDirectionalLightX = BitConverter.ToSingle(direction, 0);
            overlay.opaqueOcclusionTolerance = .0001f;
            overlay.SetFogContract(globals, lighting.sourceToWorld, "Laevatain capture 2, multiply draws 81 and 82.");
            overlay.visualEnabled = true;
            overlay.enabled = true;
            camera.allowMSAA = false;
            foreach (var material in materials)
            {
                EndfieldYvonneSceneSetup.ConfigureNativeOverlayMaterial(material);
                EditorUtility.SetDirty(material);
            }
            eye.shadowCastingMode = ShadowCastingMode.Off;
            eye.receiveShadows = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(eye);
            EditorUtility.SetDirty(camera);
            EditorUtility.SetDirty(receiver);
            EditorUtility.SetDirty(overlay);
        }

        public static void ApplyCapturedHairOverlay(EndfieldViewerCharacter entry)
        {
            if (entry?.definition?.characterId != "chr_0016_laevat" || entry.root == null
                || entry.controls?.previewCamera == null)
                throw new ArgumentException("Assign the saved Laevatain actor and camera.", nameof(entry));
            var camera = entry.controls.previewCamera;
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>();
            if (overlay == null || overlay.subject != entry.root.transform)
                throw new InvalidDataException("Install Laevatain's captured eye Overlay before her late hair pass.");

            var meshes = entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var hair = meshes.Single(mesh => mesh.name == "S_actor_laevat_hair_01_lod0");
            var card = meshes.Single(mesh => mesh.name == "S_actor_laevat_hairshadow_01_lod0");
            var cloth = meshes.Single(mesh => mesh.name == "S_actor_laevat_cloth_03_lod0").sharedMaterial;
            var hairSlots = hair.sharedMaterials;
            int hairTSlot = Array.FindIndex(hairSlots, material => material != null && material.name == "M_actor_laevat_hairt_01");
            var material = card.sharedMaterials.Single();
            if (hairTSlot != 1 || hairSlots[hairTSlot].rawRenderQueue != 2985
                || cloth == null || cloth.rawRenderQueue != 3000
                || material == null || material.name != "M_hairshadow_common_04" || material.rawRenderQueue != 2990
                || material.GetTexture("_BaseMap")?.name != "T_actor_common_hairshadow_01_M"
                || material.GetFloat("_OverlayStencilRef") != 4 || material.GetFloat("_EnablePreDepthPass") != 1
                || material.GetFloat("_OverlayDisableDrawUnderHair") != 0 || material.GetFloat("_UseGrayAsAlpha") != 1)
                throw new InvalidDataException("Laevatain transparent slots or hair Overlay inputs differ from captured draws 84–88.");

            ConfigureLateHairRenderer(camera, hair, hairTSlot, overlay, LateHairRendererPath, LateHairLayer,
                "Laevatain capture 2, HairT 84, outline 85, hair Overlay predepth 86 and multiply 87, Cloth03 88.");
            EndfieldYvonneSceneSetup.ConfigureNativeOverlayMaterial(material);
            card.shadowCastingMode = ShadowCastingMode.Off;
            card.receiveShadows = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(card);
            EditorUtility.SetDirty(material);
        }

        internal static void ConfigureLateHairRenderer(Camera camera, SkinnedMeshRenderer hair, int hairTSlot,
            EndfieldCharacterOverlay overlay, string rendererPath, string layerName, string evidence)
        {
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var normalRenderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (pipeline == null || normalRenderer == null || !pipeline.rendererDataList.ToArray().Contains(normalRenderer))
                throw new InvalidDataException("The original Viewer renderer must be registered with the current URP pipeline.");
            int layer = GetLateHairLayer(layerName);
            int layerMask = 1 << layer;
            if ((normalRenderer.transparentLayerMask.value & layerMask) == 0
                || (normalRenderer.opaqueLayerMask.value & layerMask) == 0
                || (normalRenderer.prepassLayerMask.value & layerMask) == 0)
                throw new InvalidDataException("The default Viewer renderer must draw the late hair layer normally.");
            if (Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Any(renderer => renderer != hair && renderer.gameObject.layer == layer))
                throw new InvalidDataException("The late hair layer is already used by another renderer.");

            var orderedRenderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (orderedRenderer == null)
            {
                if (!AssetDatabase.CopyAsset(RendererPath, rendererPath))
                    throw new IOException("Could not create the captured HairT Renderer configuration.");
                orderedRenderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            }
            if (orderedRenderer == null || !orderedRenderer.rendererFeatures.OfType<EndfieldCharacterOverlayRendererFeature>().Any(feature => feature.isActive))
                throw new InvalidDataException("The captured HairT Renderer is missing the Overlay feature.");
            orderedRenderer.prepassLayerMask = normalRenderer.prepassLayerMask;
            orderedRenderer.opaqueLayerMask = normalRenderer.opaqueLayerMask;
            orderedRenderer.transparentLayerMask = normalRenderer.transparentLayerMask.value & ~layerMask;
            EditorUtility.SetDirty(orderedRenderer);
            int rendererIndex = RegisterRenderer(pipeline, orderedRenderer);

            hair.gameObject.layer = layer;
            camera.cullingMask |= layerMask;
            var cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.SetRenderer(rendererIndex);
            overlay.SetLateHairContract(hair, hairTSlot, rendererIndex, evidence);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hair.gameObject);
            EditorUtility.SetDirty(camera);
            EditorUtility.SetDirty(cameraData);
            EditorUtility.SetDirty(overlay);
        }

        static int GetLateHairLayer(string layerName)
        {
            int layer = LayerMask.NameToLayer(layerName);
            if (layer >= 0) return layer;
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset").First());
            var layers = settings.FindProperty("layers");
            for (int i = 8; i < layers.arraySize; i++)
            {
                var slot = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(slot.stringValue)) continue;
                slot.stringValue = layerName;
                settings.ApplyModifiedPropertiesWithoutUndo();
                return i;
            }
            throw new InvalidDataException("The Viewer has no unused user layer for the captured HairT pass.");
        }

        static int RegisterRenderer(UniversalRenderPipelineAsset pipeline, UniversalRendererData renderer)
        {
            var asset = new SerializedObject(pipeline);
            var list = asset.FindProperty("m_RendererDataList");
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == renderer) return i;
            int index = list.arraySize;
            list.InsertArrayElementAtIndex(index);
            list.GetArrayElementAtIndex(index).objectReferenceValue = renderer;
            asset.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            return index;
        }

        public static void SetupBatch()
        {
            var report = new Report {
                utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                scene = ScenePath,
                boundary = "Laevatain is registered as a material-preview actor with an independent camera and real staged motions. Native capture lighting, AO, DoF, overlay, receiver, role/floor shadow, hair-shadow timing and pixel parity remain unverified interfaces."
            };
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                var definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
                if (prefab == null || definition == null || definition.characterId != "chr_0016_laevat")
                    throw new InvalidDataException("Import the Laevatain formal actor candidate before scene registration.");
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                // Opening the large saved preview scene can unload editor-only
                // asset references held before the scene load. Resolve the
                // formal assets again before instantiating or assigning them.
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
                if (prefab == null || definition == null || definition.characterId != "chr_0016_laevat")
                    throw new InvalidDataException("Laevatain formal assets were unloaded while opening the preview scene.");
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                if (viewer == null) throw new InvalidDataException("The saved Endfield viewer is absent.");
                var existingIndex = viewer.characters == null ? -1 : Array.FindIndex(viewer.characters,
                    c => c?.definition != null && c.definition.characterId == definition.characterId);
                EndfieldViewerCharacter registered;
                if (existingIndex >= 0 && existingIndex < (viewer.characters?.Length ?? 0))
                {
                    // Do not retain the old scene root. It may be an unpacked
                    // FBX instance with stale bind poses even when its profile
                    // and Animator references look valid.
                    var stale = viewer.characters[existingIndex];
                    if (stale?.controls?.previewCamera != null) Object.DestroyImmediate(stale.controls.previewCamera.gameObject);
                    if (stale?.controls != null) Object.DestroyImmediate(stale.controls.gameObject);
                    if (stale?.root != null) Object.DestroyImmediate(stale.root);
                    var remaining = viewer.characters.ToList(); remaining.RemoveAt(existingIndex); viewer.characters = remaining.ToArray();
                    existingIndex = -1;
                    registered = null;
                }
                // Always instantiate the currently imported formal prefab;
                // this keeps mesh bind poses and the scene registration in
                // the same source revision.
                {
                    var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    actor.name = "Laevatain material preview actor";
                    // The strict FBX already carries the same front basis as
                    // the successful Seraph import. Keep the actor root at
                    // identity; an extra half-turn shows the static actor's
                    // back and makes the preview disagree with the source.
                    actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    // The formal FBX may keep its playable Animator below an
                    // imported wrapper root; retain that exact playback root.
                    var animator = actor.GetComponentInChildren<Animator>(true);
                    if (animator == null || animator.runtimeAnimatorController == null)
                        throw new InvalidDataException("Laevatain prefab has no Animator controller.");
                    var baseline = viewer.characters.FirstOrDefault(c => c?.definition != null && c.definition.characterId == "chr_0003_endminf");
                    var baselineCamera = baseline?.controls?.previewCamera;
                    var cameraObject = new GameObject("Laevatain material preview camera");
                    SceneManager.MoveGameObjectToScene(cameraObject, scene);
                    var camera = cameraObject.AddComponent<Camera>();
                    if (baselineCamera != null)
                    {
                        camera.CopyFrom(baselineCamera);
                        var sourceData = baselineCamera.GetUniversalAdditionalCameraData();
                        var targetData = camera.GetUniversalAdditionalCameraData();
                        EditorUtility.CopySerialized(sourceData, targetData);
                    }
                    else
                    {
                        camera.fieldOfView = 35f;
                        camera.nearClipPlane = .03f;
                        camera.farClipPlane = 100f;
                    }
                    camera.tag = "Untagged";
                    // Match the narrow Endministrator lens while keeping the
                    // complete 1.8 m character inside the frame.
                    // The preserved Endministrator stage looks toward +Z from
                    // the front side. Keep this ordinary preview camera on the
                    // same side; the captured Seraph camera uses a separate
                    // source-basis contract and must not be copied here.
                    camera.transform.position = new Vector3(0f, 1.05f, 5.0f);
                    camera.transform.LookAt(new Vector3(0f, .85f, 0f), Vector3.up);
                    var controlsObject = new GameObject("Laevatain material preview controls");
                    SceneManager.MoveGameObjectToScene(controlsObject, scene);
                    var controls = controlsObject.AddComponent<EndfieldPreviewControls>();
                    controls.animator = animator;
                    controls.clips = definition.motions.Select(m => m?.clip).ToArray();
                    controls.previewCamera = camera;
                    controls.useSourceOverview = false;
                    controls.cameraTarget = actor.transform;
                    controls.fullHeight = definition.height;
                    controls.externalInterface = true;
                    controls.showControls = false;
                    controls.selectedClip = 0;
                    registered = new EndfieldViewerCharacter {
                        definition = definition, root = actor, animator = animator, controls = controls,
                        materialPreviewOnly = true,
                        renderContractEvidence = "Complete local Laevatain body/material source import; independent preview camera only. Native capture feature contract is intentionally withheld."
                    };
                    var list = viewer.characters?.ToList() ?? new System.Collections.Generic.List<EndfieldViewerCharacter>();
                    list.Add(registered);
                    viewer.characters = list.ToArray();
                    existingIndex = list.Count - 1;
                }
                report.materialPreviewOnly = registered.materialPreviewOnly;
                report.actorAvailable = registered.IsAvailable;
                report.independentCamera = registered.controls != null && registered.controls.previewCamera != null
                    && (viewer.characters == null || viewer.characters.All(c => c == null || c.controls == null || c == registered || c.controls.previewCamera != registered.controls.previewCamera));
                report.renderers = registered.root.GetComponentsInChildren<Renderer>(true).Length;
                report.materials = registered.root.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials ?? Array.Empty<Material>()).Where(m => m != null).Distinct().Count();
                report.motions = definition.motions.Count(m => m != null && m.IsPlayable);
                report.characters = viewer.characters.Length;
                if (!report.actorAvailable || !report.independentCamera || report.renderers == 0 || report.materials == 0 || report.motions < 12)
                    throw new InvalidDataException("Laevatain material-preview actor contract is incomplete.");
                viewer.selectedCharacter = existingIndex;
                foreach (var character in viewer.characters)
                    if (character?.root != null) character.root.SetActive(character == registered);
                EditorUtility.SetDirty(viewer);
                EditorSceneManager.MarkSceneDirty(scene);
                report.saved = EditorSceneManager.SaveScene(scene);
                if (!report.saved) throw new InvalidDataException("Laevatain preview scene did not save.");
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                report.reopened = scene.isLoaded;
                viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                var reopened = viewer?.characters?.FirstOrDefault(c => c?.definition != null && c.definition.characterId == definition.characterId);
                report.passed = report.saved && report.reopened && reopened != null && reopened.IsAvailable && reopened.materialPreviewOnly;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_LAEVAT_SCENE_SETUP_OK" : "ZMD_LAEVAT_SCENE_SETUP_REJECTED") + " report=" + ReportPath);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }
    }
}
