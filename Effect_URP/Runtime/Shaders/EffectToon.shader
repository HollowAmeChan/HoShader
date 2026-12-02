Shader "Ho/Effect/URP/Layered Toon"
{
    Properties
    {
        [Main(Surface, _, off, off)] _GUI_Surface ("表面 / Surface", Float) = 1
        [SurfaceBlendMode(Surface)] _RenderMode ("Surface Mode", Float) = 0
        [Sub(Surface)] _QueueOffset ("Queue Offset", Float) = 0
        [SubToggle(Surface, _)] _SurfaceEnabled ("绘制本体", Float) = 1
        [SubToggle(Surface, _)] _CastShadows ("投射阴影", Float) = 1
        [Sub(Surface)] _Cutoff ("透明裁切", Range(0,1)) = 0.5
        [Sub(Surface)] _Opacity ("总透明度", Range(0,1)) = 1
        [SubEnum(Surface, UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [Main(Layer1, _, off, off)] _GUI_Layer1 ("主色 1 / Layer 1", Float) = 1
        [SubEnum(Layer1, Black,0,White,1)] _MainBlendBase ("底层混合基准", Float) = 1
        [Sub(Layer1)] [MainTexture] _MainTex ("主色 1 贴图", 2D) = "white" {}
        [Sub(Layer1)] [MainColor] [HDR] _Color ("主色 1", Color) = (1,1,1,1)
        [Advanced(HSV)] [Sub(Layer1)] _MainHue ("色相", Range(0,1)) = 0
        [Advanced(HSV)] [Sub(Layer1)] _MainSaturation ("饱和度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer1)] _MainValue ("明度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer1)] _MainHueSpeed ("流动速度", Float) = 0
        [Advanced(Color Ramp)] [Sub(Layer1)] [HDR] _MainColorB ("渐变亮端", Color) = (1,1,1,1)
        [Advanced(Color Ramp)] [SubEnum(Layer1, Texture,0,TwoColorRamp,1)] _MainColorMode ("着色方式", Float) = 0
        [Advanced(Color Ramp)] [PackedVector(Layer1, Ramp_Min, 0, 1, Ramp_Max, 0, 1, Invert, 0, 1, Exponent, 0.1, 4)] _MainRamp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Advanced(Coordinates)] [SubEnum(Layer1, HoShader.EffectURP.Editor.EffectSamplingMode)] _MainMapping ("采样模式", Float) = 0
        [Advanced(Coordinates)] [SubEnum(Layer1, Object,0,World,1)] _MainSpace ("投射空间", Float) = 0
        [Advanced(Coordinates)] [PackedVector(Layer1, Scale_U, Neg4, 4, Scale_V, Neg4, 4, Offset_U, Neg1, 1, Offset_V, Neg1, 1)] _MainUV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Coordinates)] [Sub(Layer1)] _MainScroll ("流动速度 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer1)] _MainRotation ("UV 旋转 / 度", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer1)] _MainPivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        [Advanced(Coordinates)] [Sub(Layer1)] _MainRotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        [Advanced(Coordinates)] [Tooltip(Orbit radii are UV units speed is degrees per second phase is degrees)] [PackedVector(Layer1, Orbit_Radius_U, Neg1, 1, Orbit_Radius_V, Neg1, 1, Orbit_Speed, Neg360, 360, Orbit_Phase, Neg180, 180)] _MainOrbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [PackedVector(Layer1, UV1_Weight_U, 0, 1, UV1_Weight_V, 0, 1)] _MainMatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [SubToggle(Layer1, _)] _MainMatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer1, _)] _MainMatCapPerspective ("MatCap 透视修正", Float) = 1
        [Advanced(Coordinates)] [Sub(Layer1)] _MainMatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [Advanced(Coordinates)] [SubToggle(Layer1, _)] _MainMatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer1, _)] _MainAspect ("窗口宽高比校正", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer1)] _MainPosition ("投射原点 XYZ", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer1)] _MainEuler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer1)] _MainScale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        [Advanced(Coordinates)] [Sub(Layer1)] _MainSharpness ("三平面混合锐度", Range(1,16)) = 4
        [Advanced(Coordinates)] [SubEnum(Layer1, XY,0,XZ,1,YZ,2)] _MainAxis ("投射平面", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer1)] _MainDecalDepth ("贴花深度", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer1, _)] _MainDecalFront ("贴花背面剔除", Float) = 1
        [Advanced(Mask)] [Tex(Layer1)] [NoScaleOffset] _MainMask ("混合遮罩", 2D) = "white" {}
        [Advanced(Mask)] [SubEnum(Layer1, UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _MainMaskMapping ("遮罩坐标", Float) = 0
        [Advanced(Mask)] [PackedVector(Layer1, Mask_Scale_U, Neg4, 4, Mask_Scale_V, Neg4, 4, Mask_Offset_U, Neg1, 1, Mask_Offset_V, Neg1, 1)] _MainMaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Mask)] [SubEnum(Layer1, R,0,G,1,B,2,A,3,Luminance,4)] _MainMaskChannel ("遮罩通道", Float) = 0
        [Advanced(Mask)] [SubToggle(Layer1, _)] _MainMaskInvert ("反转遮罩", Float) = 0
        [Advanced(Blending)] [Sub(Layer1)] _MainWeight ("混合强度", Range(0,1)) = 1
        [Advanced(Blending)] [SubEnum(Layer1, HoShader.EffectURP.Editor.EffectLayerBlend)] _MainBlend ("混合模式", Float) = 0
        [Advanced(Blending)] [SubEnum(Layer1, Preserve,0,Over,1,Multiply,2)] _MainAlphaMode ("透明度混合", Float) = 1

        [Main(Layer2, _, off, on)] _Layer2Enabled ("主色 2 / Layer 2", Float) = 0
        [Tex(Layer2, _Layer2Color)] [NoScaleOffset] _Layer2Tex ("主色 2 贴图", 2D) = "white" {}
        [Hidden] [Sub(Layer2)] [HDR] _Layer2Color ("主色 2", Color) = (1,1,1,1)
        [Advanced(HSV)] [Sub(Layer2)] _Layer2Hue ("色相", Range(0,1)) = 0
        [Advanced(HSV)] [Sub(Layer2)] _Layer2Saturation ("饱和度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer2)] _Layer2Value ("明度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer2)] _Layer2HueSpeed ("流动速度", Float) = 0
        [Advanced(Color Ramp)] [Sub(Layer2)] [HDR] _Layer2ColorB ("渐变亮端", Color) = (1,1,1,1)
        [Advanced(Color Ramp)] [SubEnum(Layer2, Texture,0,TwoColorRamp,1)] _Layer2ColorMode ("着色方式", Float) = 0
        [Advanced(Color Ramp)] [PackedVector(Layer2, Ramp_Min, 0, 1, Ramp_Max, 0, 1, Invert, 0, 1, Exponent, 0.1, 4)] _Layer2Ramp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Advanced(Coordinates)] [SubEnum(Layer2, HoShader.EffectURP.Editor.EffectSamplingMode)] _Layer2Mapping ("采样模式", Float) = 0
        [Advanced(Coordinates)] [SubEnum(Layer2, Object,0,World,1)] _Layer2Space ("投射空间", Float) = 0
        [Advanced(Coordinates)] [PackedVector(Layer2, Scale_U, Neg4, 4, Scale_V, Neg4, 4, Offset_U, Neg1, 1, Offset_V, Neg1, 1)] _Layer2UV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2Scroll ("流动速度 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [ShowIf(_Layer2Mapping, Equal, 0)] [PackedVector(Layer2, View_Offset_U, Neg1, 1, View_Offset_V, Neg1, 1)] _Layer2ViewOffset ("UV0 View Offset", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2Rotation ("UV 旋转 / 度", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2Pivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2RotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        [Advanced(Coordinates)] [Tooltip(Orbit radii are UV units speed is degrees per second phase is degrees)] [PackedVector(Layer2, Orbit_Radius_U, Neg1, 1, Orbit_Radius_V, Neg1, 1, Orbit_Speed, Neg360, 360, Orbit_Phase, Neg180, 180)] _Layer2Orbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [PackedVector(Layer2, UV1_Weight_U, 0, 1, UV1_Weight_V, 0, 1)] _Layer2MatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [SubToggle(Layer2, _)] _Layer2MatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer2, _)] _Layer2MatCapPerspective ("MatCap 透视修正", Float) = 1
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2MatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [Advanced(Coordinates)] [SubToggle(Layer2, _)] _Layer2MatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer2, _)] _Layer2Aspect ("窗口宽高比校正", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2Position ("投射原点 XYZ", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2Euler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2Scale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2Sharpness ("三平面混合锐度", Range(1,16)) = 4
        [Advanced(Coordinates)] [SubEnum(Layer2, XY,0,XZ,1,YZ,2)] _Layer2Axis ("投射平面", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer2)] _Layer2DecalDepth ("贴花深度", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer2, _)] _Layer2DecalFront ("贴花背面剔除", Float) = 1
        [Advanced(Mask)] [Tex(Layer2)] [NoScaleOffset] _Layer2Mask ("混合遮罩", 2D) = "white" {}
        [Advanced(Mask)] [SubEnum(Layer2, UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _Layer2MaskMapping ("遮罩坐标", Float) = 0
        [Advanced(Mask)] [PackedVector(Layer2, Mask_Scale_U, Neg4, 4, Mask_Scale_V, Neg4, 4, Mask_Offset_U, Neg1, 1, Mask_Offset_V, Neg1, 1)] _Layer2MaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Mask)] [SubEnum(Layer2, R,0,G,1,B,2,A,3,Luminance,4)] _Layer2MaskChannel ("遮罩通道", Float) = 0
        [Advanced(Mask)] [SubToggle(Layer2, _)] _Layer2MaskInvert ("反转遮罩", Float) = 0
        [Advanced(Blending)] [Sub(Layer2)] _Layer2Weight ("混合强度", Range(0,1)) = 1
        [Advanced(Blending)] [SubEnum(Layer2, HoShader.EffectURP.Editor.EffectLayerBlend)] _Layer2Blend ("混合模式", Float) = 0
        [Advanced(Blending)] [SubEnum(Layer2, Preserve,0,Over,1,Multiply,2)] _Layer2AlphaMode ("透明度混合", Float) = 0

        [Main(Layer3, _, off, on)] _Layer3Enabled ("主色 3 / Layer 3", Float) = 0
        [Tex(Layer3, _Layer3Color)] [NoScaleOffset] _Layer3Tex ("主色 3 贴图", 2D) = "white" {}
        [Hidden] [Sub(Layer3)] [HDR] _Layer3Color ("主色 3", Color) = (1,1,1,1)
        [Advanced(HSV)] [Sub(Layer3)] _Layer3Hue ("色相", Range(0,1)) = 0
        [Advanced(HSV)] [Sub(Layer3)] _Layer3Saturation ("饱和度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer3)] _Layer3Value ("明度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer3)] _Layer3HueSpeed ("流动速度", Float) = 0
        [Advanced(Color Ramp)] [Sub(Layer3)] [HDR] _Layer3ColorB ("渐变亮端", Color) = (1,1,1,1)
        [Advanced(Color Ramp)] [SubEnum(Layer3, Texture,0,TwoColorRamp,1)] _Layer3ColorMode ("着色方式", Float) = 0
        [Advanced(Color Ramp)] [PackedVector(Layer3, Ramp_Min, 0, 1, Ramp_Max, 0, 1, Invert, 0, 1, Exponent, 0.1, 4)] _Layer3Ramp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Advanced(Coordinates)] [SubEnum(Layer3, HoShader.EffectURP.Editor.EffectSamplingMode)] _Layer3Mapping ("采样模式", Float) = 0
        [Advanced(Coordinates)] [SubEnum(Layer3, Object,0,World,1)] _Layer3Space ("投射空间", Float) = 0
        [Advanced(Coordinates)] [PackedVector(Layer3, Scale_U, Neg4, 4, Scale_V, Neg4, 4, Offset_U, Neg1, 1, Offset_V, Neg1, 1)] _Layer3UV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3Scroll ("流动速度 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3Rotation ("UV 旋转 / 度", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3Pivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3RotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        [Advanced(Coordinates)] [Tooltip(Orbit radii are UV units speed is degrees per second phase is degrees)] [PackedVector(Layer3, Orbit_Radius_U, Neg1, 1, Orbit_Radius_V, Neg1, 1, Orbit_Speed, Neg360, 360, Orbit_Phase, Neg180, 180)] _Layer3Orbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [PackedVector(Layer3, UV1_Weight_U, 0, 1, UV1_Weight_V, 0, 1)] _Layer3MatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [SubToggle(Layer3, _)] _Layer3MatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer3, _)] _Layer3MatCapPerspective ("MatCap 透视修正", Float) = 1
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3MatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [Advanced(Coordinates)] [SubToggle(Layer3, _)] _Layer3MatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer3, _)] _Layer3Aspect ("窗口宽高比校正", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3Position ("投射原点 XYZ", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3Euler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3Scale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3Sharpness ("三平面混合锐度", Range(1,16)) = 4
        [Advanced(Coordinates)] [SubEnum(Layer3, XY,0,XZ,1,YZ,2)] _Layer3Axis ("投射平面", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer3)] _Layer3DecalDepth ("贴花深度", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer3, _)] _Layer3DecalFront ("贴花背面剔除", Float) = 1
        [Advanced(Mask)] [Tex(Layer3)] [NoScaleOffset] _Layer3Mask ("混合遮罩", 2D) = "white" {}
        [Advanced(Mask)] [SubEnum(Layer3, UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _Layer3MaskMapping ("遮罩坐标", Float) = 0
        [Advanced(Mask)] [PackedVector(Layer3, Mask_Scale_U, Neg4, 4, Mask_Scale_V, Neg4, 4, Mask_Offset_U, Neg1, 1, Mask_Offset_V, Neg1, 1)] _Layer3MaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Mask)] [SubEnum(Layer3, R,0,G,1,B,2,A,3,Luminance,4)] _Layer3MaskChannel ("遮罩通道", Float) = 0
        [Advanced(Mask)] [SubToggle(Layer3, _)] _Layer3MaskInvert ("反转遮罩", Float) = 0
        [Advanced(Blending)] [Sub(Layer3)] _Layer3Weight ("混合强度", Range(0,1)) = 1
        [Advanced(Blending)] [SubEnum(Layer3, HoShader.EffectURP.Editor.EffectLayerBlend)] _Layer3Blend ("混合模式", Float) = 0
        [Advanced(Blending)] [SubEnum(Layer3, Preserve,0,Over,1,Multiply,2)] _Layer3AlphaMode ("透明度混合", Float) = 0

        [Main(Layer4, _, off, on)] _Layer4Enabled ("主色 4 / Layer 4", Float) = 0
        [Tex(Layer4, _Layer4Color)] [NoScaleOffset] _Layer4Tex ("主色 4 贴图", 2D) = "white" {}
        [Hidden] [Sub(Layer4)] [HDR] _Layer4Color ("主色 4", Color) = (1,1,1,1)
        [Advanced(HSV)] [Sub(Layer4)] _Layer4Hue ("色相", Range(0,1)) = 0
        [Advanced(HSV)] [Sub(Layer4)] _Layer4Saturation ("饱和度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer4)] _Layer4Value ("明度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer4)] _Layer4HueSpeed ("流动速度", Float) = 0
        [Advanced(Color Ramp)] [Sub(Layer4)] [HDR] _Layer4ColorB ("渐变亮端", Color) = (1,1,1,1)
        [Advanced(Color Ramp)] [SubEnum(Layer4, Texture,0,TwoColorRamp,1)] _Layer4ColorMode ("着色方式", Float) = 0
        [Advanced(Color Ramp)] [PackedVector(Layer4, Ramp_Min, 0, 1, Ramp_Max, 0, 1, Invert, 0, 1, Exponent, 0.1, 4)] _Layer4Ramp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Advanced(Coordinates)] [SubEnum(Layer4, HoShader.EffectURP.Editor.EffectSamplingMode)] _Layer4Mapping ("采样模式", Float) = 0
        [Advanced(Coordinates)] [SubEnum(Layer4, Object,0,World,1)] _Layer4Space ("投射空间", Float) = 0
        [Advanced(Coordinates)] [PackedVector(Layer4, Scale_U, Neg4, 4, Scale_V, Neg4, 4, Offset_U, Neg1, 1, Offset_V, Neg1, 1)] _Layer4UV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4Scroll ("流动速度 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4Rotation ("UV 旋转 / 度", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4Pivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4RotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        [Advanced(Coordinates)] [Tooltip(Orbit radii are UV units speed is degrees per second phase is degrees)] [PackedVector(Layer4, Orbit_Radius_U, Neg1, 1, Orbit_Radius_V, Neg1, 1, Orbit_Speed, Neg360, 360, Orbit_Phase, Neg180, 180)] _Layer4Orbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [PackedVector(Layer4, UV1_Weight_U, 0, 1, UV1_Weight_V, 0, 1)] _Layer4MatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [SubToggle(Layer4, _)] _Layer4MatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer4, _)] _Layer4MatCapPerspective ("MatCap 透视修正", Float) = 1
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4MatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [Advanced(Coordinates)] [SubToggle(Layer4, _)] _Layer4MatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer4, _)] _Layer4Aspect ("窗口宽高比校正", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4Position ("投射原点 XYZ", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4Euler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4Scale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4Sharpness ("三平面混合锐度", Range(1,16)) = 4
        [Advanced(Coordinates)] [SubEnum(Layer4, XY,0,XZ,1,YZ,2)] _Layer4Axis ("投射平面", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer4)] _Layer4DecalDepth ("贴花深度", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer4, _)] _Layer4DecalFront ("贴花背面剔除", Float) = 1
        [Advanced(Mask)] [Tex(Layer4)] [NoScaleOffset] _Layer4Mask ("混合遮罩", 2D) = "white" {}
        [Advanced(Mask)] [SubEnum(Layer4, UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _Layer4MaskMapping ("遮罩坐标", Float) = 0
        [Advanced(Mask)] [PackedVector(Layer4, Mask_Scale_U, Neg4, 4, Mask_Scale_V, Neg4, 4, Mask_Offset_U, Neg1, 1, Mask_Offset_V, Neg1, 1)] _Layer4MaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Mask)] [SubEnum(Layer4, R,0,G,1,B,2,A,3,Luminance,4)] _Layer4MaskChannel ("遮罩通道", Float) = 0
        [Advanced(Mask)] [SubToggle(Layer4, _)] _Layer4MaskInvert ("反转遮罩", Float) = 0
        [Advanced(Blending)] [Sub(Layer4)] _Layer4Weight ("混合强度", Range(0,1)) = 1
        [Advanced(Blending)] [SubEnum(Layer4, HoShader.EffectURP.Editor.EffectLayerBlend)] _Layer4Blend ("混合模式", Float) = 0
        [Advanced(Blending)] [SubEnum(Layer4, Preserve,0,Over,1,Multiply,2)] _Layer4AlphaMode ("透明度混合", Float) = 0

        [Main(Layer5, _, off, on)] _Layer5Enabled ("主色 5 / Layer 5", Float) = 0
        [Tex(Layer5, _Layer5Color)] [NoScaleOffset] _Layer5Tex ("主色 5 贴图", 2D) = "white" {}
        [Hidden] [Sub(Layer5)] [HDR] _Layer5Color ("主色 5", Color) = (1,1,1,1)
        [Advanced(HSV)] [Sub(Layer5)] _Layer5Hue ("色相", Range(0,1)) = 0
        [Advanced(HSV)] [Sub(Layer5)] _Layer5Saturation ("饱和度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer5)] _Layer5Value ("明度", Range(0,2)) = 1
        [Advanced(HSV)] [Sub(Layer5)] _Layer5HueSpeed ("流动速度", Float) = 0
        [Advanced(Color Ramp)] [Sub(Layer5)] [HDR] _Layer5ColorB ("渐变亮端", Color) = (1,1,1,1)
        [Advanced(Color Ramp)] [SubEnum(Layer5, Texture,0,TwoColorRamp,1)] _Layer5ColorMode ("着色方式", Float) = 0
        [Advanced(Color Ramp)] [PackedVector(Layer5, Ramp_Min, 0, 1, Ramp_Max, 0, 1, Invert, 0, 1, Exponent, 0.1, 4)] _Layer5Ramp ("渐变范围 Min Max / 反转 / 曲线", Vector) = (0,1,0,1)
        [Advanced(Coordinates)] [SubEnum(Layer5, HoShader.EffectURP.Editor.EffectSamplingMode)] _Layer5Mapping ("采样模式", Float) = 0
        [Advanced(Coordinates)] [SubEnum(Layer5, Object,0,World,1)] _Layer5Space ("投射空间", Float) = 0
        [Advanced(Coordinates)] [PackedVector(Layer5, Scale_U, Neg4, 4, Scale_V, Neg4, 4, Offset_U, Neg1, 1, Offset_V, Neg1, 1)] _Layer5UV ("缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5Scroll ("流动速度 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5Rotation ("UV 旋转 / 度", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5Pivot ("UV 旋转中心 XY", Vector) = (0.5,0.5,0,0)
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5RotationSpeed ("MatCap 自转速度 / 度每秒", Float) = 0
        [Advanced(Coordinates)] [Tooltip(Orbit radii are UV units speed is degrees per second phase is degrees)] [PackedVector(Layer5, Orbit_Radius_U, Neg1, 1, Orbit_Radius_V, Neg1, 1, Orbit_Speed, Neg360, 360, Orbit_Phase, Neg180, 180)] _Layer5Orbit ("MatCap 公转半径 XY / 速度 / 相位", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [PackedVector(Layer5, UV1_Weight_U, 0, 1, UV1_Weight_V, 0, 1)] _Layer5MatCapBlendUV1 ("MatCap UV1 混合 XY", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [SubToggle(Layer5, _)] _Layer5MatCapZRotCancel ("MatCap 抵消滚转", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer5, _)] _Layer5MatCapPerspective ("MatCap 透视修正", Float) = 1
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5MatCapVRParallaxStrength ("MatCap VR 视差", Range(0,1)) = 1
        [Advanced(Coordinates)] [SubToggle(Layer5, _)] _Layer5MatCapClamp ("MatCap 限制贴图范围", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer5, _)] _Layer5Aspect ("窗口宽高比校正", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5Position ("投射原点 XYZ", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5Euler ("投射旋转 XYZ / 度", Vector) = (0,0,0,0)
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5Scale ("投射尺寸 XYZ", Vector) = (1,1,1,0)
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5Sharpness ("三平面混合锐度", Range(1,16)) = 4
        [Advanced(Coordinates)] [SubEnum(Layer5, XY,0,XZ,1,YZ,2)] _Layer5Axis ("投射平面", Float) = 0
        [Advanced(Coordinates)] [Sub(Layer5)] _Layer5DecalDepth ("贴花深度", Float) = 1
        [Advanced(Coordinates)] [SubToggle(Layer5, _)] _Layer5DecalFront ("贴花背面剔除", Float) = 1
        [Advanced(Mask)] [Tex(Layer5)] [NoScaleOffset] _Layer5Mask ("混合遮罩", 2D) = "white" {}
        [Advanced(Mask)] [SubEnum(Layer5, UV0,0,UV1,1,UV2,2,UV3,3,Layer,4)] _Layer5MaskMapping ("遮罩坐标", Float) = 0
        [Advanced(Mask)] [PackedVector(Layer5, Mask_Scale_U, Neg4, 4, Mask_Scale_V, Neg4, 4, Mask_Offset_U, Neg1, 1, Mask_Offset_V, Neg1, 1)] _Layer5MaskUV ("遮罩缩放 XY / 偏移 ZW", Vector) = (1,1,0,0)
        [Advanced(Mask)] [SubEnum(Layer5, R,0,G,1,B,2,A,3,Luminance,4)] _Layer5MaskChannel ("遮罩通道", Float) = 0
        [Advanced(Mask)] [SubToggle(Layer5, _)] _Layer5MaskInvert ("反转遮罩", Float) = 0
        [Advanced(Blending)] [Sub(Layer5)] _Layer5Weight ("混合强度", Range(0,1)) = 1
        [Advanced(Blending)] [SubEnum(Layer5, HoShader.EffectURP.Editor.EffectLayerBlend)] _Layer5Blend ("混合模式", Float) = 0
        [Advanced(Blending)] [SubEnum(Layer5, Preserve,0,Over,1,Multiply,2)] _Layer5AlphaMode ("透明度混合", Float) = 0

        [Main(AO, _, off, off)] _GUI_AO ("AO", Float) = 1
        [Advanced(Baked AO)] [Sub(AO)] _AOMap ("Baked AO (R)", 2D) = "white" {}
        [Advanced(Baked AO)] [Sub(AO)] _AOStrength ("Baked AO Strength", Range(0,1)) = 1
        [Advanced(AO Darkening)] [Sub(AO)] _AODarken ("AO Darkening Strength", Range(0,1)) = 0

        [Main(Lighting, _, off, off)] _GUI_Lighting ("照明 / Lighting", Float) = 1
        [Sub(Lighting)] _Lighting ("启用照明", Range(0,1)) = 1
        [Sub(Lighting)] _LightMin ("最暗亮度", Range(0,1)) = 0.1
        [Sub(Lighting)] _LightMax ("最大亮度", Range(1,10)) = 1
        [Sub(Lighting)] _AmbientStrength ("环境光", Range(0,2)) = 1
        [Sub(Lighting)] _AdditionalLightStrength ("Additional Lights", Range(0,2)) = 1

        [Main(Shadow, _, off, on)] _UseShadow ("Shadow", Int) = 0
        [SubEnum(Shadow, Main,1,Full,2)] _HoRPShadowMode ("Screen Shadow Scope", Float) = 2
        [Sub(Shadow)] _ShadowStrength ("Strength", Range(0, 1)) = 1
        [Sub(Shadow)] _ShadowAOInfluence ("AO Influence", Range(0, 1)) = 1
        [Sub(Shadow)] [NoScaleOffset] _ShadowStrengthMask ("Strength Mask (R)", 2D) = "white" {}
        [Sub(Shadow)] [NoScaleOffset] _ShadowReceiveMask ("Receive Mask (R)", 2D) = "white" {}
        [Advanced(First Band)] [Sub(Shadow)] _ShadowColor ("Color", Color) = (0.82,0.76,0.85,1.0)
        [Advanced(First Band)] [Sub(Shadow)] [NoScaleOffset] _ShadowColorTex ("Color Map", 2D) = "black" {}
        [Advanced(First Band)] [Sub(Shadow)] _ShadowBorder ("Border", Range(0, 1)) = 0.5
        [Advanced(First Band)] [Sub(Shadow)] _ShadowBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(First Band)] [Sub(Shadow)] _ShadowNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(First Band)] [Sub(Shadow)] _ShadowReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Second Band)] [Sub(Shadow)] _Shadow2ndColor ("Color", Color) = (0.68,0.66,0.79,1)
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] [NoScaleOffset] _Shadow2ndColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] _Shadow2ndBorder ("Border", Range(0, 1)) = 0.15
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] _Shadow2ndBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] _Shadow2ndNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Second Band)] [ShowIf(_Shadow2ndColor.a, Greater, 0)] [Sub(Shadow)] _Shadow2ndReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Third Band)] [Sub(Shadow)] _Shadow3rdColor ("Color", Color) = (0,0,0,0)
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] [NoScaleOffset] _Shadow3rdColorTex ("Color Map", 2D) = "black" {}
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] _Shadow3rdBorder ("Border", Range(0, 1)) = 0.25
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] _Shadow3rdBlur ("Blur", Range(0, 1)) = 0.1
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] _Shadow3rdNormalStrength ("Normal Influence", Range(0, 1)) = 1.0
        [Advanced(Third Band)] [ShowIf(_Shadow3rdColor.a, Greater, 0)] [Sub(Shadow)] _Shadow3rdReceive ("Cast", Range(0, 1)) = 0
        [Advanced(Transition)] [Sub(Shadow)] _ShadowBorderColor ("Border Color", Color) = (1,0.1,0,1)
        [Advanced(Transition)] [Sub(Shadow)] _ShadowBorderRange ("Border Range", Range(0, 1)) = 0.08
        [Advanced(Advanced)] [Sub(Shadow)] _ShadowMainStrength ("Shadow Albedo Multiply", Range(0, 1)) = 0
        [Advanced(Advanced)] [Sub(Shadow)] _ShadowEnvStrength ("Environment Influence on Shadow", Range(0, 1)) = 0
        [Advanced(Advanced)] [Sub(Shadow)] _BackfaceForceShadow ("Force Backface Shadow", Range(0,1)) = 0

        [Main(MatCap, _, off, on)] _UseMatCap ("MatCap", Float) = 0
        [Sub(MatCap)] [HDR] _MatCapColor ("Color", Color) = (1,1,1,1)
        [Sub(MatCap)] _MatCapTex ("颜色", 2D) = "white" {}
        [Sub(MatCap)] _MatCapBlend ("Blend", Range(0,1)) = 1
        [Sub(MatCap)] _MatCapBlendMask ("遮罩", 2D) = "white" {}
        [SubEnum(MatCap, UV0,0,UV1,1,UV2,2,UV3,3)] _MatCapMaskUVMode ("UV", Float) = 0
        [SubEnum(MatCap, HoShader.EffectURP.Editor.EffectLayerBlend)] _MatCapBlendMode ("混合模式", Float) = 1
        [Sub(MatCap)] _MatCapMainStrength ("主色混合", Range(0,1)) = 0
        [PackedVector(MatCap, UV1_Weight_U, 0, 1, UV1_Weight_V, 0, 1)] _MatCapBlendUV1 ("UV1 混合", Vector) = (0,0,0,0)
        [SubToggle(MatCap, _)] _MatCapZRotCancel ("抵消滚转", Float) = 1
        [SubToggle(MatCap, _)] _MatCapPerspective ("透视修正", Float) = 1
        [Sub(MatCap)] _MatCapVRParallaxStrength ("VR 视差", Range(0,1)) = 1
        [Sub(MatCap)] _MatCapLod ("模糊", Range(0,10)) = 0
        [Sub(MatCap)] _MatCapEnableLighting ("光照强度", Range(0,1)) = 1
        [Sub(MatCap)] _MatCapShadowMask ("阴影遮蔽", Range(0,1)) = 0
        [SubToggle(MatCap, _)] _MatCapBackfaceMask ("屏蔽背面", Float) = 0
        [SubToggle(MatCap, _)] _MatCapApplyTransparency ("跟随透明度", Float) = 1

        [Main(Rim, _, off, on)] _UseRim ("边缘光 / Rim", Float) = 0
        [Sub(Rim)] [HDR] _RimColor ("Color", Color) = (0.66,0.5,0.48,1)
        [Sub(Rim)] _RimColorTex ("颜色", 2D) = "white" {}
        [Sub(Rim)] _RimBlend ("强度", Range(0,1)) = 1
        [Sub(Rim)] _RimBlendMask ("遮罩", 2D) = "white" {}
        [SubEnum(Rim, UV0,0,UV1,1,UV2,2,UV3,3)] _RimUVMode ("UV", Float) = 0
        [SubEnum(Rim, HoShader.EffectURP.Editor.EffectLayerBlend)] _RimBlendMode ("混合模式", Float) = 1
        [Sub(Rim)] _RimMainStrength ("主色混合", Range(0,1)) = 0
        [Sub(Rim)] _RimBorder ("分界", Range(0,1)) = 0.5
        [Sub(Rim)] _RimBlur ("柔化", Range(0,1)) = 0.65
        [Sub(Rim)] _RimFresnelPower ("菲涅尔", Range(0.01,50)) = 3.5
        [Sub(Rim)] _RimEnableLighting ("光照强度", Range(0,1)) = 1
        [Sub(Rim)] _RimShadowMask ("阴影遮蔽", Range(0,1)) = 0.5
        [SubToggle(Rim, _)] _RimBackfaceMask ("屏蔽背面", Float) = 1
        [Sub(Rim)] _RimVRParallaxStrength ("VR 视差", Range(0,1)) = 1
        [SubToggle(Rim, _)] _RimApplyTransparency ("跟随透明度", Float) = 1
        [Sub(Rim)] _RimDirStrength ("方向性", Range(0,1)) = 0
        [Sub(Rim)] _RimDirRange ("受光范围", Range(-1,1)) = 0
        [Sub(Rim)] _RimIndirRange ("背光范围", Range(-1,1)) = 0
        [Sub(Rim)] [HDR] _RimIndirColor ("背光颜色", Color) = (1,1,1,1)
        [Sub(Rim)] _RimIndirBorder ("分界", Range(0,1)) = 0.5
        [Sub(Rim)] _RimIndirBlur ("柔化", Range(0,1)) = 0.1

        [Main(Outline, _, off, on)] _EnableOutline ("描边 / Outline", Float) = 0
        [Sub(Outline)] [HDR] _OutlineColor ("描边颜色", Color) = (0.02,0.02,0.025,1)
        [Sub(Outline)] _OutlineTex ("描边颜色贴图", 2D) = "white" {}
        [Sub(Outline)] _OutlineWidth ("Width (mm)", Range(0,10)) = 2
        [Sub(Outline)] _OutlineWidthMask ("宽度遮罩 R", 2D) = "white" {}
        [SubEnum(Outline, MeshNormal,0,RGB,1,RGBA,2,GD,3)] _OutlineVertexColorMode ("方向 / 厚度修正", Float) = 0
        [SubEnum(Outline, None,0,R,1,G,2,B,3,A,4)] _OutlineVertexWidth ("顶点色厚度通道", Float) = 0
        [SubToggle(Outline, _)] _OutlineDeleteZero ("删除零厚度顶点", Float) = 1
        [Sub(Outline)] _OutlineFixedWidth ("固定屏幕宽度", Range(0,1)) = 0
        [Sub(Outline)] _OutlineZBias ("Depth Bias (mm)", Float) = 0
        [Sub(Outline)] _OutlineZBiasMask ("Z 偏移遮罩 R", 2D) = "white" {}
        [SubEnum(Outline, UV0,0,UV1,1,UV2,2,UV3,3)] _OutlineUV ("描边贴图 UV", Float) = 0
        [Sub(Outline)] _OutlineLighting ("启用照明", Range(0,1)) = 1
        [Sub(Outline)] _OutlineShadow ("Surface Shadow", Range(0,1)) = 0
        [SubEnum(Outline, UnityEngine.Rendering.CullMode)] _OutlineCull ("描边剔除", Float) = 1
        [SubToggle(Outline, _)] _OutlineZWrite ("描边写深度", Float) = 1
        [SubEnum(Outline, UnityEngine.Rendering.CompareFunction)] _OutlineZTest ("描边深度测试", Float) = 4

        [Main(Ho, _, off, off)] _GUI_Ho ("Ho Integration", Float) = 1
        [Sub(Ho)] _HoSemanticWeight ("语义权重（0~1）", Range(0,1)) = 1
        [SubToggle(Ho, _)] _HoSemanticMaskOn ("使用语义遮罩", Float) = 0
        [Tex(Ho)] [NoScaleOffset] _HoSemanticWeightTex ("语义遮罩（R 通道，UV0）", 2D) = "white" {}

        [Main(Stencil, _, off, off)] _GUI_Stencil ("Stencil", Float) = 1
        [Advanced(Surface Stencil)] [BitMask(Stencil)] _StencilRef ("Ref", Float) = 0
        [Advanced(Surface Stencil)] [BitMask(Stencil)] _StencilReadMask ("Read Mask", Float) = 255
        [Advanced(Surface Stencil)] [BitMask(Stencil)] _StencilWriteMask ("Write Mask", Float) = 255
        [Advanced(Surface Stencil)] [SubEnum(Stencil, UnityEngine.Rendering.CompareFunction)] _StencilComp ("Comp", Float) = 8
        [Advanced(Surface Stencil)] [SubEnum(Stencil, UnityEngine.Rendering.StencilOp)] _StencilPass ("Pass", Float) = 0
        [Advanced(Surface Stencil)] [SubEnum(Stencil, UnityEngine.Rendering.StencilOp)] _StencilFail ("Fail", Float) = 0
        [Advanced(Surface Stencil)] [SubEnum(Stencil, UnityEngine.Rendering.StencilOp)] _StencilZFail ("Z Fail", Float) = 0
        [Advanced(Outline Stencil)] [BitMask(Stencil)] _OutlineStencilRef ("Ref", Float) = 0
        [Advanced(Outline Stencil)] [BitMask(Stencil)] _OutlineStencilReadMask ("Read Mask", Float) = 255
        [Advanced(Outline Stencil)] [BitMask(Stencil)] _OutlineStencilWriteMask ("Write Mask", Float) = 255
        [Advanced(Outline Stencil)] [SubEnum(Stencil, UnityEngine.Rendering.CompareFunction)] _OutlineStencilComp ("Comp", Float) = 8
        [Advanced(Outline Stencil)] [SubEnum(Stencil, UnityEngine.Rendering.StencilOp)] _OutlineStencilPass ("Pass", Float) = 0
        [Advanced(Outline Stencil)] [SubEnum(Stencil, UnityEngine.Rendering.StencilOp)] _OutlineStencilFail ("Fail", Float) = 0
        [Advanced(Outline Stencil)] [SubEnum(Stencil, UnityEngine.Rendering.StencilOp)] _OutlineStencilZFail ("Z Fail", Float) = 0
        [Button(Stencil)] _GUI_StencilPresets ("Inner@C#:HoShader.EffectURP.Editor.EffectShaderGUI.StencilPreset(Inner)@Outer@C#:HoShader.EffectURP.Editor.EffectShaderGUI.StencilPreset(Outer)@Reset@C#:HoShader.EffectURP.Editor.EffectShaderGUI.StencilPreset(Reset)", Float) = 0

        [Main(Rendering, _, off, off)] _GUI_Rendering ("Rendering", Float) = 1
        [SubToggle(Rendering, _)] _ShadowClip ("透明模式裁切投影", Float) = 1
        [SubEnum(Rendering, UnityEngine.Rendering.CullMode)] _ShadowCull ("Shadow Cull", Float) = 2
        [SubEnum(Rendering, UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1
        [SubEnum(Rendering, UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 0
        [SubEnum(Rendering, UnityEngine.Rendering.BlendOp)] _BlendOp ("Blend Op", Float) = 0
        [SubToggle(Rendering, _)] _ZWrite ("ZWrite", Float) = 1
        [SubEnum(Rendering, UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
        [Sub(Rendering)] _OffsetFactor ("Offset Factor", Float) = 0
        [Sub(Rendering)] _OffsetUnits ("Offset Units", Float) = 0
        [SubIntRange(Rendering)] _ColorMask ("Color Mask", Range(0,15)) = 15
        [SubToggle(Rendering, _)] _AlphaToMask ("Alpha To Mask", Float) = 0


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
            #pragma shader_feature_local_fragment _ _EFFECT_SCREEN_SHADOW_SURFACE
            #define EFFECT_FORWARD_VIEW_UV_OFFSET 1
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
            Name "MotionVectors"
            Tags { "LightMode"="MotionVectors" }
            Cull [_Cull]
            ZWrite On
            ZTest [_ZTest]
            Offset [_OffsetFactor], [_OffsetUnits]
            ColorMask RG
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
            #define EFFECT_MOTION 1
            #pragma vertex EffectDepthVert
            #pragma fragment EffectMotionFrag
            #include "effect_motion.hlsl"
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
            Name "HoGeometryCoverage"
            Tags { "LightMode"="HoGeometryCoverage" }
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
            Name "HoGeometrySurfaceUnified"
            Tags { "LightMode"="HoGeometrySurfaceUnified" }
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
            #pragma target 4.5
            #pragma vertex EffectVert
            #pragma fragment EffectSurfaceBufferFrag
            #define HO_GEOMETRY_SURFACE_UNIFIED 1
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
