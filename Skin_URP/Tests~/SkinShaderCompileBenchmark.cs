using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

public static class SkinShaderCompileBenchmark
{
    private const string DefaultShader = "Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/Skin.shader";
    private const string DefaultCases = "UniversalForwardOnly,ShadowCaster,DepthOnly,DepthNormalsOnly";
    private const int WarmRequestCount = 3;

    public static void Run()
    {
        string[] arguments = Environment.GetCommandLineArgs();
        string output = ReadOption(arguments, "-skinBenchmarkOutput", "SkinShaderCompileBenchmark.json");
        string cases = ReadOption(arguments, "-skinBenchmarkCases", DefaultCases);
        var report = new Report
        {
            shaderPath = ReadOption(arguments, "-skinBenchmarkShader", DefaultShader),
            unityVersion = Application.unityVersion,
            graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
            graphicsDevice = SystemInfo.graphicsDeviceName,
            buildTarget = EditorUserBuildSettings.activeBuildTarget.ToString()
        };

        try
        {
            Measure(report, cases);
        }
        catch (Exception error)
        {
            report.error = error.Message;
            throw;
        }
        finally
        {
            string outputPath = Path.GetFullPath(output);
            File.WriteAllText(outputPath, JsonUtility.ToJson(report, true));
            Debug.Log("Skin shader compile benchmark: " + outputPath);
        }
    }

    private static void Measure(Report report, string cases)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("Run the benchmark with a graphics device.");

        var timer = Stopwatch.StartNew();
        AssetDatabase.ImportAsset(report.shaderPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
        report.reimportMs = timer.Elapsed.TotalMilliseconds;

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(report.shaderPath);
        if (shader == null || !shader.isSupported || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Shader is missing, unsupported, or has import errors: " + report.shaderPath);

        report.shaderName = shader.name;
        report.dependencyHash = AssetDatabase.GetAssetDependencyHash(report.shaderPath).ToString();
        report.packageVersion = PackageInfo.FindForAssetPath(report.shaderPath)?.version;
        int subshader = ShaderUtil.GetShaderData(shader).ActiveSubshaderIndex;
        if (subshader < 0)
            throw new InvalidOperationException("Shader does not have an active SubShader.");

        var completedCases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lightMode = new ShaderTagId("LightMode");
        foreach (string item in cases.Split(','))
        {
            string[] parts = item.Trim().Split('=');
            if (parts[0].Length == 0 || parts.Length > 2 || !completedCases.Add(item.Trim()))
                throw new ArgumentException("Empty, repeated, or malformed benchmark case: " + item);

            using var measurement = new Measurement(shader);
            Material material = measurement.Material;
            string mode = parts[0];
            int pass = 0;
            while (pass < material.passCount && !string.Equals(shader.FindPassTagValue(subshader, pass, lightMode).name,
                mode, StringComparison.OrdinalIgnoreCase))
                pass++;
            if (pass == material.passCount)
                throw new ArgumentException("Shader has no pass with LightMode " + mode);

            string[] keywords = parts.Length == 2 ? parts[1].Split('+') : Array.Empty<string>();
            var passIdentifier = new PassIdentifier((uint)subshader, (uint)pass);
            foreach (string name in keywords)
            {
                LocalKeyword keyword = shader.keywordSpace.FindKeyword(name);
                if (!keyword.isValid || !ShaderUtil.PassHasKeyword(shader, passIdentifier, keyword))
                    throw new ArgumentException("Keyword is unavailable on " + mode + ": " + name);
                material.SetKeyword(keyword, true);
            }

            var sample = new Sample
            {
                lightMode = mode,
                passName = material.GetPassName(pass),
                keywords = keywords,
                compiledBeforeFirstRequest = ShaderUtil.IsPassCompiled(material, pass),
                warmRequestMs = new double[WarmRequestCount]
            };
            report.samples.Add(sample);

            Debug.Log("Skin shader compile sample: " + item);
            timer.Restart();
            ShaderUtil.CompilePass(material, pass, true);
            sample.firstRequestMs = timer.Elapsed.TotalMilliseconds;
            sample.compiledAfterFirstRequest = ShaderUtil.IsPassCompiled(material, pass);
            if (!sample.compiledAfterFirstRequest || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Pass variant failed to compile: " + item);

            for (int index = 0; index < WarmRequestCount; index++)
            {
                timer.Restart();
                ShaderUtil.CompilePass(material, pass, true);
                sample.warmRequestMs[index] = timer.Elapsed.TotalMilliseconds;
            }
        }
    }

    private static string ReadOption(string[] arguments, string option, string fallback)
    {
        int index = Array.IndexOf(arguments, option);
        if (index == -1)
            return fallback;
        if (index + 1 == arguments.Length || arguments[index + 1].StartsWith("-", StringComparison.Ordinal))
            throw new ArgumentException(option + " expects a value.");
        return arguments[index + 1];
    }

    private sealed class Measurement : IDisposable
    {
        public Material Material { get; }

        public Measurement(Shader shader)
        {
            Material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        public void Dispose() => Object.DestroyImmediate(Material);
    }

    [Serializable]
    private sealed class Report
    {
        public string shaderPath;
        public string shaderName;
        public string dependencyHash;
        public string packageVersion;
        public string unityVersion;
        public string graphicsApi;
        public string graphicsDevice;
        public string buildTarget;
        public double reimportMs;
        public List<Sample> samples = new List<Sample>();
        public string error;
    }

    [Serializable]
    private sealed class Sample
    {
        public string lightMode;
        public string passName;
        public string[] keywords;
        public bool compiledBeforeFirstRequest;
        public bool compiledAfterFirstRequest;
        public double firstRequestMs;
        public double[] warmRequestMs;
    }
}
