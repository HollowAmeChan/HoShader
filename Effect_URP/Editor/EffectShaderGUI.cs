using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.EffectURP.Editor
{
    public enum EffectSamplingMode { UV0, UV1, UV2, UV3, Window, Triplanar, Planar, Decal, MatCap }

    public static class EffectMaterialUtility
    {
        internal const string ShaderName = "HoShader/Effect/URP/Layered Toon";
        internal const string BuiltInShaderName = "HoShader/Effect/BIRP/Layered Toon";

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

        public static void Sync(Material m)
        {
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
            m.SetFloat("_OutlineWidth", 0.006f);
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

    public sealed class EffectShaderGUI : EffectShaderGUIBase
    {
        private static readonly Color MaterialAccent = new Color(.24f,.54f,.88f);
        private static readonly Color LightingAccent = new Color(.86f,.54f,.20f);
        private static readonly Color RenderingAccent = new Color(.55f,.58f,.62f);
        private MaterialProperty[] properties;
        private ComponentDefinition[] components;

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] props)
        {
            properties=props;
            BeginInspector(materialEditor,props);
            try
            {
                foreach(UnityEngine.Object target in materialEditor.targets)EffectMaterialUtility.Sync((Material)target);
                BuildComponents();
                BeginComponentPresetScope(components);
                DrawInspectorHeader("header.effect");
                EditorGUI.BeginChangeCheck();
                DrawPanel("panel.surface",MaterialAccent,delegate
                {
                    DrawSection("surface","section.surface",delegate
                    {
                        DrawPopup("_RenderMode",RenderLabels,true);
                        DrawProperty("_SurfaceEnabled");DrawProperty("_CastShadows");
                        if(Value("_RenderMode")>.5f)DrawProperty("_Cutoff");
                        DrawProperty("_Opacity");DrawProperty("_Cull");
                        DrawSection("surface.semantic","section.surface.semantic",delegate
                        {
                            DrawProperty("_HoSemanticWeight");
                            DrawProperty("_HoSemanticMaskOn");
                            if(Value("_HoSemanticMaskOn")>.5f)DrawTexture("_HoSemanticWeightTex");
                        });
                        EditorGUI.BeginChangeCheck();
                        DrawProperty("_QueueOffset");
                        if(EditorGUI.EndChangeCheck())ForEach("Queue Offset",m=>
                        {
                            int mode=(int)m.GetFloat("_RenderMode");
                            if(mode<5)m.renderQueue=(mode==0?2000:mode==1?2450:3000)+Mathf.RoundToInt(m.GetFloat("_QueueOffset"));
                        });
                    },true);
                });
                DrawPanel("panel.colors",MaterialAccent,delegate
                {
                    for(int i=1;i<=5;i++)DrawLayer(i);
                });
                DrawPanel("panel.lighting",LightingAccent,delegate
                {
                    DrawComponentSection(components[5],delegate
                    {
                        DrawProperties("_Lighting","_LightMin","_LightMax","_AmbientStrength","_AdditionalLightStrength");
                    });
                    DrawComponentSection(components[6],delegate
                    {
                        DrawProperty("_ShadowStrength");
                        DrawPopup("_ShadowBlend",BlendLabels);
                        DrawProperty("_LightingUV");
                        DrawSection("shadow.bright","section.shadow.bright",delegate
                        {
                            DrawTexture("_BrightColorTex","_BrightColor");
                        },true);
                        DrawSection("shadow.first","section.shadow.first",delegate
                        {
                            DrawTexture("_ShadowColorTex","_ShadowColor");
                            DrawShadowStrength("_ShadowColor");
                            DrawProperties("_ShadowBorder","_ShadowBlur");
                            DrawProperty("_ReceiveShadow");
                        },true);
                        DrawSection("shadow.second","section.shadow.second",delegate
                        {
                            DrawTexture("_Shadow2ColorTex","_Shadow2Color");
                            DrawShadowStrength("_Shadow2Color");
                            DrawProperties("_Shadow2Border","_Shadow2Blur");
                            DrawProperty("_Shadow2Receive");
                        },true);
                        DrawSection("shadow.third","section.shadow.third",delegate
                        {
                            DrawTexture("_Shadow3ColorTex","_Shadow3Color");
                            DrawShadowStrength("_Shadow3Color");
                            DrawProperties("_Shadow3Border","_Shadow3Blur","_Shadow3Receive");
                        });
                        DrawTexture("_ShadowMask");
                        DrawTexture("_ShadowBorderMask","_ShadowBorderMaskStrength");
                        DrawSection("shadow.ao","section.ao",delegate
                        {
                            DrawTexture("_AOMap","_AOStrength");
                            DrawProperty("_AODarken");
                        });
                    },true);
                    DrawComponentSection(components[8],DrawMatCap);
                    DrawComponentSection(components[9],DrawRim);
                });
                DrawPanel("panel.rendering",RenderingAccent,delegate
                {
                    DrawComponentSection(components[7],DrawOutline);
                    DrawSection("stencil","section.stencil",delegate
                    {
                        DrawSection("stencil.presets","section.stencil.presets",delegate
                        {
                            using(new EditorGUILayout.HorizontalScope())
                            {
                                if(GUILayout.Button(new GUIContent(Label("内","Inner"),T("tooltip.stencil.inner")),EditorStyles.miniButtonLeft))
                                    ForEach(Label("模板描边预设 - 内","Stencil Outline Preset - Inner"),EffectMaterialUtility.InnerOutline);
                                if(GUILayout.Button(new GUIContent(Label("外","Outer"),T("tooltip.stencil.outer")),EditorStyles.miniButtonMid))
                                    ForEach(Label("模板描边预设 - 外","Stencil Outline Preset - Outer"),EffectMaterialUtility.OuterOutline);
                                if(GUILayout.Button(new GUIContent(Label("恢复默认","Reset"),T("tooltip.stencil.reset")),EditorStyles.miniButtonRight))
                                    ForEach(Label("模板描边预设 - 恢复默认","Stencil Outline Preset - Reset"),EffectMaterialUtility.ResetStencilOutline);
                            }
                        },true);
                        DrawSection("stencil.body","section.stencil.body",()=>DrawStencil("_Stencil"));
                        DrawSection("stencil.outline","section.stencil.outline",()=>DrawStencil("_OutlineStencil"));
                    });
                    DrawSection("advanced","section.advanced",delegate
                    {
                        DrawProperties("_SrcBlend","_DstBlend","_BlendOp","_ZWrite","_ZTest","_ColorMask",
                            "_OffsetFactor","_OffsetUnits","_AlphaToMask","_ShadowCull","_ShadowClip");
                        if(GUILayout.Button(Label("恢复模式默认值","Reset Mode Defaults"),EditorStyles.miniButton))
                            ForEach("Restore Render Mode",m=>EffectMaterialUtility.ApplyRenderMode(m,(int)m.GetFloat("_RenderMode")));
                    });
                    DrawStandardMaterialSettings();
                });
                if(EditorGUI.EndChangeCheck())
                    foreach(UnityEngine.Object target in MaterialEditor.targets)
                    {
                        var m=(Material)target;EffectMaterialUtility.Sync(m);EditorUtility.SetDirty(m);
                    }
            }
            finally { EndInspector(); }
        }

        private void BuildComponents()
        {
            components=new ComponentDefinition[10];
            for(int i=1;i<=5;i++)
            {
                string p=i==1?"_Main":"_Layer"+i;
                var names=new System.Collections.Generic.List<string>();
                foreach(var prop in properties)
                    if(prop.name.StartsWith(p,StringComparison.Ordinal)||(i==1&&prop.name=="_Color")) names.Add(prop.name);
                components[i-1]=new ComponentDefinition("layer"+i,Label("主色 "+i,"Main Colour "+i),
                    i==1?null:p+"Enabled",i==1?null:"_EFFECT_LAYER"+i,
                    new ComponentControl(p+"Weight",1,ComponentControlKind.Strength,1)).WithDefaults(names.ToArray());
            }
            components[5]=new ComponentDefinition("lighting","section.lighting",null,null,
                new ComponentControl("_Lighting",1,ComponentControlKind.Strength,1)).WithDefaults(
                    "_Lighting","_LightMin","_LightMax","_AmbientStrength","_AdditionalLightStrength");
            components[6]=new ComponentDefinition("shadow","section.shadow","_UseShadow",null,
                new ComponentControl("_UseShadow",1,ComponentControlKind.Toggle,1)).WithDefaults(
                    "_UseShadow","_ShadowStrength","_ShadowBlend","_ShadowBorder","_ShadowBlur","_Shadow2Border",
                    "_Shadow2Blur","_ShadowColor","_Shadow2Color","_ShadowColorTex","_Shadow2ColorTex",
                    "_ShadowMask","_ShadowBorderMask","_ShadowBorderMaskStrength","_AOMap","_AOStrength",
                    "_AODarken","_ReceiveShadow","_Shadow2Receive","_LightingUV",
                    "_BrightColor","_BrightColorTex","_Shadow3Color","_Shadow3ColorTex","_Shadow3Border","_Shadow3Blur","_Shadow3Receive");
            components[7]=new ComponentDefinition("outline","section.outline","_EnableOutline",null,
                new ComponentControl("_EnableOutline",0,ComponentControlKind.Toggle,1)).WithDefaults(
                    "_EnableOutline","_OutlineColor","_OutlineTex","_OutlineWidth","_OutlineWidthMask","_OutlineVertexColorMode","_OutlineVertexWidth",
                    "_OutlineDeleteZero","_OutlineFixedWidth","_OutlineZBias","_OutlineZBiasMask","_OutlineUV",
                    "_OutlineLighting","_OutlineShadow","_OutlineCull","_OutlineZWrite","_OutlineZTest");
            components[8]=new ComponentDefinition("matcap","section.matcap","_UseMatCap","_EFFECT_MATCAP",
                new ComponentControl("_MatCapBlend",1,ComponentControlKind.Strength,1)).WithDefaults(
                    "_UseMatCap","_MatCapColor","_MatCapTex","_MatCapBlend","_MatCapBlendMask","_MatCapMaskUVMode",
                    "_MatCapBlendMode","_MatCapMainStrength","_MatCapBlendUV1","_MatCapZRotCancel","_MatCapPerspective",
                    "_MatCapVRParallaxStrength","_MatCapLod","_MatCapEnableLighting","_MatCapShadowMask",
                    "_MatCapBackfaceMask","_MatCapApplyTransparency");
            components[9]=new ComponentDefinition("rim","section.rim","_UseRim","_EFFECT_RIM",
                new ComponentControl("_RimBlend",1,ComponentControlKind.Strength,1)).WithDefaults(
                    "_UseRim","_RimColor","_RimColorTex","_RimBlend","_RimBlendMask","_RimUVMode","_RimBlendMode",
                    "_RimMainStrength","_RimBorder","_RimBlur","_RimFresnelPower","_RimEnableLighting","_RimShadowMask",
                    "_RimBackfaceMask","_RimVRParallaxStrength","_RimApplyTransparency","_RimDirStrength","_RimDirRange",
                    "_RimIndirRange","_RimIndirColor","_RimIndirBorder","_RimIndirBlur");
        }

        private void DrawMatCap()
        {
            DrawTexture("_MatCapTex","_MatCapColor");
            DrawTexture("_MatCapBlendMask","_MatCapBlend");
            DrawPopup("_MatCapBlendMode",BlendLabels);
            DrawProperty("_MatCapMainStrength");
            DrawSection("matcap.mapping","section.mapping",delegate
            {
                DrawVector2("_MatCapBlendUV1",Label("UV1 混合","UV1 Blend"));
                DrawProperties("_MatCapZRotCancel","_MatCapPerspective","_MatCapVRParallaxStrength","_MatCapLod");
            });
            DrawSection("matcap.lighting","section.effects.lighting",delegate
            {
                DrawProperties("_MatCapEnableLighting","_MatCapShadowMask");
            });
            DrawSection("matcap.advanced","section.advanced",delegate
            {
                DrawProperty("_MatCapMaskUVMode");
                DrawProperties("_MatCapBackfaceMask","_MatCapApplyTransparency");
            });
        }

        private void DrawRim()
        {
            DrawTexture("_RimColorTex","_RimColor");
            DrawTexture("_RimBlendMask","_RimBlend");
            DrawPopup("_RimBlendMode",BlendLabels);
            DrawProperty("_RimMainStrength");
            DrawSection("rim.shape","section.rim.shape",delegate
            {
                DrawProperties("_RimBorder","_RimBlur","_RimFresnelPower");
            },true);
            DrawSection("rim.direction","section.rim.direction",delegate
            {
                DrawProperty("_RimDirStrength");
                using(new EditorGUI.DisabledScope(Value("_RimDirStrength")<=0&&!GetProperty("_RimDirStrength").hasMixedValue))
                {
                    DrawProperties("_RimDirRange","_RimIndirRange","_RimIndirColor","_RimIndirBorder","_RimIndirBlur");
                }
            });
            DrawSection("rim.lighting","section.effects.lighting",delegate
            {
                DrawProperties("_RimEnableLighting","_RimShadowMask");
            });
            DrawSection("rim.advanced","section.advanced",delegate
            {
                DrawProperties("_RimUVMode","_RimVRParallaxStrength","_RimBackfaceMask","_RimApplyTransparency");
            });
        }

        private void DrawLayer(int index)
        {
            string p=index==1?"_Main":"_Layer"+index;
            DrawComponentSection(components[index-1],delegate
            {
                DrawTexture(p+"Tex",index==1?"_Color":p+"Color",false);
                DrawPopup(p+"ColorMode",IsEnglish?new[]{"Texture","Two-Colour Ramp"}:new[]{"贴图","双色渐变"});
                if(Value(p+"ColorMode")>.5f)
                {
                    DrawProperty(p+"ColorB");
                    DrawRamp(p+"Ramp");
                }
                DrawResettableSection(p+".hsv","section.layerHSV",new[]{
                    p+"UseHSV",p+"Hue",p+"Saturation",p+"Value",p+"HueSpeed"},delegate
                {
                    DrawProperty(p+"UseHSV");
                    using(new EditorGUI.DisabledScope(Value(p+"UseHSV")<.5f&&!GetProperty(p+"UseHSV").hasMixedValue))
                        DrawProperties(p+"Hue",p+"Saturation",p+"Value",p+"HueSpeed");
                });
                DrawSection(p+".mapping","section.mapping",delegate
                {
                    DrawSamplingMode(p+"Mapping");
                    float mode=Value(p+"Mapping");
                    bool matcap=mode>7.5f&&mode<8.5f;
                    if(mode>4.5f&&mode<7.5f)
                    {
                        DrawPopup(p+"Space",IsEnglish?new[]{"Object","World"}:new[]{"物体","世界"});
                        DrawVector3(p+"Position");DrawVector3(p+"Euler");DrawVector3(p+"Scale");
                        if(mode<5.5f)DrawProperty(p+"Sharpness");
                        else DrawProperty(p+"Axis");
                        if(mode>6.5f)DrawProperties(p+"DecalDepth",p+"DecalFront");
                    }
                    if(matcap)
                    {
                        DrawVector2(p+"MatCapBlendUV1",Label("UV1 混合","UV1 Blend"));
                        DrawProperties(p+"MatCapZRotCancel",p+"MatCapPerspective",p+"MatCapVRParallaxStrength",p+"MatCapClamp");
                    }
                    if(mode>3.5f&&mode<4.5f)DrawProperty(p+"Aspect");
                    DrawTransform(p+"UV");
                    DrawProperty(p+"Rotation");DrawVector2(p+"Pivot",Label("旋转中心","Pivot"));
                    if(matcap)
                    {
                        DrawProperty(p+"RotationSpeed");
                        DrawMatCapOrbit(p+"Orbit");
                    }
                    DrawVector2(p+"Scroll",Label("流动速度","Scroll Speed"));
                },true);
                DrawSection(p+".mask","section.mask",delegate
                {
                    DrawTexture(p+"Mask",null,false);
                    DrawPopup(p+"MaskMapping",IsEnglish?new[]{"UV0","UV1","UV2","UV3","Follow Layer"}:new[]{"UV0","UV1","UV2","UV3","跟随主色"});
                    DrawTransform(p+"MaskUV");
                    DrawPopup(p+"MaskChannel",IsEnglish?new[]{"R","G","B","A","Luminance"}:new[]{"R","G","B","A","亮度"});
                    DrawProperty(p+"MaskInvert");
                });
                DrawProperty(p+"Weight");
                DrawPopup(p+"Blend",BlendLabels);
                if(index==1)DrawPopup("_MainBlendBase",IsEnglish?new[]{"Black","White"}:new[]{"黑色","白色"});
                else DrawPopup(p+"AlphaMode",IsEnglish?new[]{"Keep","Over","Multiply"}:new[]{"保持","叠加","相乘"});
            },index==1);
        }

        private void DrawShadowStrength(string name)
        {
            var property=GetProperty(name);
            Color color=property.colorValue;
            EditorGUI.showMixedValue=property.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            float strength=EditorGUILayout.Slider(new GUIContent(Label("强度","Strength"),
                Label("与颜色 Alpha 同步。","Linked to the colour alpha.")),color.a,0,1);
            if(EditorGUI.EndChangeCheck())
            {
                ForEach(Label("阴影强度","Shadow Strength"),material=>
                {
                    Color current=material.GetColor(name);
                    current.a=strength;
                    material.SetColor(name,current);
                });
            }
            EditorGUI.showMixedValue=false;
        }

        private void DrawOutline()
        {
            using(new EditorGUI.DisabledScope(Value("_EnableOutline")<.5f&&!GetProperty("_EnableOutline").hasMixedValue))
            {
                DrawTexture("_OutlineTex","_OutlineColor");
                DrawProperty("_OutlineUV");
                DrawSection("outline.width","section.outline.width",delegate
                {
                    DrawPopup("_OutlineVertexColorMode",IsEnglish?
                        new[]{"Mesh Normal","RGB Direction","RGBA Direction + Width","GD Direction + Width"}:
                        new[]{"网格法线","RGB 方向","RGBA 方向 / 宽度","GD 方向 / 厚度"});
                    DrawTexture("_OutlineWidthMask","_OutlineWidth");
                    if(Value("_OutlineVertexColorMode")<1.5f||GetProperty("_OutlineVertexColorMode").hasMixedValue)DrawProperty("_OutlineVertexWidth");
                    DrawProperties("_OutlineDeleteZero","_OutlineFixedWidth");
                    DrawTexture("_OutlineZBiasMask","_OutlineZBias");
                },true);
                DrawSection("outline.lighting","section.outline.lighting",delegate
                {
                    DrawProperties("_OutlineLighting","_OutlineShadow");
                });
                DrawSection("outline.states","section.advanced",delegate
                {
                    DrawProperties("_OutlineCull","_OutlineZWrite","_OutlineZTest");
                });
            }
        }
        private void DrawStencil(string prefix)
        {
            foreach(string suffix in new[]{"Ref","ReadMask","WriteMask","Comp","Pass","Fail","ZFail"})DrawProperty(prefix+suffix);
        }
        private float Value(string name)=>GetProperty(name).floatValue;
        private string Label(string chinese,string english)=>IsEnglish?english:chinese;
        private string[] RenderLabels=>IsEnglish?
            new[]{"Opaque","Cutout","Transparent","Premultiplied","Additive","Custom"}:
            new[]{"不透明","镂空","透明","预乘透明","相加","自定义"};
        private string[] BlendLabels
        {
            get
            {
                var result=new string[EffectMaterialUtility.BlendNames.Length];
                for(int i=0;i<result.Length;i++)
                {
                    string[] parts=EffectMaterialUtility.BlendNames[i].Split(new[]{" / "},StringSplitOptions.None);
                    result[i]=parts[IsEnglish?1:0];
                }
                return result;
            }
        }
        private void DrawSamplingMode(string name)
        {
            DrawPopup(name,IsEnglish?new[]{"UV0","UV1","UV2","UV3","Window","Triplanar","Planar","Decal","MatCap"}:
                new[]{"UV0","UV1","UV2","UV3","窗口","三平面","平面","贴花","MatCap"});
        }
        private void DrawPopup(string name,string[] labels,bool render=false)
        {
            var p=GetProperty(name);
            EditorGUI.showMixedValue=p.hasMixedValue;
            EditorGUI.BeginChangeCheck();
            int value=EditorGUILayout.Popup(GetPropertyContent(p),Mathf.Clamp((int)p.floatValue,0,labels.Length-1),labels);
            if(EditorGUI.EndChangeCheck())
            {
                MaterialEditor.RegisterPropertyChangeUndo(p.displayName);p.floatValue=value;
                if(render)ForEach("Rendering Mode",m=>EffectMaterialUtility.ApplyRenderMode(m,value));
            }
            EditorGUI.showMixedValue=false;
        }
        private void DrawVector2(string name,string label)
        {
            var p=GetProperty(name);Vector4 v=p.vectorValue;
            EditorGUI.showMixedValue=p.hasMixedValue;EditorGUI.BeginChangeCheck();
            Vector2 next=EditorGUILayout.Vector2Field(label,new Vector2(v.x,v.y));
            if(EditorGUI.EndChangeCheck()){MaterialEditor.RegisterPropertyChangeUndo(label);p.vectorValue=new Vector4(next.x,next.y,v.z,v.w);}
            EditorGUI.showMixedValue=false;
        }
        private void DrawTransform(string name)
        {
            var p=GetProperty(name);Vector4 v=p.vectorValue;
            EditorGUI.showMixedValue=p.hasMixedValue;EditorGUI.BeginChangeCheck();
            Vector2 scale=EditorGUILayout.Vector2Field(Label("平铺","Tiling"),new Vector2(v.x,v.y));
            Vector2 offset=EditorGUILayout.Vector2Field(Label("偏移","Offset"),new Vector2(v.z,v.w));
            if(EditorGUI.EndChangeCheck()){MaterialEditor.RegisterPropertyChangeUndo("UV Transform");p.vectorValue=new Vector4(scale.x,scale.y,offset.x,offset.y);}
            EditorGUI.showMixedValue=false;
        }
        private void DrawMatCapOrbit(string name)
        {
            var property=GetProperty(name);Vector4 value=property.vectorValue;
            EditorGUI.showMixedValue=property.hasMixedValue;EditorGUI.BeginChangeCheck();
            Vector2 radius=EditorGUILayout.Vector2Field(new GUIContent(Label("公转半径","Orbit Radius"),
                Label("未缩放 MatCap UV 中的 XY 半径；相同数值形成圆形轨道。","XY radii in unscaled MatCap UVs; equal values give a circular orbit.")),new Vector2(value.x,value.y));
            float speed=EditorGUILayout.FloatField(Label("公转速度 / 度每秒","Orbit Speed / deg/s"),value.z);
            float phase=EditorGUILayout.FloatField(Label("公转相位 / 度","Orbit Phase / deg"),value.w);
            if(EditorGUI.EndChangeCheck())
            {
                MaterialEditor.RegisterPropertyChangeUndo(Label("MatCap 公转","MatCap Orbit"));
                property.vectorValue=new Vector4(radius.x,radius.y,speed,phase);
            }
            EditorGUI.showMixedValue=false;
        }
        private void DrawRamp(string name)
        {
            var p=GetProperty(name);Vector4 v=p.vectorValue;
            EditorGUI.showMixedValue=p.hasMixedValue;EditorGUI.BeginChangeCheck();
            Vector2 range=EditorGUILayout.Vector2Field(Label("范围","Range"),new Vector2(v.x,v.y));
            bool invert=EditorGUILayout.Toggle(Label("反转","Invert"),v.z>.5f);
            float power=EditorGUILayout.FloatField(Label("曲线","Power"),v.w);
            if(EditorGUI.EndChangeCheck()){MaterialEditor.RegisterPropertyChangeUndo("Ramp");p.vectorValue=new Vector4(range.x,range.y,invert?1:0,Mathf.Max(power,.0001f));}
            EditorGUI.showMixedValue=false;
        }
        private void ForEach(string undo,Action<Material> action)
        {
            Undo.RecordObjects(MaterialEditor.targets,undo);
            foreach(UnityEngine.Object target in MaterialEditor.targets)
            {
                var m=(Material)target;action(m);EffectMaterialUtility.Sync(m);EditorUtility.SetDirty(m);
            }
        }
        public override void ValidateMaterial(Material m){EffectMaterialUtility.Sync(m);}
        public override void AssignNewShaderToMaterial(Material m,Shader oldShader,Shader newShader)
        {
            bool migrate = oldShader != null && oldShader.name == EffectMaterialUtility.BuiltInShaderName;
            int queue = m.rawRenderQueue;
            string renderType = migrate ? m.GetTag("RenderType", false) : null;
            base.AssignNewShaderToMaterial(m,oldShader,newShader);
            if (!migrate)
            {
                EffectMaterialUtility.ApplyRenderMode(m,0);
                return;
            }

            m.renderQueue = queue;
            m.SetOverrideTag("RenderType", renderType);
            m.SetOverrideTag("VRCFallback", string.Empty);
            m.SetShaderPassEnabled("ForwardAdd", true); // Clear the disabled-pass entry carried from BIRP.
            EffectMaterialUtility.Sync(m);
        }
    }
}
