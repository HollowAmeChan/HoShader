using HoShader.Editor;
using UnityEditor;
using UnityEngine;

namespace HoShader.GemBIRP.Editor
{
    public sealed class GemCompositeShaderGUI : HoShaderGUI
    {
        private static readonly Color MaterialPanelAccent = new Color(0.24f, 0.54f, 0.88f);
        private static readonly Color LightingPanelAccent = new Color(0.20f, 0.68f, 0.57f);
        private static readonly Color SettingsPanelAccent = new Color(0.55f, 0.58f, 0.62f);

        private const string InternalFieldProperty = "_EnableInternalCracks";
        private const string InternalFieldKeyword = "_GEM_INTERNAL_CRACKS";
        private const string InternalDetailProperty = "_EnableInternalCracksDetail";
        private const string InternalDetailKeyword = "_GEM_INTERNAL_CRACKS_DETAIL";
        private const string MatCapProperty = "_EnableMatCap";
        private const string MatCapKeyword = "_GEM_MATCAP";
        private const string DynamicFibersProperty = "_EnableInclusions";
        private const string DynamicFibersKeyword = "_GEM_INCLUSIONS";
        private const string FacetNormalProperty = "_EnableFacetNormal";
        private const string FacetNormalKeyword = "_GEM_FACET_NORMAL";
        private const string ContractVersionProperty = "_GemContractVersion";
        private const float CurrentContractVersion = 4f;

        private static readonly ComponentDefinition InternalFieldComponent = new ComponentDefinition(
            "internal-field",
            "内部裂痕与发光",
            "体积步进生成内部裂痕和边缘发光。关闭编译后才会移除步进代码；预设禁用只把输出强度归零。",
            InternalFieldProperty,
            InternalFieldKeyword,
            new ComponentControl("_CrackStrength", 1f, ComponentControlKind.Strength, 1f),
            new ComponentControl("_CrackEmissionStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_CrackStrength", "_CrackStrengthMask", "_CrackEmissionStrength", "_VolumeSpace", "_VolumeOffset",
                "_StepLength", "_FieldStepFade", "_VolumeNoiseScale", "_CrackMainTex", "_VolumeMainPower",
                "_VolumeMainMultiply", "_VolumeSecondaryPower", "_VolumeSecondaryMultiply",
                "_CrackDetailTex", "_EnableInternalCracksDetail", "_VolumeSecondaryIntersect",
                "_FieldMaskPower", "_InternalRayBend", "_UseSurfaceNoise",
                "_SurfaceNoise", "_SurfaceNoiseScale", "_SurfaceNoiseStrength", "_SurfaceNoiseParallax",
                "_GlowRamp", "_GlowTint", "_GlowContrast", "_GlowThicknessWeight",
                "_GlowEdgeWeight", "_GlowFresnelWeight");

        private static readonly ComponentDefinition MatCapComponent = new ComponentDefinition(
            "matcap",
            "MatCap",
            "使用 MatCap 纹理补充稳定的视角高光。只读取本组分纹理和强度。",
            MatCapProperty,
            MatCapKeyword,
            new ComponentControl("_MatCapStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_MatCapTex", "_MatCapColor", "_MatCapStrength", "_MatCapStrengthMask", "_MatCapFresnel", "_MatCapBlendMode");

        private static readonly ComponentDefinition DynamicFibersComponent = new ComponentDefinition(
            "dynamic-fibers",
            "絮状杂质",
            "在宝石内部生成可流动的絮状杂质。编译关闭时移除采样，预设禁用仍保留已编译变体。",
            DynamicFibersProperty,
            DynamicFibersKeyword,
            new ComponentControl("_InclusionStrength", 1f, ComponentControlKind.Strength, 0.9f)).WithDefaults(
                "_InclusionStrength", "_InclusionStrengthMask", "_FiberBrightness", "_FiberFresnel", "_FiberFlowSpeed",
                "_FiberFlowStrength", "_FiberFlowPhase", "_FiberSpace", "_FiberOffset", "_FiberMode",
                "_FiberScale", "_FiberDepth", "_FiberSharpness", "_FiberMainColor",
                "_FiberSecondaryColor", "_FiberColorVariation");

        private static readonly ComponentDefinition FacetNormalComponent = new ComponentDefinition(
            "facet-normal",
            "程序化逐面次级法线",
            "在对象空间用确定性 3D Voronoi 晶胞生成表面细节法线。它只改变公共法线输入，不改变几何、视差或透明度；光照、反射、折射和内部路径都会读取该法线。",
            FacetNormalProperty,
            FacetNormalKeyword,
            new ComponentControl("_FacetNormalStrength", 0f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_FacetNormalStrength", "_FacetNormalStrengthMask", "_FacetNormalScale", "_FacetNormalDepth",
                "_FacetNormalEdgeSoftness", "_FacetNormalRandomness", "_FacetNormalSeed");

        private static readonly ComponentDefinition EnvironmentComponent = new ComponentDefinition(
            "environment",
            "环境光",
            "读取 BIRP 球谐环境光，给宝石提供不依赖主光方向的基础亮度。",
            null,
            null,
            new ComponentControl("_EnvironmentStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_EnvironmentStrength");

        private static readonly ComponentDefinition DirectLightComponent = new ComponentDefinition(
            "direct-light",
            "直接光与阴影",
            "使用 BIRP 主光、衰减和阴影信息生成直接照明。阴影参数只影响本组分。",
            null,
            null,
            new ComponentControl("_DirectLightStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_DirectLightStrength", "_ShadowStrength", "_ShadowCastStrength", "_ShadowBorder",
                "_ShadowBlur", "_ShadowReceiveOffset", "_ShadowCasterOffset", "_ShadowRamp",
                "_ShadowRampStrength");

        private static readonly ComponentDefinition HighlightComponent = new ComponentDefinition(
            "highlight",
            "高光",
            "根据主光和表面法线生成高光，是低成本的独立亮度组分。",
            null,
            null,
            new ComponentControl("_HighlightStrength", 1f, ComponentControlKind.Strength, 1f)).WithDefaults(
                "_HighlightSharpness", "_HighlightStrength", "_HighlightStrengthMask", "_HighlightColor");

        private static readonly ComponentDefinition ReflectionComponent = new ComponentDefinition(
            "reflection",
            "反射",
            "使用环境反射近似补充轮廓亮度。反射退化为简单环境采样，不依赖 SSAO。",
            null,
            null,
            new ComponentControl("_ReflectionStrength", 0.18f, ComponentControlKind.Strength, 0.35f)).WithDefaults(
                "_ReflectionStrength", "_ReflectionStrengthMask", "_ReflectionFresnel", "_ReflectionRoughness");

        private static readonly ComponentDefinition[] Components =
        {
            FacetNormalComponent,
            InternalFieldComponent,
            MatCapComponent,
            DynamicFibersComponent,
            EnvironmentComponent,
            DirectLightComponent,
            HighlightComponent,
            ReflectionComponent
        };

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            BeginInspector(materialEditor, properties);
            try
            {
                MigrateSelectedMaterials(materialEditor);
                SynchronizeKeywords();
                BeginComponentPresetScope(Components);
                DrawPanel("材质组分", "Crystal Gem Composite", MaterialPanelAccent, delegate
                {

                DrawSection("surface", "表面", delegate
                {
                    DrawTexture("_MainTex", "_BaseColor");
                    DrawTexture("_OpacityMaskTex");
                    DrawProperty("_Cutoff");
                    DrawTexture("_NormalMap");
                    DrawTexture("_EdgeMaskTex");
                    DrawTexture("_ThicknessMaskTex");
                    DrawTexture("_ParallaxHeightTex");
                    DrawProperty("_ParallaxStrength");
                });

                DrawSection("surface-preprocess", "表面预处理", delegate
                {
                    DrawProperties(
                        "_NormalStrength", "_SphericalNormalBlend", "_FresnelPower",
                        "_ColorProcessStrength", "_OuterTint", "_InnerTint", "_ThicknessTintStrength",
                        "_EdgeTint", "_EdgeTintStrength", "_FresnelTintStrength", "_FresnelTintPower");
                });

                DrawComponentSection(FacetNormalComponent, delegate
                {
                    DrawProperties(
                        "_FacetNormalStrength", "_FacetNormalScale", "_FacetNormalDepth",
                        "_FacetNormalEdgeSoftness", "_FacetNormalRandomness", "_FacetNormalSeed");
                    DrawTexture("_FacetNormalStrengthMask");
                });

                DrawComponentSection(
                    InternalFieldComponent,
                    delegate
                    {
                        DrawSection("internal-output", "输出", delegate
                        {
                            DrawProperties("_CrackStrength", "_CrackEmissionStrength", "_FieldMaskPower");
                            DrawTexture("_CrackStrengthMask");
                        });

                        DrawSection("volume-sampling", "体积采样", delegate
                        {
                            DrawProperty("_VolumeSpace");
                            DrawVector3("_VolumeOffset");
                            DrawProperties("_VolumeNoiseScale", "_StepLength", "_FieldStepFade");
                        });

                        DrawSection("crack-main", "主裂痕", delegate
                        {
                            DrawTexture("_CrackMainTex", null, false);
                            DrawProperties("_VolumeMainPower", "_VolumeMainMultiply");
                        });

                        DrawKeywordSection(
                            "crack-detail",
                            "次级裂痕",
                            InternalDetailProperty,
                            InternalDetailKeyword,
                            delegate
                            {
                                DrawTexture("_CrackDetailTex", null, false);
                                DrawProperties(
                                    "_VolumeSecondaryPower", "_VolumeSecondaryMultiply", "_VolumeSecondaryIntersect");
                            });

                        DrawSection("surface-noise", "折射与表面噪声", delegate
                        {
                            DrawProperty("_InternalRayBend");
                            MaterialProperty useSurfaceNoise = DrawProperty("_UseSurfaceNoise");
                            bool disabled = useSurfaceNoise != null
                                && !useSurfaceNoise.hasMixedValue
                                && useSurfaceNoise.floatValue < 0.5f;
                            using (new EditorGUI.DisabledScope(disabled))
                            {
                                DrawTexture("_SurfaceNoise");
                                DrawProperties(
                                    "_SurfaceNoiseScale", "_SurfaceNoiseStrength", "_SurfaceNoiseParallax");
                            }
                        });

                        DrawSection("glow-mask", "辉光遮罩", delegate
                        {
                            DrawTexture("_GlowRamp", "_GlowTint", false);
                            DrawProperties(
                                "_GlowContrast", "_GlowThicknessWeight", "_GlowEdgeWeight", "_GlowFresnelWeight");
                        });
                    });

                DrawComponentSection(
                    MatCapComponent,
                    delegate
                    {
                        DrawTexture("_MatCapTex", "_MatCapColor");
                        DrawProperties("_MatCapStrength", "_MatCapFresnel", "_MatCapBlendMode");
                        DrawTexture("_MatCapStrengthMask");
                    });

                DrawComponentSection(
                    DynamicFibersComponent,
                    delegate
                    {
                        DrawSection("fiber-output", "絮状输出", delegate
                        {
                            DrawProperties("_InclusionStrength", "_FiberBrightness", "_FiberFresnel");
                            DrawTexture("_InclusionStrengthMask");
                        });

                        DrawSection("fiber-flow", "絮状流动", delegate
                        {
                            DrawProperties("_FiberFlowSpeed", "_FiberFlowStrength", "_FiberFlowPhase");
                        });

                        DrawSection("fiber-sampling", "絮状采样", delegate
                        {
                            DrawProperty("_FiberSpace");
                            DrawVector3("_FiberOffset");
                        });

                        DrawSection("fiber-shape", "絮状形态", delegate
                        {
                            DrawProperties("_FiberMode", "_FiberScale", "_FiberDepth", "_FiberSharpness");
                        });

                        DrawSection("fiber-color", "絮状颜色", delegate
                        {
                            DrawProperties("_FiberMainColor", "_FiberSecondaryColor", "_FiberColorVariation");
                        });
                    });

                });

                DrawPanel("光照与反射", "Built-in RP", LightingPanelAccent, delegate
                {
                DrawComponentSection(EnvironmentComponent, delegate
                {
                    DrawProperty("_EnvironmentStrength");
                });

                DrawComponentSection(DirectLightComponent, delegate
                {
                    DrawProperties(
                        "_DirectLightStrength", "_ShadowStrength", "_ShadowCastStrength",
                        "_ShadowBorder", "_ShadowBlur", "_ShadowReceiveOffset", "_ShadowCasterOffset");
                    DrawTexture("_ShadowRamp", "_ShadowRampStrength", false);
                });

                DrawComponentSection(HighlightComponent, delegate
                {
                    DrawProperties("_HighlightSharpness", "_HighlightStrength", "_HighlightColor");
                    DrawTexture("_HighlightStrengthMask");
                });

                DrawComponentSection(ReflectionComponent, delegate
                {
                    DrawProperties("_ReflectionStrength", "_ReflectionFresnel", "_ReflectionRoughness");
                    DrawTexture("_ReflectionStrengthMask");
                });

                });

                DrawPanel("渲染设置", "材质状态", SettingsPanelAccent, delegate
                {
                    DrawProperty("_Cull");
                    DrawStandardMaterialSettings();
                });
            }
            finally
            {
                EndInspector();
            }
        }

        public override void ValidateMaterial(Material material)
        {
            MigrateMaterialContract(material);
            NormalizeInternalDetailState(material);
            SetKeywordFromProperty(material, InternalFieldProperty, InternalFieldKeyword);
            SetKeywordFromProperty(material, InternalDetailProperty, InternalDetailKeyword);
            SetKeywordFromProperty(material, MatCapProperty, MatCapKeyword);
            SetKeywordFromProperty(material, DynamicFibersProperty, DynamicFibersKeyword);
            SetKeywordFromProperty(material, FacetNormalProperty, FacetNormalKeyword);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            ValidateMaterial(material);
        }

        private void SynchronizeKeywords()
        {
            foreach (Object target in MaterialEditor.targets)
            {
                NormalizeInternalDetailState(target as Material);
            }
            SynchronizeKeyword(InternalFieldProperty, InternalFieldKeyword);
            SynchronizeKeyword(InternalDetailProperty, InternalDetailKeyword);
            SynchronizeKeyword(MatCapProperty, MatCapKeyword);
            SynchronizeKeyword(DynamicFibersProperty, DynamicFibersKeyword);
            SynchronizeKeyword(FacetNormalProperty, FacetNormalKeyword);
        }

        private static void NormalizeInternalDetailState(Material material)
        {
            if (material == null
                || !material.HasProperty(InternalFieldProperty)
                || !material.HasProperty(InternalDetailProperty)
                || material.GetFloat(InternalFieldProperty) > 0.5f
                || material.GetFloat(InternalDetailProperty) <= 0.5f)
            {
                return;
            }

            material.SetFloat(InternalDetailProperty, 0f);
            SetKeyword(material, InternalDetailKeyword, false);
            EditorUtility.SetDirty(material);
        }

        private static void MigrateMaterialContract(Material material)
        {
            if (material == null
                || !material.HasProperty(ContractVersionProperty)
                || material.GetFloat(ContractVersionProperty) >= CurrentContractVersion)
            {
                return;
            }

            if (material.HasProperty("_FieldStrength") && material.HasProperty("_CrackStrength"))
            {
                material.SetFloat("_CrackStrength", material.GetFloat("_FieldStrength"));
            }

            if (material.HasProperty("_GlowStrength") && material.HasProperty("_CrackEmissionStrength"))
            {
                material.SetFloat("_CrackEmissionStrength", material.GetFloat("_GlowStrength"));
            }

            if (material.HasProperty("_FiberStrength") && material.HasProperty("_InclusionStrength"))
            {
                material.SetFloat("_InclusionStrength", material.GetFloat("_FiberStrength"));
            }

            if (material.HasProperty("_VolumeNoise") && material.HasProperty("_CrackMainTex"))
            {
                material.SetTexture("_CrackMainTex", material.GetTexture("_VolumeNoise"));
            }

            if (material.HasProperty(InternalDetailProperty))
            {
                material.SetFloat(InternalDetailProperty, 0f);
                SetKeyword(material, InternalDetailKeyword, false);
            }

            if (material.HasProperty("_EnableInternalField") && material.HasProperty(InternalFieldProperty))
            {
                bool enabled = material.GetFloat("_EnableInternalField") > 0.5f;
                material.SetFloat(InternalFieldProperty, enabled ? 1f : 0f);
                SetKeyword(material, InternalFieldKeyword, enabled);
            }

            if (material.HasProperty("_EnableDynamicFibers") && material.HasProperty(DynamicFibersProperty))
            {
                bool enabled = material.GetFloat("_EnableDynamicFibers") > 0.5f;
                material.SetFloat(DynamicFibersProperty, enabled ? 1f : 0f);
                SetKeyword(material, DynamicFibersKeyword, enabled);
            }

            if (material.HasProperty(FacetNormalProperty))
            {
                material.SetFloat(FacetNormalProperty, 0f);
                SetKeyword(material, FacetNormalKeyword, false);
            }

            material.SetFloat(ContractVersionProperty, CurrentContractVersion);
            EditorUtility.SetDirty(material);
        }

        private static void MigrateSelectedMaterials(MaterialEditor editor)
        {
            foreach (Object target in editor.targets)
            {
                MigrateMaterialContract(target as Material);
            }
        }
    }
}
