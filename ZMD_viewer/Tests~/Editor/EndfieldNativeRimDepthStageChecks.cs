#pragma warning disable CS0649 // Source contract DTOs.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Original513 vertices versus Runtime stage vertex arithmetic.
    /// RunProduction never loads, renders or saves a scene, nor exits the editor.</summary>
    public static class EndfieldNativeRimDepthStageChecks
    {
        const string Output="TestResults/ArdeliaFurSource/StageDepth";
        const string Fixture=Output+"/stage53-54-depth-asset-contract.json";
        const string Production="../../../ZMD_URP/Runtime/Shaders/EndfieldNativeRimDepth.hlsl";
        const string ProbeName="Hidden/HoShader/Endfield/Tests/NativeRimDepthStageChecks";
        [Serializable] sealed class Proof{public string path,sha256;public long bytes;}
        [Serializable] sealed class Window{public long offsetBytes;public int lengthBytes;public string windowSHA256;public Proof pool;}
        [Serializable] sealed class Program{public string runtimeHash;public Proof source;}
        [Serializable] sealed class Oracle
        {
            public Program vertexProgram,pixelProgram;
            public Proof allOriginalInstructionRelative,allOriginalInstructionPreJitterClip;
            public float[] sourceCameraOrigin;public float[][] sourceRelativeVP;
            public int instanceFlags,allVertexCount;
        }
        [Serializable] sealed class SavedMesh{public string positionFloat32SHA256,indexUInt16SHA256;public int vertexCount;}
        [Serializable] sealed class Draw
        {
            public int @event,indexCount;public string name;
            public Proof sourceMeshJson;public Window actualObjectCB,actualCameraCB,actualGlobalsCB;
            public float[][] sourceObjectToWorld;public Oracle originalVS;public SavedMesh savedUnityMesh;
        }
        [Serializable] sealed class Contract{public string schema;public bool passed;public Proof extractor;public Draw[] draws;}
        [Serializable] sealed class Mesh{public int m_VertexCount;public float[] positions;public int[] indices;}
        [Serializable] sealed class SourceRow
        {
            public int @event,vertices,indices;public string name,vertexSHA256,vertexFNV,pixelSHA256,pixelFNV;
            public string positionSHA256,relativeFixtureSHA256,preJitterFixtureSHA256,objectWindowSHA256,cameraWindowSHA256,globalsWindowSHA256;
        }
        [Serializable] sealed class Row
        {
            public string name;public int @event,vertex;public bool stateZero,passed;
            public Vector3 positionOS,expectedRelative,actualRelative;
            public Vector4 expectedPreJitterClip,actualProjection,actualStageVertex;
            public float relativeMaxError,projectionMaxError,stageVertexMaxError,stageVsProjectionMaxError;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-native-rim-depth-stage-production-cutpoints-v1";
            public string scope="Actual Runtime EndfieldRimDepthStageRelativePosition, EndfieldRimDepthProject and real EndfieldRimDepthStageVertex in a vertex shader, transported without interpolation to three native RGBAFloat MRT readbacks. Expected relative/prejitter clip arrays independently execute original Sphere53/Floor54 VS instruction slices over all513 captured/source POSITION values. Original DXBC SHA/FNV, source semantic JSON, physical CB window bytes and expected binary hashes are checked before drawing. Two state0 real StageVertex controls must output exact zero while pure cutpoints remain unchanged. Current preview no-TAA intentionally omits captured XY jitter; the original projection cutpoint before that jitter is compared. Does not rasterize original triangles, exercise cull/depth/stencil, validate producer matrix binding/current source-to-preview mapping, original game GPU refactoring or source pixels; no whole-stage/frame claim.";
            public string error,graphicsApi,fixtureSHA256,extractorSHA256,productionSHA256;
            public bool passed;public int draws,sourceVertices,stateZeroControls,rawFloatReadbacks;
            public float relativeMaximumError,projectionMaximumError,stageVertexMaximumError;
            public List<SourceRow> sources=new List<SourceRow>();public List<Row> rows=new List<Row>();
        }
        sealed class FieldsOnly:DefaultContractResolver
        {
            protected override IList<JsonProperty> CreateProperties(Type type,MemberSerialization memberSerialization)
                =>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Select(field=>base.CreateProperty(field,MemberSerialization.Fields)).ToList();
        }

        public static void RunProduction()
        {
            var report=new Report{graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            bool oldAsync=ShaderUtil.allowAsyncCompilation;Material material=null;CommandBuffer command=null;RenderTexture[] targets=null;
            var checkedProofs=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&SystemInfo.supportedRenderTargetCount>=3&&SystemInfo.supportsAsyncGPUReadback,"D3D11 three-MRT native float readback required.");
                Need(BitConverter.IsLittleEndian,"Source semantic/CB fixtures require little endian.");
                byte[] fixtureBytes=File.ReadAllBytes(Fixture);report.fixtureSHA256=Hash(fixtureBytes);
                var contract=JsonConvert.DeserializeObject<Contract>(System.Text.Encoding.UTF8.GetString(fixtureBytes));
                Need(contract?.schema=="endfield-ardelia-stage53-54-depth-asset-contract-v1"&&contract.passed&&contract.draws?.Length==2,"Regenerate the independent stage53/54 asset contract.");
                CheckProof(contract.extractor);report.extractorSHA256=contract.extractor.sha256;
                report.productionSHA256=Hash(File.ReadAllBytes(Production));
                var shader=Shader.Find(ProbeName);Need(shader!=null,"Stage the Runtime stage cutpoint probe shader.");
                ShaderUtil.allowAsyncCompilation=false;material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};ShaderUtil.CompilePass(material,0,true);CheckShader(shader);
                targets=Enumerable.Range(0,3).Select(_=>new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){hideFlags=HideFlags.HideAndDontSave,antiAliasing=1}).ToArray();
                foreach(var target in targets)Need(target.Create()&&target.graphicsFormat==GraphicsFormat.R32G32B32A32_SFloat,"Probe target must be native 128-bit RGBAFloat.");
                command=new CommandBuffer{name="Original513 source stage vertex cutpoints"};
                foreach(var draw in contract.draws.OrderBy(x=>x.@event))
                {
                    Need(draw.@event==53||draw.@event==54,"Unexpected stage source event.");
                    int vertexCount=draw.@event==53?509:4,indexCount=draw.@event==53?2304:6;
                    string name=draw.@event==53?"SphereOutside":"CharFloorEffect";
                    string expectedVS=draw.@event==53?"c00d350fffbf007c":"b3d90b261d528645",expectedPS=draw.@event==53?"aba2414cfa1f268a":"3b49b70e0c131597";
                    string expectedVSSHA=draw.@event==53?"ea49772c611f653b18c70199bb0dfcea284ea1f0af795fd8defc9f4d8e6e2b57":"db743afbe58fe13bfbd28ba7c6a67fc0516b81629da671fcf5d15cb83c3f09a1";
                    string expectedPSSHA=draw.@event==53?"0f4dfe669d4642ddd48c29c571b24da0baf56e1d121f7ccd1c21a77b476f954a":"20b7caf186a6cfa565f2b6bfdd7505e25ca8960d0c4ea7370ad0bf1c2cad9154";
                    Need(draw.name==name&&draw.indexCount==indexCount&&draw.originalVS?.allVertexCount==vertexCount&&draw.originalVS.instanceFlags==0,"Source stage identity/count/rigid instance gate changed.");
                    ValidateProgram(draw.originalVS.vertexProgram,expectedVS,expectedVSSHA);ValidateProgram(draw.originalVS.pixelProgram,expectedPS,expectedPSSHA);
                    CheckProof(draw.sourceMeshJson);var mesh=JsonConvert.DeserializeObject<Mesh>(File.ReadAllText(draw.sourceMeshJson.path));
                    Need(mesh?.m_VertexCount==vertexCount&&mesh.positions?.Length==vertexCount*3&&mesh.indices?.Length==indexCount&&mesh.positions.All(float.IsFinite),"Original semantic POSITION/index fixture changed.");
                    string positionSHA=Hash(FloatBytes(mesh.positions));Need(EqualHash(positionSHA,draw.savedUnityMesh.positionFloat32SHA256)&&draw.savedUnityMesh.vertexCount==vertexCount,"Source float32 positions differ from independently checked asset/captured VB.");
                    var indexBytes=new byte[indexCount*2];for(int i=0;i<indexCount;i++){Need(mesh.indices[i]>=0&&mesh.indices[i]<vertexCount,"Source index outside semantic mesh.");Array.Copy(BitConverter.GetBytes((ushort)mesh.indices[i]),0,indexBytes,i*2,2);}
                    Need(EqualHash(Hash(indexBytes),draw.savedUnityMesh.indexUInt16SHA256),"Source UInt16 indices differ from the independent asset contract.");
                    byte[] objects=CheckWindow(draw.actualObjectCB),camera=CheckWindow(draw.actualCameraCB);CheckWindow(draw.actualGlobalsCB);
                    Need(objects.Length>=80&&BitConverter.ToUInt32(objects,76)==0&&camera.Length>=45*16,"Selected rigid instance/transform CB window changed.");
                    Matrix4x4 objectToSource=Columns(objects,0),projection=Columns(camera,32*16);
                    Vector4 origin=Vec(camera,44*16);
                    Need(MatrixError(objectToSource,Rows(draw.sourceObjectToWorld))==0&&MatrixError(projection,Rows(draw.originalVS.sourceRelativeVP))==0
                        &&origin.x==draw.originalVS.sourceCameraOrigin[0]&&origin.y==draw.originalVS.sourceCameraOrigin[1]&&origin.z==draw.originalVS.sourceCameraOrigin[2],"Contract values differ from their actual physical source CB fields.");
                    var relative=CheckFloats(draw.originalVS.allOriginalInstructionRelative,vertexCount*3);
                    var preJitter=CheckFloats(draw.originalVS.allOriginalInstructionPreJitterClip,vertexCount*4);
                    report.sources.Add(new SourceRow{@event=draw.@event,name=name,vertices=vertexCount,indices=indexCount,
                        vertexSHA256=expectedVSSHA,vertexFNV=expectedVS,pixelSHA256=expectedPSSHA,pixelFNV=expectedPS,positionSHA256=positionSHA,
                        relativeFixtureSHA256=draw.originalVS.allOriginalInstructionRelative.sha256,preJitterFixtureSHA256=draw.originalVS.allOriginalInstructionPreJitterClip.sha256,
                        objectWindowSHA256=draw.actualObjectCB.windowSHA256,cameraWindowSHA256=draw.actualCameraCB.windowSHA256,globalsWindowSHA256=draw.actualGlobalsCB.windowSHA256});
                    material.SetMatrix("_EndfieldRimDepthSourceObjectToWorld",objectToSource);material.SetMatrix("_EndfieldRimDepthStageRelativeVP",projection);
                    material.SetVector("_EndfieldRimDepthSourceCameraOrigin",origin);
                    for(int i=0;i<vertexCount;i++)
                    {
                        DrawVertex(i,false);report.sourceVertices++;
                    }
                    DrawVertex(0,true);report.stateZeroControls++;

                    void DrawVertex(int i,bool zero)
                    {
                        material.SetVector("_ProbeSourcePosition",new Vector4(mesh.positions[i*3],mesh.positions[i*3+1],mesh.positions[i*3+2],1));
                        material.SetVector("_EndfieldRimDepthStageState",zero?Vector4.zero:new Vector4(1,0,0,0));
                        command.Clear();command.SetRenderTarget(targets.Select(x=>new RenderTargetIdentifier(x)).ToArray(),new RenderTargetIdentifier(BuiltinRenderTextureType.None));
                        command.SetViewport(new Rect(0,0,1,1));command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);
                        Graphics.ExecuteCommandBuffer(command);report.draws++;CheckShader(shader);
                        var values=new Vector4[3];
                        for(int m=0;m<3;m++)
                        {
                            var request=AsyncGPUReadback.Request(targets[m],0);request.WaitForCompletion();
                            Need(request.done&&!request.hasError&&request.GetData<byte>().Length==16,"Native RGBAFloat cutpoint readback failed.");
                            var data=request.GetData<float>();Need(data.Length==4,"RGBAFloat readback physical stride changed.");
                            values[m]=new Vector4(data[0],data[1],data[2],data[3]);Need(Finite(values[m]),"Nonfinite native stage diagnostic output.");report.rawFloatReadbacks++;
                        }
                        var expectedRelative=new Vector3(relative[i*3],relative[i*3+1],relative[i*3+2]);
                        var expectedClip=new Vector4(preJitter[i*4],preJitter[i*4+1],preJitter[i*4+2],preJitter[i*4+3]);
                        var row=new Row{name=name+"-vertex"+i+(zero?"-state0":""),@event=draw.@event,vertex=i,stateZero=zero,
                            positionOS=new Vector3(mesh.positions[i*3],mesh.positions[i*3+1],mesh.positions[i*3+2]),expectedRelative=expectedRelative,
                            actualRelative=(Vector3)values[0],expectedPreJitterClip=expectedClip,actualProjection=values[1],actualStageVertex=values[2],
                            relativeMaxError=VectorError(values[0],new Vector4(expectedRelative.x,expectedRelative.y,expectedRelative.z,0)),
                            projectionMaxError=VectorError(values[1],expectedClip),stageVertexMaxError=VectorError(values[2],zero?Vector4.zero:expectedClip),
                            stageVsProjectionMaxError=zero?0:VectorError(values[2],values[1])};
                        report.rows.Add(row);
                        Need(values[0].w==0,"Relative cutpoint transport added a fourth component.");
                        Need(row.relativeMaxError<=4e-6f&&row.projectionMaxError<=1.6e-5f,"Original VS relative/projection cutpoint mismatch: "+row.name+" relative="+row.relativeMaxError.ToString("R")+" clip="+row.projectionMaxError.ToString("R"));
                        Need(zero?values[2].Equals(Vector4.zero):row.stageVertexMaxError<=1.6e-5f&&row.stageVsProjectionMaxError==0,"Actual Runtime StageVertex gate/caller differs: "+row.name);
                        row.passed=true;report.relativeMaximumError=Mathf.Max(report.relativeMaximumError,row.relativeMaxError);
                        report.projectionMaximumError=Mathf.Max(report.projectionMaximumError,row.projectionMaxError);report.stageVertexMaximumError=Mathf.Max(report.stageVertexMaximumError,row.stageVertexMaxError);
                    }
                }
                Need(report.sourceVertices==513&&report.stateZeroControls==2&&report.draws==515&&report.rawFloatReadbacks==1545,"The frozen all513 source+two actual state0 sequence changed.");
                report.passed=true;Debug.Log("ZMD_NATIVE_RIM_DEPTH_STAGE_PASS draws="+report.draws+" relativeMax="+report.relativeMaximumError.ToString("R")+" clipMax="+report.projectionMaximumError.ToString("R"));

                void ValidateProgram(Program source,string fnv,string sha)
                {
                    Need(source?.runtimeHash==fnv&&EqualHash(source.source.sha256,sha),"Exact source stage program identity changed.");CheckProof(source.source);
                    byte[] code=File.ReadAllBytes(source.source.path);Need(code.Length>=4&&code[0]==68&&code[1]==88&&code[2]==66&&code[3]==67&&FNV(code)==fnv,"Original stage DXBC SHA/FNV does not match selected captured runtime program.");
                }
                void CheckProof(Proof value)
                {
                    Need(value!=null&&!string.IsNullOrWhiteSpace(value.path)&&!string.IsNullOrWhiteSpace(value.sha256),"Missing immutable source/fixture proof.");
                    string path=Path.GetFullPath(value.path);
                    Need(File.Exists(path),"Source/fixture missing: "+path);
                    // Capture aliases are Windows links. Check the bytes we
                    // actually hash/read, rather than link-entry metadata.
                    byte[] originalBytes=File.ReadAllBytes(path);
                    Need(originalBytes.LongLength==value.bytes,"Source/fixture length changed: "+path
                        +" expected="+value.bytes+" actual="+originalBytes.LongLength);
                    if(!checkedProofs.TryGetValue(path,out string sha)){sha=Hash(originalBytes);checkedProofs.Add(path,sha);}
                    Need(EqualHash(sha,value.sha256),"Source/fixture hash changed: "+path);
                }
                byte[] CheckWindow(Window window)
                {
                    Need(window!=null&&window.offsetBytes>=0&&window.lengthBytes>0,"Missing physical source CB window.");CheckProof(window.pool);
                    Need(window.offsetBytes+window.lengthBytes<=window.pool.bytes,"Physical CB window exceeds its original pool.");var bytes=new byte[window.lengthBytes];
                    using(var stream=File.OpenRead(window.pool.path)){stream.Seek(window.offsetBytes,SeekOrigin.Begin);int done=0;while(done<bytes.Length){int count=stream.Read(bytes,done,bytes.Length-done);Need(count>0,"Physical CB pool truncated.");done+=count;}}
                    Need(EqualHash(Hash(bytes),window.windowSHA256),"Physical source CB window hash changed.");return bytes;
                }
                float[] CheckFloats(Proof proof,int count)
                {
                    CheckProof(proof);byte[] bytes=File.ReadAllBytes(proof.path);Need(bytes.Length==count*4,"Original instruction fixture float count changed.");
                    var values=new float[count];Buffer.BlockCopy(bytes,0,values,0,bytes.Length);Need(values.All(float.IsFinite),"Nonfinite source instruction fixture.");return values;
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                ShaderUtil.allowAsyncCompilation=oldAsync;command?.Release();if(material!=null)Object.DestroyImmediate(material);
                if(targets!=null)foreach(var target in targets)if(target!=null){target.Release();Object.DestroyImmediate(target);}
                Directory.CreateDirectory(Output);File.WriteAllText(Output+"/stage-production-kernel-gpu.json",JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnly()}));
            }
        }
        static Matrix4x4 Columns(byte[] bytes,int offset){var m=new Matrix4x4();for(int c=0;c<4;c++)m.SetColumn(c,Vec(bytes,offset+c*16));return m;}
        static Matrix4x4 Rows(float[][] rows){Need(rows?.Length==4&&rows.All(x=>x?.Length==4),"Source fixture matrix must contain four rows.");var m=new Matrix4x4();for(int r=0;r<4;r++)m.SetRow(r,new Vector4(rows[r][0],rows[r][1],rows[r][2],rows[r][3]));return m;}
        static Vector4 Vec(byte[] bytes,int offset)=>new Vector4(BitConverter.ToSingle(bytes,offset),BitConverter.ToSingle(bytes,offset+4),BitConverter.ToSingle(bytes,offset+8),BitConverter.ToSingle(bytes,offset+12));
        static byte[] FloatBytes(float[] values){var bytes=new byte[values.Length*4];Buffer.BlockCopy(values,0,bytes,0,bytes.Length);return bytes;}
        static string Hash(byte[] values){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(values)).Replace("-","").ToLowerInvariant();}
        static string FNV(byte[] values){ulong hash=0;unchecked{foreach(byte v in values)hash=(hash*1099511628211UL)^v;}return hash.ToString("x16");}
        static bool EqualHash(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        static float VectorError(Vector4 a,Vector4 b){float e=0;for(int i=0;i<4;i++)e=Mathf.Max(e,Mathf.Abs(a[i]-b[i]));return e;}
        static float MatrixError(Matrix4x4 a,Matrix4x4 b){float e=0;for(int i=0;i<16;i++)e=Mathf.Max(e,Mathf.Abs(a[i]-b[i]));return e;}
        static bool Finite(Vector4 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)&&float.IsFinite(v.w);
        static void CheckShader(Shader shader){var errors=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").Select(x=>x.file+":"+x.line+": "+x.message).ToArray();Need(errors.Length==0,string.Join("\n",errors));}
        static void Need(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
    }
}
