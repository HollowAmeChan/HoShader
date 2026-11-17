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
                foreach (var spec in new[] { new { id = "chr_0016_laevat", needle = "interact_sit_end" }, new { id = "chr_0017_yvonne", needle = "overview_start_01" } })
                {
                    var actor = viewer.characters.First(c => c?.definition?.characterId == spec.id);
                    var motion = actor.definition.motions.First(m => m != null && m.id.IndexOf(spec.needle, StringComparison.OrdinalIgnoreCase) >= 0);
                    foreach (var value in new[] { 0f, .5f, .999f })
                    {
                        actor.animator.enabled = true; actor.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        actor.animator.Play(motion.clip.name, 0, value); actor.animator.Update(0);
                        var probeBone = actor.root.transform.Find("Root/Bip001/Bip001_Pelvis/Bip001_Spine");
                        Debug.Log("ZMD_SAMPLE_BEFORE " + spec.id + " value=" + value + " animatorRoot=" + actor.animator.transform.name + " bone=" + (probeBone == null ? "<null>" : probeBone.localRotation.ToString("R")));
                        Render(actor.controls.previewCamera, Path.Combine(Output, spec.id + "-anim-" + value.ToString("0.000") + ".png"));
                        motion.clip.SampleAnimation(actor.root, motion.clip.length * value);
                        Debug.Log("ZMD_SAMPLE_AFTER_ROOT " + spec.id + " value=" + value + " bone=" + (probeBone == null ? "<null>" : probeBone.localRotation.ToString("R")));
                        motion.clip.SampleAnimation(actor.animator.gameObject, motion.clip.length * value);
                        Debug.Log("ZMD_SAMPLE_AFTER_ANIMATOR " + spec.id + " value=" + value + " bone=" + (probeBone == null ? "<null>" : probeBone.localRotation.ToString("R")));
                        Render(actor.controls.previewCamera, Path.Combine(Output, spec.id + "-sample-" + value.ToString("0.000") + ".png"));
                    }
                    actor.animator.Rebind(); actor.animator.Update(0);
                    viewer.SelectCharacter(Array.IndexOf(viewer.characters, actor));
                    var motionIndex = Array.FindIndex(actor.definition.motions, m => m != null && m.id == motion.id);
                    viewer.PlayMotion(motionIndex);
                    int frames = Mathf.CeilToInt(motion.clip.length * 60f);
                    for (int frame = 0; frame <= frames; frame++) actor.animator.Update(1f / 60f);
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
