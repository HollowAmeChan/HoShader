using System;
using UnityEngine;

namespace HoShader.EnvironmentURP.Editor
{
    public enum HoStageSurface
    {
        BlackMirror,
        SatinDeck,
        Truss,
        Fixture,
        BlackDrape
    }

    /// <summary>Stage starting points for a new Environment Lit material. No asset writes or undo operations.</summary>
    public static class HoStageSurfacePresets
    {
        public static void Apply(Material material, HoStageSurface style)
        {
            if (!material || !material.shader || material.shader.name != EnvironmentMaterialUtility.ShaderName)
                throw new ArgumentException("Expected Ho/Environment/URP/Lit.", nameof(material));

            // Keep the dark deck responsive to coloured lights. Even the mirror retains diffuse energy.
            switch (style)
            {
                case HoStageSurface.BlackMirror:
                    SetSurface(material, new Color(.18782076f, .23839766f, .37123778f), .865f, .917f, .83f, .64f);
                    break;
                case HoStageSurface.SatinDeck:
                    SetSurface(material, new Color(.096f, .119f, .17f), .38f, .68f, .8f, .35f);
                    break;
                case HoStageSurface.Truss:
                    SetSurface(material, new Color(.46f, .49f, .54f), .81f, .73f, 1f, .82f);
                    break;
                case HoStageSurface.Fixture:
                    SetSurface(material, new Color(.067f, .076f, .092f), .19f, .55f, .82f, .38f);
                    break;
                case HoStageSurface.BlackDrape:
                    SetSurface(material, new Color(.027f, .029f, .041f), 0f, .08f, .65f, 0f);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(style));
            }

            bool mirror = style == HoStageSurface.BlackMirror;
            material.SetFloat("_SpecularHighlights", style == HoStageSurface.BlackDrape ? 0f : 1f);
            material.SetFloat("_ProbeReflections", mirror ? 0f : 1f);
            material.SetFloat("_EnvironmentReflections", style == HoStageSurface.BlackDrape ? 0f : 1f);
            material.SetFloat("_UseEnvironmentLighting", 1f);
            material.SetFloat("_DiffuseLightLimit", mirror ? 1f : 0f);
            material.SetFloat("_AdditionalLightIntensity", 1f);
            material.SetFloat("_UseShadow", mirror ? 0f : 1f);
            material.SetFloat("_ReceiveShadows", mirror ? 0f : 1f);
            material.SetFloat("_HoRPShadowMode", mirror ? 1f : 2f);
            EnvironmentMaterialUtility.SyncMaterial(material);
        }

        static void SetSurface(Material m, Color color, float metallic, float smoothness, float diffuse, float reflection)
        {
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_EnvironmentDiffuseStrength", diffuse);
            m.SetFloat("_EnvironmentReflectionStrength", reflection);
        }
    }
}
