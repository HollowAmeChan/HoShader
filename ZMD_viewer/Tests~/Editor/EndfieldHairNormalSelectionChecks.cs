using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Importer/resource selection integration, not a repeat of the HN arithmetic oracle.</summary>
    public static class EndfieldHairNormalSelectionChecks
    {
        const string MaterialPath="Assets/EndfieldLocal/Ardelia/material_properties.json";
        const string TextureRoot="Assets/EndfieldLocal/Ardelia/SourceTextures/";
        const string Ordinary="T_actor_ardelia_hair_01_N",Split="T_actor_ardelia_hair_01_HN";
        const int Size=16;
        const float NormalTolerance=2e-4f,SampleTolerance=1e-7f;
        [Serializable] sealed class SourceProof{public string path,sha256;}
        [Serializable] sealed class SourceProgram{public string material,sourceSlot,sourceTexture;public bool independentBumpOrSplitSTConsumed;public SourceProof pixel,vertex;}
        [Serializable] sealed class SourceBinding{public string material,sourceSlot,sourceTexture;public float globalMipBias,bumpScale,specScale,backFaceNormalFlip;public float[] baseST;public int sourceFirstMip;}
        [Serializable] sealed class SourceAudit{public string schema;public bool passed;public SourceProgram[] programs;public SourceBinding[] captureBindings;}
        [Serializable] sealed class Row
        {
            public string name,sourceMaterial,sourceSlot,expectedTexture,actualTexture,assetPath;
            public bool reversedSlots,keywordScalarConflict,policyOnlyNoMap,passed;
            public float useBump,useSpec,bumpScale,specScale,sampleMaxError,normalMaxError,ownSTMaxError;
            public Vector4 sourceBaseST;
            public int checkedPixels,draws;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-hair-normal-selection-gpu-v1",graphicsApi,colorSpace,sourceMaterialSHA256,sourceAuditSHA256;
            public bool passed,realApplyMaterialInvoked,sourceTextureAssetsLoaded,productionHairSetupCalled;
            public int cases,draws,checkedPixels;
            public float maxSampleError,maxNormalError;
            public string scope="Fresh transient Materials through the real private ApplyMaterial with original Ardelia source records and original Texture2D assets. Ordinary BC5 N versus split BC7 HN identity, full-slot reversal, keyword-authoritative scalar conflicts and ordinary no-map importer policy. Production EndfieldNativeHairSetup cutpoint consumes actual selected textures with captured bias -1 and source BaseMapST; independent explicit texture/bias sample supplies decoded RGBA for a small scalar reference. Two fixed raw TBN/front-back frames, and deliberately dirty independent BumpMap_ST. This is not a complete Character Forward draw, original shader GPU-stage parity, captured-pixel comparison, all shader variants, saved-prefab publication or a new proof of a captured no-map Hair02 variant.";
            public List<Row> rows=new List<Row>();
        }

        public static void RunBatch(){try{Run();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&QualitySettings.activeColorSpace==ColorSpace.Linear,"Run in the original linear D3D11 Viewer.");
            Need(Path.GetFullPath(Application.dataPath).TrimEnd('/','\\').Equals(Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject/Assets").TrimEnd('/','\\'),StringComparison.OrdinalIgnoreCase),"Use the sole original Viewer project.");
            string auditPath="TestResults/ArdeliaFurSource/hair-normal-variant-source-audit.json";
            Need(File.Exists(auditPath),"Reproducible source Hair normal audit is required.");
            // The source audit is independently generated from captured program,
            // bindings and materials; retain its exact input identity in results.
            var audit=JsonUtility.FromJson<SourceAudit>(File.ReadAllText(auditPath));
            Need(audit!=null&&audit.passed&&audit.schema=="endfield-hair-normal-variant-source-v1"&&audit.programs?.Length==3&&audit.captureBindings?.Length==9,"Unexpected or failed source Hair normal audit.");
            foreach(var program in audit.programs)
            {
                bool splitSource=program.material!="M_actor_ardelia_hair_02";
                Need(program.sourceSlot==(splitSource?"_SplitNormalMap":"_BumpMap")&&program.sourceTexture==(splitSource?Split:Ordinary)&&!program.independentBumpOrSplitSTConsumed,"Source-selected normal slot/UV contract changed.");
                Need(Hash(program.pixel.path)==program.pixel.sha256&&Hash(program.vertex.path)==program.vertex.sha256,"Original selected program hash changed.");
            }
            foreach(var binding in audit.captureBindings)
                Need(binding.globalMipBias==-1&&binding.bumpScale==1&&binding.backFaceNormalFlip==0&&binding.sourceFirstMip==0&&binding.baseST?.Length==4&&binding.baseST[0]==1&&binding.baseST[1]==1&&binding.baseST[2]==0&&binding.baseST[3]==0,"Captured input fixture contract changed.");
            Type importer=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("HoShader.ZMD.Viewer.Editor.EndfieldFormalActorImporter")).FirstOrDefault(t=>t!=null);
            Need(importer!=null,"Formal importer unavailable.");
            const BindingFlags nested=BindingFlags.NonPublic|BindingFlags.Public;
            Type documentType=importer.GetNestedType("MaterialDocument",nested),recordType=importer.GetNestedType("MaterialRecord",nested),reportType=importer.GetNestedType("Report",nested);
            object document=JsonUtility.FromJson(File.ReadAllText(MaterialPath),documentType);
            var records=(Array)documentType.GetField("materials").GetValue(document);
            var sourceByName=new Dictionary<string,object>(StringComparer.Ordinal);
            foreach(object record in records)sourceByName[(string)recordType.GetField("name").GetValue(record)]=record;
            var textures=new Dictionary<string,Texture2D>(StringComparer.Ordinal);
            foreach(string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{TextureRoot.TrimEnd('/')}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(texture==null)continue;
                // Raw BC payload assets take precedence over PNG convenience copies.
                if(!textures.ContainsKey(texture.name)||path.EndsWith(".asset",StringComparison.OrdinalIgnoreCase))textures[texture.name]=texture;
            }
            textures.TryGetValue(Ordinary,out var ordinary);textures.TryGetValue(Split,out var split);
            Need(ordinary!=null&&split!=null,"Both original normal assets are required.");
            Need(AssetDatabase.GetAssetPath(ordinary).EndsWith(".asset")&&AssetDatabase.GetAssetPath(split).EndsWith(".asset"),"Use preserved original BC assets, not PNG copies.");
            Need(ordinary.format==TextureFormat.BC5&&split.format==TextureFormat.BC7
                &&!GraphicsFormatUtility.IsSRGBFormat(ordinary.graphicsFormat)&&!GraphicsFormatUtility.IsSRGBFormat(split.graphicsFormat),
                "Expected original BC5 N / BC7 HN Linear formats: "+ordinary.graphicsFormat+" / "+split.graphicsFormat);
            Need(ordinary.width==2048&&ordinary.height==2048&&ordinary.mipmapCount==12&&split.width==2048&&split.height==2048&&split.mipmapCount==12,"Original resident normal mip chains differ from source audit.");
            Need(ordinary.isReadable&&split.isReadable&&HashBytes(ordinary.GetRawTextureData())=="21d674e3b738950d49b327f98863cb402be72801fa0af225fb70f0f208ae4f1e"&&HashBytes(split.GetRawTextureData())=="28e930df8f69f23655c922309e47a4b9107b31af923ae0a5a6211c5f90c9f849","Loaded original texture payload hashes differ from source audit.");
            var instance=Activator.CreateInstance(importer,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{"Ardelia","Ardelia","chr_0025_ardelia",-9154211406247000246L,18,1.7f,"SourceTextures",false,null,null},null);
            var apply=importer.GetMethod("ApplyMaterial",BindingFlags.Instance|BindingFlags.NonPublic);Need(apply!=null,"Real ApplyMaterial missing.");
            Shader character=Shader.Find("HoShader/Endfield/URP/Character"),probeShader=Shader.Find("Hidden/HoShader/Endfield/Tests/HairNormalSelection");
            Need(character!=null&&probeShader!=null&&probeShader.isSupported,"Production/probe shader unavailable.");
            var target=new Material(character){hideFlags=HideFlags.HideAndDontSave};var probe=new Material(probeShader){hideFlags=HideFlags.HideAndDontSave};
            var rt=new RenderTexture(Size,Size,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point};
            var cpu=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};
            var command=new CommandBuffer{name="Source Hair ordinary/split normal importer integration"};
            RenderTexture oldTarget=RenderTexture.active;bool async=ShaderUtil.allowAsyncCompilation,srgb=GL.sRGBWrite;
            string[] globals={"_EndfieldActorSurfaceSampling","_EndfieldNativeSurfaceSampling","_EndfieldNativeMipBias","_GlobalMipBias"};var oldGlobals=globals.ToDictionary(x=>x,Shader.GetGlobalVector);
            var report=new Report{graphicsApi=SystemInfo.graphicsDeviceType.ToString(),colorSpace=QualitySettings.activeColorSpace.ToString(),sourceMaterialSHA256=Hash(MaterialPath),sourceAuditSHA256=Hash(auditPath),sourceTextureAssetsLoaded=true};
            try
            {
                Need(rt.Create(),"Float normal target unavailable.");ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;
                foreach(string name in globals)Shader.SetGlobalVector(name,Vector4.zero);
                Shader.SetGlobalVector("_EndfieldActorSurfaceSampling",new Vector4(1,-1,0,0));
                foreach(string name in new[]{"M_actor_ardelia_hair_02","M_actor_ardelia_hair_01","M_actor_ardelia_hairt_01"})
                    foreach(bool reverse in new[]{false,true})Case(name,reverse,0);
                Case("M_actor_ardelia_hair_02",false,1); // scalar says split, valid keyword says ordinary
                Case("M_actor_ardelia_hairt_01",true,1); // scalar says ordinary, valid keyword says split
                Case("M_actor_ardelia_hair_02",true,2); // no-map policy; not a captured no-map PS oracle
                report.cases=report.rows.Count;report.passed=report.cases==9&&report.rows.TrueForAll(r=>r.passed);
                File.WriteAllText("TestResults/ArdeliaFurSource/hair-normal-selection-gpu.json",JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_HAIR_NORMAL_SELECTION passed={report.passed} cases={report.cases} draws={report.draws} sampleMax={report.maxSampleError:R} normalMax={report.maxNormalError:R}");
                Need(report.passed,"Source-selected ordinary/split normal mapping integration failed.");
            }
            finally
            {
                foreach(var pair in oldGlobals)Shader.SetGlobalVector(pair.Key,pair.Value);
                ShaderUtil.allowAsyncCompilation=async;GL.sRGBWrite=srgb;RenderTexture.active=oldTarget;command.Release();rt.Release();
                Object.DestroyImmediate(rt);Object.DestroyImmediate(cpu);Object.DestroyImmediate(probe);Object.DestroyImmediate(target);
            }

            void Case(string name,bool reverse,int control)
            {
                object source=JsonUtility.FromJson(JsonUtility.ToJson(sourceByName[name]),recordType);
                var slots=(Array)recordType.GetField("texture_slots").GetValue(source);
                if(reverse)Array.Reverse(slots);
                bool expectedSplit=name!="M_actor_ardelia_hair_02",mapped=control!=2;
                if(control==1)SetScalar(source,"_UseSpecBumpMap",expectedSplit?0:1);
                if(control==2)
                {
                    var field=recordType.GetField("valid_keywords");field.SetValue(source,((string[])field.GetValue(source)).Where(k=>k!="_NORMALMAP").ToArray());
                    SetScalar(source,"_UseBumpMap",1);
                }
                apply.Invoke(instance,new object[]{source,target,Activator.CreateInstance(reportType,true),textures,null});report.realApplyMaterialInvoked=true;
                Texture2D expected=expectedSplit?split:ordinary;
                var row=new Row{name=name+(reverse?"-reverse":"-original")+"-control"+control,sourceMaterial=name,sourceSlot=expectedSplit?"_SplitNormalMap":"_BumpMap",expectedTexture=expected.name,actualTexture=target.GetTexture("_BumpMap")?.name,assetPath=AssetDatabase.GetAssetPath(target.GetTexture("_BumpMap")),reversedSlots=reverse,keywordScalarConflict=control>0,policyOnlyNoMap=control==2,useBump=target.GetFloat("_UseBumpMap"),useSpec=target.GetFloat("_UseSpecBumpMap"),bumpScale=target.GetFloat("_BumpScale"),specScale=target.GetFloat("_SpecBumpScale")};
                report.rows.Add(row);
                Need(target.GetTexture("_BumpMap")==expected,row.name+": inactive normal alias overwrote the source-selected texture.");
                Need(row.useBump==(mapped?1:0)&&row.useSpec==(expectedSplit?1:0),row.name+": source keywords must govern both normal gates.");
                Vector2 baseScale=target.GetTextureScale("_BaseMap"),baseOffset=target.GetTextureOffset("_BaseMap");row.sourceBaseST=new Vector4(baseScale.x,baseScale.y,baseOffset.x,baseOffset.y);
                foreach(string property in new[]{"_BumpScale","_SpecBumpScale","_UseBumpMap","_UseSpecBumpMap"})probe.SetFloat(property,target.GetFloat(property));
                probe.SetTexture("_BumpMap",target.GetTexture("_BumpMap"));probe.SetTexture("_ProbeExpectedMap",expected);probe.SetFloat("_ProbeBias",-1);
                // Capture values are identity. Signed/nonidentity BaseST is a
                // separate transport control, not a claim about this capture.
                Vector4[] sts={row.sourceBaseST,new Vector4(-1.7f,.65f,.13f,-.27f)};
                for(int frame=0;frame<2;frame++)
                {
                    Vector3 rawN=frame==0?Vector3.forward:new Vector3(.13f,-.24f,.71f);
                    Vector4 rawT=frame==0?new Vector4(1,0,0,1):new Vector4(.61f,.17f,-.08f,-1);
                    float face=frame==0?1:-1;
                    probe.SetVector("_ProbeRawNormal",rawN);probe.SetVector("_ProbeRawTangent",rawT);probe.SetFloat("_ProbeFaceFactor",face);probe.SetVector("_ProbeUVST",sts[frame]);
                    probe.SetTextureScale("_BumpMap",Vector2.one);probe.SetTextureOffset("_BumpMap",Vector2.zero);
                    Color[] selected=Draw(0),sample=Draw(3),diffuse=Draw(1),specular=Draw(2);
                    probe.SetTextureScale("_BumpMap",new Vector2(-3.1f,.012f));probe.SetTextureOffset("_BumpMap",new Vector2(8,-2));Color[] dirty=Draw(2);
                    for(int i=0;i<sample.Length;i++)
                    {
                        row.sampleMaxError=Mathf.Max(row.sampleMaxError,Error(selected[i],sample[i],4));
                        if(!expectedSplit)Need(Mathf.Abs(sample[i].a-1)<1e-7f,"BC5 source A must be hardware1 for ordinary RA/RG equivalence.");
                        Vector3 d=mapped?Decode(sample[i].r,sample[i].g,row.bumpScale,rawN,rawT)*face:rawN.normalized*face;
                        Vector3 s=mapped&&expectedSplit?Decode(sample[i].b,sample[i].a,row.specScale,rawN,rawT):d;
                        row.normalMaxError=Mathf.Max(row.normalMaxError,Error(diffuse[i],new Color(d.x,d.y,d.z,1),3),Error(specular[i],new Color(s.x,s.y,s.z,1),3));
                        row.ownSTMaxError=Mathf.Max(row.ownSTMaxError,Error(specular[i],dirty[i],4));row.checkedPixels++;
                    }
                }
                row.draws=10;row.passed=row.sampleMaxError<=SampleTolerance&&row.normalMaxError<=NormalTolerance&&row.ownSTMaxError==0;
                report.draws+=row.draws;report.checkedPixels+=row.checkedPixels;report.maxSampleError=Mathf.Max(report.maxSampleError,row.sampleMaxError);report.maxNormalError=Mathf.Max(report.maxNormalError,row.normalMaxError);
                report.productionHairSetupCalled=true;
            }
            Color[] Draw(int mode)
            {
                probe.SetFloat("_ProbeMode",mode);command.Clear();command.SetRenderTarget(rt);command.SetViewport(new Rect(0,0,Size,Size));command.ClearRenderTarget(false,true,Color.magenta);
                foreach(string name in globals)command.SetGlobalVector(name,name=="_EndfieldActorSurfaceSampling"?new Vector4(1,-1,0,0):Vector4.zero);
                command.DrawProcedural(Matrix4x4.identity,probe,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);
                foreach(var message in ShaderUtil.GetShaderMessages(probeShader))Need(message.severity.ToString()!="Error",message.message);
                RenderTexture.active=rt;cpu.ReadPixels(new Rect(0,0,Size,Size),0,0);cpu.Apply(false,false);return cpu.GetPixels();
            }
            void SetScalar(object source,string name,float value)
            {
                foreach(object scalar in (Array)recordType.GetField("floats").GetValue(source))
                    if((string)scalar.GetType().GetField("name").GetValue(scalar)==name){scalar.GetType().GetField("value").SetValue(scalar,value);return;}
                throw new InvalidDataException("Exact source scalar not present: "+name);
            }
        }
        static Vector3 Decode(float r,float g,float scale,Vector3 n,Vector4 t)
        {
            float x=r*2-1,y=g*2-1,z=Mathf.Max(Mathf.Sqrt(1-Mathf.Min(x*x+y*y,1)),1e-16f);x*=scale;y*=scale;
            Vector3 tangent=new Vector3(t.x,t.y,t.z),b=Vector3.Cross(n,tangent)*t.w;
            return (z*n+(x*tangent+y*b)).normalized;
        }
        static float Error(Color a,Color b,int channels)
        {
            float error=0;for(int c=0;c<channels;c++){Need(float.IsFinite(a[c])&&float.IsFinite(b[c]),"Non-finite normal/sample.");error=Mathf.Max(error,Mathf.Abs(a[c]-b[c]));}return error;
        }
        static string Hash(string path)=>HashBytes(File.ReadAllBytes(path));
        static string HashBytes(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static void Need(bool value,string message){if(!value)throw new InvalidDataException(message);}
    }
}
