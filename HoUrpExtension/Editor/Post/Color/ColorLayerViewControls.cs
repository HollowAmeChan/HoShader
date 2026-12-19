using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static PostProcessLayerViewControlSession ColorLayerCenterRadiusViewControl =
            new PostProcessLayerViewControlSession("ColorLayer.CenterRadius");

        private static PostProcessLayerViewControlSession ColorLayerDirectionDistanceViewControl =
            new PostProcessLayerViewControlSession("ColorLayer.DirectionDistance");

        private float DrawColorLayerCenterRadiusViewControlButton(Rect rect, float y, SerializedProperty element)
        {
            bool active = IsColorLayerCenterRadiusViewControlActive(element);
            if (GUI.Button(new Rect(rect.x, y, rect.width, LineHeight), active ? "\u505c\u6b62\u6e38\u620f\u89c6\u56fe\u63a7\u5236" : "\u5728\u6e38\u620f\u89c6\u56fe\u4e2d\u8c03\u6574"))
            {
                if (active)
                {
                    ColorLayerCenterRadiusViewControl.Stop();
                }
                else if (serializedObject?.targetObject != null)
                {
                    ColorLayerDirectionDistanceViewControl.Stop();
                    ColorLayerParticleViewControl.Stop();
                    ColorLayerCenterRadiusViewControl.Start(serializedObject.targetObject, element, OnColorLayerCenterRadiusGameViewGUI);
                }
            }

            return y + LineHeight + LineSpacing;
        }

        private float DrawColorLayerDirectionDistanceViewControlButton(Rect rect, float y, SerializedProperty element)
        {
            bool active = IsColorLayerDirectionDistanceViewControlActive(element);
            if (GUI.Button(new Rect(rect.x, y, rect.width, LineHeight), active ? "\u505c\u6b62\u6e38\u620f\u89c6\u56fe\u63a7\u5236" : "\u5728\u6e38\u620f\u89c6\u56fe\u4e2d\u8c03\u6574"))
            {
                if (active)
                {
                    ColorLayerDirectionDistanceViewControl.Stop();
                }
                else if (serializedObject?.targetObject != null)
                {
                    ColorLayerCenterRadiusViewControl.Stop();
                    ColorLayerParticleViewControl.Stop();
                    ColorLayerDirectionDistanceViewControl.Start(serializedObject.targetObject, element, OnColorLayerDirectionDistanceGameViewGUI);
                }
            }

            return y + LineHeight + LineSpacing;
        }

        private bool IsColorLayerCenterRadiusViewControlActive(SerializedProperty element)
        {
            return ColorLayerCenterRadiusViewControl.IsActive(serializedObject?.targetObject, element);
        }

        private bool IsColorLayerDirectionDistanceViewControlActive(SerializedProperty element)
        {
            return ColorLayerDirectionDistanceViewControl.IsActive(serializedObject?.targetObject, element);
        }

        private void DisableColorLayerLayerViewControlsForThisEditor()
        {
            if (serializedObject?.targetObject == null)
            {
                return;
            }

            ColorLayerCenterRadiusViewControl.StopIfOwnedBy(serializedObject.targetObject);
            ColorLayerDirectionDistanceViewControl.StopIfOwnedBy(serializedObject.targetObject);
            ColorLayerParticleViewControl.StopIfOwnedBy(serializedObject.targetObject);
            ColorLayerGlassViewControl.StopIfOwnedBy(serializedObject.targetObject);
        }

        private static void OnColorLayerCenterRadiusGameViewGUI(Rect viewRect, Event evt)
        {
            if (evt.type == EventType.KeyDown && evt.keyCode == KeyCode.Escape)
            {
                ColorLayerCenterRadiusViewControl.Stop();
                evt.Use();
                return;
            }

            if (!ColorLayerCenterRadiusViewControl.TryGetElement(out UnityEngine.Object target, out SerializedObject so, out SerializedProperty element))
            {
                return;
            }

            bool changed = false;
            switch (GetEffect(element))
            {
                case HoPostEffect.VignetteCustom:
                    changed = HandleColorLayerVignetteViewControl(viewRect, evt, target, element);
                    break;
                case HoPostEffect.CenterColorCorrection:
                    changed = HandleColorLayerCenterColorCorrectionViewControl(viewRect, evt, target, element);
                    break;
                case HoPostEffect.IrisBlur:
                    changed = HandleColorLayerIrisBlurViewControl(viewRect, evt, target, element);
                    break;
                case HoPostEffect.PrismFracture:
                    changed = HandleColorLayerPrismFractureViewControl(viewRect, evt, target, element);
                    break;
                default:
                    ColorLayerCenterRadiusViewControl.Stop();
                    return;
            }

            if (changed)
            {
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }

        private static void OnColorLayerDirectionDistanceGameViewGUI(Rect viewRect, Event evt)
        {
            if (evt.type == EventType.KeyDown && evt.keyCode == KeyCode.Escape)
            {
                ColorLayerDirectionDistanceViewControl.Stop();
                evt.Use();
                return;
            }

            if (!ColorLayerDirectionDistanceViewControl.TryGetElement(out UnityEngine.Object target, out SerializedObject so, out SerializedProperty element))
            {
                return;
            }

            bool changed = false;
            switch (GetEffect(element))
            {
                case HoPostEffect.LensFlare:
                    changed = HandleColorLayerLensFlareViewControl(viewRect, evt, target, element);
                    break;
                default:
                    ColorLayerDirectionDistanceViewControl.Stop();
                    return;
            }

            if (changed)
            {
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }

        private static bool HandleColorLayerVignetteViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            EnsureVignetteCustomDefaults(parameters0, element.FindPropertyRelative("parameters1"));
            Vector4 p0 = parameters0.vector4Value;
            Vector2 center = new Vector2(p0.x, p0.y);
            float radius = p0.z;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleCenterRadius(
                viewRect,
                evt,
                target,
                "Adjust ColorLayer Vignette In View",
                ref ColorLayerCenterRadiusViewControl.ActiveHandle,
                ref center,
                ref radius,
                0.0f,
                2.0f,
                "\u6697\u89d2  C \u4e2d\u5fc3  R \u534a\u5f84  Esc \u9000\u51fa");
            if (changed)
            {
                p0.x = center.x;
                p0.y = center.y;
                p0.z = radius;
                parameters0.vector4Value = p0;
            }

            return changed;
        }

        private static bool HandleColorLayerCenterColorCorrectionViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty parameters2 = element.FindPropertyRelative("parameters2");
            EnsureCenterColorCorrectionDefaults(parameters0, parameters1, parameters2);
            Vector4 p1 = parameters1.vector4Value;
            Vector2 center = new Vector2(0.5f + p1.z * 0.5f, 0.5f + p1.w * 0.5f);
            float radius = p1.x;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleCenterRadius(
                viewRect,
                evt,
                target,
                "Adjust ColorLayer Center Color Correction In View",
                ref ColorLayerCenterRadiusViewControl.ActiveHandle,
                ref center,
                ref radius,
                0.0f,
                1.0f,
                "\u4e2d\u5fc3\u8c03\u8272  C \u4e2d\u5fc3  R \u534a\u5f84  Esc \u9000\u51fa");
            if (changed)
            {
                p1.x = radius;
                p1.z = Mathf.Clamp((center.x - 0.5f) * 2.0f, -1.0f, 1.0f);
                p1.w = Mathf.Clamp((center.y - 0.5f) * 2.0f, -1.0f, 1.0f);
                parameters1.vector4Value = p1;
            }

            return changed;
        }

        private static bool HandleColorLayerIrisBlurViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty parameters2 = element.FindPropertyRelative("parameters2");
            SerializedProperty parameters3 = element.FindPropertyRelative("parameters3");
            EnsureIrisBlurDefaults(parameters0, parameters1, parameters2, parameters3);
            Vector4 p2 = parameters2.vector4Value;
            Vector2 center = new Vector2(p2.x, p2.y);
            float radius = p2.z;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleCenterRadius(
                viewRect,
                evt,
                target,
                "Adjust ColorLayer Iris Blur In View",
                ref ColorLayerCenterRadiusViewControl.ActiveHandle,
                ref center,
                ref radius,
                0.0f,
                1.0f,
                "\u5149\u5708\u6a21\u7cca  C \u4e2d\u5fc3  R \u534a\u5f84  Esc \u9000\u51fa");
            if (changed)
            {
                p2.x = center.x;
                p2.y = center.y;
                p2.z = radius;
                parameters2.vector4Value = p2;
            }

            return changed;
        }

        private static bool HandleColorLayerPrismFractureViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            EnsurePrismFractureDefaults(parameters0, element.FindPropertyRelative("parameters1"), element.FindPropertyRelative("parameters2"));
            Vector4 p0 = parameters0.vector4Value;
            Vector2 center = new Vector2(p0.x, p0.y);
            float radius = p0.z;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleCenterRadius(
                viewRect,
                evt,
                target,
                "Adjust ColorLayer Prism Fracture In View",
                ref ColorLayerCenterRadiusViewControl.ActiveHandle,
                ref center,
                ref radius,
                0.0f,
                1.5f,
                "棱镜破碎  C 中心  R 半径  Esc 退出");
            if (changed)
            {
                p0.x = center.x;
                p0.y = center.y;
                p0.z = radius;
                parameters0.vector4Value = p0;
            }

            return changed;
        }

        private static bool HandleColorLayerLensFlareViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            SerializedProperty parameters2 = element.FindPropertyRelative("parameters2");
            SerializedProperty parameters3 = element.FindPropertyRelative("parameters3");
            SerializedProperty color = element.FindPropertyRelative("color");
            EnsureLensFlareDefaults(parameters0, parameters1, parameters2, parameters3, color);
            Vector4 p0 = parameters0.vector4Value;
            Vector2 origin = new Vector2(0.5f + p0.x * 0.5f, 0.5f + p0.y * 0.5f);
            float angle = p0.z;
            float distance = p0.w;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleDirectionDistance(
                viewRect,
                evt,
                target,
                "Adjust ColorLayer Lens Flare In View",
                ref ColorLayerDirectionDistanceViewControl.ActiveHandle,
                ref origin,
                ref angle,
                ref distance,
                0.0f,
                2.0f,
                0.18f,
                true,
                true,
                "\u955c\u5934\u5149\u6655  C \u592a\u9633  D \u65b9\u5411/\u8ddd\u79bb  Esc \u9000\u51fa");
            if (changed)
            {
                p0.x = Mathf.Clamp((origin.x - 0.5f) * 2.0f, -1.0f, 1.0f);
                p0.y = Mathf.Clamp((origin.y - 0.5f) * 2.0f, -1.0f, 1.0f);
                p0.z = Mathf.DeltaAngle(0.0f, angle);
                p0.w = distance;
                parameters0.vector4Value = p0;
            }

            return changed;
        }
    }
}
