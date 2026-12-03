using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using HoShader.ClothURP.Editor;
using HoShader.HairURP.Editor;
using HoShader.SkinStylizedURP.Editor;
using HoShader.EnvironmentURP.Editor;
using HoShader.EffectURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Run in an isolated URP host containing the five specialized material packages.
// Every capture starts with its own cleared depth: no camera-depth or DepthOnly priming.
public static class HoMaterialBufferReadback
{
    const int Size = 33, Center = Size * 16 + 16;
    const uint Owner = 0xABCD, BehindOwner = 0x1234;
    const string Msaa = "_HO_OBJECT_BUFFER_MSAA", Selection = "_HO_OBJECT_BUFFER_SELECTION";
    static readonly string[] Shaders = {
        "Ho/Cloth/URP/Cloth", "Ho/Hair/URP/Hair", "Ho/Skin/URP/Stylized",
        "Ho/Skin/URP/Eye", "Ho/Environment/URP/Lit", "Ho/Effect/URP/Layered Toon"
    };
    static readonly List<string> Failures = new List<string>();
    static int assertions;
    [StructLayout(LayoutKind.Sequential)] struct Part
    {
        public uint partId, nameHash, tags, canonicalPartId;
        public float thickness, curvature, transmittance, roughness, metallic, reflectance, planarReflectionStrength;
        public uint materialClass;
        public Vector4 displayColor;
    }
    [StructLayout(LayoutKind.Sequential)] struct Group { public uint rowBase, slotCount, tags, reserved; }

    public static void Run()
    {
        ShaderUtil.allowAsyncCompilation = false;
        Failures.Clear(); assertions = 0;
        var previousPipeline = GraphicsSettings.defaultRenderPipeline;
        var previousQuality = QualitySettings.renderPipeline;
        bool previousMsaa = Shader.IsKeywordEnabled(Msaa), previousSelection = Shader.IsKeywordEnabled(Selection);
        var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        var feature = ScriptableObject.CreateInstance<HoMaterialBufferCapture>();
        rendererData.rendererFeatures.Add(feature);
        var pipeline = UniversalRenderPipelineAsset.Create(rendererData);
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        var camera = new GameObject("Buffer contract camera").AddComponent<Camera>();
        camera.enabled = false; camera.transform.position = new Vector3(0,0,-3);
        camera.orthographic = true; camera.orthographicSize = 1.25f; camera.nearClipPlane = .1f;
        var destination = new RenderTexture(Size,Size,24); destination.Create();
        var depth = new RenderTexture(Size,Size,24,RenderTextureFormat.Depth); depth.Create();
        var targets = Enumerable.Range(0,7).Select(_ => new RenderTexture(Size,Size,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)).ToArray();
        foreach (var target in targets) target.Create();
        var sampleId = new RenderTexture(Size,Size,0,UnityEngine.Experimental.Rendering.GraphicsFormat.R16_UNorm); sampleId.Create();
        var hole = new Texture2D(1,1,TextureFormat.RGBA32,false,true);
        hole.SetPixel(0,0,new Color(1,1,1,0)); hole.Apply();
        var authoredNormal = new Vector3(.2f,.4f,-Mathf.Sqrt(.8f));
        var authoredTangent = Vector3.ProjectOnPlane(Vector3.right,authoredNormal).normalized;
        var mesh = new Mesh {
            vertices = new[]{new Vector3(-1,-1),new Vector3(-1,1),new Vector3(1,1),new Vector3(1,-1)},
            normals = Enumerable.Repeat(authoredNormal,4).ToArray(),
            tangents = Enumerable.Repeat(new Vector4(authoredTangent.x,authoredTangent.y,authoredTangent.z,-1),4).ToArray(),
            uv = new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},
            triangles = new[]{0,1,2,0,2,3}
        };
        using var parts = new GraphicsBuffer(GraphicsBuffer.Target.Structured,256,64);
        using var groups = new GraphicsBuffer(GraphicsBuffer.Target.Structured,256,16);
        var partRows = new Part[256];
        partRows[Owner & 255] = new Part {partId=Owner,tags=255};
        partRows[BehindOwner & 255] = new Part {partId=BehindOwner,tags=255};
        var groupRows = new Group[256];
        groupRows[Owner >> 8] = groupRows[BehindOwner >> 8] = new Group {slotCount=256};
        parts.SetData(partRows); groups.SetData(groupRows);
        Shader.SetGlobalBuffer("_HoObjectBufferEntries",parts); Shader.SetGlobalBuffer("_HoObjectBufferGroups",groups);
        Shader.SetGlobalFloat("_HoObjectBufferPartCount",256);
        Shader.SetGlobalVector("_HoSemanticLaneIds0",new Vector4(17,23,35,41));
        Shader.SetGlobalVector("_HoSemanticLaneIds1",new Vector4(0,63,99,255));
        Shader.SetGlobalVector("_HoSemanticLaneTagMasks0",new Vector4(1,2,4,8));
        Shader.SetGlobalVector("_HoSemanticLaneTagMasks1",new Vector4(0,0,64,128));
        Shader.DisableKeyword(Msaa); Shader.DisableKeyword(Selection);
        try
        {
            foreach (string shaderName in Shaders)
            {
                Debug.Log("HO_BUFFER_BEGIN "+shaderName);
                var shader = Shader.Find(shaderName);
                if (shader == null || !shader.isSupported) { Check(false,shaderName+": supported shader"); continue; }
                var material = CreateMaterial(shader);
                var behindMaterial = CreateMaterial(shader); behindMaterial.renderQueue = 2100;
                var front = CreateObject("Buffer front",mesh,material,Vector3.zero,(19u<<16)|Owner);
                var back = CreateObject("Buffer back",mesh,behindMaterial,new Vector3(0,0,.25f),BehindOwner);
                back.gameObject.SetActive(false);
                Color[] Capture(string mode,int count)
                {
                    Compile(material,mode); Compile(behindMaterial,mode);
                    using var capture = new HoMaterialBufferCapture.CapturePass(mode,depth,targets.Take(count).ToArray());
                    feature.Capture = capture;
                    try { RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=destination}); }
                    finally { feature.Capture=null; }
                    return targets.Take(count).Select(t=>Read(t).GetData<Color>()[Center]).ToArray();
                }
                int startFailures = Failures.Count;
                try
                {
                    var surface = Capture("HoGeometrySurfaceUnified",7);
                    Close(surface[0],new Color(.2f,.4f,.6f,1),shaderName+": surface color");
                    Near(surface[2].a,1,shaderName+": geometry-normal validity");
                    PackedOwnerBytes(surface[3],Owner,shaderName+": surface owner");
                    Near(surface[5].a,1,shaderName+": writer validity");
                    back.gameObject.SetActive(true);
                    var nearest = Capture("HoGeometrySurfaceUnified",7);
                    Close(nearest[0],surface[0],shaderName+": nearest surface color");
                    PackedOwnerBytes(nearest[3],Owner,shaderName+": nearest surface owner");
                    front.SetShaderUserValue(0);
                    var unregistered = Capture("HoGeometrySurfaceUnified",7);
                    PackedOwnerBytes(unregistered[3],0,shaderName+": unregistered numeric surface");
                    Near(unregistered[5].a,1,shaderName+": unregistered writer remains valid");
                    front.SetShaderUserValue((19u<<16)|Owner); back.gameObject.SetActive(false);

                    var geometry = Capture("HoGeometryBuffer",1)[0];
                    Near(geometry.a,3,shaderName+": geometry linear eye depth",.01f);
                    var geometryNormal = new Vector3(geometry.r*2-1,geometry.g*2-1,geometry.b*2-1).normalized;
                    Check(Mathf.Abs(Vector3.Dot(geometryNormal,authoredNormal))>.999f,shaderName+": geometry normal encoding");
                    Check(Vector3.Dot(DecodeOct(new Vector2(surface[1].r,surface[1].g)),geometryNormal)>.999f,shaderName+": surface shading normal matches geometry writer");
                    Check(Mathf.Abs(Vector3.Dot(DecodeOct(new Vector2(surface[1].b,surface[1].a)),authoredNormal))>.999f,shaderName+": surface mesh normal encoding");
                    back.gameObject.SetActive(true);
                    Near(Capture("HoGeometryBuffer",1)[0].a,3,shaderName+": nearest geometry depth",.01f);
                    back.gameObject.SetActive(false);
                    var identity = Capture("HoObjectBuffer",3);
                    OwnerBytes(identity[0],Owner,shaderName+": object owner");
                    Near(identity[2].r,1,shaderName+": object coverage");
                    back.gameObject.SetActive(true);
                    OwnerBytes(Capture("HoObjectBuffer",3)[0],Owner,shaderName+": nearest object owner");
                    front.SetShaderUserValue(0);
                    OwnerBytes(Capture("HoObjectBuffer",3)[0],BehindOwner,shaderName+": owner zero cannot claim object depth");
                    front.SetShaderUserValue((19u<<16)|Owner); back.gameObject.SetActive(false);
                    Shader.EnableKeyword(Msaa); Compile(material,"HoObjectBuffer");
                    using (var capture = new HoMaterialBufferCapture.CapturePass("HoObjectBuffer",depth,new[]{sampleId}))
                    {
                        feature.Capture=capture;
                        try { RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=destination}); }
                        finally {feature.Capture=null;}
                    }
                    Check(Read(sampleId).GetData<ushort>()[Center]==Owner,shaderName+": R16 owner packing");
                    Shader.DisableKeyword(Msaa);

                    if (PassIndex(shader,"HoSurfaceSemantic")>=0)
                    {
                        var semantic=Capture("HoSurfaceSemantic",5);
                        OwnerBytes(semantic[0],Owner,shaderName+": semantic owner");
                        Close(semantic[1],new Color(17/255f,.625f,23/255f,.625f),shaderName+": semantic lanes 0/1");
                        Close(semantic[3],Color.clear,shaderName+": inactive semantic lanes");
                        back.gameObject.SetActive(true);
                        OwnerBytes(Capture("HoSurfaceSemantic",5)[0],Owner,shaderName+": nearest semantic owner");
                        front.SetShaderUserValue(0);
                        OwnerBytes(Capture("HoSurfaceSemantic",5)[0],BehindOwner,shaderName+": owner zero cannot claim semantic depth");
                        front.SetShaderUserValue((19u<<16)|Owner); back.gameObject.SetActive(false);
                    }
                    if (PassIndex(shader,"HoSurfaceCorrelatedV1")>=0)
                        Close(Capture("HoSurfaceCorrelatedV1",1)[0],new Color(0xAB/255f,0xCD/255f,.625f,1),shaderName+": correlated owner packet");

                    material.mainTexture=hole;
                    if (material.HasProperty("_CoverageMap"))
                    {
                        if (material.HasProperty("_AlphaSource")) material.SetFloat("_AlphaSource", 1);
                        material.SetTexture("_CoverageMap", Texture2D.blackTexture);
                    }
                    Mode(material,1); material.renderQueue=2000;
                    Near(Capture("HoGeometrySurfaceUnified",7)[5].a,0,shaderName+": cutout leaves surface clear");
                    Near(Capture("HoGeometryBuffer",1)[0].a,0,shaderName+": cutout leaves geometry clear");
                    Near(Capture("HoObjectBuffer",3)[2].r,0,shaderName+": cutout leaves object coverage clear");
                    material.mainTexture=Texture2D.whiteTexture;
                    if(material.HasProperty("_CoverageMap"))material.SetTexture("_CoverageMap",Texture2D.whiteTexture);
                    if (material.HasProperty("_SurfaceMode") || material.HasProperty("_Surface") || material.HasProperty("_RenderMode"))
                    {
                        Mode(material,2); material.renderQueue=2000;
                        // Exercise shader-side exclusion too, rather than relying only on the saved pass switch.
                        material.SetShaderPassEnabled("HoGeometrySurfaceUnified",true);
                        Near(Capture("HoGeometrySurfaceUnified",7)[5].a,0,shaderName+": transparent cannot publish numeric surface");
                    }
                    Mode(material,0);
                    Check(!ShaderUtil.ShaderHasError(shader),shaderName+": shader compilation");
                }
                catch(Exception e) { Failures.Add(shaderName+": "+e.Message); Debug.LogException(e); }
                finally
                {
                    Shader.DisableKeyword(Msaa);
                    Object.DestroyImmediate(front.gameObject);Object.DestroyImmediate(back.gameObject);
                    Object.DestroyImmediate(material);Object.DestroyImmediate(behindMaterial);
                }
                Debug.Log("HO_BUFFER_FAMILY "+shaderName+" failures="+(Failures.Count-startFailures));
            }
            foreach(string failure in Failures)Debug.LogError("HO_BUFFER_FAILURE "+failure);
            if(Failures.Count>0)throw new InvalidOperationException("Ho buffer writer contract: "+Failures.Count+" failures");
            Debug.Log("HO_MATERIAL_BUFFER_GPU_OK shaders="+Shaders.Length+" assertions="+assertions+" backend="+SystemInfo.graphicsDeviceType);
        }
        finally
        {
            Shader.SetGlobalFloat("_HoObjectBufferPartCount",0);
            if(previousMsaa)Shader.EnableKeyword(Msaa);else Shader.DisableKeyword(Msaa);
            if(previousSelection)Shader.EnableKeyword(Selection);else Shader.DisableKeyword(Selection);
            GraphicsSettings.defaultRenderPipeline=previousPipeline;QualitySettings.renderPipeline=previousQuality;
            foreach(var target in targets)Object.DestroyImmediate(target);
            foreach(Object item in new Object[]{sampleId,depth,destination,hole,mesh,camera.gameObject,pipeline,feature,rendererData})Object.DestroyImmediate(item);
        }
    }

    static Material CreateMaterial(Shader shader)
    {
        var m=new Material(shader);
        if(m.HasProperty("_Cull"))m.SetFloat("_Cull",0);
        if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",new Color(.2f,.4f,.6f,1));
        if(m.HasProperty("_Color"))m.SetColor("_Color",new Color(.2f,.4f,.6f,1));
        if(m.HasProperty("_HoSemanticWeight"))m.SetFloat("_HoSemanticWeight",.625f);
        Mode(m,0);m.renderQueue=2000;
        return m;
    }
    static void Mode(Material m,int mode)
    {
        switch(m.shader.name)
        {
            case "Ho/Cloth/URP/Cloth":m.SetFloat("_SurfaceMode",mode);ClothMaterialUtility.SyncMaterial(m);break;
            case "Ho/Hair/URP/Hair":HairMaterialUtility.SetSurfaceMode(m,(HairMaterialUtility.SurfaceMode)mode);break;
            case "Ho/Skin/URP/Stylized":m.SetFloat("_AlphaClip",mode==1?1:0);SkinMaterialUtility.SyncMaterial(m);break;
            case "Ho/Skin/URP/Eye":m.SetFloat("_SurfaceMode",mode);EyeMaterialUtility.SyncMaterial(m);break;
            case "Ho/Environment/URP/Lit":m.SetFloat("_Surface",mode==2?1:0);m.SetFloat("_AlphaClip",mode==1?1:0);EnvironmentMaterialUtility.SyncMaterial(m);break;
            case "Ho/Effect/URP/Layered Toon":EffectMaterialUtility.ApplyRenderMode(m,mode);break;
        }
        // This fixture exercises Ho writes, not the normal camera's lighting/depth passes.
        // In particular, do not compile a family's full Forward light variants during an MRT check.
        foreach(string pass in new[]{"UniversalForwardOnly","UniversalForward","SRPDefaultUnlit","DepthOnly","DepthNormalsOnly","MotionVectors"})
            m.SetShaderPassEnabled(pass,false);
    }
    static MeshRenderer CreateObject(string name,Mesh mesh,Material material,Vector3 position,uint owner)
    {
        var obj=new GameObject(name);obj.transform.position=position;
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;var renderer=obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=material;renderer.SetShaderUserValue(owner);return renderer;
    }
    static int PassIndex(Shader shader,string mode)
    {
        for(int i=0;i<shader.passCount;i++)if(shader.FindPassTagValue(i,new ShaderTagId("LightMode")).name==mode)return i;
        return -1;
    }
    static void Compile(Material material,string mode)
    {
        int index=PassIndex(material.shader,mode);
        if(index<0)throw new InvalidOperationException("Missing "+mode);
        ShaderUtil.CompilePass(material,index,true);
    }
    static AsyncGPUReadbackRequest Read(RenderTexture target)
    {
        var read=AsyncGPUReadback.Request(target);read.WaitForCompletion();
        if(read.hasError)throw new InvalidOperationException("GPU readback "+target.graphicsFormat);return read;
    }
    static Vector3 DecodeOct(Vector2 packed)
    {
        var n=new Vector3(packed.x*2-1,packed.y*2-1,1-Mathf.Abs(packed.x*2-1)-Mathf.Abs(packed.y*2-1));
        float t=Mathf.Clamp01(-n.z);n.x+=n.x>=0?-t:t;n.y+=n.y>=0?-t:t;return n.normalized;
    }
    static void Check(bool value,string message){assertions++;if(!value){Failures.Add(message);Debug.LogError("HO_BUFFER_CHECK "+message);}}
    static void Near(float actual,float expected,string name,float epsilon=.006f)=>Check(Mathf.Abs(actual-expected)<epsilon,name+" actual="+actual+" expected="+expected);
    static void Close(Color actual,Color expected,string name){Near(actual.r,expected.r,name+" R");Near(actual.g,expected.g,name+" G");Near(actual.b,expected.b,name+" B");Near(actual.a,expected.a,name+" A");}
    static void PackedOwnerBytes(Color actual,uint owner,string name) =>
        OwnerBytes(new Color(actual.g,actual.b,0,0),owner,name);

    static void OwnerBytes(Color actual,uint owner,string name){Near(actual.r,(owner>>8)/255f,name+" high");Near(actual.g,(owner&255)/255f,name+" low");}
}

public sealed class HoMaterialBufferCapture : ScriptableRendererFeature
{
    public CapturePass Capture;
    public override void Create(){}
    public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data){if(Capture!=null)renderer.EnqueuePass(Capture);}
    public sealed class CapturePass : ScriptableRenderPass,IDisposable
    {
        readonly string mode;readonly RTHandle depth;readonly RTHandle[] targets;
        public CapturePass(string mode,RenderTexture depth,RenderTexture[] targets)
        {
            this.mode=mode;this.depth=RTHandles.Alloc(depth);this.targets=targets.Select(t=>RTHandles.Alloc(t)).ToArray();
            renderPassEvent=RenderPassEvent.BeforeRenderingOpaques;
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var rendering=frame.Get<UniversalRenderingData>();var camera=frame.Get<UniversalCameraData>();var lights=frame.Get<UniversalLightData>();
            var settings=RenderingUtils.CreateDrawingSettings(new ShaderTagId(mode),rendering,camera,lights,SortingCriteria.CommonOpaque);
            using var builder=graph.AddRasterRenderPass<Data>("Ho material buffer writer contract",out var pass);
            pass.renderers=graph.CreateRendererList(new RendererListParams(rendering.cullResults,settings,new FilteringSettings(RenderQueueRange.opaque)));
            builder.UseRendererList(pass.renderers);
            for(int i=0;i<targets.Length;i++)builder.SetRenderAttachment(graph.ImportTexture(targets[i]),i,AccessFlags.WriteAll);
            builder.SetRenderAttachmentDepth(graph.ImportTexture(depth),AccessFlags.WriteAll);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static(Data data,RasterGraphContext context)=>{
                context.cmd.ClearRenderTarget(RTClearFlags.All,Color.clear,1f,0);
                context.cmd.DrawRendererList(data.renderers);
            });
        }
        public void Dispose(){RTHandles.Release(depth);foreach(var target in targets)RTHandles.Release(target);}
        sealed class Data { public RendererListHandle renderers; }
    }
}
