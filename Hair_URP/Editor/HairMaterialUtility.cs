using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.HairURP.Editor
{
    // Stable editor entry point, independent of the installed Inspector framework.
    public static class HairMaterialUtility
    {
        public enum SurfaceMode { Opaque, Cutout, Transparent }

        public const string ScreenShadowPreviewKeyword = "_HO_SHADOWS_SCREEN_PREVIEW";
        private const string ShaderName = "Ho/Hair/URP/Hair";
        private const string TransparentScreenShadowKeyword = "_HAIR_TRANSPARENT_SCREEN_SHADOW_SURFACE";
        private const string EarlyTransparentScreenShadowKeyword = "_HAIR_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE";
        private const string SurfaceModeProperty = "_SurfaceMode";
        private const string LegacyAlphaClipProperty = "_AlphaClip";
        private const string AlphaClipKeyword = "_ALPHATEST_ON";
        private const string TransparentKeyword = "_SURFACE_TYPE_TRANSPARENT";
        private const string TransparentShadowsProperty = "_TransparentShadows";
        private const string TransparentHoCoverageProperty = "_TransparentHoCoverage";
        private const string UseHoOitProperty = "_UseHoOIT";
        private const string AoSourceProperty = "_AOInput";
        private const string AoDarkStrengthProperty = "_AODarkStrength";
        private const string RenderTypeTag = "RenderType";
        private const string OpaqueTag = "Opaque";
        private const string CutoutTag = "TransparentCutout";
        private const string TransparentTag = "Transparent";
        public static void SetSurfaceMode(Material material, SurfaceMode mode)
        {
            if (material == null || !material.HasProperty(SurfaceModeProperty))
                return;

            ClearLegacyAlphaClip(material);
            material.SetFloat(SurfaceModeProperty, (float)mode);
            SyncSurfaceMode(material, surfaceModeEdited: true);
        }

        public static float[] CaptureSurfaceModes(Object[] targets)
        {
            var modes = new float[targets.Length];
            for (int i = 0; i < targets.Length; i++)
                if (targets[i] is Material material)
                    modes[i] = material.GetFloat(SurfaceModeProperty);
            return modes;
        }

        public static void SyncInspectorChanges(Object[] targets, float[] previousModes, bool inspectorChanged)
        {
            for (int i = 0; i < targets.Length; i++)
            {
                if (targets[i] is not Material material)
                    continue;

                // An enum selection can arrive as an IMGUI command. Read each actual
                // value so synchronization does not depend on the final GUI.changed.
                bool surfaceModeEdited = material.GetFloat(SurfaceModeProperty) != previousModes[i];
                if (surfaceModeEdited)
                    ClearLegacyAlphaClip(material);
                if (surfaceModeEdited || inspectorChanged)
                    SyncSurfaceMode(material, surfaceModeEdited);
            }
        }

        public static void SyncSurfaceMode(Material material) => SyncSurfaceMode(material, surfaceModeEdited: false);

        public static void SetScreenShadowPreview(Material material, bool enabled)
        {
            if (material == null || material.shader == null || material.shader.name != ShaderName)
                return;

            SetKeywordIfChanged(material, ScreenShadowPreviewKeyword, enabled);
            SyncTransparentScreenShadowSurface(material);
        }

        private static void SyncSurfaceMode(Material material, bool surfaceModeEdited)
        {
            if (material == null || !material.HasProperty(SurfaceModeProperty))
                return;

            SurfaceMode mode = DecodeSurfaceMode(material.GetFloat(SurfaceModeProperty));
            if (ClearLegacyAlphaClip(material) && mode == SurfaceMode.Opaque)
            {
                mode = SurfaceMode.Cutout;
                material.SetFloat(SurfaceModeProperty, (float)mode);
            }

            bool cutout = mode == SurfaceMode.Cutout;
            bool transparent = mode == SurfaceMode.Transparent;
            SetKeywordIfChanged(material, AlphaClipKeyword, cutout);
            SetKeywordIfChanged(material, TransparentKeyword, transparent);
            SetKeywordIfChanged(material, "_HO_GD_OUTLINE", material.GetFloat("_OutlineVertexR2Width") > 2.5f);

            SetFloatIfChanged(material, "_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            SetFloatIfChanged(material, "_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            SetFloatIfChanged(material, "_DepthWrite", transparent ? 0 : 1);
            SetFloatIfChanged(material, "_UseOutlineCoverageMap", material.GetTexture("_OutlineCoverageMap") != null ? 1 : 0);
            // The component toggle and width are evaluated in HLSL, including
            // runtime/MPB animation. They must not become a baked pass-disable state.
            SetPassIfChanged(material, "MotionVectors", !transparent);
            SetPassIfChanged(material, "SRPDefaultUnlit", true);
            SetPassIfChanged(material, "HoGeometryBufferOutlineNormalDepth", !transparent || material.GetFloat(TransparentHoCoverageProperty) > .5f);
            SetPassIfChanged(material, "ShadowCaster", !transparent || material.GetFloat(TransparentShadowsProperty) > 0.5f);
            SetPassIfChanged(material, "HoOIT", transparent && material.GetFloat(UseHoOitProperty) > 0.5f);

            string previousType = material.GetTag(RenderTypeTag, false);
            string renderType = transparent ? TransparentTag : cutout ? CutoutTag : OpaqueTag;
            bool renderTypeChanged = previousType != renderType;
            int previousQueue = material.rawRenderQueue;
            int nextQueue = QueueForRenderType(renderType);
            if (renderTypeChanged)
                material.SetOverrideTag(RenderTypeTag, mode == SurfaceMode.Opaque ? string.Empty : renderType);

            // The shader itself defaults to Geometry. Resetting a cutout or blended
            // material to From Shader therefore needs the queue for its surface mode.
            bool usedShaderQueue = previousQueue == -1;
            int previousDefaultQueue = QueueForRenderType(previousType);
            bool usedPreviousDefault = renderTypeChanged &&
                (previousQueue == previousDefaultQueue ||
                 (previousDefaultQueue == -1 && previousQueue == material.shader.renderQueue));
            bool recoverStandardQueue = surfaceModeEdited &&
                (previousQueue == material.shader.renderQueue ||
                 previousQueue == (int)RenderQueue.AlphaTest || previousQueue == (int)RenderQueue.Transparent);
            if (previousQueue != nextQueue && (usedShaderQueue || usedPreviousDefault || recoverStandardQueue))
                material.renderQueue = nextQueue;

            SetFloatIfChanged(material, "_HoOITMaterialQueue", material.renderQueue);
            if (material.shader.name == ShaderName)
                SyncTransparentScreenShadowSurface(material);
        }

        private static void SyncTransparentScreenShadowSurface(Material material)
        {
            int queue = material.renderQueue;
            bool eligible = material.IsKeywordEnabled(ScreenShadowPreviewKeyword)
                && DecodeSurfaceMode(material.GetFloat(SurfaceModeProperty)) == SurfaceMode.Transparent
                && material.GetFloat(UseHoOitProperty) <= .5f
                && material.GetFloat("_StencilComp") == (float)CompareFunction.Always;
            var lateRange = RenderQueueRange.transparent;
            var earlyRange = RenderQueueRange.opaque;
            SetKeywordIfChanged(material, TransparentScreenShadowKeyword,
                eligible && queue >= lateRange.lowerBound && queue <= lateRange.upperBound);
            SetKeywordIfChanged(material, EarlyTransparentScreenShadowKeyword,
                eligible && queue >= earlyRange.lowerBound && queue <= earlyRange.upperBound
                && material.GetFloat("_DepthWrite") == 0f);
        }

        private static SurfaceMode DecodeSurfaceMode(float value) => value > 1.5f ? SurfaceMode.Transparent
            : value > 0.5f ? SurfaceMode.Cutout : SurfaceMode.Opaque;

        private static int QueueForRenderType(string renderType) => renderType switch
        {
            CutoutTag => (int)RenderQueue.AlphaTest,
            TransparentTag => (int)RenderQueue.Transparent,
            _ => -1
        };

        private static bool ClearLegacyAlphaClip(Material material)
        {
            if (!material.HasProperty(LegacyAlphaClipProperty) || material.GetFloat(LegacyAlphaClipProperty) <= 0.5f)
                return false;

            material.SetFloat(LegacyAlphaClipProperty, 0);
            return true;
        }

        private static void SetFloatIfChanged(Material material, string property, float value)
        {
            if (material.GetFloat(property) != value)
                material.SetFloat(property, value);
        }

        private static void SetKeywordIfChanged(Material material, string keyword, bool enabled)
        {
            if (material.IsKeywordEnabled(keyword) != enabled)
                material.SetKeyword(new LocalKeyword(material.shader, keyword), enabled);
        }

        private static void SetPassIfChanged(Material material, string pass, bool enabled)
        {
            if (material.GetShaderPassEnabled(pass) != enabled)
                material.SetShaderPassEnabled(pass, enabled);
        }

    }
}
