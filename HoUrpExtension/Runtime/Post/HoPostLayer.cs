using System;
using UnityEngine;
using HoUrpExtension.AttributeComposite;

namespace HoUrpExtension.PostProcessing
{
    public enum HoBlurResolution
    {
        Half,
        Quarter,
        Full
    }

    [Serializable]
    public sealed partial class HoPostLayer
    {
        [SerializeField, HideInInspector] private string layerId = Guid.NewGuid().ToString("N");
        public string Id => layerId;

        /// <summary>Creates a layer with the catalog defaults. Assign custom textures explicitly in a Player.</summary>
        public static HoPostLayer Create(HoPostEffect effect) => HoPostDefaults.Create(HoPostCatalog.Get(effect));

        internal HoPostLayer WithDefaultValues(bool keepOverrides)
        {
            var reset = Create(effect);
            reset.layerId = layerId;
            reset.name = name;
            reset.bindingKey = bindingKey;
            reset.enabled = enabled;
            if (keepOverrides)
            {
                reset.materialOverride = materialOverride;
                reset.shaderOverride = shaderOverride;
                reset.preGlowKey = preGlowKey;
                reset.passIndex = passIndex;
            }
            if (reset.SupportsMask)
            {
                reset.useMask = useMask;
                reset.maskSource = maskSource;
                reset.maskSemanticName = maskSemanticName;
                reset.maskMaterialSemanticName = maskMaterialSemanticName;
                reset.maskId = maskId;
                reset.maskDomain = maskDomain;
                reset.invertMask = invertMask;
                reset.rtStrictExclusion = rtStrictExclusion;
                reset.debugMask = debugMask;
            }
            return reset;
        }

        public HoPostLayer Duplicate()
        {
            var copy = (HoPostLayer)MemberwiseClone();
            copy.layerId = Guid.NewGuid().ToString("N");
            copy.bindingKey = string.Empty;
            copy.queryCached = false;
            if (!copy.SupportsMask) copy.ResetMask();
            if (ramp != null)
            {
                copy.ramp = new Gradient { mode = ramp.mode, colorSpace = ramp.colorSpace };
                copy.ramp.SetKeys(ramp.colorKeys, ramp.alphaKeys);
            }
            return copy;
        }

        [Tooltip("显示在 Volume 图层列表里的名称。")]
        public string name = "Post Process Layer";

        [Tooltip("可留空，自由填写。时间表可引用这条备注来区分同类图层。被引用的备注在本列表里应只出现一次。")]
        public string bindingKey = string.Empty;

        [Tooltip("仅供读取 _HoPreGlowTexture 的镜头材质使用。填写同阶段前面发光层的唯一用途备注。留空沿用相邻发光。指定来源不可用时使用当前图。")]
        public string preGlowKey = string.Empty;

        [Tooltip("不从列表移除，但跳过这个图层。")]
        public bool enabled = true;

        [Tooltip("图层使用的效果。")]
        public HoPostEffect effect = HoPostEffect.CustomMaterial;

        [Tooltip("可选材质覆盖。保留材质资产本身的参数。")]
        public Material materialOverride;

        [Tooltip("可选 Shader 覆盖。运行时会为它创建并缓存材质。")]
        public Shader shaderOverride;

        [Tooltip("这个图层使用的 Shader Pass 索引。")]
        [Min(0)]
        public int passIndex;

        [Tooltip("图层强度。移植的 Shader 应该读取 _Intensity。")]
        [Range(0.0f, 1.0f)]
        public float intensity = 1.0f;

        [Tooltip("混合模式。会以 _LayerBlendMode 暴露给 Shader。")]
        public HoPostBlendMode blendMode = HoPostBlendMode.Normal;

        [Tooltip("只对深度雾和局部球雾有效。在光追合成后、透明物前应用。启用区域遮罩、遮罩预览或 MSAA 时仍走普通后期。")]
        public bool fogBeforeTransparents;

        [Tooltip("颜色参数。会以 _LayerColor 暴露给 Shader。")]
        public Color color = Color.white;

        [Tooltip("可选纹理。会以 _LayerTexture 暴露给 Shader。")]
        public Texture texture;

        [Tooltip("渐变映射（GradientMap）的色标。运行时会烘焙成 1x256 的 ramp 贴图并以 _LayerRampTex 交给 Shader；" +
                 "支持 Unity 渐变的 8 个颜色键 + 8 个透明度键与 Blend/Fixed 模式。")]
        public Gradient ramp = HoPostGradientRampCache.CreateDefaultGradient();

        [Tooltip("Logo overlay input texture 0.")]
        public Texture logoTexture0;

        [Tooltip("Logo overlay input texture 1.")]
        public Texture logoTexture1;

        [Tooltip("Logo overlay input texture 2.")]
        public Texture logoTexture2;

        [Tooltip("Logo overlay input texture 3.")]
        public Texture logoTexture3;

        [Tooltip("Logo overlay input texture 4.")]
        public Texture logoTexture4;

        [Tooltip("Logo overlay input texture 5.")]
        public Texture logoTexture5;

        [Tooltip("Logo overlay input texture 6.")]
        public Texture logoTexture6;

        [Tooltip("Logo overlay input texture 7.")]
        public Texture logoTexture7;

        [Tooltip("通用参数向量 0。会以 _LayerParams0 暴露给 Shader。")]
        public Vector4 parameters0;

        [Tooltip("通用参数向量 1。会以 _LayerParams1 暴露给 Shader。")]
        public Vector4 parameters1;

        [Tooltip("通用参数向量 2。会以 _LayerParams2 暴露给 Shader。")]
        public Vector4 parameters2;

        [Tooltip("通用参数向量 3。会以 _LayerParams3 暴露给 Shader。")]
        public Vector4 parameters3;

        [Tooltip("通用参数向量 4。会以 _LayerParams4 暴露给 Shader。")]
        public Vector4 parameters4;

        [Tooltip("通用参数向量 5。会以 _LayerParams5 暴露给 Shader。")]
        public Vector4 parameters5;

        [Tooltip("通用参数向量 6。会以 _LayerParams6 暴露给 Shader。")]
        public Vector4 parameters6;

        [Tooltip("通用参数向量 7。会以 _LayerParams7 暴露给 Shader。")]
        public Vector4 parameters7;

        [Tooltip("通用参数向量 8。会以 _LayerParams8 暴露给 Shader。")]
        public Vector4 parameters8;

        [Tooltip("通用参数向量 9。会以 _LayerParams9 暴露给 Shader。")]
        public Vector4 parameters9;

        [Tooltip("通用参数向量 10。会以 _LayerParams10 暴露给 Shader。")]
        public Vector4 parameters10;

        [Tooltip("通用参数向量 11。会以 _LayerParams11 暴露给 Shader。")]
        public Vector4 parameters11;

        [Tooltip("通用参数向量 12。会以 _LayerParams12 暴露给 Shader。")]
        public Vector4 parameters12;

        [Tooltip("RTDI camera-color blend. Replace retains primary emission; products already contain receiver BRDF and visibility.")]
        public HoLightingBlendMode rtLightingMode = HoLightingBlendMode.Replace;

        public HoLightingBlendMode rtIndirectMode = HoLightingBlendMode.Additive;
        [Min(0)] public float rtGain = 1;
        [Range(-16, 16)] public float rtExposure;
        [ColorUsage(false, true)] public Color rtTint = Color.white;
        [Min(0)] public float rtDiffuseWeight = 1;
        [Min(0)] public float rtSpecularWeight = 1;
        [Tooltip("Primary emission retained by Replace only; other modes operate on the existing camera color.")]
        [Min(0)] public float rtEmissionWeight = 1;
        public HoLightingReceiver rtReceiver = HoLightingReceiver.All;
        [Tooltip("Eye-depth receiving range. Far <= near disables the optional range gate.")]
        public Vector2 rtDepthRange = Vector2.zero;

        [Tooltip("Spatial sample spacing used by the expensive filters. Higher spacing evaluates fewer taps while covering the configured radius.")]
        public HoBlurResolution blurResolution = HoBlurResolution.Half;

        [Tooltip("Scene object used by depth-of-field target focus mode.")]
        public Transform depthOfFieldFocusTarget;

        [Tooltip("Fallback scene hierarchy path used when a Volume Profile asset cannot keep a scene object reference.")]
        public string depthOfFieldFocusTargetPath;

        [Tooltip("Additional camera-space distance offset added to the Depth Of Field focus target.")]
        public float depthOfFieldFocusOffset;

        [Tooltip("Independent focus target for Bokeh Zoom Blur; does not read a Depth Of Field layer.")]
        public Transform bokehZoomFocusTarget;

        [Tooltip("Fallback scene hierarchy path for the Bokeh Zoom Blur focus target.")]
        public string bokehZoomFocusTargetPath;

        [Tooltip("Camera-space distance offset added to the Bokeh Zoom Blur focus target.")]
        public float bokehZoomFocusOffset;

        [Tooltip("用 区域覆盖率限定本层的作用范围。")]
        public bool useMask;

        [Tooltip("选择本层使用的区域遮罩来源。")]
        public HoACQueryKind maskSource = HoACQueryKind.TotalCoverage;
        [Tooltip("填入区域遮罩的共享名称，选择本层使用的具名选区。")]
        public string maskSemanticName = string.Empty;
        [Tooltip("在具名选区中按材质通道的权重进一步限定效果范围。")]
        public string maskMaterialSemanticName = string.Empty;
        [Tooltip("遮罩范围查询使用 1..255；完整身份为 (遮罩 ID << 8) | 表面槽位。")]
        public int maskId = 1;
        [Tooltip("限定选区和反选的范围。")]
        public HoACMaskDomain maskDomain = HoACMaskDomain.Screen;

        [Tooltip("在所选范围内排除命中的覆盖率。输入缺失时返回零。")]
        public bool invertMask;

        [Tooltip("仅 RTDI / RTGI 反选使用。只要像素有一部分属于排除区，就保留该像素原色，避免高曝光光照渗入发丝和轮廓。")]
        public bool rtStrictExclusion;

        // 0 = include, 1 = subtract coverage, 2 = reject any covered pixel.
        internal float MaskInversion => !invertMask ? 0f :
            rtStrictExclusion && HoPostCatalog.IsRTLightingEffect(effect) ? 2f : 1f;

        [Tooltip("在画面中直接预览本层使用的遮罩。")]
        public bool debugMask;

        internal bool CanRender => enabled && (effect != HoPostEffect.RegionOutline || NeedsMask);
        public bool IsActive => CanRender && intensity > 0f && HoPostCatalog.TryGet(effect, out _) &&
            (effect != HoPostEffect.MotionBlur || HoPostMotion.Inputs(this, default) != HoPostInputs.None);

        public bool SupportsMask => SupportsRegion(effect, materialOverride, shaderOverride, passIndex);

        internal static bool SupportsRegion(HoPostEffect effect, Material material, Shader shader, int passIndex)
        {
            if (!HoPostCatalog.TryGet(effect, out var info) || info.Mask == HoPostMask.None) return false;
            if (info.Stage == HoPostStage.BeforeTransparents) return true;
            if (info.Mask == HoPostMask.Coverage || effect == HoPostEffect.RegionOutline)
                return material == null && shader == null && passIndex == 0;
            if (material != null) return material.GetTag("HoRegionMask", false) == "1";
            return effect != HoPostEffect.SurfaceMaterial && shader == null;
        }

        private void ResetMask()
        {
            useMask = invertMask = rtStrictExclusion = debugMask = false;
            maskSemanticName = maskMaterialSemanticName = string.Empty;
            maskDomain = HoACMaskDomain.Screen;
            maskSource = HoACQueryKind.TotalCoverage;
            maskId = 1;
        }

        internal bool PreviewMask => debugMask && SupportsMask;
        internal bool MaskEnabled => useMask && SupportsMask;
        internal bool NeedsMask => (useMask || debugMask) && SupportsMask;

        [NonSerialized] private bool queryCached;
        [NonSerialized] private HoACQueryKind cachedSource;
        [NonSerialized] private HoACMaskDomain cachedDomain;
        [NonSerialized] private string cachedName;
        [NonSerialized] private string cachedMaterialName;
        [NonSerialized] private int cachedId;
        [NonSerialized] private int cachedRegistryVersion;
        [NonSerialized] private HoACQueryDescriptor cachedQuery;

        internal HoACQueryDescriptor ResolveMaskQuery()
        {
            int registryVersion = 0;
            if (maskSource is HoACQueryKind.SelectionGroup or HoACQueryKind.SelectionWithMaterial)
                registryVersion = HoACSurfaceCatalog.Revision;
            if (!queryCached || cachedSource != maskSource || cachedDomain != maskDomain ||
                cachedName != maskSemanticName || cachedMaterialName != maskMaterialSemanticName || cachedId != maskId || cachedRegistryVersion != registryVersion)
            {
                cachedQuery = HoACQueryDescriptor.Resolve(maskSource, maskSemanticName, maskId, maskDomain, maskMaterialSemanticName);
                cachedSource = maskSource; cachedDomain = maskDomain; cachedName = maskSemanticName; cachedId = maskId;
                cachedRegistryVersion = registryVersion;
                cachedMaterialName = maskMaterialSemanticName;
                queryCached = true;
            }
            return cachedQuery;
        }

        /// <summary>Width of the baked GradientMap ramp texture (1 x <see cref="RampResolution"/>).</summary>
        public const int RampResolution = 256;

        /// <summary>
        /// Bakes <paramref name="source"/> into display-space RGBA ramp samples: the same ramp the
        /// GradientMap effect samples on the GPU, exposed so tools (and the inspector preview) can
        /// evaluate it without duplicating the interpolation maths.
        /// </summary>
        /// <param name="destination">Buffer of at least <c>RampResolution * 4</c> floats.</param>
        /// <returns>False when there is nothing to bake (no gradient or a too-small buffer).</returns>
        public static bool BakeRamp(Gradient source, int space, float[] destination, out bool fixedMode)
        {
            fixedMode = source != null && source.mode == GradientMode.Fixed;
            if (source == null || destination == null || destination.Length < RampResolution * 4)
            {
                return false;
            }

            GradientColorKey[] sourceColors = source.colorKeys ?? Array.Empty<GradientColorKey>();
            int colorCount = Math.Min(sourceColors.Length, HoPostGradientRampBaker.MaxKeys);
            var colorKeys = new HoPostGradientRampBaker.ColorKey[HoPostGradientRampBaker.MaxKeys];
            for (int i = 0; i < colorCount; i++)
            {
                GradientColorKey key = sourceColors[i];
                colorKeys[i] = new HoPostGradientRampBaker.ColorKey(
                    key.time, key.color.r, key.color.g, key.color.b);
            }

            GradientAlphaKey[] sourceAlphas = source.alphaKeys ?? Array.Empty<GradientAlphaKey>();
            int alphaCount = Math.Min(sourceAlphas.Length, HoPostGradientRampBaker.MaxKeys);
            var alphaKeys = new HoPostGradientRampBaker.AlphaKey[HoPostGradientRampBaker.MaxKeys];
            for (int i = 0; i < alphaCount; i++)
            {
                GradientAlphaKey key = sourceAlphas[i];
                alphaKeys[i] = new HoPostGradientRampBaker.AlphaKey(key.time, key.alpha);
            }

            HoPostGradientRampBaker.Bake(
                colorKeys,
                colorCount,
                alphaKeys,
                alphaCount,
                fixedMode,
                Mathf.Clamp(space, 0, HoPostGradientRampBaker.SpaceCount - 1),
                RampResolution,
                destination);
            return true;
        }

        /// <summary>Bakes this layer's ramp using its own interpolation space.</summary>
        public bool BakeRamp(float[] destination, out bool fixedMode)
        {
            return BakeRamp(
                ramp,
                Mathf.Clamp(Mathf.RoundToInt(parameters6.x), 0, HoPostGradientRampBaker.SpaceCount - 1),
                destination,
                out fixedMode);
        }
    }
}
