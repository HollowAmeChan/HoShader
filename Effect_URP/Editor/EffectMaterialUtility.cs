using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.EffectURP.Editor
{
    public enum EffectSamplingMode { UV0, UV1, UV2, UV3, Window, Triplanar, Planar, Decal, MatCap }
    public enum EffectLayerBlend
    {
        Normal, Add, Multiply, Screen, Darken, ColorBurn, LinearBurn, Lighten,
        ColorDodge, Overlay, SoftLight, HardLight, VividLight, LinearLight,
        PinLight, HardMix, Difference, Exclusion, Subtract, Divide, Hue,
        Saturation, Color, Luminosity
    }

    public static class EffectMaterialUtility
    {
        public const string ShaderName = "Ho/Effect/URP/Layered Toon";
        public const string BuiltInShaderName = "Ho/Effect/BIRP/Layered Toon";
        public const string ScreenShadowPreviewKeyword = "_HO_SHADOWS_SCREEN_PREVIEW";
        private const string ScreenShadowSurfaceKeyword = "_EFFECT_SCREEN_SHADOW_SURFACE";

        public static readonly string[] BlendNames =
        {
            "正常 / Normal", "相加 / Add", "正片叠底 / Multiply", "滤色 / Screen",
            "变暗 / Darken", "颜色加深 / Color Burn", "线性加深 / Linear Burn",
            "变亮 / Lighten", "颜色减淡 / Color Dodge", "叠加 / Overlay",
            "柔光 / Soft Light", "强光 / Hard Light", "亮光 / Vivid Light",
            "线性光 / Linear Light", "点光 / Pin Light", "实色混合 / Hard Mix",
            "差值 / Difference", "排除 / Exclusion", "减去 / Subtract", "划分 / Divide",
            "色相 / Hue", "饱和度 / Saturation", "颜色 / Color", "明度 / Luminosity"
        };
        public static readonly string[] RenderNames =
        { "不透明 / Opaque", "镂空 / Cutout", "透明 / Transparent", "预乘透明 / Premultiplied", "相加 / Additive", "自定义 / Custom" };

        public static void ApplyRenderMode(Material m, int mode)
        {
            m.SetFloat("_RenderMode", mode);
            if (mode == 5) { Sync(m); return; }
            bool opaque = mode < 2;
            m.SetOverrideTag("RenderType", mode == 0 ? "Opaque" : mode == 1 ? "TransparentCutout" : "Transparent");
            m.SetFloat("_SrcBlend", mode == 2 ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            m.SetFloat("_DstBlend", opaque ? (float)BlendMode.Zero : mode == 4 ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_BlendOp", (float)BlendOp.Add);
            m.SetFloat("_ZWrite", opaque ? 1 : 0);
            m.SetFloat("_OutlineZWrite", opaque ? 1 : 0);
            m.renderQueue = (mode == 0 ? 2000 : mode == 1 ? 2450 : 3000) + Mathf.RoundToInt(m.GetFloat("_QueueOffset"));
            Sync(m);
        }

        public static void DrawValidated(MaterialEditor editor, System.Action draw)
        {
            var modes = new float[editor.targets.Length];
            var offsets = new float[editor.targets.Length];
            for (int i = 0; i < modes.Length; ++i)
            {
                var material = (Material)editor.targets[i];
                modes[i] = material.GetFloat("_RenderMode");
                offsets[i] = material.GetFloat("_QueueOffset");
            }
            EditorGUI.BeginChangeCheck();
            draw();
            if (!EditorGUI.EndChangeCheck()) return;
            for (int i = 0; i < modes.Length; ++i)
            {
                var material = (Material)editor.targets[i];
                int mode = Mathf.RoundToInt(material.GetFloat("_RenderMode"));
                if (modes[i] != mode) ApplyRenderMode(material, mode);
                else
                {
                    if (offsets[i] != material.GetFloat("_QueueOffset") && mode < 5)
                        material.renderQueue = (mode == 0 ? 2000 : mode == 1 ? 2450 : 3000) + Mathf.RoundToInt(material.GetFloat("_QueueOffset"));
                    Sync(material);
                }
            }
        }

        public static void Sync(Material m)
        {
            if (m == null || m.shader == null || (m.shader.name != ShaderName && m.shader.name != BuiltInShaderName)) return;
            for (int i = 2; i <= 5; i++)
            {
                string keyword = "_EFFECT_LAYER" + i;
                bool enabled=m.GetFloat("_Layer" + i + "Enabled") > 0.5f;
                if(m.IsKeywordEnabled(keyword)==enabled)continue;
                if(enabled)m.EnableKeyword(keyword);
                else m.DisableKeyword(keyword);
            }
            SyncFeature(m,"_UseMatCap","_EFFECT_MATCAP");
            SyncFeature(m,"_UseRim","_EFFECT_RIM");
            bool gdOutline = Mathf.RoundToInt(m.GetFloat("_OutlineVertexColorMode")) == 3;
            if(m.IsKeywordEnabled("_HO_GD_OUTLINE") != gdOutline)
            {
                if(gdOutline)m.EnableKeyword("_HO_GD_OUTLINE");
                else m.DisableKeyword("_HO_GD_OUTLINE");
            }
            bool cast=m.GetFloat("_CastShadows") > 0.5f;
            if(m.GetShaderPassEnabled("ShadowCaster")!=cast)m.SetShaderPassEnabled("ShadowCaster",cast);
            if (m.shader.name == ShaderName) SyncScreenShadowSurface(m);
        }

        public static void SetScreenShadowPreview(Material material, bool enabled)
        {
            if (material == null || material.shader == null || material.shader.name != ShaderName)
                return;
            material.SetKeyword(new LocalKeyword(material.shader, ScreenShadowPreviewKeyword), enabled);
            SyncScreenShadowSurface(material);
        }

        private static void SyncScreenShadowSurface(Material material)
        {
            float mode = material.GetFloat("_RenderMode");
            bool eligible = material.IsKeywordEnabled(ScreenShadowPreviewKeyword)
                && mode >= 0f && mode < 1.5f
                && material.renderQueue <= (int)RenderQueue.GeometryLast
                && material.GetFloat("_ZWrite") > 0.5f && material.GetFloat("_SurfaceEnabled") > 0.5f
                && material.GetFloat("_SrcBlend") == (float)BlendMode.One
                && material.GetFloat("_DstBlend") == (float)BlendMode.Zero
                && material.GetFloat("_BlendOp") == (float)BlendOp.Add;
            var keyword = new LocalKeyword(material.shader, ScreenShadowSurfaceKeyword);
            if (material.IsKeywordEnabled(keyword) != eligible)
                material.SetKeyword(keyword, eligible);
        }

        private static void SyncFeature(Material material,string property,string keyword)
        {
            bool enabled=material.HasProperty(property)&&material.GetFloat(property)>.5f;
            if(material.IsKeywordEnabled(keyword)==enabled)return;
            if(enabled)material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        public static void SetStencil(Material m, string prefix, int reference, int readMask, int writeMask,
            CompareFunction compare, StencilOp pass)
        {
            m.SetFloat(prefix + "Ref", reference);
            m.SetFloat(prefix + "ReadMask", readMask);
            m.SetFloat(prefix + "WriteMask", writeMask);
            m.SetFloat(prefix + "Comp", (float)compare);
            m.SetFloat(prefix + "Pass", (float)pass);
            m.SetFloat(prefix + "Fail", (float)StencilOp.Keep);
            m.SetFloat(prefix + "ZFail", (float)StencilOp.Keep);
        }

        public static void InnerOutline(Material m)
        {
            SetStencil(m, "_Stencil", 1, 1, 1, CompareFunction.Always, StencilOp.Replace);
            SetStencil(m, "_OutlineStencil", 1, 1, 1, CompareFunction.NotEqual, StencilOp.Replace);
            m.SetFloat("_SurfaceEnabled", 1);
            m.SetFloat("_CastShadows", 1);
            m.SetFloat("_EnableOutline", 0);
            m.SetFloat("_QueueOffset", 0);
            ApplyRenderMode(m, 0);
            // URP may draw this shell before the surface of another renderer using the inner preset.
            // Leave depth to the surfaces; the stencil write still reserves this ring for the outer preset.
            m.SetFloat("_OutlineZWrite", 0);
        }

        public static void OuterOutline(Material m)
        {
            SetStencil(m, "_OutlineStencil", 1, 1, 0, CompareFunction.NotEqual, StencilOp.Keep);
            m.SetFloat("_SurfaceEnabled", 0);
            m.SetFloat("_CastShadows", 0);
            m.SetFloat("_EnableOutline", 1);
            m.SetFloat("_OutlineWidth", 6.0f);
            m.SetColor("_OutlineColor", Color.white);
            m.SetFloat("_OutlineLighting", 0);
            m.SetFloat("_QueueOffset", 1);
            ApplyRenderMode(m, 0);
        }

        public static void ResetStencilOutline(Material material)
        {
            var defaults=new Material(material.shader);
            try
            {
                foreach(string prefix in new[]{"_Stencil","_OutlineStencil"})
                    foreach(string suffix in new[]{"Ref","ReadMask","WriteMask","Comp","Pass","Fail","ZFail"})
                        material.SetFloat(prefix+suffix,defaults.GetFloat(prefix+suffix));
                foreach(string name in new[]{"_SurfaceEnabled","_CastShadows","_EnableOutline","_OutlineWidth","_OutlineLighting","_QueueOffset"})
                    material.SetFloat(name,defaults.GetFloat(name));
                material.SetColor("_OutlineColor",defaults.GetColor("_OutlineColor"));
                ApplyRenderMode(material,(int)defaults.GetFloat("_RenderMode"));
            }
            finally { UnityEngine.Object.DestroyImmediate(defaults); }
        }
    }

}
