using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMD.Tests
{
    /// <summary>Independent original Body/Cloth/Face normal cutpoints against the real production helper, compute and perspective raster.</summary>
    public static class EndfieldNativeNormalGpuChecks
    {
        const string Package="Packages/com.hoshader.zmd-urp";
        const string FixtureFile="endfield-native-normal-gpu-fixtures.json";
        const string WrapperFile="endfield-native-normal-checks.compute.txt";
        const string FixtureHash="FEC1EE5759FFDB9BD9454C6F4EAFFBB81454567C4D1284A78887CDA1FA62565D";
        const string WrapperHash="1D26A7BDF6DFE7DCC1D06610EC130D08584F928AAB20C25DC8136CAAFA15855B";
        const string OriginalFixtureHash="B91017FBDBDC9EB5F616953AAAECFC0E786EB3E36A3803F8A16E146943ED5A24";
        const string BindingHash="495F631AF4F75C0A4EE1B6BA99ADE5F846DDD99F89E8766F26B4D91819834BFA";
        const string InputCallerHash="7F658D37B573C69A360ECCA3A0C9C6D2A339D75226773251474614283E522055";
        const string RasterWrapperHash="933234036C2AF107AFC936FF3DCE4AB7C9B4D6891846C92D7EE2C37CE4BFA12A";
        const string OriginalRasterOracleHash="0D2C2EA63AF0AECF61737E6749EC609066B1007EE2C0712D94EFE2A5788D1AAC";
        const int FixtureCount=2160,InputVectors=4,OutputVectors=4,ComparedComponents=12,GuardVectors=2;
        const double Tolerance=0.0001;
#pragma warning disable CS0649
        [Serializable] sealed class Identity {public string name,sha256;}
        [Serializable] sealed class Fixture {public string label,sourceProgram;public float[] input;public double[] expected;}
        [Serializable] sealed class FixtureDocument
        {
            public string schema,sourceFixtureSha256,productionBindingSha256,productionCallerSha256,computeWrapperSha256;
            public int fixtureCount,inputFloat4Stride,outputFloat4Stride;
            public string rasterWrapperSha256,originalRasterOracleSha256;
            public double absoluteTolerance;public Identity[] sourcePrograms;public Fixture[] fixtures;
        }
#pragma warning restore CS0649
        [Serializable] sealed class IncludeIdentity {public string path,sha256;}
        [Serializable] sealed class CompilerMessage {public string severity,message,file;public int line;}
        [Serializable] sealed class Failure {public int component;public double expected,actual,absoluteError;public string nonfiniteActual;}
        [Serializable] sealed class Row
        {
            public int index;public string label,sourceProgram;public bool passed,gpuWriteTagsValid;
            public int scalarComparisons;public double maximumAbsoluteError;
            public float[] actual;public List<int> nonfiniteActualComponents=new List<int>();
            public List<Failure> failures=new List<Failure>();
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-native-normal-production-gpu-checks-v1";
            public string startedUtc,completedUtc,unity,api,device,colorSpace,error,output;
            public string fixtureSha256,computeSourceSha256,originalSourceExpectationSha256;
            public string boundary="Selected original Body/Cloth/Face normal decode, raw interpolated TBN and post-normalization front/back factor. Independent original PS assignment expectations, real compute output and perspective raster with half N/T varyings and SV_IsFrontFace. This does not establish original texture content, vertex/skinning construction, full material integration, scene producers or final image parity.";
            public bool passed,guardVectorsUntouched,comparatorNegativeControlsPassed;
            public int fixtureCount,expectedFixtureCount=FixtureCount,dispatchedKernelCount;
            public int scalarComparisons,expectedScalarComparisons=FixtureCount*ComparedComponents;
            public int gpuWriteTagComparisons,interpolatedFrameFixtureCount,nearOppositeHalfFixtureCount;
            public List<RasterCase> rasterCases=new List<RasterCase>();
            public string rasterWrapperSha256,originalRasterOracleSha256;
            public bool rasterPassed,rasterFrontAndBackObserved;
            public List<string> rasterRejectedNegatives=new List<string>();
            public double predeclaredAbsoluteTolerance=Tolerance,maximumAbsoluteError;
            public List<IncludeIdentity> productionIncludes=new List<IncludeIdentity>();
            public List<CompilerMessage> compilerMessages=new List<CompilerMessage>();
            public List<Row> fixtures=new List<Row>();
        }

        [MenuItem("HoShader/Endfield/Run production native normal GPU checks")]
        public static void Run()
        {
            var report=new Report{startedUtc=DateTime.UtcNow.ToString("O"),unity=Application.unityVersion,
                api=SystemInfo.graphicsDeviceType.ToString(),device=SystemInfo.graphicsDeviceName,colorSpace=QualitySettings.activeColorSpace.ToString()};
            string root=Path.GetFullPath("TestResults/NativeNormalGpuChecks");
            string output=Path.Combine(root,DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ",CultureInfo.InvariantCulture));report.output=output;
            bool oldAsync=ShaderUtil.allowAsyncCompilation;string temporaryAssets=null;
            try
            {
                Directory.CreateDirectory(output);
                Require(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null&&SystemInfo.supportsComputeShaders,"A real compute-capable graphics device is required; -nographics is invalid.");
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(Package+"/Runtime/Shaders/EndfieldNativeNormalCore.hlsl");
                Require(package!=null&&!string.IsNullOrEmpty(package.resolvedPath),"Cannot resolve production UPM package.");
                string tools=Path.GetFullPath(Path.Combine(package.resolvedPath,"..","Tests~","ZMD_URP","Tools"));
                byte[] fixtureBytes=File.ReadAllBytes(Path.Combine(tools,FixtureFile));report.fixtureSha256=Hash(fixtureBytes);
                Require(report.fixtureSha256==FixtureHash,"Predeclared fixture bytes changed; do not replace expectations after GPU dispatch.");
                File.WriteAllBytes(Path.Combine(output,FixtureFile),fixtureBytes);
                var document=JsonUtility.FromJson<FixtureDocument>(Encoding.UTF8.GetString(fixtureBytes));
                ValidateDocument(document,report);
                byte[] computeBytes=File.ReadAllBytes(Path.Combine(tools,WrapperFile));report.computeSourceSha256=Hash(computeBytes);
                Require(report.computeSourceSha256==WrapperHash&&document.computeWrapperSha256==WrapperHash,"Predeclared compute wrapper changed.");
                File.WriteAllBytes(Path.Combine(output,"production-native-normal-checks.compute"),computeBytes);
                foreach(string include in new[]{"EndfieldNativeNormalCore.hlsl","EndfieldInput.hlsl"})
                {
                    string path=Path.Combine(package.resolvedPath,"Runtime","Shaders",include);string hash=Hash(File.ReadAllBytes(path));
                    report.productionIncludes.Add(new IncludeIdentity{path=path,sha256=hash});
                    if(include=="EndfieldNativeNormalCore.hlsl")Require(hash==BindingHash,"Production NativeNormalCore helper changed after fixture predeclaration.");
                    if(include=="EndfieldInput.hlsl")Require(hash==InputCallerHash,"Production native normal caller changed after fixture predeclaration.");
                }
                ShaderUtil.allowAsyncCompilation=false;
                temporaryAssets=AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldNativeNormalGpuChecks");Directory.CreateDirectory(temporaryAssets);
                string computePath=temporaryAssets+"/ProductionNativeNormalChecks.compute";File.WriteAllBytes(computePath,computeBytes);
                AssetDatabase.ImportAsset(computePath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                var compute=AssetDatabase.LoadAssetAtPath<ComputeShader>(computePath);Require(compute!=null,"Unity did not import the production wrapper.");
                foreach(var message in ShaderUtil.GetComputeShaderMessages(compute))report.compilerMessages.Add(new CompilerMessage{severity=message.severity.ToString(),message=message.message,file=message.file,line=message.line});
                Require(!report.compilerMessages.Any(m=>m.severity=="Error"),"Production compute wrapper has compiler errors.");
                var inputs=new Vector4[FixtureCount*InputVectors];
                for(int row=0;row<FixtureCount;row++)for(int v=0;v<InputVectors;v++)
                {var f=document.fixtures[row].input;inputs[row*InputVectors+v]=new Vector4(f[v*4],f[v*4+1],f[v*4+2],f[v*4+3]);}
                var actual=Dispatch(compute,inputs,report);
                for(int row=0;row<FixtureCount;row++)report.fixtures.Add(Compare(row,document.fixtures[row],actual));
                report.guardVectorsUntouched=actual.Skip(FixtureCount*OutputVectors).All(vector=>float.IsNaN(vector.x)&&float.IsNaN(vector.y)&&float.IsNaN(vector.z)&&float.IsNaN(vector.w));
                // The comparator itself must reject stale/unwritten numbers and tags.
                // These mutations are not a replacement for the actual GPU negatives.
                var mutated=(Vector4[])actual.Clone();mutated[0]=new Vector4(float.NaN,actual[0].y,actual[0].z,actual[0].w);
                bool rejectsNaN=!Compare(0,document.fixtures[0],mutated).passed;
                mutated=(Vector4[])actual.Clone();var tag=mutated[3];tag.w=0;mutated[3]=tag;
                report.comparatorNegativeControlsPassed=rejectsNaN&&!Compare(0,document.fixtures[0],mutated).passed;
                RunRaster(tools,temporaryAssets,output,document,report);
            }
            catch(Exception error){report.error=error.ToString();}
            finally
            {
                ShaderUtil.allowAsyncCompilation=oldAsync;
                try{if(temporaryAssets!=null&&AssetDatabase.IsValidFolder(temporaryAssets)&&!AssetDatabase.DeleteAsset(temporaryAssets))throw new IOException("Could not remove generated compute assets.");}
                catch(Exception error){report.error=(report.error??"")+"\nCleanup: "+error;}
            }
            report.completedUtc=DateTime.UtcNow.ToString("O");report.scalarComparisons=report.fixtures.Sum(r=>r.scalarComparisons);
            report.gpuWriteTagComparisons=report.fixtures.Count*4;
            report.maximumAbsoluteError=report.fixtures.Count>0?report.fixtures.Max(r=>r.maximumAbsoluteError):0;
            report.passed=string.IsNullOrEmpty(report.error)&&report.fixtureCount==FixtureCount&&report.dispatchedKernelCount==1
                &&report.fixtures.Count==FixtureCount&&report.scalarComparisons==FixtureCount*ComparedComponents
                &&report.guardVectorsUntouched&&report.comparatorNegativeControlsPassed&&report.fixtures.All(r=>r.passed)
                &&report.interpolatedFrameFixtureCount==1920&&report.rasterPassed;
            try{Directory.CreateDirectory(output);string json=JsonUtility.ToJson(report,true);File.WriteAllText(Path.Combine(output,"native-normal-gpu-checks.json"),json);File.WriteAllText(Path.Combine(root,"native-normal-gpu-checks.json"),json);}
            catch(Exception error){report.passed=false;report.error=(report.error??"")+"\nReport write: "+error;}
            string summary="ZMD_NATIVE_NORMAL_GPU_CHECKS "+(report.passed?"PASS ":"FAIL ")+output+" scalarComparisons="+report.scalarComparisons+"/"+report.expectedScalarComparisons+" maxAbsError="+report.maximumAbsoluteError.ToString("R",CultureInfo.InvariantCulture)+" "+report.error;
            if(report.passed)Debug.Log(summary);else Debug.LogError(summary);
            if(Application.isBatchMode)EditorApplication.Exit(report.passed?0:1);
        }

        static void ValidateDocument(FixtureDocument document,Report report)
        {
            Require(document!=null&&document.schema=="endfield-native-normal-gpu-transport-v1"&&document.fixtureCount==FixtureCount&&document.fixtures?.Length==FixtureCount,"Unexpected source fixture schema/count.");
            Require(document.absoluteTolerance==Tolerance&&document.inputFloat4Stride==InputVectors&&document.outputFloat4Stride==OutputVectors,"Predeclared tolerance/stride changed.");
            Require(document.sourceFixtureSha256==OriginalFixtureHash&&document.productionBindingSha256==BindingHash&&document.productionCallerSha256==InputCallerHash,"Original source/production identity changed.");
            Require(document.sourcePrograms?.Length==5&&document.sourcePrograms.Select(s=>s.name).Distinct().Count()==5&&document.sourcePrograms.All(s=>s.sha256?.Length==64),"Original selected-program hash coverage changed.");
            report.originalSourceExpectationSha256=document.sourceFixtureSha256;report.fixtureCount=document.fixtures.Length;
            Require(document.fixtures.Select(f=>f.label).Distinct().Count()==FixtureCount,"Fixture labels are ambiguous.");
            foreach(var fixture in document.fixtures)
            {
                Require(fixture.input?.Length==InputVectors*4&&fixture.expected?.Length==ComparedComponents&&fixture.input.All(v=>Finite(v))&&fixture.expected.All(Finite),"Nonfinite or malformed declared fixture: "+fixture.label);
                if(fixture.label.Contains("/nearby-interpolated/")||fixture.label.Contains("/broad-interpolated/"))report.interpolatedFrameFixtureCount++;
                if(fixture.label.Contains("/near-opposite-half/"))report.nearOppositeHalfFixtureCount++;
            }
        }
        static Vector4[] Dispatch(ComputeShader compute,Vector4[] inputs,Report report)
        {
            int kernel=compute.FindKernel("ValidateNativeNormal");Require(compute.IsSupported(kernel),"Production dispatcher kernel unsupported.");
            compute.GetKernelThreadGroupSizes(kernel,out uint x,out uint y,out uint z);Require(x==8&&y==1&&z==1,"Unexpected GPU thread-group shape.");
            var actual=Enumerable.Repeat(new Vector4(float.NaN,float.NaN,float.NaN,float.NaN),FixtureCount*OutputVectors+GuardVectors).ToArray();
            ComputeBuffer input=null,output=null;
            try
            {
                input=new ComputeBuffer(inputs.Length,16,ComputeBufferType.Structured);output=new ComputeBuffer(actual.Length,16,ComputeBufferType.Structured);
                input.SetData(inputs);output.SetData(actual);compute.SetBuffer(kernel,"_FixtureInputs",input);compute.SetBuffer(kernel,"_FixtureOutputs",output);compute.SetInt("_FixtureCount",FixtureCount);
                compute.Dispatch(kernel,(FixtureCount+7)/8,1,1);output.GetData(actual);report.dispatchedKernelCount++;
                return actual;
            }
            finally{input?.Release();output?.Release();}
        }
        static Row Compare(int index,Fixture fixture,Vector4[] actual)
        {
            int offset=index*OutputVectors;var row=new Row{index=index,label=fixture.label,sourceProgram=fixture.sourceProgram,actual=new float[OutputVectors*4]};
            var tag=actual[offset+3];row.gpuWriteTagsValid=tag.x==index&&tag.y==FixtureCount-index&&tag.z==137.25f&&tag.w==-241.5f;
            for(int component=0;component<OutputVectors*4;component++)
            {
                float value=actual[offset+component/4][component%4];bool finite=Finite(value);row.actual[component]=finite?value:0;
                if(!finite)row.nonfiniteActualComponents.Add(component);
                if(component>=ComparedComponents)continue;
                double expected=fixture.expected[component],error=finite?Math.Abs(value-expected):0;
                row.scalarComparisons++;row.maximumAbsoluteError=Math.Max(row.maximumAbsoluteError,error);
                if(!finite||error>Tolerance)row.failures.Add(new Failure{component=component,expected=expected,actual=finite?value:0,absoluteError=error,nonfiniteActual=finite?null:value.ToString(CultureInfo.InvariantCulture)});
            }
            row.passed=row.gpuWriteTagsValid&&row.nonfiniteActualComponents.Count==0&&row.scalarComparisons==ComparedComponents&&row.failures.Count==0;return row;
        }
                [Serializable] sealed class RasterCase
        {
            public string family,label;public int reverse,tangentSign,coveredPixels,scalarComparisons;
            public float flip,scale;public bool passed,front;
            public double maximumAbsoluteError,maximumNLengthDeviation,maximumTLengthDeviation,maximumNonorthogonality,maximumPerspectiveAffineDifference;
            public List<RasterNegative> negatives=new List<RasterNegative>();
            public List<string> captures=new List<string>();
        }
        [Serializable] sealed class RasterNegative
        {
            public string name;public double maximumAbsoluteError;public int witnessPixel=-1;
            public float[] original,incorrect;
        }
        static void RunRaster(string tools,string temporaryAssets,string output,FixtureDocument document,Report report)
        {
            Require(SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat),"Float raster render target unsupported.");
            byte[] wrapper=File.ReadAllBytes(Path.Combine(tools,"endfield-native-normal-raster.shader.txt"));
            report.rasterWrapperSha256=Hash(wrapper);
            Require(report.rasterWrapperSha256==RasterWrapperHash&&document.rasterWrapperSha256==RasterWrapperHash,"Predeclared raster wrapper changed.");
            string oracle=Environment.GetEnvironmentVariable("ENDFIELD_NATIVE_NORMAL_ORACLE");
            if(string.IsNullOrEmpty(oracle))oracle=@"D:\ZMD_unpack\work\native_normal_validation\source-oracles.hlsl.txt";
            byte[] original=File.ReadAllBytes(oracle);report.originalRasterOracleSha256=Hash(original);
            Require(report.originalRasterOracleSha256==OriginalRasterOracleHash&&document.originalRasterOracleSha256==OriginalRasterOracleHash,"Original assignment-derived raster oracle identity changed.");
            // Original shader assignments are deliberately copied only into the isolated test project.
            string oracleAsset=temporaryAssets+"/OriginalNativeNormalOracle.hlsl";
            string shaderAsset=temporaryAssets+"/NativeNormalRasterChecks.shader";
            File.WriteAllBytes(oracleAsset,original);File.WriteAllBytes(shaderAsset,wrapper);
            AssetDatabase.ImportAsset(oracleAsset,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(shaderAsset,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(shaderAsset);Require(shader!=null,"Raster wrapper shader not imported.");
            foreach(var message in ShaderUtil.GetShaderMessages(shader))report.compilerMessages.Add(new CompilerMessage{severity=message.severity.ToString(),message=message.message,file=message.file,line=message.line});
            Require(shader.isSupported&&!report.compilerMessages.Any(m=>m.severity=="Error"),"Original/production raster shader did not compile.");
            var names=new[]{"Body","Cloth01","Cloth03","Cloth04","Face"};
            var negativeModes=new[]{6,7,8,9,10,11,13,14};
            var negativeNames=new[]{"normalize-interpolated-N","normalize-interpolated-T","discard-normal-alpha","scale-z-too","drop-front-back-factor","face-factor-before-normalize","drop-tangent-sign","scale-before-z"};
            var rejections=new bool[negativeModes.Length];
            Material material=null;RenderTexture target=null;Texture2D readback=null;RenderTexture previous=RenderTexture.active;
            try
            {
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                target=new RenderTexture(16,16,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){antiAliasing=1,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};target.Create();
                readback=new Texture2D(16,16,TextureFormat.RGBAFloat,false,true);
                var n0=new Vector3(0,0,1);var n1=new Vector3(.6f,.1f,.8f).normalized;var n2=new Vector3(-.2f,.8f,.55f).normalized;
                var t0=new Vector3(1,0,0);var t1=Vector3.Cross(Vector3.up,n1).normalized;var t2=Vector3.Cross(n2,Vector3.right).normalized;
                // Unit and orthogonal at vertices; perspective interpolation is intentionally neither.
                Require(Math.Abs(Vector3.Dot(n1,t1))<1e-6&&Math.Abs(Vector3.Dot(n2,t2))<1e-6,"Invalid raster vertex frames.");
                material.SetVectorArray("_Clip",new[]{new Vector4(-.9f,-.85f,.5f,1),new Vector4(1.8f,-1.5f,1,2),new Vector4(-.75f,2.7f,1.5f,3)});
                material.SetVectorArray("_VertexN",new[]{new Vector4(n0.x,n0.y,n0.z,0),new Vector4(n1.x,n1.y,n1.z,0),new Vector4(n2.x,n2.y,n2.z,0)});
                material.SetVector("_Packed",new Vector4(.74f,.28f,.53f,.63f));
                for(int family=0;family<5;family++)for(int reverse=0;reverse<2;reverse++)foreach(float flip in new[]{0f,.25f,.75f,1f})foreach(int tangentSign in new[]{-1,1})
                {
                    float scale=family==4?0:family%2==0?.6f:1.25f;
                    material.SetInt("_Family",family);material.SetInt("_Reverse",reverse);material.SetFloat("_Flip",flip);material.SetFloat("_Scale",scale);
                    material.SetVectorArray("_VertexT",new[]{new Vector4(t0.x,t0.y,t0.z,tangentSign),new Vector4(t1.x,t1.y,t1.z,tangentSign),new Vector4(t2.x,t2.y,t2.z,tangentSign)});
                    var row=new RasterCase{family=names[family],reverse=reverse,flip=flip,scale=scale,tangentSign=tangentSign,label=names[family]+"/winding"+reverse+"/flip"+flip.ToString(CultureInfo.InvariantCulture)+"/tangent"+tangentSign};
                    var actual=DrawRaster(material,0,target,readback);var expected=DrawRaster(material,1,target,readback);
                    var rawN=DrawRaster(material,2,target,readback);var rawT=DrawRaster(material,3,target,readback);
                    var perspective=DrawRaster(material,4,target,readback);var affine=DrawRaster(material,5,target,readback);
                    var front=DrawRaster(material,12,target,readback);
                    var covered=new List<int>();
                    for(int pixel=0;pixel<actual.Length;pixel++)
                    {
                        bool hit=actual[pixel].a==137.25f;
                        Require(hit==(expected[pixel].a==137.25f)&&hit==(rawN[pixel].a==137.25f)&&hit==(rawT[pixel].a==137.25f)&&hit==(perspective[pixel].a==137.25f)&&hit==(affine[pixel].a==137.25f)&&hit==(front[pixel].a==137.25f),"Raster coverage changed between modes.");
                        if(!hit)continue;covered.Add(pixel);
                        Require(FiniteColor(actual[pixel])&&FiniteColor(expected[pixel])&&FiniteColor(rawN[pixel])&&FiniteColor(rawT[pixel])&&FiniteColor(perspective[pixel])&&FiniteColor(affine[pixel])&&FiniteColor(front[pixel]),"Nonfinite raster result.");
                        for(int c=0;c<3;c++){row.maximumAbsoluteError=Math.Max(row.maximumAbsoluteError,Math.Abs(actual[pixel][c]-expected[pixel][c]));row.scalarComparisons++;}
                        var n=RGB(rawN[pixel]);var t=RGB(rawT[pixel]);
                        row.maximumNLengthDeviation=Math.Max(row.maximumNLengthDeviation,Math.Abs(n.magnitude-1));
                        row.maximumTLengthDeviation=Math.Max(row.maximumTLengthDeviation,Math.Abs(t.magnitude-1));
                        row.maximumNonorthogonality=Math.Max(row.maximumNonorthogonality,Math.Abs(Vector3.Dot(n,t)));
                        row.maximumPerspectiveAffineDifference=Math.Max(row.maximumPerspectiveAffineDifference,MaxColorDifference(perspective[pixel],affine[pixel]));
                        Require(Math.Abs(perspective[pixel].r+perspective[pixel].g+perspective[pixel].b-1)<1e-5,"Perspective barycentric sum invalid.");
                        bool pixelFront=front[pixel].r>.5f;if(covered.Count==1)row.front=pixelFront;else Require(row.front==pixelFront,"Front-facing semantic changed within one triangle.");
                        float factor=row.front?1:2*flip-1;Require(Math.Abs(front[pixel].b-factor)<1e-6,"Front/back factor is not source equation.");
                    }
                    row.coveredPixels=covered.Count;Require(row.coveredPixels>=64,"Insufficient actual raster coverage.");
                    for(int i=0;i<negativeModes.Length;i++)
                    {
                        var bad=DrawRaster(material,negativeModes[i],target,readback);var negative=new RasterNegative{name=negativeNames[i]};
                        foreach(int pixel in covered)
                        {
                            Require(bad[pixel].a==137.25f&&FiniteColor(bad[pixel]),"Invalid actual GPU negative control.");
                            double error=MaxColorDifference(expected[pixel],bad[pixel]);
                            if(error>negative.maximumAbsoluteError){negative.maximumAbsoluteError=error;negative.witnessPixel=pixel;negative.original=Components(expected[pixel]);negative.incorrect=Components(bad[pixel]);}
                        }
                        rejections[i]|=negative.maximumAbsoluteError>Tolerance;
                        row.negatives.Add(negative);
                    }
                    row.passed=row.scalarComparisons==row.coveredPixels*3&&row.maximumAbsoluteError<=Tolerance&&row.maximumNLengthDeviation>.01&&row.maximumTLengthDeviation>.01&&row.maximumNonorthogonality>.01&&row.maximumPerspectiveAffineDifference>.02;
                    if(flip==.25f&&tangentSign==1)
                    {
                        string prefix="raster-"+names[family]+"-winding"+reverse;
                        SaveRasterExr(actual,target.width,target.height,Path.Combine(output,prefix+"-production.exr"));
                        SaveRasterExr(expected,target.width,target.height,Path.Combine(output,prefix+"-original.exr"));
                        row.captures.Add(prefix+"-production.exr");row.captures.Add(prefix+"-original.exr");
                    }
                    report.rasterCases.Add(row);
                }
                for(int i=0;i<rejections.Length;i++)if(rejections[i])report.rasterRejectedNegatives.Add(negativeNames[i]);
                report.rasterFrontAndBackObserved=report.rasterCases.Any(r=>r.front)&&report.rasterCases.Any(r=>!r.front);
                report.rasterPassed=report.rasterCases.Count==80&&report.rasterCases.All(r=>r.passed)&&report.rasterFrontAndBackObserved&&rejections.All(r=>r);
            }
            finally
            {
                RenderTexture.active=previous;if(target!=null){target.Release();UnityEngine.Object.DestroyImmediate(target);}
                if(readback!=null)UnityEngine.Object.DestroyImmediate(readback);if(material!=null)UnityEngine.Object.DestroyImmediate(material);
            }
        }
        static Color[] DrawRaster(Material material,int mode,RenderTexture target,Texture2D readback)
        {
            RenderTexture.active=target;GL.Clear(false,true,new Color(-9,-9,-9,-99));material.SetInt("_Mode",mode);
            Require(material.SetPass(0),"Raster shader SetPass failed.");Graphics.DrawProceduralNow(MeshTopology.Triangles,3,1);
            readback.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);return readback.GetPixels();
        }
        static void SaveRasterExr(Color[] pixels,int width,int height,string path)
        {
            var texture=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);
            try{texture.SetPixels(pixels);texture.Apply(false,false);File.WriteAllBytes(path,texture.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));}
            finally{UnityEngine.Object.DestroyImmediate(texture);}
        }
        static bool FiniteColor(Color c)=>Finite(c.r)&&Finite(c.g)&&Finite(c.b)&&Finite(c.a);
        static Vector3 RGB(Color c)=>new Vector3(c.r,c.g,c.b);
        static float[] Components(Color c)=>new[]{c.r,c.g,c.b};
        static double MaxColorDifference(Color a,Color b)=>Math.Max(Math.Abs(a.r-b.r),Math.Max(Math.Abs(a.g-b.g),Math.Abs(a.b-b.b)));

        static string Hash(byte[] bytes){using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");}
        static bool Finite(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value);
        static void Require(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
    }
}
