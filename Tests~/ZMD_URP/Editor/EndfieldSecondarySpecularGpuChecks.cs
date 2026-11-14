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
    /// <summary>Original-source expectations versus the production CP8/9 and Face CP14 helper on a real GPU.</summary>
    public static class EndfieldSecondarySpecularGpuChecks
    {
        const string Package="Packages/com.hoshader.zmd-urp";
        const string FixtureFile="endfield-secondary-specular-gpu-fixtures.json";
        const string WrapperFile="endfield-secondary-specular-checks.compute.txt";
        const string FixtureHash="B9405A74BAB1629D8B038092441FA38EF8F50971B36A6378C7D3C42D756499D4";
        const string WrapperHash="EFE5B2492DD2CFA1C16CBCEE8F44A9DF5BE6624168918BE32909317205A44267";
        const string OriginalFixtureHash="438521B59906C0D08148B0355CA3F35BA5B5A76CE06B6013A033CFFE17001D29";
        const string BindingHash="A1EA2D9B95AD4C70C2B97DAB44ECCFA613AF4FCC6D6DB8AAE7D346A54BA7A111";
        const int FixtureCount=2816,InputVectors=17,OutputVectors=6,ComparedComponents=20,GuardVectors=2;
        const double Tolerance=0.0001;
#pragma warning disable CS0649
        [Serializable] sealed class Identity {public string name,sha256;}
        [Serializable] sealed class Fixture {public string label,sourceProgram;public float[] input;public double[] expected;}
        [Serializable] sealed class FixtureDocument
        {
            public string schema,sourceFixtureSha256,productionBindingSha256,computeWrapperSha256;
            public int fixtureCount,inputFloat4Stride,outputFloat4Stride;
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
            public string schema="endfield-secondary-specular-production-gpu-checks-v1";
            public string startedUtc,completedUtc,unity,api,device,colorSpace,error,output;
            public string fixtureSha256,computeSourceSha256,originalSourceExpectationSha256;
            public string boundary="Production CP8/9 AutoRim and Face CP14 float helper, real structured-buffer GPU output and synchronous readback. Independent original PS assignment cutpoint expectations; includes nonzero branches. Does not validate original texture identity or sampling, main-material cutpoint construction, MPB publication, runtime frame state or final image parity.";
            public bool passed,guardVectorsUntouched,comparatorNegativeControlsPassed;
            public int fixtureCount,expectedFixtureCount=FixtureCount,dispatchedKernelCount;
            public int scalarComparisons,expectedScalarComparisons=FixtureCount*ComparedComponents;
            public int gpuWriteTagComparisons,nonzeroAutoRimFixtureCount,nonzeroFaceRimFixtureCount;
            public double predeclaredAbsoluteTolerance=Tolerance,maximumAbsoluteError;
            public List<IncludeIdentity> productionIncludes=new List<IncludeIdentity>();
            public List<CompilerMessage> compilerMessages=new List<CompilerMessage>();
            public List<Row> fixtures=new List<Row>();
        }

        [MenuItem("HoShader/Endfield/Run production secondary specular GPU checks")]
        public static void Run()
        {
            var report=new Report{startedUtc=DateTime.UtcNow.ToString("O"),unity=Application.unityVersion,
                api=SystemInfo.graphicsDeviceType.ToString(),device=SystemInfo.graphicsDeviceName,colorSpace=QualitySettings.activeColorSpace.ToString()};
            string root=Path.GetFullPath("TestResults/SecondarySpecularGpuChecks");
            string output=Path.Combine(root,DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ",CultureInfo.InvariantCulture));report.output=output;
            bool oldAsync=ShaderUtil.allowAsyncCompilation;string temporaryAssets=null;
            try
            {
                Directory.CreateDirectory(output);
                Require(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null&&SystemInfo.supportsComputeShaders,"A real compute-capable graphics device is required; -nographics is invalid.");
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(Package+"/Runtime/Shaders/EndfieldSecondarySpecular.hlsl");
                Require(package!=null&&!string.IsNullOrEmpty(package.resolvedPath),"Cannot resolve production UPM package.");
                string tools=Path.GetFullPath(Path.Combine(package.resolvedPath,"..","Tests~","ZMD_URP","Tools"));
                byte[] fixtureBytes=File.ReadAllBytes(Path.Combine(tools,FixtureFile));report.fixtureSha256=Hash(fixtureBytes);
                Require(report.fixtureSha256==FixtureHash,"Predeclared fixture bytes changed; do not replace expectations after GPU dispatch.");
                File.WriteAllBytes(Path.Combine(output,FixtureFile),fixtureBytes);
                var document=JsonUtility.FromJson<FixtureDocument>(Encoding.UTF8.GetString(fixtureBytes));
                ValidateDocument(document,report);
                byte[] computeBytes=File.ReadAllBytes(Path.Combine(tools,WrapperFile));report.computeSourceSha256=Hash(computeBytes);
                Require(report.computeSourceSha256==WrapperHash&&document.computeWrapperSha256==WrapperHash,"Predeclared compute wrapper changed.");
                File.WriteAllBytes(Path.Combine(output,"production-secondary-specular-checks.compute"),computeBytes);
                foreach(string include in new[]{"EndfieldSecondarySpecular.hlsl"})
                {
                    string path=Path.Combine(package.resolvedPath,"Runtime","Shaders",include);string hash=Hash(File.ReadAllBytes(path));
                    report.productionIncludes.Add(new IncludeIdentity{path=path,sha256=hash});
                    if(include=="EndfieldSecondarySpecular.hlsl")Require(hash==BindingHash,"Production dispatcher changed after fixture predeclaration.");
                }
                ShaderUtil.allowAsyncCompilation=false;
                temporaryAssets=AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldSecondarySpecularGpuChecks");Directory.CreateDirectory(temporaryAssets);
                string computePath=temporaryAssets+"/ProductionSecondarySpecularChecks.compute";File.WriteAllBytes(computePath,computeBytes);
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
                mutated=(Vector4[])actual.Clone();var tag=mutated[5];tag.w=0;mutated[5]=tag;
                report.comparatorNegativeControlsPassed=rejectsNaN&&!Compare(0,document.fixtures[0],mutated).passed;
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
                &&report.nonzeroAutoRimFixtureCount>=500&&report.nonzeroFaceRimFixtureCount>=100;
            try{Directory.CreateDirectory(output);string json=JsonUtility.ToJson(report,true);File.WriteAllText(Path.Combine(output,"secondary-specular-gpu-checks.json"),json);File.WriteAllText(Path.Combine(root,"secondary-specular-gpu-checks.json"),json);}
            catch(Exception error){report.passed=false;report.error=(report.error??"")+"\nReport write: "+error;}
            string summary="ZMD_SECONDARY_SPECULAR_GPU_CHECKS "+(report.passed?"PASS ":"FAIL ")+output+" scalarComparisons="+report.scalarComparisons+"/"+report.expectedScalarComparisons+" maxAbsError="+report.maximumAbsoluteError.ToString("R",CultureInfo.InvariantCulture)+" "+report.error;
            if(report.passed)Debug.Log(summary);else Debug.LogError(summary);
            if(Application.isBatchMode)EditorApplication.Exit(report.passed?0:1);
        }

        static void ValidateDocument(FixtureDocument document,Report report)
        {
            Require(document!=null&&document.schema=="endfield-secondary-specular-gpu-transport-v1"&&document.fixtureCount==FixtureCount&&document.fixtures?.Length==FixtureCount,"Unexpected source fixture schema/count.");
            Require(document.absoluteTolerance==Tolerance&&document.inputFloat4Stride==InputVectors&&document.outputFloat4Stride==OutputVectors,"Predeclared tolerance/stride changed.");
            Require(document.sourceFixtureSha256==OriginalFixtureHash&&document.productionBindingSha256==BindingHash,"Original source/production identity changed.");
            Require(document.sourcePrograms?.Length==8&&document.sourcePrograms.Select(s=>s.name).Distinct().Count()==8&&document.sourcePrograms.All(s=>s.sha256?.Length==64),"Original selected-program hash coverage changed.");
            report.originalSourceExpectationSha256=document.sourceFixtureSha256;report.fixtureCount=document.fixtures.Length;
            Require(document.fixtures.Select(f=>f.label).Distinct().Count()==FixtureCount,"Fixture labels are ambiguous.");
            foreach(var fixture in document.fixtures)
            {
                Require(fixture.input?.Length==InputVectors*4&&fixture.expected?.Length==ComparedComponents&&fixture.input.All(v=>Finite(v))&&fixture.expected.All(Finite),"Nonfinite or malformed declared fixture: "+fixture.label);
                if(fixture.expected.Take(3).Any(v=>Math.Abs(v)>1e-7))report.nonzeroAutoRimFixtureCount++;
                if(fixture.expected.Skip(12).Take(3).Any(v=>Math.Abs(v)>1e-7))report.nonzeroFaceRimFixtureCount++;
            }
        }
        static Vector4[] Dispatch(ComputeShader compute,Vector4[] inputs,Report report)
        {
            int kernel=compute.FindKernel("ValidateSecondary");Require(compute.IsSupported(kernel),"Production dispatcher kernel unsupported.");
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
            var tag=actual[offset+5];row.gpuWriteTagsValid=tag.x==index&&tag.y==FixtureCount-index&&tag.z==137.25f&&tag.w==-241.5f;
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
        static string Hash(byte[] bytes){using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");}
        static bool Finite(double value)=>!double.IsNaN(value)&&!double.IsInfinity(value);
        static void Require(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
    }
}
