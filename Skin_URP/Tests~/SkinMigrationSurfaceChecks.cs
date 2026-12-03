using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using HoShader.SkinStylizedURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy this file, SkinHoBufferReadback.cs and SkinMigrationDepthProbe.shader into an isolated project's Assets/Editor.
public static class SkinMigrationSurfaceChecks
{
    private const int Size = 32;
    private static readonly Color Clear = new Color(.25f,.25f,.25f,.25f);
    private static int checks;

    public static void Run()
    {
        Require(QualitySettings.activeColorSpace == ColorSpace.Linear, "Linear host");
        Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "GPU host");
        ShaderUtil.allowAsyncCompilation = false;
        CheckMaterialState();
        using (var fixture = new Fixture("Ho/Skin/URP/Stylized"))
        {
            CheckCutout(fixture);
            CheckEmissionAndSmoothness(fixture, true);
        }
        using (var fixture = new Fixture("Ho/Skin/URP/Eye"))
            CheckEmissionAndSmoothness(fixture, false);
        Debug.Log($"SKIN_MIGRATION_SURFACE_OK {SystemInfo.graphicsDeviceType} checks={checks}");
    }

    private static void CheckMaterialState()
    {
        using var fixture = new Fixture("Ho/Skin/URP/Stylized");
        Material m = fixture.Material;
        SkinShaderGUI.SyncMaterial(m);
        Require(m.GetFloat("_AlphaClip") == 0 && !m.IsKeywordEnabled("_ALPHATEST_ON"), "opaque baseline");
        Require(m.GetFloat("_Smoothness") == .42f && m.GetFloat("_UseSmoothnessMap") == 0
            && m.GetFloat("_SmoothnessMapScale") == 1 && m.GetFloat("_UseEmission") == 0, "scalar and emission defaults");
        m.SetFloat("_AlphaClip",1);
        SkinShaderGUI.SyncMaterial(m);
        Require(m.IsKeywordEnabled("_ALPHATEST_ON") && m.GetTag("RenderType",false)=="TransparentCutout"
            && m.renderQueue==2450, "cutout public sync");
        m.renderQueue=2477;
        m.SetFloat("_AlphaClip",0);
        SkinShaderGUI.SyncMaterial(m);
        Require(!m.IsKeywordEnabled("_ALPHATEST_ON") && m.GetTag("RenderType",false)=="Opaque"
            && m.renderQueue==2477, "custom queue survives mode changes");
        m.renderQueue=2000;
        m.SetTexture("_SmoothnessMap",fixture.Smoothness);
        m.SetFloat("_SmoothnessMapScale",0);
        SkinShaderGUI.SyncMaterial(m);
        Require(m.GetFloat("_UseSmoothnessMap")==1 && m.GetFloat("_SmoothnessMapScale")==0,
            "assignment does not replace old zero smoothness multiplier");
        m.SetTexture("_SmoothnessMap",null);
        SkinShaderGUI.SyncMaterial(m);
        Require(m.GetFloat("_UseSmoothnessMap")==0 && m.GetFloat("_Smoothness")==.42f, "map removal restores retained scalar");
    }

    private static void CheckCutout(Fixture f)
    {
        Material m=f.Material;
        m.SetTexture("_CoverageMap",f.Coverage);
        m.SetTexture("_BaseMap",f.BaseMap);
        m.SetFloat("_AlphaClip",1);
        m.SetFloat("_OutlineEnabled",1);
        SkinShaderGUI.SyncMaterial(m);
        CompileAll(m);
        var baseCutout = f.Render("HoGeometryBuffer");
        Require(MaxDelta(baseCutout[0].Left,Clear)>.03f,"default Skin retains Base Map A=1");
        Close(baseCutout[0].Right,Clear,"default Skin clips Base Map A=0");
        m.SetFloat("_AlphaSource",1);
        // All attachments use actual native pass outputs through a URP RendererList.
        foreach (var mode in new[] { "UniversalForwardOnly", "DepthOnly", "DepthNormalsOnly", "HoGeometryBuffer",
                     "HoObjectBuffer", "HoGeometrySurfaceUnified", "HoSurfaceSemantic", "HoCharacterCapture",
                     "SRPDefaultUnlit", "HoGeometryBufferOutlineNormalDepth" })
        {
            var result=f.Render(mode);
            Close(result[0].Left,Clear,mode+" clips zero R despite base A=1");
            Require(MaxDelta(result[0].Right,Clear)>.03f,mode+" retains R=1 despite base A=0");
        }
        // ShadowCaster has ColorMask 0. Read the actual private depth written by the same RendererList.
        f.Render("ShadowCaster");
        var shadow=f.ReadDepth();
        Require(Mathf.Abs(shadow.Left.r-shadow.Right.r)>.01f,"ShadowCaster clips only zero R in native depth");
        m.SetFloat("_AlphaClip",0);
        SkinShaderGUI.SyncMaterial(m);
        var opaque=f.Render("HoGeometrySurfaceUnified");
        Require(MaxDelta(opaque[0].Left,Clear)>.03f,"opaque ignores coverage R");
        m.SetFloat("_AlphaClip",1);
        m.SetTextureScale("_BaseMap",Vector2.zero);
        m.SetTextureOffset("_BaseMap",new Vector2(.75f,0));
        SkinShaderGUI.SyncMaterial(m);
        var sharedUV=f.Render("HoGeometryBuffer");
        Require(MaxDelta(sharedUV[0].Left,Clear)>.03f && MaxDelta(sharedUV[0].Right,Clear)>.03f,
            "coverage uses BaseMap ST");
        m.SetFloat("_AlphaClip",0);
        m.SetFloat("_OutlineEnabled",0);
        SkinShaderGUI.SyncMaterial(m);
    }

    private static void CheckEmissionAndSmoothness(Fixture f,bool skin)
    {
        Material m=f.Material;
        m.SetTexture("_BaseMap",f.BaseMap);
        m.SetColor("_BaseColor",new Color(.8f,.6f,.4f,1));
        // Collapse only base UV to right texel. Emission and smoothness must retain raw UV + own ST.
        m.SetTextureScale("_BaseMap",Vector2.zero);
        m.SetTextureOffset("_BaseMap",new Vector2(.75f,0));
        m.SetTexture("_EmissionMap",f.Emission);
        m.SetColor("_EmissionColor",new Color(.5f,1.2f,2,.4f));
        m.SetFloat("_EmissionMainStrength",.25f);
        m.SetFloat("_UseEmission",1);
        m.SetFloat("_MainLightStrength",0);
        m.SetTexture("_OcclusionMap",Texture2D.blackTexture); // Baked AO must not occlude emission.
        m.SetFloat("_OcclusionStrength",1);
        m.SetFloat(skin?"_EnvironmentDiffuseStrength":"_EnvironmentDiffuse",0);
        m.SetFloat(skin?"_EnvironmentReflectionStrength":"_EnvironmentReflection",0);
        if(skin)
        {
            m.SetFloat("_IndirectStrength",0);
            m.SetFloat("_DirectSpecularStrength",0);
            m.SetTexture("_SmoothnessMap",f.Smoothness);
            m.SetFloat("_SmoothnessMapScale",.6f);
            SkinShaderGUI.SyncMaterial(m);
        }
        else { m.SetFloat("_SpecularStrength",0); EyeShaderGUI.SyncMaterial(m); }
        CompileAll(m);
        Color left=ExpectedEmission(new Color(.8f,.4f,.2f,.25f));
        Color right=ExpectedEmission(new Color(.2f,.6f,1,.75f));
        var surface=f.Render("HoGeometrySurfaceUnified");
        Close(surface[5].Left,left,"surface emission left RGBA weight and dynamic albedo");
        Close(surface[5].Right,right,"surface emission right own raw UV");
        Close(surface[0].Left,new Color(.25f,.5f,.75f,1)*new Color(.8f,.6f,.4f,1).linear,"base color in native surface");
        if(skin)
        {
            Close(surface[2].Left.r,.88f,"smoothness map left scalar product");
            Close(surface[2].Right.r,.52f,"smoothness map right raw UV despite collapsed base UV");
            m.SetTextureScale("_SmoothnessMap",Vector2.zero);
            m.SetTextureOffset("_SmoothnessMap",new Vector2(.75f,0));
            surface=f.Render("HoGeometrySurfaceUnified");
            Close(surface[2].Left.r,.52f,"smoothness map own ST");
            m.SetFloat("_SmoothnessMapScale",0);
            surface=f.Render("HoGeometrySurfaceUnified");
            Close(surface[2].Right.r,1,"old zero map multiplier remains zero smoothness");
            m.SetTexture("_SmoothnessMap",null);
            SkinShaderGUI.SyncMaterial(m);
            surface=f.Render("HoGeometrySurfaceUnified");
            Close(surface[2].Left.r,.58f,"map removal restores .42 scalar");
        }
        var forward=f.Render("UniversalForwardOnly");
        Close(forward[0].Left,left,"forward emission unaffected by AO and zero lighting");
        Close(forward[0].Right,right,"forward matches numeric emission");
        var capture=f.Render("HoCharacterCapture");
        Close(capture[0].Left,left,"face capture contains emission");
        m.SetTextureScale("_EmissionMap",Vector2.zero);
        m.SetTextureOffset("_EmissionMap",new Vector2(.75f,0));
        surface=f.Render("HoGeometrySurfaceUnified");
        Close(surface[5].Left,right,"emission own ST");
        m.SetColor("_EmissionColor",new Color(.5f,1.2f,2,0));
        surface=f.Render("HoGeometrySurfaceUnified");
        Close(surface[5].Right,new Color(0,0,0,1),"zero source color alpha preserves zero Hiro eye emission");
        m.SetFloat("_UseEmission",0);
        surface=f.Render("HoGeometrySurfaceUnified");
        Close(surface[5].Left,new Color(0,0,0,1),"disabled emission retains writer validity");
    }

    private static Color ExpectedEmission(Color map)
    {
        Color c=map*new Color(.5f,1.2f,2,.4f);
        // Unity uploads the non-HDR BaseColor property in linear space; HDR EmissionColor stays linear.
        Color albedo=new Color(.25f,.5f,.75f,1)*new Color(.8f,.6f,.4f,1).linear;
        return new Color(c.r*c.a*Mathf.Lerp(1,albedo.r,.25f),c.g*c.a*Mathf.Lerp(1,albedo.g,.25f),
            c.b*c.a*Mathf.Lerp(1,albedo.b,.25f),1);
    }
    private static void CompileAll(Material material)
    {
        for(int i=0;i<material.passCount;i++)
        {
            // Ho correlated sampling is a D3D11 contract and excluded on D3D12.
            if(material.GetPassName(i)=="HO_SURFACE_CORRELATED_V1" && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)continue;
            ShaderUtil.CompilePass(material,i,true);
            Require(ShaderUtil.IsPassCompiled(material,i),material.GetPassName(i)+" compiled");
        }
        Require(!ShaderUtil.ShaderHasError(material.shader),material.shader.name+" no compile errors");
    }
    private static float MaxDelta(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b),Mathf.Abs(a.a-b.a));
    private static void Close(Color actual,Color expected,string name)=>Require(MaxDelta(actual,expected)<.012f,name+" expected="+expected+" actual="+actual);
    private static void Close(float actual,float expected,string name)=>Require(Mathf.Abs(actual-expected)<.006f,name+" expected="+expected+" actual="+actual);
    private static void Require(bool value,string name){checks++;if(!value)throw new InvalidOperationException(name);}
    private readonly struct Pixels
    {
        public readonly Color Left,Right;
        public Pixels(Color left,Color right){Left=left;Right=right;}
    }
    [StructLayout(LayoutKind.Sequential)] private struct Part
    {
        public uint partId,nameHash,tags,canonicalPartId;
        public float thickness,curvature,transmittance,roughness,metallic,reflectance,planarReflectionStrength;
        public uint materialClass;
        public Vector4 displayColor;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Group{public uint rowBase,slotCount,tags,reserved;}
    private sealed class Fixture:IDisposable
    {
        public readonly Material Material;
        public readonly Texture2D BaseMap,Coverage,Smoothness,Emission;
        private readonly Camera camera;
        private readonly Mesh mesh;
        private readonly GameObject quad;
        private readonly UniversalRendererData data;
        private readonly UniversalRenderPipelineAsset pipeline;
        private readonly SkinBufferValidationFeature feature;
        private readonly RenderPipelineAsset priorDefault=GraphicsSettings.defaultRenderPipeline,priorQuality=QualitySettings.renderPipeline;
        private readonly List<RenderTexture> targets=new List<RenderTexture>();
        private readonly RenderTexture depth,destination;
        private readonly GraphicsBuffer parts,groups;
        private readonly Texture2D readback;
        public Fixture(string name)
        {
            Shader shader=Shader.Find(name);Require(shader!=null && shader.isSupported,name+" available");
            Material=new Material(shader);Material.SetFloat("_Cull",0);
            BaseMap=Map(new Color(.25f,.5f,.75f,1),new Color(.25f,.5f,.75f,0));
            Coverage=Map(new Color(0,1,1,1),new Color(1,0,0,0));
            Smoothness=Map(new Color(.2f,0,0,1),new Color(.8f,0,0,1));
            Emission=Map(new Color(.8f,.4f,.2f,.25f),new Color(.2f,.6f,1,.75f));
            mesh=new Mesh{vertices=new[]{new Vector3(-1,-1),new Vector3(-1,1),new Vector3(1,1),new Vector3(1,-1)},
                normals=new[]{Vector3.back,Vector3.back,Vector3.back,Vector3.back},
                tangents=new[]{new Vector4(1,0,0,1),new Vector4(1,0,0,1),new Vector4(1,0,0,1),new Vector4(1,0,0,1)},
                uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},triangles=new[]{0,1,2,0,2,3,2,1,0,3,2,0}};
            quad=new GameObject("Skin migration surface");quad.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=quad.AddComponent<MeshRenderer>();renderer.sharedMaterial=Material;renderer.SetShaderUserValue(0x101);
            camera=new GameObject("Skin migration camera").AddComponent<Camera>();camera.enabled=false;
            camera.transform.position=new Vector3(0,0,-3);camera.orthographic=true;camera.orthographicSize=.95f;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Clear;camera.allowHDR=true;camera.allowMSAA=false;
            RenderSettings.fog=false;
            data=ScriptableObject.CreateInstance<UniversalRendererData>();data.renderingMode=RenderingMode.Forward;
            feature=ScriptableObject.CreateInstance<SkinBufferValidationFeature>();data.rendererFeatures.Add(feature);
            pipeline=UniversalRenderPipelineAsset.Create(data);
            GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
            destination=Target(GraphicsFormat.R32G32B32A32_SFloat,GraphicsFormat.D32_SFloat);
            depth=Target(GraphicsFormat.None,GraphicsFormat.D32_SFloat);
            readback=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);
            parts=new GraphicsBuffer(GraphicsBuffer.Target.Structured,2,64);
            parts.SetData(new[]{new Part(),new Part{tags=2}});
            groups=new GraphicsBuffer(GraphicsBuffer.Target.Structured,2,16);
            groups.SetData(new[]{new Group(),new Group{slotCount=2}});
            Shader.SetGlobalBuffer("_HoObjectBufferEntries",parts);Shader.SetGlobalBuffer("_HoObjectBufferGroups",groups);
            Shader.SetGlobalFloat("_HoObjectBufferPartCount",2);Shader.SetGlobalFloat("_HoCharacterCaptureMode",1);
            Shader.DisableKeyword("_HO_OBJECT_BUFFER_MSAA");Shader.DisableKeyword("_HO_OBJECT_BUFFER_SELECTION");
        }
        private static Texture2D Map(Color left,Color right)
        {
            var t=new Texture2D(2,1,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            t.SetPixels(new[]{left,right});t.Apply(false);return t;
        }
        private RenderTexture Target(GraphicsFormat color,GraphicsFormat depthFormat=GraphicsFormat.None)
        {
            var t=new RenderTexture(new RenderTextureDescriptor(Size,Size,color,depthFormat));
            Require(t.Create(),"create "+color);targets.Add(t);return t;
        }
        public Pixels[] Render(string mode)
        {
            int count=mode=="HoGeometrySurfaceUnified"?7:mode=="HoSurfaceSemantic"?5:mode=="HoObjectBuffer"?3:
                mode=="HoCharacterCapture" || mode=="HoGeometryBufferOutlineNormalDepth"?2:1;
            var output=new RenderTexture[count];for(int i=0;i<count;i++)output[i]=Target(GraphicsFormat.R32G32B32A32_SFloat);
            using(var capture=new SkinBufferValidationFeature.CapturePass(mode,depth,output))
            {
                feature.Capture=capture;
                try{RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=destination});}
                finally{feature.Capture=null;}
            }
            var result=new Pixels[count];for(int i=0;i<count;i++)result[i]=Read(output[i]);return result;
        }
        private Pixels Read(RenderTexture t)
        {
            var old=RenderTexture.active;
            try{RenderTexture.active=t;readback.ReadPixels(new Rect(0,0,Size,Size),0,0,false);
                return new Pixels(readback.GetPixel(Size/4,Size/2),readback.GetPixel(Size*3/4,Size/2));}
            finally{RenderTexture.active=old;}
        }
        public Pixels ReadDepth()
        {
            var shader=Shader.Find("Hidden/HoShader/SkinMigrationDepthProbe");
            Require(shader!=null,"depth probe shader installed");
            var material=new Material(shader);
            var output=Target(GraphicsFormat.R32G32B32A32_SFloat);
            var commands=new CommandBuffer{name="Probe native Skin shadow depth"};
            try
            {
                commands.SetGlobalTexture("_HoSkinDepthProbeTexture",depth);
                commands.SetRenderTarget(output);
                commands.SetViewport(new Rect(0,0,Size,Size));
                commands.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3);
                Graphics.ExecuteCommandBuffer(commands);
                return Read(output);
            }
            finally{commands.Dispose();Object.DestroyImmediate(material);}
        }
        public void Dispose()
        {
            Shader.SetGlobalFloat("_HoObjectBufferPartCount",0);
            GraphicsSettings.defaultRenderPipeline=priorDefault;QualitySettings.renderPipeline=priorQuality;
            parts.Dispose();groups.Dispose();
            foreach(var t in targets)Object.DestroyImmediate(t);
            Object.DestroyImmediate(readback);Object.DestroyImmediate(BaseMap);Object.DestroyImmediate(Coverage);
            Object.DestroyImmediate(Smoothness);Object.DestroyImmediate(Emission);Object.DestroyImmediate(quad);Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(camera.gameObject);Object.DestroyImmediate(Material);Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(feature);Object.DestroyImmediate(data);
        }
    }
}
