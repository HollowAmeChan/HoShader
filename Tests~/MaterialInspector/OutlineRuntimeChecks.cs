using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Explicit GPU regression for a disposable host. No MenuItem or asset writes.
public static class OutlineRuntimeChecks
{
    const int Size=96;
    [Serializable] sealed class Report
    {
        public bool passed;public int assertions;public string unity,graphics,error;
        public List<CheckResult> checks=new();
    }
    [Serializable] sealed class CheckResult
    {
        public string shader,pass;public int on,off,widthZero,mpbOff,mpbOn,mpbRemoved;
        public bool materialFlagPreserved,widthPreserved,passStillEnabled;public float maxEyeDepth;
    }
    static Report report;
    static void Need(bool ok,string message){++report.assertions;if(!ok)throw new InvalidOperationException("OUTLINE_RUNTIME: "+message);}
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Disposable D:/Temp host required.");
        string path=Environment.GetEnvironmentVariable("HO_OUTLINE_RUNTIME_REPORT");
        if(string.IsNullOrEmpty(path)||!Path.IsPathRooted(path)||File.Exists(path)||Path.GetFullPath(path).StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Fresh absolute report path outside Assets required.");
        Directory.CreateDirectory(Path.GetDirectoryName(path));report=new Report{unity=Application.unityVersion,graphics=SystemInfo.graphicsDeviceType.ToString()};
        bool oldAsync=ShaderUtil.allowAsyncCompilation;
        try
        {
            Need(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"real graphics device");ShaderUtil.allowAsyncCompilation=false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            using var fixture=new Fixture();var errors=new List<Exception>();
            foreach(var family in new[]{
                new[]{"Ho/Cloth/URP/Cloth","HoShader.ClothURP.Editor.ClothMaterialUtility","SyncMaterial"},
                new[]{"Ho/Hair/URP/Hair","HoShader.HairURP.Editor.HairMaterialUtility","SyncSurfaceMode"},
                new[]{"Ho/Skin/URP/Stylized","HoShader.SkinStylizedURP.Editor.SkinMaterialUtility","SyncMaterial"},
                new[]{"Ho/Environment/URP/Lit","HoShader.EnvironmentURP.Editor.EnvironmentMaterialUtility","SyncMaterial"}})
            {
                try{fixture.Check(family);}catch(Exception e){errors.Add(e);Debug.LogException(e);}
            }
            if(errors.Count>0)throw new AggregateException("Independent outline families failed",errors);
            report.passed=true;
        }
        catch(Exception e){report.error=e.ToString();throw;}
        finally{ShaderUtil.allowAsyncCompilation=oldAsync;File.WriteAllText(path,JsonUtility.ToJson(report,true));}
        Debug.Log("OUTLINE_RUNTIME_OK assertions="+report.assertions+" report="+path);
    }
    sealed class Fixture:IDisposable
    {
        readonly List<Object> objects=new();
        readonly RenderPipelineAsset oldDefault=GraphicsSettings.defaultRenderPipeline,oldQuality=QualitySettings.renderPipeline;
        readonly string oldTag=Shader.globalRenderPipeline;
        readonly bool oldLinear=Shader.IsKeywordEnabled("FOG_LINEAR"),oldExp=Shader.IsKeywordEnabled("FOG_EXP"),oldExp2=Shader.IsKeywordEnabled("FOG_EXP2");
        readonly Camera camera;readonly MeshRenderer renderer;
        readonly RenderTexture color,owner,depth,warmTarget;readonly Texture2D readback;
        Material material;
        public Fixture()
        {
            var data=Own(ScriptableObject.CreateInstance<UniversalRendererData>());var pipeline=Own(UniversalRenderPipelineAsset.Create(data));pipeline.msaaSampleCount=1;
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;Shader.globalRenderPipeline="UniversalPipeline";
            camera=Own(new GameObject("Outline runtime camera")).AddComponent<Camera>();camera.enabled=false;
            camera.transform.position=new Vector3(0,0,-3);camera.orthographic=true;camera.orthographicSize=1.2f;camera.aspect=1;
            camera.nearClipPlane=.1f;camera.farClipPlane=15;camera.allowHDR=true;camera.allowMSAA=false;
            var sphere=Own(GameObject.CreatePrimitive(PrimitiveType.Sphere));renderer=sphere.GetComponent<MeshRenderer>();renderer.SetShaderUserValue(0x0101u);
            color=Target(0,RenderTextureFormat.ARGBFloat);owner=Target(0,RenderTextureFormat.ARGBFloat);depth=Target(24,RenderTextureFormat.Depth);warmTarget=Target(24,RenderTextureFormat.ARGBFloat);
            readback=Own(new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true));
        }
        T Own<T>(T value)where T:Object{objects.Add(value);return value;}
        RenderTexture Target(int bits,RenderTextureFormat format){var value=Own(new RenderTexture(Size,Size,bits,format,RenderTextureReadWrite.Linear));Need(value.Create(),"render target "+format);return value;}
        void Set(string property,float value){if(material.HasProperty(property))material.SetFloat(property,value);}
        void Flag(float value){Need(material.HasProperty("_OutlineEnabled"),"outline flag exists");material.SetFloat("_OutlineEnabled",value);}
        void Width(float value){Need(material.HasProperty("_OutlineWidth"),"outline width exists");material.SetFloat("_OutlineWidth",value);}
        static void Fog(bool enabled)
        {
            Shader.DisableKeyword("FOG_EXP");Shader.DisableKeyword("FOG_EXP2");
            if(enabled)Shader.EnableKeyword("FOG_LINEAR");else Shader.DisableKeyword("FOG_LINEAR");
        }
        public void Check(string[] family)
        {
            var shader=Shader.Find(family[0]);Need(shader!=null,"installed shader "+family[0]);material=Own(new Material(shader));renderer.sharedMaterial=material;renderer.SetPropertyBlock(null);
            Set("_SurfaceMode",0);Set("_Surface",0);Set("_AlphaClip",0);Set("_OutlineWidthMode",0);Set("_OutlineMaskStrength",0);Set("_OutlineBaseColorWeight",0);
            Set("_OutlineDepthBias",0);Set("_OutlineZBias",0);Set("_OutlineUseSmoothNormals",0);Set("_OutlineNormalSource",0);Set("_OutlineVertexR2Width",0);
            Set("_OutlineCutoff",.001f);Set("_Opacity",1);Set("_StencilComp",8);Set("_OutlineStencilComp",8);Set("_StencilPass",0);Set("_OutlineStencilPass",0);
            material.SetColor("_OutlineColor",Color.red);
            if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",Color.blue);
            foreach(string texture in new[]{"_BaseMap","_OutlineColorMap","_OutlineWidthMask","_OutlineMask","_OutlineCoverageMap"})
                if(material.HasProperty(texture))material.SetTexture(texture,Texture2D.whiteTexture);
            Flag(0);Width(3);
            var utility=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(family[1],false)).FirstOrDefault(t=>t!=null);
            Need(utility!=null,"material utility "+family[1]);var sync=utility.GetMethod(family[2],BindingFlags.Public|BindingFlags.Static);Need(sync!=null,"sync method");
            // Exactly one sync, with the material disabled. Every operation below
            // changes only runtime uniforms or MPB, including re-enabling from OFF.
            sync.Invoke(null,new object[]{material});
            Need(material.GetShaderPassEnabled("SRPDefaultUnlit"),"disabled material keeps visible pass available "+family[0]);
            Need(material.GetShaderPassEnabled("HoGeometryBufferOutlineNormalDepth"),"opaque material keeps Ho pass available "+family[0]);
            Fog(false);var request=new UniversalRenderPipeline.SingleCameraRequest{destination=warmTarget};
            Need(RenderPipeline.SupportsRenderRequest(camera,request),"URP globals warm-up");RenderPipeline.SubmitRenderRequest(camera,request);
            foreach(bool mrt in new[]{false,true})
            {
                string pass=mrt?"HO_OUTLINE_NORMAL_DEPTH":"Outline";var result=new CheckResult{shader=family[0],pass=pass};report.checks.Add(result);
                Flag(1);Width(3);renderer.SetPropertyBlock(null);var on=Draw(pass,mrt);result.on=Count(on);
                result.maxEyeDepth=mrt?Read(color).Max(c=>c.a):0;
                Flag(0);result.off=Count(Draw(pass,mrt));result.widthPreserved=material.GetFloat("_OutlineWidth")==3;
                Flag(1);Width(0);result.widthZero=Count(Draw(pass,mrt));
                Width(3);var block=new MaterialPropertyBlock();block.SetFloat("_OutlineEnabled",0);renderer.SetPropertyBlock(block);result.mpbOff=Count(Draw(pass,mrt));
                Flag(0);block.SetFloat("_OutlineEnabled",1);renderer.SetPropertyBlock(block);result.mpbOn=Count(Draw(pass,mrt));
                result.materialFlagPreserved=material.GetFloat("_OutlineEnabled")==0;renderer.SetPropertyBlock(null);result.mpbRemoved=Count(Draw(pass,mrt));
                result.passStillEnabled=material.GetShaderPassEnabled(mrt?"HoGeometryBufferOutlineNormalDepth":"SRPDefaultUnlit");
                string diag=family[0]+" "+pass+" on/off/width0/MPBoff/MPBon/removed="+result.on+"/"+result.off+"/"+result.widthZero+"/"+result.mpbOff+"/"+result.mpbOn+"/"+result.mpbRemoved;
                Need(result.on>20 && result.mpbOn>20,"positive runtime and MPB controls "+diag);
                Need(result.off==0 && result.widthZero==0 && result.mpbOff==0 && result.mpbRemoved==0,"OFF clears all output "+diag);
                Need(result.widthPreserved && result.materialFlagPreserved,"runtime toggles preserve authored values "+diag);
                Need(result.passStillEnabled,"runtime checks never bake pass state "+diag);
                if(mrt)Need(result.maxEyeDepth>2,"Ho normal/depth attachment is written alongside owner "+diag);
                else Need(on.Where(c=>c.a>.5f).All(c=>c.r>.98f && c.g<.01f && c.b<.01f),"visible outline uses authored red");
            }
            Flag(1);Width(3);renderer.SetPropertyBlock(null);Fog(true);var fogged=Draw("Outline",false,true);
            var pixels=fogged.Where(c=>c.a>.5f).ToArray();Need(pixels.Length>20,"fog has nonempty outline control "+family[0]);
            Need(pixels.All(c=>c.r<.01f && c.g>.98f && c.b<.01f),"fully fogged outline reaches green "+family[0]);
            Fog(false);Need(!ShaderUtil.ShaderHasError(shader),"outline passes compile "+family[0]);
        }
        static int Count(Color[] pixels)=>pixels.Count(c=>c.a>.5f);
        Color[] Draw(string pass,bool mrt,bool fog=false)
        {
            int index=material.FindPass(pass);Need(index>=0,"production pass "+pass);ShaderUtil.CompilePass(material,index,true);
            using(var cmd=new CommandBuffer())
            {
                cmd.SetRenderTarget(mrt?new RenderTargetIdentifier[]{color,owner}:new RenderTargetIdentifier[]{color},depth);
                // Logical far depth 1. Unity applies reversed-Z conversion. No body
                // depth prefill: real Sphere/Cull Front must provide positive pixels.
                cmd.ClearRenderTarget(true,true,Color.clear);cmd.SetViewport(new Rect(0,0,Size,Size));
                cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix,GL.GetGPUProjectionMatrix(camera.projectionMatrix,true));
                cmd.SetGlobalVector("_WorldSpaceCameraPos",camera.transform.position);
                cmd.SetGlobalVector("_ScreenParams",new Vector4(Size,Size,1+1f/Size,1+1f/Size));cmd.SetGlobalVector("_ScaledScreenParams",new Vector4(Size,Size,1+1f/Size,1+1f/Size));
                cmd.SetGlobalVector("_ProjectionParams",new Vector4(SystemInfo.graphicsUVStartsAtTop?-1:1,camera.nearClipPlane,camera.farClipPlane,1/camera.farClipPlane));
                cmd.SetGlobalVector("unity_OrthoParams",new Vector4(camera.orthographicSize*2,camera.orthographicSize*2,0,1));
                cmd.SetGlobalVector("unity_FogColor",Color.green);cmd.SetGlobalVector("unity_FogParams",new Vector4(0,0,0,fog?0:1));
                cmd.DrawRenderer(renderer,material,0,index);Graphics.ExecuteCommandBuffer(cmd);
            }
            return Read(mrt?owner:color);
        }
        Color[] Read(RenderTexture texture)
        {
            var previous=RenderTexture.active;try{RenderTexture.active=texture;readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply(false);return readback.GetPixels();}finally{RenderTexture.active=previous;}
        }
        public void Dispose()
        {
            GraphicsSettings.defaultRenderPipeline=oldDefault;QualitySettings.renderPipeline=oldQuality;Shader.globalRenderPipeline=oldTag;
            foreach(var pair in new[]{("FOG_LINEAR",oldLinear),("FOG_EXP",oldExp),("FOG_EXP2",oldExp2)}){if(pair.Item2)Shader.EnableKeyword(pair.Item1);else Shader.DisableKeyword(pair.Item1);}
            for(int i=objects.Count-1;i>=0;i--)if(objects[i])Object.DestroyImmediate(objects[i]);
        }
    }
}
