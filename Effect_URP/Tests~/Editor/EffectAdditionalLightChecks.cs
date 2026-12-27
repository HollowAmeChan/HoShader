using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.EffectURP.Editor;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Explicit camera/GPU regression. Copy into a disposable host, never a live project.
public static class EffectAdditionalLightChecks
{
    const int Size = 64;
    const float Tolerance = .006f;
    static Report report;
    [Serializable] sealed class Observation { public string mode, path, check; public Color actual, reference; public float error; }
    [Serializable] sealed class Report
    {
        public bool passed; public string unity, graphics, error; public int assertions, compiledVariants;
        public List<Observation> observations = new();
    }
    static void Need(bool ok, string message)
    { ++report.assertions; if (!ok) throw new InvalidOperationException("EFFECT_ADDITIONAL_LIGHT: " + message); }
    static float Delta(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
    static void Same(Fixture f, string path, string check, Color actual, Color reference)
    {
        float error = Delta(actual, reference);
        report.observations.Add(new Observation { mode=f.Mode, path=path, check=check, actual=actual, reference=reference, error=error });
        Need(error < Tolerance, f.Mode + " " + path + " " + check + " error=" + error + " actual=" + actual + " reference=" + reference);
    }
    public static void Run()
    {
        string assets = Path.GetFullPath(Application.dataPath).Replace('\\','/');
        if (!assets.StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Disposable D:/Temp host only.");
        string output = Environment.GetEnvironmentVariable("HO_EFFECT_ADDITIONAL_REPORT");
        if (string.IsNullOrEmpty(output) || !Path.IsPathRooted(output) || File.Exists(output) ||
            Path.GetFullPath(output).Replace('\\','/').StartsWith(assets + "/",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Fresh absolute HO_EFFECT_ADDITIONAL_REPORT outside Assets required.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        report = new Report { unity=Application.unityVersion, graphics=SystemInfo.graphicsDeviceType.ToString() };
        bool oldAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            Need(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "real graphics device");
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            CompileVariants();
            foreach (string mode in new[] { "ForwardPixel", "ForwardVertex", "ForwardPlus" })
            {
                using var fixture = new Fixture(mode);
                Check(fixture);
            }
            report.passed = true;
        }
        catch (Exception error) { report.error=error.ToString(); throw; }
        finally { ShaderUtil.allowAsyncCompilation=oldAsync; File.WriteAllText(output,JsonUtility.ToJson(report,true)); }
        Debug.Log("EFFECT_ADDITIONAL_LIGHT_OK assertions=" + report.assertions + " report=" + output);
    }
    static void CompileVariants()
    {
        var shader=Shader.Find(EffectMaterialUtility.ShaderName); Need(shader,"Effect shader installed");
        var subshader=ShaderUtil.GetShaderData(shader).GetSubshader(0);
        foreach (string passName in new[] { "FORWARD", "OUTLINE" })
        foreach (string mode in new[] { "pixel", "vertex", "cluster" })
        foreach (bool managed in passName=="FORWARD" ? new[] { false,true } : new[] { false })
        {
            var keywords=new List<string> { mode=="vertex"?"_ADDITIONAL_LIGHTS_VERTEX":"_ADDITIONAL_LIGHTS",
                "_MAIN_LIGHT_SHADOWS", "_ADDITIONAL_LIGHT_SHADOWS", "_LIGHT_COOKIES", "_LIGHT_LAYERS",
                "_EFFECT_LAYER2", "_EFFECT_LAYER3", "_EFFECT_LAYER4", "_EFFECT_LAYER5" };
            if (mode=="cluster") keywords.Add("_CLUSTER_LIGHT_LOOP");
            if (passName=="FORWARD") keywords.Add("_EFFECT_MATCAP");
            if (managed) keywords.Add("_EFFECT_SCREEN_SHADOW_SURFACE");
            var pass=Enumerable.Range(0,subshader.PassCount).Select(subshader.GetPass).Single(p=>p.Name==passName);
            var result=pass.CompileVariant(ShaderType.Fragment,keywords.ToArray(),ShaderCompilerPlatform.D3D,BuildTarget.StandaloneWindows64,true);
            Need(result.Success && result.ShaderData?.Length>0,passName+" "+mode+" shadow/cookie/layer variant managed="+managed);
            ++report.compiledVariants;
        }
    }
    static void Check(Fixture f)
    {
        Color body = Color.clear;
        foreach (string path in new[] { "Body", "Outline", "MatCap" })
        {
            f.Reset(path); f.Point.enabled=false;
            Same(f,path,"no lights",f.Pixel(),Color.black);
            f.Point.enabled=true; Color lit=f.Pixel();
            Need(lit.maxColorComponent > .04f,f.Mode + " " + path + " positive point-light contribution");
            if (path=="Body") body=lit; else Same(f,path,"matches body point light",lit,body);

            string flag=path=="Body" ? "_Lighting" : path=="Outline" ? "_OutlineLighting" : "_MatCapEnableLighting";
            f.F(flag,0); Color offLit=f.Pixel(); f.Point.enabled=false;
            Same(f,path,"independent lighting OFF",f.Pixel(),offLit);
            f.F(flag,1); f.Point.enabled=true;
            if (path!="Body")
            {
                f.F("_Lighting",1); Color bodyFlagOn=f.Pixel(); f.F("_Lighting",0);
                Same(f,path,"independent of body lighting flag",f.Pixel(),bodyFlagOn);
            }

            f.F("_AdditionalLightStrength",0);
            Same(f,path,"additional strength zero",f.Pixel(),Color.black);
            f.F("_AdditionalLightStrength",.5f);
            Same(f,path,"additional strength half",f.Pixel(),lit*.5f);
            f.F("_AdditionalLightStrength",1);
            f.F("_AdditionalLightSaturation",0); Color gray=f.Pixel();
            Need(Mathf.Abs(gray.r-gray.g)<Tolerance && Mathf.Abs(gray.g-gray.b)<Tolerance,f.Mode + " " + path + " saturation zero");
            f.F("_AdditionalLightSaturation",1);

            f.Point.intensity=120; f.F("_AdditionalLightLimit",.08f);
            Need(Mathf.Abs(f.Pixel().maxColorComponent-.08f)<Tolerance,f.Mode + " " + path + " HDR group peak limit");
            f.Point.intensity=5; f.F("_AdditionalLightLimit",0);
            f.Point.range=1;
            Same(f,path,"point range attenuation",f.Pixel(),Color.black); f.Point.range=8;
            if (f.Mode!="ForwardVertex")
            {
                f.Layer(f.Point,2); Same(f,path,"rendering layer rejection",f.Pixel(),Color.black); f.Layer(f.Point,1);
            }

            f.Point.enabled=false; f.Spot.enabled=true; f.Spot.cookie=f.White;
            Color spot=f.Pixel(); Need(spot.maxColorComponent>.04f,f.Mode + " " + path + " positive spot contribution");
            f.Spot.cookie=f.Black;
            Same(f,path,"black spot cookie",f.Pixel(),Color.black); f.Spot.cookie=null;
            if (f.Mode!="ForwardVertex")
            {
                f.NativeShadowControl=true; f.F("_UseShadow",1); f.F("_OutlineShadow",1); f.F("_MatCapShadowMask",1);
                f.Spot.shadows=LightShadows.Hard; f.Blocker.enabled=false;
                Color unoccluded=f.Pixel(); Need(unoccluded.maxColorComponent>.04f,f.Mode+" "+path+" native shadow positive control");
                f.Blocker.enabled=true; Color occluded=f.Pixel();
                Same(f,path,"native spot shadow occlusion",occluded,Color.black);
                f.F("_ShadowReceive",0);
                Same(f,path,"native cast receive OFF",f.Pixel(),unoccluded);
                f.Blocker.enabled=false; f.Spot.shadows=LightShadows.None; f.NativeShadowControl=false;
                f.F("_UseShadow",0); f.F("_OutlineShadow",0); f.F("_MatCapShadowMask",0); f.F("_ShadowReceive",1);
            }
            f.Spot.enabled=false; f.Point.enabled=true;

            f.F("_UseShadow",1); f.F("_OutlineShadow",1); f.F("_MatCapShadowMask",1);
            Color front=f.Pixel(); Need(front.maxColorComponent>.04f,f.Mode + " " + path + " own front-light band survives dark main band");
            f.Point.transform.position=new Vector3(0,0,2);
            Same(f,path,"own back-light band",f.Pixel(),Color.black);
            if (path=="Outline") f.F("_OutlineShadow",0);
            else if (path=="MatCap") f.F("_MatCapShadowMask",0);
            else f.F("_UseShadow",0);
            Same(f,path,"independent shadow control",f.Pixel(),lit);
        }
        Color multiBody=Color.clear;
        foreach (string path in new[] { "Body", "Outline", "MatCap" })
        {
            f.Reset(path); f.Spot.enabled=true; f.Spot.color=new Color(.1f,.4f,1);
            Color multiple=f.Pixel();
            if(path=="Body") multiBody=multiple;
            else Same(f,path,"multiple lights sum matches body",multiple,multiBody);
            f.F("_AdditionalLightLimit",.08f);
            Color limited=f.Pixel();
            Same(f,path,"multiple lights limited as one group",limited,multiBody*(.08f/multiBody.maxColorComponent));
        }
        f.Reset("MatCap"); f.Spot.enabled=true; f.Spot.color=new Color(.1f,.4f,1);
        var baseColor=new Color(.8f,.5f,.2f,1); f.Material.SetColor("_Color",baseColor); f.F("_MatCapBlendMode",2);
        Same(f,"MatCap","Multiply blends once after light sum",f.Pixel(),baseColor*multiBody);
        if (f.Mode=="ForwardPlus")
        {
            Color reference=Color.clear;
            foreach (string path in new[] { "Body", "Outline", "MatCap" })
            {
                f.Reset(path); f.Point.enabled=false; f.Main.enabled=true; f.Layer(f.Main,2);
                RenderSettings.sun=f.Main; f.Fill.enabled=true;
                Color lit=f.Pixel(); Need(lit.maxColorComponent>.04f,"ForwardPlus " + path + " additional directional contribution");
                if (path=="Body") reference=lit; else Same(f,path,"matches body additional directional",lit,reference);
                f.Fill.enabled=false; Same(f,path,"additional directional OFF",f.Pixel(),Color.black);
            }
        }
        Need(!ShaderUtil.ShaderHasError(f.Material.shader),f.Mode + " shader has no errors");
    }
    sealed class Fixture : IDisposable
    {
        public readonly string Mode;
        public readonly Material Material;
        public readonly Light Point, Spot, Main, Fill;
        public readonly Texture2D White, Black;
        public readonly MeshRenderer Blocker;
        public bool NativeShadowControl;
        readonly List<Object> owned = new();
        readonly RenderPipelineAsset oldDefault=GraphicsSettings.defaultRenderPipeline, oldQuality=QualitySettings.renderPipeline;
        readonly string oldTag=Shader.globalRenderPipeline;
        readonly AmbientMode oldAmbientMode=RenderSettings.ambientMode;
        readonly Color oldAmbient=RenderSettings.ambientLight;
        readonly SphericalHarmonicsL2 oldProbe=RenderSettings.ambientProbe;
        readonly float oldIntensity=RenderSettings.ambientIntensity, oldReflection=RenderSettings.reflectionIntensity;
        readonly Material oldSky=RenderSettings.skybox;
        readonly Light oldSun=RenderSettings.sun;
        readonly bool oldFog=RenderSettings.fog;
        readonly Camera camera; readonly RenderTexture target; readonly Texture2D readback;
        public Fixture(string mode)
        {
            Mode=mode;
            var rendererData=Own(ScriptableObject.CreateInstance<UniversalRendererData>());
            rendererData.renderingMode=mode=="ForwardPlus" ? RenderingMode.ForwardPlus : RenderingMode.Forward;
            var pipeline=Own(UniversalRenderPipelineAsset.Create(rendererData)); pipeline.msaaSampleCount=1;
            using (var settings=new SerializedObject(pipeline))
            {
                settings.FindProperty("m_SupportsLightLayers").boolValue=true;
                settings.FindProperty("m_SupportsLightCookies").boolValue=true;
                settings.FindProperty("m_AdditionalLightsPerObjectLimit").intValue=8;
                settings.FindProperty("m_AdditionalLightShadowsSupported").boolValue=true;
                settings.FindProperty("m_AdditionalLightsShadowmapResolution").intValue=1024;
                settings.FindProperty("m_AdditionalLightsRenderingMode").intValue=(int)(mode=="ForwardVertex" ? LightRenderingMode.PerVertex : LightRenderingMode.PerPixel);
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            GraphicsSettings.defaultRenderPipeline=pipeline; QualitySettings.renderPipeline=pipeline; Shader.globalRenderPipeline="UniversalPipeline";
            RenderSettings.skybox=null; RenderSettings.sun=null; RenderSettings.fog=false;
            RenderSettings.ambientMode=AmbientMode.Flat; RenderSettings.ambientLight=Color.black;
            RenderSettings.ambientIntensity=0; RenderSettings.ambientProbe=new SphericalHarmonicsL2(); RenderSettings.reflectionIntensity=0;
            var shader=Shader.Find(EffectMaterialUtility.ShaderName); Need(shader && shader.isSupported,"installed Effect shader");
            Material=Own(new Material(shader));
            var mesh=Own(new Mesh());
            mesh.vertices=new[] { new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0) };
            mesh.triangles=new[] { 0,1,2,0,2,3 }; mesh.uv=new[] { Vector2.zero,Vector2.up,Vector2.one,Vector2.right };
            mesh.normals=Enumerable.Repeat(Vector3.back,4).ToArray(); mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray(); mesh.RecalculateBounds();
            var quad=Own(new GameObject("Effect additional-light test quad")); quad.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=quad.AddComponent<MeshRenderer>(); renderer.sharedMaterial=Material; renderer.renderingLayerMask=1;
            renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.lightProbeUsage=LightProbeUsage.Off; renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            var blocker=Own(new GameObject("Effect test native-shadow blocker")); blocker.AddComponent<MeshFilter>().sharedMesh=mesh;
            blocker.transform.position=new Vector3(0,0,-1); blocker.transform.localScale=Vector3.one*.35f;
            Blocker=blocker.AddComponent<MeshRenderer>(); Blocker.sharedMaterial=Material; Blocker.renderingLayerMask=1;
            Blocker.shadowCastingMode=ShadowCastingMode.ShadowsOnly; Blocker.enabled=false;
            camera=Own(new GameObject("Effect additional-light test camera")).AddComponent<Camera>(); camera.enabled=false;
            camera.transform.position=new Vector3(0,0,-3); camera.orthographic=true; camera.orthographicSize=1.2f; camera.aspect=1;
            camera.nearClipPlane=.1f; camera.farClipPlane=15; camera.allowHDR=true; camera.allowMSAA=false;
            camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=Color.black;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            Point=MakeLight(LightType.Point); Spot=MakeLight(LightType.Spot);
            Main=MakeLight(LightType.Directional); Fill=MakeLight(LightType.Directional);
            Main.intensity=10; Fill.intensity=1; Fill.color=new Color(.1f,.4f,1);
            White=Texture(Color.white); Black=Texture(new Color(0,0,0,1));
            target=Own(new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)); Need(target.Create(),"HDR target created");
            readback=Own(new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true));
        }
        T Own<T>(T value) where T:Object { owned.Add(value); return value; }
        Texture2D Texture(Color color)
        { var texture=Own(new Texture2D(8,8,TextureFormat.RGBA32,false,true)); texture.SetPixels(Enumerable.Repeat(color,64).ToArray()); texture.Apply(); return texture; }
        Light MakeLight(LightType type)
        {
            var light=Own(new GameObject("Effect test "+type)).AddComponent<Light>(); light.type=type;
            light.transform.position=new Vector3(0,0,-2); light.color=new Color(1,.25f,.1f); light.intensity=5; light.range=8;
            light.spotAngle=100; light.innerSpotAngle=80; light.shadows=LightShadows.None; light.renderMode=LightRenderMode.ForcePixel;
            Layer(light,1); light.enabled=false; return light;
        }
        public void Layer(Light light,uint mask) => light.GetUniversalAdditionalLightData().renderingLayers=(RenderingLayerMask)mask;
        public void F(string name,float value) { Need(Material.HasProperty(name),"existing material input "+name); Material.SetFloat(name,value); }
        public void Reset(string path)
        {
            foreach (string flag in new[] { "_UseShadow","_UseRim","_AOStrength","_AODarken","_EnableOutline","_UseMatCap","_OutlineShadow","_AmbientStrength","_LightMin" }) F(flag,0);
            F("_LightMax",10); F("_Lighting",path=="Body"?1:0); F("_AdditionalLightStrength",1); F("_AdditionalLightSaturation",1); F("_AdditionalLightLimit",0);
            F("_RenderMode",0); F("_SurfaceEnabled",path=="Outline"?0:1); F("_ZWrite",1); F("_Opacity",1); F("_Cull",0); F("_ZTest",4);
            F("_StencilComp",8); F("_StencilPass",0); F("_OutlineStencilComp",8); F("_OutlineStencilPass",0);
            F("_MainWeight",1); F("_MainBlend",0); F("_MainMapping",0); F("_MainColorMode",0);
            F("_SrcBlend",1); F("_DstBlend",0); F("_BlendOp",0);
            F("_OutlineLighting",path=="Outline"?1:0); F("_OutlineWidth",0); F("_OutlineDeleteZero",0); F("_OutlineCull",0); F("_OutlineZWrite",1); F("_OutlineZTest",4);
            F("_OutlineZBias",0); F("_OutlineVertexColorMode",0); F("_EnableOutline",path=="Outline"?1:0);
            F("_UseMatCap",path=="MatCap"?1:0); F("_MatCapBlend",1); F("_MatCapBlendMode",0); F("_MatCapEnableLighting",1);
            F("_MatCapShadowMask",0); F("_MatCapMainStrength",0); F("_MatCapBackfaceMask",0);
            F("_ShadowStrength",1); F("_ShadowAOInfluence",0); F("_ShadowMainStrength",0); F("_ShadowEnvStrength",0); F("_BackfaceForceShadow",0);
            F("_ShadowBorder",.75f); F("_ShadowBlur",.1f); F("_ShadowBorderRange",0); F("_ShadowReceive",1);
            Material.SetColor("_ShadowColor",Color.black); Material.SetColor("_Shadow2ndColor",Color.clear); Material.SetColor("_Shadow3rdColor",Color.clear);
            foreach (string tex in new[] { "_MainTex","_MainMask","_OutlineTex","_OutlineWidthMask","_MatCapTex","_MatCapBlendMask","_ShadowStrengthMask","_ShadowReceiveMask" }) Material.SetTexture(tex,White);
            var tint=new Color(.3f,.3f,.3f,1); Material.SetColor("_Color",path=="MatCap"?Color.black:tint);
            Material.SetColor("_OutlineColor",tint); Material.SetColor("_MatCapColor",tint);
            for (int layer=2;layer<=5;++layer) F("_Layer"+layer+"Enabled",0);
            Point.transform.position=new Vector3(0,0,-2); Point.intensity=5; Point.range=8; Point.enabled=true; Layer(Point,1);
            Spot.enabled=false; Spot.cookie=null; Spot.shadows=LightShadows.None; Spot.shadowBias=.02f; Spot.shadowNormalBias=0;
            Main.enabled=false; Fill.enabled=false; Layer(Main,1); RenderSettings.sun=null; Blocker.enabled=false; NativeShadowControl=false;
            EffectMaterialUtility.Sync(Material);
        }
        public Color Pixel()
        {
            EffectMaterialUtility.Sync(Material);
            // Isolate the native atlas control from the optional Ho screen producer.
            if (NativeShadowControl) Material.DisableKeyword("_EFFECT_SCREEN_SHADOW_SURFACE");
            var request=new UniversalRenderPipeline.SingleCameraRequest { destination=target };
            Need(RenderPipeline.SupportsRenderRequest(camera,request),"URP camera render request");
            // Resolve newly enabled light/cookie variants before inspecting the second frame.
            RenderPipeline.SubmitRenderRequest(camera,request); RenderPipeline.SubmitRenderRequest(camera,request);
            var old=RenderTexture.active;
            try
            {
                RenderTexture.active=target; readback.ReadPixels(new Rect(0,0,Size,Size),0,0); readback.Apply(false);
                var pixels=readback.GetPixels(Size/2-2,Size/2-2,4,4);
                Need(pixels.All(c=>float.IsFinite(c.r)&&float.IsFinite(c.g)&&float.IsFinite(c.b)),"finite HDR pixels");
                return pixels.Aggregate(Color.clear,(a,b)=>a+b)/pixels.Length;
            }
            finally { RenderTexture.active=old; }
        }
        public void Dispose()
        {
            GraphicsSettings.defaultRenderPipeline=oldDefault; QualitySettings.renderPipeline=oldQuality; Shader.globalRenderPipeline=oldTag;
            RenderSettings.ambientMode=oldAmbientMode; RenderSettings.ambientLight=oldAmbient; RenderSettings.ambientProbe=oldProbe;
            RenderSettings.ambientIntensity=oldIntensity; RenderSettings.reflectionIntensity=oldReflection;
            RenderSettings.skybox=oldSky; RenderSettings.sun=oldSun; RenderSettings.fog=oldFog;
            for (int i=owned.Count-1;i>=0;--i) if(owned[i]) Object.DestroyImmediate(owned[i]);
        }
    }
}
