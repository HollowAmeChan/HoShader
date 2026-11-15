using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    public static class EndfieldPlayerBuild
    {
        const string Scene = "Assets/EndfieldPreview/EndministratorPreview.unity";

        [Serializable] sealed class Result
        {
            public string schema = "zmd-endfield-player-build-v1";
            public string unity;
            public string scene;
            public string output;
            public string result;
            public string utc;
            public int errors;
            public int warnings;
            public long bytes;
            public double seconds;
            public string[] messages;
        }

        [MenuItem("HoShader/Endfield/Build Windows preview player")]
        public static void Build()
        {
            EndfieldPreviewGraphicsSetup.Configure();
            if (!File.Exists(Scene)) throw new FileNotFoundException("Build the local preview scene first.", Scene);
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string folder = Path.Combine(project, "TestResults", "Player");
            string executable = Path.Combine(folder, "EndfieldPreview.exe");
            Directory.CreateDirectory(folder);
            EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
            AssetDatabase.SaveAssets();
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.runInBackground = true;
            var build = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { Scene },
                locationPathName = executable,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.StrictMode | BuildOptions.CleanBuildCache
            });
            var summary = build.summary;
            var result = new Result
            {
                unity = Application.unityVersion,
                scene = Scene,
                output = executable,
                result = summary.result.ToString(),
                utc = DateTime.UtcNow.ToString("o"),
                errors = (int)summary.totalErrors,
                warnings = (int)summary.totalWarnings,
                bytes = (long)summary.totalSize,
                seconds = summary.totalTime.TotalSeconds,
                messages = build.steps.SelectMany(s => s.messages)
                    .Where(m => m.type == LogType.Error || m.type == LogType.Exception || m.type == LogType.Warning)
                    .Select(m => m.type + ": " + m.content).Take(100).ToArray()
            };
            string report = Path.Combine(folder, "player-build.json");
            File.WriteAllText(report, JsonUtility.ToJson(result, true));
            if (summary.result != BuildResult.Succeeded || summary.totalErrors != 0)
                throw new InvalidOperationException("Windows preview player build failed. See " + report);
            Debug.Log("ZMD_PLAYER_BUILD_OK " + executable + " | report=" + report);
        }
    }
}
