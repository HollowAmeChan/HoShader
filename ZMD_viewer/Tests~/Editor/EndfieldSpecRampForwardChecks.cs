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
    public static class EndfieldSpecRampForwardChecks
    {
        const string Root="TestResults/RossiSpecRamp";
        sealed class Row {public string id,stage;public Vector4 actual,expected;public string[] actualBits,expectedBits;public float error;}
        sealed class Report
        {
            public string schema="endfield-spec-ramp-iridescent-actual-forward-v1",error,prepareSHA256,nativeAuditSHA256,productionModuleSHA256;
            public string scope="Real Character ForwardLit/native-light caller, injected decoded RGBAFloat BaseMap/RS and raw MPB colors. Metal1/reflectivity0 transports each frozen F0 without an unrelated dielectric-lerp rounding step; original-token GPU supplies direct/environment expectations. Current captured profile provides valid native-light context but is not Rossi original full lighting. Four actual spatial RS controls and disabled-RS controls are separate from pure arithmetic. No source texture bytes, complete IBL composition, full PS or original-frame proof. No scene/assets saved.";
            public bool passed;public int cases,draws;public float maxError;public List<Row> rows=new List<Row>();
        }
        public static void RunProduction()
        {
            var report=new Report();Material material=null;Mesh mesh=null;Texture2D input=null,ramp=null;RenderTexture target=null;CommandBuffer command=null;
            bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSrgb=GL.sRGBWrite;var oldTarget=RenderTexture.active;
            var oldCamera=Shader.GetGlobalVector("_WorldSpaceCameraPos");var oldMain=Shader.GetGlobalVector("_MainLightPosition");var oldColor=Shader.GetGlobalColor("_MainLightColor");
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Require sole D3D11 Viewer.");
                string preparePath=Root+"/NativeOracle/prepare-report.json",auditPath=Root+"/NativeOracle/result-audit.json";
                var prepare=JObject.Parse(File.ReadAllText(preparePath));var audit=JObject.Parse(File.ReadAllText(auditPath));var core=JObject.Parse(File.ReadAllText(Root+"/production-gpu.json"));
                report.prepareSHA256=Hash(File.ReadAllBytes(preparePath));report.nativeAuditSHA256=Hash(File.ReadAllBytes(auditPath));
                Need(audit.Value<bool>("passed")&&audit.Value<bool>("complete")&&audit.Value<int>("completedJobCount")==192&&core.Value<bool>("passed"),"Complete original-token oracle and production-core checks first.");
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldSpecRamp.hlsl");Need(package!=null,"Production package missing.");
                report.productionModuleSHA256=Hash(File.ReadAllBytes(Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldSpecRamp.hlsl")));
                Need(core["productionModule"].Value<string>("sha256")==report.productionModuleSHA256,"Core comparison covers a different production module.");
                Need(((JArray)audit["hardwareAdapters"]).Count==1&&audit["hardwareAdapters"][0].Value<string>().Trim()==SystemInfo.graphicsDeviceName.Trim(),"Native oracle and Unity adapters differ.");
                var expected=((JArray)audit["rows"]).ToDictionary(x=>x.Value<string>("id"));
                var profile=AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>("Assets/EndfieldLocal/Ardelia/CapturedIllumination.asset");Need(profile!=null&&profile.characterParams.Length==17,"Native profile missing.");
                var shader=Shader.Find("HoShader/Endfield/URP/Character");Need(shader!=null&&shader.isSupported,"Production Character shader unavailable.");
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};Need(material.GetFloat("_SpecRampIridescentMode")==0,"Source mode must default0.");int pass=material.FindPass("ForwardLit");Need(pass>=0,"Forward pass missing.");
                foreach(var item in new Dictionary<string,float>{{"_MaterialType",1},{"_NativeIllumination",1},{"_UsePackedMap",0},{"_UseBumpMap",0},{"_UseDiffRamp",0},{"_UseSpecRamp",1},{"_SpecRampStrength",1},{"_ClothRsStrength",1},{"_Metallic",1},{"_Roughness",.5f},{"_Reflectivity",0},{"_SkinLutStrength",0},{"_AlphaClip",0},{"_ForwardAlphaClip",0},{"_Surface",0},{"_RenderStateMode",1},{"_Cull",0},{"_ZWrite",0},{"_ZTest",8},{"_SrcBlend",1},{"_DstBlend",0},{"_AlphaSrcBlend",1},{"_AlphaDstBlend",0},{"_BackFaceNormalFlip",1},{"_EnableCharacterVFX",0},{"_NativeAlphaPremultiply",0}})material.SetFloat(item.Key,item.Value);
                material.shaderKeywords=Array.Empty<string>();
                mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(3,-1,0),new Vector3(-1,3,0)};
                mesh.normals=new[]{Vector3.forward,Vector3.forward,Vector3.forward};mesh.tangents=new[]{new Vector4(1,0,0,1),new Vector4(1,0,0,1),new Vector4(1,0,0,1)};
                mesh.uv=new[]{Vector2.one*.5f,Vector2.one*.5f,Vector2.one*.5f};mesh.uv2=new[]{Vector2.zero,Vector2.zero,Vector2.zero};mesh.triangles=new[]{0,1,2};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*100);
                input=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};ramp=new Texture2D(8,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                material.SetTexture("_BaseMap",input);material.SetTexture("_SpecRampMap",ramp);
                var block=new MaterialPropertyBlock();block.SetVector("_BaseColor",Vector4.one);
                for(int i=0;i<17;i++)block.SetVector("_EndfieldCharacterParams"+i,profile.characterParams[i]);
                block.SetVector("_EndfieldIlluminationState",new Vector4(1,2,1,0));block.SetVector("_EndfieldIlluminationPaletteOrigin",Vector4.zero);
                block.SetVector("_EndfieldSceneDirectionalDirection",profile.directionalDirection);block.SetVector("_EndfieldSceneDirectionalColor",profile.directionalColor);
                block.SetVector("_EndfieldSceneDirectionalCustomData1",profile.directionalCustomData1);block.SetVector("_EndfieldSceneDirectionalCustomData2",profile.directionalCustomData2);
                block.SetVector("_EndfieldSceneEnvironment0",profile.environmentGlobalParams0);block.SetVector("_EndfieldSceneExposure",profile.exposureWithMiscParams);
                block.SetFloat("_EndfieldSceneDirectionalShadowStrength",profile.directionalShadowStrength);block.SetVector("_EndfieldSceneAutoIVMain",profile.autoIVMain);block.SetVector("_EndfieldSceneAutoIVSkin",profile.autoIVSkin);
                block.SetVector("_EndfieldPunctualState",Vector4.zero);block.SetFloat("_EndfieldCharacterCubemapValid",0);
                target=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){antiAliasing=1};Need(target.Create(),"Float target failed.");command=new CommandBuffer();ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;
                var cases=(JArray)prepare["cases"];
                foreach(var item in cases)
                {
                    Set(item,false);var proof=expected[item.Value<string>("id")];
                    Check(item.Value<string>("id"),"environment F0",Draw(30),Read(proof["observations"]["environment-f0"]["raw"]),0);
                    Check(item.Value<string>("id"),"direct shared F0",Draw(32),Read(proof["observations"]["direct-f0"]["raw"]),0);report.cases++;
                }
                foreach(var item in cases.Where(x=>x.Value<float>("mode")==1).Take(4))
                {
                    Set(item,true);var proof=expected[item.Value<string>("id")];
                    Check(item.Value<string>("id"),"spatial RS at source view U",Draw(30),Read(proof["observations"]["environment-f0"]["raw"]),2e-6f);
                    // The actual Unity normal/view/NDF producers are not the
                    // injected oracle cutpoints. Prove the spatial query lands
                    // in the last texel's Clamp region; do not assume U==1.
                    var uv=Draw(31);
                    Need(float.IsFinite(uv.x)&&uv.x>=.9375f&&uv.y==0&&uv.z==0&&uv.w==1,"Actual RS query did not reach the terminal texel Clamp region.");
                    report.rows.Add(new Row{id=item.Value<string>("id"),stage="spatial UV: U>=.9375 terminal texel Clamp region; V0",actual=uv,expected=new Vector4(.9375f,0,0,1)});
                    material.SetFloat("_UseSpecRamp",0);Check(item.Value<string>("id"),"disabled RS keeps base F0",Draw(30),Vector(item["f0"]),0);material.SetFloat("_UseSpecRamp",1);
                }
                Need(report.cases==64&&report.draws==140,"Actual Forward inventory changed.");report.passed=true;

                void Set(JToken item,bool spatial)
                {
                    var f0=Vector(item["f0"]);var rs=Vector(item["sampledRS"]);input.SetPixel(0,0,new Color(f0.x,f0.y,f0.z,1));input.Apply();
                    ramp.SetPixels(Enumerable.Range(0,8).Select(i=>spatial&&i<7?new Color(.1f,.2f,.3f,1):new Color(rs.x,rs.y,rs.z,1)).ToArray());ramp.Apply();
                    material.SetFloat("_SpecRampIridescentMode",item.Value<float>("mode"));
                }
                Vector4 Draw(int mode)
                {
                    material.SetFloat("_DebugMode",mode);command.Clear();command.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.identity);
                    command.SetGlobalVector("_WorldSpaceCameraPos",new Vector4(0,0,2,1));command.SetGlobalVector("_MainLightPosition",new Vector4(0,0,1,0));command.SetGlobalColor("_MainLightColor",Color.white);
                    command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,1,1));command.ClearRenderTarget(true,true,Color.magenta,1);command.DrawMesh(mesh,Matrix4x4.identity,material,0,pass,block);Graphics.ExecuteCommandBuffer(command);
                    foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);
                    var request=AsyncGPUReadback.Request(target,0);request.WaitForCompletion();Need(!request.hasError&&request.GetData<byte>().Length==16,"Forward readback failed.");var p=request.GetData<float>();report.draws++;return new Vector4(p[0],p[1],p[2],p[3]);
                }
                void Check(string id,string stage,Vector4 actual,Vector4 wanted,float tolerance)
                {
                    var row=new Row{id=id,stage=stage,actual=actual,expected=wanted,actualBits=Bits(actual),expectedBits=Bits(wanted)};
                    for(int k=0;k<4;k++){Need(float.IsFinite(actual[k]),"Nonfinite Forward output.");row.error=Mathf.Max(row.error,Mathf.Abs(actual[k]-wanted[k]));}
                    report.maxError=Mathf.Max(report.maxError,row.error);report.rows.Add(row);
                    Need(tolerance==0?row.actualBits.SequenceEqual(row.expectedBits):row.error<=tolerance,"Forward mismatch "+id+" / "+stage+" error="+row.error);
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                command?.Release();if(target!=null){target.Release();Object.DestroyImmediate(target);}if(material!=null)Object.DestroyImmediate(material);if(mesh!=null)Object.DestroyImmediate(mesh);if(input!=null)Object.DestroyImmediate(input);if(ramp!=null)Object.DestroyImmediate(ramp);
                ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSrgb;RenderTexture.active=oldTarget;Shader.SetGlobalVector("_WorldSpaceCameraPos",oldCamera);Shader.SetGlobalVector("_MainLightPosition",oldMain);Shader.SetGlobalColor("_MainLightColor",oldColor);
                Directory.CreateDirectory(Root);File.WriteAllText(Root+"/actual-forward-gpu.json",JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()}));
            }
        }
        static Vector4 Vector(JToken input){var a=input.ToObject<float[]>();return new Vector4(a[0],a[1],a[2],1);}
        static Vector4 Read(JToken proof){byte[] b=File.ReadAllBytes(proof.Value<string>("path"));Need(b.Length==16&&Hash(b)==proof.Value<string>("sha256"),"Frozen GPU data changed.");return new Vector4(BitConverter.ToSingle(b,0),BitConverter.ToSingle(b,4),BitConverter.ToSingle(b,8),BitConverter.ToSingle(b,12));}
        static string[] Bits(Vector4 value)=>Enumerable.Range(0,4).Select(x=>unchecked((uint)BitConverter.SingleToInt32Bits(value[x])).ToString("x8")).ToArray();
        static string Hash(byte[] b){using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
        sealed class FieldsOnlyResolver:DefaultContractResolver{protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}
