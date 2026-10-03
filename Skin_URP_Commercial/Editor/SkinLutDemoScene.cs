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

        [MenuItem("Tools/HoShader/Skin/Create Palette Comparison Scene")]
        public static void CreatePaletteScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreatePaletteScene("Assets", true);
        }

        public static string CreatePaletteScene(string parentFolder, bool selectScene)
        {
            string folder = AssetDatabase.GenerateUniqueAssetPath(parentFolder + "/Skin Palette Comparison");
            AssetDatabase.CreateFolder(parentFolder, System.IO.Path.GetFileName(folder));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.1f, 0.1f, 0.1f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.fog = false;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            for (int i = 0; i < SkinLutAssets.PaletteNames.Length; i++)
            {
                float x = (i % 3 - 1) * 4.5f;
                float y = (1 - i / 3) * 3.3f;
                AddPaletteLabel(SkinLutAssets.PaletteNames[i], new Vector3(x, y + 1.22f, -1.5f), font);
                for (int warm = 0; warm < 2; warm++)
                {
                    string name = SkinLutAssets.PaletteNames[i] + (warm == 0 ? " Cool" : " Warm");
                    var material = new Material(Shader.Find("HoShader/Skin/URP/Skin")) { name = name };
                    material.SetTexture("_SkinResponseLUT", AssetDatabase.LoadAssetAtPath<Texture2D>(SkinLutAssets.PalettePath(i)));
                    material.SetFloat("_SkinResponseWeight", warm);
                    material.SetColor("_BaseColor", new Color(0.72f, 0.62f, 0.58f, 1));
                    material.SetFloat("_Smoothness", 0.35f);
                    AssetDatabase.CreateAsset(material, folder + "/" + name + ".mat");
                    SkinMaterialUtility.ValidateMaterial(material);
                    var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphere.name = name;
                    sphere.transform.position = new Vector3(x + (warm == 0 ? -0.9f : 0.9f), y, 0);
                    sphere.transform.localScale = new Vector3(1.6f, 1.9f, 1.6f);
                    sphere.GetComponent<Renderer>().sharedMaterial = material;
                    AddPaletteLabel(warm == 0 ? "Cool" : "Warm", sphere.transform.position + new Vector3(0, -1.15f, -1.5f), font);
                }
            }
            var light = new GameObject("Main Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(20, 70, 0);
            var camera = new GameObject("Palette Comparison Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true;
            camera.orthographicSize = 5.1f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.032f, 0.042f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 30;
            AssetDatabase.SaveAssets();
            string scene = folder + "/Palette Comparison.unity";
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scene);
            if (selectScene) Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene);
            return scene;
        }

        private static void AddPaletteLabel(string text, Vector3 position, Font font)
        {
            var label = new GameObject(text, typeof(TextMesh)).GetComponent<TextMesh>();
            label.transform.position = position;
            label.text = text;
            label.font = font;
            label.fontSize = 48;
            label.characterSize = 0.07f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(0.8f, 0.85f, 0.9f);
            label.GetComponent<Renderer>().sharedMaterial = font.material;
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
