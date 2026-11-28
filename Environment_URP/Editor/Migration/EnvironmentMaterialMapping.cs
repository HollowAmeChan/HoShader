using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.EnvironmentURP.Editor
{
    internal static class EnvironmentMaterialMapping
    {
        private readonly struct SourceProfile
        {
            internal readonly string Name;
            internal readonly string Guid;
            internal readonly bool Transparent;
            internal readonly bool Cutout;
            internal readonly bool Outline;
            internal readonly string SkyDestination;
            internal readonly long BuiltInFileId;

            internal SourceProfile(string name, string guid, bool transparent = false, bool cutout = false,
                bool outline = false, string skyDestination = null, long builtInFileId = 0)
            {
                Name = name;
                Guid = guid;
                Transparent = transparent;
                Cutout = cutout;
                Outline = outline;
                SkyDestination = skyDestination;
                BuiltInFileId = builtInFileId;
            }
        }

        private enum LegacyUV
        {
            Independent,
            MainThenTexture,
            MainOnly,
        }

        private const string BuiltInGuid = "0000000000000000f000000000000000";

        private static readonly Dictionary<string, SourceProfile> Profiles = new(StringComparer.Ordinal)
        {
            ["Opaque"] = new("lilToon", "df12117ecd77c31469c224178886498e"),
            ["Cutout"] = new("Hidden/lilToonCutout", "85d6126cae43b6847aff4b13f4adb8ec", cutout: true),
            ["Transparent"] = new("Hidden/lilToonTransparent", "165365ab7100a044ca85fc8c33548a62", transparent: true),
            ["Outline"] = new("Hidden/lilToonOutline", "efa77a80ca0344749b4f19fdd5891cbe", outline: true),
            ["CutoutOutline"] = new("Hidden/lilToonCutoutOutline", "3b4aa19949601f046a20ca8bdaee929f", cutout: true, outline: true),
            ["TransparentOutline"] = new("Hidden/lilToonTransparentOutline", "3c79b10c7e0b2784aaa4c2f8dd17d55e", transparent: true, outline: true),
            ["GradientSky"] = new("Ho/MMD/Stage/Gradient Sky", "64b7d223ae0706843b709155ddf221e7", skyDestination: "Ho/Environment/URP/Sky/Gradient"),
            ["SkySphere"] = new("Ho/MMD/Stage/Sky Sphere", "8f010d0c968d7524e95365998a06165f", skyDestination: "Ho/Environment/URP/Sky/Sphere"),
            ["CubemapSky"] = new("Skybox/Cubemap", BuiltInGuid, skyDestination: "Ho/Environment/URP/Sky/Cubemap", builtInFileId: 103),
            ["SixSidedSky"] = new("Skybox/6 Sided", BuiltInGuid, skyDestination: "Ho/Environment/URP/Sky/6 Sided", builtInFileId: 104),
        };

        private sealed class LegacyValues
        {
            private readonly Material material;
            private readonly Dictionary<string, float> numbers = new(StringComparer.Ordinal);

            internal LegacyValues(Material material)
            {
                this.material = material;
                var serialized = new SerializedObject(material);
                ReadNumbers(serialized.FindProperty("m_SavedProperties.m_Floats"), false);
                ReadNumbers(serialized.FindProperty("m_SavedProperties.m_Ints"), true);
            }

            private void ReadNumbers(SerializedProperty properties, bool integers)
            {
                if (properties == null)
                    return;
                for (int index = 0; index < properties.arraySize; index++)
                {
                    SerializedProperty entry = properties.GetArrayElementAtIndex(index);
                    SerializedProperty propertyName = entry.FindPropertyRelative("first");
                    SerializedProperty value = entry.FindPropertyRelative("second");
                    numbers[propertyName.stringValue] = integers ? value.intValue : value.floatValue;
                }
            }

            internal float Number(string name, float fallback)
            {
                if (numbers.TryGetValue(name, out float value))
                    return value;
                int property = material.shader.FindPropertyIndex(name);
                if (property < 0)
                    return fallback;
                return material.shader.GetPropertyType(property) == ShaderPropertyType.Int
                    ? material.GetInteger(name)
                    : material.GetFloat(name);
            }

            internal bool Enabled(string name, bool fallback = false)
            {
                return Number(name, fallback ? 1 : 0) != 0;
            }
        }

        private static readonly string[] AuthoredOutlineTextures =
        {
            "_OutlineTex", "_OutlineVectorTex", "_OutlineZBiasMask",
        };

        internal static bool IsSupported(string profile)
        {
            return profile != null && Profiles.ContainsKey(profile);
        }

        internal static string DestinationFor(string profile, Material source)
        {
            string sky = Profiles[profile].SkyDestination;
            if (sky != null)
                return sky;

            return new LegacyValues(source).Enabled("_UsePlanarReflection")
                ? EnvironmentMaterialUtility.LegacyPlanarReflectionShaderName
                : EnvironmentMaterialUtility.ShaderName;
        }

        internal static bool IsSky(string profile)
        {
            return IsSupported(profile) && Profiles[profile].SkyDestination != null;
        }

        internal static bool IsExactSource(Shader shader, string guid, long fileId, string profile)
        {
            if (shader == null || !IsSupported(profile))
                return false;
            SourceProfile expected = Profiles[profile];
            if (shader.name != expected.Name || guid != expected.Guid)
                return false;

            string path = AssetDatabase.GetAssetPath(shader);
            if (expected.BuiltInFileId == 0)
                return AssetDatabase.AssetPathToGUID(path) == guid;
            if (fileId != expected.BuiltInFileId || shader != Shader.Find(expected.Name))
                return false;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(shader, out string actualGuid, out long actualFileId) &&
                actualGuid == guid && actualFileId == fileId)
                return true;
            // The source material's raw pointer is also checked during preflight.
            return path == "Resources/unity_builtin_extra" || path == "Library/unity default resources";
        }

        internal static IEnumerable<string> Diagnostics(Material source, string profile, Shader destination)
        {
            SourceProfile configuration = Profiles[profile];
            if (configuration.SkyDestination != null)
            {
                yield return "Compare sky color, texture orientation and lighting in the scenes that use this material.";
                yield break;
            }
            var values = new LegacyValues(source);
            if (values.Enabled("_UseShadow"))
                yield return "Legacy toon bands, shadow tints and thresholds require a render comparison.";
            if (values.Enabled("_UseAODarkening") && values.Number("_AOSource", 0) is 2 or 3)
            {
                if (source.HasProperty("_AOMask") && source.GetTexture("_AOMask") != null)
                    yield return "Legacy realtime AO uses a texture mask and requires authored review.";
                else
                    yield return "Compare diffuse AO tint and legacy toon AO ramp response in the active renderer.";
            }
            if (values.Enabled("_UsePlanarReflection"))
            {
                if (destination.FindPropertyIndex("_UsePlanarReflection") < 0)
                    throw new InvalidOperationException("The planar reflection receiver requires the Environment compatibility shader.");
                yield return "Verify planar reflection texture, surface binding and edge fade in the active renderer.";
            }
            if (values.Enabled("_UseBacklight"))
            {
                if (destination.FindPropertyIndex("_UseBacklight") < 0)
                    throw new InvalidOperationException("Destination shader lacks the required environment backlight controls.");
                yield return "Compare legacy backlight response, including rim-facing surfaces and light shadow visibility.";
            }
            if (values.Enabled("_UseRim"))
            {
                if (destination.FindPropertyIndex("_UseRim") < 0)
                    throw new InvalidOperationException("Destination shader lacks the required environment rim controls.");
                yield return "Compare the previous rim light, including HDR color, mask and animated silhouettes.";
            }
            if (values.Enabled("_UseAnisotropy") && source.HasProperty("_UseAnisotropy"))
                throw new InvalidOperationException("The imported source shader still exposes legacy anisotropy.");
            if (values.Enabled("_UseSSAO") && source.HasProperty("_UseSSAO"))
                throw new InvalidOperationException("The imported source shader still exposes the legacy SSAO flag.");
            if (values.Enabled("_UseEmission"))
            {
                if (values.Number("_EmissionBlendMode", 1) != 1)
                    yield return "Legacy non-additive emission blend requires authored review.";
                if (values.Number("_EmissionMap_UVMode", 0) != 0 ||
                    source.HasProperty("_EmissionMap_ScrollRotate") && source.GetVector("_EmissionMap_ScrollRotate") != Vector4.zero)
                    yield return "Legacy emission UV selection or animation requires authored review.";
            }
            if (values.Enabled("_UseReflection") && values.Enabled("_ApplySpecular", true)
                && values.Number("_SpecularStrength", 1) is > 0 and < 1)
                yield return "Legacy direct specular strength is reduced; review the new BRDF in the scene.";
            if (configuration.Transparent)
                yield return "Verify transparency sorting. The new depth/caster threshold is static in place of legacy dithering.";
            if (configuration.Transparent && values.Enabled("_lilOITEnabled"))
                yield return "Legacy OIT is enabled. The Environment material uses regular transparency.";
            if (configuration.Outline && (values.Number("_OutlineVertexR2Width", 0) != 0 ||
                Array.Exists(AuthoredOutlineTextures, name => source.HasProperty(name) && source.GetTexture(name) != null)))
                yield return "Legacy outline textures or vertex width behavior require authored review.";
            if (!Mathf.Approximately(values.Number("_LightMinLimit", 0), 0) ||
                !Mathf.Approximately(values.Number("_LightMaxLimit", 1), 1))
                yield return "Legacy light min/max clamp needs a lighting comparison.";
            if (!Mathf.Approximately(values.Number("_HoAdditionalLightShadowStrength", 1), 1))
                yield return "Legacy additional-light shadow strength needs a lighting comparison.";
            if (!values.Enabled("_UseEnvironmentLighting", true) ||
                !Mathf.Approximately(values.Number("_EnvironmentDiffuseStrength", 1), 1))
                yield return "Legacy environment diffuse strength needs a lighting comparison.";
            if (configuration.Outline)
                yield return "Legacy outline width uses object-space units. Retune its pixel width in the scene.";
            if (!Mathf.Approximately(values.Number("_lilShadowCasterBias", 0), 0))
                yield return "Legacy per-material shadow caster bias needs a shadow comparison.";
        }

        internal static void Apply(Material target, Shader shader, string profile)
        {
            SourceProfile configuration = Profiles[profile];
            if (configuration.SkyDestination != null)
            {
                ApplySky(target, shader);
                return;
            }
            var values = new LegacyValues(target);
            var source = new Material(target);
            try
            {
                int rawQueue = target.rawRenderQueue;
                bool castShadows = target.GetShaderPassEnabled("ShadowCaster");
                // Both recognized legacy transparent shaders declare this pass. The currently
                // selected SubShader can differ during import, so use the material pass state.
                bool transparentHoCoverage = configuration.Transparent &&
                    target.GetShaderPassEnabled("HoGeometryBuffer") && target.GetShaderPassEnabled("HO_GEOMETRY_BUFFER");

                target.shaderKeywords = Array.Empty<string>();
                target.shader = shader;
                target.SetFloat("_Surface", configuration.Transparent ? 1 : 0);
                target.SetFloat("_AlphaClip", configuration.Cutout || configuration.Transparent ? 1 : 0);
                SetNumber(target, "_TransparentHoCoverage", transparentHoCoverage ? 1 : 0);
                target.SetFloat("_Blend", configuration.Transparent &&
                    values.Number("_SrcBlend", (float)BlendMode.One) == (float)BlendMode.One ? 1 : 0);
                target.SetFloat("_CastShadows", castShadows ? 1 : 0);
                target.SetFloat("_QueueControl", rawQueue >= 0 ? 1 : 0);
                target.renderQueue = rawQueue;

                CopyTexture(source, target, "_MainTex", "_BaseMap");
                CopyColor(source, target, "_Color", "_BaseColor");
                CopyNumber(values, target, "_Cutoff", "_Cutoff", 0.5f);
                SetNumber(target, "_SubpassCutoff", configuration.Transparent
                    ? Mathf.Max(values.Number("_Cutoff", 0.001f), values.Number("_SubpassCutoff", 0.5f))
                    : -1);
                CopyNumber(values, target, "_Cull", "_Cull", (float)CullMode.Back);
                CopyNumber(values, target, "_ZWrite", "_ZWrite", configuration.Transparent ? 0 : 1);
                CopyNumber(values, target, "_SrcBlend", "_SrcBlend", (float)BlendMode.One);
                CopyNumber(values, target, "_DstBlend", "_DstBlend", configuration.Transparent ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
                CopyNumber(values, target, "_AlphaToMask", "_AlphaToMask", 0);
                CopyNumber(values, target, "_FlipNormal", "_FlipNormal", 0);
                CopyNumber(values, target, "_HoAdditionalLightIntensity", "_AdditionalLightIntensity", 1);
                CopyNumber(values, target, "_UseBacklight", "_UseBacklight", 0);
                CopyColor(source, target, "_BacklightColor", "_BacklightColor");
                CopyTexture(source, target, "_BacklightColorTex", "_BacklightColorTex", LegacyUV.MainThenTexture);
                CopyNumber(values, target, "_BacklightMainStrength", "_BacklightMainStrength", 0);
                CopyNumber(values, target, "_BacklightNormalStrength", "_BacklightNormalStrength", 1);
                CopyNumber(values, target, "_BacklightBorder", "_BacklightBorder", 0.35f);
                CopyNumber(values, target, "_BacklightBlur", "_BacklightBlur", 0.05f);
                CopyNumber(values, target, "_BacklightDirectivity", "_BacklightDirectivity", 5);
                CopyNumber(values, target, "_BacklightViewStrength", "_BacklightViewStrength", 1);
                CopyNumber(values, target, "_BacklightReceiveShadow", "_BacklightReceiveShadow", 1);
                CopyNumber(values, target, "_BacklightBackfaceMask", "_BacklightBackfaceMask", 1);
                CopyNumber(values, target, "_UseRim", "_UseRim", 0);
                CopyColor(source, target, "_RimColor", "_RimColor");
                CopyTexture(source, target, "_RimColorTex", "_RimColorTex", LegacyUV.MainThenTexture);
                CopyNumber(values, target, "_RimStrength", "_RimStrength", 1);
                CopyNumber(values, target, "_RimWidth", "_RimWidth", 0.35f);
                CopyNumber(values, target, "_RimSoftness", "_RimSoftness", 0.65f);
                CopyNumber(values, target, "_RimDirStrength", "_RimDirStrength", 0);
                CopyNumber(values, target, "_RimEnableLighting", "_RimEnableLighting", 1);
                CopyNumber(values, target, "_RimShadowMask", "_RimShadowMask", 0.5f);
                CopyNumber(values, target, "_RimMainStrength", "_RimMainStrength", 0);
                CopyNumber(values, target, "_RimNormalStrength", "_RimNormalStrength", 1);
                CopyNumber(values, target, "_RimBackfaceMask", "_RimBackfaceMask", 1);
                float additionalShadowStrength = values.Number("_HoAdditionalLightShadowStrength", 1);
                SetNumber(target, "_AdditionalLightShadowStrength", additionalShadowStrength);
                SetNumber(target, "_HoRPShadowMode", values.Number("_HoRPShadowMode", 1) >= 1.5f ? 2 : 1);
                CopyNumber(values, target, "_LightMaxLimit", "_DiffuseLightLimit", 0);
                bool environmentLighting = values.Enabled("_UseEnvironmentLighting", true);
                SetNumber(target, "_EnvironmentDiffuseStrength", environmentLighting
                    ? values.Number("_EnvironmentDiffuseStrength", 1)
                    : 0);

                // Restore the shared three-band inputs directly. Per-band Cast belongs to
                // _Shadow*Receive; applying it to the global receive strength would count it twice.
                CopyNumber(values, target, "_UseShadow", "_UseShadow", 0);
                SetNumber(target, "_ReceiveShadows", 1);
                SetNumber(target, "_MainLightShadowStrength", 1);
                for (int propertyIndex = 0; propertyIndex < target.shader.GetPropertyCount(); ++propertyIndex)
                {
                    string property = target.shader.GetPropertyName(propertyIndex);
                    if (!property.StartsWith("_Shadow", StringComparison.Ordinal) && property != "_BackfaceForceShadow")
                        continue;
                    switch (target.shader.GetPropertyType(propertyIndex))
                    {
                        case UnityEngine.Rendering.ShaderPropertyType.Color:
                            CopyColor(source, target, property, property);
                            break;
                        case UnityEngine.Rendering.ShaderPropertyType.Texture:
                            CopyTexture(source, target, property, property);
                            break;
                        case UnityEngine.Rendering.ShaderPropertyType.Float:
                        case UnityEngine.Rendering.ShaderPropertyType.Range:
                            CopyNumber(values, target, property, property, target.GetFloat(property));
                            break;
                    }
                }

                if (values.Enabled("_UseBumpMap"))
                    CopyTexture(source, target, "_BumpMap", "_BumpMap", LegacyUV.MainThenTexture);
                else
                    target.SetTexture("_BumpMap", null);
                CopyNumber(values, target, "_BumpScale", "_BumpScale", 1);

                bool directSpecular = values.Enabled("_UseReflection") && values.Enabled("_ApplySpecular", true)
                    && values.Number("_SpecularStrength", 1) > 0;
                SetNumber(target, "_SpecularHighlights", directSpecular ? 1 : 0);
                SetNumber(target, "_EnvironmentReflections", environmentLighting ? 1 : 0);
                SetNumber(target, "_ProbeReflections", values.Enabled("_ApplyReflection") ? 1 : 0);
                CopyNumber(values, target, "_EnvironmentReflectionStrength", "_EnvironmentReflectionStrength", 1);
                CopyNumber(values, target, "_Metallic", "_Metallic", 0);
                CopyNumber(values, target, "_Reflectance", "_Reflectance", 0.04f);
                CopyNumber(values, target, "_Smoothness", "_Smoothness", 0.5f);
                CopyNumber(values, target, "_PBRInputMode", "_PBRInputMode", 0);
                CopyTexture(source, target, "_MetallicGlossMap", "_MetallicGlossMap", LegacyUV.MainThenTexture);
                CopyTexture(source, target, "_ReflectanceTex", "_ReflectanceTex", LegacyUV.MainThenTexture);
                CopyTexture(source, target, "_SmoothnessTex", "_SmoothnessTex", LegacyUV.MainThenTexture);
                CopyTexture(source, target, "_PBRMap", "_PBRMap", LegacyUV.MainThenTexture);

                bool darken = values.Enabled("_UseAODarkening", true);
                float aoMode = darken ? values.Number("_AOSource", 3) : 0;
                float aoStrength = values.Number("_AODarkStrength", 1);
                bool useBakedAO = aoMode is 1 or 3;
                bool useRealtimeAO = aoMode is 2 or 3;
                float realtimeStrength = aoStrength * (aoMode == 3 ? values.Number("_AORealtimeWeight", 1) : 1);
                bool diffuseAO = useRealtimeAO && realtimeStrength > 0 &&
                    (!source.HasProperty("_AOMask") || source.GetTexture("_AOMask") == null);
                SetNumber(target, "_AOStrength", useBakedAO ? aoStrength : 0);
                SetNumber(target, "_AOSource", (useBakedAO ? 1 : 0) + (useRealtimeAO ? 2 : 0));
                SetNumber(target, "_RealtimeAOStrength", realtimeStrength);
                SetNumber(target, "_RealtimeAODiffuse", diffuseAO ? 1 : 0);
                CopyNumber(values, target, "_AOContrast", "_RealtimeAOContrast", 1);
                CopyNumber(values, target, "_AOLevel", "_RealtimeAOLevel", 0);
                CopyColor(source, target, "_AOColor", "_RealtimeAOTint");
                CopyTexture(source, target, "_AOMap", "_AOMap", LegacyUV.MainOnly);

                bool emit = values.Enabled("_UseEmission");
                if (emit)
                    CopyTexture(source, target, "_EmissionMap", "_EmissionMap");
                else
                    target.SetTexture("_EmissionMap", null);
                Color emission = emit && source.HasProperty("_EmissionColor") ? source.GetColor("_EmissionColor") : Color.black;
                emission *= emission.a * values.Number("_EmissionBlend", 1);
                target.SetColor("_EmissionColor", emission);

                CopyNumber(values, target, "_UsePlanarReflection", "_UsePlanarReflection", 0);
                CopyNumber(values, target, "_PlanarReflectionStrength", "_PlanarReflectionStrength", 1);
                CopyNumber(values, target, "_PlanarReflectionMinSmoothness", "_PlanarReflectionMinSmoothness", 0);
                CopyNumber(values, target, "_PlanarReflectionEdgeFade", "_PlanarReflectionEdgeFade", 0);
                CopyNumber(values, target, "_PlanarReflectionFadeStart", "_PlanarReflectionFadeStart", 0);
                CopyNumber(values, target, "_PlanarReflectionFadeEnd", "_PlanarReflectionFadeEnd", 0);
                CopyNumber(values, target, "_PlanarReflectionFlipY", "_PlanarReflectionFlipY", 0);
                CopyColor(source, target, "_PlanarReflectionTint", "_PlanarReflectionTint");

                target.SetFloat("_OutlineEnabled", configuration.Outline ? 1 : 0);
                if (configuration.Outline)
                {
                    // 0.08 was the legacy default. Seed the new screen-space width
                    // at one pixel and keep the relative authored width for review.
                    target.SetFloat("_OutlineWidth", Mathf.Clamp(values.Number("_OutlineWidth", 0.08f) / 0.08f, 0, 16));
                    CopyColor(source, target, "_OutlineColor", "_OutlineColor");
                    CopyTexture(source, target, "_OutlineWidthMask", "_OutlineWidthMask", LegacyUV.MainOnly);
                }

                EnvironmentMaterialUtility.SyncMaterial(target);
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        private static void ApplySky(Material target, Shader shader)
        {
            var source = new Material(target);
            try
            {
                int rawQueue = target.rawRenderQueue;
                target.shader = shader;
                target.shaderKeywords = Array.Empty<string>();
                target.renderQueue = rawQueue;
                foreach (string keyword in source.shaderKeywords)
                {
                    LocalKeyword destinationKeyword = shader.keywordSpace.FindKeyword(keyword);
                    if (destinationKeyword.isValid)
                        target.EnableKeyword(destinationKeyword);
                }

                for (int index = 0; index < source.shader.GetPropertyCount(); index++)
                {
                    string name = source.shader.GetPropertyName(index);
                    int destinationIndex = shader.FindPropertyIndex(name);
                    if (destinationIndex < 0)
                        continue;
                    switch (source.shader.GetPropertyType(index))
                    {
                        case ShaderPropertyType.Color: target.SetColor(name, source.GetColor(name)); break;
                        case ShaderPropertyType.Vector: target.SetVector(name, source.GetVector(name)); break;
                        case ShaderPropertyType.Int: target.SetInteger(name, source.GetInteger(name)); break;
                        case ShaderPropertyType.Texture: CopyTexture(source, target, name, name); break;
                        case ShaderPropertyType.Float:
                        case ShaderPropertyType.Range: target.SetFloat(name, source.GetFloat(name)); break;
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(source);
            }
        }

        private static void CopyNumber(LegacyValues source, Material target, string oldName, string newName, float fallback)
        {
            SetNumber(target, newName, source.Number(oldName, fallback));
        }

        private static void SetNumber(Material target, string name, float value)
        {
            if (target.HasProperty(name))
                target.SetFloat(name, value);
        }

        private static void CopyColor(Material source, Material target, string oldName, string newName)
        {
            if (source.HasProperty(oldName) && target.HasProperty(newName))
                target.SetColor(newName, source.GetColor(oldName));
        }

        private static void CopyTexture(Material source, Material target, string oldName, string newName,
            LegacyUV sampling = LegacyUV.Independent)
        {
            if (!source.HasProperty(oldName) || !target.HasProperty(newName))
                return;

            Vector2 scale = source.GetTextureScale(oldName);
            Vector2 offset = source.GetTextureOffset(oldName);
            if (sampling != LegacyUV.Independent && source.HasProperty("_MainTex"))
            {
                Vector2 mainScale = source.GetTextureScale("_MainTex");
                Vector2 mainOffset = source.GetTextureOffset("_MainTex");
                if (sampling == LegacyUV.MainThenTexture)
                {
                    offset += Vector2.Scale(mainOffset, scale);
                    scale = Vector2.Scale(mainScale, scale);
                }
                else
                {
                    scale = mainScale;
                    offset = mainOffset;
                }
            }
            target.SetTexture(newName, source.GetTexture(oldName));
            target.SetTextureScale(newName, scale);
            target.SetTextureOffset(newName, offset);
        }
    }
}

