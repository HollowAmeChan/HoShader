using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HoShader.EffectBIRP.Editor
{
    public static class EffectDemoBuilder
    {
        public static string SamplePath
        {
            get
            {
                string path=AssetDatabase.GetAssetPath(Shader.Find("Ho/Effect/BIRP/Layered Toon"));
                int index=path.IndexOf("/Runtime/Shaders/",System.StringComparison.Ordinal);
                return (index>=0?path.Substring(0,index):"Packages/com.hoshader.effect-birp")+"/Samples/CosmicCat";
            }
        }
        private const string DemoPath = "Assets/HoShaderEffectDemo";

        // Blender stores scene-linear colours; Unity material colour properties are authored in sRGB.
        public static void ConfigureCosmicCat(Material m)
        {
            ConfigureNativeShadow(m);
            m.SetFloat("_UseMatCap",0);
            m.SetFloat("_UseRim",0);
            m.SetTexture("_MainTex",AssetDatabase.LoadAssetAtPath<Texture2D>(SamplePath+"/Eye_WindowBase.png"));
            m.SetColor("_Color",Color.white);
            m.SetFloat("_MainMapping",4);
            m.SetVector("_MainUV",new Vector4(3.16f,3.16f,0,0));
            m.SetFloat("_MainRotation",16.3f);
            m.SetVector("_MainPivot",Vector4.zero);
            m.SetFloat("_Layer2Enabled",1);
            m.SetColor("_Layer2Color",new Color(.36288464f,.68152052f,.27932507f,1).gamma);
            m.SetTexture("_Layer2Mask",AssetDatabase.LoadAssetAtPath<Texture2D>(SamplePath+"/Eye_SpatialMask.png"));
            m.SetFloat("_Layer2Mapping",0);
            m.SetFloat("_Layer2MaskMapping",0);
            m.SetFloat("_Layer2MaskChannel",0);
            m.SetFloat("_Layer2Blend",0);
            m.SetFloat("_Layer3Enabled",1);
            m.SetColor("_Layer3Color",new Color(1,.90523005f,.49177289f,1).gamma);
            m.SetFloat("_Layer3Mapping",4);
            m.SetVector("_Layer3UV",new Vector4(.5f,.5f,0,0));
            m.SetFloat("_Layer3Rotation",29.9f);
            m.SetVector("_Layer3Pivot",Vector4.zero);
            m.SetTexture("_Layer3Mask",AssetDatabase.LoadAssetAtPath<Texture2D>(SamplePath+"/Eye_WindowAccentMask.png"));
            m.SetFloat("_Layer3MaskMapping",4);
            m.SetFloat("_Lighting",1);
            m.SetFloat("_LightMin",.1f);
            m.SetFloat("_EnableOutline",1);
            m.SetFloat("_OutlineWidth",.002f);
            EffectMaterialUtility.ApplyRenderMode(m,0);
        }

        // The demo authors ordinary shader parameters; no temporary curve/LUT tooling is required.
        private static void ConfigureNativeShadow(Material material)
        {
            material.SetFloat("_UseShadow",1);
            material.SetFloat("_ShadowStrength",1);
            material.SetFloat("_ShadowAOInfluence",1);
            material.SetColor("_ShadowColor",new Color(.51770115f,.62941158f,.58982527f,1).gamma);
            material.SetColor("_Shadow2ndColor",Color.white);
            material.SetColor("_Shadow3rdColor",new Color(0,0,0,0));
            material.SetFloat("_ShadowBorder",.77f);material.SetFloat("_ShadowBlur",.04f);
            material.SetFloat("_Shadow2ndBorder",.505f);material.SetFloat("_Shadow2ndBlur",.2f);
            material.SetFloat("_Shadow3rdBorder",.25f);material.SetFloat("_Shadow3rdBlur",.1f);
            material.SetFloat("_ShadowNormalStrength",1);material.SetFloat("_Shadow2ndNormalStrength",1);material.SetFloat("_Shadow3rdNormalStrength",1);
            material.SetFloat("_ShadowReceive",1);material.SetFloat("_Shadow2ndReceive",1);material.SetFloat("_Shadow3rdReceive",0);
            material.SetColor("_ShadowBorderColor",new Color(1,.1f,0,1));material.SetFloat("_ShadowBorderRange",.08f);
            material.SetFloat("_ShadowMainStrength",0);material.SetFloat("_ShadowEnvStrength",0);material.SetFloat("_BackfaceForceShadow",0);
            foreach(string texture in new[]{"_ShadowStrengthMask","_ShadowReceiveMask","_ShadowColorTex","_Shadow2ndColorTex","_Shadow3rdColorTex"})
                material.SetTexture(texture,null);
            material.SetFloat("_AODarken",0);
        }

        [MenuItem("HoShader/Effect BIRP/创建五层与飞碟眼睛演示")]
        public static void CreateDemo()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildDemo();
        }

        public static void BuildDemo()
        {
            Directory.CreateDirectory(DemoPath);
            AssetDatabase.Refresh();
            var shader = Shader.Find("Ho/Effect/BIRP/Layered Toon");
            var eye = GetMaterial("CosmicCat_Eye",shader);
            ConfigureCosmicCat(eye);
            EffectMaterialUtility.InnerOutline(eye);
            // This double-outline demo explicitly opts in; the generic inner preset keeps outlines off.
            eye.SetFloat("_EnableOutline",1);
            var outer = GetMaterial("CosmicCat_OuterOutline",shader);
            outer.CopyPropertiesFromMaterial(eye);
            EffectMaterialUtility.OuterOutline(outer);
            outer.SetFloat("_OutlineWidth",.004f);
            EditorUtility.SetDirty(eye);EditorUtility.SetDirty(outer);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root = new GameObject("HoShader Effect BIRP");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(SamplePath+"/Eye_Surface.obj");
            if(source != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                model.name="Cosmic Cat Eye - replace UV mask after authoring";
                model.transform.SetParent(root.transform);
                foreach(var renderer in model.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=eye;
                var copy=Object.Instantiate(model,root.transform);
                copy.name="White outer outline - stencil exclusion";
                foreach(var renderer in copy.GetComponentsInChildren<Renderer>())renderer.sharedMaterial=outer;
            }
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name="Layer projection preview";
            sphere.transform.SetParent(root.transform);
            sphere.transform.position=new Vector3(-.8f,.9f,.45f);
            sphere.transform.localScale=Vector3.one*.35f;
            var preview=GetMaterial("FiveLayer_Preview",shader);
            ConfigureCosmicCat(preview);
            // This separate preview exposes the window base while the authored spatial mask is pending.
            preview.SetFloat("_Layer2Weight",.35f);
            preview.SetFloat("_MainAspect",1);
            EffectMaterialUtility.InnerOutline(preview);
            preview.SetFloat("_EnableOutline",1);
            sphere.GetComponent<Renderer>().sharedMaterial=preview;
            EditorUtility.SetDirty(preview);
            var sphereShell=Object.Instantiate(sphere,root.transform);
            sphereShell.name="Preview outer outline";
            sphereShell.GetComponent<Renderer>().sharedMaterial=outer;
            var light=new GameObject("Key Light").AddComponent<Light>();
            light.type=LightType.Directional;
            light.transform.rotation=Quaternion.Euler(35,155,0);
            light.shadows=LightShadows.Soft;
            RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.35f,.35f,.35f);
            var camera=new GameObject("Preview Camera").AddComponent<Camera>();
            camera.tag="MainCamera";
            camera.transform.position=new Vector3(-.15f,.93f,2.6f);
            camera.transform.LookAt(new Vector3(-.15f,.93f,.4f));
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=new Color(.07f,.075f,.09f);
            camera.fieldOfView=28;
            camera.nearClipPlane=.01f;
            EditorSceneManager.SaveScene(scene,DemoPath+"/EffectBIRP_Demo.unity");
            AssetDatabase.SaveAssets();
            var prefabPath=DemoPath+"/CosmicCat_Eye.prefab";
            if(root.transform.childCount>=2)
            {
                var eyeRoot=new GameObject("CosmicCat_Eye");
                for(int i=0;i<2;i++) Object.Instantiate(root.transform.GetChild(i).gameObject,eyeRoot.transform);
                PrefabUtility.SaveAsPrefabAsset(eyeRoot,prefabPath);
                Object.DestroyImmediate(eyeRoot);
            }
            AssetDatabase.Refresh();
            Selection.activeObject=eye;
            Debug.Log("HoShader Effect demo created: "+DemoPath);
        }
        private static Material GetMaterial(string name,Shader shader)
        {
            string path=DemoPath+"/"+name+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m!=null)return m;
            m=new Material(shader){name=name};
            AssetDatabase.CreateAsset(m,path);
            return m;
        }
    }

    internal sealed class EffectSampleTextureImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if(!assetPath.Contains("/Samples/CosmicCat/"))return;
            var importer=(TextureImporter)assetImporter;
            importer.sRGBTexture=assetPath.EndsWith("Eye_WindowBase.png");
            importer.alphaSource=TextureImporterAlphaSource.None;
            importer.wrapMode=TextureWrapMode.Repeat;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled=true;
        }
    }
}
