using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMD.Tests;
using HoShader.ZMD.Viewer;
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
    internal static class EndfieldPreviewDepthState
    {
        internal static bool UseForwardDepthTest(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != "HoShader/Endfield/URP/Character"
                || material.renderQueue > (int)RenderQueue.GeometryLast || material.GetFloat("_Surface") >= .5f
                || material.GetFloat("_MaterialType") >= 4.5f || material.GetFloat("_ZWrite") < .5f
                || material.GetFloat("_ZTest") != (float)CompareFunction.Equal
                || !material.GetShaderPassEnabled("UniversalForwardOnly") || !material.GetShaderPassEnabled("ForwardLit"))
                return false;

            // These preview cameras fill active depth during the opaque color
            // pass. The separate character receiver cannot seed that buffer.
            material.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            return true;
        }

        [MenuItem("HoShader/Endfield Viewer/Repair registered opaque preview depth")]
        public static void RepairImportedMaterials()
        {
            var folders = new[] { "Assets/EndfieldLocal/Yvonne/Materials", "Assets/EndfieldLocal/Laevatain/Materials" }
                .Where(AssetDatabase.IsValidFolder).ToArray();
            if (folders.Length == 0) return;

            var repaired = AssetDatabase.FindAssets("t:Material", folders)
                .Select(guid => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(UseForwardDepthTest).ToArray();
            foreach (var material in repaired)
            {
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }
            Debug.Log($"ZMD_PREVIEW_DEPTH_REPAIRED {repaired.Length} material(s): {string.Join(", ", repaired.Select(m => m.name))}");
        }
    }

    /// <summary>
    /// Registers the formal Yvonne body as a material-preview actor in the
    /// existing saved stage. Native capture features remain separate contracts.
    /// </summary>
    public static class EndfieldYvonneSceneSetup
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string PrefabPath = "Assets/EndfieldLocal/Yvonne/YvonneFormal.prefab";
        const string ProfilePath = "Assets/EndfieldPreview/Viewer/Yvonne.asset";
        const string CharacterId = "chr_0017_yvonne";
        const string ReportPath = "TestResults/YvonneIntegration/scene-setup.json";

        // The two masks share a mesh and must keep the source renderer slot order.
        static readonly string[] OverlayNames =
        {
            "M_eyewhiteshadow_common_01", "M_eyeshadow_common_02", "M_hairshadow_common_03"
        };

        [Serializable] sealed class Report
        {
            public string schema = "zmd-yvonne-scene-setup-v1";
            public string utc, unity, scene, error, boundary;
            public bool passed, saved, reopened, materialPreviewOnly, actorAvailable, independentCamera;
            public int characters, motions, renderers, materials;
        }

        [MenuItem("HoShader/Endfield Viewer/Register Yvonne material preview")]
        public static void SetupMenu() => SetupBatch();

        public static void InstallCapturedOverlayBatch()
        {
            try
            {
                string capture = Environment.GetEnvironmentVariable("ENDFIELD_YVONNE_OVERLAY_CAPTURE");
                if (string.IsNullOrWhiteSpace(capture))
                    throw new InvalidDataException("Set ENDFIELD_YVONNE_OVERLAY_CAPTURE to the audited Yvonne capture 2 directory.");
                const string evidence = "Yvonne capture 2, draws 93-96. Original fog PS b1 and directional VS b3.";
                byte[] pool = File.ReadAllBytes(Path.Combine(capture, "deduped", "eb1b06f3.buf"));
                byte[] globals = ReadCapturedWindow(pool, 4128, 208, "6e154f9053fde70f0dce017f1db28eea1a62c75206418369ee7a5fabfe88a964");
                byte[] direction = ReadCapturedWindow(pool, 1360, 2064, "ccbdd90db1737c100099b298b6fa4b903b564eab9bdbaa34b9563501c8f79231");
                if (BitConverter.ToSingle(globals, 83 * 16 + 8) > 0)
                    throw new InvalidDataException("The capture requires a volumetric scattering texture.");

                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                var entry = viewer?.characters?.SingleOrDefault(actor => actor?.definition?.characterId == CharacterId);
                var camera = entry?.controls?.previewCamera;
                if (camera == null || entry.root == null)
                    throw new InvalidDataException("Yvonne and her preview camera are required in the saved Viewer scene.");
                var renderers = entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var helpers = renderers.Where(renderer =>
                    renderer.sharedMaterials.Any(material => material != null && OverlayNames.Contains(material.name))).ToArray();
                var eye = helpers.Single(renderer => renderer.sharedMaterials.Length == 2);
                var hair = helpers.Single(renderer => renderer.sharedMaterials.Length == 1);
                var materials = eye.sharedMaterials.Concat(hair.sharedMaterials).ToArray();
                if (!materials.Select(material => material.name).SequenceEqual(OverlayNames)
                    || materials.Any(material => material.FindPass("EndfieldOverlay") < 0
                        || material.FindPass("EndfieldOverlayPreDepth") < 0))
                    throw new InvalidDataException("Yvonne overlay material order or shader passes differ from the source.");
                for (int i = 0; i < 2; i++)
                    if (materials[i].GetTexture("_BaseMap")?.name != "T_actor_common_eyeshadow_0" + (i + 1) + "_M")
                        throw new InvalidDataException("Yvonne overlay mask differs from the source at slot " + i);

                var receiver = camera.GetComponent<EndfieldCharacterReceiver>() ?? camera.gameObject.AddComponent<EndfieldCharacterReceiver>();
                receiver.subject = entry.root.transform;
                receiver.generateReceivers = true;
                receiver.enabled = true;

                var overlay = camera.GetComponent<EndfieldCharacterOverlay>() ?? camera.gameObject.AddComponent<EndfieldCharacterOverlay>();
                overlay.subject = entry.root.transform;
                overlay.sourceDirectionalLightX = BitConverter.ToSingle(direction, 0);
                overlay.opaqueOcclusionTolerance = .0001f;
                overlay.SetFogContract(globals, entry.root.transform.localToWorldMatrix * Matrix4x4.Scale(new Vector3(-1, 1, -1)),
                    evidence + " Live Viewer camera and receiver geometry.");
                overlay.visualEnabled = true;
                overlay.enabled = true;
                camera.allowMSAA = false;

                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    material.SetFloat("_OverlayStencilRef", i == 1 ? 20 : 4);
                    material.SetFloat("_ShadowAngleRange", i == 1 ? .0001f : 0);
                    material.renderQueue = i == 2 ? 2910 : -1;
                    ConfigureNativeOverlayMaterial(material);
                    EditorUtility.SetDirty(material);
                }
                foreach (var helper in helpers)
                {
                    helper.shadowCastingMode = ShadowCastingMode.Off;
                    helper.receiveShadows = false;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(helper);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
                string overlayEvidence = "Eye and hair Overlay use " + evidence;
                if (!(entry.renderContractEvidence ?? "").Contains(overlayEvidence))
                    entry.renderContractEvidence = (entry.renderContractEvidence + " " + overlayEvidence).Trim();
                EditorUtility.SetDirty(viewer);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Could not save Yvonne's camera configuration.");
                AssetDatabase.SaveAssets();
                Debug.Log("ZMD_YVONNE_OVERLAY_INSTALLED 2 eye layers, 1 hair layer.");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        public static void ApplyCapturedLighting(EndfieldViewerCharacter entry, string captureDirectory, bool enableCapturedShadows = false)
        {
            if (entry?.definition?.characterId != CharacterId || entry.root == null || entry.controls?.previewCamera == null)
                throw new ArgumentException("The saved Yvonne actor and its preview camera are required.", nameof(entry));
            var camera = entry.controls.previewCamera;
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>();
            if (overlay == null)
                throw new InvalidDataException("Install Yvonne's Overlay before publishing her captured lighting.");
            var pool = File.ReadAllBytes(Path.Combine(captureDirectory, "deduped", "eb1b06f3.buf"));
            var globals = ReadCapturedWindow(pool, 4128, 208, "6e154f9053fde70f0dce017f1db28eea1a62c75206418369ee7a5fabfe88a964");
            Matrix4x4 sourceToPreview = EndfieldYvonneCapturedLighting.CreateSourceToPreview(entry.root.transform);
            EndfieldYvonneCapturedLighting.Configure(entry.root, camera, sourceToPreview, captureDirectory, enableCapturedShadows);
            overlay.SetFogContract(globals, sourceToPreview, overlay.sourceFogEvidence);
            EditorUtility.SetDirty(overlay);
        }

        static byte[] ReadCapturedWindow(byte[] pool, int first, int count, string expected)
        {
            var bytes = new byte[count * 16];
            Buffer.BlockCopy(pool, first * 16, bytes, 0, bytes.Length);
            using var sha = SHA256.Create();
            if (!string.Equals(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Yvonne overlay capture window failed SHA-256 verification.");
            return bytes;
        }

        internal static void ConfigureNativeOverlayMaterial(Material material)
        {
            material.SetFloat("_OverlayNative", 1);
            material.SetFloat("_Surface", 1);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetFloat("_RenderStateMode", 1);
            material.SetFloat("_SrcBlend", (float)BlendMode.Zero);
            material.SetFloat("_DstBlend", (float)BlendMode.SrcColor);
            material.SetFloat("_AlphaSrcBlend", (float)BlendMode.One);
            material.SetFloat("_AlphaDstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_ZTest", (float)CompareFunction.LessEqual);
            material.SetFloat("_Cull", (float)CullMode.Back);
            for (int index = 0; index < material.passCount; index++)
            {
                string pass = material.GetPassName(index);
                string lightMode = material.shader.FindPassTagValue(index, new ShaderTagId("LightMode")).name;
                bool enabled = pass == "EndfieldOverlay"
                    || pass == "EndfieldOverlayPreDepth" && material.GetFloat("_EnablePreDepthPass") > .5f;
                material.SetShaderPassEnabled(pass, enabled);
                if (!string.IsNullOrEmpty(lightMode) && lightMode != pass)
                    material.SetShaderPassEnabled(lightMode, enabled);
            }
        }

        public static void SetupBatch()
        {
            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("o"),
                unity = Application.unityVersion,
                scene = ScenePath,
                boundary = "Yvonne is registered as a material-preview actor with an independent camera and staged body motions. Native capture lighting, AO, DoF, overlay, receiver, role/floor shadow, VFX timing and pixel parity remain unverified interfaces."
            };
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                var definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
                RequireFormalAssets(prefab, definition);

                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                // Scene loading may unload editor-only references acquired before
                // the open; resolve the formal assets again before assignment.
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(ProfilePath);
                RequireFormalAssets(prefab, definition);

                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                if (viewer == null) throw new InvalidDataException("The saved Endfield viewer is absent.");
                int existingIndex = viewer.characters == null ? -1 : Array.FindIndex(viewer.characters,
                    c => c?.definition != null && c.definition.characterId == CharacterId);
                EndfieldViewerCharacter registered;
                // Always rebuild the character root from the formal prefab. A
                // previous scene can contain an unpacked or stale FBX instance;
                // repairing only its serialized references leaves the old bind
                // poses in place and produces the characteristic exploded mesh.
                if (existingIndex >= 0 && existingIndex < (viewer.characters?.Length ?? 0))
                {
                    var stale = viewer.characters[existingIndex];
                    if (stale?.controls?.previewCamera != null) Object.DestroyImmediate(stale.controls.previewCamera.gameObject);
                    if (stale?.controls != null) Object.DestroyImmediate(stale.controls.gameObject);
                    if (stale?.root != null) Object.DestroyImmediate(stale.root);
                    var remaining = viewer.characters.ToList(); remaining.RemoveAt(existingIndex); viewer.characters = remaining.ToArray();
                    existingIndex = -1;
                }
                {
                    var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    actor.name = "Yvonne material preview actor";
                    // Preserve the formal import's local -Z front basis.
                    actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    var animator = actor.GetComponentInChildren<Animator>(true);
                    if (animator == null || animator.runtimeAnimatorController == null)
                        throw new InvalidDataException("Yvonne prefab has no Animator controller.");

                    var baseline = viewer.characters?.FirstOrDefault(c => c?.definition != null && c.definition.characterId == "chr_0003_endminf");
                    var baselineCamera = baseline?.controls?.previewCamera;
                    var cameraObject = new GameObject("Yvonne material preview camera");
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
                    camera.transform.position = new Vector3(0f, 1.05f, -5.0f);
                    camera.transform.LookAt(new Vector3(0f, .85f, 0f), Vector3.up);

                    var controlsObject = new GameObject("Yvonne material preview controls");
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
                    registered = new EndfieldViewerCharacter
                    {
                        definition = definition,
                        root = actor,
                        animator = animator,
                        controls = controls,
                        materialPreviewOnly = true,
                        renderContractEvidence = "Complete local Yvonne body/material source import; independent preview camera only. Native capture feature contract is intentionally withheld."
                    };
                    var list = viewer.characters?.ToList() ?? new List<EndfieldViewerCharacter>();
                    // Replace a stale serialized Yvonne slot instead of appending a
                    // duplicate that would make the first-id reopen check ambiguous.
                    if (existingIndex >= 0 && existingIndex < list.Count) list[existingIndex] = registered;
                    else { list.Add(registered); existingIndex = list.Count - 1; }
                    viewer.characters = list.ToArray();
                }

                report.materialPreviewOnly = registered.materialPreviewOnly;
                report.actorAvailable = registered.IsAvailable;
                report.independentCamera = registered.controls != null && registered.controls.previewCamera != null
                    && (viewer.characters == null || viewer.characters.All(c => c == null || c.controls == null || c == registered
                        || c.controls.previewCamera != registered.controls.previewCamera));
                report.renderers = registered.root.GetComponentsInChildren<Renderer>(true).Length;
                report.materials = registered.root.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(r => r.sharedMaterials ?? Array.Empty<Material>())
                    .Where(m => m != null).Distinct().Count();
                report.motions = definition.motions?.Count(m => m != null && m.IsPlayable) ?? 0;
                report.characters = viewer.characters.Length;
                if (!report.actorAvailable || !report.independentCamera || report.renderers == 0 || report.materials == 0 || report.motions == 0)
                    throw new InvalidDataException("Yvonne material-preview actor contract is incomplete.");

                viewer.selectedCharacter = existingIndex;
                foreach (var character in viewer.characters)
                    if (character?.root != null) character.root.SetActive(character == registered);
                EditorUtility.SetDirty(viewer);
                EditorSceneManager.MarkSceneDirty(scene);
                report.saved = EditorSceneManager.SaveScene(scene);
                if (!report.saved) throw new InvalidDataException("Yvonne preview scene did not save.");

                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                report.reopened = scene.isLoaded;
                viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                var reopened = viewer?.characters?.FirstOrDefault(c => c?.definition != null && c.definition.characterId == CharacterId);
                report.passed = report.saved && report.reopened && reopened != null && reopened.IsAvailable && reopened.materialPreviewOnly;
            }
            catch (Exception error)
            {
                report.error = error.ToString();
                Debug.LogException(error);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, JsonUtility.ToJson(report, true));
            Debug.Log((report.passed ? "ZMD_YVONNE_SCENE_SETUP_OK" : "ZMD_YVONNE_SCENE_SETUP_REJECTED")
                + " report=" + ReportPath);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static void RequireFormalAssets(GameObject prefab, EndfieldCharacterDefinition definition)
        {
            if (prefab == null || definition == null || definition.characterId != CharacterId || definition.motions == null)
                throw new InvalidDataException("Import the Yvonne formal actor before scene registration.");
        }
    }
}
