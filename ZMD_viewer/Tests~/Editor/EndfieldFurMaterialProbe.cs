using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Production Fur functions on D3D11 against independently executed
    /// original DXBC slices. Constant texture fixtures do not prove sampler parity.</summary>
    public static class EndfieldFurMaterialProbe
    {
        [Serializable] sealed class Fixtures
        { public string schema, sourcePsSHA256, sourceVsSHA256; public Fixture[] fixtures; }
        [Serializable] sealed class Fixture
        {
            public string name;
            public float layer, noiseR, furFlowBaseStrength, furCutoffStart, furCutoffEnd, furEdgeFade;
            public float furLengthIntensity, furGravityStrength, furSharpen, furDirMapEnable, furColorEnable;
            public float[] baseUV, directionRGBA, furMapST, baseMapST, albedoRGB, furColorRGBA, normalWS, viewWS, positionWS;
            public float expectedCoverage, expectedCutoff;
            public float[] expectedColorRGB, expectedExpandXYZ;
        }
        [Serializable] sealed class Report
        {
            public bool passed;
            public int fixtureCount;
            public float maxCoverageError, maxCutoffError, maxColorError, maxExpansionError;
            public string sourcePsSHA256, sourceVsSHA256;
            public string scope = "D3D11 production Fur functions, original-DXBC expected arithmetic, injected constant RGBAFloat textures; not full-stage, mip or original-frame parity.";
        }

        public static void RunBatch()
        {
            try { Run(); UnityEditor.EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); UnityEditor.EditorApplication.Exit(1); }
        }

        public static void Run()
        {
            string path = Environment.GetEnvironmentVariable("ENDFIELD_FUR_MATERIAL_FIXTURES");
            Need(!string.IsNullOrWhiteSpace(path) && File.Exists(path), "Generate and assign ENDFIELD_FUR_MATERIAL_FIXTURES.");
            var source = JsonUtility.FromJson<Fixtures>(File.ReadAllText(path));
            Need(source?.schema == "endfield-fur-material-instruction-fixtures-v1" && source.fixtures?.Length >= 15,
                "Original-instruction fixture schema or coverage is missing.");
            Need(source.sourcePsSHA256 == "0bce34c4e2053e6af71b348647c3129946ccc2fdfd254ccf71153facc7b0e98e"
                && source.sourceVsSHA256 == "5604eb1170af185c0fe5252b09d7ca60510aa1e1903ea0b8dc7d1a6fca5201d6",
                "Fixture shader identities differ from the selected source Fur programs.");
            Shader shader = Shader.Find("Hidden/HoShader/Endfield/Tests/FurMaterialProbe");
            Need(shader != null && shader.isSupported, "Import the FurMaterialProbe shader.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            UnityEditor.ShaderUtil.CompilePass(material, 0, true);
            var direction = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            var noise = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            var target = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var readback = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            var command = new CommandBuffer { name = "Original instruction Fur material fixtures" };
            var report = new Report { fixtureCount = source.fixtures.Length, sourcePsSHA256 = source.sourcePsSHA256,
                sourceVsSHA256 = source.sourceVsSHA256 };
            RenderTexture old = RenderTexture.active;
            try
            {
                target.Create();
                material.SetTexture("_FurDirMap", direction); material.SetTexture("_FurMap", noise);
                material.SetVector("_EndfieldNativeSurfaceSampling", new Vector4(1, -1, 0, 0));
                foreach (var f in source.fixtures)
                {
                    direction.SetPixel(0, 0, new Color(f.directionRGBA[0], f.directionRGBA[1], f.directionRGBA[2], f.directionRGBA[3])); direction.Apply(false, false);
                    noise.SetPixel(0, 0, new Color(f.noiseR, 0, 0, 1)); noise.Apply(false, false);
                    material.SetFloat("_FurDirMapEnable", f.furDirMapEnable); material.SetFloat("_FurSharpen", f.furSharpen);
                    material.SetFloat("_FurColorEnable", f.furColorEnable); material.SetVector("_FurColor", V(f.furColorRGBA));
                    material.SetFloat("_FurCutoffStart", f.furCutoffStart); material.SetFloat("_FurCutoffEnd", f.furCutoffEnd);
                    material.SetFloat("_FurEdgeFade", f.furEdgeFade); material.SetFloat("_FurLengthIntensity", f.furLengthIntensity);
                    material.SetFloat("_FurGravityStrength", f.furGravityStrength); material.SetFloat("_FurFlowBaseStrength", f.furFlowBaseStrength);
                    material.SetVector("_BaseMap_ST", V(f.baseMapST)); material.SetVector("_FurMap_ST", V(f.furMapST));
                    material.SetVector("_ProbeBaseUVLayer", new Vector4(f.baseUV[0], f.baseUV[1], f.layer, 0));
                    material.SetVector("_ProbeNormal", V(f.normalWS)); material.SetVector("_ProbeView", V(f.viewWS));
                    material.SetVector("_ProbePosition", V(f.positionWS)); material.SetVector("_ProbeAlbedo", V(f.albedoRGB));
                    Color coverage = Draw(0), color = Draw(1), expansion = Draw(2);
                    report.maxCoverageError = Mathf.Max(report.maxCoverageError, Mathf.Abs(coverage.r - f.expectedCoverage));
                    report.maxCutoffError = Mathf.Max(report.maxCutoffError, Mathf.Abs(coverage.g - f.expectedCutoff));
                    for (int c = 0; c < 3; c++)
                    {
                        report.maxColorError = Mathf.Max(report.maxColorError, Mathf.Abs(color[c] - f.expectedColorRGB[c]));
                        report.maxExpansionError = Mathf.Max(report.maxExpansionError, Mathf.Abs(expansion[c] - f.expectedExpandXYZ[c]));
                    }
                    Need(Finite(coverage) && Finite(color) && Finite(expansion), "Non-finite Fur fixture: " + f.name);
                }
                report.passed = Mathf.Max(report.maxCoverageError, report.maxCutoffError, report.maxColorError, report.maxExpansionError) < 2e-5f;
                Directory.CreateDirectory("TestResults/AkekuriFurNative");
                File.WriteAllText("TestResults/AkekuriFurNative/fur-material-gpu.json", JsonUtility.ToJson(report, true));
                Debug.Log("ZMD_FUR_MATERIAL_GPU " + JsonUtility.ToJson(report));
                Need(report.passed, "Production Fur functions differ from original-instruction fixtures.");
            }
            finally
            {
                RenderTexture.active = old; command.Release(); target.Release();
                Object.DestroyImmediate(target); Object.DestroyImmediate(readback); Object.DestroyImmediate(direction);
                Object.DestroyImmediate(noise); Object.DestroyImmediate(material);
            }
            Color Draw(float mode)
            {
                material.SetFloat("_ProbeMode", mode); command.Clear();
                command.SetRenderTarget(target); command.ClearRenderTarget(false, true, Color.magenta);
                command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                Graphics.ExecuteCommandBuffer(command); RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); readback.Apply(false, false);
                return readback.GetPixel(0, 0);
            }
        }
        static Vector4 V(float[] a) => new Vector4(a[0], a[1], a.Length > 2 ? a[2] : 0, a.Length > 3 ? a[3] : 0);
        static bool Finite(Color c) => float.IsFinite(c.r) && float.IsFinite(c.g) && float.IsFinite(c.b) && float.IsFinite(c.a);
        static void Need(bool valid, string message) { if (!valid) throw new InvalidDataException(message); }
    }
}
