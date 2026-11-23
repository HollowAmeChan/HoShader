using System;
using System.IO;
using HoShader.ZMD.Tests;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldPreviewCameraChecks
    {
        public static void RunBatch()
        {
            const string output = "TestResults/RigDiagnostics/preview-camera-check.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            bool passed = false;
            using (var report = new StreamWriter(output))
            {
                report.WriteLine($"Unity {Application.unityVersion} / {DateTime.UtcNow:O}");
                try
                {
                    CheckAuthoredView(false);
                    CheckAuthoredView(true);
                    report.WriteLine("Authored position, direction and FOV survived startup and reset with both overview flag values.");
                    report.WriteLine("Entering orbit kept the viewing ray, and the portrait preset moved the camera.");
                    CheckSourceView();
                    report.WriteLine("An assigned overview still controlled the camera and restored its aspect and pose after a framing change.");
                    CheckViewerSelectionAndReset();
                    report.WriteLine("Viewer selection and reset faced formal preview actors on both old and new camera layouts.");
                    passed = true;
                }
                catch (Exception error)
                {
                    report.WriteLine(error);
                    Debug.LogException(error);
                }
                report.WriteLine($"passed={passed}");
            }
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        static void CheckAuthoredView(bool overviewFlag)
        {
            var fixture = new GameObject("Camera test fixture");
            try
            {
                var controls = fixture.AddComponent<EndfieldPreviewControls>();
                var camera = NewCamera(fixture.transform);
                var position = new Vector3(2, 1.5f, 5);
                var rotation = Quaternion.LookRotation(new Vector3(.35f, 1.2f, 0f) - position, Vector3.up);
                camera.transform.SetPositionAndRotation(position, rotation);
                camera.fieldOfView = 34;
                controls.cameraTarget = fixture.transform;
                controls.previewCamera = camera;
                controls.useSourceOverview = overviewFlag;
                controls.SendMessage("Start");
                controls.SendMessage("LateUpdate");
                RequirePose(camera, position, rotation, "authored startup");

                controls.SendMessage("BeginOrbit");
                controls.SendMessage("LateUpdate");
                RequirePose(camera, position, rotation, "first orbit update");

                controls.SetView(1);
                controls.SendMessage("LateUpdate");
                if (Vector3.Distance(camera.transform.position, position) < .5f)
                    throw new InvalidDataException("The portrait preset did not reframe the camera.");

                controls.RestoreInitialCamera();
                controls.SendMessage("LateUpdate");
                RequirePose(camera, position, rotation, "authored reset");
                if (Mathf.Abs(camera.fieldOfView - 34) > .01f)
                    throw new InvalidDataException("The authored field of view did not survive reset.");
            }
            finally { Object.DestroyImmediate(fixture); }
        }

        static void CheckSourceView()
        {
            var fixture = new GameObject("Overview test fixture");
            try
            {
                var controls = fixture.AddComponent<EndfieldPreviewControls>();
                var camera = NewCamera(fixture.transform);
                var source = fixture.AddComponent<EndfieldSourceOverviewCamera>();
                source.targetCamera = camera;
                source.sourcePosition = new Vector3(-1, 2, 6);
                source.sourceLookAt = Vector3.up;
                source.verticalFov = 30;
                source.referenceAspect = source.fixedCapturePreviewAspectOverride = 1.6f;
                source.nearClip = .03f;
                source.farClip = 100;
                controls.previewCamera = camera;
                controls.sourceOverview = source;
                controls.SendMessage("Start");
                controls.SendMessage("LateUpdate");

                var expectedRotation = Quaternion.LookRotation(source.sourceLookAt - source.sourcePosition, Vector3.up);
                RequirePose(camera, source.sourcePosition, expectedRotation, "overview startup");
                controls.SetView(2);
                controls.SendMessage("LateUpdate");
                controls.RestoreInitialCamera();
                controls.SendMessage("LateUpdate");
                RequirePose(camera, source.sourcePosition, expectedRotation, "overview reset");
                if (Mathf.Abs(camera.aspect - 1.6f) > .001f)
                    throw new InvalidDataException("The overview aspect did not survive reset.");
            }
            finally { Object.DestroyImmediate(fixture); }
        }

        static void CheckViewerSelectionAndReset()
        {
            var fixture = new GameObject("Viewer camera test fixture");
            var definition = ScriptableObject.CreateInstance<EndfieldCharacterDefinition>();
            try
            {
                var viewer = fixture.AddComponent<EndfieldViewerController>();
                viewer.characters = new EndfieldViewerCharacter[2];
                for (int i = 0; i < viewer.characters.Length; i++)
                {
                    var actor = new GameObject($"Actor {i}");
                    actor.transform.SetParent(fixture.transform, false);
                    actor.transform.SetPositionAndRotation(new Vector3(3f * i, 0f, 2f), Quaternion.Euler(0f, 25f * i, 0f));
                    var animator = actor.AddComponent<Animator>();
                    var controls = actor.AddComponent<EndfieldPreviewControls>();
                    var camera = NewCamera(fixture.transform);
                    Vector3 aim = actor.transform.position + Vector3.up * .9f;
                    camera.transform.position = aim + (i == 0 ? actor.transform.forward : -actor.transform.forward) * 4f;
                    camera.transform.LookAt(aim, Vector3.up);
                    controls.animator = animator;
                    controls.previewCamera = camera;
                    viewer.characters[i] = new EndfieldViewerCharacter { definition = definition, root = actor,
                        animator = animator, controls = controls, materialPreviewOnly = true };
                }

                for (int i = 0; i < viewer.characters.Length; i++)
                {
                    if (!viewer.SelectCharacter(i)) throw new InvalidDataException("Viewer actor selection failed.");
                    var actor = viewer.Character.root.transform;
                    var camera = viewer.Controls.previewCamera;
                    Vector3 expected = actor.position + Vector3.up * .9f - actor.forward * 4f;
                    Quaternion rotation = Quaternion.LookRotation(actor.forward, Vector3.up);
                    RequirePose(camera, expected, rotation, "viewer selection");
                    camera.transform.RotateAround(actor.position, Vector3.up, 180f);
                    viewer.ResetCamera();
                    RequirePose(camera, expected, rotation, "viewer reset");
                }
            }
            finally
            {
                Object.DestroyImmediate(fixture);
                Object.DestroyImmediate(definition);
            }
        }

        static Camera NewCamera(Transform parent)
        {
            var camera = new GameObject("Test camera").AddComponent<Camera>();
            camera.transform.SetParent(parent, false);
            camera.enabled = false;
            return camera;
        }

        static void RequirePose(Camera camera, Vector3 position, Quaternion rotation, string phase)
        {
            float distance = Vector3.Distance(camera.transform.position, position);
            float angle = Quaternion.Angle(camera.transform.rotation, rotation);
            if (distance > .0001f || angle > .05f)
                throw new InvalidDataException($"{phase}: camera changed by {distance:R} units and {angle:R} degrees.");
        }
    }
}
