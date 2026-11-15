using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    public static class EndfieldMc1SpaceInventory
    {
        [Serializable] sealed class Bone
        {
            public string path;
            public Vector3 localPosition, localScale, positionInActor;
            public Quaternion localRotation, rotationInActor;
            public float[] matrixInActor;
        }
        [Serializable] sealed class Inventory
        {
            public string model, scene, utc;
            public Bone[] prefab, sceneBones;
        }
        public static void Run()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-endfieldMc1SpaceOutput");
            if (index < 0) throw new ArgumentException("Supply -endfieldMc1SpaceOutput");
            string output = Path.GetFullPath(args[index + 1]);
            if (File.Exists(output)) throw new IOException("Preserve earlier inventory: " + output);
            const string scene = "Assets/EndfieldPreview/EndministratorPreview.unity";
            const string model = "Assets/EndfieldLocal/Original/endminf.fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            if (prefab == null) throw new InvalidOperationException("Original formal model missing");
            EditorSceneManager.OpenScene(scene);
            var controls = UnityEngine.Object.FindFirstObjectByType<EndfieldPreviewControls>();
            if (controls == null || controls.animator == null) throw new InvalidOperationException("Formal actor missing");
            var result = new Inventory { model = model, scene = scene, utc = DateTime.UtcNow.ToString("o"),
                prefab = Read(prefab.transform), sceneBones = Read(controls.animator.transform) };
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, JsonUtility.ToJson(result, true));
            Debug.Log("MC1_SPACE_INVENTORY " + output);
        }
        static Bone[] Read(Transform root) => root.GetComponentsInChildren<Transform>(true).Select(t => {
            var matrix = root.worldToLocalMatrix * t.localToWorldMatrix;
            var values = new float[16];
            for (int i = 0; i < 16; i++) values[i] = matrix[i];
            return new Bone { path = AnimationUtility.CalculateTransformPath(t, root), localPosition = t.localPosition,
                localRotation = t.localRotation, localScale = t.localScale, positionInActor = root.InverseTransformPoint(t.position),
                rotationInActor = Quaternion.Inverse(root.rotation) * t.rotation, matrixInActor = values };
        }).ToArray();
    }
}
