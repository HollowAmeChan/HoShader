using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Behavioral GPU regressions in an additive, generated, feature-free URP scene.</summary>
    public static class EndfieldMaterialChecks
    {
        [Serializable] sealed class Check { public string name; public bool passed; public float value; public string boundary; }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-material-gpu-checks-v1", unity, device, api, colorSpace;
            public bool passed;
            public int rendererFeatures;
            public List<Check> checks = new List<Check>();
            public string error;
        }
        sealed class Frame
        {
            public Color[] pixels;
            public float Luma => pixels.Average(p => .2126f * p.r + .7152f * p.g + .0722f * p.b);
        }
        const int Size = 160;
        static string tempAssets;
        static readonly Vector3 Origin = new Vector3(9000, 9000, 9000);
        static Report report;
        static string output;
        static int tick;
        static Scene scene, priorScene;
        static RenderPipelineAsset oldDefault, oldQuality;
        static UniversalRenderPipelineAsset pipeline;
        static UniversalRendererData rendererData;
        static Material material;
        static Mesh mesh;
        static Camera camera;
        static Light key, point;
        static MeshRenderer surface;
        static List<Object> disposable;
        static List<Light> priorLights;
        static bool oldAsync;
        static bool globalsCaptured;
        static Frame lightsOff;

        [MenuItem("HoShader/Endfield/Run material GPU checks")]
        public static void Run()
        {
            try
            {
                globalsCaptured = false;
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                    throw new InvalidOperationException("Material checks require a real graphics device; do not pass -nographics.");
                output = Path.GetFullPath("TestResults/MaterialChecks");
                Directory.CreateDirectory(output);
                report = new Report { unity = Application.unityVersion, device = SystemInfo.graphicsDeviceName,
                    api = SystemInfo.graphicsDeviceType.ToString(), colorSpace = QualitySettings.activeColorSpace.ToString() };
                disposable = new List<Object>();
                oldDefault = GraphicsSettings.defaultRenderPipeline; oldQuality = QualitySettings.renderPipeline;
                oldAsync = ShaderUtil.allowAsyncCompilation; ShaderUtil.allowAsyncCompilation = false;
                globalsCaptured = true;
                priorScene = SceneManager.GetActiveScene();
                priorLights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled).ToList();
                foreach (var light in priorLights) light.enabled = false;
                // Unity rejects additive scene creation beside its untitled startup scene.
                // A CLI process may replace that startup scene; interactive saved scenes stay loaded.
                if (Application.isBatchMode && string.IsNullOrEmpty(priorScene.path))
                {
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    priorScene = default;
                }
                else
                    scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                tempAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldMaterialChecks");
                Directory.CreateDirectory(tempAssets); AssetDatabase.Refresh();
                rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
                rendererData.renderingMode = RenderingMode.Forward;
                AssetDatabase.CreateAsset(rendererData, tempAssets + "/Renderer.asset");
                pipeline = UniversalRenderPipelineAsset.Create(rendererData);
                pipeline.supportsHDR = true; pipeline.msaaSampleCount = 1;
                AssetDatabase.CreateAsset(pipeline, tempAssets + "/Pipeline.asset");
                GraphicsSettings.defaultRenderPipeline = pipeline; QualitySettings.renderPipeline = pipeline;
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = Color.black;
                RenderSettings.reflectionIntensity = 0; RenderSettings.fog = false;
                var cameraObject = new GameObject("Material regression camera");
                camera = cameraObject.AddComponent<Camera>();
                camera.transform.position = Origin + Vector3.back * 3; camera.transform.LookAt(Origin);
                camera.orthographic = true; camera.orthographicSize = 1.2f; camera.nearClipPlane = .1f; camera.farClipPlane = 10;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
                camera.cullingMask = 1 << 30; camera.allowHDR = true;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                var quad = new GameObject("Procedural quad"); quad.layer = 30; quad.transform.position = Origin;
                mesh = Quad(); disposable.Add(mesh); quad.AddComponent<MeshFilter>().sharedMesh = mesh;
                surface = quad.AddComponent<MeshRenderer>();
                material = new Material(Shader.Find("HoShader/Endfield/URP/Character")); disposable.Add(material);
                surface.sharedMaterial = material;
                key = new GameObject("Directional key").AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1;
                key.cullingMask = 1 << 30; key.shadows = LightShadows.None; RenderSettings.sun = key;
                point = new GameObject("Additional point light").AddComponent<Light>(); point.type = LightType.Point;
                point.transform.position = Origin + Vector3.back * 1.5f; point.range = 6; point.intensity = 2;
                point.cullingMask = 1 << 30; point.shadows = LightShadows.None; point.enabled = false;
                report.rendererFeatures = rendererData.rendererFeatures.Count;
                tick = -5;
                EditorApplication.update += Tick;
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception e) { Finish(e); }
        }

        static void Tick()
        {
            try
            {
                if (++tick < 0) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                if (tick == 0) { CommonChecks(); PrepareAdditional(LightRenderingMode.PerVertex, RenderingMode.Forward); }
                if (tick == 3) { AdditionalCheck("PerVertex"); PrepareAdditional(LightRenderingMode.PerPixel, RenderingMode.Forward); }
                if (tick == 6) { AdditionalCheck("PerPixel"); PrepareAdditional(LightRenderingMode.PerPixel, RenderingMode.ForwardPlus); }
                if (tick == 9) { AdditionalCheck("ForwardPlus"); rendererData.renderingMode = RenderingMode.Forward; rendererData.SetDirty(); }
                if (tick == 12) PrepareAO();
                if (tick == 15)
                {
                    AOChecks();
                    FaceChecks();
                    CheckThat("Zero renderer features", report.rendererFeatures == 0, report.rendererFeatures, "exactly 0");
                    var errors = ShaderUtil.GetShaderMessages(material.shader).Where(m => m.severity.ToString() == "Error").ToArray();
                    CheckThat("No shader compiler errors", errors.Length == 0, errors.Length, "exactly 0");
                    Finish(null); return;
                }
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception e) { Finish(e); }
        }

        static void Reset()
        {
            surface.SetPropertyBlock(null);
            material.CopyPropertiesFromMaterial(newMaterialDefaults());
            material.SetTexture("_BumpMap", Solid(new Color(.5f, .5f, .5f, .5f)));
            material.SetFloat("_NormalEncoding", 1);
            material.SetFloat("_RimStrength", 0); material.SetFloat("_IndirectIntensity", 0);
            material.SetFloat("_SpecularStrength", 0); material.SetFloat("_ReceiveShadows", 0);
            material.SetColor("_ShadowColor", Color.black);
            material.SetFloat("_ShadowSoftness", .15f);
            material.SetFloat("_Cull", 0);
            point.enabled = false; key.enabled = true; key.color = Color.white;
            key.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            RenderSettings.sun = key;
            EndfieldMaterialUtility.Validate(material, true);
        }

        static Material newMaterialDefaults()
        {
            var defaults = new Material(material.shader); disposable.Add(defaults); return defaults;
        }

        static void CommonChecks()
        {
            Reset(); material.SetFloat("_MaterialType", 5);
            material.SetTexture("_BaseMap", Solid(Color.red)); var red = Capture("01-base-red");
            material.SetTexture("_BaseMap", Solid(Color.blue)); var blue = Capture("02-base-blue");
            float baseDifference = Difference(red, blue);
            CheckThat("Base texture changes rendered color", baseDifference > .15f, baseDifference, "mean RGB difference > 0.15");

            material.SetTexture("_BaseMap", AlphaSplit()); material.SetFloat("_AlphaClip", 0);
            var uncut = Capture("03-opaque-alpha-ignored");
            material.SetFloat("_AlphaClip", 1); material.SetFloat("_Cutoff", .5f); EndfieldMaterialUtility.Validate(material, true);
            var cut = Capture("04-alpha-clip");
            float cutRatio = cut.Luma / Mathf.Max(.0001f, uncut.Luma);
            CheckThat("Alpha clip removes actual opaque fragments", cutRatio > .35f && cutRatio < .65f, cutRatio, "clipped/opaque luminance ratio in (0.35, 0.65)");
            material.SetFloat("_AlphaClip", 0); material.SetTexture("_BaseMap", Solid(Color.white));
            material.SetColor("_BaseColor", Color.white); var opaque = Capture("05-opaque");
            material.SetFloat("_Surface", 1); material.SetColor("_BaseColor", new Color(1, 1, 1, .25f));
            EndfieldMaterialUtility.Validate(material, true);
            bool transparentState = material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") &&
                !material.GetShaderPassEnabled("ShadowCaster") && !material.GetShaderPassEnabled("DepthOnly") &&
                !material.GetShaderPassEnabled("DepthNormalsOnly") && material.GetFloat("_ZWrite") == 0 && material.renderQueue >= 3000;
            CheckThat("Transparent keyword, depth/shadow passes and queue", transparentState, transparentState ? 1 : 0, "all transparent render-state invariants true");
            var transparent = Capture("06-transparent"); float blendRatio = transparent.Luma / Mathf.Max(.0001f, opaque.Luma);
            CheckThat("Transparent surface actually blends", blendRatio > .1f && blendRatio < .5f, blendRatio, "transparent/opaque luminance ratio in (0.1, 0.5)");
            material.SetFloat("_Surface", 0); EndfieldMaterialUtility.Validate(material, true);
            bool restored = !material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && material.GetShaderPassEnabled("DepthOnly") && material.GetShaderPassEnabled("ShadowCaster");
            CheckThat("Switching opaque restores keyword and passes", restored, restored ? 1 : 0, "opaque state restored");

            Reset(); material.SetColor("_BaseColor", new Color(.5f, .5f, .5f));
            key.transform.rotation = Quaternion.LookRotation(-new Vector3(-1, 0, -.2f).normalized);
            var flat = Capture("07-normal-flat");
            material.SetTexture("_BumpMap", Solid(new Color(.85f, .5f, .5f, .5f)));
            var tilted = Capture("08-normal-tilted"); float normalDifference = Difference(flat, tilted);
            CheckThat("Raw normal changes lit material response", normalDifference > .025f, normalDifference, "mean RGB difference > 0.025");

            Reset(); key.enabled = false; material.SetColor("_BaseColor", Color.gray);
            var dark = Capture("09-emission-off");
            material.SetColor("_EmissionColor", new Color(.5f, .3f, .1f)); material.SetFloat("_EmissionStrength", 1);
            var glow = Capture("10-emission-on"); float emissionGain = glow.Luma - dark.Luma;
            CheckThat("Emission adds visible radiance without lights", emissionGain > .05f, emissionGain, "mean luminance gain > 0.05");

            Reset(); material.SetFloat("_UsePackedMap", 1); material.SetFloat("_Metallic", 1); material.SetColor("_BaseColor", Color.gray);
            material.SetTexture("_PackedMap", Solid(new Color(0, .5f, 1, .5f))); var dielectric = Capture("11-packed-r-zero");
            material.SetTexture("_PackedMap", Solid(new Color(1, .5f, 1, .5f))); var metallic = Capture("12-packed-r-one");
            CheckThat("Packed R changes final diffuse/metal response", Difference(dielectric, metallic) > .04f, Difference(dielectric, metallic), "mean RGB difference > 0.04");

            Reset(); material.SetFloat("_UsePackedMap", 1); material.SetFloat("_DebugMode", 5); material.SetFloat("_SpecularStrength", 2);
            material.SetFloat("_Roughness", 1f);
            material.SetTexture("_PackedMap", Solid(new Color(0, 0, 1, 0))); var reflectOff = Capture("13-packed-g-zero");
            material.SetTexture("_PackedMap", Solid(new Color(0, 1, 1, 0))); var reflectOn = Capture("14-packed-g-one");
            CheckThat("Packed G changes rendered specular response", Difference(reflectOff, reflectOn) > .005f, Difference(reflectOff, reflectOn), "specular RGB difference > 0.005");
            material.SetTexture("_PackedMap", Solid(new Color(0, 1, 1, .9f))); var smooth = Capture("15-packed-a-smooth");
            CheckThat("Packed A changes rendered lobe response", Difference(reflectOn, smooth) > .01f, Difference(reflectOn, smooth), "specular RGB difference > 0.01");

        }

        static void PrepareAO()
        {
            Reset(); material.SetFloat("_UsePackedMap", 1); material.SetFloat("_IndirectIntensity", 1); material.SetFloat("_DirectIntensity", 0);
            RenderSettings.ambientMode = AmbientMode.Custom;
            var ambient = new SphericalHarmonicsL2(); ambient.AddAmbientLight(Color.gray); RenderSettings.ambientProbe = ambient;
        }

        static void AOChecks()
        {
            material.SetTexture("_PackedMap", Solid(new Color(0, .5f, 0, .5f))); var aoZero = Capture("16-packed-b-zero");
            material.SetTexture("_PackedMap", Solid(new Color(0, .5f, 1, .5f))); var aoOne = Capture("17-packed-b-one");
            CheckThat("Packed B changes indirect-light visibility", aoOne.Luma - aoZero.Luma > .04f, aoOne.Luma - aoZero.Luma, "indirect luminance gain > 0.04");
        }

        static void PrepareAdditional(LightRenderingMode lights, RenderingMode mode)
        {
            Reset(); key.enabled = false;
            material.SetColor("_BaseColor", new Color(.35f, .35f, .35f));
            var serialized = new SerializedObject(pipeline);
            serialized.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)lights;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            rendererData.renderingMode = mode; rendererData.SetDirty();
        }

        static void AdditionalCheck(string mode)
        {
            point.enabled = false; lightsOff = Capture("18-" + mode + "-off");
            point.enabled = true; var on = Capture("19-" + mode + "-on");
            bool variant = mode == "PerVertex" ? Shader.IsKeywordEnabled("_ADDITIONAL_LIGHTS_VERTEX") :
                mode == "ForwardPlus" ? Shader.IsKeywordEnabled("_CLUSTER_LIGHT_LOOP") :
                Shader.IsKeywordEnabled("_ADDITIONAL_LIGHTS") && !Shader.IsKeywordEnabled("_CLUSTER_LIGHT_LOOP");
            CheckThat("URP activated the requested " + mode + " lighting variant", variant, variant ? 1 : 0, "requested renderer/lighting keyword is active after the GPU draw");
            float gain = on.Luma - lightsOff.Luma;
            CheckThat("Additional point light works in " + mode, gain > .01f, gain, "mean luminance gain > 0.01");
        }

        static void FaceChecks()
        {
            Reset(); material.SetFloat("_MaterialType", 2); material.SetFloat("_DebugMode", 6);
            material.SetTexture("_SDFLightmap", Gradient()); material.SetTexture("_SDFMask", Solid(Color.white));
            var head = new GameObject("Animated head frame"); head.transform.position = Origin;
            var basis = surface.gameObject.AddComponent<EndfieldHeadBasis>(); basis.head = head.transform;
            basis.localForward = Vector3.back; basis.localUp = Vector3.up; basis.targetRenderers = new Renderer[] { surface };
            key.transform.rotation = Quaternion.LookRotation(-new Vector3(.5f, .2f, -1).normalized);
            basis.Apply(); var first = Capture("20-face-basis-zero");
            var block = new MaterialPropertyBlock(); surface.GetPropertyBlock(block); Vector3 forward0 = block.GetVector("_HeadForward");
            head.transform.rotation = Quaternion.Euler(0, 120, 0); basis.Apply(); surface.GetPropertyBlock(block);
            Vector3 forward1 = block.GetVector("_HeadForward"), right = block.GetVector("_HeadRight"), up = block.GetVector("_HeadUp");
            var rotated = Capture("21-face-basis-rotated");
            bool basisValid = Vector3.Distance(forward0, forward1) > .5f && Mathf.Abs(forward1.magnitude - 1) < .001f &&
                Mathf.Abs(Vector3.Dot(forward1, right)) < .001f && Mathf.Abs(Vector3.Dot(forward1, up)) < .001f;
            CheckThat("Head component publishes a rotating orthonormal frame", basisValid, Vector3.Distance(forward0, forward1), "frame changes and remains unit/orthogonal within 0.001");
            CheckThat("Face SDF image follows the head frame", Difference(first, rotated) > .04f, Difference(first, rotated), "SDF image mean RGB difference > 0.04");
            key.transform.rotation = Quaternion.LookRotation(-head.transform.up, Vector3.forward);
            var vertical = Capture("22-face-vertical-light");
            bool finite = vertical.pixels.All(Finite);
            CheckThat("Vertical face light stays finite and renders", finite && vertical.Luma > .01f, vertical.Luma, "all float pixels finite and mean luminance > 0.01");
        }

        static Frame Capture(string name)
        {
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            rt.Create(); var previous = RenderTexture.active;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                RenderTexture.active = rt; texture.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); texture.Apply();
                // Central 50% is safely inside the procedural quad: no background/edge pixels affect response checks.
                var values = texture.GetPixels(Size / 4, Size / 4, Size / 2, Size / 2);
                CheckThat(name + " finite pixels", values.All(Finite), values.Count(v => !Finite(v)), "exactly 0 non-finite RGB pixels");
                var preview = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true);
                try
                {
                    preview.SetPixels(texture.GetPixels()); preview.Apply();
                    File.WriteAllBytes(Path.Combine(output, name + ".png"), preview.EncodeToPNG());
                }
                finally { Object.DestroyImmediate(preview); }
                return new Frame { pixels = values };
            }
            finally { RenderTexture.active = previous; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(texture); }
        }

        static bool Finite(Color c) => !float.IsNaN(c.r) && !float.IsNaN(c.g) && !float.IsNaN(c.b) &&
            !float.IsInfinity(c.r) && !float.IsInfinity(c.g) && !float.IsInfinity(c.b);
        static float Difference(Frame a, Frame b) => a.pixels.Zip(b.pixels, (x, y) => (Mathf.Abs(x.r-y.r)+Mathf.Abs(x.g-y.g)+Mathf.Abs(x.b-y.b))/3).Average();
        static void CheckThat(string name, bool passed, float value, string boundary)
        {
            report.checks.Add(new Check { name = name, passed = passed, value = value, boundary = boundary });
            Debug.Log("ZMD_MATERIAL_CHECK " + (passed ? "PASS " : "FAIL ") + name + " = " + value + " | " + boundary);
        }
        static Texture2D Solid(Color value) => Texture((x,y) => value);
        static Texture2D AlphaSplit() => Texture((x,y) => new Color(1,1,1,x < 4 ? 0 : 1));
        static Texture2D Gradient() => Texture((x,y) => new Color(x/7f,x/7f,0,1));
        static Texture2D Texture(Func<int,int,Color> color)
        {
            var texture = new Texture2D(8,8,TextureFormat.RGBA32,false,true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[64]; for (int y=0;y<8;y++) for (int x=0;x<8;x++) pixels[y*8+x]=color(x,y);
            texture.SetPixels(pixels); texture.Apply(); disposable.Add(texture); return texture;
        }
        static Mesh Quad()
        {
            var quad = new Mesh { name = "Procedural regression quad" };
            quad.vertices = new[] {new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
            quad.uv = new[] {Vector2.zero,Vector2.right,Vector2.one,Vector2.up};
            quad.normals = Enumerable.Repeat(Vector3.back,4).ToArray(); quad.tangents = Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray();
            quad.triangles = new[] {0,2,1,0,3,2}; quad.RecalculateBounds(); return quad;
        }
        static void Finish(Exception exception)
        {
            EditorApplication.update -= Tick;
            if (report == null) report = new Report { unity = Application.unityVersion };
            if (exception != null) report.error = exception.ToString();
            report.passed = exception == null && report.checks.Count > 0 && report.checks.All(c => c.passed);
            try
            {
                output = output ?? Path.GetFullPath("TestResults/MaterialChecks"); Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output,"material-checks.json"),JsonUtility.ToJson(report,true));
            }
            finally
            {
                if (globalsCaptured)
                {
                    GraphicsSettings.defaultRenderPipeline = oldDefault; QualitySettings.renderPipeline = oldQuality;
                    ShaderUtil.allowAsyncCompilation = oldAsync;
                }
                if (scene.IsValid() && priorScene.IsValid()) EditorSceneManager.CloseScene(scene,true);
                else if (scene.IsValid()) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                if (priorScene.IsValid()) SceneManager.SetActiveScene(priorScene);
                if (priorLights != null) foreach (var light in priorLights) if (light != null) light.enabled=true;
                if (disposable != null) foreach (var item in disposable) if (item != null) Object.DestroyImmediate(item);
                if (!string.IsNullOrEmpty(tempAssets) && AssetDatabase.IsValidFolder(tempAssets)) AssetDatabase.DeleteAsset(tempAssets);
            }
            Debug.Log("ZMD_MATERIAL_CHECKS " + (report.passed ? "PASS " : "FAIL ") + output + " " + report.error);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }
    }
}
