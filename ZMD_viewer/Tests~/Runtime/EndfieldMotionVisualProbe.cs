using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>Opt-in diagnostic of the same animated pose with and without the
    /// locally installed cloth solver. It does not change scene or SDK assets.</summary>
    public sealed class EndfieldMotionVisualProbe : MonoBehaviour
    {
        [Serializable] sealed class BonePose
        {
            public string name, parent;
            public Vector3 position, localPosition, localScale;
            public Quaternion rotation, localRotation;
        }
        [Serializable] sealed class Pose
        {
            public string label, screenshot;
            public float normalizedTime;
            public int frame;
            public List<BonePose> bones = new List<BonePose>();
        }
        [Serializable] sealed class Element
        {
            public string name, type, classes;
            public Color background, color;
            public bool backgroundImage;
        }
        [Serializable] sealed class Report
        {
            public string schema = "zmd-motion-cloth-visual-probe-v1", unity, api, motion, failure;
            public bool completed;
            public List<string> cloths = new List<string>(), errors = new List<string>();
            public List<Pose> poses = new List<Pose>();
            public List<Element> searchElements = new List<Element>();
        }
        EndfieldViewerController viewer;
        Camera camera;
        RenderTexture target;
        Report report;
        string output;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Initialize()
        {
            if (Environment.GetCommandLineArgs().Contains("--zmd-motion-visual-check"))
                new GameObject("Motion visual probe").AddComponent<EndfieldMotionVisualProbe>();
        }
        IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "--zmd-motion-visual-output");
            output = i >= 0 && i + 1 < args.Length ? args[i + 1] : "TestResults/MotionVisual";
            Directory.CreateDirectory(output);
            report = new Report { unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString() };
            Application.logMessageReceived += OnLog;
            var routine = Check();
            while (true)
            {
                object instruction;
                try { if (!routine.MoveNext()) break; instruction = routine.Current; }
                catch (Exception e) { report.failure = e.ToString(); break; }
                yield return instruction;
            }
            report.completed = string.IsNullOrEmpty(report.failure) && report.errors.Count == 0;
            File.WriteAllText(Path.Combine(output, "motion-visual.json"), JsonUtility.ToJson(report, true));
            Application.logMessageReceived -= OnLog;
            if (target != null) { target.Release(); Destroy(target); }
            int exitCode = report.completed ? 0 : 1;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.Exit(exitCode);
#else
            Application.Quit(exitCode);
#endif
        }
        IEnumerator Check()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            for (int f = 0; f < 10; f++) yield return null;
            viewer = FindFirstObjectByType<EndfieldViewerController>();
            if (viewer?.Character?.animator == null) throw new InvalidOperationException("Formal viewer not bound.");
            camera = viewer.Controls.previewCamera;
            target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
            target.Create(); camera.targetTexture = target; camera.aspect = 1600f / 900;
            var search = viewer.document.rootVisualElement.Q<TextField>("motion-search");
            if (search != null) ReadElement(search);
            viewer.SetInterfaceVisible(false);
            // Reproduce the exact motion ordering and BakeMesh calls of the
            // original Player check, then observe both immediate and settled draws.
            if (Environment.GetCommandLineArgs().Contains("--zmd-motion-reproduce-sequence"))
            {
                var skins = viewer.Character.animator.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                    .Where(s => s.sharedMesh != null).ToArray();
                var mesh = new Mesh();
                for (int m = 0; m < 16; m++)
                {
                    if (!viewer.PlayMotion(m)) throw new InvalidOperationException("Sequence motion unavailable: " + m);
                    float stop = Time.unscaledTime + .4f;
                    while (Time.unscaledTime < stop) { Render(); yield return null; }
                    foreach (var skin in skins) skin.BakeMesh(mesh);
                    foreach (float t in new[] { .2f, .5f, .85f })
                    {
                        viewer.SetPaused(true); viewer.Seek(t);
                        Render(); yield return null;
                        foreach (var skin in skins) skin.BakeMesh(mesh);
                    }
                }
                Destroy(mesh);
            }
            int index = Array.FindIndex(viewer.Character.definition.motions,
                m => m.id == "A_actor_endminf_ui_overview_to_weapon");
            if (index < 0 || !viewer.PlayMotion(index)) throw new InvalidOperationException("Probe motion unavailable.");
            report.motion = viewer.Motion.id;
            var cloths = viewer.Character.animator.GetComponentsInChildren<Behaviour>(true)
                .Where(c => c != null && c.GetType().FullName == "MagicaCloth.MagicaBoneCloth").ToArray();
            foreach (var cloth in cloths) report.cloths.Add(cloth.name + ": " + cloth.enabled);
            float until = Time.unscaledTime + .4f;
            while (Time.unscaledTime < until) yield return null;
            viewer.SetPaused(true);
            foreach (float time in new[] { .2f, .5f, .85f }) { viewer.Seek(time); Render(); yield return null; }
            Capture("mc1-on-last-render-before-refresh", false);
            Capture("mc1-on-seek-one-frame");
            for (int f = 0; f < 60; f++) yield return null;
            Capture("mc1-on-seek-sixty-frames");
            foreach (var cloth in cloths) cloth.enabled = false;
            viewer.Character.animator.Rebind();
            viewer.Seek(.85f);
            for (int f = 0; f < 3; f++) yield return null;
            Capture("mc1-off-same-pose");
            foreach (var cloth in cloths) cloth.enabled = true;
            viewer.PlayMotion(index);
            viewer.loop = false;
            viewer.SetSpeed(1f);
            while (viewer.NormalizedTime < .85f) yield return null;
            viewer.SetPaused(true);
            Capture("mc1-on-natural-playback");
            for (int f = 0; f < 30; f++) yield return null;
            Capture("mc1-on-natural-paused-thirty-frames");
        }
        void ReadElement(VisualElement element)
        {
            report.searchElements.Add(new Element { name = element.name, type = element.GetType().Name,
                classes = string.Join(" ", element.GetClasses()), background = element.resolvedStyle.backgroundColor,
                color = element.resolvedStyle.color,
                backgroundImage = element.resolvedStyle.backgroundImage.texture != null || element.resolvedStyle.backgroundImage.sprite != null
                    || element.resolvedStyle.backgroundImage.vectorImage != null || element.resolvedStyle.backgroundImage.renderTexture != null });
            foreach (var child in element.Children()) ReadElement(child);
        }
        void Render()
        {
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
        }
        void Capture(string label, bool render = true)
        {
            if (render) Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(output, label + ".png"), image.EncodeToPNG()); Destroy(image);
            var pose = new Pose { label = label, screenshot = label + ".png", frame = Time.frameCount,
                normalizedTime = viewer.NormalizedTime };
            foreach (var b in viewer.Character.animator.GetComponentsInChildren<Transform>(true))
                pose.bones.Add(new BonePose { name = b.name, parent = b.parent != null ? b.parent.name : "",
                    position = b.position, rotation = b.rotation, localPosition = b.localPosition, localRotation = b.localRotation,
                    localScale = b.localScale });
            report.poses.Add(pose);
        }
        void OnLog(string message, string trace, LogType type)
        {
            if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && report.errors.Count < 20)
                report.errors.Add(message);
        }
    }
}
