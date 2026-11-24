using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldClothVfxColorChecks
    {
        [Serializable] sealed class Fixture{public int captureIndex,variation;public float[] cb27,cb28,cb29;}
        [Serializable] sealed class Fixtures{public bool passed;public string schema;public Fixture[] fixtures;}
        [Serializable] sealed class Row{public int application,capture;public string property;public Vector4 actual,expected,serialized;public float error;public bool passed;}
        [Serializable] sealed class GateRow{public string name;public bool expectedVfx,actualVfx,passed;public float mainUV;}
        [Serializable] sealed class Report
        {
            public bool passed,realApplyMaterialInvoked,productionPropertyBlockCopied,importerGatesPassed;
            public string sourceMaterialSHA256,fixtureSHA256,productionPropertiesSHA256,graphicsApi;
            public float maxError;public List<Row> rows=new List<Row>();
            public List<GateRow> gateRows=new List<GateRow>();
            public string scope="Actual private formal importer ApplyMaterial invoked on the source Ardelia Fur02 material record, then probe copies its fresh in-memory material values using verbatim production ShaderLab Properties and unchanged EndfieldInput CBUFFER. Three color uniforms versus three captured CB windows, twice to catch repeated conversion. No manual shader-color injection. Not full import/publication, enabled full Ardelia Fur, or image parity.";
        }
        public static void RunBatch(){try{Run();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&QualitySettings.activeColorSpace==ColorSpace.Linear,"Use original linear Viewer on D3D11.");
            const string sourcePath="Assets/EndfieldLocal/Ardelia/material_properties.json",fixturePath="TestResults/ArdeliaFurSource/fur-vfx-fixtures.json";
            var fixtures=JsonUtility.FromJson<Fixtures>(File.ReadAllText(fixturePath));Need(fixtures.passed&&fixtures.schema=="endfield-fur-vfx-source-v1","Source fixtures missing.");
            Type importer=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("HoShader.ZMD.Viewer.Editor.EndfieldFormalActorImporter")).FirstOrDefault(t=>t!=null);Need(importer!=null,"Formal importer unavailable.");
            const BindingFlags nested=BindingFlags.NonPublic|BindingFlags.Public;
            var docType=importer.GetNestedType("MaterialDocument",nested);var document=JsonUtility.FromJson(File.ReadAllText(sourcePath),docType);
            var records=(Array)docType.GetField("materials").GetValue(document);object source=null;
            foreach(var record in records)if((string)record.GetType().GetField("name").GetValue(record)=="M_actor_ardelia_fur_02")source=record;
            Need(source!=null,"Exact source material missing.");
            var instance=Activator.CreateInstance(importer,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{"Ardelia","Ardelia","chr_0025_ardelia",-9154211406247000246L,18,1.7f,"SourceTextures",false,null,null},null);
            var apply=importer.GetMethod("ApplyMaterial",BindingFlags.Instance|BindingFlags.NonPublic);Need(apply!=null,"Real ApplyMaterial method missing.");
            var target=new Material(Shader.Find("HoShader/Endfield/URP/Character")){hideFlags=HideFlags.HideAndDontSave};
            const string probePath="Assets/Editor/__EndfieldClothVfxColorProbe.shader";Need(!File.Exists(probePath),"Do not overwrite another probe.");
            string production=File.ReadAllText("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldCharacter.shader");
            int start=production.IndexOf("Properties",StringComparison.Ordinal),brace=production.IndexOf('{',start),depth=1,end=brace+1;
            while(depth>0){if(production[end]=='{')depth++;if(production[end]=='}')depth--;end++;}
            string properties=production.Substring(start,end-start);
            string shaderText="Shader \"Hidden/HoShader/Endfield/Tests/ClothVfxColor\" {\n"+properties+@"
SubShader { Tags { ""RenderPipeline""=""UniversalPipeline"" } Pass { Cull Off ZWrite Off ZTest Always Blend Off
HLSLPROGRAM
#pragma target 4.5
#pragma vertex Vertex
#pragma fragment Fragment
#include ""Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldInput.hlsl""
float4 Vertex(uint id:SV_VertexID):SV_Position{return GetFullScreenTriangleVertexPosition(id);}
float4 Fragment(float4 p:SV_Position):SV_Target { if(p.x<1)return _VFXColor;if(p.x<2)return _VFXBlendTint;return _VFXFresnelColor; }
ENDHLSL
} } }";
            var report=new Report{graphicsApi=SystemInfo.graphicsDeviceType.ToString(),sourceMaterialSHA256=Hash(File.ReadAllBytes(sourcePath)),fixtureSHA256=Hash(File.ReadAllBytes(fixturePath)),productionPropertiesSHA256=Hash(Encoding.UTF8.GetBytes(properties))};
            Material probe=null;var rt=new RenderTexture(3,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);var cpu=new Texture2D(3,1,TextureFormat.RGBAFloat,false,true);var command=new CommandBuffer{name="Real source VFX color importer transport"};
            var old=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation,srgb=GL.sRGBWrite,created=false;
            try
            {
                File.WriteAllText(probePath,shaderText,new UTF8Encoding(false));created=true;AssetDatabase.ImportAsset(probePath,ImportAssetOptions.ForceSynchronousImport);
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(probePath);Need(shader!=null&&shader.isSupported,"Color probe did not compile.");probe=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                report.productionPropertyBlockCopied=true;ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;rt.Create();ShaderUtil.CompilePass(probe,0,true);
                for(int application=0;application<2;application++)
                {
                    var importReport=Activator.CreateInstance(importer.GetNestedType("Report",nested),true);
                    apply.Invoke(instance,new object[]{source,target,importReport,new Dictionary<string,Texture2D>(),null});report.realApplyMaterialInvoked=true;
                    Need(!target.IsKeywordEnabled("_CHARACTER_FUR")&&!target.IsKeywordEnabled("_CHARACTER_FUR_DYE")
                        &&!target.IsKeywordEnabled("_CHARACTER_VFX_SPECIAL")&&target.GetFloat("_UseCharacterFur")==0
                        &&target.GetFloat("_FurDyeEnable")==0&&target.GetFloat("_EnableCharacterVFX")==0,
                        "Fresh unaudited Ardelia Fur must not silently publish a partial active variant.");
                    probe.CopyPropertiesFromMaterial(target);command.Clear();command.SetRenderTarget(rt);command.SetViewport(new Rect(0,0,3,1));command.ClearRenderTarget(false,true,Color.magenta);command.DrawProcedural(Matrix4x4.identity,probe,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);
                    foreach(var error in ShaderUtil.GetShaderMessages(shader))Need(error.severity.ToString()!="Error",error.message);
                    RenderTexture.active=rt;cpu.ReadPixels(new Rect(0,0,3,1),0,0);cpu.Apply(false,false);var pixels=cpu.GetPixels();string[] names={"_VFXColor","_VFXBlendTint","_VFXFresnelColor"};
                    foreach(var f in fixtures.fixtures.Where(x=>x.variation==0).GroupBy(x=>x.captureIndex).Select(x=>x.First()))
                        for(int index=0;index<3;index++)
                        {
                            var sourceValue=index==0?f.cb29:index==1?f.cb27:f.cb28;var expected=new Vector4(sourceValue[0],sourceValue[1],sourceValue[2],sourceValue[3]);float error=0;
                            for(int c=0;c<4;c++){Need(float.IsFinite(pixels[index][c]),"Nonfinite source color.");error=Mathf.Max(error,Mathf.Abs(pixels[index][c]-expected[c]));}
                            report.rows.Add(new Row{application=application,capture=f.captureIndex,property=names[index],actual=pixels[index],expected=expected,serialized=target.GetColor(names[index]),error=error,passed=error<2e-5f});report.maxError=Mathf.Max(report.maxError,error);
                        }
                }
                foreach(float selector in new[]{0f,1.49f,1.5f,2f})Gate("source-keyword-uv-"+selector,selector,true,selector<1.5f);
                Gate("scalar-only-must-stay-off",0,false,false);
                report.importerGatesPassed=report.gateRows.Count==5&&report.gateRows.TrueForAll(x=>x.passed);
                report.passed=report.rows.Count==18&&report.rows.TrueForAll(x=>x.passed)&&report.realApplyMaterialInvoked&&report.importerGatesPassed;
                File.WriteAllText("TestResults/ArdeliaFurSource/cloth-vfx-color-transport-gpu.json",JsonUtility.ToJson(report,true));Debug.Log($"ZMD_CLOTH_VFX_COLOR passed={report.passed} observations={report.rows.Count} maxError={report.maxError:R}");Need(report.passed,"Real source importer VFX colors differ from captured CB uniforms.");
                void Gate(string name,float selector,bool keyword,bool expected)
                {
                    // Clone source data only; no asset is published. Remove Fur
                    // to isolate the ordinary Cloth VFX keyword/UV policy.
                    object fixture=JsonUtility.FromJson(JsonUtility.ToJson(source),source.GetType());
                    var keywordField=fixture.GetType().GetField("valid_keywords");
                    string[] keywords=((string[])keywordField.GetValue(fixture)).Where(k=>k!="_CHARACTER_FUR"&&k!="_CHARACTER_FUR_DYE"&&k!="_CHARACTER_VFX_SPECIAL").ToArray();
                    keywordField.SetValue(fixture,keyword?keywords.Concat(new[]{"_CHARACTER_VFX_SPECIAL"}).ToArray():keywords);
                    var scalars=(Array)fixture.GetType().GetField("floats").GetValue(fixture);
                    foreach(var scalar in scalars)
                    {
                        string property=(string)scalar.GetType().GetField("name").GetValue(scalar);
                        if(property=="_VFXMainUVSet")scalar.GetType().GetField("value").SetValue(scalar,selector);
                        if(property=="_EnableCharacterVFX")scalar.GetType().GetField("value").SetValue(scalar,1f);
                    }
                    var state=Activator.CreateInstance(importer.GetNestedType("Report",nested),true);
                    apply.Invoke(instance,new object[]{fixture,target,state,new Dictionary<string,Texture2D>(),null});
                    bool actual=target.IsKeywordEnabled("_CHARACTER_VFX_SPECIAL");
                    bool passed=actual==expected&&target.GetFloat("_EnableCharacterVFX")== (expected?1:0)
                        &&!target.IsKeywordEnabled("_CHARACTER_FUR")&&!target.IsKeywordEnabled("_CHARACTER_FUR_DYE");
                    report.gateRows.Add(new GateRow{name=name,mainUV=selector,expectedVfx=expected,actualVfx=actual,passed=passed});
                }
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation=async;GL.sRGBWrite=srgb;RenderTexture.active=old;command.Release();rt.Release();Object.DestroyImmediate(target);if(probe!=null)Object.DestroyImmediate(probe);Object.DestroyImmediate(rt);Object.DestroyImmediate(cpu);if(created)AssetDatabase.DeleteAsset(probePath);
            }
        }
        static string Hash(byte[] b){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
        static void Need(bool okay,string why){if(!okay)throw new InvalidDataException(why);}
    }
}
