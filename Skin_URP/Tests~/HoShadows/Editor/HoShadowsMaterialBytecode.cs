using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

public static class HoShadowsMaterialBytecode
{
    const string ManagedKeyword = "_HO_SHADOWS_SCREEN_PREVIEW";

    [Serializable] sealed class Results
    {
        public string compiler = "D3D / StandaloneWindows64 / Fragment";
        public bool passed;
        public string error;
        public List<Variant> variants = new();
    }

    [Serializable] sealed class Variant
    {
        public string shader, pass, artifact;
        public string[] keywords, resourceBindings, messages;
        public bool success, managed, legacyMainAtlas, legacyHoAtlas, legacyAdditionalAtlas;
        public int bytes;
        public double milliseconds;
    }

    public static bool Run(string output)
    {
        var results = new Results();
        try
        {
            bool stress = Environment.GetEnvironmentVariable("HO_SHADOWS_PILOT_STRESS_BYTECODE") == "1";
            foreach (var item in new[] { ("Ho/Skin/URP/Stylized", "Forward"), ("Ho/Environment/URP/Lit", "ForwardLit") })
            {
                if (stress && item.Item2 != "Forward") continue;
                Shader shader = Shader.Find(item.Item1);
                HoShadowsMaterialChecks.Require(shader, item.Item1);
                var subshader = ShaderUtil.GetShaderData(shader).GetSubshader(0);
                var pass = Enumerable.Range(0, subshader.PassCount).Select(subshader.GetPass).First(p => p.Name == item.Item2);
                bool punctual = stress || Environment.GetEnvironmentVariable("HO_SHADOWS_PILOT_ADDITIONAL_BYTECODE") == "1";
                bool includeSoftPunctual = Environment.GetEnvironmentVariable("HO_SHADOWS_PILOT_SOFT_PUNCTUAL") == "1";
                var groups = stress ? new[]
                {
                    new[] { "_CLUSTER_LIGHT_LOOP", "_ADDITIONAL_LIGHT_SHADOWS", "_ALPHATEST_ON", "_SKIN_FACE_SDF",
                        "_HO_GD_TENSION", "_LIGHT_COOKIES", "_SCREEN_SPACE_OCCLUSION", "_REFLECTION_PROBE_ATLAS",
                        "_REFLECTION_PROBE_BLENDING", "_REFLECTION_PROBE_BOX_PROJECTION", "LIGHTMAP_SHADOW_MIXING", "SHADOWS_SHADOWMASK" }
                } : punctual ? new[]
                {
                    new[] { "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS" },
                    new[] { "_CLUSTER_LIGHT_LOOP", "_ADDITIONAL_LIGHT_SHADOWS", "_SHADOWS_SOFT_HIGH" }
                } : new[]
                {
                    Array.Empty<string>(), new[] { "_SHADOWS_SOFT_HIGH" },
                    new[] { "_ALPHATEST_ON", "_LIGHT_COOKIES", "_SCREEN_SPACE_OCCLUSION", "LIGHTMAP_SHADOW_MIXING", "SHADOWS_SHADOWMASK" }
                };
                foreach (var group in groups)
                {
                    if (punctual && !includeSoftPunctual && group.Contains("_SHADOWS_SOFT_HIGH")) continue;
                    foreach (bool managed in stress ? new[] { true } : new[] { false, true })
                    {
                        var keywords = new[] { "_MAIN_LIGHT_SHADOWS" }.Concat(group);
                        if (managed) keywords = keywords.Append(ManagedKeyword);
                        string[] array = keywords.ToArray();
                        var timer = Stopwatch.StartNew();
                        var data = pass.CompileVariant(ShaderType.Fragment, array, ShaderCompilerPlatform.D3D,
                            BuildTarget.StandaloneWindows64, true);
                        timer.Stop();
                        var row = new Variant
                        {
                            shader = shader.name, pass = item.Item2, keywords = array, managed = managed,
                            artifact = $"variant-{results.variants.Count:00}.dxbc",
                            success = data.Success && data.ShaderData != null && data.ShaderData.Length != 0,
                            bytes = data.ShaderData?.Length ?? 0, milliseconds = timer.Elapsed.TotalMilliseconds,
                            resourceBindings = data.ResourceBindings?.Select(resource => resource.Kind + ":" + resource.Index
                                + ":" + resource.SamplerIndex + ":" + resource.Name).ToArray() ?? Array.Empty<string>(),
                            messages = data.Messages?.Select(message => message.severity + ": " + message.message).ToArray()
                                ?? Array.Empty<string>()
                        };
                        results.variants.Add(row);
                        if (row.success) File.WriteAllBytes(Path.Combine(output, row.artifact), data.ShaderData);
                        row.legacyMainAtlas = Has(row, "_MainLightShadowmapTexture");
                        row.legacyAdditionalAtlas = Has(row, "_AdditionalLightsShadowmapTexture");
                        row.legacyHoAtlas = row.resourceBindings.Any(binding => binding.StartsWith("Texture:", StringComparison.Ordinal)
                            && (binding.Contains(":_HoShadowCast") || binding.Contains(":_HoCSAtlas")
                                || binding.Contains(":_HoRTShadow")));
                        HoShadowsMaterialChecks.Require(row.success, row.artifact + " compile failed.");
                        HoShadowsMaterialChecks.Require(managed != row.legacyMainAtlas, row.artifact + " native main atlas ABI.");
                        HoShadowsMaterialChecks.Require(managed != row.legacyHoAtlas, row.artifact + " legacy Ho atlas ABI.");
                        if (punctual)
                            HoShadowsMaterialChecks.Require(managed != row.legacyAdditionalAtlas
                                && Has(row, "_HoShadowsAdditionalVisibility") == managed, row.artifact + " punctual texture bindings.");
                        if (managed)
                        {
                            HoShadowsMaterialChecks.Require(Has(row, "_HoShadowsMainVisibility")
                                && Has(row, "_HoShadowsSurfaceDepth") && Has(row, "_HoShadowsCharacterVisibility"),
                                row.artifact + " managed texture bindings.");
                        }
                        Debug.Log($"PILOT_DXBC {row.artifact} {row.shader} managed={row.managed} {row.bytes} bytes");
                    }
                }
            }
            results.passed = true;
        }
        catch (Exception error)
        {
            results.error = error.ToString();
            Debug.LogException(error);
        }
        finally { File.WriteAllText(Path.Combine(output, "materials-d3d-fragment.json"), JsonUtility.ToJson(results, true)); }
        return results.passed;
    }

    public static void RunBatch()
    {
        string output = Environment.GetEnvironmentVariable("HO_SHADOWS_PILOT_OUTPUT");
        if (!Directory.Exists(output) || File.Exists(Path.Combine(output, "materials-d3d-fragment.json")))
            throw new InvalidOperationException("Use a fresh isolated output directory.");
        if (!Run(output)) throw new InvalidOperationException("Ho Shadows bytecode check failed.");
    }

    static bool Has(Variant variant, string resource) =>
        variant.resourceBindings.Any(binding => binding.EndsWith(":" + resource, StringComparison.Ordinal));
}
