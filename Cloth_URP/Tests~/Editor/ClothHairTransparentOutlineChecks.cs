using System;
using System.Collections.Generic;
using System.Linq;
using HoShader.ClothURP.Editor;
using HoShader.HairURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy to an Editor folder in a disposable Linear URP host with Cloth + Hair.
// Captures the actual package passes, with fresh external targets for each case.
public static class ClothHairTransparentOutlineChecks
{
    static int checks;
    public static void Run()
    {
        Require(QualitySettings.activeColorSpace == ColorSpace.Linear, "Linear validation host");
        ShaderUtil.allowAsyncCompilation = false;
        var data = ScriptableObject.CreateInstance<UniversalRendererData>();
        var feature = ScriptableObject.CreateInstance<TransparentOutlineCapture>();data.rendererFeatures.Add(feature);
        var pipeline = UniversalRenderPipelineAsset.Create(data);
        var oldGraphics = GraphicsSettings.defaultRenderPipeline;var oldQuality = QualitySettings.renderPipeline;
        GraphicsSettings.defaultRenderPipeline = pipeline;QualitySettings.renderPipeline = pipeline;
        var camera = new GameObject("Native transparent outline camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0,0,-3);camera.orthographic = true;camera.orthographicSize = 1;camera.nearClipPlane = .01f;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
        var obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);var renderer = obj.GetComponent<MeshRenderer>();
        obj.layer=8;
        // A separate opaque depth occluder supplies the same front surface in
        // every capture without enabling a transparent material's DepthOnly pass.
        var occluder=GameObject.CreatePrimitive(PrimitiveType.Sphere);occluder.layer=9;
        renderer.SetShaderUserValue(0xABCDu);
        var targets = new[] {new RenderTexture(257,257,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear),new RenderTexture(257,257,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)};
        var depth = new RenderTexture(257,257,24,RenderTextureFormat.Depth);depth.Create();foreach(var t in targets)t.Create();
        var destination = new RenderTexture(257,257,24);
        var map = new Texture2D(2,1,TextureFormat.RGBAFloat,false,true) {filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        map.SetPixels(new[]{new Color(.5f,1,0,.03f),new Color(0,1,0,1)});map.Apply();
        var baseMap = new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);baseMap.SetPixel(0,0,new Color(1,1,1,0));baseMap.Apply();
        var colorMap = new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);colorMap.SetPixel(0,0,new Color(1,.25f,.5f,0));colorMap.Apply();
        try
        {
            foreach(string family in new[]{"Cloth","Hair"})
            {
                var material = new Material(Shader.Find("Ho/"+family+"/URP/"+family));
                Material writer = null;
                void Sync(){if(family=="Cloth")ClothShaderGUI.SyncMaterial(material);else HairShaderGUI.SyncSurfaceMode(material);}
                Color[] Sample(bool ho=false,Color? background=null)
                {
                    Sync();
                    if(writer!=null)Object.DestroyImmediate(writer);writer=new Material(material);writer.SetFloat("_SurfaceMode",0);
                    if(family=="Cloth")ClothShaderGUI.SyncMaterial(writer);else HairShaderGUI.SyncSurfaceMode(writer);
                    occluder.GetComponent<Renderer>().sharedMaterial=writer;
                    foreach(string pass in new[]{"Outline","HO_OUTLINE_NORMAL_DEPTH","DepthOnly"})ShaderUtil.CompilePass(material,material.FindPass(pass),true);
                    Require(!ShaderUtil.ShaderHasError(material.shader),family+" native pass compilation");
                    using(var clear=new CommandBuffer())
                    {foreach(var t in targets){clear.SetRenderTarget(t);clear.ClearRenderTarget(false,true,Color.clear);}Graphics.ExecuteCommandBuffer(clear);}
                    feature.Depth=depth;feature.Targets=targets;feature.Writer=writer;feature.Mode=ho?"HoGeometryBufferOutlineNormalDepth":"SRPDefaultUnlit";feature.Background=background??Color.clear;
                    try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=destination});}
                    finally{feature.Targets=null;}
                    return Read(targets[ho?1:0]);
                }
                try
                {
                    renderer.sharedMaterial=material;
                    material.SetFloat("_OutlineWidth",10);material.SetFloat("_OutlineWidthMode",1);
                    if(material.HasProperty("_OutlineEnabled"))material.SetFloat("_OutlineEnabled",1);
                    material.SetColor("_OutlineColor",Color.green);
                    Color[] opaque=Sample();int full=opaque.Count(p=>p.a>.9f);Require(full>0,family+" opaque shell reference");
                    Color[] opaqueDepth=Read(depth);float clearDepth=opaqueDepth[0].r;
                    Debug.Log("HO_OUTLINE_DEPTH_DIAGNOSTIC "+family+" clear="+clearDepth+" min="+opaqueDepth.Min(p=>p.r)+" max="+opaqueDepth.Max(p=>p.r)+" shell="+string.Join(",",opaque.Select((p,i)=>(p,i)).Where(x=>x.p.a>.9f).Take(4).Select(x=>opaqueDepth[x.i].r)));
                    Require(opaque.Select((p,i)=>(p,i)).Where(x=>x.p.a>.9f).All(x=>Mathf.Abs(opaqueDepth[x.i].r-clearDepth)>1e-5f),family+" opaque visible shell writes depth");
                    Require(Sample(true).Count(p=>p.a>.5f)==full,family+" opaque Ho geometry unchanged");

                    material.SetFloat("_SurfaceMode",2);material.SetTexture("_BaseMap",baseMap);
                    material.SetColor("_BaseColor",new Color(1,1,1,0));if(material.HasProperty("_Opacity"))material.SetFloat("_Opacity",0);
                    material.SetTexture("_OutlineCoverageMap",map);material.SetTextureScale("_OutlineCoverageMap",Vector2.zero);
                    material.SetTextureOffset("_OutlineCoverageMap",new Vector2(.25f,0));material.SetTextureScale("_BaseMap",new Vector2(7,3));
                    material.SetTexture("_OutlineColorMap",colorMap);material.SetColor("_OutlineColor",new Color(.8f,.4f,.2f,.5f));
                    material.SetFloat("_OutlineCutoff",.001f);
                    Color bg=new Color(.2f,.4f,.6f,0);Color[] transparent=Sample(false,bg);
                    var covered=transparent.Select((p,i)=>(p,i)).Where(x=>x.p.a>.1f).ToArray();Debug.Log("HO_OUTLINE_TRANSPARENT_DIAGNOSTIC "+family+" opaque="+full+" transparent="+covered.Length+" maxAlpha="+transparent.Max(p=>p.a)+" pass="+material.GetShaderPassEnabled("SRPDefaultUnlit"));Require(covered.Length==full,family+" independent R coverage ignores Base alpha/Opacity and independent ColorMap alpha");
                    // R=.5 * OutlineColor.a=.5 => alpha .25. One/OneMinusSrcAlpha
                    // gives C*alpha+background*(1-alpha), never legacy alpha squared.
                    Color outlineLinear=new Color(.8f,.4f,.2f,.5f).linear;
                    foreach(var x in covered)
                    {Near(x.p.a,.25f,.0003f,family+" alpha once");Near(x.p.r,outlineLinear.r*.25f+.2f*.75f,.001f,family+" premultiplied red");Near(x.p.g,outlineLinear.g*.25f*.25f+.4f*.75f,.001f,family+" color RGB independent of alpha");}
                    Require(material.GetFloat("_UseOutlineCoverageMap")==1&&material.GetShaderPassEnabled("SRPDefaultUnlit"),family+" assigned flag and transparent visible pass derived");
                    Color[] transparentDepth=Read(depth);
                    Require(covered.All(x=>Mathf.Abs(transparentDepth[x.i].r-transparentDepth[0].r)<1e-6f),family+" transparent visible shell does not write depth");
                    Require(Sample(true).All(p=>p.a<.001f),family+" transparent Ho coverage defaults off");
                    material.SetFloat("_TransparentHoCoverage",1);Color[] ho=Sample(true);
                    Require(ho.Count(p=>p.a>.5f)==full,family+" transparent visible and opt-in Ho coverage match");
                    foreach(var p in ho.Where(p=>p.a>.5f)){Near(p.r,0xAB/255f,.002f,family+" owner high");Near(p.g,0xCD/255f,.002f,family+" owner low");Near(p.a,1,.0001f,family+" Ho validity is not optical alpha");}
                    material.SetFloat("_OutlineStencilComp",1);
                    Require(Sample().All(p=>p.a<.001f)&&Sample(true).All(p=>p.a<.001f),family+" independent outline Never stencil applies to transparent visible and Ho");
                    material.SetFloat("_OutlineStencilComp",8);
                    material.SetTextureOffset("_OutlineCoverageMap",new Vector2(.75f,0));
                    Require(Sample().All(p=>p.a<.001f)&&Sample(true).All(p=>p.a<.001f),family+" own coverage ST selects zero R despite nonzero G/A");
                    material.SetTextureOffset("_OutlineCoverageMap",new Vector2(.25f,0));material.SetFloat("_OutlineCutoff",.3f);
                    Require(Sample().All(p=>p.a<.001f)&&Sample(true).All(p=>p.a<.001f),family+" shared outline cutoff rejects .25 coverage");
                    material.SetFloat("_OutlineCutoff",0);map.SetPixel(0,0,new Color(.0005f,1,1,1));map.Apply();
                    Require(Sample().All(p=>p.a<.001f)&&Sample(true).All(p=>p.a<.001f),family+" minimum .001 floor shared by visible and Ho");
                    map.SetPixel(0,0,new Color(.5f,1,0,.03f));map.Apply();
                    material.SetTexture("_OutlineCoverageMap",null);
                    Require(Sample().All(p=>p.a<.001f)&&material.GetFloat("_UseOutlineCoverageMap")==0,family+" clearing independent map restores zero surface fallback");
                    baseMap.SetPixel(0,0,new Color(1,1,1,.8f));baseMap.Apply();material.SetColor("_BaseColor",new Color(1,1,1,.5f));
                    if(material.HasProperty("_Opacity"))material.SetFloat("_Opacity",.5f);
                    Color[] fallback=Sample();Require(fallback.Count(p=>p.a>.1f)==full,family+" surface coverage fallback remains available");
                    foreach(var p in fallback.Where(p=>p.a>.1f))Near(p.a,.2f,.001f,family+" surface and outline opacity applied once");
                    // Also exercise stock URP's normal transparent camera path,
                    // without the feature's explicit shell renderer list.
                    occluder.SetActive(false);material.SetTexture("_OutlineColorMap",null);
                    material.SetColor("_BaseColor",new Color(0,0,1,.5f));material.SetColor("_OutlineColor",new Color(0,1,0,.5f));
                    material.SetFloat("_OutlineWidth",0);Sync();
                    Require(material.GetShaderPassEnabled("SRPDefaultUnlit"),family+" zero width does not bake a disabled visible pass");
                    RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=destination});Color[] cameraOff=Read(destination);
                    material.SetFloat("_OutlineWidth",10); // animation-style edit: no resync
                    RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=destination});Color[] cameraOn=Read(destination);
                    int cameraAdded=cameraOn.Select((p,i)=>p.g-cameraOff[i].g).Count(delta=>delta>.02f);
                    Require(cameraAdded>40,family+" stock transparent camera rasterizes the native outline after runtime width change");
                    Debug.Log("HO_TRANSPARENT_OUTLINE_CAMERA_OK "+family+" addedGreen="+cameraAdded);
                    occluder.SetActive(true);
                    baseMap.SetPixel(0,0,new Color(1,1,1,0));baseMap.Apply();
                    material.SetFloat("_SurfaceMode",0);Require(Sample().Count(p=>p.a>.9f)==full,family+" opaque alpha still forced to one");
                    material.SetFloat("_SurfaceMode",1);material.SetTexture("_OutlineCoverageMap",map);
                    material.SetFloat("_Cutoff",.99f);material.SetFloat("_OutlineCutoff",.2f);
                    Require(Sample().Count(p=>p.a>.9f)==full&&Sample(true).Count(p=>p.a>.5f)==full,family+" independent cutout shell uses its own coverage and threshold");
                    material.SetFloat("_OutlineCutoff",.3f);
                    Require(Sample().All(p=>p.a<.001f)&&Sample(true).All(p=>p.a<.001f),family+" independent cutout clipping shared by visible and Ho");
                    Debug.Log("HO_TRANSPARENT_OUTLINE_FAMILY_OK "+family+" shell="+full+" premultipliedAlpha=.25");
                }
                finally{if(writer!=null)Object.DestroyImmediate(writer);Object.DestroyImmediate(material);}
            }
            Debug.Log("HO_TRANSPARENT_OUTLINE_CHECKS_PASSED "+checks);
        }
        finally
        {GraphicsSettings.defaultRenderPipeline=oldGraphics;QualitySettings.renderPipeline=oldQuality;foreach(Object t in targets)Object.DestroyImmediate(t);foreach(Object t in new Object[]{depth,destination,map,baseMap,colorMap,camera.gameObject,obj,occluder,pipeline,feature,data})Object.DestroyImmediate(t);}
    }
    static Color[] Read(RenderTexture target)
    {
        if(target.format==RenderTextureFormat.Depth)
        {
            // Depth has no color graphicsFormat for AsyncGPUReadback conversion.
            // Sample the actual attachment into a float color target first.
            var shader=ShaderUtil.CreateShaderAsset(@"Shader ""Hidden/HoTests/OutlineDepthRead"" {Properties{_MainTex(""Source"",2D)=""white""{}} SubShader{Pass{ZWrite Off ZTest Always Cull Off HLSLPROGRAM
#pragma target 4.5
#pragma vertex vert_img
#pragma fragment frag
#include ""UnityCG.cginc""
Texture2D<float> _MainTex;SamplerState sampler_point_clamp;
float4 frag(v2f_img i):SV_Target{return _MainTex.SampleLevel(sampler_point_clamp,i.uv,0).xxxx;}
ENDHLSL}}}",false);
            var material=new Material(shader);var copy=RenderTexture.GetTemporary(target.width,target.height,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            bool write=GL.sRGBWrite;var active=RenderTexture.active;
            try{ShaderUtil.CompilePass(material,0,true);Require(!ShaderUtil.ShaderHasError(shader),"depth attachment sampling shader");GL.sRGBWrite=false;Graphics.Blit(target,copy,material);return Read(copy);}
            finally{GL.sRGBWrite=write;RenderTexture.active=active;RenderTexture.ReleaseTemporary(copy);Object.DestroyImmediate(material);Object.DestroyImmediate(shader);}
        }
        var r=AsyncGPUReadback.Request(target,0,TextureFormat.RGBAFloat);r.WaitForCompletion();Require(!r.hasError,"GPU float readback");return r.GetData<Color>().ToArray();
    }
    static void Near(float a,float b,float tolerance,string label)=>Require(Mathf.Abs(a-b)<=tolerance,label+" actual="+a+" expected="+b);
    static void Require(bool value,string label){checks++;if(!value)throw new InvalidOperationException("Transparent outline: "+label);}
}

public sealed class TransparentOutlineCapture:ScriptableRendererFeature
{
    public RenderTexture Depth;public RenderTexture[] Targets;public Material Writer;public string Mode;public Color Background;
    public override void Create(){}
    public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData renderingData){if(Targets!=null)renderer.EnqueuePass(new Capture(Depth,Targets,Writer,Mode,Background));}
    sealed class Capture:ScriptableRenderPass
    {
        readonly RTHandle depth;readonly RTHandle[] targets;readonly Material writer;readonly string mode;readonly Color background;
        public Capture(RenderTexture d,RenderTexture[] t,Material w,string m,Color b){depth=RTHandles.Alloc(d);targets=t.Select(x=>RTHandles.Alloc(x)).ToArray();writer=w;mode=m;background=b;renderPassEvent=RenderPassEvent.BeforeRenderingOpaques;}
        public override void RecordRenderGraph(RenderGraph graph,ContextContainer frame)
        {
            var r=frame.Get<UniversalRenderingData>();var c=frame.Get<UniversalCameraData>();var l=frame.Get<UniversalLightData>();
            var depthFilter=new FilteringSettings(RenderQueueRange.all,1<<9);var outlineFilter=new FilteringSettings(RenderQueueRange.all,1<<8);
            using var builder=graph.AddRasterRenderPass<PassData>("Native transparent outline",out var pass);
            var ds=RenderingUtils.CreateDrawingSettings(new ShaderTagId("DepthOnly"),r,c,l,SortingCriteria.CommonOpaque);ds.overrideMaterial=writer;ds.overrideMaterialPassIndex=writer.FindPass("DepthOnly");
            var os=RenderingUtils.CreateDrawingSettings(new ShaderTagId(mode),r,c,l,SortingCriteria.CommonTransparent);
            pass.depth=graph.CreateRendererList(new RendererListParams(r.cullResults,ds,depthFilter));pass.outline=graph.CreateRendererList(new RendererListParams(r.cullResults,os,outlineFilter));pass.background=background;
            builder.UseRendererList(pass.depth);builder.UseRendererList(pass.outline);builder.SetRenderAttachmentDepth(graph.ImportTexture(depth),AccessFlags.ReadWrite);
            for(int i=0;i<targets.Length;i++)builder.SetRenderAttachment(graph.ImportTexture(targets[i]),i,AccessFlags.WriteAll);
            builder.AllowPassCulling(false);builder.SetRenderFunc(static(PassData d,RasterGraphContext ctx)=>{ctx.cmd.ClearRenderTarget(RTClearFlags.All,d.background,1,0);ctx.cmd.DrawRendererList(d.depth);ctx.cmd.DrawRendererList(d.outline);});
        }
        public override void OnCameraCleanup(CommandBuffer cmd){RTHandles.Release(depth);foreach(var t in targets)RTHandles.Release(t);}
        sealed class PassData{public RendererListHandle depth,outline;public Color background;}
    }
}
