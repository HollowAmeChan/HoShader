using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldFurRoleShadowChecks
    {
        [Serializable] sealed class Fixtures { public string schema, sourcePS; public Fixture[] fixtures; }
        [Serializable] sealed class Fixture
        {
            public string name;
            public float[] positionWS, normalWS, lightRay, bias, worldToShadowColumns, tile, atlasInfo;
            public float strength;
            public bool domainValid;
            public Tap[] taps;
        }
        [Serializable] sealed class Tap { public int index; public float[] uv; public float weight, compareDepth; }
        [Serializable] sealed class Row { public string name; public float production, original, strengthened, originalStrengthened, error; }
        [Serializable] sealed class Report
        {
            public bool passed, comparisonDirectionPassed, hardwareDepthPatternPassed, invalidProducerPassed;
            public float maxError, maxRG8QuantizationError;
            public string scope = "Production Role9 versus original-DXBC bias/transform/tent taps on the same actual D16 GPU comparison texture. No CPU PCF interpolation approximation. Not full PS, original rasterized atlas or captured image parity.";
            public List<Row> rows = new List<Row>();
        }
        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        public static void RunSceneBatch()
        {
            try { Run(); EndfieldAkekuriFurChecks.RunBatch(); }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Role9 requires original Viewer D3D11.");
            string path = Environment.GetEnvironmentVariable("ENDFIELD_FUR_ROLE_FIXTURES");
            Need(!string.IsNullOrWhiteSpace(path) && File.Exists(path), "Generate ENDFIELD_FUR_ROLE_FIXTURES with fur_role_tent_oracle.py.");
            var fixtures = JsonUtility.FromJson<Fixtures>(File.ReadAllText(path));
            Need(fixtures?.schema == "endfield-fur-role9-original-taps-v1" && fixtures.fixtures?.Length >= 18
                && fixtures.sourcePS == "0bce34c4e2053e6af71b348647c3129946ccc2fdfd254ccf71153facc7b0e98e", "Original Role9 fixtures are not selected-source inputs.");
            var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/FurRole9");
            Need(shader != null && shader.isSupported, "Import FurRoleShadowChecks.shader.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            ShaderUtil.CompilePass(material,0,true); ShaderUtil.CompilePass(material,1,true);
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                Need(message.severity.ToString() != "Error", message.message);
            var target = new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var image = new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);
            var command = new CommandBuffer { name="Source Fur Role9 hardware comparison fixtures" };
            var atlases = new Dictionary<int,RenderTexture>();
            var old = RenderTexture.active;
            var report = new Report();
            try
            {
                target.Create();
                var small = Atlas(64,32);
                Fill(small,0); Color clear0=Draw(2);
                Fill(small,1); Color clear1=Draw(2);
                report.comparisonDirectionPassed = Mathf.Abs(clear0.r)<1e-6f && Mathf.Abs(clear0.g-1)<1e-6f
                    && Mathf.Abs(clear1.r-1)<1e-6f && Mathf.Abs(clear1.g)<1e-6f;
                Debug.Log($"ZMD_FUR_ROLE9_DEPTH_PROBE clear0={clear0:R} clear1={clear1:R}");
                Need(report.comparisonDirectionPassed,$"Physical D16 values/comparison direction are not [0,1] -> [1,0]: clear0={clear0:R}, clear1={clear1:R}.");
                Fill(small,2); Color patternProbe=Draw(2);
                report.hardwareDepthPatternPassed=Mathf.Abs(patternProbe.r-.125f)<1f/65535f;
                Need(report.hardwareDepthPatternPassed,"The synthetic D16 pattern did not write its physical SV_Depth values: "+patternProbe);
                foreach (var f in fixtures.fixtures)
                {
                    var atlas=Atlas((int)f.atlasInfo[2],(int)f.atlasInfo[3]); Fill(atlas,2);
                    var matrix=new Matrix4x4(); for(int i=0;i<16;i++)matrix[i]=f.worldToShadowColumns[i];
                    material.SetMatrix("_EndfieldFurRoleWorldToShadow",matrix);
                    material.SetVector("_EndfieldFurRoleLightRay",V(f.lightRay)); material.SetVector("_EndfieldFurRoleBias",V(f.bias));
                    material.SetVector("_EndfieldFurRoleAtlasInfo",V(f.atlasInfo)); material.SetVector("_EndfieldFurRoleTile",V(f.tile));
                    material.SetFloat("_EndfieldFurRoleStrength",f.strength); material.SetFloat("_EndfieldFurRoleShadowValid",1);
                    material.SetFloat("_EndfieldFurLegacyRoleForDiagnostics",0);
                    material.SetVector("_ProbePosition",V(f.positionWS)); material.SetVector("_ProbeNormal",V(f.normalWS));
                    material.SetFloat("_ProbeDomainValid",f.domainValid?1:0);
                    var taps=new Vector4[9]; foreach(var tap in f.taps)taps[tap.index]=new Vector4(tap.uv[0],tap.uv[1],tap.weight,tap.compareDepth);
                    material.SetVectorArray("_ProbeOriginalTaps",taps);
                    Color actual=Draw(0),reference=Draw(1);
                    float error=Mathf.Max(Mathf.Abs(actual.r-reference.r),Mathf.Abs(actual.g-reference.g));
                    Need(float.IsFinite(error),"Nonfinite Role9 fixture "+f.name);
                    report.maxError=Mathf.Max(report.maxError,error); report.maxRG8QuantizationError=Mathf.Max(report.maxRG8QuantizationError,actual.b);
                    report.rows.Add(new Row{name=f.name,production=actual.r,original=reference.r,
                        strengthened=actual.g,originalStrengthened=reference.g,error=error});
                }
                material.SetFloat("_EndfieldFurRoleShadowValid",0);
                report.invalidProducerPassed=Mathf.Abs(Draw(0).g-1)<1e-6f;
                report.passed=report.comparisonDirectionPassed&&report.hardwareDepthPatternPassed
                    &&report.invalidProducerPassed&&report.maxError<5e-6f&&report.maxRG8QuantizationError>1e-5f;
                Directory.CreateDirectory("TestResults/AkekuriFurNative");
                File.WriteAllText("TestResults/AkekuriFurNative/fur-role9-gpu.json",JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_FUR_ROLE9_GPU passed={report.passed} fixtures={report.rows.Count} maxError={report.maxError:R} RG8loss={report.maxRG8QuantizationError:R}");
                Need(report.passed,"Role9 differs from original-DXBC taps; inspect fur-role9-gpu.json.");
            }
            finally
            {
                RenderTexture.active=old; command.Release(); target.Release();
                foreach(var atlas in atlases.Values){atlas.Release();Object.DestroyImmediate(atlas);}
                Object.DestroyImmediate(target);Object.DestroyImmediate(image);Object.DestroyImmediate(material);
            }
            RenderTexture Atlas(int width,int height)
            {
                int key=width*32768+height;
                if(!atlases.TryGetValue(key,out var atlas))
                {
                    atlas=new RenderTexture(new RenderTextureDescriptor(width,height) {
                        graphicsFormat=GraphicsFormat.None,depthStencilFormat=GraphicsFormat.D16_UNorm,msaaSamples=1,
                        // Match RecordAtlas(isShadowMap=false). The explicit
                        // comparison sampler determines filtering, not this flag.
                        shadowSamplingMode=ShadowSamplingMode.RawDepth
                    }); atlas.filterMode=FilterMode.Point;atlas.wrapMode=TextureWrapMode.Clamp;
                    Need(atlas.Create(),"D16 atlas creation failed.");atlases.Add(key,atlas);
                }
                material.SetTexture("_EndfieldFurRoleDepthAtlas",atlas,RenderTextureSubElement.Depth);return atlas;
            }
            void Fill(RenderTexture atlas,float pattern)
            {
                // Explicitly unbind the SRV before reusing the same resource as
                // a DSV; this standalone command path has no RenderGraph hazards.
                material.SetTexture("_EndfieldFurRoleDepthAtlas",null);
                material.SetFloat("_ProbePattern",pattern);command.Clear();
                command.SetRenderTarget(atlas);
                command.SetViewport(new Rect(0,0,atlas.width,atlas.height));
                // SV_Depth writes physical values. ClearRenderTarget's public
                // depth argument is remapped by Unity on reversed-Z devices.
                command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);
                Graphics.ExecuteCommandBuffer(command);
                material.SetTexture("_EndfieldFurRoleDepthAtlas",atlas,RenderTextureSubElement.Depth);
            }
            Color Draw(float mode)
            {
                material.SetFloat("_ProbeMode",mode);command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,1,1));
                command.ClearRenderTarget(false,true,Color.magenta);command.DrawProcedural(Matrix4x4.identity,material,1,MeshTopology.Triangles,3,1);
                Graphics.ExecuteCommandBuffer(command);RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1,1),0,0);image.Apply(false,false);return image.GetPixel(0,0);
            }
        }
        static Vector4 V(float[] a)=>new Vector4(a[0],a[1],a.Length>2?a[2]:0,a.Length>3?a[3]:0);
        static void Need(bool value,string message){if(!value)throw new InvalidDataException(message);}
    }
}
