using System;
using System.Linq;
using HoShader.ClothURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class ClothOutlineReadback
{
    public static void Run()
    {
        var data=ScriptableObject.CreateInstance<UniversalRendererData>();
        var feature=ScriptableObject.CreateInstance<ClothSurfaceReadbackFeature>(); data.rendererFeatures.Add(feature);
        var pipeline=UniversalRenderPipelineAsset.Create(data); GraphicsSettings.defaultRenderPipeline=pipeline; QualitySettings.renderPipeline=pipeline;
        var material=new Material(Shader.Find("Ho/Cloth/URP/Cloth"));
        material.SetFloat("_OutlineEnabled",1); material.SetFloat("_OutlineWidth",1);
        var sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.GetComponent<MeshRenderer>().sharedMaterial=material; sphere.GetComponent<MeshRenderer>().SetShaderUserValue(0xABCD);
        var camera=new GameObject("Cloth outline camera").AddComponent<Camera>(); camera.transform.position=new Vector3(0,0,-3);
        camera.orthographic=true; camera.orthographicSize=1;
        var targets=new[] {new RenderTexture(129,129,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear),new RenderTexture(129,129,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)};
        var depth=new RenderTexture(129,129,24,RenderTextureFormat.Depth); depth.Create(); foreach(var t in targets) t.Create();
        var destination=new RenderTexture(129,129,24);
        int Sample()
        {
            ClothShaderGUI.SyncMaterial(material);
            ShaderUtil.CompilePass(material,material.FindPass("HO_OUTLINE_NORMAL_DEPTH"),true);
            using var capture=new ClothSurfaceReadbackFeature.CapturePass(depth,targets,"HoGeometryBufferOutlineNormalDepth",primeDepth:true);
            // Renderer-list culling can remove an empty capture pass. Establish the
            // sentinel independently so disabled/transparent checks never read old data.
            using(var clear=new CommandBuffer())
            {
                foreach(var target in targets) {clear.SetRenderTarget(target);clear.ClearRenderTarget(false,true,Color.clear);}
                Graphics.ExecuteCommandBuffer(clear);
            }
            feature.Capture=capture;
            try { RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=destination}); }
            finally {feature.Capture=null;}
            var read=AsyncGPUReadback.Request(targets[1]); read.WaitForCompletion(); Require(!read.hasError,"outline readback");
            var pixels=read.GetData<Color>(); int count=0;
            foreach(var pixel in pixels)
            {
                if(pixel.a<.5f) continue;
                Require(Mathf.Abs(pixel.r-0xAB/255f)<.002f&&Mathf.Abs(pixel.g-0xCD/255f)<.002f,"outline owner bytes"); count++;
            }
            Debug.Log("CLOTH_OUTLINE_PROBE enabled="+material.GetFloat("_OutlineEnabled")+" width="+material.GetFloat("_OutlineWidth")+" mode="+material.GetFloat("_SurfaceMode")+" pixels="+count);
            return count;
        }
        try
        {
            int narrow=Sample(); material.SetFloat("_OutlineWidth",4); int wide=Sample();
            Require(narrow>0&&wide>narrow,"pixel width increases shell coverage "+narrow+" / "+wide);
            material.SetFloat("_OutlineEnabled",0); Require(Sample()==0,"disabled outline AOV neutral");
            material.SetFloat("_OutlineEnabled",1); material.SetFloat("_SurfaceMode",2); Require(Sample()==0,"transparent Ho outline remains opt-in");
            Debug.Log("CLOTH_OUTLINE_GPU_OK px1="+narrow+" px4="+wide+" owner=ABCD");
        }
        finally
        {
            foreach(Object obj in targets.Cast<Object>().Concat(new Object[]{destination,depth,camera.gameObject,sphere,material,pipeline,feature,data})) Object.DestroyImmediate(obj);
        }
    }
    private static void Require(bool condition,string message) {if(!condition) throw new InvalidOperationException("Cloth outline: "+message);}
}
