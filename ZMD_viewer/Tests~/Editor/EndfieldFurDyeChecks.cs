using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    // Production Dye functions, isolated from scene lighting and saved assets.
    public static class EndfieldFurDyeChecks
    {
        [Serializable] sealed class Document
        {
            public string schema, sourcePS;
            public bool passed;
            public Fixture[] dyeGPUFixtures;
        }
        [Serializable] sealed class Fixture
        {
            public string name;
            public float[] albedoBeforeLayerTint, layerTintFactor, dyeRGB, baseUV, baseST, dyeST;
            public float[] expectedRGB, disabledExpectedRGB, expectedDyeUV;
            public float dyeIntensity, sourceAlpha;
        }
        [Serializable] sealed class Row
        {
            public string name, phase, errorSpace = "linear float";
            public Vector4 actual, expected;
            public float maxError, tolerance;
        }
        [Serializable] sealed class Report
        {
            public bool passed, colorSpaceSeparationObserved;
            public string graphicsApi, colorSpace, sourcePS;
            public string fixtureSchema, fixtureInputSHA256;
            public int decodedFixtureCount;
            public string precisionReference = "Microsoft D3D11.3 Functional Specification 3.2.3.7 (sRGB-side 0.5 ULP), 7.18.16.2 (fixed-point format filtering precision).";
            public string scope = "Production Dye functions versus original-DXBC fixtures with injected, already-decoded RGB. Separate synthetic RGBA32 textures test actual Linear/sRGB decode, alpha, explicit linear-repeat/minmag-linear-mip-point sampling and explicit bias. Does not cover the full Character Forward/importer, captured BC7 bytes, scene lighting, terrain/VFX branches or final-image parity.";
            public List<Row> rows = new List<Row>();
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        public static void RunProductionBatch()
        {
            try
            {
                Run();
                EndfieldFurDyeForwardChecks.Run();
                EndfieldFurMaterialProbe.Run();
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Use only the original Viewer on D3D11.");
            Need(QualitySettings.activeColorSpace == ColorSpace.Linear, "sRGB sampler controls require the original linear-color Viewer.");
            string path = Environment.GetEnvironmentVariable("ENDFIELD_FUR_DYE_FIXTURES");
            if (string.IsNullOrWhiteSpace(path)) path = "TestResults/ArdeliaFurSource/fur-variant-source-audit.json";
            Need(File.Exists(path), "Generate the source expectations with fur_variant_source_audit.py.");
            var fixtures = JsonUtility.FromJson<Document>(File.ReadAllText(path));
            Need(fixtures != null && fixtures.passed && fixtures.schema == "endfield-fur-active-variant-source-audit-v2"
                && fixtures.sourcePS == "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
                && fixtures.dyeGPUFixtures != null && fixtures.dyeGPUFixtures.Length >= 60,
                "Require hash-locked original Dye fixture inputs, not candidate-generated expected values.");
            var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/FurDye");
            Need(shader != null && shader.isSupported, "Stage the production Dye checks shader.");
            var enabled = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var disabled = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            enabled.EnableKeyword("_CHARACTER_FUR_DYE"); disabled.DisableKeyword("_CHARACTER_FUR_DYE");
            ShaderUtil.CompilePass(enabled, 0, true); ShaderUtil.CompilePass(disabled, 0, true);
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                Need(message.severity.ToString() != "Error", message.message);
            var target = new RenderTexture(16,16,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var readback = new Texture2D(16,16,TextureFormat.RGBAFloat,false,true);
            var decoded = new Texture2D(1,1,TextureFormat.RGBAFloat,false,true)
            { filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp };
            var resources = new List<Texture2D> { decoded };
            var command = new CommandBuffer { name="Original Fur Dye production-function fixture and sampler controls" };
            var previous = RenderTexture.active;
            var report = new Report { graphicsApi=SystemInfo.graphicsDeviceType.ToString(),
                colorSpace=QualitySettings.activeColorSpace.ToString(), sourcePS=fixtures.sourcePS };
            report.fixtureSchema=fixtures.schema;
            using(var sha=SHA256.Create())
                report.fixtureInputSHA256=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();
            try
            {
                target.Create();
                foreach (var f in fixtures.dyeGPUFixtures)
                {
                    Need(f.expectedDyeUV != null && f.expectedDyeUV.Length == 2 && f.disabledExpectedRGB != null,
                        "Regenerate enriched source fixtures with signed/small/zero ST and disabled controls.");
                    decoded.SetPixel(0,0,new Color(f.dyeRGB[0],f.dyeRGB[1],f.dyeRGB[2],.91f)); decoded.Apply(false,false);
                    foreach (var material in new[] { enabled,disabled })
                    {
                        Reset(material,decoded); material.SetVector("_ProbeBase",V(f.albedoBeforeLayerTint,f.sourceAlpha));
                        material.SetVector("_ProbeTint",V(f.layerTintFactor)); material.SetVector("_ProbeBaseUV",V(f.baseUV));
                        material.SetVector("_ProbeBaseST",V(f.baseST)); material.SetVector("_ProbeDyeST",V(f.dyeST));
                        material.SetFloat("_ProbeIntensity",f.dyeIntensity);
                    }
                    Check(f.name+" / enabled", "decoded-source-arithmetic", enabled, V(f.expectedRGB,f.sourceAlpha),5e-6f);
                    Check(f.name+" / keyword-disabled", "disabled-keyword-and-alpha", disabled, V(f.disabledExpectedRGB,f.sourceAlpha),5e-6f);
                    enabled.SetFloat("_ProbeMode",1);
                    Check(f.name+" / source-UV", "original-source-UV", enabled,
                        new Vector4(f.expectedDyeUV[0],f.expectedDyeUV[1],0,1),5e-6f);
                    report.decodedFixtureCount++;
                }

                var colors = new[] { new Color32(64,32,128,51),new Color32(192,200,32,102),
                    new Color32(32,220,250,153),new Color32(240,60,120,204) };
                Vector4 sampleLinear=Vector4.zero,sampleSrgb=Vector4.zero;
                foreach (bool srgb in new[] { false,true })
                {
                    var spatial = new Texture2D(2,2,TextureFormat.RGBA32,false,!srgb)
                    { filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,anisoLevel=0 };
                    spatial.SetPixels32(colors);spatial.Apply(false,false);resources.Add(spatial);
                    Need(GraphicsFormatUtility.IsSRGBFormat(spatial.graphicsFormat)==srgb,"Texture GPU format does not select requested decode.");
                    string label=srgb?"sRGB":"Linear";
                    Reset(enabled,spatial);enabled.SetFloat("_ProbeMode",3);
                    var gpuDecoded=new Vector4[4];
                    for(int index=0;index<4;index++)
                    {
                        enabled.SetVector("_ProbeBaseUV",new Vector4(index%2,index/2,0,0));
                        gpuDecoded[index]=Draw(enabled);
                        Debug.Log($"ZMD_FUR_DYE_DECODE {label} texel={index} GPU={gpuDecoded[index]:R} analytic={Decode(colors[index],srgb):R}");
                        if(srgb) CheckSRGB8(label+" / load-decode-"+index,"actual-srgb8-decode",enabled,colors[index]);
                        else Check(label+" / load-decode-"+index,"actual-linear8-decode",enabled,Decode(colors[index],false),1e-6f);
                    }
                    enabled.SetFloat("_ProbeMode",2);
                    Spatial("texel-center",new Vector2(.25f,.25f),gpuDecoded[0]);
                    Vector4 average=Vector4.zero;foreach(var color in gpuDecoded)average+=color*.25f;
                    Spatial("repeat-seam-linear",Vector2.zero,average);
                    Spatial("negative-repeat",new Vector2(-.25f,.25f),gpuDecoded[1]);
                    Spatial("positive-repeat",new Vector2(1.25f,.75f),gpuDecoded[2]);
                    enabled.SetVector("_ProbeBaseUV",new Vector4(.25f,.25f,0,0));
                    if(srgb)sampleSrgb=Draw(enabled);else sampleLinear=Draw(enabled);

                    var sentinel=Sentinel(16,srgb);resources.Add(sentinel);Reset(enabled,sentinel);
                    enabled.SetFloat("_ProbeMode",2);enabled.SetFloat("_ProbeScreenUV",1);
                    Mip("mip-point-below-half",1.25f,0,1);
                    Mip("mip-point-above-half",1.75f,0,2);
                    Mip("fractional-positive-bias",1.25f,.4f,2);
                    Mip("fractional-negative-bias",2.75f,-.4f,2);
                    Mip("negative-bias-minimum",.25f,-.75f,0);
                    Mip("positive-bias-maximum",3.25f,4,4);

                    void Spatial(string name,Vector2 uv,Vector4 expected)
                    {
                        enabled.SetVector("_ProbeBaseUV",new Vector4(uv.x,uv.y,0,0));
                        // Reference texels use this device's actual format
                        // decode. The fixed-point filter itself only promises
                        // at least its UNORM8 format precision, not float32.
                        Check(label+" / "+name,"actual-sampler-decode",enabled,expected,1f/255f);
                    }
                    void Mip(string name,float lod,float bias,int level)
                    {
                        float scale=Mathf.Pow(2,lod)/16f;
                        enabled.SetVector("_ProbeUVScale",new Vector4(scale,scale,0,0)); enabled.SetFloat("_ProbeMipBias",bias);
                        if(srgb) CheckSRGB8(label+" / "+name,"actual-sampler-mip-and-bias",enabled,MipColor(level));
                        else Check(label+" / "+name,"actual-sampler-mip-and-bias",enabled,Decode(MipColor(level),false),1e-6f);
                    }
                }
                report.colorSpaceSeparationObserved=Mathf.Abs(sampleLinear.z-sampleSrgb.z)>.1f;
                report.passed=report.colorSpaceSeparationObserved&&report.rows.TrueForAll(row=>row.maxError<=row.tolerance);
                Directory.CreateDirectory("TestResults/ArdeliaFurSource");
                File.WriteAllText("TestResults/ArdeliaFurSource/fur-dye-gpu.json",JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_FUR_DYE passed={report.passed} sourceFixtures={report.decodedFixtureCount} rows={report.rows.Count} distinctDecode={report.colorSpaceSeparationObserved}");
                Need(report.passed,"Production Dye functions differ from the source contract; inspect fur-dye-gpu.json.");
            }
            finally
            {
                RenderTexture.active=previous;command.Release();target.Release();Object.DestroyImmediate(target);
                Object.DestroyImmediate(readback);foreach(var texture in resources)Object.DestroyImmediate(texture);
                Object.DestroyImmediate(enabled);Object.DestroyImmediate(disabled);
            }

            void Check(string name,string phase,Material material,Vector4 expected,float tolerance)
            {
                Vector4 actual=Draw(material);float max=0;
                for(int i=0;i<4;i++){Need(float.IsFinite(actual[i]),"Nonfinite Dye candidate output: "+name);max=Mathf.Max(max,Mathf.Abs(actual[i]-expected[i]));}
                report.rows.Add(new Row{name=name,phase=phase,actual=actual,expected=expected,maxError=max,tolerance=tolerance});
            }
            void CheckSRGB8(string name,string phase,Material material,Color32 encoded)
            {
                Vector4 actual=Draw(material), expected=Decode(encoded,true);
                float[] codes={encoded.r,encoded.g,encoded.b}; float max=0;
                for(int i=0;i<3;i++)
                {
                    Need(float.IsFinite(actual[i])&&actual[i]>=0&&actual[i]<=1,"Invalid hardware sRGB value: "+name);
                    max=Mathf.Max(max,Mathf.Abs(EncodeSRGB(actual[i])*255f-codes[i]));
                    if(codes[i]==0||codes[i]==255) Need(actual[i]==codes[i]/255f,"sRGB endpoints must be exact: "+name);
                }
                Need(Mathf.Abs(actual.w-encoded.a/255f)<1e-6f,"sRGB incorrectly transformed alpha: "+name);
                report.rows.Add(new Row{name=name,phase=phase,actual=actual,expected=expected,maxError=max,tolerance=.5001f,
                    errorSpace="8-bit sRGB code-value ULP after ideal inverse conversion; alpha independently exact"});
            }
            Vector4 Draw(Material material)
            {
                command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,16,16));
                command.ClearRenderTarget(false,true,Color.magenta);
                command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);
                RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,16,16),0,0);readback.Apply(false,false);
                return readback.GetPixel(8,8);
            }
        }

        static void Reset(Material material,Texture texture)
        {
                material.SetTexture("_ProbeDyeTex",texture);material.SetVector("_ProbeBase",Vector4.one);
            material.SetVector("_ProbeTint",Vector4.one);material.SetVector("_ProbeBaseUV",Vector4.zero);
            material.SetVector("_ProbeBaseST",new Vector4(1,1,0,0));material.SetVector("_ProbeDyeST",new Vector4(1,1,0,0));
            material.SetFloat("_ProbeMode",0);material.SetFloat("_ProbeMipBias",0);material.SetFloat("_ProbeIntensity",1);
            material.SetFloat("_ProbeScreenUV",0);material.SetVector("_ProbeUVScale",Vector4.zero);
        }
        static Texture2D Sentinel(int size,bool srgb)
        {
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true,!srgb)
            {filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=0};
            for(int mip=0;mip<texture.mipmapCount;mip++)
            {
                int edge=Mathf.Max(1,size>>mip);var values=new Color32[edge*edge];
                for(int i=0;i<values.Length;i++)values[i]=MipColor(mip);texture.SetPixels32(values,mip);
            }
            texture.Apply(false,false);return texture;
        }
        static Color32 MipColor(int mip)=>new Color32((byte)(20+40*mip),(byte)(35+25*mip),(byte)(190-25*mip),(byte)(35+40*mip));
        static Vector4 Decode(Color32 c,bool srgb)=>new Vector4(srgb?DecodeSRGB(c.r/255f):c.r/255f,
            srgb?DecodeSRGB(c.g/255f):c.g/255f,srgb?DecodeSRGB(c.b/255f):c.b/255f,c.a/255f);
        static float DecodeSRGB(float c)=>c<=.04045f?c/12.92f:Mathf.Pow((c+.055f)/1.055f,2.4f);
        static float EncodeSRGB(float c)=>c<=.0031308f?c*12.92f:1.055f*Mathf.Pow(c,1f/2.4f)-.055f;
        static Vector4 V(float[] x,float alpha=0)=>new Vector4(x[0],x[1],x.Length>2?x[2]:0,x.Length>3?x[3]:alpha);
        static void Need(bool value,string message){if(!value)throw new InvalidDataException(message);}
    }
}
