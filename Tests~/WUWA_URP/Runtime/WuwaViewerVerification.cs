using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HoShader.WUWA.Viewer
{
    // Executed only by the explicit --wuwa-validate command-line flag in the local Player.
    public sealed class WuwaViewerVerification : MonoBehaviour
    {
        [Serializable] class Result { public bool passed; public string[] checks; public string error, screenshot; public int width, height; }
        readonly List<string> checks = new List<string>();
        string output;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (!Environment.GetCommandLineArgs().Contains("--wuwa-validate")) return;
            var host = new GameObject("Viewer validation"); host.AddComponent<WuwaViewerVerification>();
        }

        void Check(bool value, string text) { if (!value) throw new InvalidOperationException(text); checks.Add(text); }
        IEnumerator Start()
        {
            output = "D:/WUWA_unpack/work/viewer-validation/player";
            Directory.CreateDirectory(output);
            yield return new WaitForSecondsRealtime(1);
            try
            {
                var viewer = FindFirstObjectByType<WuwaViewerController>();
                Check(viewer != null, "Viewer exists in standalone scene");
                Check(viewer.motions.Length == 21, "All 21 verified preview motions loaded");
                var root = viewer.document.rootVisualElement;
                Check(root.Q<DropdownField>("motion-picker") != null && root.Q<Slider>("timeline") != null, "Motion picker and timeline rendered as real controls");
                Check(viewer.interfaceFont != null, "Local CJK UI font assigned");
                bool priorPlaying = viewer.IsPlaying;
                using (var submit = NavigationSubmitEvent.GetPooled()) { var button = root.Q<Button>("play-toggle"); submit.target = button; button.SendEvent(submit); }
                Check(viewer.IsPlaying != priorPlaying, "Play button submit event executes playback callback");
                var picker = root.Q<DropdownField>("motion-picker");
                picker.index = Array.FindIndex(viewer.motions, c => c.name == "Stand1_Action01");
                Check(viewer.CurrentMotion.name == "Stand1_Action01", "Dropdown value callback switches real Animator motion");
                picker.index = Array.FindIndex(viewer.motions, c => c.name == "Stand1");
                viewer.SetPlaying(false);
                root.Q<Slider>("timeline").value = 2.4f / viewer.Duration;
                Check(Mathf.Abs(viewer.skinnedRenderer.GetBlendShapeWeight(viewer.skinnedRenderer.sharedMesh.GetBlendShapeIndex("E_Close")) - 100) < .05f, "Timeline callback evaluates matching blink curve after motion switch");
                var materialPicker = root.Q<DropdownField>("material-picker");
                var diagnosticPicker = root.Q<DropdownField>("debug-view");
                materialPicker.value = materialPicker.choices[1]; diagnosticPicker.value = diagnosticPicker.choices[10];
                Check(viewer.skinnedRenderer.sharedMaterials[0].GetFloat("_ViewMode") == 0, "Body-only decode is rejected for hair target");
                materialPicker.value = materialPicker.choices[4];
                Check(viewer.skinnedRenderer.sharedMaterials[3].GetFloat("_ViewMode") == 9, "Body decode applies to selected Up material");
                Check(viewer.skinnedRenderer.sharedMaterials[4].GetFloat("_ViewMode") == 0, "Unselected material remains at original view");
                var full = viewer.previewCamera.transform.position; viewer.FrameFace();
                Check(Vector3.Distance(full, viewer.previewCamera.transform.position) > .05f, "Face preset changes actual camera position");
                viewer.ResetCamera(); viewer.SetInterfaceVisible(false);
                Check(root.Q<VisualElement>("wuwa-viewer").resolvedStyle.display == DisplayStyle.None || root.Q<VisualElement>("wuwa-viewer").style.display.value == DisplayStyle.None, "Interface can hide");
                viewer.SetInterfaceVisible(true); viewer.SetDebugView(0); viewer.SetMaterialSelection(-1); viewer.SeekNormalized(0);
                viewer.SetSpeed(1); viewer.SetPlaying(true);
            }
            catch (Exception error) { Finish(false, error); yield break; }
            yield return new WaitForSecondsRealtime(.5f);
            var active = FindFirstObjectByType<WuwaViewerController>();
            try
            {
                Check(active.NormalizedTime > .02f, "Animator advances in standalone playback");
                active.SetPlaying(false); active.SeekNormalized(0);
                ScreenCapture.CaptureScreenshot(output + "/viewer.png");
            }
            catch (Exception error) { Finish(false, error); yield break; }
            yield return new WaitForSecondsRealtime(.5f);
            try
            {
                Check(File.Exists(output + "/viewer.png"), "Full Player framebuffer including UI captured");
                var image = new Texture2D(2, 2); image.LoadImage(File.ReadAllBytes(output + "/viewer.png"));
                Check(image.GetPixels32().Count(pixel => pixel.r > 20 || pixel.g > 20 || pixel.b > 20) > image.width * image.height / 20, "Rendered framebuffer contains visible scene and interface pixels");
                Destroy(image); Finish(true, null);
            }
            catch (Exception error) { Finish(false, error); }
        }

        void Finish(bool success, Exception error)
        {
            File.WriteAllText(output + "/verification.json", JsonUtility.ToJson(new Result { passed = success, checks = checks.ToArray(), error = error?.ToString(), screenshot = output + "/viewer.png", width = Screen.width, height = Screen.height }, true));
            if (error != null) Debug.LogException(error);
            Application.Quit(success ? 0 : 1);
        }
    }
}
