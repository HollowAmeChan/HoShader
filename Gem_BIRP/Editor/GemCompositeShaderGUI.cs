using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HoShader.GemBIRP.Editor
{
    public sealed class GemCompositeShaderGUI : ShaderGUI
    {
        private readonly Dictionary<string, MaterialProperty> propertyMap = new Dictionary<string, MaterialProperty>();

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            BuildPropertyMap(properties);

            DrawFoldout(materialEditor, "surface", "表面", true, delegate
            {
                DrawTexture(materialEditor, "_MainTex", "_BaseColor", true);
                DrawProperty(materialEditor, "_Cutoff");
                DrawTexture(materialEditor, "_MaskTex", null, true);
                DrawTexture(materialEditor, "_NormalMap", "_NormalStrength", true);
            });

            DrawFoldout(materialEditor, "surface-process", "表面颜色与法线", false, delegate
            {
                DrawProperties(materialEditor,
                    "_SphericalNormalBlend", "_FresnelPower",
                    "_ColorProcessStrength", "_OuterTint", "_InnerTint", "_ThicknessTintStrength",
                    "_EdgeTint", "_EdgeTintStrength", "_FresnelTintStrength", "_FresnelTintPower");
            });

            DrawFoldout(materialEditor, "internal-field", "内部场与辉光", false, delegate
            {
                DrawSubHeader("输出");
                DrawProperties(materialEditor, "_FieldStrength", "_GlowStrength");

                DrawSubHeader("体积采样");
                DrawProperty(materialEditor, "_VolumeSpace");
                DrawVector3(materialEditor, "_VolumeOffset");
                DrawTexture(materialEditor, "_VolumeNoise", null, false);
                DrawProperties(materialEditor, "_StepLength", "_FieldStepFade");

                DrawSubHeader("噪声塑形");
                DrawProperties(materialEditor,
                    "_VolumeNoiseScale", "_VolumeMainPower", "_VolumeMainMultiply",
                    "_VolumeSecondaryPower", "_VolumeSecondaryMultiply", "_VolumeSecondaryIntersect",
                    "_FieldMaskPower", "_InternalRayBend");

                DrawSubHeader("表面噪声");
                MaterialProperty useSurfaceNoise = DrawProperty(materialEditor, "_UseSurfaceNoise");
                bool disableSurfaceNoise = useSurfaceNoise != null
                    && !useSurfaceNoise.hasMixedValue
                    && useSurfaceNoise.floatValue < 0.5f;
                using (new EditorGUI.DisabledScope(disableSurfaceNoise))
                {
                    DrawTexture(materialEditor, "_SurfaceNoise", null, true);
                    DrawProperties(materialEditor,
                        "_SurfaceNoiseScale", "_SurfaceNoiseStrength", "_SurfaceNoiseParallax");
                }

                DrawSubHeader("辉光遮罩");
                DrawTexture(materialEditor, "_GlowRamp", "_GlowTint", false);
                DrawProperties(materialEditor,
                    "_GlowContrast", "_GlowThicknessWeight", "_GlowEdgeWeight", "_GlowFresnelWeight");
            });

            DrawFoldout(materialEditor, "matcap", "MatCap", false, delegate
            {
                DrawTexture(materialEditor, "_MatCapTex", "_MatCapColor", true);
                DrawProperties(materialEditor, "_MatCapStrength", "_MatCapFresnel", "_MatCapBlendMode");
            });

            DrawFoldout(materialEditor, "fibers", "动态絮状", false, delegate
            {
                DrawSubHeader("输出");
                DrawProperties(materialEditor, "_FiberStrength", "_FiberBrightness", "_FiberFresnel");

                DrawSubHeader("流动");
                DrawProperties(materialEditor, "_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase");

                DrawSubHeader("采样空间");
                DrawProperty(materialEditor, "_FiberSpace");
                DrawVector3(materialEditor, "_FiberOffset");

                DrawSubHeader("形状");
                DrawProperties(materialEditor, "_FiberMode", "_FiberScale", "_FiberDepth", "_FiberSharpness");

                DrawSubHeader("颜色");
                DrawProperties(materialEditor,
                    "_FiberMainColor", "_FiberSecondaryColor", "_FiberColorVariation");
            });

            DrawFoldout(materialEditor, "lighting", "环境与直接光", true, delegate
            {
                DrawProperties(materialEditor, "_EnvironmentStrength", "_DirectLightStrength");
            });

            DrawFoldout(materialEditor, "shadow", "阴影", false, delegate
            {
                DrawProperties(materialEditor,
                    "_ShadowStrength", "_ShadowCastStrength", "_ShadowBorder", "_ShadowBlur",
                    "_ShadowReceiveOffset", "_ShadowCasterOffset");
                DrawTexture(materialEditor, "_ShadowRamp", "_ShadowRampStrength", false);
            });

            DrawFoldout(materialEditor, "highlight-reflection", "高光与反射", false, delegate
            {
                DrawSubHeader("高光");
                DrawProperties(materialEditor, "_HighlightSharpness", "_HighlightStrength", "_HighlightColor");

                DrawSubHeader("反射");
                DrawProperties(materialEditor,
                    "_ReflectionStrength", "_ReflectionFresnel", "_ReflectionRoughness");
            });

            DrawFoldout(materialEditor, "advanced", "高级设置", false, delegate
            {
                DrawProperty(materialEditor, "_Cull");
                materialEditor.RenderQueueField();
                materialEditor.EnableInstancingField();
                materialEditor.DoubleSidedGIField();
            });

        }

        private void BuildPropertyMap(MaterialProperty[] properties)
        {
            propertyMap.Clear();

            foreach (MaterialProperty property in properties)
            {
                propertyMap[property.name] = property;
            }
        }

        private void DrawFoldout(
            MaterialEditor materialEditor,
            string key,
            string label,
            bool defaultOpen,
            Action drawContent)
        {
            Material material = materialEditor.target as Material;
            string shaderName = material != null && material.shader != null ? material.shader.name : "Unknown";
            string stateKey = "HoShader.GemBIRP." + shaderName + "." + key;
            bool open = SessionState.GetBool(stateKey, defaultOpen);
            bool nextOpen = EditorGUILayout.BeginFoldoutHeaderGroup(open, label);

            if (nextOpen != open)
            {
                SessionState.SetBool(stateKey, nextOpen);
            }

            if (nextOpen)
            {
                EditorGUI.indentLevel++;
                drawContent();
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndFoldoutHeaderGroup();
        }

        private void DrawSubHeader(string label)
        {
            EditorGUILayout.Space(3f);
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
        }

        private void DrawProperties(MaterialEditor materialEditor, params string[] names)
        {
            foreach (string name in names)
            {
                DrawProperty(materialEditor, name);
            }
        }

        private MaterialProperty DrawProperty(MaterialEditor materialEditor, string name)
        {
            MaterialProperty property;
            if (!propertyMap.TryGetValue(name, out property))
            {
                return null;
            }

            materialEditor.ShaderProperty(property, property.displayName);
            return property;
        }

        private void DrawTexture(
            MaterialEditor materialEditor,
            string textureName,
            string extraPropertyName,
            bool drawScaleOffset)
        {
            MaterialProperty texture;
            if (!propertyMap.TryGetValue(textureName, out texture))
            {
                return;
            }

            MaterialProperty extra = null;
            if (!string.IsNullOrEmpty(extraPropertyName))
            {
                propertyMap.TryGetValue(extraPropertyName, out extra);
            }

            GUIContent label = new GUIContent(texture.displayName);
            if (extra != null)
            {
                materialEditor.TexturePropertySingleLine(label, texture, extra);
            }
            else
            {
                materialEditor.TexturePropertySingleLine(label, texture);
            }

            bool noScaleOffset = (texture.flags & MaterialProperty.PropFlags.NoScaleOffset) != 0;
            if (drawScaleOffset && !noScaleOffset)
            {
                materialEditor.TextureScaleOffsetProperty(texture);
            }
        }

        private void DrawVector3(MaterialEditor materialEditor, string name)
        {
            MaterialProperty property;
            if (!propertyMap.TryGetValue(name, out property))
            {
                return;
            }

            EditorGUI.showMixedValue = property.hasMixedValue;
            Vector4 current = property.vectorValue;
            EditorGUI.BeginChangeCheck();
            Vector3 value = EditorGUILayout.Vector3Field(property.displayName, new Vector3(current.x, current.y, current.z));
            if (EditorGUI.EndChangeCheck())
            {
                materialEditor.RegisterPropertyChangeUndo(property.displayName);
                property.vectorValue = new Vector4(value.x, value.y, value.z, current.w);
            }

            EditorGUI.showMixedValue = false;
        }
    }
}
