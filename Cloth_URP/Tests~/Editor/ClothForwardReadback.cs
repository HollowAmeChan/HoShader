using System;
using System.Linq;
using HoShader.ClothURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class ClothForwardReadback
{
    public static void Run()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var data = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(data);
        GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
        var shader = Shader.Find("Ho/Cloth/URP/Cloth");
        var material = new Material(shader);
        material.SetFloat("_Cull",0); material.SetFloat("_UseEnvironmentLighting",0); material.SetFloat("_ShadowRampStrength",0);
        material.SetColor("_BaseColor",Color.black); material.SetFloat("_Smoothness",.4f);
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1,-1),new Vector3(-1,1),new Vector3(1,1),new Vector3(1,-1) },
            normals = Enumerable.Repeat(Vector3.back,4).ToArray(),
            tangents = Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray(),
            uv = new[] { Vector2.zero,Vector2.up,Vector2.one,Vector2.right }, triangles = new[] {0,1,2,0,2,3}
        };
        var obj = new GameObject("Cloth forward fixture");
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
        var camera = new GameObject("Cloth forward camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0,0,-4); camera.orthographic = true; camera.orthographicSize = 1.25f;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black; camera.allowHDR = true;
        var light = new GameObject("Cloth real directional").AddComponent<Light>();
        light.type = LightType.Directional; light.intensity = 1;
        light.transform.rotation = Quaternion.LookRotation(-(Quaternion.AngleAxis(25,Vector3.up)*Vector3.back));
        RenderSettings.sun = light;
        var target = new RenderTexture(65,65,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear); target.Create();
        Color Sample()
        {
            ClothShaderGUI.SyncMaterial(material);
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest { destination=target });
            var read = AsyncGPUReadback.Request(target); read.WaitForCompletion(); Require(!read.hasError,"forward readback");
            Color color=read.GetData<Color>()[32*65+32];
            Require(float.IsFinite(color.r)&&float.IsFinite(color.g)&&float.IsFinite(color.b),"finite color "+color); return color;
        }
        var coverage = new Texture2D(1,1,TextureFormat.RGBAFloat,false,true); coverage.SetPixel(0,0,new Color(1,1,1,.5f)); coverage.Apply();
        var cube = new Cubemap(16, TextureFormat.RGBAHalf, true);
        var cubePixels = Enumerable.Repeat(new Color(0.6f, 0.3f, 0.125f, 1), 16 * 16).ToArray();
        for (int face = 0; face < 6; face++)
            cube.SetPixels(cubePixels, (CubemapFace)face);
        cube.Apply(true);
        var oldPlanarTexture = Shader.GetGlobalTexture("_LILPBRPlanarReflectionTexture");
        var oldPlanarParams = Shader.GetGlobalVector("_LILPBRPlanarReflectionParams");
        var oldReflectionMode = RenderSettings.defaultReflectionMode;
        var oldReflectionIntensity = RenderSettings.reflectionIntensity;
        var oldReflectionTexture = RenderSettings.customReflectionTexture;
        try
        {
            material.SetFloat("_UseSpecular",0); Color off = Sample();
            Require(off.maxColorComponent<.001f,"unlit black control "+off);
            material.SetFloat("_UseSpecular",1); Color ggx = Sample(); Require(ggx.r>.001f,"real-light GGX "+ggx);
            material.SetFloat("_ApplySpecular",0); material.SetFloat("_UseSilk",1); Color silkU=Sample();
            mesh.tangents=Enumerable.Repeat(new Vector4(0,1,0,-1),4).ToArray(); Color silkV=Sample();
            Require(silkU.r>0 && silkV.r>0 && Mathf.Abs(silkU.r-silkV.r)>.00001f,"silk follows mesh frame "+silkU+" / "+silkV);
            mesh.tangents=Enumerable.Repeat(Vector4.zero,4).ToArray(); Color invalid=Sample(); Require(invalid.r<.00001f,"degenerate silk frame neutral "+invalid);
            material.SetFloat("_ApplySpecular",1); Color fallback=Sample(); Near(fallback.r,ggx.r,.001f,"GGX survives invalid silk frame");
            mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray();
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 1;
            material.SetFloat("_UseSpecular", 0);
            material.SetFloat("_UseEnvironmentLighting", 1);
            material.SetFloat("_EnvironmentDiffuseStrength", 0);
            material.SetFloat("_ProbeReflections", 0);
            Color probeOff = Sample();
            NearRgb(probeOff, Color.black, .001f, "probe toggle disables the custom cubemap");
            material.SetFloat("_ProbeReflections", 1);
            Color iblNoDirect = Sample();
            Require(iblNoDirect.r > .01f && iblNoDirect.r > iblNoDirect.g && iblNoDirect.g > iblNoDirect.b,
                "custom cubemap contributes with direct highlights off " + iblNoDirect);
            material.SetFloat("_SpecularStrength", 0);
            material.SetFloat("_UseSpecular", 1);
            Color iblZeroDirect = Sample();
            NearRgb(iblZeroDirect, iblNoDirect, .001f, "direct strength cannot gate cubemap reflection");

            Require(!material.HasProperty("_UsePlanarReflection") && !material.HasProperty("_PlanarReflectionStrength") &&
                !material.HasProperty("_PlanarReflectionMinSmoothness") && !material.HasProperty("_PlanarReflectionTint"),
                "legacy planar controls are absent");
            var legacyBlock = new MaterialPropertyBlock();
            legacyBlock.SetFloat("_UsePlanarReflection", 1);
            legacyBlock.SetFloat("_PlanarReflectionStrength", 1);
            renderer.SetPropertyBlock(legacyBlock);
            Shader.SetGlobalTexture("_LILPBRPlanarReflectionTexture", Texture2D.whiteTexture);
            Shader.SetGlobalVector("_LILPBRPlanarReflectionParams", new Vector4(1, 1, 1, 0));
            NearRgb(Sample(), iblZeroDirect, .001f, "legacy globals and MPB do not add to the cubemap");
            material.SetFloat("_ProbeReflections", 0);
            NearRgb(Sample(), probeOff, .001f, "legacy globals and MPB cannot light Cloth");
            renderer.SetPropertyBlock(null);
            Shader.SetGlobalTexture("_LILPBRPlanarReflectionTexture", oldPlanarTexture);
            Shader.SetGlobalVector("_LILPBRPlanarReflectionParams", oldPlanarParams);
            material.SetFloat("_UseEnvironmentLighting",0); material.SetFloat("_UseSpecular",0);
            material.SetFloat("_UseEmission",1); material.SetColor("_EmissionColor",Color.red); material.SetColor("_BaseColor",new Color(0,0,0,.5f));
            material.SetTexture("_BaseMap",coverage); material.SetFloat("_SurfaceMode",2); camera.backgroundColor=Color.blue;
            Color alpha=Sample(); Near(alpha.r,.25f,.008f,"transparent emission alpha once"); Near(alpha.b,.75f,.008f,"transparent background coverage");
            material.SetFloat("_SurfaceMode",1); material.SetFloat("_Cutoff",.5f); Color cutout=Sample();
            Near(cutout.r,0,.002f,"cutout rejects below threshold"); Near(cutout.b,1,.002f,"cutout reveals background");
            material.SetFloat("_SurfaceMode",0); Color opaque=Sample(); Near(opaque.r,1,.002f,"opaque ignores alpha coverage");
            Require(!ShaderUtil.ShaderHasError(shader),"shader messages");
            Debug.Log("CLOTH_FORWARD_GPU_OK "+SystemInfo.graphicsDeviceType+" ggx="+ggx+" silk="+silkU+"/"+silkV+" cubemap="+iblNoDirect+" alpha="+alpha);
        }
        finally
        {
            Shader.SetGlobalTexture("_LILPBRPlanarReflectionTexture", oldPlanarTexture);
            Shader.SetGlobalVector("_LILPBRPlanarReflectionParams", oldPlanarParams);
            RenderSettings.defaultReflectionMode = oldReflectionMode;
            RenderSettings.customReflectionTexture = oldReflectionTexture;
            RenderSettings.reflectionIntensity = oldReflectionIntensity;
            foreach(Object value in new Object[] { coverage,cube,target,light.gameObject,camera.gameObject,obj,mesh,material,pipeline,data }) Object.DestroyImmediate(value);
        }
    }
    private static void NearRgb(Color actual, Color expected, float tolerance, string name)
    {
        Near(actual.r, expected.r, tolerance, name + " R");
        Near(actual.g, expected.g, tolerance, name + " G");
        Near(actual.b, expected.b, tolerance, name + " B");
    }

    private static void Near(float a,float b,float tolerance,string name) => Require(Mathf.Abs(a-b)<tolerance,name+" actual="+a+" expected="+b);
    private static void Require(bool condition,string message) { if(!condition) throw new InvalidOperationException("Cloth forward: "+message); }
}
