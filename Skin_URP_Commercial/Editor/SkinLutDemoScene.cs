using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.SkinURP.Editor
{
    /// <summary>Creates a self-contained comparison scene using only Unity primitives and our assets.</summary>
    public static class SkinLutDemoScene
    {
        [MenuItem("Tools/HoShader/Skin/Create LUT Comparison Scene")]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateScene("Assets", true);
        }

        [MenuItem("Tools/HoShader/Skin/Create Specular Comparison Scene")]
        public static void CreateSpecularScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateScene("Assets", true, true);
        }

        [MenuItem("Tools/HoShader/Skin/Create Rim Comparison Scene")]
        public static void CreateRimScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateScene("Assets", true, false, true);
        }

        public static string CreateScene(string parentFolder, bool selectScene, bool specularComparison = false, bool rimComparison = false)
        {
            string comparison = rimComparison ? "Rim Comparison" : (specularComparison ? "Specular Comparison" : "LUT Comparison");
            string folder = AssetDatabase.GenerateUniqueAssetPath(parentFolder + "/Skin " + comparison);
            AssetDatabase.CreateFolder(parentFolder, System.IO.Path.GetFileName(folder));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.16f, 0.16f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.fog = false;

            string[] names = rimComparison ? new[] { "Off", "Rim", "RimShade", "Both" } :
                (specularComparison ? new[] { "Wide Only", "Balanced", "Oily" } : new[] { "Natural Warm", "Natural Cool", "Soft Warm" });
            for (int i = 0; i < names.Length; i++)
            {
                var material = new Material(Shader.Find("HoShader/Skin/URP/Skin")) { name = names[i] };
                material.SetTexture("_SkinResponseLUT", AssetDatabase.LoadAssetAtPath<Texture2D>(SkinLutAssets.PalettePath(!specularComparison && !rimComparison && i == 2 ? 1 : 0)));
                material.SetColor("_BaseColor", new Color(0.76f, 0.48f, 0.34f, 1));
                material.SetFloat("_Smoothness", specularComparison ? 0.4f : 0.35f);
                material.SetFloat("_SkinResponseWeight", !specularComparison && !rimComparison && i == 1 ? 0.0f : 1.0f);
                if (specularComparison)
                {
                    material.SetFloat("_OilWeight", i == 0 ? 0 : (i == 1 ? 0.35f : 0.8f));
                    material.SetFloat("_OilSharpness", 0.55f);
                }
                if (rimComparison)
                {
                    material.SetFloat("_EnableRim", i == 1 || i == 3 ? 1 : 0);
                    material.SetFloat("_EnableRimShade", i >= 2 ? 1 : 0);
                    material.SetFloat("_RimPower", 2);
                    material.SetFloat("_RimBorder", 0.25f);
                    material.SetFloat("_RimIntensity", 0.6f);
                    material.SetFloat("_RimBackIntensity", 0.4f);
                    material.SetFloat("_RimShadeBorder", 0.35f);
                }
                SkinMaterialUtility.ValidateMaterial(material);
                AssetDatabase.CreateAsset(material, folder + "/" + names[i] + ".mat");
                SkinMaterialUtility.ValidateMaterial(material);

                SkinLutAssets.BakeCurve(SkinLutAssets.MaterialCurve(material));
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = names[i];
                sphere.transform.position = new Vector3((i - (names.Length - 1) * 0.5f) * 2.5f, 0, 0);
                sphere.transform.localScale = new Vector3(2.0f, 2.35f, 2.0f);
                sphere.GetComponent<Renderer>().sharedMaterial = material;
            }
            var light = new GameObject("Main Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = Color.white;
            // Received shadows have a separate validation fixture.
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(20, specularComparison ? 30 : 55, 0);

            var camera = new GameObject("Comparison Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 0, -8);
            camera.transform.rotation = Quaternion.identity;
            camera.orthographic = true;
            camera.orthographicSize = rimComparison ? 2.1f : 1.75f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.032f, 0.042f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 30f;
            camera.allowHDR = true;
            AssetDatabase.SaveAssets();
            string scene = folder + "/" + comparison + ".unity";
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scene);
            if (selectScene) Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene);
            return scene;
        }
    }
}
