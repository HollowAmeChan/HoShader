using System;
using System.IO;
using System.Linq;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>One canonical-scene load for source publication, formal refresh and actual GPU validation.</summary>
    public static class EndfieldArdeliaInstallAndChecks
    {
        [Serializable] sealed class ImportReport { public bool passed; public int targetMaterialCount, originalTextureCount; public string[] missingFeatureInputs, unmappedMaterialMappings; }
        [Serializable] sealed class ProjectionReport
        {
            public bool passed, originalCasterProjectionBound, receiverRecordIndependent;
            public float maximumError, maximumReceiverReconstructionDifference;
            public Matrix4x4 expectedSourceCasterGpuVP, originalSourceCaster, receiverReconstruction;
            public Vector4[] actualGpuColumns;
            public string scope = "Four RGBAFloat pixels read the actual RenderGraph caster matrix left by the last real camera submission. Expected values originate from the SHA-locked original VS cb2 first64 bytes and the independently installed rigid world map. Receiver record944 remains unchanged. This is uniform transport, not original deformed vertices, raster/depth or complete captured Spot caster parity.";
        }

        public static void CompileBatch()
        {
            GameObject owner = null;
            Material material = null;
            try
            {
                string capture = Environment.GetEnvironmentVariable("ENDFIELD_ARDELIA_CAPTURE");
                byte[] pool = File.ReadAllBytes(Path.Combine(capture, "deduped/04752716.buf"));
                byte[] records = File.ReadAllBytes(Path.Combine(capture, "deduped/7fddf79d.buf"));
                owner = new GameObject("Temporary captured projection API check") { hideFlags = HideFlags.HideAndDontSave };
                var shadow = owner.AddComponent<EndfieldCharacterShadow>();
                byte[] record = new byte[96], projection = new byte[64];
                Buffer.BlockCopy(records, 270000, record, 0, 96); Buffer.BlockCopy(pool, 258816, projection, 0, 64);
                shadow.SetCapturedPunctualContract(0, record, "Ardelia exact source receiver preflight");
                shadow.SetCapturedPunctualCasterProjection(0, projection, "Ardelia exact source caster preflight");
                var serialized = new SerializedObject(shadow);
                var contract = serialized.FindProperty("capturedPunctualContracts").GetArrayElementAtIndex(0);
                Require(contract.FindPropertyRelative("hasCapturedCasterProjection").boolValue, "Original caster matrix flag did not persist.");
                var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/ArdeliaCasterProjection");
                Require(shader != null && shader.isSupported, "GPU projection probe shader is unavailable.");
                material = new Material(shader); ShaderUtil.CompilePass(material, 0, true);
                foreach (var error in ShaderUtil.GetShaderMessages(shader)) Require(error.severity.ToString() != "Error", error.message);
                Debug.Log("ZMD_ARDELIA_NATIVE_PREFLIGHT_PASS source64 API/serialization; code and projection shader compile. No scene/GPU parity claim.");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); }
            finally { if (material != null) Object.DestroyImmediate(material); if (owner != null) Object.DestroyImmediate(owner); }
        }

        public static void RunBatch()
        {
            int exit = 1;
            try
            {
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Run the sole original Viewer on D3D11.");
                Require(Path.GetFullPath(".").TrimEnd('/', '\\').Equals(
                    Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject").TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase), "Do not create or use a project copy.");
                string capture = Environment.GetEnvironmentVariable("ENDFIELD_ARDELIA_CAPTURE");
                Require(!string.IsNullOrWhiteSpace(capture), "Supply the audited original Ardelia capture2 directory.");
                var scene = EditorSceneManager.OpenScene(EndfieldArdeliaCapturedLighting.ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                Require(viewer != null, "Saved Viewer controller is unavailable.");
                int originalSelection = viewer.selectedCharacter;
                int index = Array.FindIndex(viewer.characters, entry => entry?.definition?.characterId == EndfieldArdeliaCapturedLighting.CharacterId);
                Require(index >= 0 && viewer.SelectCharacter(index), "Select the registered original Ardelia actor.");
                var actor = viewer.Character;
                Renderer[] renderers = EndfieldArdeliaCapturedLighting.GetSourceSurfaceRenderers(actor);
                Material[] materials = renderers.SelectMany(renderer => renderer.sharedMaterials).Distinct().ToArray();
                Require(renderers.Length == 12 && materials.Length == 14, "The source surface inventory must be twelve renderers/fourteen materials.");
                var lighting = EndfieldArdeliaCapturedLighting.Configure(actor, capture, renderers, materials,
                    useWhiteRimShadowAdapter: false, allowDormantClothReferenceFrames: true);
                EndfieldArdeliaCapturedShadows.Configure(actor, capture, lighting);

                // Reimport in this same Editor session. The actual scene's
                // producer components and original material references remain.
                EndfieldAdditionalActorFormalImports.RefreshArdeliaMaterialsWithoutExit();
                var refreshed = JsonUtility.FromJson<ImportReport>(File.ReadAllText("TestResults/ArdeliaIntegration/formal-import.materials.json"));
                Require(refreshed != null && refreshed.passed && refreshed.targetMaterialCount == 18 && refreshed.originalTextureCount == 65
                    && refreshed.missingFeatureInputs.Length == 0 && refreshed.unmappedMaterialMappings.Length == 0,
                    "The formal material refresh lost a source input or material mapping.");
                Require(materials.All(material => material.GetFloat("_NativeIllumination") == 1), "Formal refresh lost the installed captured native-light flags.");
                CheckCasterFlags(materials);
                actor.renderContractEvidence = (actor.renderContractEvidence + " Ardelia capture2: own CP0-16/eight lamps/BC6H cube; role13 and actor Spot10 with original caster VS projection. External captured Spot instance37 remains unrepresented; Overlay/Outline/captured-frame parity are separate.").Trim();
                Require(viewer.SelectCharacter(originalSelection), "Restore the original saved Viewer selection.");
                EditorUtility.SetDirty(viewer); EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Could not save the unique original scene.");
                AssetDatabase.SaveAssets();
                Require(viewer.SelectCharacter(index), "Restore Ardelia transiently for validation.");
                EndfieldArdeliaNativeLightingChecks.RunConfiguredScene(viewer);
                CheckCasterProjection(capture, lighting.SourceToPreview);
                Debug.Log("ZMD_ARDELIA_INSTALL_AND_VALIDATE_PASS; saved source lighting, formal refresh retained fourteen flags, role13/actorSpot10; externalSpot37 remains partial.");
                // The same loaded original scene also checks the existing
                // actors' unchanged receiver-derived caster fallback.
                EndfieldAkekuriFurChecks.RunInOpenedSceneBatch();
                return; // Akekuri's existing runner owns its final success/failure exit code.
            }
            catch (Exception error) { Debug.LogException(error); }
            if (Application.isBatchMode) EditorApplication.Exit(exit);
        }

        /// <summary>Validate the already installed original scene without repeating asset publication.</summary>
        public static void ValidateSavedBatch()
        {
            try
            {
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Run the sole original Viewer on D3D11.");
                Require(Path.GetFullPath(".").TrimEnd('/', '\\').Equals(
                    Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject").TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase), "Do not create or use a project copy.");
                string capture = Environment.GetEnvironmentVariable("ENDFIELD_ARDELIA_CAPTURE");
                Require(!string.IsNullOrWhiteSpace(capture), "Supply the audited original Ardelia capture2 directory.");
                EditorSceneManager.OpenScene(EndfieldArdeliaCapturedLighting.ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                Require(viewer != null, "Saved Viewer controller is unavailable.");
                int index = Array.FindIndex(viewer.characters, entry => entry?.definition?.characterId == EndfieldArdeliaCapturedLighting.CharacterId);
                Require(index >= 0 && viewer.SelectCharacter(index), "Select the registered original Ardelia actor.");
                var punctual = viewer.Character.root.GetComponent<EndfieldPunctualPublisher>();
                Require(punctual != null, "The saved captured punctual publisher is unavailable.");
                EndfieldArdeliaNativeLightingChecks.RunConfiguredScene(viewer);
                CheckCasterProjection(capture, punctual.sourceToWorld);
                Debug.Log("ZMD_ARDELIA_SAVED_NATIVE_VALIDATE_PASS; no installation, reimport or scene save performed.");
                EndfieldAkekuriFurChecks.RunInOpenedSceneBatch();
                return; // Preserve Akekuri's own success/failure exit code.
            }
            catch (Exception error) { Debug.LogException(error); }
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }

        static void CheckCasterFlags(Material[] materials)
        {
            foreach (Material material in materials)
            {
                bool dither = material.name == "M_actor_ardelia_cloth_05" || material.name == "M_actor_ardelia_fur_02";
                bool cutout = material.name == "M_actor_ardelia_hair_02" || material.name == "M_actor_ardelia_cloth_02" || material.name == "M_actor_ardelia_cloth_03";
                Require(material.GetFloat("_AtlasCasterDitherAlpha") == (dither ? 1 : 0)
                    && material.GetFloat("_AtlasCasterCutout") == (cutout ? 1 : 0), "Reimport changed the audited caster mode: " + material.name);
            }
        }

        static void CheckCasterProjection(string capture, Matrix4x4 sourceToPreview)
        {
            byte[] pool = File.ReadAllBytes(Path.Combine(capture, "deduped/04752716.buf"));
            Matrix4x4 original = Matrix4x4.zero;
            for (int index = 0; index < 16; index++) original[index] = BitConverter.ToSingle(pool, 258816 + index * 4);
            byte[] records = File.ReadAllBytes(Path.Combine(capture, "deduped/7fddf79d.buf"));
            Matrix4x4 receiver = Matrix4x4.zero;
            for (int index = 0; index < 16; index++) receiver[index] = BitConverter.ToSingle(records, 270000 + index * 4);
            Matrix4x4 clipFromShadow = Matrix4x4.identity; clipFromShadow.m00 = 2; clipFromShadow.m03 = -1; clipFromShadow.m11 = -2; clipFromShadow.m13 = 1;
            var report = new ProjectionReport { originalSourceCaster = original, expectedSourceCasterGpuVP = original * sourceToPreview.inverse,
                receiverReconstruction = clipFromShadow * receiver, originalCasterProjectionBound = true, receiverRecordIndependent = true };
            for (int index = 0; index < 16; index++)
                report.maximumReceiverReconstructionDifference = Mathf.Max(report.maximumReceiverReconstructionDifference, Mathf.Abs(original[index] - report.receiverReconstruction[index]));
            Require(report.maximumReceiverReconstructionDifference > 0, "The original source contains the rounding distinction this control must preserve.");
            var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/ArdeliaCasterProjection");
            Require(shader != null && shader.isSupported, "Import the original caster matrix uniform probe.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var target = new RenderTexture(4, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var readback = new Texture2D(4, 1, TextureFormat.RGBAFloat, false, true);
            var command = new CommandBuffer { name = "Actual source caster projection uniform transport" };
            var old = RenderTexture.active;
            try
            {
                ShaderUtil.CompilePass(material, 0, true); Require(target.Create(), "RGBAFloat caster probe target failed.");
                command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 4, 1));
                command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1); Graphics.ExecuteCommandBuffer(command);
                foreach (var error in ShaderUtil.GetShaderMessages(shader)) Require(error.severity.ToString() != "Error", error.message);
                RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, 4, 1), 0, 0); readback.Apply(false, false);
                Color[] pixels = readback.GetPixels(); report.actualGpuColumns = new Vector4[4];
                for (int column = 0; column < 4; column++)
                {
                    report.actualGpuColumns[column] = pixels[column];
                    for (int row = 0; row < 4; row++)
                    {
                        Require(float.IsFinite(pixels[column][row]), "Nonfinite GPU caster matrix value.");
                        report.maximumError = Mathf.Max(report.maximumError, Mathf.Abs(pixels[column][row] - report.expectedSourceCasterGpuVP[row, column]));
                    }
                }
                report.passed = report.maximumError == 0;
                File.WriteAllText("TestResults/ArdeliaFurSource/caster-projection-uniform-gpu.json", JsonUtility.ToJson(report, true));
                Debug.Log("ZMD_ARDELIA_CASTER_PROJECTION_GPU passed=" + report.passed + " max=" + report.maximumError.ToString("R"));
                Require(report.passed, "The actual caster pass did not bind the exact original VS projection; receiver reconstruction is not interchangeable.");
            }
            finally { RenderTexture.active = old; command.Release(); target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(readback); Object.DestroyImmediate(material); }
        }

        static void Require(bool valid, string reason) { if (!valid) throw new InvalidDataException(reason); }
    }
}
