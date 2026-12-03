using System;
using System.Linq;
using System.Runtime.InteropServices;
using HoShader.ClothURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Run in the private host. This checks actual MRT values, not property mirrors.
public static class ClothSurfaceReadback
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Entry { public uint offset, count, valid, reserved; }

    public static void Run()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var data = ScriptableObject.CreateInstance<UniversalRendererData>();
        var feature = ScriptableObject.CreateInstance<ClothSurfaceReadbackFeature>();
        data.rendererFeatures.Add(feature);
        var pipeline = UniversalRenderPipelineAsset.Create(data);
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        var shader = Shader.Find("Ho/Cloth/URP/Cloth");
        var material = new Material(shader);
        material.SetFloat("_Cull", 0); material.SetColor("_BaseColor", new Color(.2f, .4f, .6f, 1));
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1,-1), new Vector3(-1,1), new Vector3(1,1), new Vector3(1,-1) },
            normals = Enumerable.Repeat(Vector3.back, 4).ToArray(),
            tangents = Enumerable.Repeat(new Vector4(1,0,0,-1), 4).ToArray(),
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            triangles = new[] { 0,1,2,0,2,3 }
        };
        var obj = new GameObject("Cloth surface fixture");
        var renderer = obj.AddComponent<MeshRenderer>(); obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer.sharedMaterial = material; renderer.SetShaderUserValue(0xABCD);
        var behindMaterial = new Material(shader);
        behindMaterial.SetFloat("_Cull", 0); behindMaterial.SetColor("_BaseColor", Color.red);
        ClothMaterialUtility.SyncMaterial(behindMaterial);
        behindMaterial.renderQueue = 2100; // Draw later even though this surface is farther away.
        var behind = new GameObject("Cloth farther surface");
        behind.AddComponent<MeshFilter>().sharedMesh = mesh;
        var behindRenderer = behind.AddComponent<MeshRenderer>(); behindRenderer.sharedMaterial = behindMaterial;
        behindRenderer.SetShaderUserValue(0x1234); behind.transform.position = new Vector3(0,0,.25f);
        behind.SetActive(false);
        var camera = new GameObject("Cloth surface camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0,0,-3); camera.orthographic = true; camera.orthographicSize = 1.25f;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
        var targets = Enumerable.Range(0, 7).Select(_ => new RenderTexture(33,33,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)).ToArray();
        var depth = new RenderTexture(33,33,24,RenderTextureFormat.Depth);
        var destination = new RenderTexture(33,33,24);
        foreach (var target in targets) target.Create(); depth.Create();
        Color[] Sample()
        {
            ClothShaderGUI.SyncMaterial(material);
            ShaderUtil.CompilePass(material, material.FindPass("HoGeometrySurfaceUnified"), true);
            using var capture = new ClothSurfaceReadbackFeature.CapturePass(depth, targets);
            feature.Capture = capture;
            try { RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest { destination=destination }); }
            finally { feature.Capture = null; }
            return targets.Select(t => { var read = AsyncGPUReadback.Request(t); read.WaitForCompletion(); Require(!read.hasError,"MRT readback"); return read.GetData<Color>()[16*33+16]; }).ToArray();
        }
        var packed = Texture(new Color(.8f,.5f,.25f,.7f));
        var metallic = Texture(new Color(.8f,0,0,1));
        var f0 = Texture(new Color(.5f,0,0,1));
        var smoothness = Texture(new Color(.7f,0,0,1));
        var stretchNormal = Texture(new Color(1f,.5f,1f,1f));
        using var entries = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 3, 16);
        using var values = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 8, 16);
        entries.SetData(new[] { new Entry(), new Entry { count=4,valid=1 },new Entry { offset=4,count=4,valid=1 } });
        values.SetData(Enumerable.Repeat(new Vector4(1,0,0,1),4).Concat(Enumerable.Repeat(new Vector4(0,1,0,1),4)).ToArray());
        Shader.SetGlobalBuffer("_HoGDTensionEntries",entries); Shader.SetGlobalBuffer("_HoGDTensionValues",values);
        Shader.SetGlobalInt("_HoGDTensionEntryCount",3); Shader.SetGlobalFloat("_HoGDTensionAvailable",0);
        try
        {
            var baseline = Sample();
            Close(baseline[0], new Color(.2f,.4f,.6f,1), "base color");
            Close(baseline[2], new Color(.5f,0,0,1), "fallback roughness/metallic");
            Near(baseline[3].r,.04f,"absolute F0");
            Near(baseline[3].g,0xAB/255f,"owner high byte"); Near(baseline[3].b,0xCD/255f,"owner low byte");
            Near(baseline[5].a,1f,"independent surface writer validity");
            behind.SetActive(true);
            var nearest = Sample();
            Close(nearest[0],baseline[0],"farther late draw cannot replace front surface");
            Close(nearest[3],baseline[3],"farther late draw cannot replace the front reflectance, owner or depth");
            behind.SetActive(false);
            material.SetFloat("_PBRInputMode",1);
            Close(Sample()[2],baseline[2],"empty packed mode falls back to scalars");
            material.SetTexture("_PBRMap",packed);
            var packedResult = Sample();
            Close(packedResult[2],new Color(.3f,.8f,0,1),"packed metallic works at default multiplier");
            Near(packedResult[3].r,.02f,"packed F0 weight");
            material.SetTexture("_MetallicGlossMap",metallic); material.SetTexture("_ReflectanceTex",f0); material.SetTexture("_SmoothnessTex",smoothness);
            material.SetFloat("_PBRInputMode",0);
            var independent = Sample();
            Close(independent[2],packedResult[2],"equivalent independent inputs"); Close(independent[3],packedResult[3],"equivalent F0 inputs");
            material.SetFloat("_MetallicMapScale",.5f); material.SetFloat("_SmoothnessMapScale",.5f);
            Close(Sample()[2],new Color(.65f,.4f,0,1),"independent map multipliers");
            material.SetFloat("_HoTesionEnabled",1);
            material.SetTexture("_HoTesionStretchBaseColor",Texture2D.whiteTexture); material.SetColor("_HoTesionStretchColor",Color.red);
            material.SetTexture("_HoTesionCompressionBaseColor",Texture2D.whiteTexture); material.SetColor("_HoTesionCompressionColor",Color.blue);
            material.SetTexture("_HoTesionStretchNormal",stretchNormal);
            renderer.SetShaderUserValue((1u<<16)|0xABCDu); Shader.SetGlobalFloat("_HoGDTensionAvailable",1);
            var stretch = Sample(); Close(stretch[0],Color.red,"Tension stretch slot");
            Require(Mathf.Abs(stretch[1].r-baseline[1].r)+Mathf.Abs(stretch[1].g-baseline[1].g)>.05f,"Tension changes published normal");
            renderer.SetShaderUserValue((2u<<16)|0xABCDu); Close(Sample()[0],Color.blue,"Tension compression slot");
            renderer.SetShaderUserValue((7u<<16)|0xABCDu); Close(Sample()[0],baseline[0],"invalid Tension slot is neutral");
            renderer.SetShaderUserValue((1u<<16)|0xABCDu); Shader.SetGlobalFloat("_HoGDTensionAvailable",0);
            Close(Sample()[0],baseline[0],"no producer is neutral");
            Debug.Log("CLOTH_SURFACE_GPU_OK " + SystemInfo.graphicsDeviceType + " packed=" + packedResult[2] + " reflectance/owner/depth=" + baseline[3]);
            Require(!ShaderUtil.ShaderHasError(shader),"shader messages");
        }
        finally
        {
            Shader.SetGlobalFloat("_HoGDTensionAvailable",0);
            foreach(var target in targets) Object.DestroyImmediate(target);
            foreach(Object value in new Object[] { depth,destination,packed,metallic,f0,smoothness,stretchNormal,camera.gameObject,obj,behind,mesh,material,behindMaterial,pipeline,feature,data }) Object.DestroyImmediate(value);
        }
    }
    private static Texture2D Texture(Color color) { var t = new Texture2D(1,1,TextureFormat.RGBAFloat,false,true); t.SetPixel(0,0,color); t.Apply(); return t; }
    private static void Near(float a,float b,string name) => Require(Mathf.Abs(a-b)<.006f,name+" actual="+a+" expected="+b);
    private static void Close(Color a,Color b,string name) { Near(a.r,b.r,name+" R"); Near(a.g,b.g,name+" G"); Near(a.b,b.b,name+" B"); Near(a.a,b.a,name+" A"); }
    private static void Require(bool condition,string message) { if(!condition) throw new InvalidOperationException("Cloth surface: "+message); }
}

public sealed class ClothSurfaceReadbackFeature : ScriptableRendererFeature
{
    public CapturePass Capture;
    public override void Create() { }
    public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData renderingData)
    { if(Capture!=null) renderer.EnqueuePass(Capture); }

    public sealed class CapturePass : ScriptableRenderPass,IDisposable
    {
        private readonly RTHandle _depth;
        private readonly RTHandle[] _targets;
        private readonly string _mode;
        private readonly bool _primeDepth;
        public CapturePass(RenderTexture depth,RenderTexture[] targets,string mode="HoGeometrySurfaceUnified",bool primeDepth=false)
        {
            _mode=mode; _primeDepth=primeDepth;
            _depth=RTHandles.Alloc(depth); _targets=targets.Select(t=>RTHandles.Alloc(t)).ToArray();
            renderPassEvent=RenderPassEvent.BeforeRenderingOpaques;
        }
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var rendering=frame.Get<UniversalRenderingData>(); var camera=frame.Get<UniversalCameraData>(); var lights=frame.Get<UniversalLightData>();
            var surface=RenderingUtils.CreateDrawingSettings(new ShaderTagId(_mode),rendering,camera,lights,SortingCriteria.CommonOpaque);
            var filter=new FilteringSettings(RenderQueueRange.opaque);
            using var builder=graph.AddRasterRenderPass<PassData>("Cloth seven MRT readback",out var pass);
            pass.surface=graph.CreateRendererList(new RendererListParams(rendering.cullResults,surface,filter));
            builder.UseRendererList(pass.surface);
            pass.primeDepth=_primeDepth;
            if (_primeDepth)
            {
                var depth=RenderingUtils.CreateDrawingSettings(new ShaderTagId("DepthOnly"),rendering,camera,lights,SortingCriteria.CommonOpaque);
                pass.depth=graph.CreateRendererList(new RendererListParams(rendering.cullResults,depth,filter));
                builder.UseRendererList(pass.depth);
            }
            for(int i=0;i<_targets.Length;i++) builder.SetRenderAttachment(graph.ImportTexture(_targets[i]),i,AccessFlags.WriteAll);
            builder.SetRenderAttachmentDepth(graph.ImportTexture(_depth),AccessFlags.WriteAll);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static(PassData data,RasterGraphContext context)=>
            {
                context.cmd.ClearRenderTarget(RTClearFlags.All,Color.clear,1f,0);
                // Production SurfaceBuffer owns a freshly cleared depth attachment.
                // Do not prime it with DepthOnly: that would hide a broken Equal/Off writer.
                // The outline fixture explicitly primes the body to measure only the visible shell.
                if (data.primeDepth) context.cmd.DrawRendererList(data.depth);
                context.cmd.DrawRendererList(data.surface);
            });
        }
        public void Dispose() { RTHandles.Release(_depth); foreach(var target in _targets) RTHandles.Release(target); }
        private sealed class PassData { public RendererListHandle surface,depth; public bool primeDepth; }
    }
}
