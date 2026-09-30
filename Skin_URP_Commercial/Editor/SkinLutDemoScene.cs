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

        public static string CreateScene(string parentFolder, bool selectScene)
        {
            string folder = AssetDatabase.GenerateUniqueAssetPath(parentFolder + "/Skin LUT Comparison");
            AssetDatabase.CreateFolder(parentFolder, System.IO.Path.GetFileName(folder));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.16f, 0.16f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.fog = false;

            AnimationCurve[] curves =
            {
                AnimationCurve.Linear(0, 0, 1, 1),
                AnimationCurve.EaseInOut(0, 0, 1, 1),
                new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.25f, 0.18f), new Keyframe(0.45f, 0.20f), new Keyframe(0.60f, 0.64f), new Keyframe(0.80f, 0.67f), new Keyframe(1, 1))
            };
            string[] names = { "Linear", "Soft", "Three Bands" };
            for (int i = 0; i < 3; i++)
            {
                var profile = SkinLutAssets.CreateCurve(folder + "/" + names[i] + " Curve.asset", curves[i]);
                var material = new Material(Shader.Find("HoShader/Skin/URP/Skin")) { name = names[i] };
                material.SetTexture("_ShadowCurveLUT", profile.LookupTexture);
                material.SetColor("_BaseColor", new Color(0.76f, 0.48f, 0.34f, 1));
                material.SetFloat("_Smoothness", 0.35f);
                material.SetFloat("_SkinResponseWeight", 0.75f);
                SkinMaterialUtility.ValidateMaterial(material);
                AssetDatabase.CreateAsset(material, folder + "/" + names[i] + ".mat");
                var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = names[i];
                sphere.transform.position = new Vector3((i - 1) * 2.5f, 0, 0);
                sphere.transform.localScale = new Vector3(2.0f, 2.35f, 2.0f);
                sphere.GetComponent<Renderer>().sharedMaterial = material;
            }
            var light = new GameObject("Main Light", typeof(Light)).GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.3f;
            light.color = Color.white;
            // Isolate the curve comparison; received shadows have a separate validation fixture.
            light.shadows = LightShadows.None;
            light.transform.rotation = Quaternion.Euler(20, 55, 0);

            var camera = new GameObject("Comparison Camera", typeof(Camera)).GetComponent<Camera>();
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(0, 0, -8);
            camera.transform.rotation = Quaternion.identity;
            camera.orthographic = true;
            camera.orthographicSize = 1.75f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.032f, 0.042f);
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 30f;
            camera.allowHDR = true;
            AssetDatabase.SaveAssets();
            string scene = folder + "/LUT Comparison.unity";
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), scene);
            if (selectScene) Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(scene);
            return scene;
        }
    }
}
