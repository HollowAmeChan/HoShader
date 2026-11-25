using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldNativeRimTintForwardChecks
    {
        const string Root="TestResults/ArdeliaFurSource/RimTint";
        sealed class Row {public string id,stage;public Vector4 actual,expected;public string[] actualBits,expectedBits;}
        sealed class Report
        {
            public string schema="endfield-native-rim-tint-actual-forward-v1",error,prepareSHA256,nativeAuditSHA256,productionModuleSHA256,coreReportSHA256;
            public string scope="Real Character ForwardLit pass and native-light material context, decoded synthetic Float32 BaseMap/no-Packed inputs. Source shader-slice GPU expectations on the same adapter, exact prelight/energy/firstMAD/final tint bits. Original raw color uniforms are injected via MPB. Three opaque Hair alpha controls check that premultiply remains after the tint cutpoint. This is not original BC7 sampling, full native PS, whole lighting/NPR scene composition or nonzero captured AutoRim contribution. No scene/assets saved.";
            public bool passed;public int cases,draws,alphaControls,sourceScopeControls;public List<Row> rows=new List<Row>();
        }
        public static void RunProduction()=>Run(false);
        public static void RunEnergyControls()=>Run(true);
        static void Run(bool energyControls)
        {
            var report=new Report();Material material=null;Mesh mesh=null;Texture2D input=null,white=null;
            RenderTexture target=null;CommandBuffer command=null;
            bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSrgb=GL.sRGBWrite;
            var oldCamera=Shader.GetGlobalVector("_WorldSpaceCameraPos");var oldMain=Shader.GetGlobalVector("_MainLightPosition");var oldColor=Shader.GetGlobalColor("_MainLightColor");
            var oldTarget=RenderTexture.active;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&BitConverter.IsLittleEndian,"Use sole D3D11 original Viewer.");
                if(energyControls)report.scope="Actual Character ForwardLit raw authored metallic controls, including values outside0..1 and factorization counterexamples. No-Packed Fur native profile, same module and original-token GPU reference; exact prelight/energy/first/final bits, no generic-surface clamp. This is a scalar/caller test, not a claim that all other source material operations are restored outside their authored range. No assets/scene saved.";
                int expectedCases=energyControls?9:108,expectedJobs=expectedCases*2;
                string oracle=energyControls?"/NativeOracleEnergy":"/NativeOracle";
                var preparePath=Root+oracle+"/prepare-report.json";var auditPath=Root+oracle+"/result-audit.json";
                var prepare=JObject.Parse(File.ReadAllText(preparePath));var audit=JObject.Parse(File.ReadAllText(auditPath));
                string corePath=energyControls?Root+"/production-energy-gpu.json":File.Exists(Root+"/production-gpu-with-legacy-control.json")?Root+"/production-gpu-with-legacy-control.json":Root+"/production-gpu.json";
                var core=JObject.Parse(File.ReadAllText(corePath));
                report.prepareSHA256=Hash(File.ReadAllBytes(preparePath));report.nativeAuditSHA256=Hash(File.ReadAllBytes(auditPath));report.coreReportSHA256=Hash(File.ReadAllBytes(corePath));
                Need(audit.Value<bool>("passed")&&audit.Value<bool>("complete")&&audit.Value<int>("completedJobCount")==expectedJobs&&core.Value<bool>("passed"),"First run the frozen native oracle and direct production-core comparison.");
                Need(core.Value<string>("prepareSHA256")==report.prepareSHA256&&core.Value<string>("nativeAuditSHA256")==report.nativeAuditSHA256,"Core comparison does not cover these oracle bytes.");
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeRimTint.hlsl");
                Need(package!=null,"Production module package missing.");report.productionModuleSHA256=Hash(File.ReadAllBytes(Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldNativeRimTint.hlsl")));
                Need(core.Value<string>("productionModuleSHA256")==report.productionModuleSHA256,"Production core changed after direct comparison.");
                Need(((JArray)audit["hardwareAdapters"]).Count==1&&audit["hardwareAdapters"][0].Value<string>().Trim()==SystemInfo.graphicsDeviceName.Trim(),"Oracle and Unity hardware differ.");
                var observed=((JArray)audit["rows"]).ToDictionary(x=>x.Value<string>("id"));
                var profile=AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>("Assets/EndfieldLocal/Ardelia/CapturedIllumination.asset");
                Need(profile!=null&&profile.characterParams?.Length==17,"Use the existing captured profile for valid native-light inputs.");
                var shader=Shader.Find("HoShader/Endfield/URP/Character");Need(shader!=null&&shader.isSupported,"Production Character shader missing.");
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};int pass=material.FindPass("ForwardLit");Need(pass>=0,"Actual Forward pass missing.");
                mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave,name="Transient source Rim tint Forward triangle"};
                mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(3,-1,0),new Vector3(-1,3,0)};
                mesh.normals=new[]{Vector3.forward,Vector3.forward,Vector3.forward};mesh.tangents=new[]{new Vector4(1,0,0,1),new Vector4(1,0,0,1),new Vector4(1,0,0,1)};
                mesh.uv=new[]{Vector2.one*.5f,Vector2.one*.5f,Vector2.one*.5f};mesh.uv2=new[]{Vector2.zero,Vector2.zero,Vector2.zero};mesh.triangles=new[]{0,1,2};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*100);
                input=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point};
                white=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point};white.SetPixel(0,0,Color.white);white.Apply();
                material.SetTexture("_BaseMap",input);material.SetTexture("_FurMap",white);material.SetTexture("_FurDirMap",white);
                foreach(var item in new Dictionary<string,float>{{"_NativeIllumination",1},{"_NativeRimTintSource",1},{"_NativeHairRimSource",0},{"_UsePackedMap",0},{"_UseBumpMap",0},{"_UseSpecBumpMap",0},{"_UseDiffRamp",0},{"_UseSpecRamp",0},{"_Metallic",0},{"_Roughness",.5f},{"_Reflectivity",.5f},{"_SkinLutStrength",0},{"_AlphaClip",0},{"_ForwardAlphaClip",0},{"_HairNativeDepthEquality",0},{"_RenderStateMode",1},{"_Cull",0},{"_ZWrite",0},{"_ZTest",8},{"_SrcBlend",1},{"_DstBlend",0},{"_AlphaSrcBlend",1},{"_AlphaDstBlend",0},{"_FurAO",1},{"_FurDirMapEnable",0},{"_FurLengthIntensity",0},{"_FurGravityStrength",0},{"_FurFlowBaseStrength",0},{"_FurCutoffStart",.05f},{"_FurCutoffEnd",.525f},{"_FurEdgeFade",.475f},{"_FurTTIntensity",0},{"_FurSharpen",0},{"_FurNoise",0},{"_FurDyeEnable",0},{"_BackFaceNormalFlip",0},{"_EnableCharacterVFX",0},{"_NativeAlphaPremultiply",0}})material.SetFloat(item.Key,item.Value);
                var block=new MaterialPropertyBlock();
                for(int i=0;i<17;i++)block.SetVector("_EndfieldCharacterParams"+i,profile.characterParams[i]);
                block.SetVector("_BaseColor",Vector4.one);block.SetVector("_FurColor",Vector4.one);
                block.SetVector("_EndfieldIlluminationState",new Vector4(1,2,1,0));block.SetVector("_EndfieldIlluminationPaletteOrigin",Vector4.zero);
                block.SetVector("_EndfieldSceneDirectionalDirection",profile.directionalDirection);block.SetVector("_EndfieldSceneDirectionalColor",profile.directionalColor);
                block.SetVector("_EndfieldSceneDirectionalCustomData1",profile.directionalCustomData1);block.SetVector("_EndfieldSceneDirectionalCustomData2",profile.directionalCustomData2);
                block.SetVector("_EndfieldSceneEnvironment0",profile.environmentGlobalParams0);block.SetVector("_EndfieldSceneExposure",profile.exposureWithMiscParams);
                block.SetFloat("_EndfieldSceneDirectionalShadowStrength",profile.directionalShadowStrength);block.SetVector("_EndfieldSceneAutoIVMain",profile.autoIVMain);block.SetVector("_EndfieldSceneAutoIVSkin",profile.autoIVSkin);
                block.SetVector("_EndfieldPunctualState",Vector4.zero);block.SetFloat("_EndfieldCharacterCubemapValid",0);block.SetVector("_EndfieldNativeSurfaceSampling",new Vector4(1,-1,0,0));
                target=new RenderTexture(1,1,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){hideFlags=HideFlags.HideAndDontSave,antiAliasing=1};Need(target.Create(),"Float32 Forward target missing.");
                command=new CommandBuffer{name="Actual Character Forward source Rim tint cutpoints"};ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;
                foreach(JObject item in prepare["cases"])
                {
                    bool fur=item.Value<string>("branch").StartsWith("fur-");ConfigureFamily(fur);
                    float[] prelight=item["prelight"].ToObject<float[]>();float strength=item.Value<float>("strength");
                    material.SetFloat("_Metallic",item.Value<float>("metallic"));block.SetFloat("_EndfieldRimTintDebugStrength",strength);
                    input.SetPixel(0,0,new Color(prelight[0],prelight[1],prelight[2],1));input.Apply(false,false);
                    var proof=observed[item.Value<string>("id")];float[] first=ReadRaw(proof["observations"]["first"]["raw"]),final=ReadRaw(proof["observations"]["final"]["raw"]);
                    bool auto=item.Value<float>("midpoint")==.25f;
                    Check(item.Value<string>("id"),"prelight",Draw(23),new Vector4(prelight[0],prelight[1],prelight[2],1));
                    Check(item.Value<string>("id"),"energy",Draw(26),new Vector4(first[3],first[3],first[3],1));
                    Check(item.Value<string>("id"),"firstMAD",Draw(auto?27:24),new Vector4(first[0],first[1],first[2],1));
                    Check(item.Value<string>("id"),"finalTint",Draw(auto?28:25),new Vector4(final[0],final[1],final[2],1));
                    report.cases++;
                }
                foreach(JObject item in ((JArray)prepare["cases"]).Where(x=>!energyControls&&x.Value<string>("branch")=="hair-npr").Take(3))
                {
                    ConfigureFamily(false);material.SetFloat("_NativeAlphaPremultiply",1);float[] rgb=item["prelight"].ToObject<float[]>();
                    input.SetPixel(0,0,new Color(rgb[0],rgb[1],rgb[2],.3125f));input.Apply(false,false);block.SetFloat("_EndfieldRimTintDebugStrength",item.Value<float>("strength"));
                    var proof=observed[item.Value<string>("id")];var first=ReadRaw(proof["observations"]["first"]["raw"]);var final=ReadRaw(proof["observations"]["final"]["raw"]);
                    Check(item.Value<string>("id"),"alpha-independent firstMAD",Draw(24),new Vector4(first[0],first[1],first[2],1));
                    Check(item.Value<string>("id"),"alpha-independent finalTint",Draw(25),new Vector4(final[0],final[1],final[2],1));
                    Check(item.Value<string>("id"),"separate alpha factor",Draw(29),new Vector4(.3125f,.3125f,1,1));report.alphaControls++;
                }
                if(energyControls)
                {
                    ConfigureFamily(true);material.SetFloat("_NativeAlphaPremultiply",0);material.SetFloat("_UsePackedMap",1);
                    Check("unqualified Packed Fur","source tint profile rejected",Draw(29),new Vector4(1,1,0,1));report.sourceScopeControls++;
                    ConfigureFamily(false);material.SetFloat("_UsePackedMap",0);material.SetFloat("_Surface",1);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    Check("unqualified HairT","opaque Hair tint profile rejected",Draw(29),new Vector4(1,1,0,1));report.sourceScopeControls++;
                }
                Need(report.cases==expectedCases&&report.draws==(energyControls?38:441)&&report.alphaControls==(energyControls?0:3),"Actual Forward inventory changed.");report.passed=true;

                void ConfigureFamily(bool fur)
                {
                    material.shaderKeywords=Array.Empty<string>();material.SetFloat("_MaterialType",fur?1:3);material.SetFloat("_Surface",fur?1:0);material.SetFloat("_UseCharacterFur",fur?1:0);
                    if(fur){material.EnableKeyword("_CHARACTER_FUR");material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");}
                }
                Vector4 Draw(int mode)
                {
                    material.SetFloat("_DebugMode",mode);command.Clear();command.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.identity);
                    command.SetGlobalVector("_WorldSpaceCameraPos",new Vector4(0,0,2,1));command.SetGlobalVector("_MainLightPosition",new Vector4(0,0,1,0));command.SetGlobalColor("_MainLightColor",Color.white);
                    command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,1,1));command.ClearRenderTarget(true,true,Color.magenta,1);command.DrawMesh(mesh,Matrix4x4.identity,material,0,pass,block);Graphics.ExecuteCommandBuffer(command);
                    foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);
                    var request=AsyncGPUReadback.Request(target,0);request.WaitForCompletion();Need(!request.hasError&&request.GetData<byte>().Length==16,"Actual Forward float readback failed.");var values=request.GetData<float>();report.draws++;return new Vector4(values[0],values[1],values[2],values[3]);
                }
                void Check(string id,string stage,Vector4 actual,Vector4 expected)
                {
                    var row=new Row{id=id,stage=stage,actual=actual,expected=expected,actualBits=Bits(actual),expectedBits=Bits(expected)};report.rows.Add(row);
                    Need(row.actualBits.SequenceEqual(row.expectedBits),"Actual Forward bit mismatch: "+id+" / "+stage+" actual="+string.Join(",",row.actualBits)+" expected="+string.Join(",",row.expectedBits));
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                command?.Release();if(target!=null){target.Release();Object.DestroyImmediate(target);}if(material!=null)Object.DestroyImmediate(material);if(mesh!=null)Object.DestroyImmediate(mesh);if(input!=null)Object.DestroyImmediate(input);if(white!=null)Object.DestroyImmediate(white);
                ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSrgb;RenderTexture.active=oldTarget;Shader.SetGlobalVector("_WorldSpaceCameraPos",oldCamera);Shader.SetGlobalVector("_MainLightPosition",oldMain);Shader.SetGlobalColor("_MainLightColor",oldColor);
                Directory.CreateDirectory(Root);File.WriteAllText(Root+(energyControls?"/actual-forward-energy-gpu.json":"/actual-forward-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()}));
            }
        }
        static float[] ReadRaw(JToken proof)
        {byte[] bytes=File.ReadAllBytes(proof.Value<string>("path"));Need(bytes.Length==16&&Hash(bytes)==proof.Value<string>("sha256"),"Original GPU raw bytes changed.");return Enumerable.Range(0,4).Select(x=>BitConverter.ToSingle(bytes,x*4)).ToArray();}
        static string[] Bits(Vector4 value)=>Enumerable.Range(0,4).Select(x=>unchecked((uint)BitConverter.SingleToInt32Bits(value[x])).ToString("x8")).ToArray();
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        sealed class FieldsOnlyResolver:DefaultContractResolver
        {protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}
