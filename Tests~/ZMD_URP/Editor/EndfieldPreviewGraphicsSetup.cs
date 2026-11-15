using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using HoShader.ZMDURP.Universal;

namespace HoShader.ZMD.Tests
{
    /// <summary>The ordinary Hub/editor/player launch must use the same API as
    /// the validated native shader chain, without a hidden test-only override.</summary>
    [InitializeOnLoad]
    public static class EndfieldPreviewGraphicsSetup
    {
        [Serializable] sealed class Report
        {
            public string utc, unity, project, currentApi, configuredApis, activeScene;
            public bool useDefaultGraphicsApis, restartRequired;
        }
        [Serializable] sealed class PreviewFrame
        {
            public string utc, api, scene, camera, aoStatus, dofStatus, overlayStatus, shadowStatus;
            public int frame, width, height, capsules, dofDispatches, overlayDraws, roleCasters, punctualCasters;
            public bool aoCurrent, dofCurrent, overlayCurrent, shadowCurrent, allCapabilitiesCurrent;
        }
        static string previousFrameSignature;

        static EndfieldPreviewGraphicsSetup()
        {
            EditorApplication.delayCall += Configure;
            RenderPipelineManager.endCameraRendering += RecordOrdinaryGameCamera;
        }

        [MenuItem("HoShader/Endfield/Open saved Game preview")]
        public static void OpenSavedGamePreview()
        {
            Configure();
            const string path = "Assets/EndfieldPreview/EndministratorPreview.unity";
            if (SceneManager.GetActiveScene().path != path)
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (SceneManager.GetSceneAt(i).isDirty)
                    { Debug.LogWarning("Save the modified scene before opening the saved Endfield Game preview."); return; }
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            }
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
            { Debug.LogWarning("The saved API setting requires one editor restart before this preview can execute."); return; }
            // This selects Unity's real Game camera rather than the Scene View
            // camera, which deliberately has no actor-specific receiver contract.
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            EditorApplication.QueuePlayerLoopUpdate();
            Debug.Log("ZMD_ORDINARY_GAME_PREVIEW_OPEN Direct3D11; original saved scene; no material or scene reconfiguration.");
        }

        static void RecordOrdinaryGameCamera(ScriptableRenderContext context, Camera camera)
        {
            if (Application.isBatchMode || camera == null || camera.cameraType != CameraType.Game) return;
            var ao = camera.GetComponent<EndfieldGroundContactOcclusion>();
            var dof = camera.GetComponent<EndfieldCameraNativeDepthOfField>();
            var overlay = camera.GetComponent<EndfieldCharacterOverlay>();
            var shadow = camera.GetComponent<EndfieldCharacterShadow>();
            if (ao == null || dof == null || overlay == null || shadow == null) return;
            int id = camera.GetInstanceID(), frame = Time.frameCount;
            var report = new PreviewFrame
            {
                utc = DateTime.UtcNow.ToString("o"), api = SystemInfo.graphicsDeviceType.ToString(),
                scene = camera.gameObject.scene.path, camera = camera.name, frame = frame,
                width = camera.pixelWidth, height = camera.pixelHeight,
                aoCurrent = ao.LastCameraInstanceId == id && ao.LastFrame == frame && ao.LastReceiverDraws > 0,
                dofCurrent = dof.LastCameraInstanceId == id && dof.LastFrame == frame && dof.LastDispatches == 11,
                overlayCurrent = overlay.LastExecutedCameraInstanceId == id && overlay.LastExecutedFrame == frame && overlay.LastExecutedDrawCount > 0,
                shadowCurrent = shadow.LastExecutedCameraInstanceId == id && shadow.LastExecutedFrame == frame
                    && shadow.LastRoleMaskValid && shadow.LastPunctualVisibilityValid,
                capsules = ao.LastCapsuleCount, dofDispatches = dof.LastDispatches, overlayDraws = overlay.LastExecutedDrawCount,
                roleCasters = shadow.LastRoleCasterDrawCount, punctualCasters = shadow.LastPunctualCasterDrawCount,
                aoStatus = ao.LastStatus, dofStatus = dof.LastStatus, overlayStatus = overlay.LastStatus, shadowStatus = shadow.LastStatus
            };
            report.allCapabilitiesCurrent = report.aoCurrent && report.dofCurrent && report.overlayCurrent && report.shadowCurrent;
            string signature = report.api + ";" + report.width + "x" + report.height + ";" + report.aoCurrent + ";"
                + report.dofCurrent + ";" + report.overlayCurrent + ";" + report.shadowCurrent + ";"
                + report.capsules + ";" + report.dofDispatches + ";" + report.overlayDraws + ";" + report.roleCasters + ";" + report.punctualCasters;
            if (signature == previousFrameSignature) return;
            previousFrameSignature = signature;
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/EditorStartup"));
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "ordinary-game-camera.json"), JsonUtility.ToJson(report, true));
        }

        [MenuItem("HoShader/Endfield/Configure validated preview graphics API")]
        public static void Configure()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var viewer = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-viewer/package.json");
            if (viewer == null) return;
            string original = Path.GetFullPath(Path.Combine(viewer.resolvedPath, "../Tests~/ZMD_viewer/UnityProject"));
            if (!string.Equals(project, original, StringComparison.OrdinalIgnoreCase)
                || !File.Exists(Path.Combine(project, "Assets/EndfieldPreview/EndministratorPreview.unity"))) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            const BuildTarget target = BuildTarget.StandaloneWindows64;
            bool changed = PlayerSettings.GetUseDefaultGraphicsAPIs(target)
                || !PlayerSettings.GetGraphicsAPIs(target).SequenceEqual(new[] { GraphicsDeviceType.Direct3D11 });
            if (changed)
            {
                PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
                PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.Direct3D11 });
                AssetDatabase.SaveAssets();
            }
            var report = new Report
            {
                utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion, project = project,
                currentApi = SystemInfo.graphicsDeviceType.ToString(),
                configuredApis = string.Join(",", PlayerSettings.GetGraphicsAPIs(target).Select(a => a.ToString())),
                useDefaultGraphicsApis = PlayerSettings.GetUseDefaultGraphicsAPIs(target),
                restartRequired = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11,
                activeScene = SceneManager.GetActiveScene().path
            };
            string folder = Path.Combine(project, "TestResults", "EditorStartup");
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "graphics-api.json"), JsonUtility.ToJson(report, true));
            if (report.restartRequired)
                Debug.LogWarning("Endfield preview is currently using " + report.currentApi
                    + ". D3D11 has now been saved in this original project's graphics API settings. "
                    + "Save your work and restart this editor once; native AO, DoF, Overlay and character cast require D3D11. "
                    + "This setup does not close the editor or discard scene changes.");
            else if (changed) Debug.Log("Endfield ordinary editor/player graphics API is now pinned to Direct3D11.");
        }
    }
}
