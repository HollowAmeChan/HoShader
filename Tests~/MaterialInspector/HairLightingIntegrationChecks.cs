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

// Explicit disposable-host regression, with real camera rendering and GPU readback.
public static class HairLightingIntegrationChecks
{
    const int Size=96;
    [Serializable] sealed class Observation { public string name; public Color positive, negative; public float delta, error; }
    [Serializable] sealed class Report { public bool passed; public string unity, graphics, error; public int assertions; public List<Observation> observations=new(); }
    static Report report;
    static void Need(bool ok,string text){report.assertions++;if(!ok)throw new InvalidOperationException("HAIR_LIGHTING: "+text);}
    static float Difference(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
    static void Observe(string name,Color positive,Color negative,float error=0){report.observations.Add(new Observation{name=name,positive=positive,negative=negative,delta=Difference(positive,negative),error=error});}
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Disposable host required.");
        string output=Environment.GetEnvironmentVariable("HO_HAIR_LIGHTING_REPORT");
        if(string.IsNullOrEmpty(output)||!Path.IsPathRooted(output)||File.Exists(output))throw new InvalidOperationException("Fresh absolute report required.");
        if(Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Report must stay outside Assets.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));report=new Report{unity=Application.unityVersion,graphics=SystemInfo.graphicsDeviceType.ToString()};
        bool oldAsync=ShaderUtil.allowAsyncCompilation;
        try
        {
            Need(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"real GPU required");ShaderUtil.allowAsyncCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            using var f=new Fixture();var failures=new List<Exception>();
            void Check(Action check){try{check();}catch(Exception e){failures.Add(e);Debug.LogException(e);}}
            Check(f.RenderingLayers);Check(f.MainCookie);Check(f.AdditionalCookie);Check(f.Fog);
            foreach(string shader in new[]{"Ho/Hair/URP/Hair","Ho/Cloth/URP/Cloth"})foreach(int blend in new[]{0,1})Check(()=>f.MatCapMask(shader,blend));
            if(failures.Count>0)throw new AggregateException("Lighting groups failed; independent groups were still checked.",failures);
            report.passed=true;
        }
        catch(Exception e){report.error=e.ToString();throw;}
        finally{ShaderUtil.allowAsyncCompilation=oldAsync;File.WriteAllText(output,JsonUtility.ToJson(report,true));}
        Debug.Log("HAIR_LIGHTING_INTEGRATION_OK assertions="+report.assertions+" report="+output);
    }
    sealed class Fixture:IDisposable
    {
        readonly List<Object> objects=new();
        readonly RenderPipelineAsset previousDefault=GraphicsSettings.defaultRenderPipeline,previousQuality=QualitySettings.renderPipeline;
        readonly string previousTag=Shader.globalRenderPipeline;
        readonly AmbientMode oldAmbientMode=RenderSettings.ambientMode;readonly Color oldAmbient=RenderSettings.ambientLight;
        readonly SphericalHarmonicsL2 oldProbe=RenderSettings.ambientProbe;
        readonly float oldAmbientIntensity=RenderSettings.ambientIntensity,oldReflection=RenderSettings.reflectionIntensity;
        readonly Material oldSky=RenderSettings.skybox;readonly Light oldSun=RenderSettings.sun;
        readonly bool oldFog=RenderSettings.fog;readonly FogMode oldFogMode=RenderSettings.fogMode;
        readonly Color oldFogColor=RenderSettings.fogColor;
        readonly float oldFogStart=RenderSettings.fogStartDistance,oldFogEnd=RenderSettings.fogEndDistance,oldFogDensity=RenderSettings.fogDensity;
        readonly Camera camera;readonly Light key,spot;readonly MeshRenderer renderer;
        readonly RenderTexture target;readonly Texture2D readback,white,black,grey,split;
        readonly Material hair,cloth;Material material;
        T Own<T>(T value)where T:Object{objects.Add(value);return value;}
        public Fixture()
        {
            var rendererData=Own(ScriptableObject.CreateInstance<UniversalRendererData>());rendererData.renderingMode=RenderingMode.Forward;
            var pipeline=Own(UniversalRenderPipelineAsset.Create(rendererData));pipeline.msaaSampleCount=1;
            var settings=new SerializedObject(pipeline);
            settings.FindProperty("m_SupportsLightLayers").boolValue=true;settings.FindProperty("m_SupportsLightCookies").boolValue=true;
            settings.FindProperty("m_AdditionalLightsPerObjectLimit").intValue=8;
            settings.FindProperty("m_AdditionalLightsRenderingMode").intValue=(int)LightRenderingMode.PerPixel;settings.ApplyModifiedPropertiesWithoutUndo();
            Need(pipeline.useRenderingLayers,"private pipeline enables rendering layers");
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;Shader.globalRenderPipeline="UniversalPipeline";
            RenderSettings.skybox=null;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.black;
            RenderSettings.ambientIntensity=0;RenderSettings.reflectionIntensity=0;RenderSettings.fog=false;
            hair=Make("Ho/Hair/URP/Hair");cloth=Make("Ho/Cloth/URP/Cloth");
            var mesh=Own(new Mesh());mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};
            mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};
            mesh.normals=Enumerable.Repeat(Vector3.back,4).ToArray();mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray();mesh.RecalculateBounds();
            var go=Own(new GameObject("Lighting regression quad"));go.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=go.AddComponent<MeshRenderer>();renderer.renderingLayerMask=1u;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.lightProbeUsage=LightProbeUsage.Off;
            camera=Own(new GameObject("Lighting regression camera")).AddComponent<Camera>();camera.enabled=false;
            camera.transform.position=new Vector3(0,0,-3);camera.orthographic=true;camera.orthographicSize=1.2f;camera.aspect=1;
            camera.nearClipPlane=.1f;camera.farClipPlane=15;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.allowHDR=true;camera.allowMSAA=false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            key=Own(new GameObject("Lighting regression directional")).AddComponent<Light>();key.type=LightType.Directional;key.intensity=1;key.shadows=LightShadows.None;
            key.GetUniversalAdditionalLightData().renderingLayers=(RenderingLayerMask)1u;key.GetUniversalAdditionalLightData().lightCookieSize=Vector2.one*4;
            spot=Own(new GameObject("Lighting regression spot")).AddComponent<Light>();spot.type=LightType.Spot;
            spot.transform.position=new Vector3(0,0,-2);spot.spotAngle=100;spot.range=10;spot.intensity=5;spot.shadows=LightShadows.None;
            spot.GetUniversalAdditionalLightData().renderingLayers=(RenderingLayerMask)1u;
            target=Own(new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear));Need(target.Create(),"camera target created");
            readback=Own(new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true));
            white=Texture(Color.white);black=Texture(new Color(0,0,0,1));grey=Texture(new Color(.5f,.5f,.5f,1));
            split=Own(new Texture2D(2,1,TextureFormat.RGBAFloat,false,true));split.SetPixels(new[]{Color.black,Color.white});split.Apply();split.wrapMode=TextureWrapMode.Clamp;split.filterMode=FilterMode.Point;
            Reset(hair);
        }
        Material Make(string name){var shader=Shader.Find(name);Need(shader&&shader.isSupported,"shader available "+name);return Own(new Material(shader));}
        Texture2D Texture(Color color){var value=Own(new Texture2D(8,8,TextureFormat.RGBA32,false,true));value.SetPixels(Enumerable.Repeat(color,64).ToArray());value.Apply();value.wrapMode=TextureWrapMode.Clamp;value.filterMode=FilterMode.Point;return value;}
        void F(string name,float value){if(material.HasProperty(name))material.SetFloat(name,value);}
        void Reset(Material next)
        {
            material=next;renderer.sharedMaterial=material;renderer.renderingLayerMask=1u;
            foreach(string flag in new[]{"_UseShadow","_UseEnvironmentLighting","_UseSpecular","_UseMatCap","_UseRim","_UseLightRim","_UseEmission","_UseAODarkening","_UseBacklight","_HoTesionEnabled","_OutlineEnabled","_UseHoOIT","_AdditionalLightStrength","_AdditionalLightIntensity","_AOSource","_AOInput","_CardLineStrength"})F(flag,0);
            F("_MainLightStrength",1);F("_SurfaceMode",0);F("_MatCapStrength",.7f);F("_Metallic",0);F("_Smoothness",.5f);
            F("_PrimaryHighlightStrength",.7f);F("_PrimaryHighlightShift",0);F("_PrimaryHighlightWidth",.2f);F("_SecondaryHighlightStrength",0);
            F("_HairFlowStrength",0);F("_HairShiftStrength",0);F("_StrandAxis",0);F("_GSAAStrength",0);
            material.SetColor("_BaseColor",new Color(.35f,.45f,.55f,1));material.SetColor("_MatCapColor",new Color(.25f,.6f,1,.8f));
            material.SetTexture("_MatCapMap",white);material.SetTexture("_MatCapMask",white);material.SetTextureScale("_MatCapMask",Vector2.one);material.SetTextureOffset("_MatCapMask",Vector2.zero);
            key.enabled=true;key.cookie=null;key.color=Color.white;key.GetUniversalAdditionalLightData().renderingLayers=(RenderingLayerMask)1u;
            spot.enabled=false;spot.cookie=null;spot.color=Color.white;spot.GetUniversalAdditionalLightData().renderingLayers=(RenderingLayerMask)1u;
            RenderSettings.sun=key;RenderSettings.fog=false;
            string name=next==hair?"HoShader.HairURP.Editor.HairMaterialUtility":"HoShader.ClothURP.Editor.ClothMaterialUtility";
            var utility=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name,false)).First(t=>t!=null);
            utility.GetMethod(next==hair?"SyncSurfaceMode":"SyncMaterial",BindingFlags.Public|BindingFlags.Static).Invoke(null,new object[]{material});
        }
        Color Pixel(int x=Size/2,int y=Size/2)
        {
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};Need(RenderPipeline.SupportsRenderRequest(camera,request),"URP camera render request");
            RenderPipeline.SubmitRenderRequest(camera,request);var old=RenderTexture.active;
            try{RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply(false);return readback.GetPixel(x,y);}finally{RenderTexture.active=old;}
        }
        public void RenderingLayers()
        {
            foreach(bool specular in new[]{false,true})
            {
                Reset(hair);if(specular){material.SetColor("_BaseColor",Color.black);F("_UseSpecular",1);}
                key.GetUniversalAdditionalLightData().renderingLayers=(RenderingLayerMask)1u;_=Pixel();Color matching=Pixel();
                key.GetUniversalAdditionalLightData().renderingLayers=(RenderingLayerMask)2u;Color rejected=Pixel();
                key.enabled=false;Color absent=Pixel();Observe("Hair layers "+(specular?"specular":"diffuse"),matching,rejected,Difference(rejected,absent));
                Need(Difference(matching,rejected)>.04f,"matching layer lights "+(specular?"specular":"diffuse"));Need(Difference(rejected,absent)<.006f,"unmatched layer equals absent light");
            }
            Reset(hair);key.enabled=false;RenderSettings.sun=null;spot.enabled=true;F("_MainLightStrength",0);F("_AdditionalLightStrength",1);
            Color on=Pixel();spot.GetUniversalAdditionalLightData().renderingLayers=(RenderingLayerMask)2u;Color off=Pixel();spot.enabled=false;Color none=Pixel();
            Observe("Hair additional layer",on,off,Difference(off,none));Need(Difference(on,off)>.04f,"matching additional layer has contribution");Need(Difference(off,none)<.006f,"unmatched additional layer equals absent light");
        }
        public void MainCookie()
        {
            Reset(hair);key.cookie=white;_=Pixel();Color on=Pixel();key.cookie=black;Color off=Pixel();
            key.cookie=null;key.enabled=false;Color none=Pixel();Observe("Hair main cookie",on,off,Difference(off,none));
            Need(Difference(on,off)>.04f,"main cookie has visible effect");Need(Difference(off,none)<.01f,"black main cookie suppresses light");
        }
        public void AdditionalCookie()
        {
            Reset(hair);key.enabled=false;RenderSettings.sun=null;spot.enabled=true;F("_MainLightStrength",0);F("_AdditionalLightStrength",1);
            spot.cookie=white;_=Pixel();Color on=Pixel();spot.cookie=black;Color off=Pixel();spot.cookie=null;spot.enabled=false;Color none=Pixel();
            Observe("Hair additional cookie",on,off,Difference(off,none));Need(Difference(on,off)>.04f,"additional cookie has visible effect");Need(Difference(off,none)<.01f,"black additional cookie suppresses light");
        }
        public void Fog()
        {
            Reset(hair);Color unfogged=Pixel();RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogColor=Color.green;RenderSettings.fogStartDistance=0;RenderSettings.fogEndDistance=1;RenderSettings.fog=true;
            Color fogged=Pixel();Observe("Hair full linear fog",fogged,unfogged,Difference(fogged,RenderSettings.fogColor));
            Need(Difference(fogged,unfogged)>.1f,"scene fog affects Hair");Need(Difference(fogged,RenderSettings.fogColor)<.01f,"fully fogged Hair equals fog color");RenderSettings.fog=false;
        }
        public void MatCapMask(string shader,int blend)
        {
            Reset(shader.Contains("Hair")?hair:cloth);F("_UseMatCap",1);F("_MatCapBlend",blend);
            material.SetTexture("_MatCapMask",black);Color baseline=Pixel();material.SetTexture("_MatCapMask",white);Color full=Pixel();
            material.SetTexture("_MatCapMask",null);Color missing=Pixel();material.SetTexture("_MatCapMask",grey);Color half=Pixel();
            string label=(material==hair?"Hair":"Cloth")+" MatCap "+(blend==0?"Add":"Multiply");
            Observe(label+" white/black",full,baseline,Difference(full,missing));Need(Difference(full,baseline)>.025f,label+" nonempty positive contribution");Need(Difference(full,missing)<.006f,label+" missing mask equals white");
            Need(Difference(half,Color.Lerp(baseline,full,.5f))<.012f,label+" gray mask interpolates contribution");
            material.SetTexture("_MatCapMask",split);material.SetTextureOffset("_MatCapMask",Vector2.zero);Color left=Pixel(Size/4,Size/2);
            material.SetTextureOffset("_MatCapMask",new Vector2(.6f,0));Color shifted=Pixel(Size/4,Size/2);
            Observe(label+" mask ST",shifted,left);Need(Difference(left,baseline)<.008f,label+" split black texel uses raw surface UV");Need(Difference(shifted,full)<.008f,label+" mask ST selects white texel");
            Need(!ShaderUtil.ShaderHasError(material.shader),label+" shader compiles");
        }
        public void Dispose()
        {
            GraphicsSettings.defaultRenderPipeline=previousDefault;QualitySettings.renderPipeline=previousQuality;Shader.globalRenderPipeline=previousTag;
            RenderSettings.ambientMode=oldAmbientMode;RenderSettings.ambientLight=oldAmbient;RenderSettings.ambientProbe=oldProbe;RenderSettings.ambientIntensity=oldAmbientIntensity;
            RenderSettings.reflectionIntensity=oldReflection;RenderSettings.skybox=oldSky;RenderSettings.sun=oldSun;RenderSettings.fog=oldFog;
            RenderSettings.fogMode=oldFogMode;RenderSettings.fogColor=oldFogColor;RenderSettings.fogStartDistance=oldFogStart;RenderSettings.fogEndDistance=oldFogEnd;RenderSettings.fogDensity=oldFogDensity;
            for(int i=objects.Count-1;i>=0;i--)if(objects[i])Object.DestroyImmediate(objects[i]);
        }
    }
}
