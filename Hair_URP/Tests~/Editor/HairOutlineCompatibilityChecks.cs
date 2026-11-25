using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HoShader.HairURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy only to a private host. No project materials or scenes are edited.
public static class HairOutlineCompatibilityChecks
{
    [StructLayout(LayoutKind.Sequential)] private struct Entry { public uint offset, count, valid, reserved; }
    public static void Run()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var data = ScriptableObject.CreateInstance<UniversalRendererData>();
        var feature = ScriptableObject.CreateInstance<HairOutlineCompatibilityCapture>(); data.rendererFeatures.Add(feature);
        var pipeline = UniversalRenderPipelineAsset.Create(data);
        var oldGraphics = GraphicsSettings.defaultRenderPipeline; var oldQuality = QualitySettings.renderPipeline;
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        var material = new Material(Shader.Find("HoShader/Hair URP"));
        CheckInspectorLabels(material);
        
        material.SetFloat("_OutlineWidth", 10); material.SetFloat("_OutlineWidthMode", 1);
        material.SetColor("_OutlineColor",Color.green);
        var writer = new Material(material);
        var obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        var mesh = Object.Instantiate(obj.GetComponent<MeshFilter>().sharedMesh);
        obj.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.GetComponent<MeshRenderer>(); renderer.sharedMaterial = material;
        renderer.SetShaderUserValue((1u << 16) | 0xABCDu);
        var camera = new GameObject("Hair compatibility camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0,0,-3); camera.orthographic = true; camera.orthographicSize = 1; camera.nearClipPlane=.01f;
        var targets = new[] {new RenderTexture(257,257,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear),new RenderTexture(257,257,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)};
        var depth = new RenderTexture(257,257,24,RenderTextureFormat.Depth); depth.Create(); foreach(var t in targets) t.Create();
        var destination = new RenderTexture(257,257,24);
        using var entries = new GraphicsBuffer(GraphicsBuffer.Target.Structured,2,16);
        using var values = new GraphicsBuffer(GraphicsBuffer.Target.Structured,mesh.vertexCount,16);
        entries.SetData(new[] {new Entry(),new Entry {count=(uint)mesh.vertexCount,valid=1}});
        values.SetData(Enumerable.Repeat(new Vector4(.5f,.5f,1,0),mesh.vertexCount).ToArray());
        Shader.SetGlobalBuffer("_HoGDOutlineEntries",entries); Shader.SetGlobalBuffer("_HoGDOutlineValues",values);
        Shader.SetGlobalInt("_HoGDOutlineEntryCount",2); Shader.SetGlobalFloat("_HoGDOutlineAvailable",0);
        int Sample(int kind=0, int colorChannel=1)
        {
            HairShaderGUI.SyncSurfaceMode(material);
            foreach(string passName in new[] {"Forward","Outline","HO_OUTLINE_NORMAL_DEPTH","HO_GEOMETRY_BUFFER","DepthOnly"})
                ShaderUtil.CompilePass(material,material.FindPass(passName),true);
            Require(!ShaderUtil.ShaderHasError(material.shader),"shader compile");
            // Establish a sentinel independently of the capture graph. A missing
            // draw must never be mistaken for the previous case's attachment data.
            using(var clear=new CommandBuffer())
            {
                foreach(var target in targets) {clear.SetRenderTarget(target);clear.ClearRenderTarget(false,true,Color.clear);}
                Graphics.ExecuteCommandBuffer(clear);
            }
            feature.Depth=depth; feature.Targets=targets;
            feature.Mode=kind==1?"SRPDefaultUnlit":kind==2?"HoGeometryBuffer":kind==3?"UniversalForwardOnly":"HoGeometryBufferOutlineNormalDepth";
            try {RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=destination});}
            finally {feature.Targets=null;}
            var read=AsyncGPUReadback.Request(targets[kind==0?1:0]); read.WaitForCompletion(); Require(!read.hasError,"GPU readback");
            var pixels=read.GetData<Color>(); int count=0;
            foreach(var p in pixels)
                if(kind==1?p[colorChannel]>.5f:p.a>.5f) {if(kind==0) Require(Mathf.Abs(p.r-0xAB/255f)<.002f && Mathf.Abs(p.g-0xCD/255f)<.002f,"owner ABI");count++;}
            return count;
        }
        try
        {
            int full=Sample(); Require(full>0,"object width expands shell");
            Require(Sample(1)==full,"visible outline and Ho outline have identical coverage");
            var colorMap = new Texture2D(2,1,TextureFormat.RGBAFloat,false,true) {filterMode=FilterMode.Point};
            try
            {
                colorMap.SetPixels(new[] {Color.green,Color.blue});colorMap.Apply();
                material.SetColor("_OutlineColor",Color.white);material.SetTexture("_OutlineColorMap",colorMap);
                material.SetTextureScale("_OutlineColorMap",Vector2.zero);material.SetTextureScale("_BaseMap",new Vector2(7,3));
                material.SetTextureOffset("_OutlineColorMap",new Vector2(.25f,0));
                Require(Sample(1,1)==full,"OutlineColorMap own ST selects green independently of BaseMap ST");
                material.SetTextureOffset("_OutlineColorMap",new Vector2(.75f,0));
                // Hair DepthOnly writes R, so use B to measure shell color separately.
                int blue=Sample(1,2),green=Sample(1,1);
                Require(blue==full&&green==0,$"OutlineColorMap own offset selects blue without changing shell coverage (blue={blue}, green={green}, shell={full})");
            }
            finally
            {
                material.SetTexture("_OutlineColorMap",null);material.SetColor("_OutlineColor",Color.green);
                material.SetTextureScale("_OutlineColorMap",Vector2.one);material.SetTextureOffset("_OutlineColorMap",Vector2.zero);
                material.SetTextureScale("_BaseMap",Vector2.one);Object.DestroyImmediate(colorMap);
            }
            camera.transform.position=new Vector3(0,0,-6); int far=Sample();
            Require(Math.Abs(full-far)<=8,"uncompensated object width is distance independent under orthographic projection");
            material.SetFloat("_OutlineWidth",5); camera.transform.position=new Vector3(0,0,-.6f); int nearUncompensated=Sample();
            material.SetFloat("_OutlineFixWidth",1); int nearCompensated=Sample();
            Debug.Log("Hair_OUTLINE_NEAR uncompensated="+nearUncompensated+" compensated="+nearCompensated);
            Require(nearCompensated>0 && nearCompensated<nearUncompensated,"near distance compensation preserves source distance factor");
            material.SetFloat("_OutlineFixWidth",0); camera.transform.position=new Vector3(0,0,-3);
            material.SetFloat("_OutlineWidth",5); int half=Sample(); Require(half>0&&half<full,"object width remains object units");
            material.SetFloat("_OutlineWidth",10); material.SetTexture("_OutlineWidthMask",Texture2D.blackTexture);
            material.SetFloat("_OutlineDeleteMesh",1); Require(Sample()==0,"R width mask removes zero width shell");
            material.SetTexture("_OutlineWidthMask",null);
            mesh.colors=Enumerable.Repeat(new Color(1,1,1,.5f),mesh.vertexCount).ToArray();
            material.SetFloat("_OutlineVertexR2Width",2); int vertexHalf=Sample();
            Require(vertexHalf>0&&vertexHalf<full,"default white RGB normal fallback and vertex alpha width");
            mesh.colors=Enumerable.Repeat(new Color(1,1,1,0),mesh.vertexCount).ToArray(); Require(Sample()==0,"vertex alpha zero");
            mesh.colors=Enumerable.Repeat(new Color(1,.5f,.5f,1),mesh.vertexCount).ToArray();
            int vertexDirection=Sample(); Require(vertexDirection!=full,"vertex RGB controls tangent-space extrusion direction");
            mesh.colors=Enumerable.Repeat(new Color(1,1,1,0),mesh.vertexCount).ToArray();
            material.SetFloat("_OutlineVertexR2Width",3); int noProducer=Sample();
            Require(Math.Abs(noProducer-full)<=8,"missing GD producer uses full mesh width, not vertex alpha");
            Require(material.IsKeywordEnabled("_HO_GD_OUTLINE"),"material sync selects GD variant");
            Shader.SetGlobalFloat("_HoGDOutlineAvailable",1); Require(Sample()==0,"valid GD slot supplies width zero");
            values.SetData(Enumerable.Repeat(new Vector4(1,.5f,.5f,1),mesh.vertexCount).ToArray());
            Require(Sample()==vertexDirection,"GD and vertex RGBA transport give identical direction and width");
            entries.SetData(new[] {new Entry(),new Entry {count=(uint)mesh.vertexCount,valid=0}});
            Require(Sample()==full,"invalid GD entry is neutral");
            renderer.SetShaderUserValue((7u<<16)|0xABCDu); Require(Sample()>0,"out of range GD slot is neutral");
            renderer.SetShaderUserValue(0xABCDu); Require(Sample()>0,"reserved GD slot zero is neutral");
            material.SetFloat("_OutlineVertexR2Width",0); material.SetFloat("_OutlineStencilComp",1); Require(Sample()==0,"outline Never stencil comparison");
            material.SetFloat("_OutlineStencilComp",8); material.SetFloat("_StencilComp",1); Require(Sample()>0,"base and outline stencil state independent");
            material.SetFloat("_StencilComp",8); material.SetFloat("_OutlineWidthMode",0); material.SetFloat("_OutlineWidth",4);
            Require(Sample()>0,"original pixel width mode retained");
            int pixels=Sample(); Require(Sample(1)==pixels,"pixel outline visible and Ho coverage agree");
            writer.SetFloat("_StencilRef",42); writer.SetFloat("_StencilPass",2);
            feature.DepthMaterial=writer;
            material.SetFloat("_StencilRef",42); material.SetFloat("_StencilComp",3);
            int geometry=Sample(2), forward=Sample(3);
            Require(geometry>0 && geometry==forward,"DepthOnly writes stencil; Geometry and Forward read matching reference");
            material.SetFloat("_StencilRef",43);
            Require(Sample(2)==0 && Sample(3)==0,"Geometry and Forward reject mismatched stencil reference");
            material.SetFloat("_OutlineStencilRef",0); material.SetFloat("_OutlineStencilComp",3);
            Require(Sample()>0,"outline uses its independent reference outside written surface");
            material.SetFloat("_OutlineStencilRef",42); Require(Sample()==0,"outline tests same written stencil target");
            feature.DepthMaterial=null; material.SetFloat("_StencilComp",8); material.SetFloat("_OutlineStencilComp",8);
            material.SetFloat("_SurfaceMode",2); Require(Sample()==0,"transparent Ho outline remains opt-in");
            Require(material.GetShaderPassEnabled("SRPDefaultUnlit"),"transparent visible outline remains enabled");
            Debug.Log("Hair_OUTLINE_COMPATIBILITY_OK full="+full+" half="+half+" vertexHalf="+vertexHalf+" noProducer="+noProducer);
        }
        finally
        {
            Shader.SetGlobalFloat("_HoGDOutlineAvailable",0); Shader.SetGlobalInt("_HoGDOutlineEntryCount",0);
            GraphicsSettings.defaultRenderPipeline=oldGraphics; QualitySettings.renderPipeline=oldQuality;
            foreach(Object t in targets) Object.DestroyImmediate(t);
            foreach(Object t in new Object[] {depth,destination,camera.gameObject,obj,mesh,material,writer,pipeline,feature,data}) Object.DestroyImmediate(t);
        }
    }
    [Serializable] private sealed class LabelContract { public LabelEntry[] properties; }
    [Serializable] private sealed class LabelEntry { public string property, chinese, english; }
    private static void CheckInspectorLabels(Material material)
    {
        var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(material.shader));
        var contract=JsonUtility.FromJson<LabelContract>(File.ReadAllText(Path.Combine(package.resolvedPath,"Documentation~/MaterialContract.json")));
        var properties=MaterialEditor.GetMaterialProperties(new Object[] {material});
        var languageType=typeof(HairShaderGUI).Assembly.GetType("HoShader.HairURP.Editor.HairShaderLanguage");
        int count=0;
        foreach(var entry in contract.properties)
        {
            if(!entry.property.StartsWith("_Outline")&&!entry.property.StartsWith("_Stencil")) continue;
            var property=properties.Single(p=>p.name==entry.property);
            var labelMethod=languageType.GetMethod("Property",BindingFlags.NonPublic|BindingFlags.Static);
            string chinese=((GUIContent)labelMethod.Invoke(null,new object[] {property,false})).text;
            string english=((GUIContent)labelMethod.Invoke(null,new object[] {property,true})).text;
            Require(english==entry.english && chinese==entry.chinese,"Inspector label contract "+entry.property+" actual="+chinese+" / "+english);
            count++;
        }
        Debug.Log("Hair_OUTLINE_LABELS_OK "+count);
    }
    private static void Require(bool condition,string message) {if(!condition) throw new InvalidOperationException("Hair outline compatibility: "+message);}
}

public sealed class HairOutlineCompatibilityCapture : ScriptableRendererFeature
{
    public RenderTexture Depth; public RenderTexture[] Targets;
    public string Mode="HoGeometryBufferOutlineNormalDepth"; public Material DepthMaterial;
    public override void Create() { }
    public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData renderingData)
    {if(Targets!=null) renderer.EnqueuePass(new CapturePass(Depth,Targets,Mode,DepthMaterial));}
    private sealed class CapturePass : ScriptableRenderPass
    {
        private readonly RTHandle depth; private readonly RTHandle[] targets;
        private readonly string mode; private readonly Material writer;
        public CapturePass(RenderTexture d,RenderTexture[] t,string m,Material w)
        {mode=m;writer=w;depth=RTHandles.Alloc(d);targets=t.Select(x=>RTHandles.Alloc(x)).ToArray();renderPassEvent=RenderPassEvent.BeforeRenderingOpaques;}
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var r=frame.Get<UniversalRenderingData>();var c=frame.Get<UniversalCameraData>();var l=frame.Get<UniversalLightData>();
            var filter=new FilteringSettings(RenderQueueRange.opaque);
            using var builder=graph.AddRasterRenderPass<PassData>("Hair outline compatibility",out var pass);
            var depthSettings=RenderingUtils.CreateDrawingSettings(new ShaderTagId("DepthOnly"),r,c,l,SortingCriteria.CommonOpaque);
            if(writer!=null) {depthSettings.overrideMaterial=writer;depthSettings.overrideMaterialPassIndex=writer.FindPass("DepthOnly");}
            var outlineSettings=RenderingUtils.CreateDrawingSettings(new ShaderTagId(mode),r,c,l,SortingCriteria.CommonOpaque);
            pass.depth=graph.CreateRendererList(new RendererListParams(r.cullResults,depthSettings,filter));
            pass.outline=graph.CreateRendererList(new RendererListParams(r.cullResults,outlineSettings,filter));
            builder.UseRendererList(pass.depth);builder.UseRendererList(pass.outline);
            builder.SetRenderAttachmentDepth(graph.ImportTexture(depth),AccessFlags.WriteAll);
            for(int i=0;i<targets.Length;i++) builder.SetRenderAttachment(graph.ImportTexture(targets[i]),i,AccessFlags.WriteAll);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static(PassData d,RasterGraphContext ctx)=> {ctx.cmd.ClearRenderTarget(RTClearFlags.All,Color.clear,1,0);ctx.cmd.DrawRendererList(d.depth);ctx.cmd.DrawRendererList(d.outline);});
        }
        public override void OnCameraCleanup(CommandBuffer cmd) {RTHandles.Release(depth);foreach(var t in targets)RTHandles.Release(t);}
        private sealed class PassData {public RendererListHandle depth,outline;}
    }
}
