Shader "HoShader/Effect/URP/Layered Toon"
{
    Properties
    {
        [HideInInspector] _RenderMode ("渲染模式", Float) = 0
        [HideInInspector] _QueueOffset ("队列偏移", Float) = 0
        [Toggle] _SurfaceEnabled ("绘制本体", Float) = 1
        [Toggle] _CastShadows ("投射阴影", Float) = 1
        _Cutoff ("透明裁切", Range(0,1)) = 0.5
        [Toggle] _ShadowClip ("透明模式裁切投影", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("剔除", Float) = 2
        [Enum(UnityEngine.Rendering.CullMode)] _ShadowCull ("投影剔除", Float) = 2
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("源混合", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("目标混合", Float) = 0
        [Enum(UnityEngine.Rendering.BlendOp)] _BlendOp ("混合运算", Float) = 0
        [Toggle] _ZWrite ("写入深度", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("深度测试", Float) = 4
        _OffsetFactor ("深度偏移 Factor", Float) = 0
        _OffsetUnits ("深度偏移 Units", Float) = 0
        [IntRange] _ColorMask ("颜色写入 RGBA 位", Range(0,15)) = 15
        [Toggle] _AlphaToMask ("Alpha To Coverage", Float) = 0
        _Opacity ("总透明度", Range(0,1)) = 1
        _HoSemanticWeight ("语义权重（0~1）", Range(0,1)) = 1
        [ToggleUI] _HoSemanticMaskOn ("使用语义遮罩", Float) = 0
        [NoScaleOffset] _HoSemanticWeightTex ("语义遮罩（R 通道，UV0）", 2D) = "white" {}
        [Enum(Black,0,White,1)] _MainBlendBase ("底层混合基准", Float) = 1
        [MainTexture] _MainTex ("主色 1 贴图", 2D) = "white" {}
        [MainColor] [HDR] [HoEffectURPColor] _Color ("主色 1", Color) = (1,1,1,1)
        [ToggleUI] _MainUseHSV ("启用", Float) = 0
        _MainHue ("色相", Range(0,1)) = 0
        _MainSaturation ("饱和度", Range(0,2)) = 1
        [HoEffectURPSoftRange] _MainValue ("明度", Range(0,2)) = 1
        _MainHueSpeed ("流动速度", Float) = 0
        [HDR] [HoEffectURPColor] _MainColorB ("渐变亮端", Color) = (1,1,1,1)
        [Enum(Texture,0,TwoColorRamp,1)] _MainColorMode ("着色方式", Float) = 0
        _MainRamp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Enum(HoShader.EffectURP.Editor.EffectSamplingMode)] _MainMapping ("采样模式", Float) = 0
        [Enum(Object,0,World,1)] _MainSpace ("投射空间", Float) = 0
        _MainUV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        _MainScroll ("流动速度 XY", Vector) = (0,0,0,0)
        _MainRotation ("UV 旋转 / 度", Float) = 0
        _MainPivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        _MainRotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        _MainOrbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        _MainMatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [ToggleUI] _MainMatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [ToggleUI] _MainMatCapPerspective ("MatCap 透视修正", Float) = 1
        _MainMatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [ToggleUI] _MainMatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Toggle] _MainAspect ("窗口宽高比校正", Float) = 0
        _MainPosition ("投射原点 XYZ", Vector) = (0,0,0,0)
        _MainEuler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        _MainScale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        _MainSharpness ("三平面混合锐度", Range(1,16)) = 4
        [Enum(XY,0,XZ,1,YZ,2)] _MainAxis ("投射平面", Float) = 0
        _MainDecalDepth ("贴花深度", Float) = 1
        [Toggle] _MainDecalFront ("贴花背面剔除", Float) = 1
        [NoScaleOffset] _MainMask ("混合遮罩", 2D) = "white" {}
        [Enum(UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _MainMaskMapping ("遮罩坐标", Float) = 0
        _MainMaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Enum(R,0,G,1,B,2,A,3,Luminance,4)] _MainMaskChannel ("遮罩通道", Float) = 0
        [Toggle] _MainMaskInvert ("反转遮罩", Float) = 0
        _MainWeight ("混合强度", Range(0,1)) = 1
        [HideInInspector] _MainBlend ("混合模式", Float) = 0
        [Enum(Preserve,0,Over,1,Multiply,2)] _MainAlphaMode ("透明度混合", Float) = 1
        [NoScaleOffset] _Layer2Tex ("主色 2 贴图", 2D) = "white" {}
         [HDR] [HoEffectURPColor] _Layer2Color ("主色 2", Color) = (1,1,1,1)
        [ToggleUI] _Layer2UseHSV ("启用", Float) = 0
        _Layer2Hue ("色相", Range(0,1)) = 0
        _Layer2Saturation ("饱和度", Range(0,2)) = 1
        [HoEffectURPSoftRange] _Layer2Value ("明度", Range(0,2)) = 1
        _Layer2HueSpeed ("流动速度", Float) = 0
        [HDR] [HoEffectURPColor] _Layer2ColorB ("渐变亮端", Color) = (1,1,1,1)
        [Enum(Texture,0,TwoColorRamp,1)] _Layer2ColorMode ("着色方式", Float) = 0
        _Layer2Ramp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Enum(HoShader.EffectURP.Editor.EffectSamplingMode)] _Layer2Mapping ("采样模式", Float) = 0
        [Enum(Object,0,World,1)] _Layer2Space ("投射空间", Float) = 0
        _Layer2UV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        _Layer2Scroll ("流动速度 XY", Vector) = (0,0,0,0)
        _Layer2Rotation ("UV 旋转 / 度", Float) = 0
        _Layer2Pivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        _Layer2RotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        _Layer2Orbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        _Layer2MatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [ToggleUI] _Layer2MatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [ToggleUI] _Layer2MatCapPerspective ("MatCap 透视修正", Float) = 1
        _Layer2MatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [ToggleUI] _Layer2MatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Toggle] _Layer2Aspect ("窗口宽高比校正", Float) = 0
        _Layer2Position ("投射原点 XYZ", Vector) = (0,0,0,0)
        _Layer2Euler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        _Layer2Scale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        _Layer2Sharpness ("三平面混合锐度", Range(1,16)) = 4
        [Enum(XY,0,XZ,1,YZ,2)] _Layer2Axis ("投射平面", Float) = 0
        _Layer2DecalDepth ("贴花深度", Float) = 1
        [Toggle] _Layer2DecalFront ("贴花背面剔除", Float) = 1
        [NoScaleOffset] _Layer2Mask ("混合遮罩", 2D) = "white" {}
        [Enum(UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _Layer2MaskMapping ("遮罩坐标", Float) = 0
        _Layer2MaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Enum(R,0,G,1,B,2,A,3,Luminance,4)] _Layer2MaskChannel ("遮罩通道", Float) = 0
        [Toggle] _Layer2MaskInvert ("反转遮罩", Float) = 0
        _Layer2Weight ("混合强度", Range(0,1)) = 1
        [HideInInspector] _Layer2Blend ("混合模式", Float) = 0
        [Enum(Preserve,0,Over,1,Multiply,2)] _Layer2AlphaMode ("透明度混合", Float) = 0
        [Toggle(_EFFECT_LAYER2)] _Layer2Enabled ("启用主色 2", Float) = 0
        [NoScaleOffset] _Layer3Tex ("主色 3 贴图", 2D) = "white" {}
         [HDR] [HoEffectURPColor] _Layer3Color ("主色 3", Color) = (1,1,1,1)
        [ToggleUI] _Layer3UseHSV ("启用", Float) = 0
        _Layer3Hue ("色相", Range(0,1)) = 0
        _Layer3Saturation ("饱和度", Range(0,2)) = 1
        [HoEffectURPSoftRange] _Layer3Value ("明度", Range(0,2)) = 1
        _Layer3HueSpeed ("流动速度", Float) = 0
        [HDR] [HoEffectURPColor] _Layer3ColorB ("渐变亮端", Color) = (1,1,1,1)
        [Enum(Texture,0,TwoColorRamp,1)] _Layer3ColorMode ("着色方式", Float) = 0
        _Layer3Ramp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Enum(HoShader.EffectURP.Editor.EffectSamplingMode)] _Layer3Mapping ("采样模式", Float) = 0
        [Enum(Object,0,World,1)] _Layer3Space ("投射空间", Float) = 0
        _Layer3UV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        _Layer3Scroll ("流动速度 XY", Vector) = (0,0,0,0)
        _Layer3Rotation ("UV 旋转 / 度", Float) = 0
        _Layer3Pivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        _Layer3RotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        _Layer3Orbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        _Layer3MatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [ToggleUI] _Layer3MatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [ToggleUI] _Layer3MatCapPerspective ("MatCap 透视修正", Float) = 1
        _Layer3MatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [ToggleUI] _Layer3MatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Toggle] _Layer3Aspect ("窗口宽高比校正", Float) = 0
        _Layer3Position ("投射原点 XYZ", Vector) = (0,0,0,0)
        _Layer3Euler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        _Layer3Scale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        _Layer3Sharpness ("三平面混合锐度", Range(1,16)) = 4
        [Enum(XY,0,XZ,1,YZ,2)] _Layer3Axis ("投射平面", Float) = 0
        _Layer3DecalDepth ("贴花深度", Float) = 1
        [Toggle] _Layer3DecalFront ("贴花背面剔除", Float) = 1
        [NoScaleOffset] _Layer3Mask ("混合遮罩", 2D) = "white" {}
        [Enum(UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _Layer3MaskMapping ("遮罩坐标", Float) = 0
        _Layer3MaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Enum(R,0,G,1,B,2,A,3,Luminance,4)] _Layer3MaskChannel ("遮罩通道", Float) = 0
        [Toggle] _Layer3MaskInvert ("反转遮罩", Float) = 0
        _Layer3Weight ("混合强度", Range(0,1)) = 1
        [HideInInspector] _Layer3Blend ("混合模式", Float) = 0
        [Enum(Preserve,0,Over,1,Multiply,2)] _Layer3AlphaMode ("透明度混合", Float) = 0
        [Toggle(_EFFECT_LAYER3)] _Layer3Enabled ("启用主色 3", Float) = 0
        [NoScaleOffset] _Layer4Tex ("主色 4 贴图", 2D) = "white" {}
         [HDR] [HoEffectURPColor] _Layer4Color ("主色 4", Color) = (1,1,1,1)
        [ToggleUI] _Layer4UseHSV ("启用", Float) = 0
        _Layer4Hue ("色相", Range(0,1)) = 0
        _Layer4Saturation ("饱和度", Range(0,2)) = 1
        [HoEffectURPSoftRange] _Layer4Value ("明度", Range(0,2)) = 1
        _Layer4HueSpeed ("流动速度", Float) = 0
        [HDR] [HoEffectURPColor] _Layer4ColorB ("渐变亮端", Color) = (1,1,1,1)
        [Enum(Texture,0,TwoColorRamp,1)] _Layer4ColorMode ("着色方式", Float) = 0
        _Layer4Ramp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Enum(HoShader.EffectURP.Editor.EffectSamplingMode)] _Layer4Mapping ("采样模式", Float) = 0
        [Enum(Object,0,World,1)] _Layer4Space ("投射空间", Float) = 0
        _Layer4UV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        _Layer4Scroll ("流动速度 XY", Vector) = (0,0,0,0)
        _Layer4Rotation ("UV 旋转 / 度", Float) = 0
        _Layer4Pivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        _Layer4RotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        _Layer4Orbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        _Layer4MatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [ToggleUI] _Layer4MatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [ToggleUI] _Layer4MatCapPerspective ("MatCap 透视修正", Float) = 1
        _Layer4MatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [ToggleUI] _Layer4MatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Toggle] _Layer4Aspect ("窗口宽高比校正", Float) = 0
        _Layer4Position ("投射原点 XYZ", Vector) = (0,0,0,0)
        _Layer4Euler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        _Layer4Scale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        _Layer4Sharpness ("三平面混合锐度", Range(1,16)) = 4
        [Enum(XY,0,XZ,1,YZ,2)] _Layer4Axis ("投射平面", Float) = 0
        _Layer4DecalDepth ("贴花深度", Float) = 1
        [Toggle] _Layer4DecalFront ("贴花背面剔除", Float) = 1
        [NoScaleOffset] _Layer4Mask ("混合遮罩", 2D) = "white" {}
        [Enum(UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _Layer4MaskMapping ("遮罩坐标", Float) = 0
        _Layer4MaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Enum(R,0,G,1,B,2,A,3,Luminance,4)] _Layer4MaskChannel ("遮罩通道", Float) = 0
        [Toggle] _Layer4MaskInvert ("反转遮罩", Float) = 0
        _Layer4Weight ("混合强度", Range(0,1)) = 1
        [HideInInspector] _Layer4Blend ("混合模式", Float) = 0
        [Enum(Preserve,0,Over,1,Multiply,2)] _Layer4AlphaMode ("透明度混合", Float) = 0
        [Toggle(_EFFECT_LAYER4)] _Layer4Enabled ("启用主色 4", Float) = 0
        [NoScaleOffset] _Layer5Tex ("主色 5 贴图", 2D) = "white" {}
         [HDR] [HoEffectURPColor] _Layer5Color ("主色 5", Color) = (1,1,1,1)
        [ToggleUI] _Layer5UseHSV ("启用", Float) = 0
        _Layer5Hue ("色相", Range(0,1)) = 0
        _Layer5Saturation ("饱和度", Range(0,2)) = 1
        [HoEffectURPSoftRange] _Layer5Value ("明度", Range(0,2)) = 1
        _Layer5HueSpeed ("流动速度", Float) = 0
        [HDR] [HoEffectURPColor] _Layer5ColorB ("渐变亮端", Color) = (1,1,1,1)
        [Enum(Texture,0,TwoColorRamp,1)] _Layer5ColorMode ("着色方式", Float) = 0
        _Layer5Ramp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Enum(HoShader.EffectURP.Editor.EffectSamplingMode)] _Layer5Mapping ("采样模式", Float) = 0
        [Enum(Object,0,World,1)] _Layer5Space ("投射空间", Float) = 0
        _Layer5UV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        _Layer5Scroll ("流动速度 XY", Vector) = (0,0,0,0)
        _Layer5Rotation ("UV 旋转 / 度", Float) = 0
        _Layer5Pivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        _Layer5RotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        _Layer5Orbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        _Layer5MatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [ToggleUI] _Layer5MatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [ToggleUI] _Layer5MatCapPerspective ("MatCap 透视修正", Float) = 1
        _Layer5MatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [ToggleUI] _Layer5MatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Toggle] _Layer5Aspect ("窗口宽高比校正", Float) = 0
        _Layer5Position ("投射原点 XYZ", Vector) = (0,0,0,0)
        _Layer5Euler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        _Layer5Scale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        _Layer5Sharpness ("三平面混合锐度", Range(1,16)) = 4
        [Enum(XY,0,XZ,1,YZ,2)] _Layer5Axis ("投射平面", Float) = 0
        _Layer5DecalDepth ("贴花深度", Float) = 1
        [Toggle] _Layer5DecalFront ("贴花背面剔除", Float) = 1
        [NoScaleOffset] _Layer5Mask ("混合遮罩", 2D) = "white" {}
        [Enum(UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _Layer5MaskMapping ("遮罩坐标", Float) = 0
        _Layer5MaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Enum(R,0,G,1,B,2,A,3,Luminance,4)] _Layer5MaskChannel ("遮罩通道", Float) = 0
        [Toggle] _Layer5MaskInvert ("反转遮罩", Float) = 0
        _Layer5Weight ("混合强度", Range(0,1)) = 1
        [HideInInspector] _Layer5Blend ("混合模式", Float) = 0
        [Enum(Preserve,0,Over,1,Multiply,2)] _Layer5AlphaMode ("透明度混合", Float) = 0
        [Toggle(_EFFECT_LAYER5)] _Layer5Enabled ("启用主色 5", Float) = 0
        _Lighting ("启用照明", Range(0,1)) = 1
        _LightMin ("最暗亮度", Range(0,1)) = 0.1
        _LightMax ("最大亮度", Range(1,10)) = 1
        _AmbientStrength ("环境光", Range(0,2)) = 1
        _AdditionalLightStrength ("附加光", Range(0,2)) = 1
        [Toggle] _UseShadow ("三段阴影", Float) = 1
        _ShadowStrength ("阴影强度", Range(0,1)) = 1
        [HideInInspector] _ShadowBlend ("阴影混合模式", Float) = 2
        [HDR] [HoEffectURPColor] _BrightColor ("亮面颜色", Color) = (1,1,1,1)
        _BrightColorTex ("亮面颜色贴图", 2D) = "white" {}
        _ShadowBorder ("一阶分界", Range(0,1)) = 0.5
        _ShadowBlur ("一阶柔化", Range(0,1)) = 0.05
        _Shadow2Border ("二阶分界", Range(0,1)) = 0.15
        _Shadow2Blur ("二阶柔化", Range(0,1)) = 0.05
        _Shadow3Border ("三阶分界", Range(0,1)) = 0.05
        _Shadow3Blur ("三阶柔化", Range(0,1)) = 0.05
        [HDR] [HoEffectURPColor] _ShadowColor ("一阶阴影颜色", Color) = (0.65,0.65,0.75,1)
        [HDR] [HoEffectURPColor] _Shadow2Color ("二阶阴影颜色", Color) = (0.4,0.4,0.55,1)
        [HDR] [HoEffectURPColor] _Shadow3Color ("三阶阴影颜色", Color) = (0.2,0.2,0.3,0)
        _ShadowColorTex ("一阶颜色贴图", 2D) = "white" {}
        _Shadow2ColorTex ("二阶颜色贴图", 2D) = "white" {}
        _Shadow3ColorTex ("三阶颜色贴图", 2D) = "white" {}
        _ShadowMask ("阴影强度遮罩 R", 2D) = "white" {}
        _ShadowBorderMask ("分界偏移遮罩 R (0.5 中性)", 2D) = "gray" {}
        _ShadowBorderMaskStrength ("分界遮罩强度", Range(0,1)) = 0
        _AOMap ("AO R", 2D) = "white" {}
        _AOStrength ("AO 影响明暗分区", Range(0,1)) = 1
        _AODarken ("AO 额外压暗", Range(0,1)) = 0
        _ReceiveShadow ("接收实时阴影 / Cast", Range(0,1)) = 1
        _Shadow2Receive ("二阶接收实时阴影", Range(0,1)) = 1
        _Shadow3Receive ("三阶接收实时阴影", Range(0,1)) = 1
        [Enum(UV0,0,UV1,1,UV2,2,UV3,3)] _LightingUV ("光影贴图 UV", Float) = 0
        [Toggle(_EFFECT_MATCAP)] _UseMatCap ("MatCap", Float) = 0
        [HDR] [HoEffectURPColor] _MatCapColor ("颜色", Color) = (1,1,1,1)
        _MatCapTex ("颜色", 2D) = "white" {}
        _MatCapBlend ("强度", Range(0,1)) = 1
        _MatCapBlendMask ("遮罩", 2D) = "white" {}
        [Enum(UV0,0,UV1,1,UV2,2,UV3,3)] _MatCapMaskUVMode ("UV", Float) = 0
        [HideInInspector] _MatCapBlendMode ("混合模式", Float) = 1
        _MatCapMainStrength ("主色混合", Range(0,1)) = 0
        _MatCapBlendUV1 ("UV1 混合", Vector) = (0,0,0,0)
        [ToggleUI] _MatCapZRotCancel ("抵消滚转", Float) = 1
        [ToggleUI] _MatCapPerspective ("透视修正", Float) = 1
        _MatCapVRParallaxStrength ("VR 视差", Range(0,1)) = 1
        _MatCapLod ("模糊", Range(0,10)) = 0
        _MatCapEnableLighting ("光照强度", Range(0,1)) = 1
        _MatCapShadowMask ("阴影遮蔽", Range(0,1)) = 0
        [ToggleUI] _MatCapBackfaceMask ("屏蔽背面", Float) = 0
        [ToggleUI] _MatCapApplyTransparency ("跟随透明度", Float) = 1
        [Toggle(_EFFECT_RIM)] _UseRim ("Rim Light", Float) = 0
        [HDR] [HoEffectURPColor] _RimColor ("颜色", Color) = (0.66,0.5,0.48,1)
        _RimColorTex ("颜色", 2D) = "white" {}
        _RimBlend ("强度", Range(0,1)) = 1
        _RimBlendMask ("遮罩", 2D) = "white" {}
        [Enum(UV0,0,UV1,1,UV2,2,UV3,3)] _RimUVMode ("UV", Float) = 0
        [HideInInspector] _RimBlendMode ("混合模式", Float) = 1
        _RimMainStrength ("主色混合", Range(0,1)) = 0
        _RimBorder ("分界", Range(0,1)) = 0.5
        _RimBlur ("柔化", Range(0,1)) = 0.65
        _RimFresnelPower ("菲涅尔", Range(0.01,50)) = 3.5
        _RimEnableLighting ("光照强度", Range(0,1)) = 1
        _RimShadowMask ("阴影遮蔽", Range(0,1)) = 0.5
        [ToggleUI] _RimBackfaceMask ("屏蔽背面", Float) = 1
        _RimVRParallaxStrength ("VR 视差", Range(0,1)) = 1
        [ToggleUI] _RimApplyTransparency ("跟随透明度", Float) = 1
        _RimDirStrength ("方向性", Range(0,1)) = 0
        _RimDirRange ("受光范围", Range(-1,1)) = 0
        _RimIndirRange ("背光范围", Range(-1,1)) = 0
        [HDR] [HoEffectURPColor] _RimIndirColor ("背光颜色", Color) = (1,1,1,1)
        _RimIndirBorder ("分界", Range(0,1)) = 0.5
        _RimIndirBlur ("柔化", Range(0,1)) = 0.1
        [Toggle] _EnableOutline ("启用描边", Float) = 0
        [HDR] [HoEffectURPColor] _OutlineColor ("描边颜色", Color) = (0.02,0.02,0.025,1)
        _OutlineTex ("描边颜色贴图", 2D) = "white" {}
        [HoEffectURPSoftRange] _OutlineWidth ("描边宽度 / 米", Range(0,0.2)) = 0.002
        _OutlineWidthMask ("宽度遮罩 R", 2D) = "white" {}
        [Enum(MeshNormal,0,RGB,1,RGBA,2,GD,3)] _OutlineVertexColorMode ("方向 / 厚度修正", Float) = 0
        [Enum(None,0,R,1,G,2,B,3,A,4)] _OutlineVertexWidth ("顶点色厚度通道", Float) = 0
        [Toggle] _OutlineDeleteZero ("删除零厚度顶点", Float) = 1
        _OutlineFixedWidth ("固定屏幕宽度", Range(0,1)) = 0
        _OutlineZBias ("描边 Z 偏移 / 米 (正值远离镜头)", Float) = 0
        _OutlineZBiasMask ("Z 偏移遮罩 R", 2D) = "white" {}
        [Enum(UV0,0,UV1,1,UV2,2,UV3,3)] _OutlineUV ("描边贴图 UV", Float) = 0
        _OutlineLighting ("启用照明", Range(0,1)) = 1
        _OutlineShadow ("应用本体三段阴影 / AO / Cast", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _OutlineCull ("描边剔除", Float) = 1
        [Toggle] _OutlineZWrite ("描边写深度", Float) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _OutlineZTest ("描边深度测试", Float) = 4
        [IntRange] _StencilRef ("模板参考值", Range(0,255)) = 0
        [IntRange] _StencilReadMask ("模板读取掩码", Range(0,255)) = 255
        [IntRange] _StencilWriteMask ("模板写入掩码", Range(0,255)) = 255
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("模板比较", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilPass ("模板通过", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilFail ("模板失败", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilZFail ("深度失败", Float) = 0
        [IntRange] _OutlineStencilRef ("模板参考值", Range(0,255)) = 0
        [IntRange] _OutlineStencilReadMask ("模板读取掩码", Range(0,255)) = 255
        [IntRange] _OutlineStencilWriteMask ("模板写入掩码", Range(0,255)) = 255
        [Enum(UnityEngine.Rendering.CompareFunction)] _OutlineStencilComp ("模板比较", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _OutlineStencilPass ("模板通过", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _OutlineStencilFail ("模板失败", Float) = 0
        [Enum(UnityEngine.Rendering.StencilOp)] _OutlineStencilZFail ("深度失败", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #pragma target 4.5
        #pragma multi_compile_instancing
        #pragma instancing_options renderinglayer
        #pragma shader_feature_local_fragment _ _EFFECT_LAYER2
        #pragma shader_feature_local_fragment _ _EFFECT_LAYER3
        #pragma shader_feature_local_fragment _ _EFFECT_LAYER4
        #pragma shader_feature_local_fragment _ _EFFECT_LAYER5
        ENDHLSL
        Pass
        {
            Name "FORWARD"
            // URP's default forward draw lists SRPDefaultUnlit first. The body writes stencil before the hull.
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            BlendOp [_BlendOp]
            ColorMask [_ColorMask]
            Offset [_OffsetFactor], [_OffsetUnits]
            AlphaToMask [_AlphaToMask]
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
            HLSLPROGRAM
            #pragma vertex EffectVert
            #pragma fragment EffectFrag
            #pragma shader_feature_local_fragment _ _EFFECT_MATCAP
            #pragma shader_feature_local_fragment _ _EFFECT_RIM
            #include_with_pragmas "effect_forward_variants.hlsl"
            #include "effect_forward.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "OUTLINE"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_OutlineCull]
            ZWrite [_OutlineZWrite]
            ZTest [_OutlineZTest]
            Blend [_SrcBlend] [_DstBlend], One OneMinusSrcAlpha
            BlendOp [_BlendOp]
            ColorMask [_ColorMask]
            AlphaToMask [_AlphaToMask]
            Stencil
            {
                Ref [_OutlineStencilRef]
                ReadMask [_OutlineStencilReadMask]
                WriteMask [_OutlineStencilWriteMask]
                Comp [_OutlineStencilComp]
                Pass [_OutlineStencilPass]
                Fail [_OutlineStencilFail]
                ZFail [_OutlineStencilZFail]
            }
            HLSLPROGRAM
            #pragma vertex EffectVert
            #pragma fragment EffectFrag
            #include_with_pragmas "effect_forward_variants.hlsl"
            #define EFFECT_OUTLINE 1
            #pragma shader_feature_local_vertex _HO_GD_OUTLINE
            #include "effect_forward.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull [_ShadowCull]
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex EffectDepthVert
            #pragma fragment EffectDepthFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #define EFFECT_SHADOWCASTER 1
            #include "effect_depth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Offset [_OffsetFactor], [_OffsetUnits]
            ColorMask R
            HLSLPROGRAM
            #pragma vertex EffectDepthVert
            #pragma fragment EffectDepthFrag
            #include "effect_depth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            Cull [_Cull]
            ZWrite [_ZWrite]
            ZTest [_ZTest]
            Offset [_OffsetFactor], [_OffsetUnits]
            HLSLPROGRAM
            #pragma vertex EffectDepthVert
            #pragma fragment EffectDepthNormalsFrag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "effect_depth.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "HO_GEOMETRY_BUFFER"
            Tags { "LightMode"="HoGeometryBuffer" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
            HLSLPROGRAM
            #pragma vertex EffectDepthVert
            #pragma fragment EffectGeometryBufferFrag
            #include "effect_ho_geometry.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "HO_OBJECT_BUFFER"
            Tags { "LightMode"="HoObjectBuffer" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
            HLSLPROGRAM
            #pragma vertex EffectDepthVert
            #pragma fragment EffectObjectBufferFrag
            #pragma multi_compile _ _HO_OBJECT_BUFFER_MSAA
            #pragma multi_compile _ _HO_OBJECT_BUFFER_SELECTION
            #include "effect_ho_geometry.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "HO_SURFACE_BUFFER"
            Tags { "LightMode"="HoSurfaceBuffer" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
            HLSLPROGRAM
            #pragma vertex EffectVert
            #pragma fragment EffectSurfaceBufferFrag
            #include "effect_ho_surface.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "HO_SURFACE_SEMANTIC"
            Tags { "LightMode"="HoSurfaceSemantic" }
            Cull [_Cull]
            ZWrite On
            ZTest LEqual
            Stencil
            {
                Ref [_StencilRef]
                ReadMask [_StencilReadMask]
                WriteMask [_StencilWriteMask]
                Comp [_StencilComp]
                Pass [_StencilPass]
                Fail [_StencilFail]
                ZFail [_StencilZFail]
            }
            HLSLPROGRAM
            #pragma vertex EffectVert
            #pragma fragment EffectSurfaceSemanticFrag
            #include "effect_ho_semantic.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "HO_OUTLINE_NORMAL_DEPTH"
            Tags { "LightMode"="HoGeometryBufferOutlineNormalDepth" }
            Cull [_OutlineCull]
            ZWrite [_OutlineZWrite]
            ZTest [_OutlineZTest]
            Stencil
            {
                Ref [_OutlineStencilRef]
                ReadMask [_OutlineStencilReadMask]
                WriteMask [_OutlineStencilWriteMask]
                Comp [_OutlineStencilComp]
                Pass [_OutlineStencilPass]
                Fail [_OutlineStencilFail]
                ZFail [_OutlineStencilZFail]
            }
            HLSLPROGRAM
            #define EFFECT_OUTLINE 1
            #pragma vertex EffectVert
            #pragma fragment EffectOutlineNormalDepthFrag
            #pragma shader_feature_local_vertex _HO_GD_OUTLINE
            #include "effect_ho_outline.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
    CustomEditor "HoShader.EffectURP.Editor.EffectShaderGUI"
}
