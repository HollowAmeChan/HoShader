using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using HoShader.SkinStylizedURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using Object=UnityEngine.Object;

// Copy this file and SkinStencilProbe.shader to an isolated Linear GPU host's Assets/Editor.
public static class SkinStencilChecks
{
    private const int Size=32;
    private static int checks;
    public static void Run()
    {
        Require(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"GPU host");
        ShaderUtil.allowAsyncCompilation=false;
        using var f=new Fixture();
        foreach(Material material in new[]{f.Skin,f.Eye})
        {
            Defaults(material);
            var included=material==f.Skin?new[]{"Forward","DepthOnly","DepthNormals","HO_OBJECT_BUFFER","HoGeometrySurfaceUnified","HoGeometryCoverage",
                "HO_SURFACE_SEMANTIC","HO_SURFACE_CORRELATED_V1","HO_GEOMETRY_BUFFER","HO_CHARACTER_CAPTURE"}
                :new[]{"Forward","DepthOnly","DepthNormals","HO_OBJECT_BUFFER","HoGeometrySurfaceUnified","HoGeometryCoverage","HO_GEOMETRY_BUFFER","HO_CHARACTER_CAPTURE"};
            foreach(string pass in included)
            {
                if(pass=="HO_SURFACE_CORRELATED_V1" && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)continue;
                f.Reset();State(material,42,CompareFunction.Always,StencilOp.Replace);
                f.Draw(material,pass);f.Expect(42,true,material.shader.name+" "+pass+" writes base stencil");
            }
            var excluded=material==f.Skin?new[]{"ShadowCaster","Outline","HO_OUTLINE_NORMAL_DEPTH"}:new[]{"ShadowCaster"};
            foreach(string pass in excluded)
            {
                f.Reset();State(material,42,CompareFunction.Always,StencilOp.Replace);
                f.Draw(material,pass);f.Expect(0,true,material.shader.name+" "+pass+" keeps independent/default stencil");
            }
            f.Reset();State(material,42,CompareFunction.Never,StencilOp.Keep,StencilOp.Replace);
            f.Draw(material,"Forward");f.Expect(42,true,material.shader.name+" failed stencil test executes Fail");
            f.Reset();State(material,0,CompareFunction.Always,StencilOp.Keep);
            f.Draw(material,"Forward",-.1f);
            State(material,42,CompareFunction.Always,StencilOp.Keep,StencilOp.Keep,StencilOp.Replace);
            f.Draw(material,"Forward",.1f);f.Expect(42,true,material.shader.name+" failed depth test executes ZFail");
            f.Reset();State(material,165,CompareFunction.Always,StencilOp.Replace);material.SetFloat("_StencilWriteMask",15);
            f.Draw(material,"Forward");f.Expect(5,true,material.shader.name+" write mask preserves high bits");
            f.Reset();State(material,42,CompareFunction.Always,StencilOp.Replace);f.Draw(material,"Forward");
            State(material,170,CompareFunction.Equal,StencilOp.Zero);material.SetFloat("_StencilReadMask",127);
            f.Draw(material,"Forward");f.Expect(0,true,material.shader.name+" comparison respects read mask");
        }
        // Actual Hiro sequence: face writes42; the left eyebrow inverts all8 bits to213.
        f.Reset();State(f.Skin,42,CompareFunction.Always,StencilOp.Replace);f.Draw(f.Skin,"Forward");
        State(f.Eye,42,CompareFunction.Always,StencilOp.Invert);f.Draw(f.Eye,"Forward",-.05f,true);
        f.ExpectSplit(42,false,true,"Hiro face42 -> eyebrow Invert -> Equal42 composition");
        f.ExpectSplit(213,true,false,"Hiro inverted eyebrow is exactly213");
        // Alue's actual face reference51 is distinct from Hiro's42.
        f.Reset();State(f.Skin,51,CompareFunction.Always,StencilOp.Replace);f.Draw(f.Skin,"Forward");
        f.Expect(51,true,"Alue face writes51");f.Expect(42,false,"Alue51 cannot pass Equal42");
        Require(!ShaderUtil.ShaderHasError(f.Skin.shader)&&!ShaderUtil.ShaderHasError(f.Eye.shader),"no shader errors");
        Debug.Log($"SKIN_STENCIL_GPU_OK {SystemInfo.graphicsDeviceType} checks={checks}");
    }
    private static void Defaults(Material material)
    {
        Require(material.GetFloat("_StencilRef")==0&&material.GetFloat("_StencilReadMask")==255&&material.GetFloat("_StencilWriteMask")==255
            &&material.GetFloat("_StencilComp")==8&&material.GetFloat("_StencilPass")==0&&material.GetFloat("_StencilFail")==0
            &&material.GetFloat("_StencilZFail")==0,material.shader.name+" neutral stencil defaults");
    }
    private static void State(Material material,int reference,CompareFunction compare,StencilOp pass,StencilOp fail=StencilOp.Keep,StencilOp depthFail=StencilOp.Keep)
    {
        material.SetFloat("_StencilRef",reference);material.SetFloat("_StencilReadMask",255);material.SetFloat("_StencilWriteMask",255);
        material.SetFloat("_StencilComp",(float)compare);material.SetFloat("_StencilPass",(float)pass);
        material.SetFloat("_StencilFail",(float)fail);material.SetFloat("_StencilZFail",(float)depthFail);
    }
    private static void Require(bool condition,string name){checks++;if(!condition)throw new InvalidOperationException("Skin stencil: "+name);}
    [StructLayout(LayoutKind.Sequential)] private struct Part
    {
        public uint partId,nameHash,tags,canonicalPartId;
        public float thickness,curvature,transmittance,roughness,metallic,reflectance,planarReflectionStrength;
        public uint materialClass;public Vector4 displayColor;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Group{public uint rowBase,slotCount,tags,reserved;}
    private sealed class Fixture:IDisposable
    {
        public readonly Material Skin,Eye;
        private readonly Material probe;
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        private readonly Camera camera;
        private readonly UniversalRendererData rendererData;
        private readonly UniversalRenderPipelineAsset pipeline;
        private readonly SkinStencilCaptureFeature feature;
        private readonly RenderPipelineAsset priorDefault=GraphicsSettings.defaultRenderPipeline,priorQuality=QualitySettings.renderPipeline;
        private readonly RenderTexture destination;
        private readonly RenderTexture[] colors=new RenderTexture[7];
        private readonly RenderTexture depth;
        private readonly Texture2D readback;
        private readonly GraphicsBuffer parts,groups;
        public Fixture()
        {
            Skin=Create("Ho/Skin/URP/Stylized");Eye=Create("Ho/Skin/URP/Eye");probe=Create("Hidden/HoShader/SkinStencilProbe");
            foreach(var material in new[]{Skin,Eye})
            {
                material.SetFloat("_Cull",2);material.SetFloat("_UseEmission",1);material.SetColor("_EmissionColor",Color.red);
                material.SetFloat("_MainLightStrength",0);material.SetFloat("_OcclusionStrength",0);
            }
            Skin.SetFloat("_EnvironmentDiffuseStrength",0);Skin.SetFloat("_EnvironmentReflectionStrength",0);Skin.SetFloat("_IndirectStrength",0);
            Skin.SetFloat("_DirectSpecularStrength",0);Skin.SetFloat("_OutlineEnabled",1);
            Eye.SetFloat("_EnvironmentDiffuse",0);Eye.SetFloat("_EnvironmentReflection",0);Eye.SetFloat("_SpecularStrength",0);
            SkinShaderGUI.SyncMaterial(Skin);EyeShaderGUI.SyncMaterial(Eye);
            mesh=new Mesh{vertices=new[]{new Vector3(-1,-1),new Vector3(-1,1),new Vector3(1,1),new Vector3(1,-1)},
                normals=Enumerable.Repeat(Vector3.back,4).ToArray(),tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray(),
                uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},triangles=new[]{0,1,2,0,2,3,2,1,0,3,2,0}};
            var obj=new GameObject("Stencil source mesh");obj.AddComponent<MeshFilter>().sharedMesh=mesh;renderer=obj.AddComponent<MeshRenderer>();renderer.sharedMaterial=Skin;renderer.SetShaderUserValue(0x101);obj.layer=31;
            camera=new GameObject("Stencil matrices").AddComponent<Camera>();camera.enabled=false;camera.transform.position=new Vector3(0,0,-3);
            camera.cullingMask=1<<31;camera.orthographic=true;camera.orthographicSize=.95f;camera.aspect=1;camera.nearClipPlane=.1f;camera.farClipPlane=10;
            for(int i=0;i<colors.Length;i++){colors[i]=new RenderTexture(new RenderTextureDescriptor(Size,Size,GraphicsFormat.R32G32B32A32_SFloat,GraphicsFormat.None));Require(colors[i].Create(),"create color");}
            depth=new RenderTexture(new RenderTextureDescriptor(Size,Size,GraphicsFormat.None,GraphicsFormat.D24_UNorm_S8_UInt));Require(depth.Create(),"create depth/stencil");
            readback=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);
            destination=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat);Require(destination.Create(),"create camera target");
            rendererData=ScriptableObject.CreateInstance<UniversalRendererData>();
            feature=ScriptableObject.CreateInstance<SkinStencilCaptureFeature>();rendererData.rendererFeatures.Add(feature);
            pipeline=UniversalRenderPipelineAsset.Create(rendererData);GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
            parts=new GraphicsBuffer(GraphicsBuffer.Target.Structured,2,64);parts.SetData(new[]{new Part(),new Part{tags=2}});
            groups=new GraphicsBuffer(GraphicsBuffer.Target.Structured,2,16);groups.SetData(new[]{new Group(),new Group{slotCount=2}});
        }
        private static Material Create(string name){Shader shader=Shader.Find(name);Require(shader!=null&&shader.isSupported,name+" installed");return new Material(shader);}
        private CommandBuffer Commands(bool mrt)
        {
            var cmd=new CommandBuffer{name="Native Skin stencil validation"};
            if(mrt)cmd.SetRenderTarget(colors.Select(t=>new RenderTargetIdentifier(t)).ToArray(),depth);
            else cmd.SetRenderTarget(colors[0],depth);
            cmd.SetViewport(new Rect(0,0,Size,Size));
            cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix,GL.GetGPUProjectionMatrix(camera.projectionMatrix,true));
            cmd.SetGlobalVector("_WorldSpaceCameraPos",camera.transform.position);
            cmd.SetGlobalVector("_ProjectionParams",new Vector4(1,camera.nearClipPlane,camera.farClipPlane,1/camera.farClipPlane));
            cmd.SetGlobalVector("_ScreenParams",new Vector4(Size,Size,1+1f/Size,1+1f/Size));
            cmd.SetGlobalVector("_ScaledScreenParams",new Vector4(Size,Size,1+1f/Size,1+1f/Size));
            cmd.SetGlobalVector("_LightDirection",Vector3.back);cmd.SetGlobalVector("_ShadowBias",Vector4.zero);
            cmd.SetGlobalBuffer("_HoObjectBufferEntries",parts);cmd.SetGlobalBuffer("_HoObjectBufferGroups",groups);
            cmd.SetGlobalFloat("_HoObjectBufferPartCount",2);cmd.SetGlobalFloat("_HoCharacterCaptureMode",1);
            cmd.DisableShaderKeyword("_HO_OBJECT_BUFFER_MSAA");cmd.DisableShaderKeyword("_HO_OBJECT_BUFFER_SELECTION");return cmd;
        }
        public void Reset(){renderer.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);renderer.transform.localScale=Vector3.one;using var cmd=Commands(true);cmd.ClearRenderTarget(RTClearFlags.All,Color.black,1,0);Graphics.ExecuteCommandBuffer(cmd);}
        public void Draw(Material material,string pass,float z=0,bool leftHalf=false)
        {
            int index=material.FindPass(pass);Require(index>=0,"native "+pass);
            ShaderUtil.CompilePass(material,index,true);Require(ShaderUtil.IsPassCompiled(material,index),pass+" compiles");
            renderer.transform.position=new Vector3(leftHalf?-.5f:0,0,z);renderer.transform.localScale=new Vector3(leftHalf?.5f:1,1,1);
            using var capture=new SkinStencilCaptureFeature.CapturePass(material,index,colors,depth,parts,groups);
            feature.Active=capture;
            try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=destination});}
            finally{feature.Active=null;}
        }
        public void Expect(int reference,bool expected,string name)=>ExpectSplit(reference,expected,expected,name);
        public void ExpectSplit(int reference,bool left,bool right,string name)
        {
            probe.SetFloat("_StencilRef",reference);probe.SetFloat("_StencilReadMask",255);probe.SetFloat("_StencilComp",(float)CompareFunction.Equal);
            renderer.transform.position=Vector3.zero;renderer.transform.localScale=Vector3.one;
            using(var cmd=Commands(false)){cmd.ClearRenderTarget(RTClearFlags.Color,Color.black,1,0);cmd.DrawRenderer(renderer,probe,0,0);Graphics.ExecuteCommandBuffer(cmd);}
            var prior=RenderTexture.active;try
            {
                RenderTexture.active=colors[0];readback.ReadPixels(new Rect(0,0,Size,Size),0,0,false);
                float a=readback.GetPixel(Size/4,Size/2).g,b=readback.GetPixel(Size*3/4,Size/2).g;
                Require(Mathf.Abs(a-(left?1:0))<.01f&&Mathf.Abs(b-(right?1:0))<.01f,name+" actual="+a+"/"+b);
            }finally{RenderTexture.active=prior;}
        }
        public void Dispose()
        {
            Shader.SetGlobalFloat("_HoObjectBufferPartCount",0);Shader.SetGlobalFloat("_HoCharacterCaptureMode",0);
            GraphicsSettings.defaultRenderPipeline=priorDefault;QualitySettings.renderPipeline=priorQuality;
            Object.DestroyImmediate(destination);Object.DestroyImmediate(pipeline);Object.DestroyImmediate(feature);Object.DestroyImmediate(rendererData);
            parts.Dispose();groups.Dispose();foreach(var target in colors)Object.DestroyImmediate(target);Object.DestroyImmediate(depth);
            Object.DestroyImmediate(readback);Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(renderer.gameObject);
            Object.DestroyImmediate(mesh);Object.DestroyImmediate(Skin);Object.DestroyImmediate(Eye);Object.DestroyImmediate(probe);
        }
    }
}

public sealed class SkinStencilCaptureFeature:ScriptableRendererFeature
{
    public CapturePass Active;
    public override void Create(){}
    public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData data){if(Active!=null)renderer.EnqueuePass(Active);}
    public sealed class CapturePass:ScriptableRenderPass,IDisposable
    {
        private readonly Material material;
        private readonly int index;
        private readonly RTHandle[] colors;
        private readonly RTHandle depth;
        private readonly GraphicsBuffer parts,groups;
        public CapturePass(Material material,int index,RenderTexture[] colors,RenderTexture depth,GraphicsBuffer parts,GraphicsBuffer groups)
        {
            this.material=material;this.index=index;this.colors=colors.Select(t=>RTHandles.Alloc(t)).ToArray();this.depth=RTHandles.Alloc(depth);
            this.parts=parts;this.groups=groups;renderPassEvent=RenderPassEvent.BeforeRenderingOpaques;
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var rendering=frame.Get<UniversalRenderingData>();var camera=frame.Get<UniversalCameraData>();var light=frame.Get<UniversalLightData>();
            var drawing=RenderingUtils.CreateDrawingSettings(new ShaderTagId("UniversalForwardOnly"),rendering,camera,light,SortingCriteria.CommonOpaque);
            drawing.overrideMaterial=material;drawing.overrideMaterialPassIndex=index;
            using var builder=graph.AddRasterRenderPass<Data>("Native stencil "+material.GetPassName(index),out var data);
            data.renderers=graph.CreateRendererList(new RendererListParams(rendering.cullResults,drawing,new FilteringSettings(RenderQueueRange.opaque,1<<31)));
            data.parts=graph.ImportBuffer(parts);data.groups=graph.ImportBuffer(groups);
            builder.UseRendererList(data.renderers);builder.UseBuffer(data.parts,AccessFlags.Read);builder.UseBuffer(data.groups,AccessFlags.Read);
            for(int i=0;i<colors.Length;i++)builder.SetRenderAttachment(graph.ImportTexture(colors[i]),i,AccessFlags.ReadWrite);
            builder.SetRenderAttachmentDepth(graph.ImportTexture(depth),AccessFlags.ReadWrite);
            builder.AllowGlobalStateModification(true);builder.AllowPassCulling(false);
            builder.SetRenderFunc(static(Data d,RasterGraphContext ctx)=>
            {
                ctx.cmd.SetGlobalBuffer("_HoObjectBufferEntries",d.parts);ctx.cmd.SetGlobalBuffer("_HoObjectBufferGroups",d.groups);
                ctx.cmd.SetGlobalFloat("_HoObjectBufferPartCount",2);ctx.cmd.SetGlobalFloat("_HoCharacterCaptureMode",1);
                ctx.cmd.DrawRendererList(d.renderers);
                ctx.cmd.SetGlobalFloat("_HoObjectBufferPartCount",0);ctx.cmd.SetGlobalFloat("_HoCharacterCaptureMode",0);
            });
        }
        public void Dispose(){foreach(var c in colors)RTHandles.Release(c);RTHandles.Release(depth);}
        private sealed class Data{public RendererListHandle renderers;public BufferHandle parts,groups;}
    }
}
