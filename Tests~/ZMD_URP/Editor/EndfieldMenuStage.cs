using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMD.Tests
{
    // Numeric conversion of the local XIYAG stage. The source blend/meshes remain local.
    // Source author: 新杨XIYAG. Credit required; supplied source notice prohibits sale.
    public static class EndfieldMenuStage
    {
        public const float SourceFloorOffset = 0.3398887515f;
        public const float SourceExposureEV = 0.1f;
        public const float SourceGroundAngle = 3.707287945f;
        public const float SourceEnvironmentRotationDegrees = 29.1f;
        public enum CameraPreset { FullPortrait, ActiveClosePortrait, SideExperiment }

        // Supply the root builder's custom ground/backdrop materials. This helper does
        // not assume their shader property names or substitute Goo with a generic Lit.
        public static GameObject CreateStage(Material groundMaterial = null, Material backdropMaterial = null,
                                              string importedFbx = null)
        {
            if (string.IsNullOrEmpty(importedFbx))
            {
                var matches = AssetDatabase.FindAssets("EndfieldUIStage t:Model", new[] { "Assets/EndfieldLocal" });
                if (matches.Length != 1)
                    throw new InvalidOperationException("Import exactly one local EndfieldUIStage.fbx or pass its asset path.");
                importedFbx = AssetDatabase.GUIDToAssetPath(matches[0]);
            }
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(importedFbx);
            if (source == null) throw new InvalidOperationException("Stage FBX not found: " + importedFbx);
            var root = new GameObject("Endfield character menu stage — 新杨XIYAG source");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform);
            model.name = "Original floor and backdrop";
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            var ground = renderers.SingleOrDefault(r => r.name == "Endfield_UI_Ground");
            var backdrop = renderers.SingleOrDefault(r => r.name == "Endfield_UI_Backdrop");
            if (ground == null || backdrop == null)
                throw new InvalidOperationException("Stage FBX must contain the two audited ground/backdrop objects.");
            // ModelImporter may represent basis changes in transforms. Normalize from
            // rendered bounds, without reapplying a Blender-to-Unity rotation.
            root.transform.position = new Vector3(0, -ground.bounds.center.y, 0);
            foreach (var renderer in renderers)
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            ground.receiveShadows = true;
            backdrop.receiveShadows = false;
            if (groundMaterial != null) ground.sharedMaterial = groundMaterial;
            if (backdropMaterial != null) backdrop.sharedMaterial = backdropMaterial;
            return root;
        }

        public static void ConfigureSourceKey(Light light)
        {
            light.name = "Endfield source sun — white intensity 1";
            light.type = LightType.Directional;
            light.color = Color.white;
            light.useColorTemperature = false;
            light.intensity = 1;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.LookRotation(
                new Vector3(-0.093042597f, -0.719143867f, -0.688603818f),
                new Vector3(-0.201396525f, 0.690901041f, -0.694330752f));
            // Existing pipeline bias settings are deliberately retained.
        }

        // The source render is portrait 2880x5120. Using this vertical FOV in a wide
        // viewport preserves vertical framing and reveals more horizontal scenery.
        // The active source camera is a close portrait of a different character;
        // FullPortrait is the more useful starting point for a female full-body menu.
        public static void ConfigureSourceCamera(Camera camera, CameraPreset preset = CameraPreset.FullPortrait,
                                                 float stageFloorOffset = SourceFloorOffset)
        {
            Vector3 position, forward, up;
            float fov;
            switch (preset)
            {
                case CameraPreset.ActiveClosePortrait:
                    position = new Vector3(-0.375509918f, 1.117577195f, 1.130665898f);
                    forward = new Vector3(0.32190713f, -0.09124601f, -0.94236404f);
                    up = new Vector3(0.02948295f, 0.99582839f, -0.08635155f);
                    fov = 30.957276f;
                    break;
                case CameraPreset.SideExperiment:
                    position = new Vector3(-1.877045393f, 1.100126386f, 2.503013372f);
                    forward = new Vector3(0.1469858f, -0.04246259f, -0.98822677f);
                    up = new Vector3(0.0062344f, 0.99909806f, -0.04200243f);
                    fov = 39.597754f;
                    break;
                default:
                    position = new Vector3(-0.392738342f, 0.468169391f, 4.0928092f);
                    forward = new Vector3(0.08065329f, 0.05281045f, -0.9953422f);
                    up = new Vector3(-0.00426529f, 0.99860454f, 0.05263793f);
                    fov = 36.24372f;
                    break;
            }
            position.y += stageFloorOffset;
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, up));
            camera.fieldOfView = fov;
            camera.nearClipPlane = 0.01f;
            camera.farClipPlane = 150; // Source dome spans ~80 world units.
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.656928182f, 0.656928182f, 0.656928182f, 1);
            camera.allowHDR = true;
        }
    }
}
