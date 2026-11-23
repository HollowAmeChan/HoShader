using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.EffectURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class EffectURPValidation
{
    private static string Output => Environment.GetEnvironmentVariable("HO_EFFECT_VALIDATION_OUTPUT") ?? "D:/runtime_scratch/effect-urp-validation";
    private static readonly List<string> Checks = new List<string>();
    private static Material mat;
    private static GameObject subject;
    private static Camera camera;
    private static RenderTexture target;
    private static Texture2D readback;
    private static Shader shader;
    private static UniversalRendererData rendererData;
    private static UniversalRenderPipelineAsset pipeline;
    private const int MatCapLayerPropertyCount = 5 * 7;

    private readonly struct MaterialPropertySnapshot
    {
        public readonly ShaderPropertyType type;
        public readonly int flags;
        public readonly float number;
        public readonly Color color;
        public readonly Vector4 vector;
        public readonly Texture texture;
        public readonly Vector2 scale;
        public readonly Vector2 offset;

        public MaterialPropertySnapshot(Material material, int index)
        {
            type = material.shader.GetPropertyType(index);
            flags = (int)material.shader.GetPropertyFlags(index);
            number = 0;
            color = default;
            vector = default;
            texture = null;
            scale = default;
            offset = default;
            string name = material.shader.GetPropertyName(index);
            switch (type)
            {
                case ShaderPropertyType.Float:
                case ShaderPropertyType.Range:
                    number = material.GetFloat(name);
                    break;
                case ShaderPropertyType.Int:
                    number = material.GetInteger(name);
                    break;
                case ShaderPropertyType.Color:
                    color = material.GetColor(name);
                    break;
                case ShaderPropertyType.Vector:
                    vector = material.GetVector(name);
                    break;
                case ShaderPropertyType.Texture:
                    texture = material.GetTexture(name);
                    scale = material.GetTextureScale(name);
                    offset = material.GetTextureOffset(name);
                    break;
            }
        }

        public bool Matches(MaterialPropertySnapshot other)
        {
            if (type != other.type || flags != other.flags) return false;
            switch (type)
            {
                case ShaderPropertyType.Float:
                case ShaderPropertyType.Range:
                case ShaderPropertyType.Int:
                    return number == other.number;
                case ShaderPropertyType.Color:
                    return color == other.color;
                case ShaderPropertyType.Vector:
                    return vector == other.vector;
                case ShaderPropertyType.Texture:
                    return texture == other.texture && scale == other.scale && offset == other.offset;
                default:
                    return true;
            }
        }
    }

    public static void Run()
    {
        Directory.CreateDirectory(Output);
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            ShaderUtil.allowAsyncCompilation = false;
            ConfigurePipeline();
            shader = Shader.Find("HoShader/Effect/URP/Layered Toon");
            Require(shader != null, "Shader imported");
            Require(shader.FindPropertyIndex("_ShadowSoftLightMode")<0,"Soft Light has no obsolete algorithm selector");
            ValidatePackageAssets();
            mat = new Material(shader);
            mat.SetFloat("_Lighting",0);
            mat.SetFloat("_UseShadow",0);
            EffectMaterialUtility.Sync(mat);
            subject = GameObject.CreatePrimitive(PrimitiveType.Quad);
            subject.GetComponent<Renderer>().sharedMaterial = mat;
            subject.GetComponent<Renderer>().receiveShadows = true;
            var mesh = UnityEngine.Object.Instantiate(subject.GetComponent<MeshFilter>().sharedMesh);
            mesh.uv2 = new[] { new Vector2(.2f,.3f), new Vector2(.2f,.3f), new Vector2(.2f,.3f), new Vector2(.2f,.3f) };
            mesh.uv3 = new[] { new Vector2(.4f,.5f), new Vector2(.4f,.5f), new Vector2(.4f,.5f), new Vector2(.4f,.5f) };
            mesh.uv4 = new[] { new Vector2(.7f,.8f), new Vector2(.7f,.8f), new Vector2(.7f,.8f), new Vector2(.7f,.8f) };
            subject.GetComponent<MeshFilter>().sharedMesh = mesh;
            camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0,0,-2);
            camera.clearFlags = CameraClearFlags.SolidColor;
            var clear = new Color(.02f,.03f,.04f,1);
            camera.backgroundColor = QualitySettings.activeColorSpace == ColorSpace.Linear ? clear.gamma : clear;
            camera.orthographic = true;
            camera.orthographicSize = .7f;
            camera.allowHDR = true;
            target = new RenderTexture(128,128,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            camera.targetTexture = target;
            readback = new Texture2D(128,128,TextureFormat.RGBAFloat,false,true);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.white;
            var light = new GameObject("Directional").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(20,20,0);
            light.shadows = LightShadows.Hard;

            // Warm variants before numerical checks, including the first use of each SRP batcher layout.
            var variants = new ShaderVariantCollection();
            for(int bits=0;bits<16;bits++)
            {
                var keywords = new List<string>();
                for(int n=0;n<4;n++) if((bits&(1<<n))!=0) keywords.Add("_EFFECT_LAYER"+(n+2));
                foreach(PassType pass in new[] { PassType.ScriptableRenderPipeline,PassType.ScriptableRenderPipelineDefaultUnlit,PassType.ShadowCaster })
                    variants.Add(new ShaderVariantCollection.ShaderVariant(shader,pass,keywords.ToArray()));
                for(int effects=1;effects<4;effects++)
                {
                    var effectKeywords=new List<string>(keywords);
                    if((effects&1)!=0)effectKeywords.Add("_EFFECT_MATCAP");
                    if((effects&2)!=0)effectKeywords.Add("_EFFECT_RIM");
                    variants.Add(new ShaderVariantCollection.ShaderVariant(shader,PassType.ScriptableRenderPipelineDefaultUnlit,effectKeywords.ToArray()));
                }
            }
            variants.WarmUp();
            Require(variants.variantCount == 96 && variants.isWarmedUp,
                "Warmup: 16 layer combinations x 4 MatCap/Rim combinations; outline and filtered ShadowCaster");

            mat.SetColor("_Color",new Color(.23f,.41f,.62f,1));
            Color initial=Render();
            File.WriteAllBytes(Path.Combine(Output,"base-colour.png"),readback.EncodeToPNG());
            Require(Near(initial,new Color(.23f,.41f,.62f,1),.025f),"Base colour / unlit: "+initial.ToString("F4"));
            ValidateLayerHSV();
            ValidateLayerMatCap();
            ValidateShadowHDR();
            for(int layer=2;layer<=5;layer++)
            {
                mat.SetFloat("_Layer"+layer+"Enabled",1);
                mat.SetColor("_Layer"+layer+"Color",new Color(.3f,.6f,.15f,1));
                EffectMaterialUtility.Sync(mat);
                Require(Near(Render(),new Color(.3f,.6f,.15f,1),.025f),"Layer "+layer+" enabled and composited");
                mat.SetFloat("_Layer"+layer+"Enabled",0);
            }
            for(int i=2;i<=5;i++) mat.SetFloat("_Layer"+i+"Enabled",1);
            EffectMaterialUtility.Sync(mat);
            ValidateGDOutlineVariants();

            var gradient = new Texture2D(16,16,TextureFormat.RGBAFloat,false,true);
            gradient.wrapMode = TextureWrapMode.Repeat;
            gradient.filterMode = FilterMode.Bilinear;
            for(int y=0;y<16;y++)for(int x=0;x<16;x++) gradient.SetPixel(x,y,new Color((x+.5f)/16,(y+.5f)/16,.2f,1));
            gradient.Apply();
            for(int layer=1;layer<=5;layer++)
            {
                for(int j=2;j<=5;j++) mat.SetFloat("_Layer"+j+"Enabled", j==layer?1:0);
                string p=layer==1?"_Main":"_Layer"+layer;
                mat.SetTexture(p+"Tex",gradient);
                mat.SetColor(layer==1?"_Color":p+"Color",Color.white);
                mat.SetFloat(p+"DecalFront",0);
                EffectMaterialUtility.Sync(mat);
                for(int mode=0;mode<9;mode++)
                {
                    mat.SetFloat(p+"Mapping",mode);
                    Color c=Render();
                    Require(Finite(c) && c.b>.15f && c.b<.25f,"Layer "+layer+" mapping "+mode+" renders finite textured colour");
                    if(mode>=1&&mode<=3)
                    {
                        float expected=mode==1?.2f:mode==2?.4f:.7f;
                        Require(Mathf.Abs(c.r-expected)<.025f,"Layer "+layer+" selects UV"+mode);
                    }
                }
                mat.SetTexture(p+"Tex",null); mat.SetFloat(p+"Mapping",0);
            }
            for(int j=2;j<=5;j++) mat.SetFloat("_Layer"+j+"Enabled",j==2?1:0);
            mat.SetColor("_Color",new Color(.25f,.4f,.65f,1));
            mat.SetColor("_Layer2Color",new Color(.6f,.3f,.2f,1));
            EffectMaterialUtility.Sync(mat);
            for(int blend=0;blend<24;blend++)
            {
                mat.SetFloat("_Layer2Blend",blend);
                Color c=Render();
                Require(Finite(c),"Blend "+blend+" finite");
                if(blend==0)Require(Near(c,new Color(.6f,.3f,.2f,1),.025f),"Normal numerical result");
                if(blend==1)Require(Near(c,new Color(.85f,.7f,.85f,1),.025f),"Add numerical result");
                if(blend==2)Require(Near(c,new Color(.15f,.12f,.13f,1),.025f),"Multiply numerical result");
                if(blend==16)Require(Near(c,new Color(.35f,.1f,.45f,1),.025f),"Difference numerical result");
            }
            mat.SetFloat("_Layer2Enabled",0); EffectMaterialUtility.Sync(mat);
            mat.SetColor("_Color",Color.red);
            mat.SetFloat("_Opacity",0);
            EffectMaterialUtility.ApplyRenderMode(mat,1);
            Require(Near(Render(),readback.GetPixel(0,0),.025f),"Cutout discards zero alpha");
            EffectMaterialUtility.ApplyRenderMode(mat,0);
            Require(Render().r>.9f,"Opaque ignores zero alpha");
            mat.SetFloat("_Opacity",.5f);
            EffectMaterialUtility.ApplyRenderMode(mat,2);
            Color straight=Render();
            EffectMaterialUtility.ApplyRenderMode(mat,3);
            Require(Near(Render(),straight,.025f),"Straight / premultiplied parity");
            for(int mode=0;mode<5;mode++)
            {
                EffectMaterialUtility.ApplyRenderMode(mat,mode);
                Require(mat.renderQueue==(mode==0?2000:mode==1?2450:3000),"Render preset "+mode+" queue");
            }
            mat.SetFloat("_Opacity",1);
            mat.SetFloat("_UseShadow",1);
            mat.SetFloat("_ShadowBorder",.75f);mat.SetFloat("_Shadow2Border",.45f);mat.SetFloat("_Shadow3Border",.15f);
            mat.SetFloat("_ShadowBlur",.01f);mat.SetFloat("_Shadow2Blur",.01f);mat.SetFloat("_Shadow3Blur",.01f);
            mat.SetColor("_Color",Color.white);
            mat.SetColor("_ShadowColor",new Color(.5f,.5f,.5f,1));
            mat.SetColor("_Shadow2Color",new Color(.2f,.2f,.2f,1));
            EffectMaterialUtility.ApplyRenderMode(mat,0);
            light.transform.rotation=Quaternion.identity;
            Require(Render().r>.95f,"Toon bright band");
            mat.SetColor("_Color",new Color(.25f,.4f,.65f,1));
            mat.SetFloat("_ShadowBlend",10);
            Require(Near(Render(),new Color(.5f,.6324555f,.8062258f,1),.025f),"Standard shadow Soft Light stays unchanged");
            mat.SetFloat("_ShadowBlend",2);mat.SetColor("_Color",Color.white);
            mat.SetColor("_BrightColor",new Color(.8f,.7f,.6f,1));
            Require(Near(Render(),new Color(.8f,.7f,.6f,1),.025f),"Lit colour slot tints the bright band");
            mat.SetColor("_BrightColor",Color.white);
            mat.SetTexture("_BrightColorTex",Texture2D.blackTexture);
            Require(Render().r<.025f,"Lit texture slot affects the bright band");
            mat.SetTexture("_BrightColorTex",null);
            light.transform.rotation=Quaternion.Euler(0,90,0);
            Require(Mathf.Abs(Render().r-.5f)<.06f,"Toon first shadow band");
            mat.SetColor("_ShadowColor",new Color(.5f,.5f,.5f,0));
            Require(Render().r>.95f,"First shadow alpha controls its strength");
            mat.SetColor("_ShadowColor",new Color(.5f,.5f,.5f,1));
            light.transform.rotation=Quaternion.Euler(0,120,0);
            Require(Mathf.Abs(Render().r-.2f)<.06f,"Toon second shadow band");
            mat.SetColor("_Shadow2Color",new Color(.2f,.2f,.2f,0));
            Require(Mathf.Abs(Render().r-.5f)<.06f,"Second shadow alpha controls its strength");
            mat.SetColor("_Shadow2Color",new Color(.2f,.2f,.2f,1));
            light.transform.rotation=Quaternion.Euler(0,180,0);
            Require(Mathf.Abs(Render().r-.2f)<.06f,"Third shadow defaults to zero strength");
            mat.SetColor("_Shadow3Color",new Color(.1f,.1f,.1f,1));
            Require(Mathf.Abs(Render().r-.1f)<.025f,"Toon third shadow band");
            mat.SetTexture("_Shadow3ColorTex",Texture2D.blackTexture);
            Require(Render().r<.025f,"Third shadow samples its own colour texture");
            mat.SetTexture("_Shadow3ColorTex",null);
            mat.SetTexture("_AOMap",Texture2D.blackTexture);
            light.transform.rotation=Quaternion.identity;
            Require(Mathf.Abs(Render().r-.1f)<.025f,"AO reaches the third shadow band");
            mat.SetColor("_Shadow3Color",new Color(.1f,.1f,.1f,0));
            Require(Mathf.Abs(Render().r-.2f)<.06f,"AO moves bright surface into dark band");
            mat.SetTexture("_AOMap",null);
            mat.SetFloat("_UseShadow",0);

            // ShadowCaster and screen-space receive must agree for a real directional cast.
            mat.SetFloat("_UseShadow",1);
            light.transform.rotation=Quaternion.Euler(0,35,0);
            var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.transform.position=new Vector3(-.35f,0,-.5f);
            blocker.transform.localScale=Vector3.one*.3f;
            var blockerMaterial=new Material(mat);
            blocker.GetComponent<Renderer>().sharedMaterial=blockerMaterial;
            blocker.GetComponent<Renderer>().shadowCastingMode=ShadowCastingMode.ShadowsOnly;
            Render();
            float shadowed=Render().r;
            mat.SetFloat("_ReceiveShadow",0);mat.SetFloat("_Shadow2Receive",0);
            float unshadowed=Render().r;
            Require(unshadowed-shadowed>.2f,"Directional ShadowCaster darkens receiver through Toon bands");
            mat.SetColor("_Shadow3Color",new Color(.1f,.1f,.1f,1));
            float thirdShadowed=Render().r;
            mat.SetFloat("_Shadow3Receive",0);
            Require(Render().r-thirdShadowed>.2f,"Third shadow receives realtime casts independently");
            mat.SetColor("_Shadow3Color",new Color(.1f,.1f,.1f,0));
            mat.SetFloat("_Shadow3Receive",1);
            mat.SetFloat("_ReceiveShadow",1);mat.SetFloat("_Shadow2Receive",1);
            blockerMaterial.SetFloat("_CastShadows",0);
            EffectMaterialUtility.Sync(blockerMaterial);
            Render();
            Require(Render().r-shadowed>.2f,"Disabling cast removes actual directional shadow");
            UnityEngine.Object.DestroyImmediate(blocker);
            mat.SetFloat("_UseShadow",0);

            // Projection coverage and independently sampled blend masks.
            mat.SetFloat("_Layer2Enabled",1);
            mat.SetColor("_Color",Color.red);mat.SetColor("_Layer2Color",Color.green);
            mat.SetFloat("_Layer2Blend",0);mat.SetFloat("_Layer2Mapping",7);mat.SetFloat("_Layer2DecalFront",0);
            mat.SetVector("_Layer2Position",new Vector4(2,0,0,0));
            EffectMaterialUtility.Sync(mat);
            Require(Render().r>.9f,"Decal outside its box preserves underlying colour");
            mat.SetVector("_Layer2Position",Vector4.zero);
            Require(Render().g>.9f,"Decal inside its box blends the layer");
            mat.SetTexture("_Layer2Mask",Texture2D.blackTexture);
            Require(Render().r>.9f,"Black layer mask excludes the layer");
            mat.SetFloat("_Layer2MaskInvert",1);
            Require(Render().g>.9f,"Inverted black mask includes the layer");
            mat.SetFloat("_Layer2Enabled",0);EffectMaterialUtility.Sync(mat);

            ValidateMatCapAndRim(light,gradient);
            ValidateAdditionalLights(light);

            UnityEngine.Object.DestroyImmediate(subject);
            subject=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            subject.GetComponent<Renderer>().sharedMaterial=mat;
            EffectMaterialUtility.InnerOutline(mat);
            mat.SetFloat("_OutlineWidth",.035f);
            mat.SetColor("_Color",new Color(.2f,.55f,.7f,1));
            mat.SetColor("_OutlineColor",Color.black);
            mat.SetFloat("_OutlineLighting",0);
            Render();
            int defaultInnerBlack=0;
            foreach(Color c in readback.GetPixels())if(c.r<.01f&&c.g<.01f&&c.b<.01f)defaultInnerBlack++;
            Require(defaultInnerBlack==0,"Stencil inner preset leaves the outline disabled");
            mat.SetFloat("_EnableOutline",1);
            ValidateInteriorStencilMask(mat);
            var outer = new Material(mat);
            EffectMaterialUtility.OuterOutline(outer);
            outer.SetFloat("_OutlineWidth",.07f);
            var shell=UnityEngine.Object.Instantiate(subject);
            shell.name="Outer shell";
            shell.GetComponent<Renderer>().sharedMaterial=outer;
            Render();
            File.WriteAllBytes(Path.Combine(Output,"double-outline.png"),readback.EncodeToPNG());
            int black=0,white=0,body=0;
            foreach(Color c in readback.GetPixels())
            {
                if(c.r<.01f&&c.g<.01f&&c.b<.01f)black++;
                if(c.r>.9f&&c.g>.9f&&c.b>.9f)white++;
                if(Mathf.Abs(c.r-.2f)<.03f&&Mathf.Abs(c.g-.55f)<.03f)body++;
            }
            Require(black>20&&white>20&&body>500,"Two outline shells / stencil preserves body and both rings");
            rendererData.renderingMode = RenderingMode.ForwardPlus;
            Render();
            var clusteredOutline = readback.GetPixels();
            Require(clusteredOutline.Count(c => c.r<.01f&&c.g<.01f&&c.b<.01f)>20 &&
                clusteredOutline.Count(c => c.r>.9f&&c.g>.9f&&c.b>.9f)>20 &&
                clusteredOutline.Count(c => Near(c,new Color(.2f,.55f,.7f,1),.03f))>500,
                "Forward+ preserves the body and both stencil outline shells");
            rendererData.renderingMode = RenderingMode.Forward;
            // Zero width must suppress the inner ring completely.
            shell.SetActive(false);
            mat.SetTexture("_OutlineWidthMask",Texture2D.blackTexture);
            Render(); black=0;
            foreach(Color c in readback.GetPixels())if(c.r<.01f&&c.g<.01f&&c.b<.01f)black++;
            Require(black==0,"Zero width deletion removes outline");
            subject.GetComponent<Renderer>().sharedMaterial=outer;
            outer.SetColor("_Color",Color.green);
            EffectMaterialUtility.ResetStencilOutline(outer);
            Require(Near(Render(),Color.green,.025f),"Stencil defaults restore surface and preserve the main colour");
            EffectMaterialUtility.OuterOutline(outer);
            EffectMaterialUtility.InnerOutline(outer);
            Require(outer.renderQueue==2000&&Near(Render(),Color.green,.025f),"Switching stencil outer to inner restores queue and surface");
            ValidateOutlineCorrection();
            ValidateDepthPrimingSurface(light);
            ValidateDemo();
            foreach(var message in ShaderUtil.GetShaderMessages(shader))
            {
                if(message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    throw new Exception(message.message+" "+message.file+":"+message.line);
                Checks.Add("Shader message: "+message.message+" "+message.file+":"+message.line);
            }
            Require(shader.isSupported,"D3D11 shader supported");
            File.WriteAllLines(Path.Combine(Output,"validation.txt"),Checks);
            File.Delete(Path.Combine(Output,"failure.txt"));
            Debug.Log("HO_EFFECT_VALIDATION_PASS "+Checks.Count+" checks. Output: "+Output);
            EditorApplication.Exit(0);
        }
        catch(Exception e)
        {
            if(shader!=null)
                foreach(var message in ShaderUtil.GetShaderMessages(shader))
                    Checks.Add(message.severity+": "+message.message+" "+message.file+":"+message.line);
            File.WriteAllText(Path.Combine(Output,"failure.txt"),e+"\n"+string.Join("\n",Checks));
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    private static void ConfigurePipeline()
    {
        const string rendererPath = "Assets/__EffectURPValidationRenderer.asset";
        const string pipelinePath = "Assets/__EffectURPValidationPipeline.asset";
        rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData,rendererPath);
        }
        rendererData.renderingMode = RenderingMode.Forward;
        rendererData.depthPrimingMode = DepthPrimingMode.Disabled;
        pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
        if (pipeline == null)
        {
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipeline,pipelinePath);
        }
        pipeline.renderScale = 1;
        pipeline.msaaSampleCount = 1;
        pipeline.shadowDistance = 20;
        pipeline.shadowCascadeCount = 2;
        pipeline.mainLightShadowmapResolution = 1024;
        pipeline.additionalLightsShadowmapResolution = 1024;
        SetAdditionalLightMode(LightRenderingMode.PerPixel);
        var serialized = new SerializedObject(pipeline);
        serialized.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        serialized.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        EditorUtility.SetDirty(rendererData);
        EditorUtility.SetDirty(pipeline);
        AssetDatabase.SaveAssets();
        Checks.Add($"{Application.unityVersion}; {SystemInfo.graphicsDeviceType}; {QualitySettings.activeColorSpace}; " +
            UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(UniversalRenderPipelineAsset).Assembly)?.displayName);
    }

    private static void SetAdditionalLightMode(LightRenderingMode mode)
    {
        var serialized = new SerializedObject(pipeline);
        serialized.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)mode;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ValidatePackageAssets()
    {
        const string root = "Packages/com.hoshader.effect-urp";
        foreach (string name in new[] { "CosmicCat_Eye", "CosmicCat_OuterOutline", "FiveLayer_Preview" })
        {
            var preset = AssetDatabase.LoadAssetAtPath<Material>($"{root}/Presets/{name}.mat");
            Require(preset != null && preset.shader == shader &&
                preset.GetTexture("_MainTex") != null && preset.GetTexture("_Layer2Mask") != null &&
                preset.GetTexture("_Layer3Mask") != null, name + " preset resolves its URP shader and sample textures");
        }

        var builtIn = Shader.Find("HoShader/Effect/BIRP/Layered Toon");
        if (builtIn == null) return; // The packages can also be loaded independently.
        ValidateMaterialContract(builtIn,shader);
        var source = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.hoshader.effect-birp/Presets/CosmicCat_OuterOutline.mat");
        Require(source != null && source.shader == builtIn && source.GetTexture("_MainTex") != null,
            "BIRP and URP presets resolve independently with both packages installed");
        var copy = new Material(source);
        try
        {
            copy.SetFloat("_RenderMode",5);
            copy.SetFloat("_DstBlend",(int)BlendMode.DstColor);
            copy.renderQueue = 2992;
            var sourceProperties = CaptureProperties(copy);
            sourceProperties.Remove("_ShadowSoftLightMode"); // Removed URP selector; legacy serialized values are ignored.
            new EffectShaderGUI().AssignNewShaderToMaterial(copy, builtIn, shader);
            bool allPropertiesMatch = sourceProperties.Count + MatCapLayerPropertyCount == copy.shader.GetPropertyCount();
            foreach(var property in sourceProperties)
            {
                int index = copy.shader.FindPropertyIndex(property.Key);
                allPropertiesMatch &= index >= 0 && property.Value.Matches(new MaterialPropertySnapshot(copy,index));
            }
            Require(copy.shader == shader && copy.rawRenderQueue == 2992 && copy.GetFloat("_RenderMode") == 5 &&
                copy.GetFloat("_DstBlend") == (int)BlendMode.DstColor && copy.GetFloat("_OutlineStencilReadMask") == 1 && allPropertiesMatch &&
                copy.GetTexture("_MainTex") == source.GetTexture("_MainTex") && copy.IsKeywordEnabled("_EFFECT_LAYER2"),
                "BIRP shader switch preserves every supported material property, custom queue, state and local keyword");
        }
        finally { UnityEngine.Object.DestroyImmediate(copy); }
    }

    private static void ValidateMaterialContract(Shader source, Shader target)
    {
        int sharedPropertyCount=source.GetPropertyCount()-(source.FindPropertyIndex("_ShadowSoftLightMode")>=0?1:0);
        bool matches = sharedPropertyCount + MatCapLayerPropertyCount == target.GetPropertyCount();
        for (int index=0; index<source.GetPropertyCount() && matches; index++)
        {
            string name=source.GetPropertyName(index);
            if(name=="_ShadowSoftLightMode")continue;
            int targetIndex = target.FindPropertyIndex(name);
            matches = targetIndex >= 0 &&
                source.GetPropertyType(index) == target.GetPropertyType(targetIndex) &&
                source.GetPropertyFlags(index) == target.GetPropertyFlags(targetIndex);
        }

        var sourceDefaults = new Material(source);
        var targetDefaults = new Material(target);
        try
        {
            matches &= sharedPropertyCount + MatCapLayerPropertyCount == CaptureProperties(targetDefaults).Count;
            for (int index=0; index<source.GetPropertyCount() && matches; index++)
            {
                if(source.GetPropertyName(index)=="_ShadowSoftLightMode")continue;
                matches = new MaterialPropertySnapshot(sourceDefaults,index)
                    .Matches(new MaterialPropertySnapshot(targetDefaults,target.FindPropertyIndex(source.GetPropertyName(index))));
            }
            Require(matches,$"BIRP and URP agree on all {sharedPropertyCount} shared property names, types, flags, textures, transforms and defaults");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(sourceDefaults);
            UnityEngine.Object.DestroyImmediate(targetDefaults);
        }
    }

    private static Dictionary<string,MaterialPropertySnapshot> CaptureProperties(Material material)
    {
        var result = new Dictionary<string,MaterialPropertySnapshot>();
        for (int index=0; index<material.shader.GetPropertyCount(); index++)
            result.Add(material.shader.GetPropertyName(index),new MaterialPropertySnapshot(material,index));
        return result;
    }

    private static void ValidateAdditionalLights(Light sun)
    {
        Material saved = mat;
        mat = new Material(shader);
        subject.GetComponent<Renderer>().sharedMaterial = mat;
        mat.SetColor("_Color",new Color(.5f,.5f,.5f,1));
        mat.SetFloat("_UseShadow",0);
        mat.SetFloat("_AmbientStrength",0);
        mat.SetFloat("_LightMin",0);
        mat.SetFloat("_LightMax",4);
        mat.SetFloat("_Lighting",1);
        var oldShadows = sun.shadows;
        sun.shadows = LightShadows.None;
        var lamp = new GameObject("Additional light").AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.transform.position = new Vector3(0,0,-1);
        lamp.range = 4;
        lamp.intensity = .5f;
        var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        blocker.transform.position = new Vector3(0,0,-.5f);
        blocker.transform.localScale = Vector3.one*.32f;
        var blockerMaterial = new Material(shader);
        blocker.GetComponent<Renderer>().sharedMaterial = blockerMaterial;
        blocker.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        blocker.SetActive(false);
        try
        {
            mat.SetFloat("_AdditionalLightStrength",0);
            float baseline = Render().r;
            mat.SetFloat("_AdditionalLightStrength",1);
            float point = Render().r;
            Require(point-baseline>.08f, $"Forward pixel point light adds Lambert illumination ({baseline:F3} -> {point:F3})");
            lamp.type = LightType.Spot;
            lamp.spotAngle = 60;
            lamp.innerSpotAngle = 40;
            Require(Render().r-baseline>.08f,"Forward spot light illuminates inside the cone");
            lamp.transform.rotation = Quaternion.Euler(0,60,0);
            Require(Mathf.Abs(Render().r-baseline)<.025f,"Forward spot light falls off outside the cone");
            lamp.transform.rotation = Quaternion.identity;
            lamp.shadows = LightShadows.Hard;
            blocker.SetActive(true);
            float shadowed = Render().r;
            Require(point-shadowed>.08f,"Punctual ShadowCaster blocks the additional-light contribution");
            EffectMaterialUtility.ApplyRenderMode(blockerMaterial,1);
            blockerMaterial.SetFloat("_Opacity",0);
            Require(Render().r-shadowed>.08f,"Cutout alpha clips punctual shadows");
            blocker.SetActive(false);
            lamp.shadows = LightShadows.None;
            lamp.type = LightType.Point;

            foreach (int mode in new[] { 2,3,4 })
            {
                EffectMaterialUtility.ApplyRenderMode(mat,mode);
                mat.SetFloat("_Opacity",.5f);
                mat.SetFloat("_AdditionalLightStrength",0);
                float unlit = Render().r;
                mat.SetFloat("_AdditionalLightStrength",1);
                float delta = Render().r-unlit;
                Require(Mathf.Abs(delta-(point-baseline)*.5f)<.025f,$"Render mode {mode} applies coverage once to the additional light");
            }
            EffectMaterialUtility.ApplyRenderMode(mat,0);
            mat.SetFloat("_Opacity",1);

            SetAdditionalLightMode(LightRenderingMode.PerVertex);
            float vertex = Render().r;
            Require(vertex-baseline>.04f,$"Forward vertex lights provide fill ({baseline:F3} -> {vertex:F3})");
            SetAdditionalLightMode(LightRenderingMode.PerPixel);
            rendererData.renderingMode = RenderingMode.ForwardPlus;
            float clustered = Render().r;
            Require(Mathf.Abs(clustered-point)<.025f,$"Forward+ cluster loop reproduces the Forward point light ({point:F3} vs {clustered:F3})");
        }
        finally
        {
            rendererData.renderingMode = RenderingMode.Forward;
            SetAdditionalLightMode(LightRenderingMode.PerPixel);
            sun.shadows = oldShadows;
            UnityEngine.Object.DestroyImmediate(lamp.gameObject);
            UnityEngine.Object.DestroyImmediate(blocker);
            UnityEngine.Object.DestroyImmediate(blockerMaterial);
            UnityEngine.Object.DestroyImmediate(mat);
            mat = saved;
            subject.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }

    private static void ValidateDepthPrimingSurface(Light light)
    {
        var savedCamera = camera;
        var savedTarget = target;
        var oldSubject = subject;
        oldSubject.SetActive(false);
        subject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        camera = new GameObject("Depth priming camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0,0,-2);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.blue;
        camera.orthographic = true;
        camera.orthographicSize = .7f;
        target = new RenderTexture(128,128,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
        camera.targetTexture = target;
        var shadows = light.shadows;
        // Isolate the prepass on the offscreen camera; realtime shadows have separate fixtures.
        light.shadows = LightShadows.None;
        rendererData.depthPrimingMode = DepthPrimingMode.Forced;
        var surface = new Material(shader);
        var renderer = subject.GetComponent<Renderer>();
        try
        {
            renderer.sharedMaterial = surface;
            surface.SetColor("_Color",Color.red);
            surface.SetFloat("_Lighting",0);
            surface.SetFloat("_UseShadow",0);
            var primed = Render();
            Require(primed.r>.95f,$"Opaque body renders with the URP depth prepass ({primed:F4})");
            EffectMaterialUtility.ApplyRenderMode(surface,1);
            surface.SetFloat("_Opacity",0);
            Require(Near(Render(),readback.GetPixel(0,0),.025f),"Zero-alpha cutout remains discarded with depth priming");
            surface.SetFloat("_Opacity",1);
            Require(Render().r>.95f,"Visible cutout is retained with depth priming");
        }
        finally
        {
            rendererData.depthPrimingMode = DepthPrimingMode.Disabled;
            light.shadows = shadows;
            UnityEngine.Object.DestroyImmediate(surface);
            UnityEngine.Object.DestroyImmediate(subject);
            UnityEngine.Object.DestroyImmediate(camera.gameObject);
            UnityEngine.Object.DestroyImmediate(target);
            subject = oldSubject;
            oldSubject.SetActive(true);
            camera = savedCamera;
            target = savedTarget;
        }
    }

    private static void ValidateDemo()
    {
        target.Release();
        EffectDemoBuilder.BuildDemo();
        const string root = "Assets/HoShaderEffectURPDemo";
        var scene = EditorSceneManager.OpenScene(root+"/EffectURP_Demo.unity");
        camera = Camera.main;
        var demoRoot = scene.GetRootGameObjects().Single(go => go.name == "HoShader Effect URP");
        var eye = AssetDatabase.LoadAssetAtPath<Material>(root+"/CosmicCat_Eye.mat");
        var outer = AssetDatabase.LoadAssetAtPath<Material>(root+"/CosmicCat_OuterOutline.mat");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(root+"/CosmicCat_Eye.prefab");
        Require(camera != null && GraphicsSettings.currentRenderPipeline == pipeline &&
            demoRoot.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterial == eye) &&
            prefab != null && prefab.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterial == eye) &&
            prefab.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterial == outer),
            "Reopened URP demo scene and prefab retain the layered eye and outline materials");

        const int width = 960, height = 540;
        target = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        camera.targetTexture = target;
        camera.Render();
        var old = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(width,height,TextureFormat.RGBA32,false);
        image.ReadPixels(new Rect(0,0,width,height),0,0);
        image.Apply();
        RenderTexture.active = old;
        File.WriteAllBytes(Path.Combine(Output,"cosmic-cat-demo.png"),image.EncodeToPNG());
        bool IsGreen(Color color) => color.g - color.b > .04f && color.g - color.r > .025f;
        var preview = demoRoot.transform.Find("Layer projection preview");
        var center = camera.WorldToScreenPoint(preview.position);
        var previewPixels = image.GetPixels(Mathf.RoundToInt(center.x)-32,Mathf.RoundToInt(center.y)-32,64,64);
        Require(previewPixels.Count(IsGreen)>400 && image.GetPixels().Count(IsGreen)>3000,
            "Cosmic Cat demo renders the colored window layers on the eyes and preview sphere");
    }

    private static void ValidateLayerHSV()
    {
        Material saved=mat;mat=null;
        try
        {
            for(int index=1;index<=5;index++)
            {
                if(mat!=null)UnityEngine.Object.DestroyImmediate(mat);
                mat=new Material(shader);subject.GetComponent<Renderer>().sharedMaterial=mat;
                mat.SetFloat("_Lighting",0);mat.SetFloat("_UseShadow",0);
                string p=index==1?"_Main":"_Layer"+index;
                string color=index==1?"_Color":p+"Color";
                mat.SetColor("_Color",Color.black);
                mat.SetColor(color,new Color(4,2,1,1));
                if(index>1)mat.SetFloat(p+"Enabled",1);
                EffectMaterialUtility.Sync(mat);
                string label="Layer "+index+" HSV: ";
                mat.SetFloat(p+"Hue",1f/3);mat.SetFloat(p+"Saturation",0);mat.SetFloat(p+"Value",0);
                Color unadjusted=Render();
                Require(Near(unadjusted,new Color(4,2,1,1),.025f),label+"disabled preserves HDR ("+unadjusted.ToString("F4")+")");
                mat.SetFloat(p+"UseHSV",1);mat.SetFloat(p+"Hue",0);mat.SetFloat(p+"Saturation",1);mat.SetFloat(p+"Value",1);
                Require(Near(Render(),new Color(4,2,1,1),.025f),label+"neutral preserves HDR");
                mat.SetColor(color,new Color(-2,4,1,1));
                Require(Near(Render(),new Color(-2,4,1,1),.025f),label+"neutral preserves signed channels");
                mat.SetColor(color,new Color(4,2,1,1));mat.SetFloat(p+"Hue",1f/3);
                Require(Near(Render(),new Color(1,4,2,1),.025f),label+"hue retains HDR peak");
                mat.SetFloat(p+"Hue",-1f/3);
                Require(Near(Render(),new Color(2,1,4,1),.025f),label+"negative hue wraps");
                mat.SetFloat(p+"Hue",1);mat.SetFloat(p+"Saturation",0);
                Require(Near(Render(),new Color(4,4,4,1),.025f),label+"grayscale retains HDR value");
                mat.SetFloat(p+"Saturation",1);mat.SetFloat(p+"Value",.5f);
                Require(Near(Render(),new Color(2,1,.5f,1),.025f),label+"value does not clip HDR");
                mat.SetFloat(p+"Value",4);
                Require(Near(Render(),new Color(16,8,4,1),.025f),label+"value accepts gains above slider range");
                mat.SetFloat(p+"Value",1);mat.SetFloat(p+"Saturation",2);mat.SetFloat(p+"Hue",0);
                Color saturationExpected = new Color(4,4f/3,0,1);
                if (QualitySettings.activeColorSpace == ColorSpace.Linear)
                {
                    Color.RGBToHSV(new Color(1,.5f,.25f,1).gamma, out float h, out float saturation, out _);
                    saturationExpected = Color.HSVToRGB(h,Mathf.Min(1,saturation*2),1).linear*4;
                }
                Require(Near(Render(),saturationExpected,.025f),label+"saturation retains HDR");
                mat.SetFloat(p+"Saturation",1);mat.SetFloat(p+"Hue",1f/3);
                mat.SetColor(color,new Color(65536,32768,16384,1));
                var hdr = Render();
                Require(Finite(hdr) && Mathf.Abs(hdr.g-65536)<8 && Near(hdr/65536,new Color(.25f,1,.5f,1),.002f),
                    label+$"retains values above half-float range ({hdr:F1})");
                mat.SetColor(color,Color.black);
                Require(Near(Render(),Color.black,.001f),label+"black stays finite");
            }
            UnityEngine.Object.DestroyImmediate(mat);mat=new Material(shader);
            subject.GetComponent<Renderer>().sharedMaterial=mat;
            mat.SetFloat("_Lighting",0);mat.SetFloat("_UseShadow",0);
            mat.SetColor("_Color",new Color(2,0,0,1));mat.SetFloat("_MainUseHSV",1);mat.SetFloat("_MainSaturation",0);
            mat.SetFloat("_Layer2Enabled",1);mat.SetColor("_Layer2Color",new Color(0,0,1,1));
            mat.SetFloat("_Layer2Blend",1);mat.SetFloat("_Layer2UseHSV",1);mat.SetFloat("_Layer2Saturation",0);
            EffectMaterialUtility.Sync(mat);
            Require(Near(Render(),new Color(3,3,3,1),.025f),"Layer HSV runs before colour composition");
            mat.SetFloat("_Layer2UseHSV",0);
            Require(Near(Render(),new Color(2,2,3,1),.025f),"Layer 1 HSV does not alter layer 2");
            mat.SetFloat("_MainUseHSV",0);mat.SetFloat("_Layer2UseHSV",1);
            Require(Near(Render(),new Color(3,1,1,1),.025f),"Layer 2 HSV does not alter layer 1");
            mat.SetFloat("_Layer2Enabled",0);EffectMaterialUtility.Sync(mat);
            mat.SetFloat("_MainUseHSV",1);mat.SetFloat("_MainSaturation",1);mat.SetFloat("_MainHue",1f/3);
            mat.SetColor("_Color",new Color(1,0,0,.49f));EffectMaterialUtility.ApplyRenderMode(mat,1);
            Require(Near(Render(),readback.GetPixel(0,0),.025f),"Layer HSV preserves cutout alpha");
            mat.SetColor("_Color",new Color(1,0,0,.51f));mat.SetFloat("_MainValue",0);
            Require(Render().maxColorComponent<.01f,"Layer HSV zero value preserves opaque coverage");
        }
        finally
        {
            if(mat!=null)UnityEngine.Object.DestroyImmediate(mat);
            mat=saved;subject.GetComponent<Renderer>().sharedMaterial=mat;
        }
    }

    private static void ValidateMatCapAndRim(Light light,Texture2D gradient)
    {
        Material saved=mat;
        Quaternion lightRotation=light.transform.rotation;
        bool lightEnabled=light.enabled;
        Color ambient=RenderSettings.ambientLight;
        var textures=new List<Texture2D>();
        mat=new Material(shader);
        subject.GetComponent<Renderer>().sharedMaterial=mat;
        try
        {
            mat.SetFloat("_Lighting",0);mat.SetFloat("_UseShadow",0);
            mat.SetColor("_Color",Color.black);
            mat.SetFloat("_UseMatCap",1);mat.SetFloat("_MatCapEnableLighting",0);
            mat.SetFloat("_MatCapBlendMode",0);
            mat.SetColor("_MatCapColor",new Color(.4f,.6f,.2f,1));
            EffectMaterialUtility.Sync(mat);
            Require(Near(Render(),new Color(.4f,.6f,.2f,1),.025f),"MatCap colour / normal blend");
            mat.SetTexture("_MatCapBlendMask",Texture2D.blackTexture);
            Require(Render().maxColorComponent<.025f,"MatCap black mask removes the effect");
            var rgbMask=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);
            rgbMask.SetPixel(0,0,new Color(.2f,.5f,1,1));rgbMask.Apply();textures.Add(rgbMask);
            mat.SetTexture("_MatCapBlendMask",rgbMask);
            Require(Near(Render(),new Color(.08f,.3f,.2f,1),.025f),"MatCap RGB mask controls channels independently");
            mat.SetTexture("_MatCapBlendMask",null);
            mat.SetFloat("_MatCapBlend",.5f);
            Require(Near(Render(),new Color(.2f,.3f,.1f,1),.025f),"MatCap blend strength");
            mat.SetFloat("_MatCapBlend",1);
            mat.SetTexture("_MatCapTex",gradient);mat.SetColor("_MatCapColor",Color.white);
            Require(Near(Render(),new Color(.5f,.5f,.2f,1),.025f),"MatCap samples view-normal coordinates");
            mat.SetVector("_MatCapBlendUV1",new Vector4(1,1,0,0));
            Require(Near(Render(),new Color(.2f,.3f,.2f,1),.025f),"MatCap blends axes to UV1");
            mat.SetTextureScale("_MatCapTex",new Vector2(.5f,.5f));
            Require(Near(Render(),new Color(.35f,.4f,.2f,1),.025f),"MatCap uses lilToon centred tiling");
            mat.SetTextureScale("_MatCapTex",Vector2.one);
            var checker=new Texture2D(32,32,TextureFormat.RGBAFloat,true,true);
            for(int y=0;y<32;y++)for(int x=0;x<32;x++)checker.SetPixel(x,y,(x+y)%2==0?Color.black:Color.white);
            checker.Apply(true);textures.Add(checker);
            mat.SetTexture("_MatCapTex",checker);
            float sharp=Render().r;
            mat.SetFloat("_MatCapLod",5);
            Color blurred=Render();
            Require(Mathf.Abs(blurred.r-.5f)<.03f&&Mathf.Abs(blurred.r-sharp)>.1f,"MatCap LOD blurs texture mipmaps");
            mat.SetFloat("_MatCapLod",0);mat.SetTexture("_MatCapTex",gradient);
            mat.SetVector("_MatCapBlendUV1",Vector4.zero);
            subject.transform.rotation=Quaternion.Euler(0,35,0);
            Color noRoll=Render();
            camera.transform.rotation=Quaternion.Euler(0,0,45);
            Require(Near(Render(),noRoll,.025f),"MatCap roll cancellation stays upright");
            mat.SetFloat("_MatCapZRotCancel",0);
            Color rolled=Render();
            Require(Mathf.Abs(rolled.g-noRoll.g)>.1f,"MatCap follows camera roll when cancellation is disabled");
            camera.transform.rotation=Quaternion.identity;
            mat.SetTexture("_MatCapTex",null);mat.SetColor("_MatCapColor",Color.green);
            mat.SetFloat("_MatCapZRotCancel",1);
            mat.SetFloat("_UseMatCap",0);mat.SetFloat("_UseRim",1);
            mat.SetFloat("_RimEnableLighting",0);mat.SetFloat("_RimShadowMask",0);
            mat.SetColor("_RimColor",Color.red);
            mat.SetFloat("_RimFresnelPower",1);mat.SetFloat("_RimBorder",.5f);mat.SetFloat("_RimBlur",.01f);
            EffectMaterialUtility.Sync(mat);
            subject.transform.rotation=Quaternion.identity;
            Require(Render().r<.025f,"Rim excludes a face-on surface");
            subject.transform.rotation=Quaternion.Euler(0,75,0);
            Require(Render().r>.95f,"Rim illuminates a grazing surface");
            mat.SetFloat("_RimFresnelPower",10);
            Require(Render().r<.025f,"Rim Fresnel power narrows the edge");
            mat.SetFloat("_RimFresnelPower",1);
            mat.SetColor("_RimColor",new Color(1,0,0,.5f));
            Require(Mathf.Abs(Render().r-.5f)<.025f,"Rim colour alpha controls strength");
            mat.SetColor("_RimColor",Color.red);
            mat.SetTexture("_RimBlendMask",Texture2D.blackTexture);
            Require(Render().r<.025f,"Rim black mask removes the effect");
            mat.SetTexture("_RimBlendMask",gradient);mat.SetFloat("_RimUVMode",1);
            Require(Mathf.Abs(Render().r-.2f)<.025f,"Rim mask uses its selected UV channel");
            mat.SetTexture("_RimBlendMask",null);mat.SetTexture("_RimColorTex",gradient);
            mat.SetColor("_RimColor",Color.white);
            Require(Near(Render(),new Color(.2f,.3f,.2f,1),.025f),"Rim colour texture uses selected UVs");
            mat.SetTexture("_RimColorTex",null);mat.SetColor("_RimColor",Color.red);
            mat.SetColor("_RimIndirColor",Color.blue);
            mat.SetFloat("_RimIndirBlur",.01f);mat.SetFloat("_RimDirStrength",1);
            light.transform.rotation=Quaternion.Euler(0,75,0);
            Require(Near(Render(),Color.red,.025f),"Directional rim uses the lit colour");
            light.transform.rotation=Quaternion.Euler(0,255,0);
            Require(Near(Render(),Color.blue,.025f),"Directional rim uses the unlit colour");
            mat.SetFloat("_RimDirRange",-1);mat.SetFloat("_RimIndirRange",-1);
            Require(Finite(Render()),"Rim direction limits remain finite");
            mat.SetFloat("_RimDirRange",0);mat.SetFloat("_RimIndirRange",0);mat.SetFloat("_RimDirStrength",0);
            mat.SetFloat("_Cull",0);subject.transform.rotation=Quaternion.Euler(0,105,0);
            Require(Render().r<.025f,"Rim backface mask suppresses backfaces");
            mat.SetFloat("_RimBackfaceMask",0);
            Require(Render().r>.95f,"Rim can illuminate backfaces");
            mat.SetFloat("_UseRim",0);mat.SetFloat("_UseMatCap",1);EffectMaterialUtility.Sync(mat);
            mat.SetFloat("_MatCapBackfaceMask",1);
            Require(Render().g<.025f,"MatCap backface mask suppresses backfaces");
            mat.SetFloat("_MatCapBackfaceMask",0);
            Require(Render().g>.95f,"MatCap can shade backfaces");
            mat.SetFloat("_Cull",2);subject.transform.rotation=Quaternion.Euler(0,75,0);
            mat.SetFloat("_UseRim",1);mat.SetFloat("_MatCapBlendMode",1);EffectMaterialUtility.Sync(mat);
            Require(Near(Render(),new Color(1,1,0,1),.025f),"MatCap and rim compose together");
            mat.SetFloat("_UseRim",0);EffectMaterialUtility.Sync(mat);
            mat.SetColor("_MatCapColor",Color.red);mat.SetFloat("_Opacity",.5f);
            EffectMaterialUtility.ApplyRenderMode(mat,2);
            mat.SetFloat("_MatCapApplyTransparency",0);float matcapOpaque=Render().r;
            mat.SetFloat("_MatCapApplyTransparency",1);
            Require(matcapOpaque-Render().r>.2f,"MatCap follows transparency when enabled");
            mat.SetFloat("_UseMatCap",0);mat.SetFloat("_UseRim",1);EffectMaterialUtility.Sync(mat);
            mat.SetFloat("_RimApplyTransparency",0);float rimOpaque=Render().r;
            mat.SetFloat("_RimApplyTransparency",1);
            Require(rimOpaque-Render().r>.2f,"Rim follows transparency when enabled");
            mat.SetFloat("_Opacity",1);EffectMaterialUtility.ApplyRenderMode(mat,0);
            mat.SetFloat("_UseShadow",1);mat.SetTexture("_AOMap",Texture2D.blackTexture);
            mat.SetFloat("_RimShadowMask",1);
            Require(Render().r<.025f,"Rim shadow masking follows the first Toon band");
            mat.SetFloat("_RimShadowMask",0);mat.SetFloat("_UseRim",0);mat.SetFloat("_UseMatCap",1);
            mat.SetFloat("_MatCapShadowMask",1);EffectMaterialUtility.Sync(mat);
            Require(Render().r<.025f,"MatCap shadow masking follows the first Toon band");
            mat.SetFloat("_UseShadow",0);mat.SetFloat("_MatCapShadowMask",0);
            light.enabled=false;RenderSettings.ambientLight=Color.black;mat.SetFloat("_LightMin",0);
            mat.SetFloat("_MatCapEnableLighting",1);
            Require(Render().r<.025f,"MatCap can receive lighting");
            mat.SetFloat("_UseMatCap",0);mat.SetFloat("_UseRim",1);mat.SetFloat("_RimEnableLighting",1);
            EffectMaterialUtility.Sync(mat);
            Require(Render().r<.025f,"Rim can receive lighting");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mat);
            foreach(var texture in textures)UnityEngine.Object.DestroyImmediate(texture);
            mat=saved;subject.GetComponent<Renderer>().sharedMaterial=mat;
            subject.transform.rotation=Quaternion.identity;camera.transform.rotation=Quaternion.identity;
            light.transform.rotation=lightRotation;light.enabled=lightEnabled;RenderSettings.ambientLight=ambient;
        }
    }

    private static void ValidateGDOutlineVariants()
    {
        // ShaderVariantCollection cannot enumerate this vertex-only keyword with fragment-only layer keywords.
        // Compile/bind the actual outline pass instead, while the GPU fixtures exercise its output.
        var variant = new Material(shader);
        try
        {
            variant.EnableKeyword("_HO_GD_OUTLINE");
            int pass = variant.FindPass("OUTLINE");
            Require(pass >= 0,"GD variant compilation targets the real outline pass");
            for(int bits=0;bits<16;bits++)
            {
                for(int n=0;n<4;n++)
                {
                    string keyword = "_EFFECT_LAYER"+(n+2);
                    if((bits&(1<<n))!=0)variant.EnableKeyword(keyword);
                    else variant.DisableKeyword(keyword);
                }
                ShaderUtil.CompilePass(variant,pass,true);
                Require(ShaderUtil.IsPassCompiled(variant,pass) && variant.SetPass(pass),
                    "GD outline compiles and binds with layer combination "+bits);
            }
        }
        finally { UnityEngine.Object.DestroyImmediate(variant); }
    }

    private static void ValidateOutlineCorrection()
    {
        bool active=subject.activeSelf;
        float size=camera.orthographicSize;
        subject.SetActive(false);camera.orthographicSize=1;
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var filter=cube.GetComponent<MeshFilter>();
        Mesh mesh=UnityEngine.Object.Instantiate(filter.sharedMesh);
        if(mesh.tangents.Length!=mesh.vertexCount)mesh.RecalculateTangents();
        var material=new Material(shader);
        try
        {
            filter.sharedMesh=mesh;cube.GetComponent<Renderer>().sharedMaterial=material;
            material.SetFloat("_SurfaceEnabled",0);material.SetFloat("_CastShadows",0);
            material.SetFloat("_EnableOutline",1);material.SetColor("_OutlineColor",Color.white);
            material.SetFloat("_OutlineLighting",0);material.SetFloat("_OutlineShadow",0);
            EffectMaterialUtility.Sync(material);
            Vector4[] tangents=mesh.tangents;
            EncodeCorrectionFixture(mesh,.5f);
            CompareOutlineFixture(cube,mesh,material,1,0,true,1,"RGB direction matches an extruded reference mesh");
            CompareOutlineFixture(cube,mesh,material,2,0,true,.5f,"RGBA uses alpha directly for width");
            CompareOutlineFixture(cube,mesh,material,2,1,true,.5f,"RGBA ignores the legacy width channel");
            for(int i=0;i<tangents.Length;i+=2)tangents[i].w=-tangents[i].w;
            mesh.tangents=tangents;EncodeCorrectionFixture(mesh,.5f);
            CompareOutlineFixture(cube,mesh,material,2,0,true,.5f,"RGBA respects mirrored tangent handedness");
            cube.transform.localScale=new Vector3(-1.15f,.6f,.9f);
            cube.transform.rotation=Quaternion.Euler(12,28,18);
            CompareOutlineFixture(cube,mesh,material,1,0,true,1,"RGB direction handles mirrored nonuniform transforms");
            CompareOutlineFixture(cube,mesh,material,2,0,true,.5f,"RGBA handles mirrored nonuniform transforms");
            mesh.tangents=new Vector4[mesh.vertexCount];
            CompareOutlineFixture(cube,mesh,material,2,0,false,.5f,"Degenerate tangent frame falls back to mesh normals");
            mesh.tangents=tangents;
            foreach(float rgb in new[]{0f,.5f,1f})
            {
                mesh.colors=EnumerableColor(mesh.vertexCount,new Color(rgb,rgb,rgb,.5f));
                CompareOutlineFixture(cube,mesh,material,1,0,false,1,"RGB fallback for uniform vertex colour "+rgb);
                CompareOutlineFixture(cube,mesh,material,2,0,false,.5f,"RGBA fallback keeps alpha width for colour "+rgb);
            }
            EncodeCorrectionFixture(mesh,0);
            CompareOutlineFixture(cube,mesh,material,1,0,true,1,"RGB-only correction ignores zero alpha");
            filter.sharedMesh=mesh;material.SetFloat("_OutlineVertexColorMode",2);
            material.SetFloat("_OutlineWidth",.08f);material.SetFloat("_OutlineDeleteZero",1);
            Render();
            Require(readback.GetPixels().All(c=>c.r<.1f),"RGBA zero alpha deletes outline vertices");
            mesh.colors=EnumerableColor(mesh.vertexCount,new Color(.5f,.2f,.8f,1));
            CompareOutlineFixture(cube,mesh,material,0,1,false,.5f,"Legacy vertex width channel stays compatible");
            CompareOutlineFixture(cube,mesh,material,0,0,false,1,"Outline width accepts values above the slider limit",.35f);
            mesh.colors=EnumerableColor(mesh.vertexCount,new Color(.1f,.8f,.2f,0));
            CompareOutlineFixture(cube,mesh,material,3,4,false,1,"GD without a provider falls back to mesh normals and full width");
            Require(material.IsKeywordEnabled("_HO_GD_OUTLINE"),"Selecting GD enables its local vertex keyword");
            material.SetFloat("_OutlineVertexColorMode",2);EffectMaterialUtility.Sync(material);
            Require(!material.IsKeywordEnabled("_HO_GD_OUTLINE"),"Leaving GD disables its local vertex keyword");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(cube);UnityEngine.Object.DestroyImmediate(mesh);
            UnityEngine.Object.DestroyImmediate(material);subject.SetActive(active);camera.orthographicSize=size;
        }
    }
    private static Color[] EnumerableColor(int count,Color value)
    {
        var colors=new Color[count];for(int i=0;i<count;i++)colors[i]=value;return colors;
    }
    private static void EncodeCorrectionFixture(Mesh mesh,float alpha)
    {
        var colors=new Color[mesh.vertexCount];var normals=mesh.normals;var tangents=mesh.tangents;var vertices=mesh.vertices;
        for(int i=0;i<colors.Length;i++)
        {
            Vector3 n=normals[i].normalized,t=((Vector3)tangents[i]).normalized;
            Vector3 b=Vector3.Cross(n,t).normalized*tangents[i].w,d=vertices[i].normalized;
            colors[i]=new Color(Vector3.Dot(d,t)*.5f+.5f,Vector3.Dot(d,b)*.5f+.5f,Vector3.Dot(d,n)*.5f+.5f,alpha);
        }
        mesh.colors=colors;
    }
    private static void CompareOutlineFixture(GameObject cube,Mesh mesh,Material material,int mode,int channel,bool smooth,float widthScale,string message,float width=.08f)
    {
        var filter=cube.GetComponent<MeshFilter>();filter.sharedMesh=mesh;
        material.SetFloat("_OutlineVertexColorMode",mode);material.SetFloat("_OutlineVertexWidth",channel);
        EffectMaterialUtility.Sync(material);
        material.SetFloat("_OutlineWidth",width);material.SetFloat("_OutlineDeleteZero",1);
        Render();Color[] actual=readback.GetPixels();
        var reference=UnityEngine.Object.Instantiate(mesh);
        try
        {
            var vertices=mesh.vertices;var normals=mesh.normals;Matrix4x4 matrix=cube.transform.localToWorldMatrix;
            Matrix4x4 inverse=matrix.inverse;
            for(int i=0;i<vertices.Length;i++)
            {
                Vector3 direction=smooth?matrix.MultiplyVector(vertices[i].normalized).normalized:
                    inverse.transpose.MultiplyVector(normals[i]).normalized;
                vertices[i]+=inverse.MultiplyVector(direction*(width*widthScale));
            }
            reference.vertices=vertices;reference.RecalculateBounds();filter.sharedMesh=reference;
            material.SetFloat("_OutlineWidth",0);material.SetFloat("_OutlineDeleteZero",0);
            Render();Color[] expected=readback.GetPixels();int different=0,visible=0;
            for(int i=0;i<actual.Length;i++)
            {
                if(Mathf.Abs(actual[i].r-expected[i].r)>.1f)different++;
                if(actual[i].r>.9f)visible++;
            }
            Require(visible>200&&different<actual.Length*.005f,message+" (pixel differences "+different+")");
        }
        finally{filter.sharedMesh=mesh;UnityEngine.Object.DestroyImmediate(reference);}
    }

    private static void ValidateInteriorStencilMask(Material source)
    {
        var material=new Material(source);material.SetFloat("_OutlineWidth",.08f);
        var old=subject.GetComponent<Renderer>().sharedMaterial;
        subject.GetComponent<Renderer>().sharedMaterial=material;
        var other=GameObject.CreatePrimitive(PrimitiveType.Sphere);
        other.transform.position=new Vector3(.25f,.2f,.12f);other.transform.localScale=Vector3.one*.65f;
        other.GetComponent<Renderer>().sharedMaterial=material;
        try
        {
            material.SetFloat("_EnableOutline",0);Render();Color[] baseline=readback.GetPixels();
            material.SetFloat("_EnableOutline",1);Render();Color[] masked=readback.GetPixels();
            int intrusions=0,pixels=0;
            for(int i=0;i<baseline.Length;i++)
            {
                if(!Near(baseline[i],new Color(.2f,.55f,.7f,1),.03f))continue;
                pixels++;if(!Near(masked[i],baseline[i],.03f))intrusions++;
            }
            Require(pixels>500&&intrusions==0,$"Stencil inner mask suppresses intersecting internal hulls ({intrusions} of {pixels} body pixels changed)");
        }
        finally{subject.GetComponent<Renderer>().sharedMaterial=old;UnityEngine.Object.DestroyImmediate(other);UnityEngine.Object.DestroyImmediate(material);}
    }

    private static void ValidateLayerMatCap()
    {
        var original=mat;
        var texture=new Texture2D(64,64,TextureFormat.RGBAFloat,false,true);
        texture.wrapMode=TextureWrapMode.Repeat;texture.filterMode=FilterMode.Bilinear;
        for(int y=0;y<64;y++)for(int x=0;x<64;x++)texture.SetPixel(x,y,new Color((x+.5f)/64,(y+.5f)/64,.2f,1));
        texture.Apply();
        try
        {
            for(int layer=1;layer<=5;layer++)
            {
                mat=new Material(shader);mat.SetFloat("_Lighting",0);mat.SetFloat("_UseShadow",0);
                mat.SetFloat("_MainBlendBase",0);mat.SetColor("_Color",layer==1?Color.white:Color.black);
                string p=layer==1?"_Main":"_Layer"+layer;
                if(layer>1)mat.SetFloat(p+"Enabled",1);
                mat.SetFloat(p+"Mapping",8);mat.SetTexture(p+"Tex",texture);
                subject.GetComponent<Renderer>().sharedMaterial=mat;EffectMaterialUtility.Sync(mat);
                string label="Layer "+layer+" MatCap: ";
                Require(!mat.IsKeywordEnabled("_EFFECT_MATCAP")&&Near(Render(),new Color(.5f,.5f,.2f,1),.025f),label+"works with the separate MatCap effect disabled");
                mat.SetVector(p+"MatCapBlendUV1",new Vector4(1,0,0,0));
                Require(Near(Render(),new Color(.2f,.5f,.2f,1),.025f),label+"UV1 blend independently replaces X");
                mat.SetVector(p+"MatCapBlendUV1",new Vector4(0,1,0,0));
                Require(Near(Render(),new Color(.5f,.3f,.2f,1),.025f),label+"UV1 blend independently replaces Y");
                mat.SetVector(p+"MatCapBlendUV1",Vector4.zero);
                mat.SetVector(p+"Orbit",new Vector4(.15f,.1f,0,0));
                Require(Near(Render(),new Color(.35f,.5f,.2f,1),.025f),label+"orbit moves the stamp centre before scaling");
                mat.SetVector(p+"UV",new Vector4(2,2,0,0));
                Require(Near(Render(),new Color(.2f,.5f,.2f,1),.025f),label+"tiling changes stamp size without shifting its orbit");
                mat.SetVector(p+"UV",new Vector4(1,1,0,0));
                mat.SetVector(p+"Orbit",new Vector4(.15f,.1f,0,90));
                Require(Near(Render(),new Color(.5f,.4f,.2f,1),.025f),label+"independent orbit phase");
                mat.SetFloat(p+"Rotation",90);
                Require(Near(Render(),new Color(.4f,.5f,.2f,1),.025f),label+"self-spin changes orientation without rotating the orbit centre");
                mat.SetFloat(p+"Rotation",0);mat.SetVector(p+"Orbit",Vector4.zero);
                mat.SetVector(p+"UV",new Vector4(1,1,2,0));
                Require(Near(Render(),Color.black,.025f),label+"finite stamp masks repeated texture outside its bounds");
                mat.SetFloat(p+"MatCapClamp",0);
                Require(Near(Render(),new Color(.5f,.5f,.2f,1),.025f),label+"repeat is available when clipping is disabled");
                mat.SetFloat(p+"MatCapClamp",1);mat.SetVector(p+"UV",new Vector4(1,1,0,0));
                mat.SetVector(p+"Orbit",new Vector4(.15f,.1f,0,0));
                mat.SetTexture(p+"Mask",texture);mat.SetFloat(p+"MaskMapping",4);
                Require(Near(Render(),new Color(.1225f,.175f,.07f,1),.025f),label+"follow-layer mask uses the same moving coordinates");
                mat.SetTexture(p+"Mask",null);mat.SetVector(p+"Orbit",Vector4.zero);
                mat.SetFloat("_UseMatCap",1);mat.SetFloat("_MatCapBlend",.1f);mat.SetColor("_MatCapColor",Color.red);
                mat.SetFloat("_MatCapBlendMode",1);mat.SetFloat("_MatCapEnableLighting",0);
                EffectMaterialUtility.Sync(mat);
                Require(Near(Render(),new Color(.6f,.5f,.2f,1),.025f),label+"coexists with the separate MatCap effect");
                mat.SetFloat("_UseMatCap",0);EffectMaterialUtility.Sync(mat);
                mat.SetVector(p+"Orbit",new Vector4(.15f,.1f,23,37));mat.SetFloat(p+"Rotation",11);mat.SetFloat(p+"RotationSpeed",-31);
                // URP sets _Time through a command buffer; Shader.GetGlobalVector does not expose that value.
                float started=Time.realtimeSinceStartup;
                Color animated=Render();float time=(started+Time.realtimeSinceStartup)*.5f;
                float phase=(37+23*time)*Mathf.Deg2Rad,spin=(11-31*time)*Mathf.Deg2Rad;
                Vector2 offset=new Vector2(-.15f*Mathf.Cos(phase),-.1f*Mathf.Sin(phase));
                Vector2 expected=new Vector2(Mathf.Cos(spin)*offset.x+Mathf.Sin(spin)*offset.y,-Mathf.Sin(spin)*offset.x+Mathf.Cos(spin)*offset.y)+Vector2.one*.5f;
                Require(Near(animated,new Color(expected.x,expected.y,.2f,1),.025f),label+"simultaneous orbit and spin use independent angular velocities");
                UnityEngine.Object.DestroyImmediate(mat);mat=null;
            }
        }
        finally
        {
            if(mat!=null&&mat!=original)UnityEngine.Object.DestroyImmediate(mat);
            mat=original;subject.GetComponent<Renderer>().sharedMaterial=original;UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    private static void ValidateShadowHDR()
    {
        Material original=mat;
        var material=new Material(shader);
        try
        {
            mat=material;subject.GetComponent<Renderer>().sharedMaterial=material;
            material.SetFloat("_Lighting",0);material.SetFloat("_ShadowBlend",10);
            Color shade=new Color(.65f,.8f,.9f,1);
            material.SetColor("_BrightColor",shade);material.SetColor("_ShadowColor",shade);material.SetColor("_Shadow2Color",shade);
            EffectMaterialUtility.Sync(material);
            foreach(Color input in new[]{new Color(.2f,.45f,.7f,1),new Color(1.8f,3,2.1f,1),new Color(60000,100000,70000,1)})
            {
                material.SetColor("_Color",input);
                Color actual=Render();float peak=Mathf.Max(1,input.maxColorComponent);
                Color expected=Color.black;
                for(int channel=0;channel<3;channel++)
                {
                    float value=input[channel]/peak,tint=shade[channel];
                    expected[channel]=(value+(2*tint-1)*(Mathf.Sqrt(value)-value))*peak;
                }
                Require(Finite(actual)&&actual.r>=0&&actual.g>=0&&actual.b>=0&&Near(actual/peak,expected/peak,.003f),
                    "Standard shadow soft light preserves "+(peak==1?"LDR formula":"HDR energy and nonnegative channels")+" for "+input.ToString("F1")+" -> "+actual.ToString("F1"));
            }
            material.SetColor("_Color",new Color(.3f,.6f,.4f,1));
            material.SetFloat("_Layer4Enabled",1);material.SetColor("_Layer4Color",new Color(1.8f,3,2.1f,1));material.SetFloat("_Layer4Blend",1);
            EffectMaterialUtility.Sync(material);
            Color layered=Render();
            Require(Finite(layered)&&layered.g>layered.r&&layered.g>layered.b&&layered.r>0&&layered.b>0,
                "Standard shadow soft light retains green HDR additive layer without purple inversion");
            material.SetFloat("_Layer4Enabled",0);EffectMaterialUtility.Sync(material);
        }
        finally
        {
            mat=original;subject.GetComponent<Renderer>().sharedMaterial=original;UnityEngine.Object.DestroyImmediate(material);
        }
    }

    private static Color Render()
    {
        camera.Render();
        var old=RenderTexture.active;
        RenderTexture.active=target;
        readback.ReadPixels(new Rect(0,0,128,128),0,0);
        readback.Apply();
        RenderTexture.active=old;
        return readback.GetPixel(64,64);
    }
    private static bool Near(Color a,Color b,float epsilon) =>
        Mathf.Abs(a.r-b.r)<epsilon&&Mathf.Abs(a.g-b.g)<epsilon&&Mathf.Abs(a.b-b.b)<epsilon;
    private static bool Finite(Color c) => !float.IsNaN(c.r)&&!float.IsInfinity(c.r)&&
        !float.IsNaN(c.g)&&!float.IsInfinity(c.g)&&!float.IsNaN(c.b)&&!float.IsInfinity(c.b);
    private static void Require(bool value,string message)
    {
        if(!value)throw new Exception("FAILED: "+message);
        Checks.Add("PASS "+message);
    }
}
