using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldRigVisualProbe
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Output = "TestResults/RigDiagnostics/visual";

        [MenuItem("HoShader/Endfield Viewer/Render formal rig visual probes")]
        public static void RunBatch()
        {
            Directory.CreateDirectory(Output);
            try
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>();
                foreach (var listed in viewer.characters)
                    Debug.Log("ZMD_VISUAL_ACTOR " + listed.definition?.characterId + " root=" + listed.root?.name + " pos=" + listed.root?.transform.position + " layer=" + listed.root?.layer + " camera=" + listed.controls?.previewCamera?.name + " mask=" + (listed.controls?.previewCamera == null ? 0 : listed.controls.previewCamera.cullingMask));
                foreach (var spec in new[] { new { id = "chr_0016_laevat", needle = "ui_overview_loop" }, new { id = "chr_0017_yvonne", needle = "overview_start_01" } })
                {
                    var actor = viewer.characters.First(c => c?.definition?.characterId == spec.id);
                    var motion = actor.definition.motions.First(m => m != null && m.id.IndexOf(spec.needle, StringComparison.OrdinalIgnoreCase) >= 0);
                    var motionIndex = Array.FindIndex(actor.definition.motions, m => m != null && m.id == motion.id);
                    if (motionIndex < 0 || !viewer.SelectCharacter(Array.IndexOf(viewer.characters, actor)) || !viewer.PlayMotion(motionIndex))
                        throw new InvalidDataException("Viewer could not select or play " + spec.id + "/" + motion.id);
                    actor.root.SetActive(true);
                    foreach (var value in new[] { 0f, .5f, .999f })
                    {
                        viewer.SetPaused(true);
                        viewer.Seek(value);
                        var probeBone = actor.root.transform.Find("Root/Bip001/Bip001_Pelvis/Bip001_Spine");
                        Debug.Log("ZMD_SAMPLE_DIRECT " + spec.id + " value=" + value + " animatorEnabled=" + actor.animator.enabled + " bone=" + (probeBone == null ? "<null>" : probeBone.localRotation.ToString("R")));
                        Render(actor.controls.previewCamera, Path.Combine(Output, spec.id + "-sample-" + value.ToString("0.000") + ".png"));
                    }
                    viewer.PlayMotion(motionIndex);
                    viewer.Seek(.9999f);
                    viewer.SetPaused(true); viewer.Seek(.9999f);
                    Render(actor.controls.previewCamera, Path.Combine(Output, spec.id + "-natural-end.png"));
                }
            }
            catch (Exception error) { File.WriteAllText(Path.Combine(Output, "error.txt"), error.ToString()); throw; }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void Render(Camera camera, string path)
        {
            var target = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); target.Create();
            try
            {
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var old = RenderTexture.active; RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, true);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply(false, false); File.WriteAllBytes(path, image.EncodeToPNG());
                Object.DestroyImmediate(image); RenderTexture.active = old;
            }
            finally { target.Release(); Object.DestroyImmediate(target); }
        }
    }
}


