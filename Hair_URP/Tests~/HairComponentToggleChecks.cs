using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Explicit integration fixture for a disposable D:/Temp host. Never auto-runs or saves assets.
public static class HairComponentToggleChecks
{
    const int Size = 96;
    static readonly string[] Flags = { "_UseEnvironmentLighting", "_UseSpecular", "_UseMatCap", "_UseRim", "_OutlineEnabled", "_UseAODarkening", "_UseLightRim" };
    [Serializable] sealed class Comparison { public string component; public float positiveDelta, disabledReferenceDelta; }
    [Serializable] sealed class Report
    {
        public bool passed; public string unity, graphics, error; public int assertions;
        public List<Comparison> components = new(); public List<string> outlineChecks = new();
    }
    [StructLayout(LayoutKind.Sequential)] struct RimSource
    { public Vector4 directionWidth, colorSoftness, region, shadow, tile; public Matrix4x4 worldToShadow; }
    [StructLayout(LayoutKind.Sequential)] struct RimPart
    { public Vector4 identityData, materialData0, materialData1, displayColor; }
    static Report report;
    static void Need(bool ok, string message) { ++report.assertions; if (!ok) throw new InvalidOperationException("HAIR_TOGGLES: " + message); }
    static float Delta(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r-b.r), Mathf.Abs(a.g-b.g), Mathf.Abs(a.b-b.b));
    static float Delta(Color[] a, Color[] b) => a.Zip(b, Delta).Max();

    public static void Run()
    {
        if (!Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Disposable D:/Temp host required.");
        string output = Environment.GetEnvironmentVariable("HO_HAIR_COMPONENT_TOGGLE_REPORT");
        if (string.IsNullOrEmpty(output) || !Path.IsPathRooted(output) || File.Exists(output)) throw new InvalidOperationException("Fresh absolute report path required.");
        if (Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Report must stay outside Assets.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        report = new Report { unity=Application.unityVersion, graphics=SystemInfo.graphicsDeviceType.ToString() };
        bool oldAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            Need(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "real graphics device");
            ShaderUtil.allowAsyncCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            using var f = new Fixture();
            foreach (string flag in Flags)
            {
                int property=f.Material.shader.FindPropertyIndex(flag);
                Need(property>=0 && f.Material.shader.GetPropertyDefaultFloatValue(property)==1, "default1 preserves old assets: " + flag);
            }
            foreach (var keyword in f.Material.shader.keywordSpace.keywords)
                Need(!Flags.Any(flag=>keyword.name.IndexOf(flag.TrimStart('_'),StringComparison.OrdinalIgnoreCase)>=0), "uniform component switches create no shader keyword: " + keyword.name);
            CheckHeaderDrawers(f.Material.shader);

            var failures=new List<Exception>();
            void Check(Action action)
            {
                try { action(); }
                catch(Exception error) { failures.Add(error);Debug.LogException(error); }
            }

            Check(()=>f.Check("environment", "_UseEnvironmentLighting", ()=>f.F("_EnvironmentStrength",.8f), ()=>f.F("_EnvironmentStrength",0), "_EnvironmentStrength"));
            Check(()=>f.Check("specular", "_UseSpecular", ()=>{f.F("_PrimaryHighlightStrength",.8f);f.F("_SecondaryHighlightStrength",.65f);},
                ()=>{f.F("_PrimaryHighlightStrength",0);f.F("_SecondaryHighlightStrength",0);}, "_PrimaryHighlightStrength", "_SecondaryHighlightStrength", "_PrimaryHighlightWidth", "_SecondaryHighlightWidth"));
            foreach (int blend in new[]{0,1})
                Check(()=>f.Check("MatCap " + (blend==0?"Add":"Multiply"), "_UseMatCap",
                    ()=>{f.F("_MatCapStrength",.7f);f.F("_MatCapBlend",blend);}, ()=>f.F("_MatCapStrength",0), "_MatCapStrength", "_MatCapBlend"));
            Check(()=>f.Check("rim", "_UseRim", ()=>{f.F("_MainLightStrength",0);f.F("_RimStrength",.85f);f.Normal(new Vector3(.985f,0,-.174f));},
                ()=>f.F("_RimStrength",0), "_RimStrength", "_RimWidth", "_RimSoftness"));
            Check(()=>f.Check("AO darkening", "_UseAODarkening", ()=>{f.F("_AOInput",1);f.F("_AODarkStrength",.7f);},
                ()=>f.F("_AODarkStrength",0), "_AODarkStrength", "_AOInput"));
            Check(f.CheckAOSource);
            Check(f.CheckHoRim);
            Check(f.CheckOutline);
            for (int pass=0;pass<f.Material.passCount;pass++) ShaderUtil.CompilePass(f.Material,pass,true);
            Need(!ShaderUtil.ShaderHasError(f.Material.shader), "all current Hair passes compile");
            if(failures.Count>0)throw new AggregateException("Hair component groups failed; independent remaining groups were still checked.",failures);
            report.passed=true;
        }
        catch (Exception error) { report.error=error.ToString(); throw; }
        finally { ShaderUtil.allowAsyncCompilation=oldAsync; File.WriteAllText(output, JsonUtility.ToJson(report,true)); }
        Debug.Log("HAIR_COMPONENT_TOGGLES_OK assertions=" + report.assertions + " report=" + output);
    }

    static void CheckHeaderDrawers(Shader shader)
    {
        var handlerType=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.MaterialPropertyHandler",true);
        var get=handlerType.GetMethod("GetHandler",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static,null,new[]{typeof(Shader),typeof(string)},null);
        var drawerProperty=handlerType.GetProperty("propertyDrawer",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
        Need(get!=null && drawerProperty!=null,"Unity material property handler APIs");
        foreach(string flag in Flags.Take(5))
        {
            var handler=get.Invoke(null,new object[]{shader,flag});Need(handler!=null,"bound Main handler " + flag);
            var drawer=drawerProperty.GetValue(handler);Need(drawer!=null && drawer.GetType().FullName=="LWGUI.MainDrawer","actual LWGUI Main drawer " + flag);
            object Field(string name) => drawer.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(drawer);
            Need((bool)Field("_defaultToggleDisplayed"),"header checkbox is visible " + flag);
            Need(!(bool)Field("_defaultFoldingState"),"header remains folded by default " + flag);
            Need((string)Field("_keyword")=="_","header uses a uniform and no keyword " + flag);
        }
    }

    sealed class Fixture : IDisposable
    {
        public readonly Material Material;
        readonly List<Object> objects=new(); readonly List<GraphicsBuffer> buffers=new();
        readonly UniversalRenderPipelineAsset pipeline;
        readonly RenderPipelineAsset oldDefault=GraphicsSettings.defaultRenderPipeline, oldQuality=QualitySettings.renderPipeline;
        readonly string oldTag=Shader.globalRenderPipeline;
        readonly AmbientMode oldAmbientMode=RenderSettings.ambientMode;
        readonly Color oldAmbient=RenderSettings.ambientLight; readonly SphericalHarmonicsL2 oldProbe=RenderSettings.ambientProbe;
        readonly float oldAmbientIntensity=RenderSettings.ambientIntensity, oldReflection=RenderSettings.reflectionIntensity;
        readonly Material oldSky=RenderSettings.skybox; readonly bool oldFog=RenderSettings.fog;
        readonly Light oldSun=RenderSettings.sun;
        readonly bool oldRimKeyword=Shader.IsKeywordEnabled("_HO_HAIR_RIM_AVAILABLE");
        readonly Camera camera; readonly Light key; readonly MeshRenderer quadRenderer;
        readonly Mesh quadMesh; readonly RenderTexture target, directColor, directOwner, depth;
        readonly Texture2D readback; readonly MethodInfo sync;
        public Fixture()
        {
            var renderer=Own(ScriptableObject.CreateInstance<UniversalRendererData>());renderer.renderingMode=RenderingMode.Forward;
            pipeline=Own(UniversalRenderPipelineAsset.Create(renderer));pipeline.msaaSampleCount=1;
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;Shader.globalRenderPipeline="UniversalPipeline";
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.black;
            RenderSettings.ambientIntensity=0;RenderSettings.reflectionIntensity=0;RenderSettings.skybox=null;RenderSettings.fog=false;
            Shader.DisableKeyword("_HO_HAIR_RIM_AVAILABLE");
            var shader=Shader.Find("Ho/Hair/URP/Hair");Need(shader && shader.isSupported, "Hair shader available");
            Material=Own(new Material(shader));
            sync=Type.GetType("HoShader.HairURP.Editor.HairMaterialUtility, HoShader.HairURP.Editor",true)
                .GetMethod("SyncSurfaceMode",BindingFlags.Public|BindingFlags.Static,null,new[]{typeof(Material)},null);
            Need(sync!=null,"stable Hair material utility");
            quadMesh=Own(new Mesh());quadMesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};
            quadMesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};quadMesh.triangles=new[]{0,1,2,0,2,3};Normal(Vector3.back);
            var quad=Own(new GameObject("Hair component quad"));quad.AddComponent<MeshFilter>().sharedMesh=quadMesh;
            quadRenderer=quad.AddComponent<MeshRenderer>();quadRenderer.sharedMaterial=Material;quadRenderer.shadowCastingMode=ShadowCastingMode.Off;
            quadRenderer.SetShaderUserValue(0x0101u);
            // Custom supplied SH is deterministic and does not require an environment bake.
            var sh=new SphericalHarmonicsL2();sh.AddAmbientLight(new Color(.3f,.5f,.7f));
            var probeBlock=new MaterialPropertyBlock();probeBlock.CopySHCoefficientArraysFrom(new[]{sh});
            quadRenderer.lightProbeUsage=LightProbeUsage.CustomProvided;quadRenderer.SetPropertyBlock(probeBlock);
            camera=Own(new GameObject("Hair component camera")).AddComponent<Camera>();
            camera.enabled=false;camera.transform.position=new Vector3(0,0,-3);camera.orthographic=true;camera.orthographicSize=1.2f;
            camera.aspect=1;camera.nearClipPlane=.1f;camera.farClipPlane=15;camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;camera.allowHDR=true;camera.allowMSAA=false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            key=Own(new GameObject("Hair component key")).AddComponent<Light>();key.type=LightType.Directional;
            key.intensity=1;key.shadows=LightShadows.None;RenderSettings.sun=key;
            target=Target(24,RenderTextureFormat.ARGBFloat);directColor=Target(0,RenderTextureFormat.ARGBFloat);
            directOwner=Target(0,RenderTextureFormat.ARGBFloat);depth=Target(24,RenderTextureFormat.Depth);
            readback=Own(new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true));
            var ao=Own(new Texture2D(1,1,TextureFormat.RGBAFloat,false,true));ao.SetPixel(0,0,new Color(.3f,.3f,.3f,1));ao.Apply();
            Material.SetTexture("_AOMap",ao);Material.SetTexture("_MatCapMap",Texture2D.whiteTexture);
            F("_SurfaceMode",0);sync.Invoke(null,new object[]{Material});Reset();
        }
        T Own<T>(T value) where T:Object { objects.Add(value);return value; }
        RenderTexture Target(int bits,RenderTextureFormat format)
        { var value=Own(new RenderTexture(Size,Size,bits,format,RenderTextureReadWrite.Linear));Need(value.Create(),"render target " + format);return value; }
        public void F(string name,float value) { Need(Material.HasProperty(name),"existing property " + name);Material.SetFloat(name,value); }
        void C(string name,Color value) { Material.SetColor(name,value); }
        public void Normal(Vector3 normal)
        {
            normal.Normalize();quadMesh.normals=Enumerable.Repeat(normal,4).ToArray();
            Vector3 tangent=Vector3.Cross(Vector3.up,normal).normalized;
            quadMesh.tangents=Enumerable.Repeat(new Vector4(tangent.x,tangent.y,tangent.z,-1),4).ToArray();
        }
        void Reset()
        {
            foreach(string flag in Flags)F(flag,0);
            foreach(string name in new[]{"_UseShadow","_AdditionalLightStrength","_PrimaryHighlightStrength","_SecondaryHighlightStrength","_MatCapStrength","_RimStrength","_HoRimStrength","_OutlineWidth","_AOInput","_CardLineStrength"})F(name,0);
            F("_MainLightStrength",1);F("_EnvironmentStrength",.8f);F("_HairFlowStrength",0);F("_HairShiftStrength",0);F("_StrandAxis",0);
            F("_PrimaryHighlightShift",0);F("_SecondaryHighlightShift",0);F("_PrimaryHighlightWidth",.2f);F("_SecondaryHighlightWidth",.3f);
            F("_RimWidth",.7f);F("_RimSoftness",.2f);F("_RimDirectionStrength",0);F("_OutlineWidthMode",0);F("_OutlineMaskStrength",0);
            C("_BaseColor",new Color(.35f,.45f,.55f,1));C("_PrimaryHighlightColor",Color.red);C("_SecondaryHighlightColor",Color.blue);
            C("_MatCapColor",new Color(.25f,.6f,1,.8f));C("_RimColor",Color.green);C("_AODarkColor",new Color(.2f,.3f,.4f,1));
            Normal(Vector3.back);key.enabled=true;RenderSettings.sun=key;key.transform.rotation=Quaternion.identity;
            Shader.SetGlobalFloat("_HoAOAvailable",0);Shader.DisableKeyword("_HO_HAIR_RIM_AVAILABLE");
        }
        public void Check(string name,string flag,Action authored,Action zero,params string[] retained)
        {
            Reset();authored();var values=retained.ToDictionary(p=>p,p=>Material.GetFloat(p));
            string[] keywords=Material.shaderKeywords.OrderBy(x=>x).ToArray();
            F(flag,0);_=CameraSample();Color off=CameraSample();F(flag,1);Color on=CameraSample();
            foreach(var item in values)Need(Material.GetFloat(item.Key)==item.Value,name+" keeps authored " + item.Key);
            F(flag,0);Need(Delta(CameraSample(),off)<.006f,name+" repeated disable");
            F(flag,1);zero();Color reference=CameraSample();
            float positive=Delta(on,off), error=Delta(off,reference);
            report.components.Add(new Comparison{component=name,positiveDelta=positive,disabledReferenceDelta=error});
            Need(positive>.025f,name+" ON has visible contribution " + on + " vs " + off);
            Need(error<.006f,name+" OFF equals existing zero-strength path " + off + " vs " + reference);
            Need(keywords.SequenceEqual(Material.shaderKeywords.OrderBy(x=>x)),name+" flag does not change keywords");
        }
        Color CameraSample() { return CameraPixels()[Size*(Size/2)+Size/2]; }
        Color[] CameraPixels()
        {
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};
            Need(RenderPipeline.SupportsRenderRequest(camera,request),"URP camera render request");RenderPipeline.SubmitRenderRequest(camera,request);
            return Read(target);
        }
        Color[] Read(RenderTexture texture)
        {
            var old=RenderTexture.active;
            try { RenderTexture.active=texture;readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply(false);return readback.GetPixels(); }
            finally { RenderTexture.active=old; }
        }
        public void CheckAOSource()
        {
            Reset();C("_BaseColor",Color.white);F("_UseShadow",1);F("_ShadowAOInfluence",1);F("_AOInput",1);F("_AODarkStrength",1);F("_UseAODarkening",0);
            C("_ShadowColor",Color.red);C("_Shadow2ndColor",Color.green);C("_Shadow3rdColor",Color.clear);F("_ShadowBorderRange",0);
            Color driven=CameraSample();F("_AOInput",0);Color noInput=CameraSample();
            Need(driven.r>.01f && driven.g<.006f && driven.b<.006f,"AO source still drives bands while extra darkening is disabled: " + driven);
            Need(Delta(driven,noInput)>.1f,"AO source remains independent of darkening switch");
        }
        public void CheckHoRim()
        {
            Reset();F("_MainLightStrength",0);F("_HoRimStrength",.7f);Normal(new Vector3(.985f,0,-.174f));
            var sources=new GraphicsBuffer(GraphicsBuffer.Target.Structured,1,Marshal.SizeOf<RimSource>());buffers.Add(sources);
            sources.SetData(new[]{new RimSource{directionWidth=new Vector4(1,0,0,1),colorSoftness=new Vector4(1,.4f,.2f,1),region=new Vector4(2,1,0,0),worldToShadow=Matrix4x4.identity}});
            var parts=new GraphicsBuffer(GraphicsBuffer.Target.Structured,1,64);buffers.Add(parts);parts.SetData(new RimPart[1]);
            var groups=new GraphicsBuffer(GraphicsBuffer.Target.Structured,256,16);buffers.Add(groups);groups.SetData(new Vector4[256]);
            var membership=new GraphicsBuffer(GraphicsBuffer.Target.Structured,8,4);buffers.Add(membership);membership.SetData(new uint[8]);
            var ranges=new Vector4[256];ranges[1]=new Vector4(0,1,0,0);
            void Publish(ScriptableRenderContext context,Camera current)
            {
                if(current!=camera)return;
                // The real pipeline resets Ho Rim globals in its earlier BeginCamera
                // callback. Publish after that reset, just as a camera producer would.
                Shader.SetGlobalBuffer("_HoRimLights",sources);Shader.SetGlobalBuffer("_HoObjectBufferEntries",parts);
                Shader.SetGlobalBuffer("_HoObjectBufferGroups",groups);Shader.SetGlobalBuffer("_HoOBSelectionMembership",membership);
                Shader.SetGlobalVectorArray("_HoRimGroupRanges",ranges);
                Shader.SetGlobalFloat("_HoRimActive",1);Shader.SetGlobalInt("_HoRimLightCount",1);Shader.SetGlobalTexture("_HoRimShadowAtlas",Texture2D.whiteTexture);
                Shader.EnableKeyword("_HO_HAIR_RIM_AVAILABLE");
            }
            RenderPipelineManager.beginCameraRendering+=Publish;
            try
            {
                F("_UseRim",1);F("_UseLightRim",0);_=CameraSample();Color off=CameraSample();F("_UseLightRim",1);Color on=CameraSample();
                F("_UseRim",0);Need(Delta(CameraSample(),off)<.006f,"Rim master also removes the Ho Rim child");F("_UseRim",1);
                Need(Material.GetFloat("_HoRimStrength")==.7f,"Ho Rim preserves authored strength");
                F("_HoRimStrength",0);Color zero=CameraSample();float positive=Delta(on,off),error=Delta(off,zero);
                report.components.Add(new Comparison{component="Ho Rim provider",positiveDelta=positive,disabledReferenceDelta=error});
                Need(positive>.05f,"synthetic Ho Rim producer is visible " + on + " vs " + off);Need(error<.006f,"Ho Rim OFF equals strength0");
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering-=Publish;
                Shader.SetGlobalFloat("_HoRimActive",0);Shader.SetGlobalInt("_HoRimLightCount",0);Shader.DisableKeyword("_HO_HAIR_RIM_AVAILABLE");
            }
        }
        public void CheckOutline()
        {
            Reset();quadRenderer.enabled=false;var sphere=Own(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            var renderer=sphere.GetComponent<MeshRenderer>();renderer.sharedMaterial=Material;renderer.SetShaderUserValue(0x0101u);
            C("_BaseColor",Color.blue);C("_OutlineColor",Color.red);F("_OutlineWidth",4);F("_OutlineCutoff",.001f);F("_Opacity",1);
            F("_SurfaceMode",0);F("_TransparentHoCoverage",1);sync.Invoke(null,new object[]{Material});F("_OutlineEnabled",1);
            int countOn=CameraPixels().Count(c=>c.r>.9f&&c.g<.05f&&c.b<.05f);
            F("_OutlineEnabled",0);int countOff=CameraPixels().Count(c=>c.r>.9f&&c.g<.05f&&c.b<.05f);
            report.outlineChecks.Add("ordinary camera runtime ON/OFF="+countOn+"/"+countOff);
            Need(countOn>20 && countOff==0,"ordinary URP camera runtime outline toggle " + countOn + "/" + countOff);
            // Setup is explicit once per surface mode; all flag/width changes below are runtime-only.
            foreach(bool transparent in new[]{false,true})
            {
                F("_SurfaceMode",transparent?2:0);F("_TransparentHoCoverage",1);sync.Invoke(null,new object[]{Material});
                Need(Material.GetShaderPassEnabled("SRPDefaultUnlit") && Material.GetShaderPassEnabled("HoGeometryBufferOutlineNormalDepth"),"outline pass policy remains enabled for runtime controls");
                foreach(bool mrt in new[]{false,true})
                {
                    F("_OutlineEnabled",1);F("_OutlineWidth",4);renderer.SetPropertyBlock(null);int on=DirectOutline(renderer,mrt);
                    F("_OutlineEnabled",0);int off=DirectOutline(renderer,mrt);
                    Need(Material.GetFloat("_OutlineWidth")==4,"outline toggle preserves authored width");
                    F("_OutlineEnabled",1);F("_OutlineWidth",0);int width0=DirectOutline(renderer,mrt);
                    Need(on>20 && off==0 && width0==0,"outline ON/flagOFF/width0 " + transparent + "/" + mrt + ": " + on + "/" + off + "/" + width0);
                    F("_OutlineWidth",4);var block=new MaterialPropertyBlock();block.SetFloat("_OutlineEnabled",0);renderer.SetPropertyBlock(block);
                    Need(DirectOutline(renderer,mrt)==0,"MPB disables outline " + transparent + "/" + mrt);
                    F("_OutlineEnabled",0);block.SetFloat("_OutlineEnabled",1);renderer.SetPropertyBlock(block);
                    Need(DirectOutline(renderer,mrt)>20,"MPB enables outline over disabled material " + transparent + "/" + mrt);
                    renderer.SetPropertyBlock(null);Need(DirectOutline(renderer,mrt)==0,"removing MPB restores material-disabled outline");
                    report.outlineChecks.Add((transparent?"transparent":"opaque")+" "+(mrt?"Ho MRT":"visible")+" runtime+MPB");
                }
            }
            F("_SurfaceMode",0);sync.Invoke(null,new object[]{Material});renderer.SetPropertyBlock(null);
        }
        int DirectOutline(Renderer renderer,bool mrt)
        {
            int pass=Material.FindPass(mrt?"HO_OUTLINE_NORMAL_DEPTH":"Outline");Need(pass>=0,"outline pass exists");ShaderUtil.CompilePass(Material,pass,true);
            using(var cmd=new CommandBuffer())
            {
                cmd.SetRenderTarget(mrt?new RenderTargetIdentifier[]{directColor,directOwner}:new RenderTargetIdentifier[]{directColor},depth);
                // ClearRenderTarget accepts logical depth; Unity performs the platform
                // reversed-Z mapping. Supplying physical zero would clear to the near plane.
                cmd.ClearRenderTarget(true,true,Color.clear);
                cmd.SetViewport(new Rect(0,0,Size,Size));cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix,GL.GetGPUProjectionMatrix(camera.projectionMatrix,true));
                cmd.SetGlobalVector("_WorldSpaceCameraPos",camera.transform.position);
                cmd.SetGlobalVector("_ScreenParams",new Vector4(Size,Size,1+1f/Size,1+1f/Size));cmd.SetGlobalVector("_ScaledScreenParams",new Vector4(Size,Size,1+1f/Size,1+1f/Size));
                cmd.SetGlobalVector("_ProjectionParams",new Vector4(SystemInfo.graphicsUVStartsAtTop?-1:1,camera.nearClipPlane,camera.farClipPlane,1/camera.farClipPlane));
                cmd.SetGlobalVector("unity_OrthoParams",new Vector4(camera.orthographicSize*2,camera.orthographicSize*2,0,1));
                cmd.DrawRenderer(renderer,Material,0,pass);Graphics.ExecuteCommandBuffer(cmd);
            }
            int coverage=Read(mrt?directOwner:directColor).Count(c=>c.a>.5f);
            if(mrt && coverage>0)Need(Read(directColor).Any(c=>c.a>1),"Ho outline writes normal/eye-depth attachment too");
            return coverage;
        }
        public void Dispose()
        {
            Shader.SetGlobalFloat("_HoRimActive",0);Shader.SetGlobalInt("_HoRimLightCount",0);
            if(oldRimKeyword)Shader.EnableKeyword("_HO_HAIR_RIM_AVAILABLE");else Shader.DisableKeyword("_HO_HAIR_RIM_AVAILABLE");
            GraphicsSettings.defaultRenderPipeline=oldDefault;QualitySettings.renderPipeline=oldQuality;Shader.globalRenderPipeline=oldTag;
            RenderSettings.ambientMode=oldAmbientMode;RenderSettings.ambientLight=oldAmbient;RenderSettings.ambientProbe=oldProbe;RenderSettings.ambientIntensity=oldAmbientIntensity;
            RenderSettings.reflectionIntensity=oldReflection;RenderSettings.skybox=oldSky;RenderSettings.fog=oldFog;RenderSettings.sun=oldSun;
            foreach(var buffer in buffers)buffer.Dispose();
            for(int i=objects.Count-1;i>=0;i--)if(objects[i])Object.DestroyImmediate(objects[i]);
        }
    }
}
