using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Local regression check for the com.hoshader.skin-urp package.
/// Run with: -executeMethod SkinPackageValidation.Run
/// This script lives in the throwaway validation project, never in the package.
/// </summary>
public static class SkinPackageValidation
{
    private const string ShaderName = "HoShader/Skin/URP/Skin";
    private const string PackageName = "com.hoshader.skin-urp";
    private const string GuiTypeName = "HoShader.SkinURP.Editor.SkinUrpShaderGUI";
    private const string BaseGuiTypeName = "HoShader.SkinURP.Editor.HoShaderSkinGUI";
    private const string CustomEditorDirective = "CustomEditor \"HoShader.SkinURP.Editor.SkinUrpShaderGUI\"";
    private const string GemSharedGuiTypeName = "HoShader.Editor.HoShaderGUI";

    private static readonly List<string> Problems = new List<string>();
    private static string packageRoot;

    public static void Run()
    {
        Problems.Clear();

        CheckPackages();
        CheckEditorAssembly();
        CheckShader();
        CheckMaterialAndPanel();
        CheckSrpBatcherContract();

        if (Problems.Count == 0)
        {
            Debug.Log("SKINVALIDATION RESULT=PASS");
        }
        else
        {
            foreach (string problem in Problems)
            {
                Debug.LogError("SKINVALIDATION PROBLEM: " + problem);
            }

            Debug.LogError("SKINVALIDATION RESULT=FAIL count=" + Problems.Count);
        }

        EditorApplication.Exit(Problems.Count == 0 ? 0 : 1);
    }

    private static void CheckPackages()
    {
        var registered = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();

        var ours = registered.FirstOrDefault(p => p.name == PackageName);
        if (ours == null)
        {
            Problems.Add("package '" + PackageName + "' is not registered by the Package Manager");
        }
        else
        {
            packageRoot = ours.resolvedPath;
            Debug.Log("SKINVALIDATION package=" + ours.name
                + " version=" + ours.version
                + " source=" + ours.source
                + " resolved=" + ours.resolvedPath);

            if (ours.version != "0.1.0")
            {
                Problems.Add("expected package version 0.1.0 but found " + ours.version);
            }

            // PackageInfo no longer exposes the manifest's unity field, so read the manifest.
            string manifestPath = Path.Combine(packageRoot, "package.json");
            if (!File.Exists(manifestPath))
            {
                Problems.Add("package.json not found at " + manifestPath);
            }
            else
            {
                string manifest = File.ReadAllText(manifestPath);
                if (!manifest.Contains("\"unity\": \"6000.3\""))
                {
                    Problems.Add("package.json does not declare \"unity\": \"6000.3\"");
                }

                if (!manifest.Contains("\"com.unity.render-pipelines.universal\": \"17.3.0\""))
                {
                    Problems.Add("package.json does not declare the URP 17.3.0 dependency");
                }
            }

            bool hasUrpDependency = false;
            foreach (var dependency in ours.dependencies)
            {
                if (dependency.name == "com.unity.render-pipelines.universal")
                {
                    hasUrpDependency = true;
                    Debug.Log("SKINVALIDATION declared urp dependency=" + dependency.version);
                }
            }

            if (!hasUrpDependency)
            {
                Problems.Add("resolved package does not declare com.unity.render-pipelines.universal");
            }
        }

        var urp = registered.FirstOrDefault(p => p.name == "com.unity.render-pipelines.universal");
        if (urp == null)
        {
            Problems.Add("URP is not installed in the validation project");
        }
        else
        {
            Debug.Log("SKINVALIDATION urp=" + urp.version);
            if (urp.version != "17.3.0")
            {
                Problems.Add("expected URP 17.3.0 but found " + urp.version);
            }
        }
    }

    private static void CheckEditorAssembly()
    {
        Type guiType = FindType(GuiTypeName);
        if (guiType == null)
        {
            Problems.Add("editor type " + GuiTypeName + " not found (editor assembly failed to compile?)");
            return;
        }

        if (!typeof(ShaderGUI).IsAssignableFrom(guiType))
        {
            Problems.Add(GuiTypeName + " does not derive from ShaderGUI");
        }

        Type baseType = FindType(BaseGuiTypeName);
        if (baseType == null)
        {
            Problems.Add("editor type " + BaseGuiTypeName + " not found");
        }
        else if (!typeof(ShaderGUI).IsAssignableFrom(baseType))
        {
            Problems.Add(BaseGuiTypeName + " does not derive from ShaderGUI");
        }

        // Coexistence guard: the Skin package must not shadow Gem BIRP's shared editor types.
        if (FindType(GemSharedGuiTypeName) != null)
        {
            Problems.Add(GemSharedGuiTypeName + " is defined in this project; the Skin package must not define it (CS0433 risk)");
        }

        Debug.Log("SKINVALIDATION editor gui=" + guiType.FullName
            + " base=" + (baseType != null ? baseType.FullName : "<missing>"));
    }

    private static void CheckShader()
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            Problems.Add("Shader.Find('" + ShaderName + "') returned null");
            return;
        }

        ShaderInfo info = ShaderUtil.GetAllShaderInfo().FirstOrDefault(s => s.name == ShaderName);
        if (info.name != ShaderName)
        {
            Problems.Add("shader is missing from ShaderUtil.GetAllShaderInfo()");
        }
        else
        {
            Debug.Log("SKINVALIDATION shaderinfo hasErrors=" + info.hasErrors + " supported=" + info.supported);
            if (info.hasErrors)
            {
                Problems.Add("shader compiled with errors");
            }
        }

        string assetPath = AssetDatabase.GetAssetPath(shader);
        Debug.Log("SKINVALIDATION shader assetPath=" + assetPath);
        if (string.IsNullOrEmpty(assetPath))
        {
            Problems.Add("shader has no asset path (not loaded from the package)");
            return;
        }

        if (!assetPath.Replace('\\', '/').StartsWith("Packages/" + PackageName + "/", StringComparison.Ordinal))
        {
            Problems.Add("shader was not loaded from the Skin package: " + assetPath);
        }

        string source = ReadPackageFile("Runtime/Shaders/SkinUrp.shader");
        if (source == null)
        {
            return;
        }

        if (!source.Contains(CustomEditorDirective))
        {
            Problems.Add("shader is missing the expected directive: " + CustomEditorDirective);
        }

        string[] expectedPasses =
        {
            "\"LightMode\" = \"UniversalForwardOnly\"",
            "\"LightMode\" = \"ShadowCaster\"",
            "\"LightMode\" = \"DepthOnly\"",
            "\"LightMode\" = \"DepthNormalsOnly\"",
            "\"LightMode\" = \"Meta\""
        };

        foreach (string pass in expectedPasses)
        {
            if (!source.Contains(pass))
            {
                Problems.Add("shader is missing pass " + pass);
            }
        }

        if (!source.Contains("\"RenderPipeline\" = \"UniversalPipeline\""))
        {
            Problems.Add("shader is missing the UniversalPipeline render pipeline tag");
        }
    }

    /// <summary>
    /// SRP Batcher contract: every non-texture material property must live in the
    /// UnityPerMaterial CBUFFER, and no texture property may appear there.
    /// This is the check that catches a forgotten property after an edit.
    /// </summary>
    private static void CheckSrpBatcherContract()
    {
        string shaderSource = ReadPackageFile("Runtime/Shaders/SkinUrp.shader");
        string inputSource = ReadPackageFile("Runtime/Shaders/skin_urp_input.hlsl");
        if (shaderSource == null || inputSource == null)
        {
            return;
        }

        int cbufferStart = inputSource.IndexOf("CBUFFER_START(UnityPerMaterial)", StringComparison.Ordinal);
        int cbufferEnd = inputSource.IndexOf("CBUFFER_END", StringComparison.Ordinal);
        if (cbufferStart < 0 || cbufferEnd <= cbufferStart)
        {
            Problems.Add("skin_urp_input.hlsl has no UnityPerMaterial CBUFFER");
            return;
        }

        string cbuffer = inputSource.Substring(cbufferStart, cbufferEnd - cbufferStart);

        int propertiesStart = shaderSource.IndexOf("Properties", StringComparison.Ordinal);
        int propertiesEnd = shaderSource.IndexOf("SubShader", StringComparison.Ordinal);
        if (propertiesStart < 0 || propertiesEnd <= propertiesStart)
        {
            Problems.Add("SkinUrp.shader has no readable Properties block");
            return;
        }

        string propertiesBlock = shaderSource.Substring(propertiesStart, propertiesEnd - propertiesStart);
        var declaration = new Regex(@"(_\w+)\s*\(\s*""[^""]*""\s*,\s*([^)]*)\)", RegexOptions.Compiled);

        int checkedCount = 0;
        int textureCount = 0;
        foreach (Match match in declaration.Matches(propertiesBlock))
        {
            string name = match.Groups[1].Value;
            string type = match.Groups[2].Value;

            // Word-boundary match so the "_BaseMap_ST" scale/offset entry does not
            // count as the "_BaseMap" texture being inside the CBUFFER.
            bool inCBuffer = Regex.IsMatch(cbuffer, @"\b" + Regex.Escape(name) + @"\b");

            bool isTexture = type.Contains("2D") || type.Contains("3D") || type.Contains("CUBE");
            if (isTexture)
            {
                textureCount++;
                if (inCBuffer)
                {
                    Problems.Add("texture property " + name + " must not be inside UnityPerMaterial");
                }

                continue;
            }

            checkedCount++;
            if (!inCBuffer)
            {
                Problems.Add("non-texture property " + name + " is missing from UnityPerMaterial (breaks SRP Batcher)");
            }
        }

        Debug.Log("SKINVALIDATION srpbatcher contract checked: nonTexture=" + checkedCount + " texture=" + textureCount);
    }

    private static void CheckMaterialAndPanel()
    {
        Shader shader = Shader.Find(ShaderName);
        if (shader == null)
        {
            return;
        }

        Material material = new Material(shader);
        if (material.shader != shader)
        {
            Problems.Add("new Material(shader) fell back to '" + material.shader.name + "' (shader is unusable)");
            UnityEngine.Object.DestroyImmediate(material);
            return;
        }

        string[] requiredProperties =
        {
            "_BaseMap", "_BaseColor",
            "_NormalMap", "_NormalScale",
            "_OcclusionMap", "_OcclusionStrength",
            "_Smoothness", "_ShadowCurveLUT", "_SkinResponseLUT", "_ReceiveShadows", "_AOToShadowStrength", "_SkinResponseWeight",
            "_AlphaClip", "_Cutoff",
            "_EnableRim", "_RimColor", "_RimPower", "_RimIntensity"
        };

        foreach (string property in requiredProperties)
        {
            if (!material.HasProperty(property))
            {
                Problems.Add("shader is missing property " + property);
            }
        }

        CheckKeyword(material, "_SKIN_RIM");
        CheckKeyword(material, "_ALPHATEST_ON");

        try
        {
            var editor = UnityEditor.Editor.CreateEditor(material) as MaterialEditor;
            if (editor == null)
            {
                Problems.Add("Editor.CreateEditor(material) did not produce a MaterialEditor");
            }
            else
            {
                string bound = editor.customShaderGUI != null
                    ? editor.customShaderGUI.GetType().FullName
                    : "<none>";
                Debug.Log("SKINVALIDATION editor=" + editor.GetType().FullName + " customShaderGUI=" + bound);
                if (bound != GuiTypeName)
                {
                    Problems.Add("expected the material editor to bind " + GuiTypeName + " but got " + bound);
                }

                UnityEngine.Object.DestroyImmediate(editor);
            }
        }
        catch (Exception exception)
        {
            Problems.Add("Editor.CreateEditor(material) threw: " + exception.Message);
        }

        UnityEngine.Object.DestroyImmediate(material);
    }

    private static void CheckKeyword(Material material, string keyword)
    {
        material.EnableKeyword(keyword);
        if (!material.IsKeywordEnabled(keyword))
        {
            Problems.Add("material could not enable keyword " + keyword);
            return;
        }

        material.DisableKeyword(keyword);
        if (material.IsKeywordEnabled(keyword))
        {
            Problems.Add("material could not disable keyword " + keyword);
        }
    }

    private static string ReadPackageFile(string relativePath)
    {
        if (string.IsNullOrEmpty(packageRoot))
        {
            Problems.Add("cannot read " + relativePath + ": package root is unknown");
            return null;
        }

        string path = Path.Combine(packageRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(path))
        {
            Problems.Add("missing package file: " + relativePath);
            return null;
        }

        return File.ReadAllText(path);
    }

    private static Type FindType(string fullName)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                Type type = assembly.GetType(fullName, false);
                if (type != null)
                {
                    return type;
                }
            }
            catch (Exception)
            {
                // Dynamic and reflection-only assemblies can throw; ignore them.
            }
        }

        return null;
    }
}
