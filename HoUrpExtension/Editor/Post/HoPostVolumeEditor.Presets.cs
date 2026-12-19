using System;
using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private const float LayerPresetButtonSize = 18.0f;
        private const string LayerPresetIconName = "icon_Settings_v1";
        private static GUIContent layerPresetIconContent;

        private void DrawLayerPresetButton(Rect rect, SerializedProperty element)
        {
            if (element == null)
            {
                return;
            }

            GUIContent content = GetLayerPresetIconContent();
            Texture icon = content.image;
            if (icon != null)
            {
                GUI.DrawTexture(rect, icon, ScaleMode.ScaleToFit, true);
            }
            else
            {
                EditorGUI.LabelField(rect, content);
            }

            GUI.Label(rect, new GUIContent(string.Empty, content.tooltip), GUIStyle.none);
            EditorGUIUtility.AddCursorRect(rect, MouseCursor.Link);
            if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && rect.Contains(Event.current.mousePosition))
            {
                ShowLayerPresetMenu(element);
                Event.current.Use();
            }
        }

        private static GUIContent GetLayerPresetIconContent()
        {
            if (layerPresetIconContent != null)
            {
                return layerPresetIconContent;
            }

            Texture2D icon = EffectBrowserView.LoadIcon(LayerPresetIconName);
            layerPresetIconContent = icon != null
                ? new GUIContent(icon, "预设")
                : new GUIContent("P", "预设");
            return layerPresetIconContent;
        }

        private void ShowLayerPresetMenu(SerializedProperty element)
        {
            HoPostEffect effect = GetEffect(element);
            string propertyPath = element.propertyPath;
            GenericMenu menu = new GenericMenu();
            AddLayerCommands(menu, element);
            menu.AddSeparator(string.Empty);
            if (HoPostCatalog.Get(effect).UsesSceneInputs)
            {
                AddPresetMenuItem(menu, propertyPath, effect, "默认", ApplySceneLayerDefaultPreset);
                AddSceneLayerSpecificPresetMenuItems(menu, propertyPath, effect);
            }
            else
            {
                AddPresetMenuItem(menu, propertyPath, effect, "默认", ApplyColorLayerDefaultPreset);
                AddColorLayerSpecificPresetMenuItems(menu, propertyPath, effect);
            }
            menu.ShowAsContext();
        }

        private void AddPresetMenuItem(
            GenericMenu menu,
            string propertyPath,
            HoPostEffect effect,
            string label,
            Action<SerializedProperty, HoPostEffect> apply)
        {
            menu.AddItem(new GUIContent(label), false, () => ApplyColorLayerPreset(propertyPath, effect, apply));
        }

        private void ApplyColorLayerPreset(
            string propertyPath,
            HoPostEffect effect,
            Action<SerializedProperty, HoPostEffect> apply)
        {
            serializedObject.Update();
            SerializedProperty element = serializedObject.FindProperty(propertyPath);
            if (element == null)
            {
                return;
            }

            bool wasExpanded = element.isExpanded;
            bool wasEnabled = GetBoolValue(element, "enabled", true);
            Undo.RecordObject(serializedObject.targetObject, "应用后处理预设");
            apply(element, effect);
            SetEnum(element, "effect", (int)effect);
            SetBool(element, "enabled", wasEnabled);
            element.isExpanded = wasExpanded;
            serializedObject.ApplyModifiedProperties();
            if (serializedObject.targetObject != null)
            {
                EditorUtility.SetDirty(serializedObject.targetObject);
            }
        }

        private void AddColorLayerSpecificPresetMenuItems(GenericMenu menu, string propertyPath, HoPostEffect effect)
        {
            if (effect == HoPostEffect.Particle)
            {
                AddPresetMenuItem(menu, propertyPath, effect, "缓降飘落羽毛", ApplyColorLayerSoftFeatherParticlePreset);
                AddPresetMenuItem(menu, propertyPath, effect, "透视放射羽毛", ApplyColorLayerRadialFeatherParticlePreset);
                AddPresetMenuItem(menu, propertyPath, effect, "铺满屏落羽毛", ApplyColorLayerFilledFeatherParticlePreset);
                AddPresetMenuItem(menu, propertyPath, effect, "乱流飞散羽毛", ApplyColorLayerChaoticFeatherParticlePreset);
                return;
            }

            switch (effect)
            {
                case HoPostEffect.SharpenBefore:
                case HoPostEffect.SharpenAfter:
                    AddPresetMenuItem(menu, propertyPath, effect, "柔和锐化", ApplyColorLayerSoftSharpenPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "清晰锐化", ApplyColorLayerClearSharpenPreset);
                    break;
                case HoPostEffect.AutoWhiteBalance:
                    AddPresetMenuItem(menu, propertyPath, effect, "暖色校正", ApplyColorLayerWarmWhiteBalancePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "冷色校正", ApplyColorLayerCoolWhiteBalancePreset);
                    break;
                case HoPostEffect.LevelAdjustment:
                    AddPresetMenuItem(menu, propertyPath, effect, "增强对比", ApplyColorLayerContrastLevelPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "柔和褪色", ApplyColorLayerFadeLevelPreset);
                    break;
                case HoPostEffect.ColorGradingCustom:
                    AddColorLayerColorGradingLookMenuItems(menu, propertyPath, effect);
                    break;
                case HoPostEffect.Gradient:
                    AddPresetMenuItem(menu, propertyPath, effect, "顶光", ApplyColorLayerTopLightGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "底光", ApplyColorLayerBottomLightGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "黄昏", ApplyColorLayerDuskGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "黄昏夜晚", ApplyColorLayerDuskNightGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "冷月夜", ApplyColorLayerMoonNightGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "压暗圆形", ApplyColorLayerRadialShadeGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "暖色叠光", ApplyColorLayerWarmOverlayGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "天空 ND", ApplyColorLayerSkyNdGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "反向渐变", ApplyColorLayerReverseGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "旋转椭圆", ApplyColorLayerRotatedEllipseGradientPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "锥形扫光", ApplyColorLayerConicSweepGradientPreset);
                    break;
                case HoPostEffect.Glow:
                    AddPresetMenuItem(menu, propertyPath, effect, "柔和发光", ApplyColorLayerSoftGlowPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "强发光", ApplyColorLayerStrongGlowPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "星芒", ApplyColorLayerStarGlowPreset);
                    break;
                case HoPostEffect.CenterColorCorrection:
                    AddPresetMenuItem(menu, propertyPath, effect, "中心提亮", ApplyColorLayerCenterBrightPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "中心降饱和", ApplyColorLayerCenterDesaturatePreset);
                    break;
                case HoPostEffect.Kuwahara:
                    AddPresetMenuItem(menu, propertyPath, effect, "柔和绘画", ApplyColorLayerSoftKuwaharaPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "线稿强化", ApplyColorLayerLineKuwaharaPreset);
                    break;
                case HoPostEffect.Weather:
                    AddPresetMenuItem(menu, propertyPath, effect, "雨", ApplyColorLayerRainWeatherPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "雪", ApplyColorLayerSnowWeatherPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "烟雾", ApplyColorLayerSmokeWeatherPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "灰尘", ApplyColorLayerDustWeatherPreset);
                    break;
                case HoPostEffect.Particle:
                    AddPresetMenuItem(menu, propertyPath, effect, "缓降羽毛", ApplyColorLayerSoftFeatherParticlePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "透视放射羽毛", ApplyColorLayerRadialFeatherParticlePreset);
                    break;
                case HoPostEffect.GlitchArt:
                    AddPresetMenuItem(menu, propertyPath, effect, "赛博慢抖", ApplyColorLayerCyberGlitchArtPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "轻微故障", ApplyColorLayerSoftGlitchArtPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "强烈故障", ApplyColorLayerStrongGlitchArtPreset);
                    break;
                case HoPostEffect.PrismFracture:
                    AddPresetMenuItem(menu, propertyPath, effect, "柔和棱镜", ApplyColorLayerSoftPrismFracturePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "中心碎裂", ApplyColorLayerCenterPrismFracturePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "强彩虹折射", ApplyColorLayerRainbowPrismFracturePreset);
                    break;
                case HoPostEffect.Glass:
                    AddPresetMenuItem(menu, propertyPath, effect, "圆角毛玻璃", ApplyColorLayerRoundedGlassPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "折射多边形", ApplyColorLayerPolygonGlassPreset);
                    break;
                case HoPostEffect.GradientMap:
                    AddColorLayerGradientMapLookMenuItems(menu, propertyPath, effect);
                    break;
                case HoPostEffect.Halftone:
                    AddColorLayerHalftoneLookMenuItems(menu, propertyPath, effect);
                    break;
                case HoPostEffect.SpeedLines:
                    AddPresetMenuItem(menu, propertyPath, effect, "白色光晕", ApplyColorLayerWhiteSpeedLinesPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "黑色漫画", ApplyColorLayerBlackMangaSpeedLinesPreset);
                    break;
                case HoPostEffect.SkyGodRays:
                    AddPresetMenuItem(menu, propertyPath, effect, "右上天光", ApplyColorLayerLeftSkyGodRaysPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "彩边神光", ApplyColorLayerChromaticSkyGodRaysPreset);
                    break;
                case HoPostEffect.FilmBreathGateWeave:
                    AddPresetMenuItem(menu, propertyPath, effect, "60年代单色", ApplyColorLayerFilm60Preset);
                    AddPresetMenuItem(menu, propertyPath, effect, "80年代彩色", ApplyColorLayerFilm80Preset);
                    break;
                case HoPostEffect.VHS:
                    AddPresetMenuItem(menu, propertyPath, effect, "轻微 VHS", ApplyColorLayerSoftVhsPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "强烈 VHS", ApplyColorLayerStrongVhsPreset);
                    break;
                case HoPostEffect.Tube:
                    AddPresetMenuItem(menu, propertyPath, effect, "70年代电视", ApplyColorLayerTube70Preset);
                    AddPresetMenuItem(menu, propertyPath, effect, "90年代电视", ApplyColorLayerTube90Preset);
                    break;
                case HoPostEffect.CRTEffects:
                    AddPresetMenuItem(menu, propertyPath, effect, "RGB 扫描线", ApplyColorLayerRgbCrtPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "线条扫描线", ApplyColorLayerLineCrtPreset);
                    break;
                case HoPostEffect.DitheringCustom:
                    AddPresetMenuItem(menu, propertyPath, effect, "复古单色", ApplyColorLayerMonoDitherPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "低色彩", ApplyColorLayerColorDitherPreset);
                    break;
                case HoPostEffect.BlueNoise:
                    AddPresetMenuItem(menu, propertyPath, effect, "细密色块", ApplyColorLayerFineBlueNoisePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "大块马赛克", ApplyColorLayerBlueNoiseDitherPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "彩窗边线", ApplyColorLayerBlueNoiseStipplePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "海报色块", ApplyColorLayerBlueNoiseEdgePreset);
                    break;
                case HoPostEffect.IrisBlur:
                    AddPresetMenuItem(menu, propertyPath, effect, "轻光圈模糊", ApplyColorLayerSoftIrisBlurPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "强光圈模糊", ApplyColorLayerStrongIrisBlurPreset);
                    break;
                case HoPostEffect.RGBBlurV2:
                    AddPresetMenuItem(menu, propertyPath, effect, "轻通道模糊", ApplyColorLayerSoftRgbBlurPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "蓝红拖影", ApplyColorLayerChromaticRgbBlurPreset);
                    break;
                case HoPostEffect.RGBSplit:
                    AddPresetMenuItem(menu, propertyPath, effect, "斜向分离", ApplyColorLayerDiagonalRgbSplitPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "径向色差", ApplyColorLayerRadialRgbSplitPreset);
                    break;
                case HoPostEffect.RGBChannelSeparator:
                    AddPresetMenuItem(menu, propertyPath, effect, "红通道", ApplyColorLayerRedChannelPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "蓝通道", ApplyColorLayerBlueChannelPreset);
                    break;
                case HoPostEffect.LensFlare:
                    AddPresetMenuItem(menu, propertyPath, effect, "明亮太阳", ApplyColorLayerBrightSunLensFlarePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "电影横光", ApplyColorLayerCinematicLensFlarePreset);
                    break;
                case HoPostEffect.GrainCustom:
                    AddPresetMenuItem(menu, propertyPath, effect, "细颗粒", ApplyColorLayerFineGrainPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "粗颗粒", ApplyColorLayerCoarseGrainPreset);
                    break;
                case HoPostEffect.VignetteCustom:
                    AddPresetMenuItem(menu, propertyPath, effect, "轻暗角", ApplyColorLayerSoftVignettePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "重暗角", ApplyColorLayerStrongVignettePreset);
                    break;
                case HoPostEffect.Pixelize:
                    AddPresetMenuItem(menu, propertyPath, effect, "轻像素化", ApplyColorLayerSoftPixelizePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "粗像素化", ApplyColorLayerCoarsePixelizePreset);
                    break;
                case HoPostEffect.ChangeFrameRate:
                    AddPresetMenuItem(menu, propertyPath, effect, "12 FPS", ApplyColorLayer12FpsPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "24 FPS", ApplyColorLayer24FpsPreset);
                    break;
                case HoPostEffect.Distortion:
                    AddPresetMenuItem(menu, propertyPath, effect, "热浪", ApplyColorLayerHeatDistortionPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "湍流", ApplyColorLayerTurbulenceDistortionPreset);
                    break;
                case HoPostEffect.Fisheye:
                    AddPresetMenuItem(menu, propertyPath, effect, "轻镜头", ApplyColorLayerSoftFisheyePreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "圆形鱼眼", ApplyColorLayerCircularFisheyePreset);
                    break;
                case HoPostEffect.ToonMap:
                    AddPresetMenuItem(menu, propertyPath, effect, "Neutral", ApplyColorLayerNeutralToonMapPreset);
                    AddPresetMenuItem(menu, propertyPath, effect, "ACES", ApplyColorLayerAcesToonMapPreset);
                    break;
            }
        }

        private static void ApplyColorLayerDefaultPreset(SerializedProperty element, HoPostEffect effect)
        {
            ResetLayerDefaults(element);
            SetEnum(element, "effect", (int)effect);
            ResetEffectDefaults(element, effect);
        }

        private static void ApplyColorLayerSoftSharpenPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.35f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerClearSharpenPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.7f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerWarmWhiteBalancePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(18.0f, 4.0f, 1.0f, 0.0f));
        }

        private static void ApplyColorLayerCoolWhiteBalancePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(-18.0f, -3.0f, 1.0f, 0.0f));
        }

        private static void ApplyColorLayerContrastLevelPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.08f, 0.92f, 1.0f, 0.0f));
            SetVector4(element, "parameters1", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(1.0f, 0.0f, 0.0f, LevelAdjustmentInitMarker));
        }

        private static void ApplyColorLayerFadeLevelPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.0f, 1.0f, 1.12f, 0.08f));
            SetVector4(element, "parameters1", new Vector4(0.9f, 0.0f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(1.0f, 0.0f, 0.0f, LevelAdjustmentInitMarker));
        }

        private static void ApplyColorLayerTopLightGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.SoftLight);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(1.0f, 1.0f, 5.0f, 0.45f));
            SetVector4(element, "parameters1", new Vector4(0.0f, 0.0f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.04f, 0.05f, 0.07f, 1.0f));
        }

        private static void ApplyColorLayerBottomLightGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.SoftLight);
            SetColor(element, "color", new Color(1.0f, 0.86f, 0.62f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(1.0f, 1.0f, 5.0f, 0.42f));
            SetVector4(element, "parameters1", new Vector4(0.0f, 0.0f, 180.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.03f, 0.04f, 0.06f, 1.0f));
        }

        private static void ApplyColorLayerDuskGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.SoftLight);
            SetColor(element, "color", new Color(1.0f, 0.58f, 0.25f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(1.0f, 1.25f, 6.0f, 0.52f));
            SetVector4(element, "parameters1", new Vector4(0.0f, -0.12f, 180.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.10f, 0.16f, 0.34f, 1.0f));
        }

        private static void ApplyColorLayerDuskNightGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.SoftLight);
            SetColor(element, "color", new Color(0.95f, 0.42f, 0.18f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(1.0f, 1.18f, 6.5f, 0.58f));
            SetVector4(element, "parameters1", new Vector4(0.0f, -0.18f, 180.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.015f, 0.025f, 0.09f, 1.0f));
        }

        private static void ApplyColorLayerMoonNightGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.SoftLight);
            SetColor(element, "color", new Color(0.70f, 0.82f, 1.0f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(1.0f, 1.05f, 5.5f, 0.45f));
            SetVector4(element, "parameters1", new Vector4(0.0f, 0.04f, -20.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.01f, 0.015f, 0.05f, 1.0f));
        }

        private static void ApplyColorLayerRadialShadeGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Multiply);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(2.0f, 1.2f, 4.0f, 0.45f));
            SetVector4(element, "parameters3", new Vector4(0.0f, 0.0f, 0.0f, 1.0f));
        }

        private static void ApplyColorLayerWarmOverlayGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.SoftLight);
            SetColor(element, "color", new Color(1.0f, 0.72f, 0.42f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(1.0f, 1.1f, 4.0f, 0.35f));
            SetVector4(element, "parameters1", new Vector4(0.0f, -0.15f, -35.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.14f, 0.23f, 0.5f, 1.0f));
        }

        private static void ApplyColorLayerSkyNdGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            // Two-point linear, smooth falloff, multiply: the classic graduated-ND move.
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Multiply);
            SetColor(element, "color", new Color(0.58f, 0.68f, 0.86f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(4.0f, 1.0f, 5.0f, 0.85f));
            SetVector4(element, "parameters1", new Vector4(0.0f, -0.05f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(1.0f, 1.0f, 1.0f, 1.0f));
            SetVector4(element, "parameters4", new Vector4(0.0f, 0.55f, 1.0f, 0.0f));
            SetVector4(element, "parameters5", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerReverseGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            // Mirrored two-point linear = reverse grad: the density sits in a band between A and B.
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Multiply);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(4.0f, 1.0f, 5.0f, 0.75f));
            SetVector4(element, "parameters1", new Vector4(0.0f, -0.05f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.55f, 0.62f, 0.78f, 1.0f));
            SetVector4(element, "parameters4", new Vector4(0.0f, 0.4f, 1.0f, 1.0f));
            SetVector4(element, "parameters5", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerRotatedEllipseGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            // Two-point ellipse: the ellipse's major axis points at B, so rotating the shape is
            // just moving B (no rotation slider needed).
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.Multiply);
            SetColor(element, "color", new Color(0.45f, 0.5f, 0.62f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(6.0f, 1.0f, 5.0f, 0.8f));
            SetVector4(element, "parameters1", new Vector4(0.0f, -0.05f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(1.0f, 1.0f, 1.0f, 1.0f));
            SetVector4(element, "parameters4", new Vector4(0.3f, 0.2f, 1.0f, 0.0f));
            SetVector4(element, "parameters5", new Vector4(2.4f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerConicSweepGradientPreset(SerializedProperty element, HoPostEffect effect)
        {
            // Conical two-point: B sets the direction the sweep starts from, mirror makes it
            // symmetric so the seam reads as the brightest line instead of a hard cut.
            ApplyColorLayerDefaultPreset(element, effect);
            SetEnum(element, "blendMode", (int)HoPostBlendMode.SoftLight);
            SetColor(element, "color", new Color(1.0f, 0.92f, 0.78f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(7.0f, 1.0f, 5.0f, 0.5f));
            SetVector4(element, "parameters1", Vector4.zero);
            SetVector4(element, "parameters3", new Vector4(0.5f, 0.5f, 0.5f, 1.0f));
            SetVector4(element, "parameters4", new Vector4(0.5f, 0.0f, 1.0f, 1.0f));
            SetVector4(element, "parameters5", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerSoftGlowPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(1.2f, 0.12f, 2.0f, 0.0f));
            SetVector4(element, "parameters1", new Vector4(0.18f, 0.0f, 0.0f, 0.75f));
        }

        private static void ApplyColorLayerStrongGlowPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(1.0f, 0.18f, 3.0f, 0.0f));
            SetVector4(element, "parameters1", new Vector4(0.45f, 0.02f, 0.0f, 0.9f));
        }

        private static void ApplyColorLayerStarGlowPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerStrongGlowPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(1.1f, 0.12f, 2.6f, 2.0f));
            SetVector4(element, "parameters1", new Vector4(0.35f, 0.0f, 0.0f, 0.85f));
            SetVector4(element, "parameters2", new Vector4(4.0f, 45.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerCenterBrightPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.12f, 0.16f, 0.08f, 0.0f));
            SetVector4(element, "parameters1", new Vector4(0.55f, 0.45f, 0.0f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(0.85f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerCenterDesaturatePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(-0.45f, 0.02f, 0.12f, 0.0f));
            SetVector4(element, "parameters1", new Vector4(0.6f, 0.55f, 0.0f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(0.75f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerSoftKuwaharaPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(2.0f, 1.0f, 0.0f, 0.12f));
            SetVector4(element, "parameters1", new Vector4(0.12f, 0.02f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerLineKuwaharaPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(4.0f, 2.0f, 10.0f, 0.08f));
            SetVector4(element, "parameters1", new Vector4(0.65f, 0.04f, 0.0f, 0.0f));
            SetColor(element, "color", Color.black);
        }

        private static void ApplyColorLayerRainWeatherPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerWeatherPreset(element, effect, 0, Color.white, new Vector4(1.4f, 1.2f, 0.9f, 0.35f), new Vector4(1.2f, 1.2f, 0.8f, 0.9f));
        }

        private static void ApplyColorLayerSnowWeatherPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerWeatherPreset(element, effect, 1, Color.white, new Vector4(0.55f, 1.15f, 1.25f, 0.55f), new Vector4(1.25f, 1.0f, 0.9f, 0.6f));
        }

        private static void ApplyColorLayerSmokeWeatherPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerWeatherPreset(element, effect, 2, new Color(0.72f, 0.72f, 0.72f, 1.0f), new Vector4(0.35f, 0.8f, 1.6f, 0.8f), new Vector4(1.5f, 0.7f, 0.6f, 1.3f));
        }

        private static void ApplyColorLayerDustWeatherPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerWeatherPreset(element, effect, 3, Color.black, new Vector4(1.54f, 2.88f, 2.0f, 0.8f), new Vector4(1.05f, 2.0f, 2.0f, 0.55f));
            SetVector4(element, "parameters0", new Vector4(3.0f, 1.0f, 1.0f, 0.85f));
            SetVector4(element, "parameters1", new Vector4(0.45f, 0.30f, 1.0f, 0.0f));
        }

        private static void ApplyColorLayerSoftGlitchArtPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.08f, 0.18f, 0.10f, 0.05f));
            SetVector4(element, "parameters1", new Vector4(0.24f, 0.90f, 0.02f, 6.0f));
        }

        private static void ApplyColorLayerCyberGlitchArtPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.18f, 0.34f, 0.24f, 0.12f));
            SetVector4(element, "parameters1", new Vector4(0.42f, 1.10f, 0.04f, 7.0f));
        }

        private static void ApplyColorLayerStrongGlitchArtPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.32f, 0.55f, 0.42f, 0.22f));
            SetVector4(element, "parameters1", new Vector4(0.62f, 1.35f, 0.08f, 9.0f));
        }

        private static void ApplyColorLayerSoftPrismFracturePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.36f, 0.18f));
            SetVector4(element, "parameters1", new Vector4(0.30f, 0.46f, 10.0f, -8.0f));
            SetVector4(element, "parameters2", new Vector4(0.22f, 1.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerCenterPrismFracturePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.42f, 0.12f));
            SetVector4(element, "parameters1", new Vector4(0.58f, 0.74f, 15.0f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(0.38f, 1.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerRainbowPrismFracturePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.48f, 0.10f));
            SetVector4(element, "parameters1", new Vector4(0.78f, 1.0f, 20.0f, 14.0f));
            SetVector4(element, "parameters2", new Vector4(0.52f, 4.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerWhiteSpeedLinesPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.30f, 0.76f));
            SetVector4(element, "parameters1", new Vector4(74.0f, 0.22f, 0.68f, 0.18f));
            SetVector4(element, "parameters2", new Vector4(1.4f, 0.0f, 0.12f, 2.0f));
            SetVector4(element, "parameters3", new Vector4(0.35f, 0.10f, 8.0f, 0.12f));
        }

        private static void ApplyColorLayerBlackMangaSpeedLinesPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.black);
            SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.34f, 0.92f));
            SetVector4(element, "parameters1", new Vector4(112.0f, 0.24f, 0.86f, 0.04f));
            SetVector4(element, "parameters2", new Vector4(1.8f, 0.0f, 0.10f, 11.0f));
            SetVector4(element, "parameters3", new Vector4(0.72f, 0.0f, 7.0f, 0.10f));
        }

        private static void ApplyColorLayerLeftSkyGodRaysPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(1.22f, 0.99f, 181.0f, 1.08f));
            SetVector4(element, "parameters1", new Vector4(130.0f, 85.0f, 234.0f, -53.0f));
            SetVector4(element, "parameters2", new Vector4(1.04f, 146.0f, 3.0f, 3.0f));
            SetVector4(element, "parameters3", new Vector4(32.0f, 0.36f, 0.0f, 0.21f));
        }

        private static void ApplyColorLayerChromaticSkyGodRaysPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(1.22f, 0.99f, 185.0f, 1.14f));
            SetVector4(element, "parameters1", new Vector4(124.0f, 80.0f, 250.0f, -58.0f));
            SetVector4(element, "parameters2", new Vector4(1.28f, 158.0f, 3.0f, 13.0f));
            SetVector4(element, "parameters3", new Vector4(34.0f, 0.34f, 0.0f, 0.28f));
        }

        private static void ApplyColorLayerWeatherPreset(SerializedProperty element, HoPostEffect effect, int particle, Color color, Vector4 particleParams, Vector4 variationParams)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", color);
            SetVector4(element, "parameters0", new Vector4(particle, 1.0f, 1.0f, 0.85f));
            SetVector4(element, "parameters1", new Vector4(0.9f, 0.35f, 1.0f, particle == 0 ? 1.0f : 2.0f));
            SetVector4(element, "parameters2", particleParams);
            SetVector4(element, "parameters3", variationParams);
        }

        private static void ApplyColorLayerRoundedGlassPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(0.82f, 0.92f, 1.0f, 1.0f));
            SetVector4(element, "parameters1", new Vector4(0.0f, 1.0f, 0.08f, 6.0f));
            SetVector4(element, "parameters2", new Vector4(8.0f, 2.0f, 4.0f, 2.0f));
            SetVector4(element, "parameters3", new Vector4(0.0f, 2.0f, 0.32f, 0.92f));
        }

        private static void ApplyColorLayerPolygonGlassPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(0.72f, 0.88f, 1.0f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(0.5f, 0.5f, 0.46f, 0.46f));
            SetVector4(element, "parameters1", new Vector4(30.0f, 2.0f, 0.0f, 6.0f));
            SetVector4(element, "parameters2", new Vector4(5.0f, 1.0f, 6.0f, 2.0f));
            SetVector4(element, "parameters3", new Vector4(1.0f, 7.0f, 0.48f, 1.0f));
        }

        private static void ApplyColorLayerSoftFeatherParticlePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(0.88f, 0.88f, 0.78f, 13.0f));
            SetVector4(element, "parameters1", new Vector4(0.0f, -92.0f, 0.14f, 0.78f));
            SetVector4(element, "parameters2", new Vector4(0.50f, 0.58f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.72f, 0.92f, 0.32f, 1.25f));
            SetVector4(element, "parameters4", new Vector4(0.16f, 0.0f, 0.55f, 0.36f));
            SetVector4(element, "parameters5", new Vector4(0.0f, 1.0f, 1.0f, 0.20f));
            SetVector4(element, "parameters6", new Vector4(0.12f, 2.3f, 0.55f, 2.0f));
            SetVector4(element, "parameters7", new Vector4(1.15f, 1.45f, 0.72f, 1.10f));
            SetVector4(element, "parameters8", new Vector4(2.0f, 0.0f, 1.0f, 3.0f));
            SetVector4(element, "parameters9", new Vector4(0.0f, -90.0f, 0.0f, 0.75f));
        }

        private static void ApplyColorLayerRadialFeatherParticlePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(0.82f, 0.82f, 0.72f, 16.0f));
            SetVector4(element, "parameters1", new Vector4(1.0f, -90.0f, 0.18f, 0.95f));
            SetVector4(element, "parameters2", new Vector4(0.50f, 0.48f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.62f, 1.08f, 0.48f, 1.55f));
            SetVector4(element, "parameters4", new Vector4(0.15f, 0.0f, 0.65f, 0.55f));
            SetVector4(element, "parameters5", new Vector4(0.0f, 0.95f, 1.08f, 0.28f));
            SetVector4(element, "parameters6", new Vector4(0.18f, 2.8f, 0.92f, 2.0f));
            SetVector4(element, "parameters7", new Vector4(1.45f, 1.85f, 0.92f, 1.35f));
            SetVector4(element, "parameters8", new Vector4(2.0f, 0.0f, 1.0f, 3.0f));
            SetVector4(element, "parameters9", new Vector4(1.0f, -90.0f, 0.0f, 0.75f));
        }

        private static void ApplyColorLayerFilledFeatherParticlePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(1.0f, 0.82f, 0.18f, 28.0f));
            SetVector4(element, "parameters1", new Vector4(0.0f, -90.0f, 0.18f, 0.52f));
            SetVector4(element, "parameters2", new Vector4(0.50f, 0.56f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.10f, 0.65f, 0.10f, 0.12f));
            SetVector4(element, "parameters4", new Vector4(0.12f, 0.0f, 0.22f, 0.12f));
            SetVector4(element, "parameters5", new Vector4(0.0f, 1.0f, 1.0f, 0.05f));
            SetVector4(element, "parameters6", new Vector4(0.03f, 2.0f, 0.28f, 2.0f));
            SetVector4(element, "parameters7", new Vector4(2.5f, 1.25f, 0.60f, 1.10f));
            SetVector4(element, "parameters8", new Vector4(2.0f, 0.0f, 1.0f, 3.0f));
            SetVector4(element, "parameters9", new Vector4(0.0f, -90.0f, 0.12f, 0.98f));
        }

        private static void ApplyColorLayerChaoticFeatherParticlePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.white);
            SetVector4(element, "parameters0", new Vector4(0.82f, 0.84f, 0.34f, 24.0f));
            SetVector4(element, "parameters1", new Vector4(0.0f, -88.0f, 0.22f, 0.92f));
            SetVector4(element, "parameters2", new Vector4(0.50f, 0.50f, 0.0f, 0.0f));
            SetVector4(element, "parameters3", new Vector4(0.58f, 1.85f, 0.95f, 1.20f));
            SetVector4(element, "parameters4", new Vector4(0.14f, 14.0f, 0.68f, 0.58f));
            SetVector4(element, "parameters5", new Vector4(0.70f, 1.15f, 0.92f, 0.62f));
            SetVector4(element, "parameters6", new Vector4(0.24f, 3.8f, 0.85f, 3.0f));
            SetVector4(element, "parameters7", new Vector4(2.25f, 1.55f, 1.10f, 1.55f));
            SetVector4(element, "parameters8", new Vector4(2.0f, 0.0f, 0.95f, 3.0f));
            SetVector4(element, "parameters9", new Vector4(1.0f, -90.0f, 0.18f, 0.86f));
        }

        private static void ApplyColorLayerFilm60Preset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.0f, 0.0f, 1.0f, 0.15f));
            SetVector4(element, "parameters1", new Vector4(0.28f, 1.35f, 1.1f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(0.0f, 0.0f, 0.0f, FilmInitMarker));
            SetObjectReference(element, "texture", LoadFilmLutTexture(0, 0));
        }

        private static void ApplyColorLayerFilm80Preset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(2.0f, 1.0f, 0.85f, 0.25f));
            SetVector4(element, "parameters1", new Vector4(0.22f, 1.0f, 0.65f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(0.0f, 0.0f, 0.0f, FilmInitMarker));
            SetObjectReference(element, "texture", LoadFilmLutTexture(2, 1));
        }

        private static void ApplyColorLayerSoftVhsPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadDefaultVhsEdgeNoiseTexture());
            SetVector4(element, "parameters0", new Vector4(0.0f, 0.2f, 0.25f, 1.0f));
            SetVector4(element, "parameters1", new Vector4(0.8f, 0.0f, 0.0f, 1.0f));
        }

        private static void ApplyColorLayerStrongVhsPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadDefaultVhsEdgeNoiseTexture());
            SetVector4(element, "parameters0", new Vector4(2.0f, 0.8f, 0.55f, 1.0f));
            SetVector4(element, "parameters1", new Vector4(0.35f, 0.0f, 0.0f, 1.0f));
        }

        private static void ApplyColorLayerTube70Preset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadTubeLutTexture(1));
            SetVector4(element, "parameters0", new Vector4(1.0f, 0.2f, 0.8f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(0.0f, 0.0f, 0.0f, TubeInitMarker));
        }

        private static void ApplyColorLayerTube90Preset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadTubeLutTexture(3));
            SetVector4(element, "parameters0", new Vector4(3.0f, 0.35f, 1.1f, 1.0f));
            SetVector4(element, "parameters2", new Vector4(0.0f, 0.0f, 0.0f, TubeInitMarker));
        }

        private static void ApplyColorLayerRgbCrtPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadCrtEffectsTexture(0));
            SetVector4(element, "parameters0", new Vector4(0.0f, 0.85f, 3.0f, 0.0f));
        }

        private static void ApplyColorLayerLineCrtPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadCrtEffectsTexture(3));
            SetVector4(element, "parameters0", new Vector4(3.0f, 0.65f, 1.5f, 0.0f));
        }

        private static void ApplyColorLayerMonoDitherPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadDitheringTexture(2));
            SetVector4(element, "parameters0", new Vector4(0.0f, 0.55f, 2.0f, 1.0f));
            SetVector4(element, "parameters1", new Vector4(4.0f, 32.0f, 32.0f, 32.0f));
        }

        private static void ApplyColorLayerColorDitherPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadDitheringTexture(1));
            SetVector4(element, "parameters0", new Vector4(1.0f, 0.45f, 1.0f, 0.0f));
            SetVector4(element, "parameters1", new Vector4(4.0f, 8.0f, 8.0f, 8.0f));
            SetVector4(element, "parameters2", new Vector4(0.65f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerSoftIrisBlurPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters1", new Vector4(1.5f, 2.0f, 3.0f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(0.5f, 0.5f, 0.78f, 0.18f));
        }

        private static void ApplyColorLayerStrongIrisBlurPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters1", new Vector4(5.0f, 2.0f, 3.0f, 0.0f));
            SetVector4(element, "parameters2", new Vector4(0.5f, 0.5f, 0.45f, 0.25f));
        }

        private static void ApplyColorLayerSoftRgbBlurPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.12f, 0.12f, 0.12f, 0.0f));
        }

        private static void ApplyColorLayerChromaticRgbBlurPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.28f, 0.05f, 0.35f, 0.0f));
        }

        private static void ApplyColorLayerDiagonalRgbSplitPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.0f, 0.35f, 35.0f, RgbSplitInitMarker));
        }

        private static void ApplyColorLayerRadialRgbSplitPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(1.0f, 0.45f, 0.0f, RgbSplitInitMarker));
        }

        private static void ApplyColorLayerRedChannelPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerBlueChannelPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(3.0f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerBrightSunLensFlarePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(1.0f, 0.86f, 0.55f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(-0.38f, 0.32f, -18.0f, 1.0f));
            SetVector4(element, "parameters1", new Vector4(0.070f, 0.38f, 1.0f, 7.0f));
            SetVector4(element, "parameters2", new Vector4(0.90f, 1.08f, 0.62f, 0.62f));
            SetVector4(element, "parameters3", new Vector4(0.90f, 2.7f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerCinematicLensFlarePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", new Color(0.78f, 0.88f, 1.0f, 1.0f));
            SetVector4(element, "parameters0", new Vector4(-0.55f, 0.18f, 0.0f, 1.35f));
            SetVector4(element, "parameters1", new Vector4(0.040f, 0.24f, 0.65f, 4.0f));
            SetVector4(element, "parameters2", new Vector4(0.55f, 1.20f, 0.38f, 0.85f));
            SetVector4(element, "parameters3", new Vector4(1.65f, 1.9f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerFineGrainPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.28f, 1.2f, 0.8f, 0.0f));
        }

        private static void ApplyColorLayerCoarseGrainPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.68f, 2.8f, 0.95f, 0.0f));
        }

        private static void ApplyColorLayerFineBlueNoisePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.black);
            SetVector4(element, "parameters0", new Vector4(0.0f, 1.0f, 12.0f, 0.78f));
            SetVector4(element, "parameters1", new Vector4(0.30f, 0.45f, 0.10f, 14.0f));
        }

        private static void ApplyColorLayerBlueNoiseDitherPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.black);
            SetVector4(element, "parameters0", new Vector4(1.0f, 1.0f, 28.0f, 0.82f));
            SetVector4(element, "parameters1", new Vector4(0.60f, 0.75f, 0.12f, 10.0f));
        }

        private static void ApplyColorLayerBlueNoiseStipplePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.black);
            SetVector4(element, "parameters0", new Vector4(2.0f, 1.0f, 20.0f, 0.76f));
            SetVector4(element, "parameters1", new Vector4(0.45f, 1.25f, 0.55f, 12.0f));
        }

        private static void ApplyColorLayerBlueNoiseEdgePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetColor(element, "color", Color.black);
            SetVector4(element, "parameters0", new Vector4(3.0f, 1.0f, 22.0f, 0.72f));
            SetVector4(element, "parameters1", new Vector4(0.35f, 0.65f, 0.20f, 8.0f));
        }

        private static void ApplyColorLayerSoftVignettePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.5f, 0.45f, 0.9f, 0.35f));
            SetVector4(element, "parameters1", new Vector4(0.0f, 0.5f, 0.0f, 0.0f)); // 色散默认关：预设观感与旧版一致
        }

        private static void ApplyColorLayerStrongVignettePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.5f, 0.55f, 1.0f, 0.8f));
            SetVector4(element, "parameters1", new Vector4(0.0f, 0.5f, 0.0f, 0.0f)); // 色散默认关：预设观感与旧版一致
        }

        private static void ApplyColorLayerSoftPixelizePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.0f, 1920.0f, 1080.0f, 0.75f));
        }

        private static void ApplyColorLayerCoarsePixelizePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.0f, 1920.0f, 1080.0f, 0.32f));
        }

        private static void ApplyColorLayer12FpsPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(12.0f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayer24FpsPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(24.0f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerHeatDistortionPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadDefaultDistortionTexture());
            SetVector4(element, "parameters0", new Vector4(3.0f, 0.08f, 0.03f, 0.08f));
            SetVector4(element, "parameters1", new Vector4(2.0f, 1.0f, -0.1f, -0.7f));
        }

        private static void ApplyColorLayerTurbulenceDistortionPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetObjectReference(element, "texture", LoadDefaultDistortionTexture());
            SetVector4(element, "parameters0", new Vector4(6.0f, 0.25f, 0.25f, 0.4f));
            SetVector4(element, "parameters1", new Vector4(1.0f, 1.0f, 0.6f, -0.8f));
        }

        private static void ApplyColorLayerSoftFisheyePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.18f, 1.0f, 0.15f, 0.0f));
            SetVector4(element, "parameters1", new Vector4(1.0f, 1.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerCircularFisheyePreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(0.65f, 0.82f, 0.08f, 1.0f));
            SetVector4(element, "parameters1", new Vector4(1.0f, 1.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerNeutralToonMapPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(1.0f, 0.0f, 0.0f, 0.0f));
        }

        private static void ApplyColorLayerAcesToonMapPreset(SerializedProperty element, HoPostEffect effect)
        {
            ApplyColorLayerDefaultPreset(element, effect);
            SetVector4(element, "parameters0", new Vector4(2.0f, 0.0f, 0.0f, 0.0f));
        }

        private static bool GetBoolValue(SerializedProperty element, string name, bool fallback)
        {
            SerializedProperty property = element.FindPropertyRelative(name);
            return property != null && property.propertyType == SerializedPropertyType.Boolean
                ? property.boolValue
                : fallback;
        }
    }
}
