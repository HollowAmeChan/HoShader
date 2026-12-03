using System;
using System.Reflection;
using HoShader.SkinStylizedURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Copy with SkinMigrationSurfaceChecks.cs, SkinHoBufferReadback.cs and its
// depth probe into an isolated Linear host. Reuses their actual RendererList
// fixture only; this test never edits the Skin shader or its expectations.
public static class EyeSmoothnessChecks
{
    private static int checks;
    public static void Run()
    {
        Require(Application.isBatchMode&&QualitySettings.activeColorSpace==ColorSpace.Linear,"isolated Linear GPU host");
        bool priorAsync=ShaderUtil.allowAsyncCompilation;Light priorSun=RenderSettings.sun;
        Type type=typeof(SkinMigrationSurfaceChecks).GetNestedType("Fixture",BindingFlags.NonPublic);
        var fixture=(IDisposable)Activator.CreateInstance(type,new object[]{"Ho/Skin/URP/Eye"});
        var m=(Material)type.GetField("Material").GetValue(fixture);
        var map=(Texture2D)type.GetField("Smoothness").GetValue(fixture);
        var emission=(Texture2D)type.GetField("Emission").GetValue(fixture);
        var lightObject=new GameObject("Eye smoothness controlled light");var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.shadows=LightShadows.None;RenderSettings.sun=light;
        Pair[] Render(string mode)
        {
            // The shared MRT fixture filters the opaque queue. Route only its
            // private transparent branch draw through that filter; EyeRenderChecks
            // separately verifies real transparent queue ordering and blending.
            if(m.GetFloat("_SurfaceMode")>=1.5f)m.renderQueue=2500;
            var raw=(Array)type.GetMethod("Render").Invoke(fixture,new object[]{mode});var result=new Pair[raw.Length];
            for(int i=0;i<raw.Length;i++){object value=raw.GetValue(i);Type pixels=value.GetType();result[i]=new Pair((Color)pixels.GetField("Left").GetValue(value),(Color)pixels.GetField("Right").GetValue(value));}return result;
        }
        try
        {
            ShaderUtil.allowAsyncCompilation=false;
            Require(m.GetFloat("_Smoothness")==.65f&&m.GetFloat("_SmoothnessMapScale")==1,"legacy scalar and multiplier defaults");
            m.SetFloat("_UseSmoothnessMap",1);EyeShaderGUI.SyncMaterial(m);Require(m.GetFloat("_UseSmoothnessMap")==0,"public Sync clears stale assigned flag");
            m.SetFloat("_Cull",2);m.SetFloat("_EnvironmentDiffuse",0);m.SetFloat("_EnvironmentReflection",0);m.SetFloat("_OcclusionStrength",0);m.SetColor("_ShadowTint",Color.white);
            m.SetFloat("_Smoothness",.3f);var baseline=Render("HoGeometrySurfaceUnified");Near(baseline[2].Left.r,.7f,"unassigned scalar left");Near(baseline[2].Right.r,.7f,"unassigned scalar right");
            m.SetTexture("_BaseMap",(Texture2D)type.GetField("BaseMap").GetValue(fixture));m.SetTextureScale("_BaseMap",Vector2.zero);m.SetTextureOffset("_BaseMap",new Vector2(.75f,0));
            m.SetTexture("_EmissionMap",emission);m.SetFloat("_UseEmission",1);m.SetColor("_EmissionColor",new Color(.5f,1.2f,2,.4f));m.SetFloat("_EmissionMainStrength",.25f);
            var before=Render("HoGeometrySurfaceUnified");
            m.SetTexture("_SmoothnessMap",map);m.SetFloat("_SmoothnessMapScale",.6f);EyeShaderGUI.SyncMaterial(m);
            Require(m.GetFloat("_UseSmoothnessMap")==1,"public Sync derives assigned flag without changing scalar");
            var mapped=Render("HoGeometrySurfaceUnified");Near(mapped[2].Left.r,.88f,"R-map product left raw UV");Near(mapped[2].Right.r,.52f,"R-map product right independent of collapsed Base ST");
            Same(mapped[6].Left,before[6].Left,"mapped roughness preserves RGBA emission left");Same(mapped[6].Right,before[6].Right,"mapped roughness preserves dynamic-albedo emission right");
            m.SetFloat("_UseEmission",0);m.SetFloat("_SpecularStrength",1);
            foreach(int mode in new[]{0,1,2})
            {
                m.SetFloat("_SurfaceMode",mode);m.SetTexture("_CoverageMap",Texture2D.whiteTexture);m.SetColor("_BaseColor",new Color(1,1,1,.7f));EyeShaderGUI.SyncMaterial(m);
                for(int i=0;i<m.passCount;i++)ShaderUtil.CompilePass(m,i,true);
                Pair actual=Render("UniversalForwardOnly")[0];
                m.SetTexture("_SmoothnessMap",null);m.SetFloat("_Smoothness",.12f);EyeShaderGUI.SyncMaterial(m);Pair scalarLeft=Render("UniversalForwardOnly")[0];
                m.SetFloat("_Smoothness",.48f);Pair scalarRight=Render("UniversalForwardOnly")[0];
                Same(actual.Left,scalarLeft.Left,"Forward mapped left equals same-position scalar BRDF mode"+mode);
                Same(actual.Right,scalarRight.Right,"Forward mapped right equals same-position scalar BRDF mode"+mode);
                Require(Mathf.Abs(scalarLeft.Left.r-scalarRight.Left.r)>.0001f,"roughness changes actual visible BRDF mode"+mode);
                m.SetTexture("_SmoothnessMap",map);EyeShaderGUI.SyncMaterial(m);
            }
            m.SetFloat("_SurfaceMode",0);m.SetFloat("_Smoothness",.3f);m.SetTextureScale("_SmoothnessMap",Vector2.zero);m.SetTextureOffset("_SmoothnessMap",new Vector2(.75f,0));EyeShaderGUI.SyncMaterial(m);
            mapped=Render("HoGeometrySurfaceUnified");Near(mapped[2].Left.r,.52f,"own Smoothness ST collapse left");Near(mapped[2].Right.r,.52f,"own Smoothness ST collapse right");
            m.SetFloat("_SmoothnessMapScale",0);mapped=Render("HoGeometrySurfaceUnified");Near(mapped[2].Right.r,1,"zero map multiplier retained");
            m.SetTexture("_SmoothnessMap",null);EyeShaderGUI.SyncMaterial(m);mapped=Render("HoGeometrySurfaceUnified");Near(mapped[2].Left.r,.7f,"map removal restores preserved scalar");
            Require(m.GetFloat("_UseSmoothnessMap")==0&&m.GetFloat("_Smoothness")==.3f,"map removal derives flag only");
            Require(!ShaderUtil.ShaderHasError(m.shader),"all active Eye variants compile");
            Debug.Log("EYE_SMOOTHNESS_GPU_OK "+SystemInfo.graphicsDeviceType+" checks="+checks);
        }
        finally{fixture.Dispose();RenderSettings.sun=priorSun;Object.DestroyImmediate(lightObject);ShaderUtil.allowAsyncCompilation=priorAsync;}
    }
    private readonly struct Pair{internal readonly Color Left,Right;internal Pair(Color left,Color right){Left=left;Right=right;}}
    private static void Near(float a,float b,string label)=>Require(Mathf.Abs(a-b)<.006f,label+" actual="+a+" expected="+b);
    private static void Same(Color a,Color b,string label){Near(a.r,b.r,label+" R");Near(a.g,b.g,label+" G");Near(a.b,b.b,label+" B");Near(a.a,b.a,label+" A");}
    private static void Require(bool value,string label){checks++;if(!value)throw new InvalidOperationException(label);}
}
