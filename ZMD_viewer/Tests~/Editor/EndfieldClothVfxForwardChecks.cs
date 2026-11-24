using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using HoShader.ZMDURP;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldClothVfxForwardChecks
    {
        [Serializable] sealed class Fixture
        {
            public int captureIndex,variation;
            public float[] cb22,cb23,cb24,cb25,cb26,cb27,cb28,cb29,cb30,cb31;
            public float[] baseUV,uv1,mainRGBA,blendRGBA;public float time;
        }
        [Serializable] sealed class Document{public string schema,sourcePS_SHA256;public bool passed;public Fixture[] fixtures;}
        [Serializable] sealed class Row{public int fixture,capture,variation,control;public float error;public Vector4 actual,expected;public bool passed;}
        [Serializable] sealed class PremultiplyRow
        {
            public float flag,finalAlpha,sourcePremultiply,error;
            public Vector4 withoutVfx,withVfx,expectedWithoutVfx,expectedWithVfx,actualDelta,expectedDelta,referenceAdditive,sourcePriorRgb;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public bool passed,shaderErrorsCheckedAfterEveryDraw=true;public string graphicsApi,fixtureSHA256;public int draws;public float maxError;
            public string scope="Actual Character ForwardLit Fur+VFX with source color vectors injected by MPB, synthetic constant/spatial RGBAFloat maps and actor/camera time API. Independent source-fixture parameter/UV/time packing feeds direct GPU reference sampling; shared pure color/UV core has separate original-instruction fixture proof. Bias2/Flip1 selects Fresnel1; nontrivial Fresnel remains in function checks. Not importer color transport, real captured BC7, source shader-stage or final-frame parity.";
            public List<Row> rows=new List<Row>();
            public int premultiplyDraws;public float maxPremultiplyError;
            public string premultiplyScope="Three additional synthetic actual ForwardLit VFX on/off controls with native illumination enabled, nonzero ordinary-emission prior RGB, final alpha 3/16 and AlphaPremultiply 0/.7/1. Reference shader directly samples the independently packed Main/Blend inputs through the separately source-verified pure core; expected composition follows original PS 1276/1277/1440. Checks full on/off values and their difference. No captured full-shader or final-frame parity claim.";
            public List<PremultiplyRow> premultiplyRows=new List<PremultiplyRow>();
        }
        public static void RunBatch(){try{EndfieldClothVfxChecks.Run();Run();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use original Viewer D3D11.");
            const string path="TestResults/ArdeliaFurSource/fur-vfx-fixtures.json";var data=JsonUtility.FromJson<Document>(File.ReadAllText(path));
            Need(data.passed&&data.schema=="endfield-fur-vfx-source-v1"&&data.fixtures?.Length==36
                &&data.sourcePS_SHA256=="871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9","Original VFX fixtures missing.");
            var shader=Shader.Find("HoShader/Endfield/URP/Character");var referenceShader=Shader.Find("Hidden/HoShader/Endfield/Tests/ClothVfx");
            Need(shader!=null&&shader.isSupported&&referenceShader!=null&&referenceShader.isSupported,"Stage Character and source-reference shaders.");
            var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};var reference=new Material(referenceShader){hideFlags=HideFlags.HideAndDontSave};
            var mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(3,-1,0),new Vector3(-1,3,0)};
            mesh.normals=new[]{Vector3.forward,Vector3.forward,Vector3.forward};mesh.tangents=new[]{new Vector4(1,0,0,1),new Vector4(1,0,0,1),new Vector4(1,0,0,1)};
            mesh.triangles=new[]{0,1,2};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*100);
            var white=Tex(1,1);white.SetPixel(0,0,Color.white);white.Apply(false,false);
            var main=Tex(1,1);var blend=Tex(1,1);var spatialMain=Tex(2,2);var spatialBlend=Tex(2,2);
            spatialMain.SetPixels(new[]{new Color(.1f,.3f,.6f,.8f),new Color(.8f,.2f,.1f,.4f),new Color(.5f,.7f,.2f,.6f),new Color(.9f,.4f,.7f,.9f)});spatialMain.Apply(false,false);
            spatialBlend.SetPixels(new[]{new Color(.1f,.2f,.4f,.5f),new Color(.8f,.5f,.7f,.8f),new Color(.3f,.7f,.2f,.1f),new Color(.95f,.3f,.5f,.7f)});spatialBlend.Apply(false,false);
            var target=new RenderTexture(16,16,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);var cpu=Tex(16,16);
            var command=new CommandBuffer{name="Actual Fur VFX source slot and time transport"};var properties=new MaterialPropertyBlock();
            var oldVectors=new Dictionary<string,Vector4>();var oldFloats=new Dictionary<string,float>();var report=new Report{graphicsApi=SystemInfo.graphicsDeviceType.ToString(),fixtureSHA256=Hash(path)};
            var oldTarget=RenderTexture.active;bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSrgb=GL.sRGBWrite;
            Matrix4x4 oldView=Shader.GetGlobalMatrix("unity_MatrixV"),oldProjection=Shader.GetGlobalMatrix("glstate_matrix_projection");
            try
            {
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;target.Create();
                foreach(string name in new[]{"_NativeIllumination","_AlphaClip","_ForwardAlphaClip","_FurLengthIntensity","_FurNoise","_FurFlowBaseStrength","_FurTTIntensity","_FurSharpen","_FurColorEnable","_FurDyeEnable","_UseBumpMap","_BumpScale","_UsePackedMap","_UseDiffRamp","_UseSpecRamp","_ReceiveShadows","_ExternalSelfShadow","_ExternalScreenRim","_ExternalHairShadow","_ExternalGI","_DirectIntensity","_IndirectIntensity","_SpecularStrength","_Metallic","_ZWrite","_DebugMode","_NativeAlphaPremultiply"})material.SetFloat(name,0);
                Set("_MaterialType",1);Set("_UseCharacterFur",1);Set("_EnableCharacterVFX",1);Set("_Surface",1);Set("_NormalEncoding",1);Set("_FurAO",1);Set("_FurEdgeFade",-2);Set("_FurCutoffStart",0);Set("_FurCutoffEnd",0);Set("_BackFaceNormalFlip",1);Set("_Roughness",1);Set("_Cull",0);Set("_ZTest",8);Set("_SrcBlend",1);Set("_DstBlend",0);Set("_AlphaSrcBlend",1);Set("_AlphaDstBlend",0);
                material.SetTexture("_BaseMap",white);material.SetTexture("_FurMap",white);material.SetTexture("_FurDirMap",white);
                material.SetColor("_EmissionColor",Color.clear);material.SetVector("_BaseMap_ST",new Vector4(1,1,0,0));material.SetVector("_FurMap_ST",new Vector4(1,1,0,0));
                material.EnableKeyword("_CHARACTER_FUR");material.EnableKeyword("_CHARACTER_VFX_SPECIAL");material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                Global("_WorldSpaceCameraPos",new Vector4(0,0,2,1));Global("_MainLightPosition",new Vector4(0,0,1,0));Global("_MainLightColor",Vector4.zero);
                Global("_EndfieldNativeVfxTime",Vector4.zero);Global("_EndfieldIlluminationState",Vector4.zero);
                int pass=material.FindPass("ForwardLit");Need(pass>=0,"ForwardLit missing.");ShaderUtil.CompilePass(material,pass,true);ShaderUtil.CompilePass(reference,0,true);
                for(int index=0;index<data.fixtures.Length;index++)
                {
                    var f=data.fixtures[index];if(f.variation==3)continue;
                    Need(f.cb22[0]==2&&f.cb22[3]==1,"Actual Forward controls require original Fresnel1 branch.");
                    mesh.uv=new[]{UV(f.baseUV),UV(f.baseUV),UV(f.baseUV)};mesh.uv2=new[]{UV(f.uv1),UV(f.uv1),UV(f.uv1)};
                    main.SetPixel(0,0,V(f.mainRGBA));main.Apply(false,false);blend.SetPixel(0,0,V(f.blendRGBA));blend.Apply(false,false);
                    float[][] cb={f.cb22,f.cb23,f.cb24,f.cb25,f.cb26,f.cb27,f.cb28,f.cb29,f.cb30,f.cb31};for(int row=0;row<cb.Length;row++)reference.SetVector("_ProbeCB"+(22+row),V(cb[row]));
                    reference.SetVector("_ProbeUV",new Vector4(f.baseUV[0],f.baseUV[1],f.uv1[0],f.uv1[1]));reference.SetFloat("_ProbeTime",f.time);reference.SetFloat("_ProbeMode",5);
                    Set("_VFXFresnelBias",f.cb22[0]);Set("_VFXFresnelAffectOpacity",f.cb22[1]);Set("_VFXFresnelPower",f.cb22[2]);Set("_VFXFresnelFlip",f.cb22[3]);
                    Set("_UseVFXMainTexAsAlpha",f.cb23[0]);Set("_VFXMainUVSet",f.cb23[1]);Set("_VFXColorIntensity",f.cb23[2]);Set("_VFXColorAlpha",f.cb23[3]);
                    Set("_UseBlendUVSet",f.cb24[0]);Set("_VFXBlendUVSet",f.cb24[1]);Set("_VFXAlphaAffectTotalMat",f.cb24[2]);
                    Set("_VFXFresnelUseNormalMap",f.cb25[0]);Set("_SpecialDissolveScheduleOffset",f.cb25[1]);Set("_VFXSpecialBlendTexRForDisturb",f.cb25[2]);
                    material.SetVector("_VFXSpecialParam",V(f.cb26));
                    for(int control=0;control<3;control++)
                    {
                        Texture2D mainMap=control==0?main:spatialMain,blendMap=control==0?blend:spatialBlend;
                        material.SetTexture("_VFXSpecialMainTex",mainMap);material.SetTexture("_VFXSpecialBlendTex",blendMap);material.SetVector("_VFXSpecialMainTex_ST",V(f.cb30));material.SetVector("_VFXSpecialBlendTex_ST",V(f.cb31));
                        reference.SetTexture("_ProbeMainTex",mainMap);reference.SetTexture("_ProbeBlendTex",blendMap);
                        properties.Clear();properties.SetVector("_BaseColor",Vector4.one);properties.SetVector("_EmissionColor",Vector4.zero);properties.SetVector("_VFXBlendTint",V(f.cb27));properties.SetVector("_VFXFresnelColor",V(f.cb28));properties.SetVector("_VFXColor",V(f.cb29));
                        if(control==2)EndfieldExternalInputs.ClearNativeVfxTime(properties);else EndfieldExternalInputs.BindNativeVfxTime(properties,f.time);
                        Vector4 expected=Draw(true);Vector4 actual=Draw(false);float error=Error(actual,expected);
                        report.rows.Add(new Row{fixture=index,capture=f.captureIndex,variation=f.variation,control=control,actual=actual,expected=expected,error=error,passed=error<2e-5f});report.maxError=Mathf.Max(report.maxError,error);report.draws++;
                        Vector4 Draw(bool referenceDraw)
                        {
                            command.Clear();command.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.identity);foreach(var name in oldVectors.Keys)command.SetGlobalVector(name,Shader.GetGlobalVector(name));
                            EndfieldExternalInputs.BindNativeVfxTime(command,control==2?f.time:999);
                            command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,16,16));command.ClearRenderTarget(true,true,Color.clear,1);
                            if(referenceDraw)command.DrawProcedural(Matrix4x4.identity,reference,0,MeshTopology.Triangles,3,1);else command.DrawMesh(mesh,Matrix4x4.identity,material,0,pass,properties);
                            Graphics.ExecuteCommandBuffer(command);foreach(var active in new[]{shader,referenceShader})foreach(var m in ShaderUtil.GetShaderMessages(active))Need(m.severity.ToString()!="Error",m.message);
                            RenderTexture.active=target;cpu.ReadPixels(new Rect(0,0,16,16),0,0);cpu.Apply(false,false);Color value=cpu.GetPixel(8,8);for(int c=0;c<4;c++)Need(float.IsFinite(value[c]),"Nonfinite Forward VFX.");return value;
                        }
                    }
                }
                // Synthetic native-entry controls isolate the final source VFX
                // MAD from the lighting model. Keep the existing 90 controls above.
                Set("_NativeIllumination",1);Set("_EmissionStrength",1);Set("_VFXAlphaAffectTotalMat",1);
                for(int i=0;i<17;i++)Global("_EndfieldCharacterParams"+i,Vector4.zero);
                Global("_EndfieldCharacterParams1",new Vector4(0,0,0,1));
                Global("_EndfieldCharacterParams11",new Vector4(0,0,1,0));
                Global("_EndfieldCharacterParams12",new Vector4(1,0,0,0));
                Global("_EndfieldIlluminationState",new Vector4(1,2,0,0));
                Global("_EndfieldSceneDirectionalDirection",new Vector4(0,0,-1,0));
                Global("_EndfieldSceneDirectionalColor",Vector4.zero);Global("_EndfieldSceneDirectionalCustomData1",Vector4.zero);Global("_EndfieldSceneDirectionalCustomData2",Vector4.zero);
                Global("_EndfieldSceneEnvironment0",Vector4.one);Global("_EndfieldSceneExposure",Vector4.one);Global("_EndfieldSceneAutoIVMain",Vector4.zero);
                Global("_EndfieldExternalFlags",Vector4.zero);Global("_EndfieldPunctualState",Vector4.zero);Global("_EndfieldPunctualResources",Vector4.zero);Global("_EndfieldForcedSceneShadow",Vector4.zero);
                Global("_AdditionalLightsCount",Vector4.zero);Global("_EndfieldNativeSurfaceSampling",new Vector4(1,0,0,0));Global("_EndfieldNativeMipBias",Vector4.zero);Global("_GlobalMipBias",Vector4.zero);
                foreach(string name in new[]{"_EndfieldSceneDirectionalShadowStrength","_EndfieldFurRoleShadowValid","_EndfieldIlluminationScreenMaskValid","_EndfieldHairTShadowInputsValid","_EndfieldSecondaryCharacterShadowValid","_EndfieldCharacterCubemapValid"})GlobalFloat(name,0);
                var premulUv=new Vector2(.23f,.71f);var premulUv1=new Vector2(.37f,.83f);
                mesh.uv=new[]{premulUv,premulUv,premulUv};mesh.uv2=new[]{premulUv1,premulUv1,premulUv1};
                main.SetPixel(0,0,new Color(.25f,.5f,.75f,.5f));main.Apply(false,false);blend.SetPixel(0,0,new Color(.75f,.25f,.5f,.25f));blend.Apply(false,false);
                material.SetTexture("_EmissionMap",white);material.SetTexture("_VFXSpecialMainTex",main);material.SetTexture("_VFXSpecialBlendTex",blend);
                var unitST=new Vector4(1,1,0,0);material.SetVector("_VFXSpecialMainTex_ST",unitST);material.SetVector("_VFXSpecialBlendTex_ST",unitST);
                Set("_VFXFresnelBias",2);Set("_VFXFresnelAffectOpacity",1);Set("_VFXFresnelPower",1);Set("_VFXFresnelFlip",1);
                Set("_UseVFXMainTexAsAlpha",0);Set("_VFXMainUVSet",0);Set("_VFXColorIntensity",2);Set("_VFXColorAlpha",.5f);
                Set("_UseBlendUVSet",0);Set("_VFXBlendUVSet",0);Set("_VFXFresnelUseNormalMap",0);Set("_SpecialDissolveScheduleOffset",.5f);Set("_VFXSpecialBlendTexRForDisturb",0);
                material.SetVector("_VFXSpecialParam",Vector4.zero);
                var prior=new Vector4(.125f,.25f,.375f,0);var blendTint=new Vector4(1.5f,.75f,.25f,.5f);var fresnelColor=new Vector4(.2f,.4f,.6f,0);var vfxColor=new Vector4(1,.5f,.25f,1);
                properties.Clear();properties.SetVector("_BaseColor",Vector4.one);properties.SetVector("_EmissionColor",prior);
                properties.SetVector("_VFXBlendTint",blendTint);properties.SetVector("_VFXFresnelColor",fresnelColor);properties.SetVector("_VFXColor",vfxColor);EndfieldExternalInputs.BindNativeVfxTime(properties,0);
                Vector4[] premulCB={new Vector4(2,1,1,1),new Vector4(0,0,2,.5f),new Vector4(0,0,1,0),new Vector4(0,.5f,0,0),Vector4.zero,blendTint,fresnelColor,vfxColor,unitST,unitST};
                for(int row=0;row<premulCB.Length;row++)reference.SetVector("_ProbeCB"+(22+row),premulCB[row]);
                reference.SetVector("_ProbeUV",new Vector4(premulUv.x,premulUv.y,premulUv1.x,premulUv1.y));reference.SetFloat("_ProbeTime",0);reference.SetFloat("_ProbeMode",5);
                reference.SetTexture("_ProbeMainTex",main);reference.SetTexture("_ProbeBlendTex",blend);
                Vector4 additive=DrawPremultiply(true);
                Need(Mathf.Abs(additive.w-3f/16)<2e-5f&&additive.x>.05f&&additive.y>.05f&&additive.z>.05f,"Synthetic VFX must have nontrivial RGB and source raw coverage 3/16.");
                foreach(float flag in new[]{0f,.7f,1f})
                {
                    Set("_NativeAlphaPremultiply",flag);
                    material.DisableKeyword("_CHARACTER_VFX_SPECIAL");Vector4 withoutVfx=DrawPremultiply(false);
                    material.EnableKeyword("_CHARACTER_VFX_SPECIAL");Vector4 withVfx=DrawPremultiply(false);
                    // PS 1276: 1-flag; PS 1277: mad(finalAlpha,flag,1-flag).
                    // PS 1440: mad(additiveRGB,sourcePremultiply,priorRGB).
                    // Ordinary emission supplies priorRGB=emission*the same
                    // factor; keyword-off alpha is 1 and keyword-on alpha is 3/16.
                    float alpha=3f/16,premultiply=alpha*flag+(1-flag);
                    var expectedWithout=new Vector4(prior.x,prior.y,prior.z,1);
                    var sourcePrior=new Vector4(prior.x*premultiply,prior.y*premultiply,prior.z*premultiply,0);
                    var expectedWith=new Vector4(additive.x*premultiply+sourcePrior.x,additive.y*premultiply+sourcePrior.y,additive.z*premultiply+sourcePrior.z,alpha);
                    Vector4 actualDelta=withVfx-withoutVfx,expectedDelta=expectedWith-expectedWithout;
                    float error=Mathf.Max(Error(withoutVfx,expectedWithout),Error(withVfx,expectedWith),Error(actualDelta,expectedDelta));
                    report.premultiplyRows.Add(new PremultiplyRow{flag=flag,finalAlpha=alpha,sourcePremultiply=premultiply,withoutVfx=withoutVfx,withVfx=withVfx,expectedWithoutVfx=expectedWithout,expectedWithVfx=expectedWith,actualDelta=actualDelta,expectedDelta=expectedDelta,referenceAdditive=additive,sourcePriorRgb=sourcePrior,error=error,passed=error<2e-5f});
                    report.maxPremultiplyError=Mathf.Max(report.maxPremultiplyError,error);
                }
                report.passed=report.draws==90&&report.rows.TrueForAll(x=>x.passed)&&report.premultiplyDraws==7&&report.premultiplyRows.Count==3&&report.premultiplyRows.TrueForAll(x=>x.passed);
                File.WriteAllText("TestResults/ArdeliaFurSource/cloth-vfx-forward-gpu.json",JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_CLOTH_VFX_FORWARD passed={report.passed} draws={report.draws} maxError={report.maxError:R} premultiplyDraws={report.premultiplyDraws} premultiplyError={report.maxPremultiplyError:R}");Need(report.passed,"Actual Forward VFX transport or native premultiply differs from independent packing/sampling and source composition.");
                Vector4 DrawPremultiply(bool referenceDraw)
                {
                    command.Clear();command.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.identity);
                    foreach(var name in oldVectors.Keys)command.SetGlobalVector(name,Shader.GetGlobalVector(name));
                    foreach(var name in oldFloats.Keys)command.SetGlobalFloat(name,Shader.GetGlobalFloat(name));
                    EndfieldExternalInputs.BindNativeVfxTime(command,0);command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,16,16));command.ClearRenderTarget(true,true,Color.clear,1);
                    if(referenceDraw)command.DrawProcedural(Matrix4x4.identity,reference,0,MeshTopology.Triangles,3,1);else command.DrawMesh(mesh,Matrix4x4.identity,material,0,pass,properties);
                    Graphics.ExecuteCommandBuffer(command);foreach(var active in new[]{shader,referenceShader})foreach(var m in ShaderUtil.GetShaderMessages(active))Need(m.severity.ToString()!="Error",m.message);
                    RenderTexture.active=target;cpu.ReadPixels(new Rect(0,0,16,16),0,0);cpu.Apply(false,false);Color value=cpu.GetPixel(8,8);
                    for(int c=0;c<4;c++)Need(float.IsFinite(value[c]),"Nonfinite native Forward VFX premultiply.");report.premultiplyDraws++;return value;
                }
            }
            finally
            {
                command.Clear();command.SetViewProjectionMatrices(oldView,oldProjection);Graphics.ExecuteCommandBuffer(command);foreach(var pair in oldVectors)Shader.SetGlobalVector(pair.Key,pair.Value);foreach(var pair in oldFloats)Shader.SetGlobalFloat(pair.Key,pair.Value);
                RenderTexture.active=oldTarget;ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSrgb;command.Release();target.Release();
                foreach(var obj in new Object[]{material,reference,mesh,white,main,blend,spatialMain,spatialBlend,target,cpu})Object.DestroyImmediate(obj);
            }
            void Set(string n,float v)=>material.SetFloat(n,v);
            void Global(string n,Vector4 v){if(!oldVectors.ContainsKey(n))oldVectors[n]=Shader.GetGlobalVector(n);Shader.SetGlobalVector(n,v);}
            void GlobalFloat(string n,float v){if(!oldFloats.ContainsKey(n))oldFloats[n]=Shader.GetGlobalFloat(n);Shader.SetGlobalFloat(n,v);}
        }
        static Texture2D Tex(int w,int h)=>new Texture2D(w,h,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        static Vector2 UV(float[] v)=>new Vector2(v[0],v[1]);
        static Color V(float[] v)=>new Color(v[0],v[1],v.Length>2?v[2]:0,v.Length>3?v[3]:0);
        static float Error(Vector4 a,Vector4 b)=>Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y),Mathf.Abs(a.z-b.z),Mathf.Abs(a.w-b.w));
        static string Hash(string p){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();}
        static void Need(bool okay,string why){if(!okay)throw new InvalidDataException(why);}
    }
}
