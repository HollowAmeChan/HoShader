using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Temporary raster-only validation of the actual public production camera-input API.</summary>
    public sealed class EndfieldOutlineInfrastructureProbe : ScriptableRendererFeature
    {
        public const string ShaderName="Hidden/HoShader/Endfield/Tests/OutlineInfrastructure";
        const int ValuesPerDraw=32,DrawsPerStage=3,Stages=2;
        static readonly int Tag=Shader.PropertyToID("_EndfieldOutlineInfrastructureTag");
        Material material; GraphicsBuffer buffer; ProbePass[] passes;
        int cameraId,request; bool armed;
        int createCalls,disposeCalls,addRenderPassesCalls,matchingAddRenderPassesCalls,recordCalls,executeCalls,recordedDrawCalls;
        BufferHandle imported; RenderGraph recordingGraph;
        readonly Stage[] results=new Stage[Stages];

        [Serializable] public sealed class Stage
        {
            public string name,activeColor,textureUvOrigin,buildReason,bindReason,wrongOwnerReason,error;
            public int index,renderPassEvent,cameraId,frame,width,height,activeWidth,activeHeight;
            public bool built,bound,rebound,wrongOwnerRejected,executed,targetFlipped,passed;
            public bool cameraOrthographic;
            public float cameraFar;
            public Matrix4x4 cpuProjection,cpuView,expectedGpuProjection,publishedVP,actualP,actualVP,actualV,actualRawP;
            public Vector4 publishedState,publishedProjection,publishedScreen,publishedJitter,publishedOwner;
            public float productionVPError,rawProjectionError,actualViewError,projectionFieldsError,screenError,
                optimizedProjectionVsRawError,actualVPCompositionError,resetError,wrongOwnerClearError,maximumError;
            public Vector4[] drawValues;
        }

        [Serializable] public sealed class Diagnostics
        {
            public string rendererIdentityKind="ScriptableRenderer is not UnityEngine.Object: RuntimeHelpers.GetHashCode is a reference-identity diagnostic; ownership uses ReferenceEquals.",error;
            public int attachedRendererIdentity,currentRendererIdentity,featureInstanceId,request,expectedCameraId,requestCameraId,
                createCalls,disposeCalls,addRenderPassesCalls,matchingAddRenderPassesCalls,recordCalls,executeCalls,recordedDrawCalls,
                recordedStages,builtStages,executedStages;
            public bool rendererMatchesAttachment,featurePresentInAttachedList,featurePresentInCurrentList,armed,materialAlive,bufferAlive;
        }

        public sealed class Attachment:IDisposable
        {
            List<ScriptableRendererFeature> list; EndfieldOutlineInfrastructureProbe feature;
            readonly ScriptableRendererFeature[] original;
            readonly Camera camera;readonly ScriptableRenderer attachedRenderer;readonly int featureInstanceId;
            internal Attachment(List<ScriptableRendererFeature> list,EndfieldOutlineInfrastructureProbe feature,ScriptableRendererFeature[] original,
                Camera camera,ScriptableRenderer attachedRenderer)
            {this.list=list;this.feature=feature;this.original=original;this.camera=camera;this.attachedRenderer=attachedRenderer;featureInstanceId=feature.GetInstanceID();}
            public void Request()
            {
                Need(feature!=null&&!feature.armed,"An infrastructure request is already active or disposed.");
                feature.request++;feature.recordingGraph=null;feature.imported=BufferHandle.nullHandle;
                for(int index=0;index<Stages;index++)feature.results[index]=null;
                var values=new Vector4[ValuesPerDraw*DrawsPerStage*Stages];
                for(int index=0;index<values.Length;index++)values[index]=new Vector4(float.NaN,float.NaN,float.NaN,float.NaN);
                feature.buffer.SetData(values);feature.armed=true;
            }
            public Stage[] Readback()
            {
                var diagnostics=CaptureDiagnostics();
                Need(feature!=null&&!feature.armed&&feature.buffer!=null&&feature.results.All(stage=>stage!=null&&stage.executed),
                    "The requested camera did not execute both real raster stages: "+JsonUtility.ToJson(diagnostics));
                var values=new Vector4[ValuesPerDraw*DrawsPerStage*Stages];feature.buffer.GetData(values);
                for(int index=0;index<Stages;index++)Complete(feature.results[index],values,feature.request);
                return feature.results.ToArray();
            }
            public Stage[] SnapshotStages()=>feature!=null?feature.results.ToArray():Array.Empty<Stage>();
            public Diagnostics CaptureDiagnostics()
            {
                var result=new Diagnostics{attachedRendererIdentity=ReferenceIdentity(attachedRenderer),featureInstanceId=featureInstanceId,
                    requestCameraId=camera!=null?camera.GetInstanceID():0};
                try
                {
                    var current=camera!=null?camera.GetUniversalAdditionalCameraData().scriptableRenderer:null;
                    result.currentRendererIdentity=ReferenceIdentity(current);result.rendererMatchesAttachment=ReferenceEquals(current,attachedRenderer);
                    result.featurePresentInAttachedList=feature!=null&&list!=null&&list.Contains(feature);
                    result.featurePresentInCurrentList=feature!=null&&current!=null&&RuntimeFeatures(current).Contains(feature);
                }
                catch(Exception error){result.error=error.ToString();}
                if(!ReferenceEquals(feature,null))
                {
                    result.request=feature.request;result.expectedCameraId=feature.cameraId;result.armed=feature.armed;
                    result.materialAlive=feature.material!=null;result.bufferAlive=feature.buffer!=null;
                    result.createCalls=feature.createCalls;result.disposeCalls=feature.disposeCalls;
                    result.addRenderPassesCalls=feature.addRenderPassesCalls;result.matchingAddRenderPassesCalls=feature.matchingAddRenderPassesCalls;
                    result.recordCalls=feature.recordCalls;result.executeCalls=feature.executeCalls;result.recordedDrawCalls=feature.recordedDrawCalls;
                    result.recordedStages=feature.results.Count(stage=>stage!=null);
                    result.builtStages=feature.results.Count(stage=>stage!=null&&stage.built);
                    result.executedStages=feature.results.Count(stage=>stage!=null&&stage.executed);
                }
                return result;
            }
            public void Dispose()
            {
                if(feature==null)return;
                var current=feature;feature=null;list.Remove(current);current.armed=false;
                current.Dispose();Object.DestroyImmediate(current);
                Need(list.SequenceEqual(original),"The runtime feature inventory changed during the scoped probe.");list=null;
            }
        }

        public static Attachment Attach(Camera camera)
        {
            Need(camera!=null&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&SystemInfo.graphicsShaderLevel>=50,
                "The imported pixel UAV diagnostic requires the original D3D11 Viewer and shader model5.");
            var renderer=camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            // Reflection attaches only a diagnostic feature; no private camera/matrix API is used.
            var list=RuntimeFeatures(renderer);
            Need(list!=null,"The installed renderer runtime feature list changed.");
            var original=list.ToArray();var feature=CreateInstance<EndfieldOutlineInfrastructureProbe>();
            try
            {
                feature.name="Temporary production Outline input infrastructure";feature.hideFlags=HideFlags.HideAndDontSave;
                feature.cameraId=camera.GetInstanceID();feature.Create();feature.SetActive(true);list.Add(feature);
                return new Attachment(list,feature,original,camera,renderer);
            }
            catch{feature.Dispose();Object.DestroyImmediate(feature);throw;}
        }
        public override void Create()
        {
            createCalls++;
            if(material==null){var shader=Shader.Find(ShaderName);Need(shader!=null,"Stage both infrastructure helper files first.");material=CoreUtils.CreateEngineMaterial(shader);}
            if(buffer==null)buffer=new GraphicsBuffer(GraphicsBuffer.Target.Structured,ValuesPerDraw*DrawsPerStage*Stages,16);
            passes=new[]{new ProbePass(this,0,(RenderPassEvent)((int)RenderPassEvent.BeforeRenderingOpaques-1)),
                new ProbePass(this,1,(RenderPassEvent)((int)RenderPassEvent.AfterRenderingTransparents+1))};
        }
        protected override void Dispose(bool disposing){disposeCalls++;CoreUtils.Destroy(material);material=null;buffer?.Dispose();buffer=null;passes=null;}
        public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData renderingData)
        {
            addRenderPassesCalls++;
            if(!armed||renderingData.cameraData.camera==null||renderingData.cameraData.camera.GetInstanceID()!=cameraId)return;
            matchingAddRenderPassesCalls++;
            Need(passes!=null&&material!=null&&buffer!=null,"The temporary infrastructure probe is uninitialized.");
            foreach(var pass in passes)renderer.EnqueuePass(pass);
        }
        sealed class PassData
        {
            public TextureHandle color;public Material material;public MaterialPropertyBlock[] properties;
            public EndfieldOutlineCameraInputs.Frame frame;public Stage result;public int camera;public EndfieldOutlineInfrastructureProbe owner;
        }
        sealed class ProbePass:ScriptableRenderPass
        {
            readonly EndfieldOutlineInfrastructureProbe owner;readonly int index;
            public ProbePass(EndfieldOutlineInfrastructureProbe owner,int index,RenderPassEvent when)
            {this.owner=owner;this.index=index;renderPassEvent=when;requiresIntermediateTexture=true;}
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData)
            {
                owner.recordCalls++;
                var cameraData=frameData.Get<UniversalCameraData>();
                if(!owner.armed||cameraData.camera==null||cameraData.camera.GetInstanceID()!=owner.cameraId)return;
                var resources=frameData.Get<UniversalResourceData>();var descriptor=cameraData.cameraTargetDescriptor;
                Need(resources.activeColorTexture.IsValid()&&!resources.isActiveTargetBackBuffer&&descriptor.msaaSamples==1,
                    "Use this current camera's actual single-sample intermediate color attachment.");
                bool built=EndfieldOutlineCameraInputs.TryBuild(cameraData,out var frame,out string reason);
                var color=resources.activeColorTexture.GetDescriptor(graph);
                var stage=new Stage{index=index,name=index==0?"before-opaque":"after-transparent-before-post",
                    renderPassEvent=(int)renderPassEvent,cameraId=owner.cameraId,frame=Time.frameCount,width=descriptor.width,height=descriptor.height,
                    activeColor=color.name,activeWidth=color.width,activeHeight=color.height,built=built,buildReason=reason,
                    cpuProjection=cameraData.GetProjectionMatrix(),cpuView=cameraData.GetViewMatrix(),
                    cameraOrthographic=cameraData.camera.orthographic,cameraFar=cameraData.camera.farClipPlane};
                owner.results[index]=stage;
                Need(built,"Production public camera producer rejected the actual camera: "+reason);
                Need(color.width==frame.Width&&color.height==frame.Height,"Active attachment and production raster dimensions differ.");
                if(index==0){owner.imported=graph.ImportBuffer(owner.buffer);owner.recordingGraph=graph;}
                else Need(ReferenceEquals(owner.recordingGraph,graph)&&owner.imported.IsValid(),"Both probe stages must share one graph/imported UAV identity.");
                var properties=new MaterialPropertyBlock[DrawsPerStage];
                for(int phase=0;phase<DrawsPerStage;phase++)
                {properties[phase]=new MaterialPropertyBlock();properties[phase].SetVector(Tag,new Vector4(index*DrawsPerStage+phase,owner.request,owner.cameraId,ValuesPerDraw));}
                using(var builder=graph.AddRasterRenderPass<PassData>("Endfield production Outline scoped camera inputs "+index,out var data))
                {
                    data.color=resources.activeColorTexture;data.material=owner.material;data.properties=properties;
                    data.frame=frame;data.result=stage;data.camera=owner.cameraId;data.owner=owner;
                    builder.SetRenderAttachment(data.color,0,AccessFlags.ReadWrite);
                    // Buffer overload of SetRandomAccessAttachment: graph tracks and binds pixel UAV u1.
                    builder.UseBufferRandomAccess(owner.imported,1,AccessFlags.ReadWrite);
                    builder.AllowGlobalStateModification(true);builder.AllowPassCulling(false);
                    builder.SetRenderFunc(static(PassData d,RasterGraphContext context)=>
                    {
                        d.owner.executeCalls++;
                        var result=d.result;var frame=d.frame;
                        try
                        {
                            result.textureUvOrigin=context.GetTextureUVOrigin(in d.color).ToString();
                            result.targetFlipped=SystemInfo.graphicsUVStartsAtTop&&context.GetTextureUVOrigin(in d.color)==TextureUVOrigin.BottomLeft;
                            result.expectedGpuProjection=GL.GetGPUProjectionMatrix(frame.ProjectionCPU,result.targetFlipped);
                            result.bound=EndfieldOutlineCameraInputs.TryBind(in frame,d.camera,in d.color,in context,out result.bindReason);
                            Need(result.bound,"Production camera bind failed inside its actual raster pass: "+result.bindReason);
                            context.cmd.DrawProcedural(Matrix4x4.identity,d.material,0,MeshTopology.Triangles,3,1,d.properties[0]);
                            d.owner.recordedDrawCalls++;
                            EndfieldOutlineCameraInputs.Reset(in context);
                            context.cmd.DrawProcedural(Matrix4x4.identity,d.material,0,MeshTopology.Triangles,3,1,d.properties[1]);
                            d.owner.recordedDrawCalls++;
                            result.rebound=EndfieldOutlineCameraInputs.TryBind(in frame,d.camera,in d.color,in context,out string rebindReason);
                            Need(result.rebound,"Production camera rebind failed: "+rebindReason);
                            result.wrongOwnerRejected=!EndfieldOutlineCameraInputs.TryBind(in frame,~d.camera,in d.color,in context,out result.wrongOwnerReason);
                            Need(result.wrongOwnerRejected,"A mismatched camera unexpectedly owned the production inputs.");
                            context.cmd.DrawProcedural(Matrix4x4.identity,d.material,0,MeshTopology.Triangles,3,1,d.properties[2]);
                            d.owner.recordedDrawCalls++;
                            result.executed=true;
                        }
                        catch(Exception error){result.error=error.ToString();throw;}
                        finally{EndfieldOutlineCameraInputs.Reset(in context);}
                    });
                }
                if(index==Stages-1)owner.armed=false;
            }
        }

        static void Complete(Stage stage,Vector4[] values,int request)
        {
            const float tolerance=2e-5f;int first=stage.index*DrawsPerStage*ValuesPerDraw;
            stage.drawValues=new Vector4[DrawsPerStage*ValuesPerDraw];Array.Copy(values,first,stage.drawValues,0,stage.drawValues.Length);
            for(int phase=0;phase<DrawsPerStage;phase++)
            {
                int row=first+phase*ValuesPerDraw;var tag=new Vector4(stage.index*DrawsPerStage+phase,request,stage.cameraId,ValuesPerDraw);
                for(int index=0;index<ValuesPerDraw;index++)for(int column=0;column<4;column++)
                    Need(float.IsFinite(values[row+index][column]),"The real raster probe left a missing/nonfinite row.");
                Need(Error(values[row+28],tag)==0&&Error(values[row+31],tag)==0,"The draw-time request/camera identity was not retained.");
            }
            Matrix4x4 V(int offset)=>FromColumns(values,first+offset);
            stage.publishedVP=V(0);stage.actualP=V(9);stage.actualVP=V(13);stage.actualV=V(17);stage.actualRawP=V(21);
            stage.publishedState=values[first+4];stage.publishedProjection=values[first+5];stage.publishedScreen=values[first+6];
            stage.publishedJitter=values[first+7];stage.publishedOwner=values[first+8];
            var p=stage.expectedGpuProjection;
            stage.rawProjectionError=Error(stage.actualRawP,p);stage.actualViewError=Error(stage.actualV,stage.cpuView);
            stage.productionVPError=Mathf.Max(Error(stage.publishedVP,p*stage.cpuView),Error(stage.publishedVP,stage.actualVP));
            stage.actualVPCompositionError=Error(stage.actualVP,stage.actualRawP*stage.actualV);
            stage.optimizedProjectionVsRawError=Error(stage.actualP,stage.actualRawP);
            stage.projectionFieldsError=Error(stage.publishedProjection,new Vector4(stage.actualRawP.m11,stage.actualRawP.m22,stage.actualRawP.m23,stage.cameraFar));
            stage.screenError=Error(stage.publishedScreen,new Vector4(stage.width,stage.height,1f/stage.width,1f/stage.height));
            Need(Error(stage.publishedState,new Vector4(1,stage.cameraOrthographic?1:0,p.m11<0?1:-1,1))==0
                &&Error(stage.publishedOwner,new Vector4(stage.cameraId,stage.frame,stage.targetFlipped?1:0,1))==0
                &&Error(stage.publishedJitter,Vector4.zero)==0,"Current-camera ownership/state/jitter transport is invalid.");
            for(int phase=1;phase<DrawsPerStage;phase++)
            {
                int row=first+phase*ValuesPerDraw;
                float clear=Error(FromColumns(values,row),Matrix4x4.identity);
                for(int index=4;index<=8;index++)clear=Mathf.Max(clear,Error(values[row+index],Vector4.zero));
                // Reset must not mutate the pipeline's actual camera matrices.
                clear=Mathf.Max(clear,Error(FromColumns(values,row+9),stage.actualP),Error(FromColumns(values,row+13),stage.actualVP));
                if(phase==1)stage.resetError=clear;else stage.wrongOwnerClearError=clear;
            }
            stage.maximumError=Mathf.Max(stage.productionVPError,stage.rawProjectionError,stage.actualViewError,
                stage.projectionFieldsError,stage.screenError,stage.actualVPCompositionError,stage.resetError,stage.wrongOwnerClearError);
            stage.passed=stage.built&&stage.bound&&stage.rebound&&stage.wrongOwnerRejected&&stage.executed
                &&stage.maximumError<=tolerance&&stage.resetError==0&&stage.wrongOwnerClearError==0;
            Need(stage.passed,"Actual production camera infrastructure failed at "+stage.name+"; inspect per-field errors.");
        }
        static Matrix4x4 FromColumns(Vector4[] values,int first)=>new Matrix4x4(values[first],values[first+1],values[first+2],values[first+3]);
        static List<ScriptableRendererFeature> RuntimeFeatures(ScriptableRenderer renderer)
        {
            var field=typeof(ScriptableRenderer).GetField("m_RendererFeatures",BindingFlags.Instance|BindingFlags.NonPublic);
            var result=field?.GetValue(renderer)as List<ScriptableRendererFeature>;
            Need(result!=null,"The installed renderer runtime feature list changed.");return result;
        }
        public static int ReferenceIdentity(object value)=>ReferenceEquals(value,null)?0:RuntimeHelpers.GetHashCode(value);
        static float Error(Matrix4x4 a,Matrix4x4 b){float error=0;for(int index=0;index<16;index++)error=Mathf.Max(error,Mathf.Abs(a[index]-b[index]));return error;}
        static float Error(Vector4 a,Vector4 b)=>Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y),Mathf.Abs(a.z-b.z),Mathf.Abs(a.w-b.w));
        static void Need(bool condition,string reason){if(!condition)throw new InvalidOperationException(reason);}
    }

    public static class EndfieldOutlineInfrastructureChecks
    {
        const string ScenePath="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Output="TestResults/AkekuriFurNative/outline-infrastructure-gpu.json";
        [Serializable] sealed class Report
        {
            public string schema="endfield-outline-production-infrastructure-gpu-v2",utc,unity,graphicsApi,error,sceneSHA256Before,sceneSHA256After;
            public string scope="Actual public Runtime TryBuild/TryBind camera transport executes inside two RasterGraphContext passes on the existing camera activeColor attachment. One separate warm render initializes the actual pipeline/renderer cache before temporary feature attachment; it supplies no acceptance result. Each measured stage writes a valid bind, explicit Reset and a wrong-camera rejected bind through one imported pixel UAV with declared UseBufferRandomAccess dependencies. Actual draw-time producer values and UNITY_P/VP/V/rawP are read in that same pass; no post-render global/history state or private camera API is used. Runtime feature-list reflection only attaches/removes the temporary diagnostic. Two SingleCameraRequests into one RT (warm1+measured1), no TAA/XR/dynamic-resolution or Player-backbuffer parity. Prelight candidate has its separate report; no Outline geometry/native lighting, LateHair migration, source draw98/Floor101, scene/rendererData/material publication or full-frame parity is claimed.";
            public string firstFailureReport="TestResults/AkekuriFurNative/outline-infrastructure-first-failure-gpu.json",firstFailureSHA256;
            public string pipelineBeforeWarm,pipelineAfterWarm;
            public string rendererLifecycleEvidence="URPAsset.CreatePipeline destroys renderer caches before constructing the pipeline and creating renderers (UniversalRenderPipelineAsset.cs829-831); GetRenderer can create a cache before that pipeline exists and can also rebuild invalidated data (944-947). The first failure had no renderer-identity diagnostics; this mechanism is source-proven, while that historical event remains an inference. The measured renderer identity is checked after the warm and must remain stable through the probe.";
            public bool passed,prelightPassed,sceneSaved,rendererDataChanged,lateHairMigrated;
            public bool rendererRecreatedDuringWarm,rendererStableAfterWarm;
            public int cameraRenders,warmRenders,measuredRenders,gpuProbeDraws,rendererBeforeWarmIdentity,rendererAfterWarmIdentity,
                rendererDataBeforeWarmInstanceId,rendererDataAfterWarmInstanceId;
            public EndfieldOutlineInfrastructureProbe.Diagnostics beforeRequest,afterRequest;
            public EndfieldOutlineInfrastructureProbe.Stage[] stages;
        }
        public static void RunPrelight()=>EndfieldOutlinePrelightChecks.Run();
        public static void RunBatch()
        {
            var report=NewReport();
            try
            {
                Need(Path.GetFullPath(Application.dataPath).TrimEnd('/','\\').Equals("D:\\Unity_Fork\\HoShader\\Tests~\\ZMD_viewer\\UnityProject\\Assets",StringComparison.OrdinalIgnoreCase),"Only the original Viewer project is authorized.");
                report.sceneSHA256Before=Hash(ScenePath);RunPrelight();report.prelightPassed=true;CompileProbe();
                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                RunConfiguredScene(viewer,report);report.sceneSHA256After=Hash(ScenePath);
                Need(report.sceneSHA256Before==report.sceneSHA256After,"The infrastructure check changed the scene file.");
                report.passed=true;Write(report);Debug.Log("ZMD_OUTLINE_INFRASTRUCTURE_PASS draws=6 renders=2(warm1+measured1); no scene or renderer-data writes.");
                if(Application.isBatchMode)EditorApplication.Exit(0);
            }
            catch(Exception error){report.error=error.ToString();if(File.Exists(ScenePath))report.sceneSHA256After=Hash(ScenePath);Write(report);Debug.LogException(error);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}
        }
        public static void RunConfiguredScene(EndfieldViewerController viewer)
        {
            var report=NewReport();report.sceneSHA256Before=Hash(ScenePath);
            try{CompileProbe();RunConfiguredScene(viewer,report);report.sceneSHA256After=Hash(ScenePath);Need(report.sceneSHA256Before==report.sceneSHA256After,"The diagnostic wrote the scene file.");report.passed=true;}
            catch(Exception error){report.error=error.ToString();throw;}
            finally{Write(report);}
        }
        static void RunConfiguredScene(EndfieldViewerController viewer,Report report)
        {
            Need(viewer!=null&&viewer.characters!=null&&viewer.gameObject.scene.path==ScenePath&&!EditorApplication.isPlaying,
                "Use the already-open canonical Viewer scene in the editor batch process.");
            int target=Array.FindIndex(viewer.characters,entry=>entry?.definition?.characterId=="chr_0019_karin");
            Need(target>=0&&viewer.characters[target].IsAvailable,"The saved Akekuri actor is unavailable.");
            var snapshot=new SceneScope(viewer);RenderTexture destination=null;var oldActive=RenderTexture.active;
            try
            {
                Need(viewer.SelectCharacter(target),"Could not select the existing Akekuri camera.");viewer.SetPaused(true);
                var camera=viewer.Controls.previewCamera;var data=camera.GetUniversalAdditionalCameraData();
                Need(data.antialiasing!=AntialiasingMode.TemporalAntiAliasing&&!camera.allowDynamicResolution,"The actual source camera must already use a non-temporal, fixed-resolution path.");
                var pipeline=UniversalRenderPipeline.asset;
                var registered=pipeline.rendererDataList.ToArray();
                var rendererBeforeWarm=data.scriptableRenderer;
                var rendererData=registered.First(value=>value!=null&&ReferenceEquals(pipeline.GetRenderer(Array.IndexOf(registered,value)),rendererBeforeWarm));
                string originalRenderer=EditorJsonUtility.ToJson(rendererData);bool dirty=EditorUtility.IsDirty(rendererData);
                destination=new RenderTexture(960,720,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){name="Temporary public Outline camera infrastructure request",antiAliasing=1,hideFlags=HideFlags.HideAndDontSave};
                Need(destination.Create(),"Could not create the diagnostic render destination.");
                report.rendererBeforeWarmIdentity=EndfieldOutlineInfrastructureProbe.ReferenceIdentity(rendererBeforeWarm);
                report.rendererDataBeforeWarmInstanceId=rendererData.GetInstanceID();
                report.pipelineBeforeWarm=RenderPipelineManager.currentPipeline?.GetType().FullName??"null";
                // The first Submit can create the pipeline and destroy a renderer cache
                // obtained from AdditionalCameraData before that pipeline existed.
                // Attach only AFTER this separate initialization render. It is not a retry
                // and never replaces the six required measured probe draws below.
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=destination});
                report.cameraRenders++;report.warmRenders++;
                report.pipelineAfterWarm=RenderPipelineManager.currentPipeline?.GetType().FullName??"null";
                CheckShaderErrors(Shader.Find("HoShader/Endfield/URP/Character"));
                var rendererAfterWarm=data.scriptableRenderer;
                report.rendererAfterWarmIdentity=EndfieldOutlineInfrastructureProbe.ReferenceIdentity(rendererAfterWarm);
                report.rendererRecreatedDuringWarm=!ReferenceEquals(rendererBeforeWarm,rendererAfterWarm);
                registered=pipeline.rendererDataList.ToArray();
                var rendererDataAfterWarm=registered.First(value=>value!=null&&ReferenceEquals(pipeline.GetRenderer(Array.IndexOf(registered,value)),rendererAfterWarm));
                report.rendererDataAfterWarmInstanceId=rendererDataAfterWarm.GetInstanceID();
                Need(rendererDataAfterWarm==rendererData,"Initialization unexpectedly changed the selected renderer-data asset.");
                using(var probe=EndfieldOutlineInfrastructureProbe.Attach(camera))
                {
                    probe.Request();report.beforeRequest=probe.CaptureDiagnostics();
                    Need(report.beforeRequest.rendererMatchesAttachment&&report.beforeRequest.featurePresentInCurrentList
                        &&report.beforeRequest.armed&&report.beforeRequest.materialAlive&&report.beforeRequest.bufferAlive,
                        "The initialized renderer did not retain the armed runtime feature: "+JsonUtility.ToJson(report.beforeRequest));
                    try
                    {
                        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=destination});
                        report.cameraRenders++;report.measuredRenders++;
                        CheckShaderErrors(Shader.Find(EndfieldOutlineInfrastructureProbe.ShaderName));
                        CheckShaderErrors(Shader.Find("HoShader/Endfield/URP/Character"));
                        report.afterRequest=probe.CaptureDiagnostics();report.stages=probe.SnapshotStages();
                        report.rendererStableAfterWarm=report.afterRequest.rendererMatchesAttachment&&report.afterRequest.featurePresentInCurrentList;
                        Need(report.rendererStableAfterWarm,"The renderer cache changed again after the explicit warm; measured feature ownership failed: "+JsonUtility.ToJson(report.afterRequest));
                        report.stages=probe.Readback();report.gpuProbeDraws=report.stages.Length*3;
                        Need(report.stages.Length==2&&report.stages.All(stage=>stage.passed)
                            &&report.gpuProbeDraws==6&&report.cameraRenders==2&&report.warmRenders==1&&report.measuredRenders==1,
                            "Both actual raster stages/six draws are required after exactly one separate warm.");
                    }
                    finally
                    {
                        report.afterRequest=probe.CaptureDiagnostics();
                        if(report.stages==null||report.stages.Length==0)report.stages=probe.SnapshotStages();
                    }
                }
                report.rendererDataChanged=originalRenderer!=EditorJsonUtility.ToJson(rendererData)||dirty!=EditorUtility.IsDirty(rendererData);
                Need(!report.rendererDataChanged,"Temporary diagnostic attachment changed serialized renderer data or its dirty state.");
            }
            finally{if(destination!=null){destination.Release();Object.DestroyImmediate(destination);}RenderTexture.active=oldActive;snapshot.Dispose();}
        }
        sealed class SceneScope:IDisposable
        {
            readonly EndfieldViewerController viewer;readonly string viewerJson;readonly Dictionary<Object,string> serialized=new Dictionary<Object,string>();
            readonly Dictionary<GameObject,bool> active=new Dictionary<GameObject,bool>();readonly Dictionary<Transform,(Vector3,Quaternion,Vector3)> poses=new Dictionary<Transform,(Vector3,Quaternion,Vector3)>();
            readonly Dictionary<Animator,(bool,float)> animators=new Dictionary<Animator,(bool,float)>();
            public SceneScope(EndfieldViewerController viewer)
            {
                this.viewer=viewer;viewerJson=EditorJsonUtility.ToJson(viewer);
                foreach(var entry in viewer.characters.Where(entry=>entry?.root!=null))
                {
                    active[entry.root]=entry.root.activeSelf;
                    foreach(var transform in entry.root.GetComponentsInChildren<Transform>(true))poses[transform]=(transform.localPosition,transform.localRotation,transform.localScale);
                    if(entry.controls!=null){serialized[entry.controls]=EditorJsonUtility.ToJson(entry.controls);var camera=entry.controls.previewCamera;
                        if(camera!=null){serialized[camera]=EditorJsonUtility.ToJson(camera);
                            foreach(var component in camera.GetComponents<MonoBehaviour>())if(component!=null)serialized[component]=EditorJsonUtility.ToJson(component);
                            poses[camera.transform]=(camera.transform.localPosition,camera.transform.localRotation,camera.transform.localScale);}}
                    if(entry.animator!=null)animators[entry.animator]=(entry.animator.enabled,entry.animator.speed);
                }
            }
            public void Dispose()
            {
                foreach(var pair in serialized)if(pair.Key!=null)EditorJsonUtility.FromJsonOverwrite(pair.Value,pair.Key);
                foreach(var pair in active)if(pair.Key!=null)pair.Key.SetActive(pair.Value);
                foreach(var pair in poses)if(pair.Key!=null){pair.Key.localPosition=pair.Value.Item1;pair.Key.localRotation=pair.Value.Item2;pair.Key.localScale=pair.Value.Item3;}
                foreach(var pair in animators)if(pair.Key!=null){pair.Key.enabled=pair.Value.Item1;pair.Key.speed=pair.Value.Item2;}
                EditorJsonUtility.FromJsonOverwrite(viewerJson,viewer);
            }
        }
        static void CompileProbe()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&QualitySettings.activeColorSpace==ColorSpace.Linear,"Use the original linear D3D11 Viewer.");
            var shader=Shader.Find(EndfieldOutlineInfrastructureProbe.ShaderName);Need(shader!=null&&shader.isSupported,"Stage both infrastructure helper files.");
            bool oldAsync=ShaderUtil.allowAsyncCompilation;var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            try{ShaderUtil.allowAsyncCompilation=false;ShaderUtil.CompilePass(material,0,true);CheckShaderErrors(shader);}
            finally{ShaderUtil.allowAsyncCompilation=oldAsync;Object.DestroyImmediate(material);}
        }
        static void CheckShaderErrors(Shader shader){Need(shader!=null,"A required shader is missing.");foreach(var message in ShaderUtil.GetShaderMessages(shader))if(message.severity.ToString()=="Error")throw new InvalidOperationException(message.message);}
        static Report NewReport()
        {
            var report=new Report{utc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            if(File.Exists(report.firstFailureReport))report.firstFailureSHA256=Hash(report.firstFailureReport);return report;
        }
        static void Write(Report report){Directory.CreateDirectory(Path.GetDirectoryName(Output));File.WriteAllText(Output,JsonUtility.ToJson(report,true)+"\n");}
        static string Hash(string path){using var stream=File.OpenRead(path);using var sha=SHA256.Create();return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string reason){if(!condition)throw new InvalidOperationException(reason);}
    }
}
