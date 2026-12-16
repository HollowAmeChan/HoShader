using System;
using UnityEngine;

namespace HoShader.EffectURP
{
    public enum HoScreenStyle
    {
        Led = 0,
        Tubes = 1,
        Crt = 2,
        Clean = 3
    }

    /// <summary>
    /// Apply to caller-owned materials during setup. These methods allocate no textures,
    /// keep the input and clock, and never find or instantiate shaders implicitly.
    /// </summary>
    public static class HoStagePresets
    {
        public const string MarqueeShaderName = "Ho/Effect/URP/Stage Marquee";
        public const string SignalShaderName = "Ho/Effect/URP/Stage Signal";

        /// <summary>
        /// Resets the display response, preserving the source texture, aspect, crop, UVs,
        /// culling, tint, blackout, clock, and any per-renderer overrides.
        /// </summary>
        public static void ApplyScreen(Material material, HoScreenStyle style)
        {
            Check(material, HoStageScreen.ShaderName);
            if ((uint)style > (uint)HoScreenStyle.Clean)
                throw new ArgumentOutOfRangeException(nameof(style));
            bool led = style == HoScreenStyle.Led;
            bool tubes = style == HoScreenStyle.Tubes;
            bool crt = style == HoScreenStyle.Crt;

            material.SetFloat("_Brightness", led ? 1.04f : tubes ? 1.39f : crt ? 1.4f : 1f);
            material.SetFloat("_Contrast", tubes ? 1.1f : 1f);
            material.SetFloat("_Saturation", crt ? 1.2f : 1f);
            material.SetFloat("_BlackLevel", crt ? .008f : 0f);
            material.SetFloat("_LEDStrength", led ? .29f : crt ? .24f : 0f);
            material.SetFloat("_Rows", crt ? 116f : 154f);
            material.SetFloat("_DotSize", .88f);
            material.SetFloat("_PixelSnap", led ? .45f : 0f);
            material.SetFloat("_Phosphor", crt ? .51f : 0f);
            material.SetFloat("_TubeStrength", led ? .095f : tubes ? .89f : 0f);
            material.SetFloat("_TubeCount", tubes ? 126f : 54f);
            material.SetFloat("_TubeAxis", tubes ? 1f : 0f);
            material.SetFloat("_ScanlineStrength", led ? .056f : crt ? .61f : 0f);
            material.SetFloat("_Scanlines", crt ? 64f : 153f);
            material.SetFloat("_ScanSpeed", crt ? .76f : 0f);
            material.SetFloat("_Curvature", crt ? .073f : 0f);
            material.SetFloat("_Chroma", crt ? 3.95f : 0f);
            material.SetFloat("_Vignette", led ? .071f : tubes ? .18f : crt ? .42f : 0f);
        }

        /// <summary>
        /// Each emitter uses one phase in UV1.x. Keep swing at zero for fixed elements.
        /// For moving sticks, UV1.y is each vertex's distance from the grip in mesh units.
        /// </summary>
        public static void ApplyMarquee(Material material, Color color, float gain = 1f, float bpm = 120f,
            float chase = .8f, float pulse = .18f, float cyclesPerBeat = .25f, float repeat = 3f, float swing = 0f)
        {
            Check(material, MarqueeShaderName);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Intensity", Mathf.Clamp(gain, 0f, 16f));
            material.SetFloat("_Tempo", Mathf.Clamp(bpm, 1f, 300f));
            material.SetFloat("_Sweep", Mathf.Clamp01(chase));
            material.SetFloat("_Pulse", Mathf.Clamp01(pulse));
            material.SetFloat("_Speed", cyclesPerBeat);
            material.SetFloat("_Count", repeat);
            material.SetFloat("_Swing", Mathf.Clamp01(swing));
        }

        /// <summary>Sets the content generator without changing its palette or time.</summary>
        public static void ApplySignal(Material material, int pattern, float aspect, float gain = 1f,
            float softness = .031f)
        {
            Check(material, SignalShaderName);
            if ((uint)pattern > 12u) throw new ArgumentOutOfRangeException(nameof(pattern));
            if (!float.IsFinite(aspect) || aspect <= 0f) throw new ArgumentOutOfRangeException(nameof(aspect));
            material.SetFloat("_Pattern", pattern);
            material.SetFloat("_Aspect", aspect);
            material.SetFloat("_Gain", Mathf.Clamp(gain, 0f, 4f));
            material.SetFloat("_Softness", Mathf.Clamp(softness, 0f, .18f));
        }

        static void Check(Material material, string shaderName)
        {
            if (!material || !material.shader || material.shader.name != shaderName)
                throw new ArgumentException("Expected a material using " + shaderName, nameof(material));
        }
    }
}
