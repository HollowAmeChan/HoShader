using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Explicit GPU regression in a disposable host; creates no material or scene assets.
public static class EffectPassRegressionChecks
{
    const int Size=64;
    [Serializable] sealed class Result { public bool passed;public int assertions;public string unity,graphics,error;public List<string> checks=new(); }
    static Result report;
    static void Need(bool ok,string message){++report.assertions;if(!ok)throw new InvalidOperationException("EFFECT_PASS: "+message);}
    static float Delta(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
    static readonly Color Background=new(.07f,.09f,.11f,1), Base=new(.3f,.5f,.7f,1), Fog=new(.2f,.3f,.4f,1);
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Private D:/Temp host required.");
        string path=Environment.GetEnvironmentVariable("HO_EFFECT_PASS_REPORT");
        if(string.IsNullOrEmpty(path)||!Path.IsPathRooted(path)||File.Exists(path)||Path.GetFullPath(path).StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Fresh report outside Assets required.");
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        report=new Result{unity=Application.unityVersion,graphics=SystemInfo.graphicsDeviceType.ToString()};
        bool oldAsync=ShaderUtil.allowAsyncCompilation;
        try
        {
            Need(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"real graphics device");ShaderUtil.allowAsyncCompilation=false;
            using var fixture=new Fixture();var errors=new List<Exception>();
            void Check(Action action){try{action();}catch(Exception e){errors.Add(e);Debug.LogException(e);}}
            foreach(bool builtIn in new[]{false,true})
            {
                fixture.Select(builtIn);Check(fixture.FogChecks);Check(fixture.MatCapChecks);
                if(!builtIn){Check(fixture.GeometryChecks);Check(fixture.OutlineChecks);}
                if(builtIn)Check(fixture.PackedVertexLightChecks);
                Check(fixture.CompileChecks);
            }
            if(errors.Count>0)throw new AggregateException("Independent Effect groups failed",errors);
            report.passed=true;
        }
        catch(Exception e){report.error=e.ToString();throw;}
        finally{ShaderUtil.allowAsyncCompilation=oldAsync;File.WriteAllText(path,JsonUtility.ToJson(report,true));}
        Debug.Log("EFFECT_PASS_REGRESSIONS_OK assertions="+report.assertions+" report="+path);
    }
    sealed class Fixture:IDisposable
    {
        readonly List<Object> objects=new();
        readonly RenderPipelineAsset oldDefault=GraphicsSettings.defaultRenderPipeline,oldQuality=QualitySettings.renderPipeline;
        readonly string oldTag=Shader.globalRenderPipeline;
        readonly bool oldLinear=Shader.IsKeywordEnabled("FOG_LINEAR"),oldExp=Shader.IsKeywordEnabled("FOG_EXP"),oldExp2=Shader.IsKeywordEnabled("FOG_EXP2");
        readonly Camera camera;readonly Mesh mesh;readonly RenderTexture color,owner,depth;readonly Texture2D readback,splitMask;
        Material material;bool builtIn,packedVertexLights,packedLightEnabled;
        public Fixture()
        {
            var data=Own(ScriptableObject.CreateInstance<UniversalRendererData>());
            var pipeline=Own(UniversalRenderPipelineAsset.Create(data));pipeline.msaaSampleCount=1;
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;Shader.globalRenderPipeline="UniversalPipeline";
            camera=Own(new GameObject("Effect regression camera")).AddComponent<Camera>();camera.enabled=false;
            camera.transform.position=new Vector3(0,0,-10);camera.nearClipPlane=.3f;camera.farClipPlane=100;camera.orthographic=true;camera.orthographicSize=1.5f;camera.aspect=1;
            camera.allowHDR=true;camera.allowMSAA=false;
            color=Target(0,RenderTextureFormat.ARGBFloat);owner=Target(0,RenderTextureFormat.ARGBFloat);depth=Target(24,RenderTextureFormat.Depth);
            readback=Own(new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true));
            splitMask=Own(new Texture2D(2,1,TextureFormat.RGBAFloat,false,true));splitMask.SetPixels(new[]{Color.black,Color.white});splitMask.Apply();
            mesh=Own(new Mesh());mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
            mesh.triangles=new[]{0,1,2,0,2,3};mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};mesh.uv2=mesh.uv;mesh.uv3=mesh.uv;mesh.uv4=mesh.uv;
            mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray();Normal(Vector3.back);mesh.RecalculateBounds();
            // Initialize URP camera globals used by the production MatCap view helpers.
            var warmTarget=Own(new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat));
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=warmTarget};
            Need(RenderPipeline.SupportsRenderRequest(camera,request),"URP warm-up camera");RenderPipeline.SubmitRenderRequest(camera,request);
        }
        T Own<T>(T value)where T:Object{objects.Add(value);return value;}
        RenderTexture Target(int bits,RenderTextureFormat format){var value=Own(new RenderTexture(Size,Size,bits,format,RenderTextureReadWrite.Linear));Need(value.Create(),"render target "+format);return value;}
        void Normal(Vector3 normal){mesh.normals=Enumerable.Repeat(normal,4).ToArray();}
        public void Select(bool builtin)
        {
            builtIn=builtin;Shader.globalRenderPipeline=builtin?string.Empty:"UniversalPipeline";
            material=Own(new Material(Shader.Find(builtin?"Ho/Effect/BIRP/Layered Toon":"Ho/Effect/URP/Layered Toon")));
            Need(material.shader!=null,"production shader installed");Reset();
        }
        void F(string name,float value){Need(material.HasProperty(name),"existing field "+name);material.SetFloat(name,value);}
        void Reset()
        {
            Normal(Vector3.back);camera.orthographic=true;
            foreach(string name in new[]{"_Lighting","_UseShadow","_AODarken","_AOStrength","_EnableOutline","_UseMatCap","_UseRim","_ZWrite","_OutlineZWrite","_MainMapping","_MainRotation","_MainHue","_MainHueSpeed"})F(name,0);
            F("_MainSaturation",1);F("_MainValue",1);
            F("_RenderMode",0);F("_Opacity",1);F("_SurfaceEnabled",1);F("_Cull",0);F("_OutlineCull",0);F("_ZTest",8);F("_OutlineZTest",8);
            F("_StencilComp",8);F("_OutlineStencilComp",8);F("_StencilPass",0);F("_OutlineStencilPass",0);F("_SrcBlend",1);F("_DstBlend",0);F("_BlendOp",0);
            F("_OutlineDeleteZero",0);F("_OutlineWidth",0f);F("_OutlineZBias",0f);F("_OutlineFixedWidth",0);F("_OutlineLighting",0);F("_OutlineShadow",0);
            foreach(string keyword in new[]{"_EFFECT_LAYER2","_EFFECT_LAYER3","_EFFECT_LAYER4","_EFFECT_LAYER5","_EFFECT_MATCAP","_EFFECT_RIM"})material.DisableKeyword(keyword);
            material.SetTexture("_MainTex",Texture2D.whiteTexture);material.SetTexture("_MainMask",Texture2D.whiteTexture);material.SetTexture("_OutlineTex",Texture2D.whiteTexture);
            material.SetColor("_Color",Base);material.SetColor("_OutlineColor",Color.red);material.SetVector("_MainUV",new Vector4(1,1,0,0));material.SetVector("_MainScroll",Vector4.zero);
            Shader.DisableKeyword("FOG_LINEAR");Shader.DisableKeyword("FOG_EXP");Shader.DisableKeyword("FOG_EXP2");
        }
        Color[] Draw(string pass,bool mrt=false,Color? clear=null,float fogIntensity=1)
        {
            int index=material.FindPass(pass);Need(index>=0,"pass "+pass);ShaderUtil.CompilePass(material,index,true);
            using(var cmd=new CommandBuffer())
            {
                cmd.SetRenderTarget(mrt?new RenderTargetIdentifier[]{color,owner}:new RenderTargetIdentifier[]{color},depth);
                cmd.ClearRenderTarget(true,true,clear??Color.clear);cmd.SetViewport(new Rect(0,0,Size,Size));
                var view=camera.worldToCameraMatrix;var projection=GL.GetGPUProjectionMatrix(camera.projectionMatrix,true);
                cmd.SetViewProjectionMatrices(view,projection);
                cmd.SetGlobalVector("_WorldSpaceCameraPos",camera.transform.position);
                cmd.SetGlobalVector("_ProjectionParams",new Vector4(SystemInfo.graphicsUVStartsAtTop?-1:1,camera.nearClipPlane,camera.farClipPlane,1/camera.farClipPlane));
                cmd.SetGlobalVector("unity_OrthoParams",new Vector4(camera.orthographicSize*2,camera.orthographicSize*2,0,camera.orthographic?1:0));
                cmd.SetGlobalVector("_ScreenParams",new Vector4(Size,Size,1+1f/Size,1+1f/Size));cmd.SetGlobalVector("_ScaledScreenParams",new Vector4(Size,Size,1+1f/Size,1+1f/Size));
                cmd.SetGlobalVector("unity_FogColor",Fog);cmd.SetGlobalVector("unity_FogParams",new Vector4(0,0,0,fogIntensity));
                MaterialPropertyBlock packedBlock=null;
                if(packedVertexLights)
                {
                    cmd.SetGlobalVector("_LightColor0",Vector4.zero);
                    packedBlock=new MaterialPropertyBlock();
                    packedBlock.SetVector("unity_4LightPosX0",new Vector4(2,0,0,0));
                    packedBlock.SetVector("unity_4LightPosY0",Vector4.zero);
                    packedBlock.SetVector("unity_4LightPosZ0",Vector4.zero);
                    packedBlock.SetVector("unity_4LightAtten0",new Vector4(.25f,0,0,0));
                    packedBlock.SetVectorArray("unity_LightColor",new[]{packedLightEnabled?Vector4.one:Vector4.zero,Vector4.zero,Vector4.zero,Vector4.zero,Vector4.zero,Vector4.zero,Vector4.zero,Vector4.zero});
                }
                cmd.DrawMesh(mesh,Matrix4x4.identity,material,0,index,packedBlock);Graphics.ExecuteCommandBuffer(cmd);
            }
            return Read(color);
        }
        Color[] Read(RenderTexture texture){var prior=RenderTexture.active;try{RenderTexture.active=texture;readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply(false);return readback.GetPixels();}finally{RenderTexture.active=prior;}}
        static Color Center(Color[] colors)=>colors[Size*(Size/2)+Size/2];
        public void PackedVertexLightChecks()
        {
            Reset();packedVertexLights=true;packedLightEnabled=true;material.EnableKeyword("VERTEXLIGHT_ON");material.EnableKeyword("DIRECTIONAL");material.EnableKeyword("LIGHTPROBE_SH");
            try
            {
                F("_Lighting",1);F("_AmbientStrength",0);F("_LightMin",0);F("_UseShadow",1);
                F("_ShadowStrength",1);F("_ShadowEnvStrength",0);F("_ShadowBorder",.75f);F("_ShadowBlur",.1f);
                material.SetColor("_Color",Color.white);material.SetColor("_ShadowColor",Color.red);
                material.SetColor("_Shadow2ndColor",Color.clear);material.SetColor("_Shadow3rdColor",Color.clear);
                Color band=Center(Draw("FORWARD"));
                Need(band.r>.3f&&band.g<.005f&&band.b<.005f,"packed four-light ABI uses three-band coordinates "+band);
                F("_UseShadow",0);Color back=Center(Draw("FORWARD"));Normal(Vector3.forward);Color front=Center(Draw("FORWARD"));
                Need(back.r>.3f&&Delta(back,front)<.005f,"packed four-light shadow OFF has no Lambert residual "+back+" / "+front);
                packedLightEnabled=false;
                Need(Center(Draw("FORWARD")).maxColorComponent<.005f,"packed light-off positive control");
                report.checks.Add("BIRP packed vertex-light bands and neutral OFF");
            }
            finally{packedVertexLights=false;material.DisableKeyword("VERTEXLIGHT_ON");material.DisableKeyword("DIRECTIONAL");material.DisableKeyword("LIGHTPROBE_SH");}
        }
        public void FogChecks()
        {
            Reset();Shader.EnableKeyword("FOG_LINEAR");
            foreach(int mode in new[]{3,4})
            {
                F("_RenderMode",mode);F("_DstBlend",mode==3?10:1);F("_Opacity",0);
                Need(Delta(Center(Draw("FORWARD",false,Background,.5f)),Background)<.004f,"alpha0 cannot add fog RGB mode "+mode);
                F("_Opacity",.5f);Color result=Center(Draw("FORWARD",false,Background,.5f));
                Color expected=mode==3?(Base*.5f+Fog*.5f)*.5f+Background*.5f:Base*.25f+Background;
                Need(Delta(result,expected)<.012f,"partial fog and coverage mode "+mode+" actual="+result+" expected="+expected);
            }
            F("_RenderMode",4);F("_Opacity",1);F("_DstBlend",1);
            Need(Delta(Center(Draw("FORWARD",false,Background,0)),Background)<.004f,"additive fully fogged contribution vanishes");
            report.checks.Add((builtIn?"BIRP":"URP")+" premultiplied/additive fog alpha0, partial and full fog");
        }
        public void MatCapChecks()
        {
            Reset();material.EnableKeyword("_EFFECT_MATCAP");F("_UseMatCap",1);F("_MatCapBlend",1);F("_MatCapEnableLighting",0);F("_MatCapShadowMask",0);F("_MatCapBackfaceMask",0);F("_MatCapMainStrength",0);
            material.SetTexture("_MatCapTex",Texture2D.whiteTexture);material.SetColor("_MatCapColor",new Color(.8f,.2f,.6f,1));
            F("_UseMatCap",0);Color plain=Center(Draw("FORWARD"));F("_UseMatCap",1);
            for(int mode=0;mode<24;mode++)
            {
                F("_MatCapBlendMode",mode);material.SetTexture("_MatCapBlendMask",Texture2D.blackTexture);
                Need(Delta(Center(Draw("FORWARD")),plain)<.004f,"MatCap black mask neutral mode "+mode);
                material.SetTexture("_MatCapBlendMask",Texture2D.whiteTexture);Color white=Center(Draw("FORWARD"));
                Need(Delta(white,plain)>.015f,"MatCap mode has positive control "+mode);
                material.SetTexture("_MatCapBlendMask",null);Need(Delta(Center(Draw("FORWARD")),white)<.004f,"explicit white equals default mask mode "+mode);
            }
            F("_MatCapBlendMode",2);material.SetTexture("_MatCapBlendMask",Texture2D.whiteTexture);Color multiply=Center(Draw("FORWARD"));
            material.SetTexture("_MatCapBlendMask",splitMask);material.SetTextureScale("_MatCapBlendMask",Vector2.zero);material.SetTextureOffset("_MatCapBlendMask",new Vector2(.25f,.5f));
            Need(Delta(Center(Draw("FORWARD")),plain)<.004f,"MatCap mask independent ST reaches black texel");
            material.SetTextureOffset("_MatCapBlendMask",new Vector2(.75f,.5f));Need(Delta(Center(Draw("FORWARD")),multiply)<.004f,"MatCap mask independent ST reaches white texel");
            report.checks.Add((builtIn?"BIRP":"URP")+" 24 MatCap blends black/white identity and mask ST");
        }
        public void GeometryChecks()
        {
            Reset();F("_ZWrite",1);
            foreach(bool ortho in new[]{true,false})
            {
                camera.orthographic=ortho;Color pixel=Center(Draw("HO_GEOMETRY_BUFFER"));
                Need(Mathf.Abs(pixel.a-10)<.015f,"Ho geometry eye depth projection="+ortho+" actual="+pixel.a);
            }
            camera.orthographic=true;report.checks.Add("URP Ho geometry orthographic/perspective eye-depth=10");
        }
        public void OutlineChecks()
        {
            Reset();F("_RenderMode",1);F("_Cutoff",.5f);F("_EnableOutline",1);F("_OutlineCull",0);F("_OutlineWidth",50f);F("_OutlineZBias",70f);F("_MainMapping",7);F("_MainAxis",0);F("_MainDecalFront",1);
            material.SetVector("_MainScale",new Vector4(4,4,4,0));material.SetColor("_Color",Color.white);
            float? firstFacingNormal=null;
            // Exercise both raster face signs explicitly. An offscreen projection
            // can invert winding, so a single Cull Front quad is not a positive control.
            foreach(bool reverse in new[]{false,true})
            {
                mesh.triangles=reverse?new[]{0,2,1,0,3,2}:new[]{0,1,2,0,2,3};
                foreach(float sign in new[]{1f,-1f})
                {
                    Normal(Vector3.forward*sign);var visible=Draw("OUTLINE");var ho=Draw("HO_OUTLINE_NORMAL_DEPTH",true);var coverage=Read(owner);
                    int a=visible.Count(c=>c.a>.5f),b=coverage.Count(c=>c.a>.5f);
                    string diagnostic="winding="+reverse+" sign="+sign+" visible="+a+" Ho="+b+" center="+Center(ho);
                    report.checks.Add("outline "+diagnostic);
                    Need(a==b,"visible/Ho projected shell coverage "+diagnostic);
                    Need(sign>0?a>100:a==0,"projected shell positive/rejected control "+diagnostic);
                    if(sign>0)
                    {
                        Need(Mathf.Abs(Center(ho).a-10.12f)<.02f,"Ho shell depth follows extrusion+bias "+diagnostic);
                        if(firstFacingNormal.HasValue)Need(Mathf.Abs(Center(ho).b-firstFacingNormal.Value)>.9f,"both raster face signs exercised "+diagnostic);
                        else firstFacingNormal=Center(ho).b;
                    }
                }
            }
            mesh.triangles=new[]{0,1,2,0,2,3};
            report.checks.Add("URP visible/Ho Decal Front Only shell coverage for both windings and extruded orthographic eye depth");
        }
        public void CompileChecks()
        {
            foreach(int layerMask in new[]{0,15})
            {
                for(int i=2;i<=5;i++){string keyword="_EFFECT_LAYER"+i;if(layerMask==0)material.DisableKeyword(keyword);else material.EnableKeyword(keyword);}
                for(int pass=0;pass<material.passCount;pass++)ShaderUtil.CompilePass(material,pass,true);
            }
            if(!builtIn)Need(material.FindPass("MotionVectors")>=0,"real Effect MotionVectors pass");
            Need(!ShaderUtil.ShaderHasError(material.shader),"all production passes compile "+material.shader.name);
            report.checks.Add((builtIn?"BIRP":"URP")+" all passes compile with main only and all layers");
        }
        public void Dispose()
        {
            GraphicsSettings.defaultRenderPipeline=oldDefault;QualitySettings.renderPipeline=oldQuality;Shader.globalRenderPipeline=oldTag;
            foreach(var pair in new[]{("FOG_LINEAR",oldLinear),("FOG_EXP",oldExp),("FOG_EXP2",oldExp2)}){if(pair.Item2)Shader.EnableKeyword(pair.Item1);else Shader.DisableKeyword(pair.Item1);}
            for(int i=objects.Count-1;i>=0;i--)if(objects[i])Object.DestroyImmediate(objects[i]);
        }
    }
}
