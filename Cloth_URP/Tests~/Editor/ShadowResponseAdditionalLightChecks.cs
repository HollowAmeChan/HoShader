using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ClothURP.Editor;
using HoShader.HairURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Run only in the disposable host. Tests actual URP point-light pixels, with the
// directional light and GI disabled, rather than calling a lighting helper.
public static class ShadowResponseAdditionalLightChecks
{
    [Serializable] sealed class Sample
    {
        public string family, renderingMode;
        public Color weightsBlack, weightsWhite, nativePointBlack, nativePointWhite;
        public Color nativeMainBlack, nativeMainWhite;
    }
    [Serializable] sealed class Report
    {
        public bool passed;
        public string unity, device;
        public int assertions;
        public Sample[] samples;
    }

    static int checks;
    static readonly List<Object> Owned = new();

    public static void Run()
    {
        Check(Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase),"private host only");
        Check(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null,"GPU required");
        checks=2;
        PlayerSettings.colorSpace=ColorSpace.Linear;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        bool previousAsync=ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation=false;
        var previousDefault=GraphicsSettings.defaultRenderPipeline;
        var previousQuality=QualitySettings.renderPipeline;
        var samples=new List<Sample>();
        try
        {
            RenderSettings.fog=false;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=Color.black;
            RenderSettings.ambientIntensity=0;
            RenderSettings.reflectionIntensity=0;
            Shader.SetGlobalFloat("_HoAOAvailable",0);
            Shader.SetGlobalFloat("_HoCSActive",0);
            Shader.SetGlobalFloat("_HoRTShadowAvailable",0);

            var camera=Own(new GameObject("Additional-only camera")).AddComponent<Camera>();
            camera.transform.position=new Vector3(0,0,-4);
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;
            camera.orthographic=true;
            camera.orthographicSize=1.25f;
            camera.allowHDR=true;
            var target=Own(new RenderTexture(65,65,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear));
            target.Create();
            var readback=Own(new Texture2D(1,1,TextureFormat.RGBAFloat,false,true));
            var mesh=Own(new Mesh
            {
                vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)},
                normals=Enumerable.Repeat(Vector3.back,4).ToArray(),
                tangents=Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray(),
                uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right},
                triangles=new[]{0,1,2,0,2,3}
            });
            var subject=Own(new GameObject("Additional-only cloth or hair"));
            subject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var meshRenderer=subject.AddComponent<MeshRenderer>();
            meshRenderer.shadowCastingMode=ShadowCastingMode.Off;
            var point=Own(new GameObject("Only contributing point light")).AddComponent<Light>();
            point.type=LightType.Point;point.transform.position=new Vector3(0,0,-2);
            point.color=Color.white;point.intensity=4;point.range=10;point.shadows=LightShadows.None;
            var main=Own(new GameObject("Disabled directional witness")).AddComponent<Light>();
            main.type=LightType.Directional;main.color=Color.white;main.intensity=1;main.transform.rotation=Quaternion.identity;
            main.enabled=false;RenderSettings.sun=main;

            var weightsBlack=Solid(Color.clear,"HoShadowResponse.Weights");
            var weightsWhite=Solid(Color.white,"HoShadowResponse.Weights");
            var nativeBlack=Solid(Color.clear,"Native Color Black");
            var nativeWhite=Solid(Color.white,"Native Color White");

            foreach(var mode in new[]{RenderingMode.Forward,RenderingMode.ForwardPlus})
            {
                var renderer=Own(ScriptableObject.CreateInstance<UniversalRendererData>());
                renderer.renderingMode=mode;
                var pipeline=Own(UniversalRenderPipelineAsset.Create(renderer));
                using(var serialized=new SerializedObject(pipeline))
                {
                    serialized.FindProperty("m_AdditionalLightsRenderingMode").enumValueIndex=(int)LightRenderingMode.PerPixel;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                pipeline.maxAdditionalLightsCount=8;
                GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
                foreach(string family in new[]{"Cloth","Hair"})
                {
                    Shader shader=Shader.Find("Ho/"+family+"/URP/"+family);
                    Check(shader!=null,family+" shader exists");
                    var material=Own(new Material(shader));meshRenderer.sharedMaterial=material;
                    void Set(string property,float value){if(material.HasProperty(property))material.SetFloat(property,value);}
                    void Sync(){if(family=="Cloth")ClothMaterialUtility.SyncMaterial(material);else HairMaterialUtility.SyncSurfaceMode(material);}
                    material.SetColor("_BaseColor",new Color(.8f,.6f,.4f,1));
                    foreach(string property in new[]{"_MainLightStrength","_UseEnvironmentLighting","_EnvironmentStrength","_EnvironmentDiffuseStrength","_EnvironmentReflectionStrength","_EnvironmentReflections","_UseSpecular","_SpecularStrength","_PrimaryHighlightStrength","_SecondaryHighlightStrength","_UseMatCap","_MatCapStrength","_UseBacklight","_UseRim","_RimStrength","_HoRimStrength","_UseLightRim","_LightRimStrength","_UseEmission","_OutlineEnabled","_OutlineWidth","_UseAODarkening","_AODarkStrength","_AOInput","_AOSource","_UseHoShadowCast","_Cull"})Set(property,0);
                    Set("_AdditionalLightIntensity",1);Set("_AdditionalLightStrength",1);
                    Set("_ShadowRampStrength",1);Set("_ShadowResponseEnabled",1);
                    material.SetVector("_ShadowResponseAOParams",Vector4.zero);
                    if(material.HasProperty("_ShadowTint"))material.SetColor("_ShadowTint",new Color(.1f,.15f,.2f,1));

                    Color Capture(Texture2D ramp,int expectedMode)
                    {
                        material.SetTexture("_ShadowRamp",ramp);Sync();
                        Check(material.GetFloat("_ShadowResponseMode")==expectedMode,family+" encoding " + expectedMode);
                        RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
                        var previous=RenderTexture.active;RenderTexture.active=target;
                        try{readback.ReadPixels(new Rect(32,32,1,1),0,0);readback.Apply();return readback.GetPixel(0,0);}
                        finally{RenderTexture.active=previous;}
                    }

                    main.enabled=false;point.enabled=true;Set("_MainLightStrength",0);
                    var result=new Sample{family=family,renderingMode=mode.ToString()};
                    result.weightsBlack=Capture(weightsBlack,1);
                    result.weightsWhite=Capture(weightsWhite,1);
                    Check(result.weightsBlack.r>.01f&&result.weightsWhite.r>.01f,family+" point-only weights have actual light "+result.weightsBlack+" / "+result.weightsWhite);
                    Check(Difference(result.weightsBlack,result.weightsWhite)<.002f,family+" weights never color additional diffuse "+mode+" "+result.weightsBlack+" / "+result.weightsWhite);
                    result.nativePointBlack=Capture(nativeBlack,0);
                    result.nativePointWhite=Capture(nativeWhite,0);
                    if(family=="Cloth")
                        Check(result.nativePointBlack.r<result.nativePointWhite.r*.2f,family+" original native color ramp still affects additional diffuse");
                    else
                        Check(Difference(result.nativePointBlack,result.nativePointWhite)<.002f,family+" original native additional Lambert is ramp independent");
                    Check(Difference(result.weightsWhite,result.nativePointWhite)<.002f,family+" imported additional diffuse equals ordinary Lambert baseline");

                    // Hair's native ramp was always a main-light control. Preserve
                    // that control without inventing an additional-light effect.
                    point.enabled=false;main.enabled=true;Set("_MainLightStrength",1);
                    result.nativeMainBlack=Capture(nativeBlack,0);
                    result.nativeMainWhite=Capture(nativeWhite,0);
                    Check(result.nativeMainWhite.r>.01f&&result.nativeMainBlack.r<result.nativeMainWhite.r*.2f,family+" original native main ramp still works");
                    Check(!ShaderUtil.GetShaderMessages(shader).Any(message=>message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error),family+" no compiled shader errors");
                    samples.Add(result);
                }
            }
            var report=new Report{passed=true,unity=Application.unityVersion,device=SystemInfo.graphicsDeviceType.ToString(),assertions=checks,samples=samples.ToArray()};
            string path=Environment.GetEnvironmentVariable("HO_SHADOW_ADDITIONAL_REPORT");
            if(string.IsNullOrEmpty(path))path="D:/Temp/ho-shadow-response-additional-light-20261126.json";
            using(var writer=new StreamWriter(new FileStream(path,FileMode.CreateNew)))writer.WriteLine(JsonUtility.ToJson(report,true));
            Debug.Log("SHADOW_RESPONSE_ADDITIONAL_OK "+JsonUtility.ToJson(report));
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline=previousDefault;QualitySettings.renderPipeline=previousQuality;
            ShaderUtil.allowAsyncCompilation=previousAsync;
            foreach(var value in Owned.AsEnumerable().Reverse())if(value)Object.DestroyImmediate(value);
            Owned.Clear();
        }
    }

    static Texture2D Solid(Color value,string name)
    {
        var texture=Own(new Texture2D(16,1,TextureFormat.RGBAHalf,false,true){name=name,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp});
        texture.SetPixels(Enumerable.Repeat(value,16).ToArray());texture.Apply();return texture;
    }
    static T Own<T>(T value)where T:Object{Owned.Add(value);return value;}
    static float Difference(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
    static void Check(bool value,string message){++checks;if(!value)throw new InvalidOperationException("Shadow additional light: "+message);}
}
