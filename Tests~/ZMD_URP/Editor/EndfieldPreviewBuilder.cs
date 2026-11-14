using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Editor;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    // Runs only inside the isolated test project. No proprietary assets enter the UPM.
    public static class EndfieldPreviewBuilder
    {
        const string Source = "Assets/EndfieldLocal/ENDMINF";
        const string Generated = "Assets/EndfieldPreview";
        static string results;
        static GameObject character;
        static Camera camera;
        static Light key;
        static UniversalRendererData rendererData;
        static AnimationClip[] clips;
        static Material[] materials;
        static int stage;
        static readonly List<string> checks = new List<string>();

        [MenuItem("HoShader/Endfield/Build local preview")]
        public static void Build()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                results = Path.GetFullPath("TestResults/Endfield");
                Directory.CreateDirectory(results);
                if(File.Exists(Path.Combine(results,"failure.txt")))File.Delete(Path.Combine(results,"failure.txt"));
                if(AssetDatabase.IsValidFolder(Generated))AssetDatabase.DeleteAsset(Generated);
                Directory.CreateDirectory(Generated + "/Materials");
                AssetDatabase.Refresh();
                PlayerSettings.colorSpace = ColorSpace.Linear;
                PlayerSettings.companyName = "HoShader";
                PlayerSettings.productName = "Endfield Material Preview";
                PlayerSettings.defaultScreenWidth = 1280;
                PlayerSettings.defaultScreenHeight = 900;
                PlayerSettings.runInBackground = true;
                ImportTextures();
                ImportStageTextures();
                var prepared = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets/EndfieldLocal/Prepared" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<AnimationClip>(AssetDatabase.GUIDToAssetPath(g))).Where(c => c != null).ToArray();
                if (prepared.Length < 3)
                    prepared = EndfieldAssetPreparation.Prepare(Source,"Assets/EndfieldLocal/Prepared", Path.Combine(results,"animation-preparation.json")).clips;
                clips = prepared.OrderBy(c => c.name.Contains("overview_loop") ? 0 : 1).ToArray();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                CreatePipeline();
                CreateStage();
                CreateCharacter();
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),Generated + "/EndministratorPreview.unity");
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Generated + "/EndministratorPreview.unity",true) };
                stage = -5;
                EditorApplication.update += Tick;
            }
            catch (Exception e) { Fail(e); }
        }

        static void ImportTextures()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D",new[] { Source + "/Texture" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                string name = Path.GetFileNameWithoutExtension(path);
                bool ramp = name.EndsWith("_RD") || name.EndsWith("_RS") || name.Contains("lut_");
                bool color = name.EndsWith("_D") || name.EndsWith("_E") || ramp;
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = color;
                importer.alphaIsTransparency = false;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = !ramp;
                importer.wrapMode = ramp || name.Contains("SDF") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
        }

        static void ImportStageTextures()
        {
            const string root = "Assets/EndfieldLocal/MenuStage/Textures";
            if (!AssetDatabase.IsValidFolder(root)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                string name = Path.GetFileNameWithoutExtension(path);
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = !name.Equals("GroundPattern", StringComparison.OrdinalIgnoreCase);
                importer.isReadable = name.Equals("EndfieldEnvironment003", StringComparison.OrdinalIgnoreCase);
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.wrapMode = name.Equals("GroundPattern", StringComparison.OrdinalIgnoreCase)
                    ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
        }

        static void CreatePipeline()
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            rendererData.name = "Stock URP - zero renderer features";
            rendererData.renderingMode = RenderingMode.Forward;
            AssetDatabase.CreateAsset(rendererData,Generated + "/PreviewRenderer.asset");
            var pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            pipeline.name = "Endfield Material Only URP";
            var so = new SerializedObject(pipeline);
            so.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            so.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            pipeline.shadowDistance = 12;
            pipeline.msaaSampleCount = 4;
            pipeline.supportsHDR = true;
            pipeline.supportsCameraDepthTexture = true;
            AssetDatabase.CreateAsset(pipeline,Generated + "/PreviewURP.asset");
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            QualitySettings.shadows = UnityEngine.ShadowQuality.All;
            QualitySettings.shadowResolution = UnityEngine.ShadowResolution.High;
            QualitySettings.vSyncCount = 1;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f,0.26f,0.28f);
            RenderSettings.ambientEquatorColor = new Color(0.16f,0.17f,0.18f);
            RenderSettings.ambientGroundColor = new Color(0.08f,0.08f,0.08f);
            RenderSettings.ambientIntensity = 1;
            RenderSettings.fog = false;
            CreateStudioReflection();
            Check(rendererData.rendererFeatures.Count == 0,"No custom Renderer Feature installed");
        }

        static void CreateStudioReflection()
        {
            const int size=64;
            var cube=new Cubemap(size,TextureFormat.RGBAHalf,true){name="Neutral softbox reflection"};
            var environment=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EndfieldLocal/MenuStage/Textures/EndfieldEnvironment003.png");
            bool usedSourceEnvironment=environment!=null && environment.isReadable;
            for(int face=0;face<6;face++)
            {
                var colors=new Color[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    float u=(x+0.5f)/size*2-1,v=(y+0.5f)/size*2-1;
                    Vector3 d=face==0?new Vector3(1,-v,-u):face==1?new Vector3(-1,-v,u):face==2?new Vector3(u,1,v):face==3?new Vector3(u,-1,-v):face==4?new Vector3(u,-v,1):new Vector3(-u,-v,-1);
                    d.Normalize();
                    if (usedSourceEnvironment)
                    {
                        // The supplied stage uses a dry equirectangular environment for non-camera rays.
                        float longitude=Mathf.Atan2(d.z,d.x)+EndfieldMenuStage.SourceEnvironmentRotationDegrees*Mathf.Deg2Rad;
                        float latitude=Mathf.Asin(Mathf.Clamp(d.y,-1,1));
                        float eu=longitude/(2*Mathf.PI)+0.5f;
                        float ev=0.5f-latitude/Mathf.PI;
                        eu=Mathf.Repeat(eu,1); ev=Mathf.Clamp01(ev);
                        Color source=environment.GetPixelBilinear(eu,ev);
                        // The packed source is an sRGB LDR panorama; convert it to
                        // linear cubemap values before the HDRP/URP reflection sample.
                        source.r=Mathf.GammaToLinearSpace(source.r);
                        source.g=Mathf.GammaToLinearSpace(source.g);
                        source.b=Mathf.GammaToLinearSpace(source.b);
                        float lum=source.r*0.2126f+source.g*0.7152f+source.b*0.0722f;
                        source=Color.Lerp(new Color(lum,lum,lum),source,0.9f)*1.2f*1.1f;
                        colors[y*size+x]=source;
                    }
                    else
                    {
                        Color c=Color.Lerp(new Color(.06f,.065f,.075f),new Color(.45f,.48f,.52f),d.y*.5f+.5f);
                        float keyBox=Mathf.Pow(Mathf.Max(0,Vector3.Dot(d,new Vector3(-.5f,.7f,.5f).normalized)),28);
                        float fillBox=Mathf.Pow(Mathf.Max(0,Vector3.Dot(d,new Vector3(.8f,.2f,-.3f).normalized)),38);
                        colors[y*size+x]=c+Color.white*(keyBox*2.5f+fillBox);
                    }
                }
                cube.SetPixels(colors,(CubemapFace)face);
            }
            cube.Apply(true,false);
            cube.name=usedSourceEnvironment?"Endfield dry environment reflection":"Neutral softbox reflection";
            AssetDatabase.CreateAsset(cube,Generated+"/StudioReflection.cubemap");
            RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture=cube;
            var probe=new GameObject("Character reflection",typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
            probe.mode=ReflectionProbeMode.Custom;probe.customBakedTexture=cube;probe.size=Vector3.one*30;probe.intensity=1;
        }

        static void CreateStage()
        {
            key = new GameObject("Key - neutral softbox",typeof(Light)).GetComponent<Light>();
            EndfieldMenuStage.ConfigureSourceKey(key);
            key.shadowBias = 0.035f;
            key.shadowNormalBias = 0.15f;
            var stageShader=Shader.Find("Hidden/HoShader/Endfield/MenuStage");
            Check(stageShader!=null,"Local Endfield menu stage shader imported");
            var groundMat=new Material(stageShader){name="XIYAG menu ground"};
            groundMat.SetTexture("_PatternMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EndfieldLocal/MenuStage/Textures/GroundPattern.png"));
            AssetDatabase.CreateAsset(groundMat,Generated+"/MenuGround.mat");
            var backdropMat=new Material(stageShader){name="XIYAG menu gray gradient"};backdropMat.SetFloat("_StageMode",1);
            AssetDatabase.CreateAsset(backdropMat,Generated+"/MenuBackdrop.mat");
            EndfieldMenuStage.CreateStage(groundMat,backdropMat,"Assets/EndfieldLocal/MenuStage/EndfieldUIStage.fbx");
            camera = new GameObject("Preview Camera",typeof(Camera),typeof(UniversalAdditionalCameraData)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            EndfieldMenuStage.ConfigureSourceCamera(camera);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f,0.15f,0.19f);
            camera.fieldOfView = 28;
            camera.allowHDR = true; camera.allowMSAA = true;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.Neutral);
            var grading=profile.Add<ColorAdjustments>();grading.postExposure.Override(0.1f);grading.contrast.Override(8);
            var bloom = profile.Add<Bloom>(); bloom.intensity.Override(0.12f); bloom.threshold.Override(1.2f);
            AssetDatabase.CreateAsset(profile,Generated + "/StudioVolume.asset");
            var volume = new GameObject("Neutral tone mapping",typeof(Volume)).GetComponent<Volume>();
            volume.isGlobal = true; volume.sharedProfile = profile;
        }

        static Texture2D Tex(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "/Texture/" + name + ".png");
        static void SetTex(Material m,string slot,string name) { var t=Tex(name); if(t!=null)m.SetTexture(slot,t); }
        static bool TrySourceFloat(Material source,string property,out float value)
        {
            value=0;
            if(source==null)return false;
            var floats=new SerializedObject(source).FindProperty("m_SavedProperties.m_Floats");
            for(int i=0;i<floats.arraySize;i++)
            {
                var entry=floats.GetArrayElementAtIndex(i);
                if(entry.FindPropertyRelative("first").stringValue!=property)continue;
                value=entry.FindPropertyRelative("second").floatValue;
                return true;
            }
            return false;
        }
        static bool TrySourceColor(Material source,string property,out Color value)
        {
            value=Color.white;
            if(source==null)return false;
            var colors=new SerializedObject(source).FindProperty("m_SavedProperties.m_Colors");
            for(int i=0;i<colors.arraySize;i++)
            {
                var entry=colors.GetArrayElementAtIndex(i);
                if(entry.FindPropertyRelative("first").stringValue!=property)continue;
                value=entry.FindPropertyRelative("second").colorValue;
                return true;
            }
            return false;
        }
        static void SetSourceTexture(Material source,Material target,string original,string destination)
        {
            if(source==null)return;
            var entries = new SerializedObject(source).FindProperty("m_SavedProperties.m_TexEnvs");
            for(int i=0;i<entries.arraySize;i++)
            {
                var entry=entries.GetArrayElementAtIndex(i);
                if(entry.FindPropertyRelative("first").stringValue!=original)continue;
                var second=entry.FindPropertyRelative("second");
                var texture=second.FindPropertyRelative("m_Texture").objectReferenceValue as Texture;
                if(texture!=null)target.SetTexture(destination,texture);
                var scale=second.FindPropertyRelative("m_Scale");
                var offset=second.FindPropertyRelative("m_Offset");
                if(scale!=null && offset!=null)
                {
                    target.SetTextureScale(destination,new Vector2(scale.vector4Value.x,scale.vector4Value.y));
                    target.SetTextureOffset(destination,new Vector2(offset.vector4Value.x,offset.vector4Value.y));
                }
                return;
            }
        }
        static Material ConvertMaterial(Material source)
        {
            string name=source!=null?source.name:"Unknown";
            var m=new Material(Shader.Find("HoShader/Endfield/URP/Character")){name=name+"_ZMD"};
            foreach(var map in new[]{new[]{"_BaseMap","_BaseMap"},new[]{"_NormalMap","_BumpMap"},new[]{"_MetallicGlossMap","_PackedMap"},
                new[]{"_DiffuseRampTex","_DiffRampMap"},new[]{"_SpecularRampTex","_SpecRampMap"},new[]{"_SpecRampTex","_SpecRampMap"},
                new[]{"_SDFLightmap","_SDFLightmap"},new[]{"_SDFMask","_SDFMask"},new[]{"_HairLineTex","_HairLineMap"},
                new[]{"_HighLightRangeTex","_FaceHighlightMap"}})
                SetSourceTexture(source,m,map[0],map[1]);
            int type=name.Contains("face")?2:name.Contains("hair_01")?3:name.Contains("iris")?4:name.Contains("body")?0:1;
            m.SetFloat("_MaterialType",type);
            m.SetFloat("_UsePackedMap",m.GetTexture("_PackedMap")!=null?1:0);
            m.SetFloat("_UseDiffRamp",m.GetTexture("_DiffRampMap")!=null?1:0);
            m.SetFloat("_UseSpecRamp",m.GetTexture("_SpecRampMap")!=null?1:0);
            m.SetFloat("_SpecRampStrength",0.35f);
            m.SetFloat("_Metallic",type==1?1:0);
            m.SetFloat("_Roughness",type==1?1:0.5f);
            m.SetFloat("_SpecularStrength",type==2?0.08f:type==0?0.3f:type==3?1.3f:0.7f);
            m.SetFloat("_IndirectIntensity",1);
            m.SetFloat("_RimStrength",0.035f);
            if(TrySourceColor(source,"_BaseColor",out var baseColor))m.SetColor("_BaseColor",baseColor);
            if(TrySourceColor(source,"_SpecColor",out var specColor))m.SetColor("_SpecColor",specColor);
            if(TrySourceColor(source,"_ShadowCol",out var shadowColor))m.SetColor("_ShadowColor",shadowColor);
            if(TrySourceFloat(source,"_MetallicScale",out var metallicScale))m.SetFloat("_Metallic",metallicScale);
            if(TrySourceFloat(source,"_Smoothness",out var smoothness) && m.GetTexture("_PackedMap")==null)
                m.SetFloat("_Roughness",Mathf.Clamp01(1f-smoothness));
            if(type==1)m.SetColor("_ShadowColor",new Color(0.55f,0.58f,0.62f));
            if(type==0){SetTex(m,"_DiffRampMap","T_actor_common_body_01_RD");m.SetFloat("_UseDiffRamp",m.GetTexture("_DiffRampMap")!=null?1:0);SetTex(m,"_SkinShadowLUT","T_actor_common_femaleskincolor02_lut_D");m.SetFloat("_SkinLutStrength",m.GetTexture("_SkinShadowLUT")!=null?.35f:0);}
            if(type==2)
            {
                SetTex(m,"_DiffRampMap","T_actor_common_face_01_RD");
                if(m.GetTexture("_FaceHighlightMap")==null)SetTex(m,"_FaceHighlightMap","T_actor_common_face_01_hl_M");
                m.SetFloat("_UseDiffRamp",0); // Skin LUT composition is not equivalent to multiplying the ramp's RGB.
                m.SetColor("_ShadowColor",new Color(0.76f,0.62f,0.60f));
                m.SetFloat("_ReceiveShadows",0.25f);
                m.SetFloat("_FaceShadowSoftness",0.035f);
                SetTex(m,"_SkinShadowLUT","T_actor_common_femaleskincolor02_lut_D");m.SetFloat("_SkinLutStrength",m.GetTexture("_SkinShadowLUT")!=null?.42f:0);
            }
            if(type==3)
            {
                m.SetFloat("_Roughness",0.65f);m.SetFloat("_Anisotropy",0.9f);m.SetFloat("_UseSpecRamp",1);
                if(TrySourceFloat(source,"_HairLineStrength",out var lineStrength))m.SetFloat("_HairLineIntensity",lineStrength);
                if(TrySourceFloat(source,"_FstSpecularShift",out var firstShift))m.SetFloat("_AnisoShift",firstShift);
                if(TrySourceFloat(source,"_SecSpecularShift",out var secondShift))m.SetFloat("_HairSecondShift",secondShift);
                if(TrySourceFloat(source,"_SecSpecularStrength",out var secondStrength))m.SetFloat("_HairSecondStrength",secondStrength);
                if(TrySourceFloat(source,"_ProceduralHairlineCount",out var lineCount))m.SetFloat("_HairLineAmount",lineCount);
                if(TrySourceFloat(source,"_HairlineAnisoStrength",out var lineAniso))m.SetFloat("_HairAnisoIntensity",lineAniso);
            }
            if(type==2 && TrySourceFloat(source,"_HighLightRange",out var highlightRange))
                m.SetFloat("_FaceHighlightRange",highlightRange);
            if(type==4){if(m.GetTexture("_BaseMap")==null)SetTex(m,"_BaseMap","T_actor_endminf_iris_01_D");m.SetFloat("_Roughness",0.17f);m.SetFloat("_UsePackedMap",0);m.SetFloat("_ReceiveShadows",0.25f);m.SetFloat("_SpecularStrength",0.05f);SetTex(m,"_EyeMatcap","T_actor_common_matcap_04_D");m.SetFloat("_EyeMatcapStrength",0.12f);}
            if(name.Contains("brow")){m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",0.25f);m.SetFloat("_Cull",0);m.SetFloat("_SpecularStrength",0);}
            if(name.Contains("shadow_common"))
            {
                m.SetFloat("_MaterialType",5);m.SetFloat("_Surface",1);m.SetFloat("_Cull",0);
                m.SetFloat("_AlphaClip",0);m.SetColor("_BaseColor",new Color(0.18f,0.10f,0.13f,0.25f));
            }
            if(name.Contains("cloth_04"))
            {SetTex(m,"_EmissionMap","T_actor_endminf_cloth_04_E");m.SetColor("_EmissionColor",new Color(0.6f,0.8f,1));m.SetFloat("_EmissionStrength",1.2f);}
            EndfieldMaterialUtility.Validate(m,true);
            AssetDatabase.CreateAsset(m,Generated+"/Materials/"+m.name+".mat");
            return m;
        }

        static void CreateCharacter()
        {
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Source+"/endminf.fbx");
            Check(model!=null,"Real ENDMINF model imported");
            character=(GameObject)PrefabUtility.InstantiatePrefab(model);
            character.name="Endministrator - animated material study";
            character.transform.position=Vector3.zero;
            var dictionary=new Dictionary<Material,Material>();
            var renderers=character.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Check(renderers.Length>=10,"Real skinned meshes present: "+renderers.Length);
            foreach(var r in renderers)
            {
                r.sharedMaterials=r.sharedMaterials.Select(m=>{if(!dictionary.TryGetValue(m,out var value)){value=ConvertMaterial(m);dictionary[m]=value;}return value;}).ToArray();
                r.updateWhenOffscreen=true;
                // Source helper shadow overlays need capture/depth identity integration; keep the actual meshes disabled until adapted.
                if(r.sharedMaterials.Any(m=>m.GetFloat("_MaterialType")==5))r.enabled=false;
            }
            materials=dictionary.Values.ToArray();
            var animator=character.GetComponent<Animator>()??character.AddComponent<Animator>();
            animator.applyRootMotion=false; animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var controller=AnimatorController.CreateAnimatorControllerAtPath(Generated+"/PreviewAnimation.controller");
            foreach(var clip in clips){var state=controller.layers[0].stateMachine.AddState(clip.name);state.motion=clip;}
            controller.layers[0].stateMachine.defaultState=controller.layers[0].stateMachine.states[0].state;
            animator.runtimeAnimatorController=controller;
            var basis=character.AddComponent<EndfieldHeadBasis>();
            basis.head=character.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="Bip001 Head");
            if(basis.head==null)basis.head=character.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name.ToLower().EndsWith("head"));
            basis.CalibrateFromRoot();basis.Apply();
            File.WriteAllText(Path.Combine(results,"head-basis.txt"),"head="+(basis.head!=null?basis.head.name:"ROOT FALLBACK")+" localForward="+basis.localForward+" localUp="+basis.localUp);
            Sample(0.5f);
            var bounds=Bounds();
            Check(bounds.size.y>1&&bounds.size.y<3,"Human scale bounds: "+bounds.size);
            File.WriteAllText(Path.Combine(results,"scene-assets.txt"),string.Join("\n",renderers.Select(r=>r.name+" bones="+r.bones.Length+" vertices="+r.sharedMesh.vertexCount+" bounds="+r.bounds)));
            SetCamera(false,0);
            // Preview controls are a local test-project component, never a package dependency.
            var controlsType=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("HoShader.ZMD.Tests.EndfieldPreviewControls")).FirstOrDefault(t=>t!=null);
            if(controlsType!=null)
            {
                var controls=character.AddComponent(controlsType);
                var so=new SerializedObject(controls);
                so.FindProperty("animator").objectReferenceValue=animator;
                so.FindProperty("camera").objectReferenceValue=camera;
                so.FindProperty("keyLight").objectReferenceValue=key;
                so.FindProperty("cameraTarget").objectReferenceValue=character.transform;
                var visor=renderers.Where(r=>r.name.Contains("cloth_03_lod0")||r.name.Contains("cloth_05_lod0")).ToArray();
                var visorProperty=so.FindProperty("optionalVisorRenderers");visorProperty.arraySize=visor.Length;
                for(int i=0;i<visor.Length;i++)visorProperty.GetArrayElementAtIndex(i).objectReferenceValue=visor[i];
                var list=so.FindProperty("clips");list.arraySize=clips.Length;
                for(int i=0;i<clips.Length;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=clips[i];
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static Bounds Bounds(){var all=character.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r=>r.enabled).ToArray();var b=all[0].bounds;foreach(var r in all.Skip(1))b.Encapsulate(r.bounds);return b;}
        static void Sample(float time)
        {var animator=character.GetComponent<Animator>();animator.enabled=false;clips[0].SampleAnimation(character,time);character.GetComponent<EndfieldHeadBasis>()?.Apply();}
        static void SetCamera(bool portrait,float yaw)
        {
            EndfieldMenuStage.ConfigureSourceCamera(camera,portrait?EndfieldMenuStage.CameraPreset.ActiveClosePortrait:EndfieldMenuStage.CameraPreset.FullPortrait);
            if(!portrait)
            {
                var b=Bounds(); var target=new Vector3(b.center.x,Mathf.Lerp(b.min.y,b.max.y,.52f),b.center.z);
                Vector3 direction=camera.transform.forward;
                // Keep the full 1.70 m body inside the source 36.24 deg vertical
                // portrait framing while leaving a small margin for animation sway.
                camera.transform.position=target-direction*3.0f;
                camera.transform.LookAt(target);
            }
            if(Mathf.Abs(yaw)>0.01f){var b=Bounds();var target=new Vector3(b.center.x,portrait?b.max.y-0.22f:b.center.y,b.center.z);camera.transform.RotateAround(target,Vector3.up,yaw);camera.transform.LookAt(target);}
        }
        static void Tick()
        {
            try
            {
                if(++stage<0){EditorApplication.QueuePlayerLoopUpdate();return;}
                if(stage==0){Capture("01-forward-full",false,0);Capture("02-forward-portrait",true,0);Capture("03-forward-threequarter",true,28);}
                if(stage==0)
                {
                    var visor=character.GetComponentsInChildren<Renderer>().Where(r=>r.name.Contains("cloth_03_lod0")||r.name.Contains("cloth_05_lod0")).ToArray();
                    var enabled=visor.Select(r=>r.enabled).ToArray();for(int i=0;i<visor.Length;i++)visor[i].enabled=false;
                    Capture("07-face-without-visor",true,0);
                    for(int i=0;i<visor.Length;i++)visor[i].enabled=enabled[i];
                }
                if(stage==1){Sample(1.5f);Capture("04-motion-second-pose",false,0);rendererData.renderingMode=RenderingMode.ForwardPlus;rendererData.SetDirty();}
                if(stage==4){Capture("05-forwardplus",false,0);rendererData.renderingMode=RenderingMode.Deferred;rendererData.SetDirty();}
                if(stage==7){Capture("06-deferred",false,0);rendererData.renderingMode=RenderingMode.Forward;rendererData.SetDirty();}
                if(stage==8)
                {
                    foreach(int mode in new[]{1,2,4,5,9,10}){foreach(var m in materials)m.SetFloat("_DebugMode",mode);Capture("debug-"+mode,false,0);}
                    foreach(var m in materials)m.SetFloat("_DebugMode",0);
                }
                if(stage==9)
                {
                    var weights=materials.Select(m=>m.GetFloat("_ReceiveShadows")).ToArray();
                    foreach(var m in materials)m.SetFloat("_ReceiveShadows",0);
                    Capture("diagnostic-no-scene-shadow",true,0);
                    for(int i=0;i<materials.Length;i++)materials[i].SetFloat("_ReceiveShadows",weights[i]);
                }
                if(stage==10)
                {
                    foreach(var m in materials)
                    {
                        var errors=ShaderUtil.GetShaderMessages(m.shader).Where(e=>e.severity.ToString()=="Error").Select(e=>e.message).Distinct().ToArray();
                        Check(errors.Length==0,"Shader compiled: "+string.Join(";",errors));
                    }
                    Check(rendererData.rendererFeatures.Count==0,"Material preview remained feature-free");
                    SetCamera(false,0);
                    var animator=character.GetComponent<Animator>();animator.enabled=true;
                    AssetDatabase.SaveAssets();
                    EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),Generated+"/EndministratorPreview.unity");
                    File.WriteAllText(Path.Combine(results,"validation.txt"),string.Join("\n",checks)+"\nRESULT=PASS");
                    EditorApplication.update-=Tick;
                    Debug.Log("ENDFIELD RESULT=PASS "+results);
                    if(Application.isBatchMode)EditorApplication.Exit(0);
                }
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Fail(e);}
        }
        static void Capture(string name,bool portrait,float yaw)
        {
            SetCamera(portrait,yaw);
            int width=portrait?1000:1200,height=portrait?1000:1400;
            var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGBHalf){antiAliasing=4};rt.Create();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
            var previous=RenderTexture.active;RenderTexture.active=rt;
            var read=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);
            read.ReadPixels(new Rect(0,0,width,height),0,0);read.Apply();RenderTexture.active=previous;
            var pixels=read.GetPixels();int invalid=0,magenta=0;
            for(int i=0;i<pixels.Length;i++){var c=pixels[i];if(float.IsNaN(c.r)||float.IsInfinity(c.r))invalid++;if(c.r>0.9f&&c.b>0.9f&&c.g<0.05f)magenta++;pixels[i]=c.gamma;}
            Check(invalid==0&&magenta<100,name+" GPU finite/no error-pink pixels; magenta="+magenta);
            var png=new Texture2D(width,height,TextureFormat.RGB24,false);png.SetPixels(pixels);png.Apply();
            File.WriteAllBytes(Path.Combine(results,name+".png"),png.EncodeToPNG());
            Object.DestroyImmediate(read);Object.DestroyImmediate(png);rt.Release();Object.DestroyImmediate(rt);
        }
        static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);checks.Add("PASS "+message);Debug.Log("ENDFIELD "+message);}
        static void Fail(Exception e){EditorApplication.update-=Tick;Debug.LogException(e);if(results!=null)File.WriteAllText(Path.Combine(results,"failure.txt"),e.ToString());if(Application.isBatchMode)EditorApplication.Exit(1);}
    }
}
