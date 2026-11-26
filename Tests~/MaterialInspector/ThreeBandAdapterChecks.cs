using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Explicit GPU fixture, copied to Assets/Editor of a disposable host; never auto-runs.
public static class ThreeBandAdapterChecks
{
    const int Size=64;
    const float SameTolerance=.004f, ContributionThreshold=.02f;
    static Report report;
    static string evidence;
    [Serializable] sealed class Sample { public string family,mode,name;public Color center;public float mean; }
    [Serializable] sealed class Comparison { public string family,mode,lobe;public bool expectedContribution,passed;public float maxDelta; }
    [Serializable] sealed class Report
    {
        public bool passed;public string unity,device,error;public int assertions;
        public List<Sample> samples=new();public List<Comparison> comparisons=new();
    }
    static void Need(bool ok,string message) { ++report.assertions;if(!ok)throw new InvalidOperationException("THREE_BAND_ADAPTER: "+message); }
    static void F(Material m,string name,float value) { if(m.HasProperty(name))m.SetFloat(name,value); }
    static void C(Material m,string name,Color value) { if(m.HasProperty(name))m.SetColor(name,value); }

    public static void Run()
    {
        string data=Application.dataPath.Replace('\\','/');
        if(!data.StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Disposable D:/Temp host only.");
        string output=Environment.GetEnvironmentVariable("HO_THREE_BAND_ADAPTER_REPORT");
        if(string.IsNullOrEmpty(output)||File.Exists(output))throw new InvalidOperationException("Set a fresh HO_THREE_BAND_ADAPTER_REPORT path.");
        output=Path.GetFullPath(output);
        if(!output.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("External D:/Temp report required.");
        evidence=Path.GetDirectoryName(output);Directory.CreateDirectory(evidence);
        report=new Report{unity=Application.unityVersion,device=SystemInfo.graphicsDeviceType.ToString()};
        bool oldAsync=ShaderUtil.allowAsyncCompilation;
        var oldAmbient=RenderSettings.ambientLight;var oldMode=RenderSettings.ambientMode;
        float oldAmbientIntensity=RenderSettings.ambientIntensity,oldReflection=RenderSettings.reflectionIntensity;
        var oldSky=RenderSettings.skybox;bool oldFog=RenderSettings.fog;
        try
        {
            Need(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"a real graphics device is required");
            ShaderUtil.allowAsyncCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.black;
            RenderSettings.ambientIntensity=0;RenderSettings.reflectionIntensity=0;RenderSettings.skybox=null;RenderSettings.fog=false;
            using(var fixture=new Fixture("Cloth","Ho/Cloth/URP/Cloth",
                "HoShader.ClothURP.Editor.ClothMaterialUtility, HoShader.ClothURP.Editor"))Check(fixture);
            using(var fixture=new Fixture("Environment","Ho/Environment/URP/Lit",
                "HoShader.EnvironmentURP.Editor.EnvironmentMaterialUtility, HoShader.EnvironmentURP.Editor"))Check(fixture);
            report.passed=true;
        }
        catch(Exception error){report.error=error.ToString();throw;}
        finally
        {
            ShaderUtil.allowAsyncCompilation=oldAsync;
            RenderSettings.ambientMode=oldMode;RenderSettings.ambientLight=oldAmbient;RenderSettings.ambientIntensity=oldAmbientIntensity;
            RenderSettings.reflectionIntensity=oldReflection;RenderSettings.skybox=oldSky;RenderSettings.fog=oldFog;
            File.WriteAllText(output,JsonUtility.ToJson(report,true));
        }
        Debug.Log("THREE_BAND_ADAPTER_GPU_OK comparisons="+report.comparisons.Count+" assertions="+report.assertions);
    }
    static void Check(Fixture f)
    {
        foreach(var mode in new[]{LightRenderingMode.PerVertex,LightRenderingMode.PerPixel})
        {
            f.Mode(mode);f.Point.enabled=true;f.Point.transform.position=new Vector3(0,0,-2);
            f.LobesOff();f.Draw("warmup");
            Color[] lit=f.Draw("additional-present");f.Point.enabled=false;
            Compare(f,"additional light positive control",f.Draw("additional-absent"),lit,true);
            f.Point.enabled=true;
            Toggle(f,"specular",mode==LightRenderingMode.PerPixel);
            f.Point.transform.position=new Vector3(0,0,f.Family=="Cloth"?2:-2);
            Toggle(f,"backlight",f.Family=="Cloth"&&mode==LightRenderingMode.PerPixel);
        }
        if(f.Family=="Environment")
        {
            // Environment backlight is main-light-only in both additional-light modes.
            // A directional positive control prevents an inactive keyword from making invariance vacuous.
            f.Point.enabled=false;f.Main.enabled=true;RenderSettings.sun=f.Main;
            Toggle(f,"backlight",true);
            f.Main.enabled=false;RenderSettings.sun=null;
        }
        Need(!ShaderUtil.ShaderHasError(f.Material.shader),f.Family+" shader compile errors");
    }
    static void Toggle(Fixture f,string lobe,bool contribution)
    {
        f.LobesOff();Color[] off=f.Draw(lobe+"-off");
        if(lobe=="specular"){F(f.Material,"_UseSpecular",1);F(f.Material,"_SpecularHighlights",1);}
        else F(f.Material,"_UseBacklight",1);
        Color[] on=f.Draw(lobe+"-on");
        Compare(f,lobe+(f.Main.enabled?" main-light positive control":""),off,on,contribution);
        f.LobesOff();
    }
    static void Compare(Fixture f,string lobe,Color[] off,Color[] on,bool contribution)
    {
        float delta=0;
        for(int i=0;i<off.Length;++i)
            delta=Mathf.Max(delta,Mathf.Abs(on[i].r-off[i].r),Mathf.Abs(on[i].g-off[i].g),Mathf.Abs(on[i].b-off[i].b));
        bool passed=contribution?delta>ContributionThreshold:delta<=SameTolerance;
        report.comparisons.Add(new Comparison{family=f.Family,mode=f.CurrentMode.ToString(),lobe=lobe,
            expectedContribution=contribution,maxDelta=delta,passed=passed});
        Need(passed,f.Family+" "+f.CurrentMode+" "+lobe+" delta="+delta+" expected "+(contribution?"visible contribution":"no extra lobe"));
    }
    sealed class Fixture:IDisposable
    {
        public readonly string Family;public readonly Material Material;public readonly Light Point,Main;
        public LightRenderingMode CurrentMode {get;private set;}
        readonly List<Object> owned=new();readonly MethodInfo sync;
        readonly Camera camera;readonly RenderTexture target;readonly Texture2D readback;
        readonly UniversalRenderPipelineAsset pipeline;
        readonly RenderPipelineAsset oldDefault=GraphicsSettings.defaultRenderPipeline,oldQuality=QualitySettings.renderPipeline;
        readonly string oldTag=Shader.globalRenderPipeline;readonly Light oldSun=RenderSettings.sun;
        public Fixture(string family,string shaderName,string utility)
        {
            Family=family;var shader=Shader.Find(shaderName);Need(shader&&shader.isSupported,shaderName+" supported");
            sync=Type.GetType(utility,true).GetMethod("SyncMaterial",BindingFlags.Public|BindingFlags.Static,null,new[]{typeof(Material)},null);
            Need(sync!=null,utility+".SyncMaterial");
            var renderer=Own(ScriptableObject.CreateInstance<UniversalRendererData>());renderer.renderingMode=RenderingMode.Forward;
            pipeline=Own(UniversalRenderPipelineAsset.Create(renderer));pipeline.msaaSampleCount=1;
            using(var properties=new SerializedObject(pipeline))
            {
                properties.FindProperty("m_AdditionalLightsPerObjectLimit").intValue=8;
                properties.ApplyModifiedPropertiesWithoutUndo();
            }
            Material=Own(new Material(shader));
            foreach(string n in new[]{"_UseShadow","_AdditionalLightIntensity","_UseBacklight"})
                Need(Material.HasProperty(n),family+" has "+n);
            F(Material,"_UseShadow",1);F(Material,"_ShadowStrength",1);F(Material,"_ShadowAOInfluence",0);
            F(Material,"_ShadowMainStrength",0);F(Material,"_ShadowEnvStrength",0);F(Material,"_BackfaceForceShadow",0);
            F(Material,"_ShadowBorderRange",0);F(Material,"_ShadowReceive",0);F(Material,"_Shadow2ndReceive",0);F(Material,"_Shadow3rdReceive",0);
            C(Material,"_ShadowColor",new Color(.3f,.3f,.3f,1));C(Material,"_Shadow2ndColor",Color.clear);C(Material,"_Shadow3rdColor",Color.clear);
            C(Material,"_BaseColor",new Color(.25f,.25f,.25f,1));C(Material,"_EmissionColor",Color.black);
            F(Material,"_Metallic",0);F(Material,"_Smoothness",.45f);F(Material,"_SmoothnessMapScale",.45f);F(Material,"_Reflectance",.04f);
            F(Material,"_ApplySpecular",1);F(Material,"_SpecularStrength",1);F(Material,"_AdditionalLightIntensity",1);
            F(Material,"_MainLightStrength",1);F(Material,"_DiffuseLightLimit",0);F(Material,"_Cull",(float)CullMode.Off);
            foreach(string n in new[]{"_UseSilk","_UseMatCap","_UseRim","_UseLightRim","_UseEmission","_UseEnvironmentLighting",
                "_EnvironmentDiffuseStrength","_EnvironmentReflections","_EnvironmentReflectionStrength","_ProbeReflections","_UsePlanarReflection",
                "_UseAODarkening","_AOSource","_UseRealtimeAO","_UseHoShadowCast","_OutlineEnabled","_UseOutline"})F(Material,n,0);
            foreach(string n in new[]{"_ShadowStrengthMask","_ShadowReceiveMask"})Material.SetTexture(n,Texture2D.whiteTexture);
            foreach(string n in new[]{"_ShadowColorTex","_Shadow2ndColorTex","_Shadow3rdColorTex"})Material.SetTexture(n,null);
            C(Material,"_BacklightColor",new Color(2,2,2,1));F(Material,"_BacklightStrength",1);F(Material,"_BacklightWidth",1);
            F(Material,"_BacklightDirectivity",0);F(Material,"_BacklightViewStrength",0);F(Material,"_BacklightBackfaceMask",0);
            F(Material,"_BacklightReceiveShadow",0);F(Material,"_BacklightBorder",.35f);F(Material,"_BacklightBlur",.05f);
            var quad=Own(GameObject.CreatePrimitive(PrimitiveType.Quad));var mesh=quad.GetComponent<MeshRenderer>();
            mesh.sharedMaterial=Material;mesh.shadowCastingMode=ShadowCastingMode.Off;mesh.lightProbeUsage=LightProbeUsage.Off;
            mesh.reflectionProbeUsage=ReflectionProbeUsage.Off;
            Point=Own(new GameObject(family+" additional point")).AddComponent<Light>();
            Point.type=LightType.Point;Point.range=8;Point.intensity=12;Point.shadows=LightShadows.None;Point.renderMode=LightRenderMode.ForcePixel;
            Main=Own(new GameObject(family+" main positive control")).AddComponent<Light>();
            Main.type=LightType.Directional;Main.intensity=1;Main.shadows=LightShadows.None;Main.enabled=false;RenderSettings.sun=null;
            camera=Own(new GameObject(family+" adapter camera")).AddComponent<Camera>();
            camera.transform.position=new Vector3(0,0,-4);camera.orthographic=true;camera.orthographicSize=.6f;
            camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            camera.allowHDR=true;camera.allowMSAA=false;camera.nearClipPlane=.1f;camera.farClipPlane=20;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            target=Own(new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear));
            Need(target.Create(),"linear HDR target");readback=Own(new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true));
            LobesOff();
        }
        T Own<T>(T value)where T:Object{owned.Add(value);return value;}
        public void LobesOff(){F(Material,"_UseSpecular",0);F(Material,"_SpecularHighlights",0);F(Material,"_UseBacklight",0);}
        public void Mode(LightRenderingMode mode)
        {
            CurrentMode=mode;GraphicsSettings.defaultRenderPipeline=null;QualitySettings.renderPipeline=null;
            using(var properties=new SerializedObject(pipeline))
            {properties.FindProperty("m_AdditionalLightsRenderingMode").intValue=(int)mode;properties.ApplyModifiedPropertiesWithoutUndo();}
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;Shader.globalRenderPipeline="UniversalPipeline";
        }
        public Color[] Draw(string name)
        {
            sync.Invoke(null,new object[]{Material});
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
            Need(RenderPipeline.SupportsRenderRequest(camera,request),"URP render request");
            RenderPipeline.SubmitRenderRequest(camera,request);
            var previous=RenderTexture.active;
            try{RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply(false);}
            finally{RenderTexture.active=previous;}
            var patch=readback.GetPixels(Size/4,Size/4,Size/2,Size/2);
            Need(patch.All(c=>Mathf.Abs(c.a-1)<.005f&&float.IsFinite(c.r)&&float.IsFinite(c.g)&&float.IsFinite(c.b)),Family+" finite covered patch");
            report.samples.Add(new Sample{family=Family,mode=CurrentMode.ToString(),name=name,center=readback.GetPixel(Size/2,Size/2),
                mean=patch.Average(c=>(c.r+c.g+c.b)/3)});
            if(name!="warmup")
            {
                var png=new Texture2D(Size,Size,TextureFormat.RGBA32,false,false);
                try
                {
                    png.SetPixels(readback.GetPixels().Select(c=>c.gamma).ToArray());png.Apply(false);
                    File.WriteAllBytes(Path.Combine(evidence,Family+"-"+CurrentMode+"-"+(Main.enabled?"main-":"")+name+".png"),png.EncodeToPNG());
                }
                finally{Object.DestroyImmediate(png);}
            }
            return patch;
        }
        public void Dispose()
        {
            GraphicsSettings.defaultRenderPipeline=oldDefault;QualitySettings.renderPipeline=oldQuality;
            Shader.globalRenderPipeline=oldTag;RenderSettings.sun=oldSun;
            for(int i=owned.Count-1;i>=0;--i)if(owned[i])Object.DestroyImmediate(owned[i]);
        }
    }
}
