using System;
using System.Collections.Generic;
using System.Reflection;
using HoShader.SkinStylizedURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

// Requires EyeRenderChecks.cs copied beside this file in a disposable GPU host.
public static class EyeRealtimeAOChecks
{
    private static int checks;
    public static void Run()
    {
        Require(Application.isBatchMode&&QualitySettings.activeColorSpace==ColorSpace.Linear,"isolated Linear GPU host");
        Type type=typeof(EyeRenderChecks).GetNestedType("Fixture",BindingFlags.NonPublic);
        var fixture=(IDisposable)Activator.CreateInstance(type,new object[]{Shader.Find("HoShader/Eye URP")});
        var m=(Material)type.GetField("Eye").GetValue(fixture);var owned=new List<Object>();
        float priorAvailable=Shader.GetGlobalFloat("_HoAOAvailable");Texture priorAO=Shader.GetGlobalTexture("_HoAOTexture");Light priorSun=RenderSettings.sun;
        var lightObject=new GameObject("Eye AO controlled direct light");owned.Add(lightObject);var light=lightObject.AddComponent<Light>();light.type=LightType.Directional;light.shadows=LightShadows.None;RenderSettings.sun=light;
        Texture2D Map(Color left,Color right){var t=new Texture2D(2,1,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};t.SetPixels(new[]{left,right});t.Apply(false);owned.Add(t);return t;}
        Pair Render(){object value=type.GetMethod("Render").Invoke(fixture,null);Type pixels=value.GetType();return new Pair((Color)pixels.GetField("Left").GetValue(value),(Color)pixels.GetField("Right").GetValue(value));}
        try
        {
            ShaderUtil.allowAsyncCompilation=false;EyeShaderGUI.SyncMaterial(m);
            Require(m.GetFloat("_RealtimeAOStrength")==1&&m.GetFloat("_RealtimeAOContrast")==1&&m.GetFloat("_RealtimeAOLevel")==0,"neutral remap defaults");
            Shader.SetGlobalFloat("_HoAOAvailable",0);Pair baseline=Render();Require(baseline.Right.r>.1f,"actual white-SH environment witness");
            m.SetFloat("_RealtimeAOContrast",4);m.SetFloat("_RealtimeAOLevel",1);Same(Render().Right,baseline.Right,"unavailable HoAO skips remap");
            m.SetFloat("_RealtimeAOContrast",1);m.SetFloat("_RealtimeAOLevel",0);
            Shader.SetGlobalTexture("_HoAOTexture",Map(new Color(.25f,1,1,1),new Color(.25f,0,0,0)));Shader.SetGlobalFloat("_HoAOAvailable",1);
            Same(Render().Right,Scaled(baseline.Right,.25f),"default white mask applies realtime visibility");
            m.SetTexture("_RealtimeAOMask",Map(new Color(0,1,1,1),new Color(1,0,0,0)));Pair masked=Render();
            Same(masked.Left,baseline.Left,"mask R0 disables HoAO despite other channels");Same(masked.Right,Scaled(baseline.Right,.25f),"mask R1 enables HoAO despite alpha0");
            m.SetFloat("_RealtimeAOStrength",.5f);Same(Render().Right,Scaled(baseline.Right,.625f),"strength weights visibility once");
            m.SetFloat("_RealtimeAOContrast",2);m.SetFloat("_RealtimeAOLevel",.1f);Same(Render().Right,Scaled(baseline.Right,.5f),"center contrast and subtractive level saturate before blend");
            m.SetFloat("_RealtimeAOContrast",0);m.SetFloat("_RealtimeAOLevel",0);Same(Render().Right,Scaled(baseline.Right,.625f),"zero contrast retains legacy contrast1 fallback");
            m.SetFloat("_RealtimeAOStrength",1);m.SetTextureScale("_BaseMap",Vector2.zero);m.SetTextureOffset("_BaseMap",new Vector2(.75f,0));
            masked=Render();Same(masked.Left,Scaled(baseline.Left,.25f),"mask shares transformed Base UV left");Same(masked.Right,Scaled(baseline.Right,.25f),"mask shares transformed Base UV right");
            m.SetTextureScale("_BaseMap",Vector2.one);m.SetTextureOffset("_BaseMap",Vector2.zero);m.SetFloat("_RealtimeAOStrength",.5f);
            m.SetTexture("_OcclusionMap",Map(new Color(.4f,0,0,1),new Color(.4f,0,0,1)));masked=Render();
            Same(masked.Left,Scaled(baseline.Left,.4f),"baked AO min with neutral mask");Same(masked.Right,Scaled(baseline.Right,.4f),"min(baked .4,realtime .625), not double multiplication");
            m.SetFloat("_EnvironmentDiffuse",0);m.SetFloat("_MainLightStrength",1);m.SetFloat("_OcclusionStrength",0);Shader.SetGlobalFloat("_HoAOAvailable",0);Pair direct=Render();
            Require(direct.Right.r>.1f,"actual direct-light witness");Shader.SetGlobalFloat("_HoAOAvailable",1);Same(Render().Right,direct.Right,"realtime AO does not darken native direct light");
            m.SetFloat("_MainLightStrength",0);m.SetFloat("_UseEmission",1);m.SetColor("_EmissionColor",new Color(.2f,.1f,.05f,1));
            Pair emission=Render();Same(emission.Right,new Color(.2f,.1f,.05f,1),"AO does not occlude radiance");Shader.SetGlobalFloat("_HoAOAvailable",0);Same(Render().Right,emission.Right,"emission independent of available HoAO");
            Require(!ShaderUtil.ShaderHasError(m.shader),"Eye forward variants compile");Debug.Log("EYE_REALTIME_AO_GPU_OK "+SystemInfo.graphicsDeviceType+" checks="+checks);
        }
        finally{fixture.Dispose();Shader.SetGlobalFloat("_HoAOAvailable",priorAvailable);Shader.SetGlobalTexture("_HoAOTexture",priorAO);RenderSettings.sun=priorSun;foreach(Object obj in owned)Object.DestroyImmediate(obj);}
    }
    private readonly struct Pair{internal readonly Color Left,Right;internal Pair(Color left,Color right){Left=left;Right=right;}}
    private static Color Scaled(Color c,float scale)=>new Color(c.r*scale,c.g*scale,c.b*scale,c.a);
    private static void Same(Color a,Color b,string label){Near(a.r,b.r,label+" R");Near(a.g,b.g,label+" G");Near(a.b,b.b,label+" B");Near(a.a,b.a,label+" A");}
    private static void Near(float a,float b,string label)=>Require(Mathf.Abs(a-b)<.004f,label+" actual="+a+" expected="+b);
    private static void Require(bool value,string label){checks++;if(!value)throw new InvalidOperationException(label);}
}
