using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Disposable-host integration: source defaults plus real Forward/ForwardAdd/shadow-map pixels.
public static class ThreeBandShadowChecks
{
    const int Size = 96;
    static int assertions;
    static Camera camera;
    static RenderTexture target;
    static Texture2D readback;
    static string evidence;
    static bool builtin;
    static UniversalRenderPipelineAsset activePipeline;
    [Serializable] sealed class Property { public string name = "", type = "", shaderDefault = ""; }
    [Serializable] sealed class Contract { public Property[] properties = Array.Empty<Property>(); }
    [Serializable] sealed class CaseResult { public string shader; public bool defaults, bands, additional, additionalVertex, cast, native; public int passes; }
    [Serializable] sealed class Result { public bool passed; public string unity, device, error; public int assertions; public List<CaseResult> cases = new(); }
    sealed class Case
    {
        public string shader, utility, method;
        public Case(string s,string u,string m="SyncMaterial") {shader=s;utility=u;method=m;}
    }
    static readonly Case[] Cases = {
        new("Ho/Effect/BIRP/Layered Toon","HoShader.EffectBIRP.Editor.EffectMaterialUtility, HoShader.EffectBIRP.Editor","Sync"),
        new("Ho/Cloth/URP/Cloth","HoShader.ClothURP.Editor.ClothMaterialUtility, HoShader.ClothURP.Editor"),
        new("Ho/Hair/URP/Hair","HoShader.HairURP.Editor.HairMaterialUtility, HoShader.HairURP.Editor","SyncSurfaceMode"),
        new("Ho/Skin/URP/Stylized","HoShader.SkinStylizedURP.Editor.SkinMaterialUtility, HoShader.SkinStylizedURP.Editor"),
        new("Ho/Skin/URP/Eye","HoShader.SkinStylizedURP.Editor.EyeMaterialUtility, HoShader.SkinStylizedURP.Editor"),
        new("Ho/Environment/URP/Lit","HoShader.EnvironmentURP.Editor.EnvironmentMaterialUtility, HoShader.EnvironmentURP.Editor"),
        new("Ho/Effect/URP/Layered Toon","HoShader.EffectURP.Editor.EffectMaterialUtility, HoShader.EffectURP.Editor","Sync"),
        new("Ho/Fur/URP/Fuzz","HoShader.FurURP.Editor.FurMaterialUtility, HoShader.FurURP.Editor","Validate"),
        new("Ho/Skin/URP/Commercial","HoShader.SkinURP.Editor.SkinMaterialUtility, HoShader.SkinURP.Editor","ValidateMaterial")
    };
    static void Need(bool value,string message) { ++assertions; if(!value) throw new InvalidOperationException("THREE_BAND: "+message); }
    static void F(Material m,string n,float v) {if(m.HasProperty(n))m.SetFloat(n,v);}
    static void C(Material m,string n,Color v) {if(m.HasProperty(n))m.SetColor(n,v);}
    static float Delta(Color a,Color b) => Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
    static void Sync(Case item,Material m)
    {
        var type=Type.GetType(item.utility,true);
        var method=type.GetMethod(item.method,BindingFlags.Public|BindingFlags.Static,null,new[]{typeof(Material)},null);
        Need(method!=null,item.utility+"."+item.method);
        method.Invoke(null,new object[]{m});
    }
    public static void Run()
    {
        Need(Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase),"private host only");
        string output=Environment.GetEnvironmentVariable("HO_THREE_BAND_REPORT");
        string contractPath=Environment.GetEnvironmentVariable("HO_THREE_BAND_PROPERTIES");
        Need(!string.IsNullOrEmpty(output)&&!File.Exists(output),"fresh report");
        evidence=Path.GetDirectoryName(output); Directory.CreateDirectory(evidence);
        var contract=JsonUtility.FromJson<Contract>(File.ReadAllText(contractPath));
        Need(contract.properties.Length==28,"28 agreed parameters");
        var result=new Result{unity=Application.unityVersion,device=SystemInfo.graphicsDeviceType.ToString()};
        var oldDefault=GraphicsSettings.defaultRenderPipeline; var oldQuality=QualitySettings.renderPipeline;
        string oldTag=Shader.globalRenderPipeline; bool oldAsync=ShaderUtil.allowAsyncCompilation;
        var oldShadows=QualitySettings.shadows; float oldDistance=QualitySettings.shadowDistance;
        UniversalRendererData renderer=null; UniversalRenderPipelineAsset pipeline=null;
        Light key=null;
        try
        {
            ShaderUtil.allowAsyncCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            RenderSettings.ambientMode=AmbientMode.Flat; RenderSettings.ambientLight=Color.black;
            RenderSettings.ambientIntensity=0;RenderSettings.reflectionIntensity=0;RenderSettings.skybox=null; RenderSettings.fog=false;
            QualitySettings.shadows=UnityEngine.ShadowQuality.All;QualitySettings.shadowDistance=25;
            target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            readback=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);
            camera=new GameObject("3band test camera").AddComponent<Camera>();
            camera.transform.position=new Vector3(0,0,-4);camera.orthographic=true;camera.orthographicSize=1.2f;
            camera.renderingPath=RenderingPath.Forward;
            camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            camera.allowHDR=true;camera.allowMSAA=false;camera.nearClipPlane=.1f;camera.farClipPlane=25;
            key=new GameObject("3band directional").AddComponent<Light>();key.type=LightType.Directional;
            key.color=Color.white;key.intensity=1;key.shadows=LightShadows.Hard;key.shadowBias=.001f;key.shadowNormalBias=0;
            RenderSettings.sun=key;
            renderer=ScriptableObject.CreateInstance<UniversalRendererData>();
            pipeline=UniversalRenderPipelineAsset.Create(renderer);pipeline.msaaSampleCount=1;pipeline.shadowDistance=25;pipeline.shadowCascadeCount=1;
            activePipeline=pipeline;
            var settings=new SerializedObject(pipeline);
            settings.FindProperty("m_MainLightShadowsSupported").boolValue=true;
            settings.FindProperty("m_AdditionalLightsRenderingMode").intValue=(int)LightRenderingMode.PerPixel;
            settings.FindProperty("m_AdditionalLightShadowsSupported").boolValue=true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            foreach(var item in Cases)
            {
                builtin=item.shader.Contains("/BIRP/");
                GraphicsSettings.defaultRenderPipeline=builtin?null:pipeline;QualitySettings.renderPipeline=builtin?null:pipeline;
                Shader.globalRenderPipeline=builtin?"":"UniversalPipeline";
                result.cases.Add(Check(item,contract,key));
            }
            result.passed=true;
        }
        catch(Exception ex) {result.error=ex.ToString();throw;}
        finally
        {
            result.assertions=assertions;File.WriteAllText(output,JsonUtility.ToJson(result,true));
            GraphicsSettings.defaultRenderPipeline=oldDefault;QualitySettings.renderPipeline=oldQuality;Shader.globalRenderPipeline=oldTag;
            ShaderUtil.allowAsyncCompilation=oldAsync;QualitySettings.shadows=oldShadows;QualitySettings.shadowDistance=oldDistance;
            if(key)Object.DestroyImmediate(key.gameObject);if(camera)Object.DestroyImmediate(camera.gameObject);
            if(pipeline)Object.DestroyImmediate(pipeline);if(renderer)Object.DestroyImmediate(renderer);
            if(target){target.Release();Object.DestroyImmediate(target);}if(readback)Object.DestroyImmediate(readback);
        }
        Debug.Log("THREE_BAND_GPU_OK shaders="+result.cases.Count+" assertions="+assertions);
    }
    static CaseResult Check(Case item,Contract contract,Light key)
    {
        var shader=Shader.Find(item.shader);Need(shader&&shader.isSupported,item.shader+" shader supported");
        var record=new CaseResult{shader=item.shader};
        var m=new Material(shader);var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);var receiver=quad.GetComponent<MeshRenderer>();
        receiver.sharedMaterial=m;receiver.shadowCastingMode=ShadowCastingMode.Off;
        GameObject blocker=null,pointObject=null;Material caster=null;
        var colorMap=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);
        try
        {
            foreach(var p in contract.properties)
            {
                int index=shader.FindPropertyIndex(p.name);Need(index>=0,item.shader+" "+p.name);
                string raw=p.shaderDefault.Trim();
                if(p.type=="Color")
                {
                    var values=raw.Trim('(',')').Split(',').Select(x=>float.Parse(x,CultureInfo.InvariantCulture)).ToArray();
                    var got=shader.GetPropertyDefaultVectorValue(index);
                    Need(Enumerable.Range(0,4).All(c=>Mathf.Abs(got[c]-values[c])<.000001f),item.shader+" exact default "+p.name);
                }
                else if(p.type=="2D")Need(shader.GetPropertyTextureDefaultName(index)==raw.Split('"')[1],item.shader+" texture default "+p.name);
                else Need(Mathf.Abs(shader.GetPropertyDefaultFloatValue(index)-float.Parse(raw,CultureInfo.InvariantCulture))<.000001f,item.shader+" scalar default "+p.name);
            }
            record.defaults=true;
            foreach(string retired in new[]{"_ShadowColorType","_ShadowMaskType","_ShadowFlatBorder","_ShadowFlatBlur","_ShadowStrengthMaskLOD","_ShadowBlurMask","_ShadowBlurMaskLOD"})
                Need(!m.HasProperty(retired),item.shader+" retired "+retired);
            foreach(string n in new[]{"_UseEmission","_OutlineEnabled","_UseOutline","_UseMatCap","_UseRim","_UseBacklight","_EnvironmentStrength","_EnvironmentDiffuseStrength","_EnvironmentReflectionStrength","_EnvironmentReflections","_IndirectStrength","_DirectSpecularStrength","_SpecularStrength","_PrimaryHighlightStrength","_SecondaryHighlightStrength","_AdditionalLightIntensity","_AdditionalLightStrength","_AmbientStrength","_LightMinLimit","_LightMin","_RootOcclusion","_SheenStrength","_TransmissionStrength","_EnableFuzz","_EnableFuzzLighting"})F(m,n,0);
            foreach(string n in new[]{"_Lighting","_UseLighting","_MainLightStrength","_Opacity","_ReceiveShadows","_ReceiveCastShadows","_ReceiveShadowStrength","_UseAdditionalLights"})F(m,n,1);
            F(m,"_LightMaxLimit",10);F(m,"_LightMax",10);F(m,"_SpecularHighlights",0);F(m,"_ShadowMode",1);F(m,"_ShadowAOInfluence",0);
            F(m,"_UseShadow",1);F(m,"_ShadowStrength",1);F(m,"_BackfaceForceShadow",0);F(m,"_ShadowMainStrength",0);F(m,"_ShadowEnvStrength",0);
            C(m,"_BaseColor",Color.white);C(m,"_Color",Color.white);C(m,"_MainLightColor",Color.clear);C(m,"_EmissionColor",Color.black);C(m,"_ShadowBorderColor",Color.black);
            C(m,"_ShadowColor",Color.red);C(m,"_Shadow2ndColor",Color.green);C(m,"_Shadow3rdColor",new Color(0,0,1,0));
            // Keep the real unassigned defaults: an explicit clear texture would hide fallback bugs.
            foreach(string n in new[]{"_ShadowColorTex","_Shadow2ndColorTex","_Shadow3rdColorTex"})m.SetTexture(n,null);
            m.SetTexture("_ShadowStrengthMask",Texture2D.whiteTexture);m.SetTexture("_ShadowReceiveMask",Texture2D.whiteTexture);
            F(m,"_ShadowReceive",0);F(m,"_Shadow2ndReceive",0);F(m,"_Shadow3rdReceive",0);F(m,"_ShadowBorderRange",0);
            Sync(item,m);key.enabled=true;RenderSettings.sun=key;
            Color At(float h,string name=null){key.transform.rotation=Quaternion.Euler(0,Mathf.Acos(Mathf.Clamp(2*h-1,-1,1))*Mathf.Rad2Deg,0);return Sample(item,m,name);}
            F(m,"_UseShadow",0);
            Color neutralFront=At(1,"shadow-off-front"), neutralBack=At(0,"shadow-off-back");
            Need(neutralFront.maxColorComponent>.01f && Delta(neutralFront,neutralBack)<.005f,
                item.shader+" disabled shadow is independent of NdotL, including a back-facing light");
            F(m,"_UseShadow",1);
            string normalMap = new[]{"_BumpMap","_NormalMap"}.FirstOrDefault(m.HasProperty);
            if(normalMap!=null)
            {
                var normalTexture=new Texture2D(1,1,TextureFormat.RGBA32,false,true);
                try
                {
                    normalTexture.SetPixel(0,0,new Color(.9f,.5f,.8f,1));normalTexture.Apply();
                    m.SetTexture(normalMap,normalTexture);F(m,"_BumpScale",1);F(m,"_NormalScale",1);
                    string[] strengths={"_ShadowNormalStrength","_Shadow2ndNormalStrength","_Shadow3rdNormalStrength"};
                    string[] borders={"_ShadowBorder","_Shadow2ndBorder","_Shadow3rdBorder"};
                    foreach(string n in new[]{"_ShadowBlur","_Shadow2ndBlur","_Shadow3rdBlur"})F(m,n,.05f);
                    for(int band=0;band<3;band++)
                    {
                        C(m,"_Shadow2ndColor",new Color(0,1,0,band>=1?1:0));
                        C(m,"_Shadow3rdColor",new Color(0,0,1,band>=2?1:0));
                        for(int n=0;n<3;n++){F(m,borders[n],n<band?1:.5f);F(m,strengths[n],0);}
                        Color meshOnly=At(.55f);
                        F(m,strengths[band],1);Color mappedNormal=At(.55f,"normal-band-"+band);
                        Need(Delta(meshOnly,mappedNormal)>.05f,item.shader+" band "+band+" independently consumes the normal map");
                    }
                }
                finally {m.SetTexture(normalMap,null);Object.DestroyImmediate(normalTexture);}
                foreach(string n in new[]{"_ShadowNormalStrength","_Shadow2ndNormalStrength","_Shadow3rdNormalStrength"})F(m,n,1);
                foreach(string n in new[]{"_ShadowBlur","_Shadow2ndBlur","_Shadow3rdBlur"})F(m,n,.1f);
                F(m,"_ShadowBorder",.5f);F(m,"_Shadow2ndBorder",.15f);F(m,"_Shadow3rdBorder",.25f);
                C(m,"_Shadow2ndColor",Color.green);C(m,"_Shadow3rdColor",new Color(0,0,1,0));
            }
            _=At(.8f);Color lit=At(.8f,"lit");Need(lit.maxColorComponent>.01f,item.shader+" lit baseline "+lit);
            Color first=At(.3f,"first");Pure(first,0,item.shader+" first band");
            Color second=At(0,"second");Pure(second,1,item.shader+" second band");
            C(m,"_Shadow3rdColor",Color.blue);Color third=At(0,"third");Pure(third,2,item.shader+" third band");record.bands=true;
            var slots=new[]{"_ShadowColorTex","_Shadow2ndColorTex","_Shadow3rdColorTex"};
            for(int band=0;band<3;++band)
            {
                C(m,"_Shadow3rdColor",new Color(0,0,1,band==2?1:0));
                float h=band==0?.3f:0;Color baseline=At(h);
                colorMap.SetPixel(0,0,new Color(.25f,.25f,.25f,1));colorMap.Apply();m.SetTexture(slots[band],colorMap);
                Color mapped=At(h);Pure(mapped,band,item.shader+" color map band "+band);
                Need(Mathf.Abs(mapped[band]/baseline[band]-.25f)<.025f,item.shader+" texture RGB replaces albedo "+band);
                colorMap.SetPixel(0,0,new Color(.25f,.25f,.25f,.5f));colorMap.Apply();
                Need(Mathf.Abs(At(h)[band]/baseline[band]-.625f)<.025f,item.shader+" texture alpha blends with albedo "+band);
                m.SetTexture(slots[band],null);Need(Delta(At(h),baseline)<.005f,item.shader+" removing color map restores albedo "+band);
            }
            C(m,"_Shadow3rdColor",new Color(0,0,1,0));
            F(m,"_AdditionalLightIntensity",1);F(m,"_AdditionalLightStrength",1);
            key.enabled=false;RenderSettings.sun=null;
            pointObject=new GameObject("3band point");var point=pointObject.AddComponent<Light>();point.type=LightType.Point;
            point.color=Color.white;point.intensity=12;point.range=8;point.shadows=LightShadows.None;point.transform.position=new Vector3(-1,0,.5f);
            _=Sample(item,m);Color additional=Sample(item,m,"additional");Pure(additional,0,item.shader+" additional light band");record.additional=true;
            if(!builtin)
            {
                AdditionalMode(LightRenderingMode.PerVertex);
                _=Sample(item,m);Pure(Sample(item,m,"additional-vertex"),0,item.shader+" vertex additional light band");
                AdditionalMode(LightRenderingMode.PerPixel);
            }
            record.additionalVertex=true;
            int oldPixelLights=QualitySettings.pixelLightCount;
            foreach(var mode in new[]{LightRenderingMode.PerPixel,LightRenderingMode.PerVertex})
            {
                if(!builtin)AdditionalMode(mode);
                else
                {
                    point.renderMode=mode==LightRenderingMode.PerVertex?LightRenderMode.ForceVertex:LightRenderMode.ForcePixel;
                    QualitySettings.pixelLightCount=mode==LightRenderingMode.PerVertex?0:Math.Max(oldPixelLights,1);
                    if(mode==LightRenderingMode.PerVertex)
                    {
                        F(m,"_UseShadow",1);point.transform.position=new Vector3(-1,0,.5f);_=Sample(item,m);
                        Pure(Sample(item,m,"builtin-vertex-band"),0,item.shader+" BIRP vertex-provided point lights retain their own band coordinates");
                    }
                }
                F(m,"_UseShadow",0);
                point.transform.position=new Vector3(-1,0,.5f);Color offBehind=Sample(item,m);
                point.transform.position=new Vector3(-1,0,-.5f);Color offFront=Sample(item,m);
                Need(offFront.maxColorComponent>.01f && Delta(offFront,offBehind)<.01f,
                    item.shader+" "+mode+" shadow-off additional diffuse has no Lambert fallback");
            }
            QualitySettings.pixelLightCount=oldPixelLights;point.renderMode=LightRenderMode.Auto;
            if(!builtin)AdditionalMode(LightRenderingMode.PerPixel);
            F(m,"_UseShadow",1);
            Object.DestroyImmediate(pointObject);pointObject=null;key.enabled=true;RenderSettings.sun=key;key.transform.rotation=Quaternion.identity;
            F(m,"_AdditionalLightIntensity",0);F(m,"_AdditionalLightStrength",0);
            var casterShader=Shader.Find(builtin?"Standard":"Universal Render Pipeline/Lit");Need(casterShader,"caster shader");caster=new Material(casterShader);
            blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);blocker.transform.position=new Vector3(0,0,-1);blocker.transform.localScale=Vector3.one*.7f;
            var blockerRenderer=blocker.GetComponent<MeshRenderer>();blockerRenderer.sharedMaterial=caster;blockerRenderer.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            _=Sample(item,m);Color ignored=Sample(item,m,"cast-ignored");Need(ignored.maxColorComponent>.01f,item.shader+" per-band receive0 keeps illumination");
            F(m,"_ShadowReceive",1);Color cast1=Sample(item,m,"cast-first");Pure(cast1,0,item.shader+" first receives cast");
            F(m,"_Shadow2ndReceive",1);Color cast2=Sample(item,m,"cast-second");Pure(cast2,1,item.shader+" second receives cast");
            F(m,"_Shadow3rdReceive",1);C(m,"_Shadow3rdColor",Color.blue);Color cast3=Sample(item,m,"cast-third");Pure(cast3,2,item.shader+" third receives cast");record.cast=true;
            F(m,"_UseShadow",0);
            Need(Delta(Sample(item,m,"shadow-off-occluded"),neutralFront)<.02f,item.shader+" disabled shadow ignores cast occlusion");
            F(m,"_UseShadow",1);
            string globalReceive=new[]{"_ReceiveCastShadows","_ReceiveShadows","_ReceiveShadowStrength"}.FirstOrDefault(m.HasProperty);
            if(globalReceive!=null)
            {
                F(m,globalReceive,0);Need(Delta(Sample(item,m,"cast-global-off"),ignored)<.015f,item.shader+" global reception bypasses band cast");
                F(m,globalReceive,1);
            }
            Object.DestroyImmediate(blocker);blocker=null;
            if(m.HasProperty("_ShadowMode"))
            {
                F(m,"_ShadowMode",0);F(m,"_UseShadow",0);
                Color nativeOffFront=At(1),nativeOffBack=At(0);
                Need(Delta(nativeOffFront,nativeOffBack)<.005f,item.shader+" Native shadow off is neutral too");
                key.transform.rotation=Quaternion.identity;
                F(m,"_ShadowMode",0);F(m,"_UseShadow",1);C(m,"_ShadowColor",Color.red);Color native=Sample(item,m);
                C(m,"_ShadowColor",Color.blue);F(m,"_ShadowBorder",.9f);F(m,"_ShadowStrength",.25f);
                Need(Delta(native,Sample(item,m))<.005f,item.shader+" Native mode ignores ThreeBand-only parameters");record.native=true;
            }
            else record.native=true;
            for(int pass=0;pass<m.passCount;++pass){ShaderUtil.CompilePass(m,pass,true);++record.passes;}
            Need(!ShaderUtil.ShaderHasError(shader),item.shader+" all active material passes compile");
            Debug.Log("THREE_BAND_CASE_OK "+item.shader+" passes="+record.passes);
            return record;
        }
        finally {if(pointObject)Object.DestroyImmediate(pointObject);if(blocker)Object.DestroyImmediate(blocker);if(caster)Object.DestroyImmediate(caster);Object.DestroyImmediate(quad);Object.DestroyImmediate(m);Object.DestroyImmediate(colorMap);}
    }
    static void Pure(Color value,int channel,string message)
    {
        float wanted=value[channel],other=Mathf.Max(value[(channel+1)%3],value[(channel+2)%3]);
        Need(wanted>.001f && other<Mathf.Max(.003f,wanted*.03f),message+" "+value);
    }
    static void AdditionalMode(LightRenderingMode mode)
    {
        GraphicsSettings.defaultRenderPipeline=null;QualitySettings.renderPipeline=null;
        var settings=new SerializedObject(activePipeline);
        settings.FindProperty("m_AdditionalLightsRenderingMode").intValue=(int)mode;
        settings.ApplyModifiedPropertiesWithoutUndo();
        GraphicsSettings.defaultRenderPipeline=activePipeline;QualitySettings.renderPipeline=activePipeline;
        Shader.globalRenderPipeline="UniversalPipeline";
    }
    static Color Sample(Case item,Material m,string name=null)
    {
        Sync(item,m);
        if(builtin){camera.targetTexture=target;camera.Render();camera.targetTexture=null;}
        else
        {
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
            Need(RenderPipeline.SupportsRenderRequest(camera,request),"URP render request");RenderPipeline.SubmitRenderRequest(camera,request);
        }
        var old=RenderTexture.active;
        try{RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply(false);}
        finally{RenderTexture.active=old;}
        if(name!=null)
        {
            var png=new Texture2D(Size,Size,TextureFormat.RGBA32,false,false);
            try{png.SetPixels(readback.GetPixels().Select(c=>c.gamma).ToArray());png.Apply(false);File.WriteAllBytes(Path.Combine(evidence,item.shader.Replace('/','_').Replace(' ','_')+"-"+name+".png"),png.EncodeToPNG());}
            finally{Object.DestroyImmediate(png);}
        }
        return readback.GetPixel(Size/2,Size/2);
    }
}
