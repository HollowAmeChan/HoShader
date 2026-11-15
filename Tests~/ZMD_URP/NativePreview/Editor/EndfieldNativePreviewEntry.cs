using System;
using System.IO;
using HoShader.ZMDURP.ResearchAnimatedContinuousDoFEditorV2c;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HoShader.ZMDURP.NativePreview.Editor
{
    /// <summary>Explicit entry for a freshly bootstrapped Editor-only preview.</summary>
    public static class EndfieldNativePreviewEntry
    {
        [Serializable] sealed class Launch
        {
            public string schema,configurationPath,configurationSha256;
            public bool editorPreviewOnly,playerSupported;
        }
        public static void RunBatch(){RequireLinearProject();EndfieldNativeAnimatedContinuousDoFPreviewBatchV2c.RunBatch();}
        public static void BuildSceneOnly(){RequireLinearProject();EndfieldNativeAnimatedContinuousDoFPreviewBatchV2c.BuildSceneOnly();}

        [MenuItem("HoShader/Endfield Native Preview/Open prepared scene")]
        public static void OpenManual()
        {
            RequireLinearProject();
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Open the prepared scene in Edit mode.");
            var launch=ReadLaunch();
            var configuration=EndfieldNativeAnimatedContinuousDoFSessionFactoryV2c.ReadConfig(launch.configurationPath,launch.configurationSha256);
            if(!File.Exists(configuration.outputScene))EndfieldNativeAnimatedContinuousDoFPreviewBatchV2c.PrepareManual(launch.configurationPath,launch.configurationSha256);
            else EditorSceneManager.OpenScene(configuration.outputScene,OpenSceneMode.Single);
        }
        [MenuItem("HoShader/Endfield Native Preview/Play continuous Editor preview")]
        public static void PlayManual()
        {
            OpenManual();
            EditorApplication.isPlaying=true;
        }
        static void RequireLinearProject()
        {
            if(PlayerSettings.colorSpace!=ColorSpace.Linear||QualitySettings.activeColorSpace!=ColorSpace.Linear)
                throw new InvalidOperationException("NativePreview requires a freshly installed, pinned Linear project before scene preparation or rendering. Re-export/bootstrap the dataset; do not relax the native GPU gate.");
        }
        static Launch ReadLaunch()
        {
            string project=Path.GetDirectoryName(Application.dataPath);
            var value=JsonUtility.FromJson<Launch>(File.ReadAllText(Path.Combine(project,".nativepreview/launch.json")));
            if(value==null||value.schema!="endfield-native-preview-local-launch-v1"||!value.editorPreviewOnly||value.playerSupported)throw new InvalidDataException("Install a pinned external dataset with NativePreview CLI first. Player rendering is not supported.");
            return value;
        }
    }
}
