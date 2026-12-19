using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

using static HoValidationRenderer;

public static class HoPlayerBuilder
{
    public static void Build()
    {
        string output = Output();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var data = AddFreshFeatures();
        AssertPrograms(data);
        var probe = new GameObject("Ho Player validation").AddComponent<HoPlayerProbe>();
        probe.features = data;
        // Keep only names. Serializing Unity Shader references here would hide stripping bugs.
        var shaders = AssetDatabase.FindAssets("t:Shader", new[] { Package + "/Runtime" })
            .Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".shader", StringComparison.Ordinal))
            .Select(p => AssetDatabase.LoadAssetAtPath<Shader>(p))
            .Where(s => s != null).ToArray();
        probe.names = shaders.Select(s => s.name).Distinct().OrderBy(n => n).ToArray();
        if (shaders.Length < 95 || shaders.Length != probe.names.Length)
            throw new InvalidOperationException("Invalid or duplicated shader entries. Count " + shaders.Length);
        foreach (Shader shader in shaders)
            if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Shader errors in " + shader.name);
        var fixtureShader = Shader.Find("Ho/Cloth/URP/Cloth");
        if (fixtureShader == null) throw new InvalidOperationException("The player fixture needs Cloth URP.");
        const string materialPath = Root + "/Fixture.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(fixtureShader) { enableInstancing = true };
            material.SetColor("_BaseColor", new Color(.88f, .72f, .54f, 1));
            AssetDatabase.CreateAsset(material, materialPath);
        }
        probe.surface = material;
        var subject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        subject.name = "Subject";
        subject.transform.localScale = Vector3.one * 2;
        subject.GetComponent<Renderer>().sharedMaterial = material;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Floor";
        floor.transform.localScale = new Vector3(12,.2f,10);
        floor.transform.position = new Vector3(0,-1.1f,0);
        floor.GetComponent<Renderer>().sharedMaterial = material;
        var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.name = "Occluder";
        block.transform.position = new Vector3(-1.4f,-.2f,.5f);
        block.transform.localScale = new Vector3(.8f,1.6f,.8f);
        block.GetComponent<Renderer>().sharedMaterial = material;
        const string scenePath = Root + "/HoPlayer.unity";
        if (!EditorSceneManager.SaveScene(scene, scenePath)) throw new IOException(scenePath);
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D12 });
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        var options = new BuildPlayerOptions
        {
            scenes = new[] { scenePath },
            locationPathName = Path.Combine(output, "HoValidation.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var result = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[HoTest] Player {result.summary.result}, {result.summary.totalErrors} errors, {result.summary.totalWarnings} warnings, {shaders.Length} package shader names.");
        if (result.summary.result != BuildResult.Succeeded || result.summary.totalErrors > 0)
            throw new InvalidOperationException("Windows Player build failed.");
    }
}
