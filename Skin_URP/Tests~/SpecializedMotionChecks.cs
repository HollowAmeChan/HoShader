using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

// Explicit GPU regression in a disposable host. Never saves scenes or material assets.
public static class SpecializedMotionChecks
{
    const int Size=96;
    internal static readonly Color Sentinel=new(.42f,.35f,.31f,1);
    [Serializable] sealed class Report {public string unity,graphics,error;public bool passed;public int assertions;public List<string> cases=new();}
    static Report report;
    static void Need(bool ok,string message){report.assertions++;if(!ok)throw new InvalidOperationException("SPECIALIZED_MOTION: "+message);}
    static bool Close(float a,float b)=>Mathf.Abs(a-b)<.008f;
    static bool Cleared(Color c)=>Close(c.r,Sentinel.r)&&Close(c.g,Sentinel.g);
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Private D:/Temp host required");
        string output=Environment.GetEnvironmentVariable("HO_SPECIALIZED_MOTION_REPORT");
        if(string.IsNullOrEmpty(output)||!Path.IsPathRooted(output)||File.Exists(output))throw new InvalidOperationException("Fresh absolute report required");
        if(Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Report outside Assets required");
        report=new Report{unity=Application.unityVersion,graphics=SystemInfo.graphicsDeviceType.ToString()};
        bool oldAsync=ShaderUtil.allowAsyncCompilation;
        try{
            Need(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"graphics device");ShaderUtil.allowAsyncCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            using var f=new Fixture();
            foreach(string name in new[]{"Ho/Skin/URP/Stylized","Ho/Skin/URP/Eye","Ho/Skin/URP/Commercial","Ho/Fur/URP/Fuzz","Ho/Effect/URP/Layered Toon"})f.Actual(name);
            f.PreviousStreams();report.passed=true;
        }catch(Exception error){report.error=error.ToString();throw;}
        finally{ShaderUtil.allowAsyncCompilation=oldAsync;Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,JsonUtility.ToJson(report,true));}
        Debug.Log("SPECIALIZED_MOTION_OK assertions="+report.assertions+" report="+output);
    }
    sealed class Fixture:IDisposable
    {
        readonly List<Object> owned=new();
        readonly RenderPipelineAsset oldDefault=GraphicsSettings.defaultRenderPipeline,oldQuality=QualitySettings.renderPipeline;
        readonly string oldTag=Shader.globalRenderPipeline;
        readonly SpecializedMotionFeature feature;
        readonly Camera camera;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly RenderTexture color,depth,destination;
        readonly Texture2D coverage,readback;
        readonly Matrix4x4 current;
        Material material;
        T Own<T>(T obj)where T:Object{owned.Add(obj);return obj;}
        public Fixture(){
            var data=Own(ScriptableObject.CreateInstance<UniversalRendererData>());feature=Own(ScriptableObject.CreateInstance<SpecializedMotionFeature>());data.rendererFeatures.Add(feature);
            var pipeline=Own(UniversalRenderPipelineAsset.Create(data));pipeline.msaaSampleCount=1;
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;Shader.globalRenderPipeline="UniversalPipeline";
            camera=Own(new GameObject("Motion regression camera")).AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-4);camera.orthographic=true;camera.orthographicSize=1.25f;camera.aspect=1;camera.nearClipPlane=.1f;camera.farClipPlane=20;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.depthTextureMode=DepthTextureMode.MotionVectors;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            mesh=Own(new Mesh{name="Motion roots"});mesh.vertices=new[]{new Vector3(-.6f,-.6f),new Vector3(-.6f,.6f),new Vector3(.6f,.6f),new Vector3(.6f,-.6f)};
            mesh.normals=Enumerable.Repeat(Vector3.back,4).ToArray();mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray();mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*3);
            var go=Own(new GameObject("Motion regression subject"));go.AddComponent<MeshFilter>().sharedMesh=mesh;renderer=go.AddComponent<MeshRenderer>();renderer.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
            color=Target(new RenderTextureDescriptor(Size,Size,GraphicsFormat.R32G32B32A32_SFloat,GraphicsFormat.None));depth=Target(new RenderTextureDescriptor(Size,Size,GraphicsFormat.None,GraphicsFormat.D32_SFloat));destination=Target(new RenderTextureDescriptor(Size,Size,RenderTextureFormat.ARGB32,24));
            coverage=Own(new Texture2D(2,1,TextureFormat.RGBA32,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp});coverage.SetPixels(new[]{Color.clear,Color.white});coverage.Apply();
            readback=Own(new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true));current=GL.GetGPUProjectionMatrix(camera.projectionMatrix,true)*camera.worldToCameraMatrix;
        }
        RenderTexture Target(RenderTextureDescriptor descriptor){var value=Own(new RenderTexture(descriptor));Need(value.Create(),"render target");return value;}
        void NewMaterial(string name){if(material)Object.DestroyImmediate(material);Shader shader=Shader.Find(name);Need(shader&&shader.isSupported,"shader "+name);material=new Material(shader);renderer.sharedMaterial=material;if(material.HasProperty("_Cull"))material.SetFloat("_Cull",0);material.renderQueue=2000;}
        void F(string name,float value){if(material.HasProperty(name))material.SetFloat(name,value);}
        void ConfigureFur(Vector4 direction){F("_EnableFuzz",1);F("_FurLength",.5f);F("_LayerCount",1);F("_FurDensity",4);F("_FurWidth",10);F("_LengthVariation",0);F("_TipTaper",0);F("_DirectionStrength",0);F("_Bend",0);F("_Gravity",0);F("_AlphaToCoverage",0);material.SetVector("_FurDirection",direction);}
        Color[] Read(){var old=RenderTexture.active;try{RenderTexture.active=color;readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply();return readback.GetPixels();}finally{RenderTexture.active=old;}}
        Color At(Color[] pixels,float x)=>pixels[Size*(Size/2)+Mathf.RoundToInt((x/2.5f+.5f)*Size)];
        Color[] CameraPixels(float delta){using var pass=new SpecializedMotionFeature.CapturePass(color,depth,delta);feature.Capture=pass;try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=destination});return Read();}finally{feature.Capture=null;}}
        public void Actual(string name){
            NewMaterial(name);int pass=material.FindPass("MotionVectors");Need(pass>=0,name+" motion pass");ShaderUtil.CompilePass(material,pass,true);
            bool fur=name.Contains("Fur"),effect=name.Contains("Effect"),eye=name.EndsWith("Eye");
            if(fur)ConfigureFur(new Vector4(1,0,1,0));
            F("_SurfaceMode",0);F("_RenderMode",0);F("_ZWrite",1);F("_EnableOutline",0);F("_OutlineEnabled",0);
            var zero=CameraPixels(0);var moved=CameraPixels(-.4f);
            Need(Close(At(zero,.3f).r,0)&&Close(At(zero,.3f).g,0),name+" static zero "+At(zero,.3f));
            Need(Close(At(moved,.3f).r,.2f)&&Close(At(moved,.3f).g,0),name+" previous/current camera movement "+At(moved,.3f));
            if(fur){
                Need(Close(At(moved,.7f).r,.2f),"fur shell outside root silhouette writes velocity");
                material.EnableKeyword("_FUZZ_SHELLS_OFF");var body=CameraPixels(-.4f);Need(Cleared(At(body,.7f)),"fur shell-off positive control leaves outer shell absent");material.DisableKeyword("_FUZZ_SHELLS_OFF");
            }else{
                if (material.HasProperty("_AlphaSource")) material.SetFloat("_AlphaSource", 1);
                material.SetTexture(effect?"_MainTex":name.Contains("Commercial")?"_BaseMap":"_CoverageMap",coverage);
                F("_Cutoff",.5f);F("_SurfaceMode",1);F("_RenderMode",1);F("_AlphaClip",1);material.EnableKeyword("_ALPHATEST_ON");
                var cutout=CameraPixels(-.4f);Need(Cleared(At(cutout,-.3f)),name+" hole retains sentinel "+At(cutout,-.3f));Need(Close(At(cutout,.3f).r,.2f),name+" retained cutout movement");
                if(eye||effect){F("_SurfaceMode",2);F("_RenderMode",2);F("_ZWrite",1);var transparent=CameraPixels(-.4f);Need(Cleared(At(transparent,.3f)),name+" transparent publishes no opaque motion even with depth-write opt-in");}
            }
            Need(!ShaderUtil.ShaderHasError(material.shader),name+" compile");report.cases.Add(name+" actual RendererList: zero/movement/coverage");
        }
        Color[] Direct(int pass,float oldStream){
            using var cmd=new CommandBuffer();cmd.SetRenderTarget(color,depth);cmd.ClearRenderTarget(true,true,Sentinel);cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix,GL.GetGPUProjectionMatrix(camera.projectionMatrix,true));
            cmd.SetGlobalMatrix("_ReviewModel",Matrix4x4.identity);cmd.SetGlobalMatrix("_ReviewPreviousModel",Matrix4x4.identity);cmd.SetGlobalMatrix("_ReviewPreviousInverse",Matrix4x4.identity);cmd.SetGlobalMatrix("_ReviewCurrent",current);cmd.SetGlobalMatrix("_ReviewPrevious",current);cmd.SetGlobalVector("_ReviewParams",new Vector4(oldStream,1,0,0));cmd.DrawMesh(mesh,Matrix4x4.identity,material,0,pass);Graphics.ExecuteCommandBuffer(cmd);return Read();
        }
        public void PreviousStreams(){
            NewMaterial("Hidden/HoShader/Tests/Specialized Motion Probes");
            var oldPositions=mesh.vertices.Select(v=>v-new Vector3(.2f,0,0)).ToList();mesh.SetUVs(4,oldPositions);
            foreach(string name in new[]{"Skin","Eye","Commercial","Fur"}){
                int pass=material.FindPass(name);Need(pass>=0,"production include probe "+name);ShaderUtil.CompilePass(material,pass,true);
                if(name=="Fur")ConfigureFur(new Vector4(0,0,1,0));
                var rigid=At(Direct(pass,0),.02f);var skinned=At(Direct(pass,1),.02f);
                Need(Close(rigid.r,0)&&Close(rigid.g,0),name+" old stream ignored when unavailable "+rigid);
                Need(Close(skinned.r,.08f)&&Close(skinned.g,0),name+" old stream previous-position contribution "+skinned);
                report.cases.Add(name+" production include old-position stream OFF/ON");
            }
            // Rotate old roots around Y. At a centre sample, old shell positions
            // must follow the transported old normal rather than the current normal.
            mesh.SetUVs(4,mesh.vertices.Select(v=>Quaternion.Euler(0,-25,0)*v).ToList());
            int furPass=material.FindPass("Fur");var bent=At(Direct(furPass,1),.02f);
            Need(Close(bent.b,.5f),"fur motion probe must read the emitted shell, not the root: " + bent);
            Need(bent.r<-.025f,"fur previous shell frame rotation visible in motion "+bent);
            report.cases.Add("Fur old triangle frame rotates shell displacement");
        }
        public void Dispose(){feature.Capture=null;if(material)Object.DestroyImmediate(material);GraphicsSettings.defaultRenderPipeline=oldDefault;QualitySettings.renderPipeline=oldQuality;Shader.globalRenderPipeline=oldTag;for(int i=owned.Count-1;i>=0;i--)if(owned[i])Object.DestroyImmediate(owned[i]);}
    }
}
public sealed class SpecializedMotionFeature:ScriptableRendererFeature
{
    public CapturePass Capture;public override void Create(){}
    public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data){if(Capture!=null)renderer.EnqueuePass(Capture);}
    public sealed class CapturePass:ScriptableRenderPass,IDisposable
    {
        readonly RTHandle color,depth;readonly float delta;
        public CapturePass(RenderTexture color,RenderTexture depth,float delta){this.color=RTHandles.Alloc(color);this.depth=RTHandles.Alloc(depth);this.delta=delta;renderPassEvent=RenderPassEvent.BeforeRenderingOpaques;}
        sealed class Data{public RendererListHandle renderers;public Matrix4x4 current,previous;}
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame){
            var camera=frame.Get<UniversalCameraData>().camera;var drawing=new DrawingSettings(new ShaderTagId("MotionVectors"),new SortingSettings(camera){criteria=SortingCriteria.CommonOpaque}){perObjectData=PerObjectData.MotionVectors,enableInstancing=true};
            var filter=new FilteringSettings(RenderQueueRange.opaque){forceAllMotionVectorObjects=true};
            using var builder=graph.AddRasterRenderPass<Data>("Specialized Motion Regression",out var data);
            data.renderers=graph.CreateRendererList(new RendererListParams(frame.Get<UniversalRenderingData>().cullResults,drawing,filter));data.current=GL.GetGPUProjectionMatrix(camera.projectionMatrix,true)*camera.worldToCameraMatrix;data.previous=Matrix4x4.Translate(new Vector3(delta,0,0))*data.current;
            builder.UseRendererList(data.renderers);builder.SetRenderAttachment(graph.ImportTexture(color),0,AccessFlags.WriteAll);builder.SetRenderAttachmentDepth(graph.ImportTexture(depth),AccessFlags.WriteAll);builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static(Data data,RasterGraphContext context)=>{context.cmd.ClearRenderTarget(RTClearFlags.All,SpecializedMotionChecks.Sentinel,1,0);context.cmd.SetGlobalMatrix(Shader.PropertyToID("_NonJitteredViewProjMatrix"),data.current);context.cmd.SetGlobalMatrix(Shader.PropertyToID("_PrevViewProjMatrix"),data.previous);context.cmd.DrawRendererList(data.renderers);});
        }
        public void Dispose(){RTHandles.Release(color);RTHandles.Release(depth);}
    }
}
