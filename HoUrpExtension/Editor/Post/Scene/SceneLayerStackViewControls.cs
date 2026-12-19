using HoUrpExtension.PostProcessing;
using UnityEditor;
using UnityEngine;

namespace HoUrpExtension.Editor.PostProcessing
{
    internal sealed partial class HoPostVolumeEditor
    {
        private static PostProcessLayerViewControlSession SceneLayerCenterRadiusViewControl =
            new PostProcessLayerViewControlSession("SceneLayer.CenterRadius");

        private static PostProcessLayerViewControlSession SceneLayerDirectionDistanceViewControl =
            new PostProcessLayerViewControlSession("SceneLayer.DirectionDistance");

        private float DrawSceneLayerCenterRadiusViewControlButton(Rect rect, float y, SerializedProperty element)
        {
            bool active = IsSceneLayerCenterRadiusViewControlActive(element);
            if (GUI.Button(new Rect(rect.x, y, rect.width, LineHeight), active ? "\u505c\u6b62\u6e38\u620f\u89c6\u56fe\u63a7\u5236" : "\u5728\u6e38\u620f\u89c6\u56fe\u4e2d\u8c03\u6574"))
            {
                if (active)
                {
                    SceneLayerCenterRadiusViewControl.Stop();
                }
                else if (serializedObject?.targetObject != null)
                {
                    SceneLayerDirectionDistanceViewControl.Stop();
                    SceneLayerCenterRadiusViewControl.Start(serializedObject.targetObject, element, OnSceneLayerCenterRadiusGameViewGUI);
                }
            }

            return y + LineHeight + LineSpacing;
        }

        private float DrawSceneLayerDirectionDistanceViewControlButton(Rect rect, float y, SerializedProperty element)
        {
            bool active = IsSceneLayerDirectionDistanceViewControlActive(element);
            if (GUI.Button(new Rect(rect.x, y, rect.width, LineHeight), active ? "\u505c\u6b62\u6e38\u620f\u89c6\u56fe\u63a7\u5236" : "\u5728\u6e38\u620f\u89c6\u56fe\u4e2d\u8c03\u6574"))
            {
                if (active)
                {
                    SceneLayerDirectionDistanceViewControl.Stop();
                }
                else if (serializedObject?.targetObject != null)
                {
                    SceneLayerCenterRadiusViewControl.Stop();
                    SceneLayerDirectionDistanceViewControl.Start(serializedObject.targetObject, element, OnSceneLayerDirectionDistanceGameViewGUI);
                }
            }

            return y + LineHeight + LineSpacing;
        }

        private bool IsSceneLayerCenterRadiusViewControlActive(SerializedProperty element)
        {
            return SceneLayerCenterRadiusViewControl.IsActive(serializedObject?.targetObject, element);
        }

        private bool IsSceneLayerDirectionDistanceViewControlActive(SerializedProperty element)
        {
            return SceneLayerDirectionDistanceViewControl.IsActive(serializedObject?.targetObject, element);
        }

        private void DisableSceneLayerLayerViewControlsForThisEditor()
        {
            if (serializedObject?.targetObject != null)
            {
                SceneLayerCenterRadiusViewControl.StopIfOwnedBy(serializedObject.targetObject);
                SceneLayerDirectionDistanceViewControl.StopIfOwnedBy(serializedObject.targetObject);
            }
        }

        private static void OnSceneLayerCenterRadiusGameViewGUI(Rect viewRect, Event evt)
        {
            if (evt.type == EventType.KeyDown && evt.keyCode == KeyCode.Escape)
            {
                SceneLayerCenterRadiusViewControl.Stop();
                evt.Use();
                return;
            }

            if (!SceneLayerCenterRadiusViewControl.TryGetElement(out UnityEngine.Object target, out SerializedObject so, out SerializedProperty element))
            {
                return;
            }

            bool changed = false;
            switch (GetEffect(element))
            {
                case HoPostEffect.BokehZoomBlur:
                    changed = HandleSceneLayerBokehZoomViewControl(viewRect, evt, target, element);
                    break;
                case HoPostEffect.PostLighting:
                    changed = HandleSceneLayerPostLightingCenterViewControl(viewRect, evt, target, element);
                    break;
                default:
                    SceneLayerCenterRadiusViewControl.Stop();
                    return;
            }

            if (changed)
            {
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }

        private static void OnSceneLayerDirectionDistanceGameViewGUI(Rect viewRect, Event evt)
        {
            if (evt.type == EventType.KeyDown && evt.keyCode == KeyCode.Escape)
            {
                SceneLayerDirectionDistanceViewControl.Stop();
                evt.Use();
                return;
            }

            if (!SceneLayerDirectionDistanceViewControl.TryGetElement(out UnityEngine.Object target, out SerializedObject so, out SerializedProperty element))
            {
                return;
            }

            bool changed = false;
            switch (GetEffect(element))
            {
                case HoPostEffect.EdgeLight:
                    changed = HandleSceneLayerEdgeLightViewControl(viewRect, evt, target, element);
                    break;
                case HoPostEffect.DropShadow:
                    changed = HandleSceneLayerDropShadowViewControl(viewRect, evt, target, element);
                    break;
                case HoPostEffect.PostLighting:
                    changed = HandleSceneLayerPostLightingDirectionViewControl(viewRect, evt, target, element);
                    break;
                default:
                    SceneLayerDirectionDistanceViewControl.Stop();
                    return;
            }

            if (changed)
            {
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(target);
            }
        }

        private static bool HandleSceneLayerBokehZoomViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            var radiusProperty = element.FindPropertyRelative("parameters1");
            var centerProperty = element.FindPropertyRelative("parameters2");
            Vector4 p1 = radiusProperty.vector4Value, p2 = centerProperty.vector4Value;
            Vector2 center = new Vector2(p2.x * 0.5f + 0.5f, p2.y * 0.5f + 0.5f);
            float radius = p1.x;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleCenterRadius(
                viewRect, evt, target, "Adjust SceneLayer Bokeh Zoom In View",
                ref SceneLayerCenterRadiusViewControl.ActiveHandle, ref center, ref radius,
                0.0f, 1.0f, "光斑变焦  C 中心  R 拉伸  Esc 退出");
            if (changed)
            {
                p1.x = radius;
                p2.x = Mathf.Clamp(center.x * 2.0f - 1.0f, -1.0f, 1.0f);
                p2.y = Mathf.Clamp(center.y * 2.0f - 1.0f, -1.0f, 1.0f);
                radiusProperty.vector4Value = p1;
                centerProperty.vector4Value = p2;
            }
            return changed;
        }

        private static bool HandleSceneLayerEdgeLightViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            if (parameters1 == null || parameters1.propertyType != SerializedPropertyType.Vector4)
            {
                return false;
            }

            Vector4 p1 = parameters1.vector4Value;
            Vector2 origin = new Vector2(0.5f, 0.5f);
            float angle = p1.x;
            float distance = 1.0f;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleDirectionDistance(
                viewRect,
                evt,
                target,
                "Adjust SceneLayer Edge Light In View",
                ref SceneLayerDirectionDistanceViewControl.ActiveHandle,
                ref origin,
                ref angle,
                ref distance,
                0.0f,
                1.0f,
                0.28f,
                false,
                false,
                "\u8fb9\u7f18\u5149  D \u65b9\u5411  Esc \u9000\u51fa");
            if (changed)
            {
                p1.x = Mathf.DeltaAngle(0.0f, angle);
                parameters1.vector4Value = p1;
            }

            return changed;
        }

        private static bool HandleSceneLayerDropShadowViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            SerializedProperty parameters0 = element.FindPropertyRelative("parameters0");
            if (parameters0 == null || parameters0.propertyType != SerializedPropertyType.Vector4)
            {
                return false;
            }

            Vector4 p0 = parameters0.vector4Value;
            Vector2 origin = new Vector2(0.5f, 0.5f);
            float angle = p0.y;
            float distance = p0.x;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleDirectionDistance(
                viewRect,
                evt,
                target,
                "Adjust SceneLayer Drop Shadow In View",
                ref SceneLayerDirectionDistanceViewControl.ActiveHandle,
                ref origin,
                ref angle,
                ref distance,
                0.0f,
                1.0f,
                0.35f,
                false,
                true,
                "\u6295\u5f71  D \u65b9\u5411/\u8ddd\u79bb  Esc \u9000\u51fa");
            if (changed)
            {
                p0.x = distance;
                p0.y = Mathf.DeltaAngle(0.0f, angle);
                parameters0.vector4Value = p0;
            }

            return changed;
        }

        private static bool HandleSceneLayerPostLightingDirectionViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            SerializedProperty parameters1 = element.FindPropertyRelative("parameters1");
            if (parameters1 == null || parameters1.propertyType != SerializedPropertyType.Vector4)
            {
                return false;
            }

            Vector4 p1 = parameters1.vector4Value;
            Vector2 origin = new Vector2(0.5f, 0.5f);
            float angle = p1.x;
            float distance = 1.0f;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleDirectionDistance(
                viewRect,
                evt,
                target,
                "Adjust SceneLayer Post Lighting Direction In View",
                ref SceneLayerDirectionDistanceViewControl.ActiveHandle,
                ref origin,
                ref angle,
                ref distance,
                0.0f,
                1.0f,
                0.32f,
                false,
                false,
                "后期打光  D 方向  Esc 退出");
            if (changed)
            {
                p1.x = Mathf.DeltaAngle(0.0f, angle);
                parameters1.vector4Value = p1;
            }

            return changed;
        }

        private static bool HandleSceneLayerPostLightingCenterViewControl(Rect viewRect, Event evt, UnityEngine.Object target, SerializedProperty element)
        {
            SerializedProperty parameters2 = element.FindPropertyRelative("parameters2");
            if (parameters2 == null || parameters2.propertyType != SerializedPropertyType.Vector4)
            {
                return false;
            }

            Vector4 p2 = parameters2.vector4Value;
            Vector2 center = new Vector2(p2.x, p2.y);
            float radius = p2.z;
            bool changed = PostProcessScreenSpaceControlTemplates.HandleCenterRadius(
                viewRect,
                evt,
                target,
                "Adjust SceneLayer Post Lighting Center In View",
                ref SceneLayerCenterRadiusViewControl.ActiveHandle,
                ref center,
                ref radius,
                0.01f,
                1.5f,
                "后期打光  C 中心  R 半径  Esc 退出");
            if (changed)
            {
                p2.x = center.x;
                p2.y = center.y;
                p2.z = radius;
                parameters2.vector4Value = p2;
            }

            return changed;
        }
    }
}
