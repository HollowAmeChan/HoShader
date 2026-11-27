using System;using System.Collections.Generic;using System.IO;using UnityEditor;using UnityEditor.SceneManagement;using UnityEngine;using UnityEngine.Rendering;using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
// Real receiver-atlas regression in an isolated host; no product menu or migration tool.
public static class CastScopeChecks {
 const uint Receiver=0x0101u;const int ImageSize=32,AtlasSize=8,TileOrigin=6,TileSize=2;const float Tolerance=.006f;
 static int assertions;
 [Serializable] sealed class Sample {public string renderer,name;public Color rgba;}
 [Serializable] sealed class Report {public bool passed;public int assertions;public string error;public List<Sample> samples=new();}
 static void Require(bool ok,string message){assertions++;if(!ok)throw new Exception(message);}
 static void Same(float a,float b,string message)=>Require(Mathf.Abs(a-b)<Tolerance,message+" got "+a+" expected "+b);
 static void F(Material material,string name,float value){if(material.HasProperty(name))material.SetFloat(name,value);}
 public static void Run(){
  Require(Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/"),"private host");
  string output=Environment.GetEnvironmentVariable("HO_CAST_SCOPE_REPORT");Require(!string.IsNullOrEmpty(output)&&Path.IsPathRooted(output)&&!File.Exists(output),"fresh absolute report");
  var report=new Report();bool oldAsync=ShaderUtil.allowAsyncCompilation;
  try {ShaderUtil.allowAsyncCompilation=false;EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   foreach(string name in new[]{"Ho/Cloth/URP/Cloth","Ho/Environment/URP/Lit","Ho/Skin/URP/Stylized","Ho/Skin/URP/Eye"})foreach(var mode in new[]{RenderingMode.Forward,RenderingMode.ForwardPlus}){
    var shader=Shader.Find(name);Require(shader,"shader installed "+name);using var f=new Fixture(shader,mode,report);var m=f.Material;
    foreach(string n in new[]{"_UseEnvironmentLighting","_UseSpecular","_SpecularHighlights","_UseRim","_UseBacklight","_SpecularStrength","_ShadowAOInfluence","_ShadowBorderRange"})F(m,n,0);
    foreach(string n in new[]{"_UseShadow","_ShadowMode","_ShadowStrength","_ReceiveShadows","_ReceiveCastShadows","_ShadowReceive","_HoRPShadowMode"})F(m,n,1);
    m.SetColor("_ShadowColor",Color.black);m.SetColor("_Shadow2ndColor",Color.clear);m.SetColor("_Shadow3rdColor",Color.clear);m.SetColor("_ShadowBorderColor",Color.black);
    float lit=f.Draw(name+" main baseline");Require(lit>.2f,"positive main light "+name);
    PublishCharacterAtlas(f.Atlas);float main=f.Draw(name+" Main receives character atlas");Require(main<lit*.1f,"Main consumes main Ho data "+name);
    F(m,"_UseShadow",0);Same(f.Draw(name+" shadow disabled"),lit,"shadow master neutral "+name);F(m,"_UseShadow",1);
    Shader.SetGlobalFloat("_HoCSActive",0);F(m,"_MainLightStrength",0);if(RenderSettings.sun)RenderSettings.sun.enabled=false;f.Additional.enabled=true;
    float additional=f.Draw(name+" additional baseline");Require(additional>.03f,"additional light positive "+name);
    PublishSpotAtlas(f.ShadowCastAtlas);Same(f.Draw(name+" Main ignores additional Ho source"),additional,"Main additional scope "+name);
    F(m,"_HoRPShadowMode",2);Require(f.Draw(name+" Full receives matched source")<additional*.1f,"Full replaces matched native visibility "+name);
    string strength=m.HasProperty("_AdditionalLightShadowStrength")?"_AdditionalLightShadowStrength":"_ReceiveShadows";
    F(m,strength,.5f);Same(f.Draw(name+" Full half strength"),additional*.5f,"global reception applied once "+name);F(m,strength,1);
    PublishSpotMap(1);Same(f.Draw(name+" unmatched source"),additional,"unmatched retains native "+name);
    Require(!ShaderUtil.ShaderHasError(shader),"receiver variants compile "+name);
   }report.passed=true;
  }catch(Exception error){report.error=error.ToString();throw;}finally{ShaderUtil.allowAsyncCompilation=oldAsync;report.assertions=assertions;File.WriteAllText(output,JsonUtility.ToJson(report,true));}
 }
    private static Matrix4x4 WorldToSlice()
    {
        return Matrix4x4.TRS(new Vector3(0.5f, 0.5f, 0.5f), Quaternion.identity, Vector3.one * 0.25f);
    }
    private static Vector4 PackedTile(float extra)
    {
        return new Vector4((float)TileOrigin / AtlasSize, (float)TileOrigin / AtlasSize,
            (float)TileSize / AtlasSize, extra);
    }
    private static void PublishCharacterAtlas(Texture2D atlas)
    {
        // Group and part 1 select published slice 0. All other table rows stay unassigned.
        SetVectorRow("_HoCSGroupSlices", 64, 0, new Vector4(0f, 1f, 0f, 0f));
        SetVectorRow("_HoCSPartMasks", 16 * 64, 0, new Vector4(0f, 1f, 0f, 0f));
        SetMatrixRow("_HoCSWorldToShadow", 16, WorldToSlice());
        SetMatrixRow("_HoCSWorldToBounds", 16, Matrix4x4.identity);
        SetVectorRow("_HoCSTileRects", 16, 0, new Vector4(0f, 0f, 1f, 1f));
        SetVectorRow("_HoCSParameters", 16, 0, new Vector4(0f, 1f, 1f, 0.125f));
        SetVectorRow("_HoCSDepthParameters", 16, 0, Vector4.one);
        Shader.SetGlobalVector("_HoCSAtlasSize", new Vector4(1f / AtlasSize, 1f / AtlasSize, AtlasSize, AtlasSize));
        Shader.SetGlobalVector("_HoCSPcssParams", Vector4.zero);
        Shader.SetGlobalVector("_HoCSPcssParams2", new Vector4(0f, 0f, 1f, 0f));
        Shader.SetGlobalTexture("_HoCSAtlas", atlas);
        Shader.SetGlobalInt("_HoCSCount", 1);
        Shader.SetGlobalFloat("_HoCSActive", 1f);
    }
    private static void PublishSpotAtlas(Texture2D atlas)
    {
        Matrix4x4 worldToSlice = WorldToSlice();
        for (int row = 0; row < 4; row++)
            SetVectorRow("_HoShadowCastWorldToShadowRow" + row, 128, 0, worldToSlice.GetRow(row));
        SetVectorRow("_HoShadowCastLightData0", 48, 0, new Vector4(1f, 0f, 1f, 1f));
        SetVectorRow("_HoShadowCastLightData1", 48, 0, new Vector4(0f, 0f, -2f, 8f));
        SetVectorRow("_HoShadowCastLightData2", 48, 0, new Vector4(0f, 0f, 1f, 0f));
        SetVectorRow("_HoShadowCastLightAttenuation", 48, 0, new Vector4(0f, 1f, 0f, 1f));
        SetVectorRow("_HoShadowCastLightColor", 48, 0, Vector4.zero);
        SetVectorRow("_HoShadowCastSliceData", 128, 0, PackedTile(0f));
        PublishSpotMap(0);
        Shader.SetGlobalVector("_HoShadowCastAtlasSize", new Vector4(AtlasSize, AtlasSize, 1f / AtlasSize, 1f / AtlasSize));
        Shader.SetGlobalVector("_HoShadowCastPcssParams", Vector4.zero);
        Shader.SetGlobalVector("_HoShadowCastPcssParams2", Vector4.zero);
        Shader.SetGlobalTexture("_HoShadowCastAtlas", atlas);
        Shader.SetGlobalInt("_HoShadowCastLightCount", 1);
        Shader.SetGlobalInt("_HoShadowCastSliceCount", 1);
        Shader.SetGlobalFloat("_HoShadowCastActive", 1f);
    }
    private static void PublishSpotMap(int index)
    {
        SetVectorRow("_HoShadowCastAdditionalLightMap", 256, index, new Vector4(1f, 0f, 0f, 0f));
    }
    private static void SetVectorRow(string property, int count, int index, Vector4 value)
    {
        var values = new Vector4[count];
        values[index] = value;
        Shader.SetGlobalVectorArray(property, values);
    }
    private static void SetMatrixRow(string property, int count, Matrix4x4 value)
    {
        var values = new Matrix4x4[count];
        values[0] = value;
        Shader.SetGlobalMatrixArray(property, values);
    }
    private sealed class Fixture : IDisposable
    {
        public readonly Material Material;
        public readonly MeshRenderer Renderer;
        public readonly Light Additional;
        public readonly Texture2D Atlas;
        public readonly Texture2D ShadowCastAtlas;

        private readonly List<Object> owned = new();
        private readonly RenderPipelineAsset previousDefault = GraphicsSettings.defaultRenderPipeline;
        private readonly RenderPipelineAsset previousQuality = QualitySettings.renderPipeline;
        private readonly RenderingMode mode;
        private readonly Report report;
        private readonly Camera camera;
        private readonly RenderTexture target;
        private readonly Texture2D readback;

        public Fixture(Shader shader, RenderingMode mode, Report report)
        {
            this.mode = mode;
            this.report = report;
            var renderer = Own(ScriptableObject.CreateInstance<UniversalRendererData>());
            renderer.renderingMode = mode;
            var pipeline = Own(UniversalRenderPipelineAsset.Create(renderer));
            using var pipelineProperties = new SerializedObject(pipeline);
            pipelineProperties.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            pipelineProperties.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            RenderSettings.fog = false;

            Material = Own(new Material(shader));

            Material.SetFloat("_IndirectStrength", 0f);
            Material.SetColor("_ShadowTint", Color.black);
            Material.SetFloat("_Cull", (float)CullMode.Off);
            Renderer = Own(GameObject.CreatePrimitive(PrimitiveType.Quad)).GetComponent<MeshRenderer>();
            Renderer.sharedMaterial = Material;
            Renderer.SetShaderUserValue(Receiver);

            var sun = Own(new GameObject("Shadow Fixture Sun")).AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.None;
            sun.intensity = 1f;
            RenderSettings.sun = sun;

            Additional = Own(new GameObject("Shadow Fixture Spot")).AddComponent<Light>();
            Additional.type = LightType.Spot;
            Additional.transform.position = new Vector3(0f, 0f, -2f);
            Additional.spotAngle = 90f;
            Additional.range = 8f;
            Additional.intensity = 2f;
            Additional.shadows = LightShadows.None;
            Additional.enabled = false;

            camera = Own(new GameObject("Shadow Fixture Camera")).AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -4f);
            camera.orthographic = true;
            camera.orthographicSize = 0.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = true;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            target = Own(new RenderTexture(ImageSize, ImageSize, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear));
            Require(target.Create(), "Could not allocate the linear HDR target.");
            readback = Own(new Texture2D(ImageSize, ImageSize, TextureFormat.RGBAFloat, false, true));
            float blockerDepth = SystemInfo.usesReversedZBuffer ? 0.75f : 0.25f;
            var atlasDepth = new float[AtlasSize * AtlasSize];
            Array.Fill(atlasDepth, blockerDepth);
            Atlas = CreateDepthAtlas(atlasDepth);

            // Only the nonzero-offset tile contains a blocker. The slice-local center is outside
            // its packed rectangle, and treating local UV as atlas UV samples a lit neighbor.
            Array.Fill(atlasDepth, 1f - blockerDepth);
            for (int y = TileOrigin; y < TileOrigin + TileSize; y++)
            for (int x = TileOrigin; x < TileOrigin + TileSize; x++)
                atlasDepth[y * AtlasSize + x] = blockerDepth;
            ShadowCastAtlas = CreateDepthAtlas(atlasDepth);
        }

        private Texture2D CreateDepthAtlas(float[] depth)
        {
            var texture = Own(new Texture2D(AtlasSize, AtlasSize, TextureFormat.RFloat, false, true));
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixelData(depth, 0);
            texture.Apply(false);
            return texture;
        }



        public float Draw(string name)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "The camera render request must be supported.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0f, 0f, ImageSize, ImageSize), 0, 0, false);
                Color pixel = readback.GetPixel(ImageSize / 2, ImageSize / 2);
                Require(Mathf.Abs(pixel.a - 1f) <= Tolerance, "The Skin quad must cover the probe pixel: " + name);
                report.samples.Add(new Sample { renderer = mode.ToString(), name = name, rgba = pixel });
                return (pixel.r + pixel.g + pixel.b) / 3f;
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }







        private T Own<T>(T value) where T : Object
        {
            owned.Add(value);
            return value;
        }

        public void Dispose()
        {
            Shader.SetGlobalFloat("_HoCSActive", 0f);
            Shader.SetGlobalFloat("_HoShadowCastActive", 0f);
            Shader.SetGlobalVector("_HoShadowCastSecondDirectionalParams", Vector4.zero);
            Shader.SetGlobalFloat("_HoAOAvailable", 0f);
            GraphicsSettings.defaultRenderPipeline = previousDefault;
            QualitySettings.renderPipeline = previousQuality;
            for (int i = owned.Count - 1; i >= 0; i--)
                Object.DestroyImmediate(owned[i]);
        }
    }
}
