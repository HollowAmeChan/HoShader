using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldOutlineProductionRole4Checks
    {
        const string SourceSHA="a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5";
        const float Tolerance=5e-6f;
        [Serializable] sealed class Fixtures{public string schema,sourcePS;public bool passed;public int nativeEntry,reflectionEntry,fixtureCount;public Fixture[] fixtures;}
        [Serializable] sealed class Fixture
        {
            public string name;public bool roleEnabled,domainValid;
            public float[] positionWS,normalWS,lightRay,bias,worldToShadowColumns,tile,atlasInfo,shadowCoord;
            public float strength,compareDepth;public Tap[] taps;
        }
        [Serializable] sealed class Tap{public int index;public float[] uv;public float weight,compareDepth;}
        [Serializable] sealed class Row
        {
            public string name;public float candidate,original,strengthened,originalStrengthened,visibilityError,coordinateError;
            public Vector4 coordinates,originalCoordinates;public bool roleEnabled,domainValid,passed;
        }
        [Serializable] sealed class Report
        {
            public bool passed,comparisonDirectionPassed,physicalDepthPatternPassed,invalidRolePassed,litShadowRangeObserved;
            public string fixtureInputSHA256,sourcePS_SHA256=SourceSHA,graphicsApi,productionKernelSHA256;
            public int draws;public float maxVisibilityError,maxCoordinateError,maxRG8Loss,tolerance=Tolerance;
            public List<Row> rows=new List<Row>();
            public string scope="Actual Runtime Ake transparent Outline Role4 versus exact original-DXBC role0 bias/projection/four-tap coordinates, on the same actual synthetic physical D16 GPU comparison atlas. Raw and one strength operation are checked separately from Main. No CPU-PCF interpolation, FurRole9/Gather16 reuse, whole production caller, source captured atlas pixels, geometry/palette adapter, whole PS or final-image parity. Upstream normalize(v3) and role-index ownership remain independently supplied contracts.";
        }
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use the original Viewer D3D11 device.");
            Need(Path.GetFullPath(Application.dataPath).TrimEnd('/','\\').Equals(Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject/Assets").TrimEnd('/','\\'),StringComparison.OrdinalIgnoreCase),"Use the sole original Viewer project.");
            string path=Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_ROLE4_FIXTURES");
            if(string.IsNullOrWhiteSpace(path))path="TestResults/AkekuriFurNative/outline-role4-original-fixtures.json";
            var document=JsonUtility.FromJson<Fixtures>(File.ReadAllText(path));
            Need(document!=null&&document.passed&&document.schema=="endfield-outline-role4-original-taps-v1"
                &&document.sourcePS==SourceSHA&&document.nativeEntry==523&&document.reflectionEntry==453
                &&document.fixtures?.Length==30&&document.fixtureCount==30,"Exact selected Ake Outline Role4 fixtures are required.");
            var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/OutlineRole4Production");Need(shader!=null&&shader.isSupported,"Import Production Role4 shader; it directly includes Runtime.");
            var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            var target=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){hideFlags=HideFlags.HideAndDontSave};
            var image=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};
            var command=new CommandBuffer{name="Ake original Outline Role4 hardware comparison fixtures"};
            var atlases=new Dictionary<long,RenderTexture>();var oldTarget=RenderTexture.active;
            bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSRGB=GL.sRGBWrite;
            var report=new Report{graphicsApi=SystemInfo.graphicsDeviceType.ToString(),fixtureInputSHA256=Hash(path)};
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineRole4.hlsl");
            string kernel=package==null?null:Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldOutlineRole4.hlsl");
            Need(kernel!=null&&File.Exists(kernel),"Runtime Role4 module unavailable.");report.productionKernelSHA256=Hash(kernel);
            try
            {
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;Need(target.Create(),"Float comparison target creation failed.");
                ShaderUtil.CompilePass(material,0,true);ShaderUtil.CompilePass(material,1,true);CheckShader();
                var small=Atlas(64,32);Fill(small,0);Color black=Draw(2);Fill(small,1);Color white=Draw(2);
                report.comparisonDirectionPassed=Mathf.Abs(black.r)<Tolerance&&Mathf.Abs(black.g-1)<Tolerance&&Mathf.Abs(white.r-1)<Tolerance&&Mathf.Abs(white.g)<Tolerance;
                Need(report.comparisonDirectionPassed,"Physical D16 comparison direction differs: "+black+" / "+white);
                Fill(small,2);report.physicalDepthPatternPassed=Mathf.Abs(Draw(2).r-.125f)<=1f/65535f;
                Need(report.physicalDepthPatternPassed,"Synthetic D16 SV_Depth values were not preserved.");
                float minimum=1,maximum=0;int invalid=0;
                foreach(var f in document.fixtures)
                {
                    Need(f.taps!=null&&(f.domainValid?f.taps.Length==4:f.taps.Length==0),"Source four-tap fixture count differs.");
                    var atlas=Atlas((int)f.atlasInfo[2],(int)f.atlasInfo[3]);Fill(atlas,2);
                    var matrix=new Matrix4x4();for(int i=0;i<16;i++)matrix[i]=f.worldToShadowColumns[i];
                    material.SetMatrix("_EndfieldOutlineRoleWorldToShadow",matrix);material.SetVector("_EndfieldOutlineRoleLightRay",V(f.lightRay));
                    material.SetVector("_EndfieldOutlineRoleBias",V(f.bias));material.SetVector("_EndfieldOutlineRoleAtlasInfo",V(f.atlasInfo));
                    material.SetVector("_EndfieldOutlineRoleTileOffsetSize",V(f.tile));material.SetVector("_EndfieldOutlineShadowState",new Vector4(0,f.roleEnabled?1:2,0,0));
                    material.SetFloat("_EndfieldOutlineRoleStrength",f.strength);material.SetVector("_ProbePosition",V(f.positionWS));material.SetVector("_ProbeNormal",V(f.normalWS));
                    material.SetFloat("_ProbeDomainValid",f.domainValid?1:0);var taps=new Vector4[4];
                    foreach(var tap in f.taps){Need(tap.index>=0&&tap.index<4&&tap.weight==.25f,"Original four equal tap weights required.");taps[tap.index]=new Vector4(tap.uv[0],tap.uv[1],tap.weight,tap.compareDepth);}
                    material.SetVectorArray("_ProbeOriginalTaps",taps);
                    Color actual=Draw(0),reference=Draw(1),coordinates=Draw(3);
                    Vector4 expectedCoordinates=new Vector4(f.shadowCoord[0],f.shadowCoord[1],f.shadowCoord[2],f.compareDepth);
                    float coordinateError=Error(coordinates,expectedCoordinates),visibilityError=Mathf.Max(Mathf.Abs(actual.r-reference.r),Mathf.Abs(actual.g-reference.g));
                    Need(float.IsFinite(visibilityError)&&float.IsFinite(coordinateError),"Nonfinite Role4 fixture: "+f.name);
                    var row=new Row{name=f.name,candidate=actual.r,original=reference.r,strengthened=actual.g,originalStrengthened=reference.g,
                        coordinates=coordinates,originalCoordinates=expectedCoordinates,visibilityError=visibilityError,coordinateError=coordinateError,
                        roleEnabled=f.roleEnabled,domainValid=f.domainValid,passed=visibilityError<=Tolerance&&coordinateError<=Tolerance};
                    report.rows.Add(row);report.maxVisibilityError=Mathf.Max(report.maxVisibilityError,visibilityError);report.maxCoordinateError=Mathf.Max(report.maxCoordinateError,coordinateError);report.maxRG8Loss=Mathf.Max(report.maxRG8Loss,actual.b);
                    if(!f.roleEnabled){invalid++;Need(Mathf.Abs(actual.r-1)<Tolerance&&Mathf.Abs(actual.g-1)<Tolerance,"Invalid source role must be unshadowed before strength.");}
                    if(f.domainValid){minimum=Mathf.Min(minimum,actual.r);maximum=Mathf.Max(maximum,actual.r);}
                }
                report.invalidRolePassed=invalid==2;report.litShadowRangeObserved=maximum-minimum>.1f;
                report.passed=report.rows.Count==30&&report.rows.TrueForAll(x=>x.passed)&&report.comparisonDirectionPassed&&report.physicalDepthPatternPassed&&report.invalidRolePassed&&report.litShadowRangeObserved;
                File.WriteAllText("TestResults/AkekuriFurNative/outline-role4-production-gpu.json",JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_OUTLINE_ROLE4_PRODUCTION passed={report.passed} fixtures={report.rows.Count} draws={report.draws} visibilityMax={report.maxVisibilityError:R} coordinatesMax={report.maxCoordinateError:R}");
                Need(report.passed,"Ake Outline Role4 candidate differs from original-tap hardware comparison contract.");
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSRGB;RenderTexture.active=oldTarget;command.Release();target.Release();
                foreach(var atlas in atlases.Values){atlas.Release();Object.DestroyImmediate(atlas);}
                Object.DestroyImmediate(target);Object.DestroyImmediate(image);Object.DestroyImmediate(material);
            }
            RenderTexture Atlas(int width,int height)
            {
                long key=((long)width<<32)|(uint)height;
                if(!atlases.TryGetValue(key,out var atlas))
                {
                    atlas=new RenderTexture(new RenderTextureDescriptor(width,height){graphicsFormat=GraphicsFormat.None,depthStencilFormat=GraphicsFormat.D16_UNorm,msaaSamples=1,shadowSamplingMode=ShadowSamplingMode.RawDepth})
                    {hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                    Need(atlas.Create(),"D16 atlas unavailable.");atlases.Add(key,atlas);
                }
                material.SetTexture("_EndfieldOutlineRoleDepthAtlas",atlas,RenderTextureSubElement.Depth);return atlas;
            }
            void Fill(RenderTexture atlas,float pattern)
            {
                material.SetTexture("_EndfieldOutlineRoleDepthAtlas",null);material.SetFloat("_ProbePattern",pattern);command.Clear();command.SetRenderTarget(atlas);command.SetViewport(new Rect(0,0,atlas.width,atlas.height));
                command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);CheckShader();report.draws++;
                material.SetTexture("_EndfieldOutlineRoleDepthAtlas",atlas,RenderTextureSubElement.Depth);
            }
            Color Draw(float mode)
            {
                material.SetFloat("_ProbeMode",mode);command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,1,1));command.ClearRenderTarget(false,true,Color.magenta);
                command.DrawProcedural(Matrix4x4.identity,material,1,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);CheckShader();report.draws++;
                RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1,1),0,0);image.Apply(false,false);return image.GetPixel(0,0);
            }
            void CheckShader(){foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);}
        }
        static Vector4 V(float[] a)=>new Vector4(a[0],a[1],a.Length>2?a[2]:0,a.Length>3?a[3]:0);
        static float Error(Color a,Vector4 b){float error=0;for(int i=0;i<4;i++)error=Mathf.Max(error,Mathf.Abs(a[i]-b[i]));return error;}
        static string Hash(string path){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
    }
}
