using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HoShader.FurURP.Editor
{
    public static class FuzzDemoScene
    {
        [MenuItem("Tools/HoShader/Fur/Create Fuzz Comparison Scene")]
        public static void Create()
        {
            Shader shader = Shader.Find("HoShader/Fur/URP/Fuzz");
            if (!shader) throw new System.InvalidOperationException("Fuzz shader has not been imported.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!AssetDatabase.IsValidFolder("Assets/HoShaderFuzzDemo")) AssetDatabase.CreateFolder("Assets", "HoShaderFuzzDemo");
            string folder = AssetDatabase.GenerateUniqueAssetPath("Assets/HoShaderFuzzDemo/Comparison");
            AssetDatabase.CreateFolder("Assets/HoShaderFuzzDemo", System.IO.Path.GetFileName(folder));
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);
            float[] lengths = {0f, 0.003f, 0.008f, 0.016f};
            for (int i = 0; i < lengths.Length; ++i)
            {
                Material material = new Material(shader) { name = i == 0 ? "Base" : "Fuzz " + lengths[i] };
                material.SetFloat("_EnableFuzz", i == 0 ? 0 : 1);
                material.SetFloat("_FurLength", lengths[i]);
                material.SetFloat("_LayerCount", 24);
                FurMaterialUtility.Validate(material);
                AssetDatabase.CreateAsset(material, folder + "/" + i + ".mat");
                GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.name = material.name;
                sphere.transform.position = new Vector3((i - 1.5f) * 1.3f, 0.6f, 0);
                sphere.GetComponent<Renderer>().sharedMaterial = material;
                sphere.AddComponent<FuzzBounds>();
            }
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.localScale = Vector3.one * 1.3f;
            Material floorMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Ground" };
            floorMaterial.SetColor("_BaseColor", new Color(0.16f, 0.18f, 0.22f));
            AssetDatabase.CreateAsset(floorMaterial, folder + "/Ground.mat");
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            GameObject sun = new GameObject("Key Light", typeof(Light));
            sun.transform.rotation = Quaternion.Euler(45, -35, 0);
            Light light = sun.GetComponent<Light>(); light.type = LightType.Directional;
            light.intensity = 2.2f; light.shadows = LightShadows.Soft;
            GameObject cameraObject = new GameObject("Fuzz Camera", typeof(Camera));
            cameraObject.transform.position = new Vector3(0, 2.4f, -6.5f);
            cameraObject.transform.LookAt(new Vector3(0, 0.7f, 0));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.065f, 0.09f);
            camera.fieldOfView = 40;
            EditorSceneManager.SaveScene(scene, folder + "/FuzzComparison.unity");
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = GameObject.Find("Fuzz " + lengths[1]);
        }
    }
}
