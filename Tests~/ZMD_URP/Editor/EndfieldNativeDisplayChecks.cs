using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Real camera/three-motion display integration, plus retained input/output for an independent original-DXBC oracle.</summary>
    public static class EndfieldNativeDisplayChecks
    {
        const string Scene = "Assets/EndfieldPreview/EndministratorPreview.unity";
        [Serializable] public sealed class Row
        {
            public string name, clip, candidate, cameraInput, cameraInputSha256, input, inputSha256, encoded, encodedSha256, png;
            public string inputNormalization = "GPU integer Load reverses whole physical rows of the camera RT; no RGB arithmetic or filtering.";
            public int width, height, sourceFrame, nonfiniteComponents;
            public bool sourceStateRestored;
            public float[] exposure, lutParams, vignette1, vignette2, vignetteColor, split0, split1, split2;
            public string lutAsset, lutSha256;
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-native-display-integration-v1", output, error, sceneBefore, sceneAfter, profileBefore, profileAfter;
            public bool passed, sourceFilesUnchanged, readbackRowsTopDown, assetsOnlyLocal, disposed;
            public bool sourceOverviewApplied;
            public float cameraAspect, cameraVerticalFov;
            public int frames;
            public string cameraJsonBefore, cameraJsonAfter, additionalDataJsonBefore, additionalDataJsonAfter, sessionDiagnostic;
            public List<string> checks = new List<string>();
            public List<Row> rows = new List<Row>();
            public string boundary = "Actual GPU camera + three supplied clips + two original304 noBloom LUT candidates. Saved scene/materials remain unchanged. This integration result alone does not establish original-DXBC parity, screen presentation, active environment winner or original-game frame parity; retained float surfaces are separately replayed.";
        }
        static Report report;
        static EndfieldNativeDisplayProfile profile;
        static EndfieldNativeDisplaySession session;
        static Camera camera;
        static EndfieldPreviewControls controls;
        static int phase, ticks;
        static Dictionary<string, string> sourceHashes;
        static Transform[] transforms;
        static Vector3[] positions, scales;
        static Quaternion[] rotations;
        static void Check(bool value, string reason) { if (!value) throw new InvalidDataException(reason); report.checks.Add(reason); }
        static float[] Values(Vector4 v) => new[] { v.x, v.y, v.z, v.w };

        public static void Run()
        {
            try
            {
                string[] args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-endfieldNativeDisplayOutput");
                if (at < 0 || at + 1 >= args.Length) throw new ArgumentException("Supply -endfieldNativeDisplayOutput.");
                string output = Path.GetFullPath(args[at + 1]); if (Directory.Exists(output)) throw new IOException("Preserve existing results: " + output);
                Directory.CreateDirectory(output); report = new Report { output = output };
                Check(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear, "real D3D11 Linear device");
                EditorSceneManager.OpenScene(Scene); report.sceneBefore = EndfieldNativeDisplayImport.Hash(Scene);
                sourceHashes = Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).ToDictionary(p => p, EndfieldNativeDisplayImport.Hash);
                Check(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty, "saved source scene initially clean");
                profile = EndfieldNativeDisplayImport.Prepare(output);
                Check(profile.Validate(out _), "saved local original display profile is valid");
                report.profileBefore = EndfieldNativeDisplayImport.Hash(EndfieldNativeDisplayImport.ProfileAsset);
                report.assetsOnlyLocal = AssetDatabase.GetAssetPath(profile).StartsWith("Assets/EndfieldDisplay/")
                    && profile.candidates.All(c => AssetDatabase.GetAssetPath(c.lut).StartsWith("Assets/EndfieldDisplay/"));
                Check(report.assetsOnlyLocal, "original GPU LUT resources remain inside ignored local project");
                camera = Camera.main; Check(camera != null, "saved main camera exists");
                controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
                Check(controls != null && controls.animator != null && controls.clips?.Length == 3, "three real supplied animation clips and Animator exist");
                Check(controls.sourceOverview != null && controls.sourceOverview.targetCamera == camera, "existing source Overview adapter is bound to the saved main camera");
                controls.sourceOverview.Apply(4f / 3);
                report.sourceOverviewApplied = true;
                report.cameraAspect = camera.aspect;
                report.cameraVerticalFov = camera.fieldOfView;
                Check(camera.aspect.Equals(4f / 3) && camera.fieldOfView.Equals(controls.sourceOverview.EvaluateVerticalFov(4f / 3)),
                    "source Overview is explicitly adapted to the 960x720 render aspect before capture");
                var urp = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
                var data = new SerializedObject(urp).FindProperty("m_RendererDataList");
                for (int i = 0; i < data.arraySize; i++) Check(((UniversalRendererData)data.GetArrayElementAtIndex(i).objectReferenceValue).rendererFeatures.Count == 0, "pipeline renderer has zero custom features");
                Check(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).All(r => r.shadowCastingMode == ShadowCastingMode.Off), "all preview renderer cast shadows remain off");
                transforms = controls.animator.GetComponentsInChildren<Transform>(true);
                positions = transforms.Select(t => t.localPosition).ToArray(); rotations = transforms.Select(t => t.localRotation).ToArray(); scales = transforms.Select(t => t.localScale).ToArray();
                controls.animator.enabled = false;
                CalibrateReadback();
                session = new EndfieldNativeDisplaySession(); phase = 0; ticks = 0; Sample(0);
                EditorApplication.update += Tick; EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception error) { Finish(error); }
        }

        static void Sample(int index)
        {
            for (int i = 0; i < transforms.Length; i++) { transforms[i].localPosition = positions[i]; transforms[i].localRotation = rotations[i]; transforms[i].localScale = scales[i]; }
            controls.clips[index].SampleAnimation(controls.animator.gameObject, controls.clips[index].length * .5f);
            foreach (var basis in controls.animator.GetComponentsInChildren<EndfieldHeadBasis>(true)) basis.Apply();
            foreach (var basis in controls.animator.GetComponentsInChildren<EndfieldSkinReferenceFrame>(true)) basis.Apply();
            foreach (var basis in controls.animator.GetComponentsInChildren<EndfieldHairReferenceFrame>(true)) basis.Apply();
        }
        static void Tick()
        {
            try
            {
                if (++ticks < 3) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                const int width = 960, height = 720;
                int clip = phase / 2, candidate = phase % 2;
                string before = EditorJsonUtility.ToJson(camera) + EditorJsonUtility.ToJson(camera.GetUniversalAdditionalCameraData());
                Matrix4x4 projection = camera.projectionMatrix; float aspect = camera.aspect;
                session.Render(camera, profile, candidate, width, height); report.frames++;
                Check(before == EditorJsonUtility.ToJson(camera) + EditorJsonUtility.ToJson(camera.GetUniversalAdditionalCameraData())
                    && projection.Equals(camera.projectionMatrix) && aspect.Equals(camera.aspect) && session.SourceStateRestored, "frame " + phase + " restores complete source camera state");
                var row = new Row { name = "clip" + clip + "-candidate" + candidate, clip = controls.clips[clip].name, candidate = profile.candidates[candidate].label,
                    width = width, height = height, sourceFrame = session.SourceFrame, sourceStateRestored = session.SourceStateRestored,
                    exposure = Values(profile.exposure), lutParams = Values(profile.lutParams), vignette1 = Values(profile.vignette1), vignette2 = Values(profile.vignette2),
                    vignetteColor = Values(profile.vignetteColor), split0 = Values(profile.split0), split1 = Values(profile.split1), split2 = Values(profile.split2),
                    lutAsset = AssetDatabase.GetAssetPath(profile.candidates[candidate].lut), lutSha256 = profile.candidates[candidate].lutSha256 };
                report.rows.Add(row);
                row.cameraInput = Save(session.LinearInput, row.name + "-camera-raw", false, out string cameraInputHash, out int nonfiniteCamera); row.cameraInputSha256 = cameraInputHash;
                row.input = Save(session.NativeInput, row.name + "-native-input", false, out string inputHash, out int nonfiniteInput); row.inputSha256 = inputHash;
                byte[] cameraBytes = File.ReadAllBytes(row.cameraInput), nativeBytes = File.ReadAllBytes(row.input), reversed = new byte[cameraBytes.Length];
                for (int y = 0; y < height; y++) Buffer.BlockCopy(cameraBytes, (height - 1 - y) * width * 16, reversed, y * width * 16, width * 16);
                Check(reversed.SequenceEqual(nativeBytes), "frame " + phase + " GPU orientation bridge is exact whole-row reversal");
                row.encoded = Save(session.EncodedOutput, row.name + "-encoded", true, out string encodedHash, out int nonfiniteOutput); row.encodedSha256 = encodedHash;
                row.png = Path.Combine(report.output, row.name + "-encoded.png"); row.nonfiniteComponents = nonfiniteCamera + nonfiniteInput + nonfiniteOutput;
                Check(row.nonfiniteComponents == 0, "frame " + phase + " input/output finite");
                if (candidate == 1)
                {
                    var previous = report.rows[report.rows.Count - 2];
                    Check(previous.inputSha256 == row.inputSha256, "clip " + clip + " candidate switch uses exactly the same linear input");
                    Check(previous.encodedSha256 != row.encodedSha256, "clip " + clip + " original LUT candidates produce distinct output");
                }
                phase++; ticks = 0;
                if (phase == 6)
                {
                    Check(report.rows.Where((_, i) => i % 2 == 0).Select(r => r.inputSha256).Distinct().Count() == 3, "three supplied animation samples change actual rendered input");
                    var old = session.EncodedOutput; session.Render(camera, profile, 0, 640, 480);
                    Check(old == null && session.EncodedOutput.width == 640 && session.EncodedOutput.height == 480 && session.SourceStateRestored, "resize releases old GPU targets and preserves source state");
                    session.Dispose(); session.Dispose(); report.disposed = session.LinearInput == null && session.NativeInput == null && session.EncodedOutput == null && session.PresentationOutput == null;
                    Check(report.disposed, "double dispose releases all GPU targets"); Finish(null); return;
                }
                if (phase % 2 == 0) Sample(phase / 2);
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception error) { Finish(error); }
        }
        static string Save(RenderTexture target, string name, bool png, out string sha, out int nonfinite)
        {
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true); var active = RenderTexture.active;
            try
            {
                RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); texture.Apply(false, false);
                byte[] raw = texture.GetRawTextureData<byte>().ToArray(); var values = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, values, 0, raw.Length); nonfinite = values.Count(x => !float.IsFinite(x));
                string path = Path.Combine(report.output, name + ".rgba32f"); File.WriteAllBytes(path, raw); sha = EndfieldNativeDisplayImport.Hash(path);
                if (png)
                {
                    var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false, true);
                    try
                    {
                        var colors = texture.GetPixels(); var topDown = new Color[colors.Length];
                        for (int y = 0; y < target.height; y++) Array.Copy(colors, (report.readbackRowsTopDown ? target.height - 1 - y : y) * target.width, topDown, y * target.width, target.width);
                        image.SetPixels(topDown); image.Apply(); File.WriteAllBytes(Path.Combine(report.output, name + ".png"), image.EncodeToPNG());
                    }
                    finally { Object.DestroyImmediate(image); }
                }
                return path;
            }
            finally { RenderTexture.active = active; Object.DestroyImmediate(texture); }
        }
        static void CalibrateReadback()
        {
            const string code = "Shader \"Hidden/EndfieldTests/DisplayReadbackMarker\"{SubShader{Pass{Cull Off ZWrite Off ZTest Always HLSLPROGRAM\n#pragma target 4.5\n#pragma vertex V\n#pragma fragment F\nfloat4 V(uint id:SV_VertexID):SV_POSITION{float2 uv=float2((id<<1u)&2u,id&2u);return float4(uv*float2(2,-2)+float2(-1,1),0,1);}\nfloat4 F(float4 p:SV_POSITION):SV_Target{return p;}\nENDHLSL}}}";
            var shader = ShaderUtil.CreateShaderAsset(code, false); var material = new Material(shader);
            var target = new RenderTexture(17, 13, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear); target.Create();
            var texture = new Texture2D(17, 13, TextureFormat.RGBAFloat, false, true); var active = RenderTexture.active;
            try
            {
                ShaderUtil.CompilePass(material, 0, true);
                using (var command = new CommandBuffer()) { command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 17, 13)); command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(command); }
                RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, 17, 13), 0, 0); texture.Apply(); var pixels = texture.GetPixels();
                report.readbackRowsTopDown = pixels[0].g == .5f;
                for (int y = 0; y < 13; y++) for (int x = 0; x < 17; x++)
                { var c = pixels[y * 17 + x]; Check(c.r == x + .5f && c.g == (report.readbackRowsTopDown ? y + .5f : 12 - y + .5f), "readback marker " + x + "," + y); }
            }
            finally { RenderTexture.active = active; Object.DestroyImmediate(texture); target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(material); Object.DestroyImmediate(shader); }
        }
        static void Finish(Exception error)
        {
            EditorApplication.update -= Tick;
            if (report != null && session != null)
            {
                report.cameraJsonBefore = session.CameraJsonBefore; report.cameraJsonAfter = session.CameraJsonAfter;
                report.additionalDataJsonBefore = session.AdditionalDataJsonBefore; report.additionalDataJsonAfter = session.AdditionalDataJsonAfter;
                report.sessionDiagnostic = session.LastDiagnostic;
            }
            session?.Dispose();
            if (report == null) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            report.error = error?.ToString() ?? "";
            try
            {
                report.sceneAfter = EndfieldNativeDisplayImport.Hash(Scene);
                report.profileAfter = EndfieldNativeDisplayImport.Hash(EndfieldNativeDisplayImport.ProfileAsset);
                report.sourceFilesUnchanged = sourceHashes != null && sourceHashes.All(x => File.Exists(x.Key) && EndfieldNativeDisplayImport.Hash(x.Key) == x.Value);
                if (File.Exists(Scene)) EditorSceneManager.OpenScene(Scene);
                report.passed = error == null && report.frames == 6 && report.disposed && report.sourceFilesUnchanged
                    && report.sceneBefore == report.sceneAfter && report.profileBefore == report.profileAfter && !UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty;
            }
            catch (Exception cleanup) { report.error += "\nCleanup: " + cleanup; report.passed = false; }
            File.WriteAllText(Path.Combine(report.output, "native-display-integration.json"), JsonUtility.ToJson(report, true));
            if (error != null) Debug.LogException(error); Debug.Log("ENDFIELD_NATIVE_DISPLAY " + report.passed + " " + report.output);
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }
    }
}
