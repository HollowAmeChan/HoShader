using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Prepare an explicitly current-scene FP16 input, never original game pixels.</summary>
    public static class EndfieldNativeBloomChainInput
    {
        const string Scene = "Assets/EndfieldPreview/EndministratorCapture061736.unity";
        [Serializable] sealed class FileIdentity { public string path, sha256; public int bytes, width, height; public string format; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-bloom-chain-source-v1", output, error, sourceScene = Scene, sourceSceneSha256Before, sourceSceneSha256After;
            public string boundary = "Current preview camera at captured unjittered pose, explicit unshadowed native Rim override and saved animation pose. No original game pixels, DoF, TAA history, original Bloom or active LUT winner. The retained row-normalized FP32 camera surface is explicitly converted to FP16 by ReadPixels into RGBAHalf; both chain oracles must consume those identical stored half bytes.";
            public bool passed, originalGameFrame, sourceFilesUnchanged, cameraRestored, halfReadbackRowsTopDown, halfRowCalibrationPassed;
            public float aspect, verticalFov;
            public Vector3 cameraPosition, cameraForward;
            public string cameraPoseEvidence;
            public int originalShadowDependentLights, explicitUnshadowedRimLights, nonfiniteComponents;
            public FileIdentity source;
        }
        static string Hash(string path) => EndfieldNativeDisplayImport.Hash(path);
        static void Need(bool value, string reason) { if (!value) throw new InvalidDataException(reason); }

        public static void Run()
        {
            Report report = null; EndfieldNativeDisplaySession session = null; Texture2D read = null; var active = RenderTexture.active;
            try
            {
                string[] args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-endfieldNativeBloomChainSourceOutput");
                if (at < 0 || at + 1 >= args.Length) throw new ArgumentException("Supply -endfieldNativeBloomChainSourceOutput.");
                string output = Path.GetFullPath(args[at + 1]);
                Need(!Directory.Exists(output) && !File.Exists(output), "Preserve existing source evidence: " + output);
                Directory.CreateDirectory(output); report = new Report { output = output };
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear, "D3D11 Linear required.");
                report.halfReadbackRowsTopDown = CalibrateHalfRows(); report.halfRowCalibrationPassed = true;
                EditorSceneManager.OpenScene(Scene); report.sourceSceneSha256Before = Hash(Scene);
                var hashes = Directory.GetFiles("Assets/EndfieldPreview", "*", SearchOption.AllDirectories).ToDictionary(p => p, Hash);
                var camera = Camera.main; var controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
                Need(camera != null && controls != null && controls.animator != null && controls.sourceOverview != null
                    && controls.sourceOverview.useCapturedPose && controls.sourceOverview.capturedPoseAvailable, "Existing captured-pose scene required.");
                controls.animator.enabled = false;
                controls.sourceOverview.Apply(1.6f); report.aspect = camera.aspect; report.verticalFov = camera.fieldOfView;
                report.cameraPosition = camera.transform.position; report.cameraForward = camera.transform.forward;
                report.cameraPoseEvidence = controls.sourceOverview.capturedPoseEvidence;
                var publisher = Object.FindFirstObjectByType<HoShader.ZMDURP.EndfieldPunctualPublisher>();
                Need(publisher != null && publisher.disableRimShadowOcclusionForPreview, "Explicit captured-preview Rim override required.");
                var profile = EndfieldNativeDisplayImport.Prepare(output);
                session = new EndfieldNativeDisplaySession(); session.Render(camera, profile, 0, 2560, 1600);
                report.cameraRestored = session.SourceStateRestored;
                report.originalShadowDependentLights = publisher.LastShadowDependentCount;
                report.explicitUnshadowedRimLights = publisher.LastPreviewUnshadowedRimCount;
                Need(report.cameraRestored && publisher.LastPublishedCount == 12 && report.originalShadowDependentLights == 2 && report.explicitUnshadowedRimLights == 2,
                    "Current source camera and original-light publication must be valid.");
                read = new Texture2D(2560, 1600, TextureFormat.RGBAHalf, false, true);
                Need(read.graphicsFormat == GraphicsFormat.R16G16B16A16_SFloat, "Exact linear FP16 source storage required.");
                RenderTexture.active = session.NativeInput; read.ReadPixels(new Rect(0, 0, 2560, 1600), 0, 0); read.Apply(false, false);
                byte[] bytes = read.GetRawTextureData<byte>().ToArray(); var pixels = read.GetPixels();
                report.nonfiniteComponents = pixels.Sum(c => (float.IsFinite(c.r) ? 0 : 1) + (float.IsFinite(c.g) ? 0 : 1)
                    + (float.IsFinite(c.b) ? 0 : 1) + (float.IsFinite(c.a) ? 0 : 1));
                Need(bytes.Length == 2560 * 1600 * 8 && report.nonfiniteComponents == 0, "Finite current-scene FP16 input required.");
                string path = Path.Combine(output, "source.rgba16f"); File.WriteAllBytes(path, bytes);
                report.source = new FileIdentity { path = path, sha256 = Hash(path), bytes = bytes.Length, width = 2560, height = 1600, format = "R16G16B16A16_Float" };
                report.sourceFilesUnchanged = hashes.All(p => File.Exists(p.Key) && Hash(p.Key) == p.Value);
                report.sourceSceneSha256After = Hash(Scene);
                Need(report.sourceFilesUnchanged && report.sourceSceneSha256After == report.sourceSceneSha256Before, "Saved preview files changed.");
                report.passed = true;
            }
            catch (Exception error)
            {
                if (report != null) report.error = error.ToString(); Debug.LogException(error);
            }
            finally
            {
                RenderTexture.active = active; if (read != null) Object.DestroyImmediate(read); session?.Dispose();
                if (report != null) File.WriteAllText(Path.Combine(report.output, "source-info.json"), JsonUtility.ToJson(report, true));
                if (Application.isBatchMode) EditorApplication.Exit(report != null && report.passed ? 0 : 1);
            }
        }

        static bool CalibrateHalfRows()
        {
            const string code = "Shader \"Hidden/EndfieldTests/ChainHalfRows\"{SubShader{Pass{Cull Off ZWrite Off ZTest Always HLSLPROGRAM\n#pragma target 4.5\n#pragma vertex V\n#pragma fragment F\nfloat4 V(uint id:SV_VertexID):SV_POSITION{float2 uv=float2((id<<1u)&2u,id&2u);return float4(uv*float2(2,-2)+float2(-1,1),0,1);}\nfloat4 F(float4 p:SV_POSITION):SV_Target{return float4(p.xy,2,1);}\nENDHLSL}}}";
            var shader = ShaderUtil.CreateShaderAsset(code, false); var material = new Material(shader);
            var target = new RenderTexture(17, 13, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var texture = new Texture2D(17, 13, TextureFormat.RGBAHalf, false, true); var active = RenderTexture.active;
            try
            {
                Need(target.Create(), "Half marker RT unavailable."); ShaderUtil.CompilePass(material, 0, true);
                using (var command = new CommandBuffer()) { command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 17, 13)); command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(command); }
                RenderTexture.active = target; texture.ReadPixels(new Rect(0, 0, 17, 13), 0, 0); texture.Apply(false, false);
                var pixels = texture.GetPixels();
                for (int y = 0; y < 13; y++) for (int x = 0; x < 17; x++)
                {
                    var c = pixels[y * 17 + x]; Need(c.r == x + .5f && c.g == y + .5f && c.b == 2 && c.a == 1,
                        "FP16 ReadPixels physical row convention changed; refuse to flip/fit the source.");
                }
                return true;
            }
            finally { RenderTexture.active = active; Object.DestroyImmediate(texture); target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(material); Object.DestroyImmediate(shader); }
        }
    }
}
