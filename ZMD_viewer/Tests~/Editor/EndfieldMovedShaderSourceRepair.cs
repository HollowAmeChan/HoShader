using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Explicit repair for the SMAA source artifact imported under the old nested package path.</summary>
    public static class EndfieldMovedShaderSourceRepair
    {
        const string ShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/PostProcessing/SubpixelMorphologicalAntialiasing.shader";
        [Serializable] sealed class Report
        {
            public string utc, unity, project, path = ShaderPath, physicalPath, logicalPath, sourceBefore, sourceAfter, error;
            public bool passed, sourceUnchanged;
            public int compiledPasses;
            public string[] shaderMessages;
        }

        public static void Run()
        {
            bool passed = Audit();
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        // Keep shader cache repair and Player stripping in separate Editor processes.
        // Clearing native shader data immediately before BuildPlayer can invalidate
        // Unity 6000.3.15f1's transient pass-stripping state.
        public static bool VerifyCompleted()
        {
            const string output = "TestResults/MovedPackageRepair/shader-source-repair.json";
            if (!File.Exists(output)) return false;
            var report = JsonUtility.FromJson<Report>(File.ReadAllText(output));
            return report != null && report.passed && report.compiledPasses == 9 && report.sourceUnchanged
                && report.unity == Application.unityVersion
                && string.Equals(report.project, Path.GetFullPath("."), StringComparison.OrdinalIgnoreCase)
                && report.logicalPath == ShaderPath && File.Exists(report.physicalPath)
                && report.sourceAfter == Hash(report.physicalPath)
                && report.shaderMessages != null && report.shaderMessages.Length == 0;
        }

        public static bool Audit()
        {
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion, project = Path.GetFullPath(".") };
            try
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(ShaderPath);
                if (package == null) throw new InvalidOperationException("The official URP package is unavailable.");
                report.physicalPath = Path.Combine(package.resolvedPath, "Shaders/PostProcessing/SubpixelMorphologicalAntialiasing.shader");
                report.logicalPath = FileUtil.GetLogicalPath(report.physicalPath).Replace('\\', '/');
                if (report.logicalPath != ShaderPath) throw new InvalidOperationException("The shader source is still shadowed by a nested local package.");
                report.sourceBefore = Hash(report.physicalPath);
                if (!File.Exists(Path.Combine(Path.GetDirectoryName(report.physicalPath), "SubpixelMorphologicalAntialiasingBridge.hlsl")))
                    throw new FileNotFoundException("The original SMAA bridge is missing.");
                AssetDatabase.ImportAsset(ShaderPath.Replace(".shader", "Bridge.hlsl"), ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
                if (shader == null) throw new InvalidOperationException("The reimported official SMAA shader did not load.");
                ShaderUtil.ClearCachedData(shader);
                foreach (string preset in new[] { "_SMAA_PRESET_LOW", "_SMAA_PRESET_MEDIUM", "_SMAA_PRESET_HIGH" })
                {
                    var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    try
                    {
                        material.EnableKeyword(preset);
                        for (int pass = 0; pass < material.passCount; pass++)
                        {
                            ShaderUtil.CompilePass(material, pass, true);
                            if (!ShaderUtil.IsPassCompiled(material, pass)) throw new InvalidOperationException("SMAA pass did not compile: " + preset + ":" + pass);
                            report.compiledPasses++;
                        }
                    }
                    finally { UnityEngine.Object.DestroyImmediate(material); }
                }
                var messages = ShaderUtil.GetShaderMessages(shader);
                report.shaderMessages = messages.Select(m => m.severity + ":" + m.file + ":" + m.line + ":" + m.message).ToArray();
                report.sourceAfter = Hash(report.physicalPath);
                report.sourceUnchanged = report.sourceBefore == report.sourceAfter;
                report.passed = report.sourceUnchanged && report.compiledPasses == 9 && !ShaderUtil.ShaderHasError(shader) && !messages.Any(m => m.severity.ToString() == "Error");
                if (!report.passed) throw new InvalidOperationException("Official SMAA source reimport failed validation.");
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            const string output = "TestResults/MovedPackageRepair/shader-source-repair.json";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, JsonUtility.ToJson(report, true));
            return report.passed;
        }

        static string Hash(string path)
        {
            using (var sha = SHA256.Create()) using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
        }
    }
}
