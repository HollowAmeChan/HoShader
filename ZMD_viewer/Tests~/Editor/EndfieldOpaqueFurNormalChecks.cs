using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Opaque Fur01 source normal contract; no Fur keyword or light-profile dependency.</summary>
    public static class EndfieldOpaqueFurNormalChecks
    {
        const string OpaqueSource = "42749db70cefa084520d48d676491aede57d4bc98b785440229e7d0bb3f15f1d";
        const string ShellSource = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9";
        const string SourceMeshPath = "Assets/EndfieldLocal/Ardelia/Meshes/S_actor_ardelia_fur_01_lod0_20.asset";
        const string FixturePath = "TestResults/ArdeliaFurSource/opaque-fur-normal-source-audit.json";
        const string OutputPath = "TestResults/ArdeliaFurSource/opaque-fur-normal-gpu.json";
        const int Size = 8;
        const float Tolerance = 2e-6f;

        [Serializable] sealed class Proof { public string path, sha256; }
        [Serializable] sealed class Fixture
        { public bool mapped,frontFace; public float[] normal,tangent,packed,expected; public float scale,frontBackFactor,backFaceNormalFlip; }
        [Serializable] sealed class Document
        { public string schema; public bool passed; public Proof opaquePS,shellPS; public Fixture[] fixtures; }
        [Serializable] sealed class Row
        {
            public string kind;
            public int fixture,frame,winding,pixels;
            public float nativeIllumination,bumpScale,backFaceNormalFlip,frontBackFactor,error;
            public Vector4 actual,expected;
            public bool passed;
        }
        [Serializable] sealed class Frame
        {
            public int frame,winding;
            public int[] sourceVertexOrdinals;
            public float backFaceNormalFlip,minNormalLength,minTangentLength;
            public Vector4 centerRawNormalAndFacing,centerRawTangent;
        }
        [Serializable] sealed class Report
        {
            public bool passed,sourceBC7SRGBPreserved,furKeywordDisabled,nativeStateValid;
            public string graphicsApi,colorSpace,fixtureSchema,fixtureSHA256,sourceMesh,sourceMeshSHA256;
            public int functionDraws,forwardDraws,frameProbeDraws,legacyEncodingControls,checkedPixels;
            public float maxFunctionError,maxForwardError,maxLegacyEncodingError,maxReferenceKernelFixtureError,minRawNormalLength=1,minRawTangentLength=1;
            public List<Row> rows=new List<Row>();
            public List<Frame> frames=new List<Frame>();
            public string scope="Opaque Cloth normal path, never _CHARACTER_FUR: 180 hash-locked original-PS injected decoded samples/raw TBN/face fixtures, each native-light setting0/1. Actual Character ForwardLit DebugMode2 uses three transient triangles with N/T from the restored Ardelia Fur mesh, both windings and flip0/.65, source scale.54 and five decoded1x1 RGBAFloat samples. Two probes share production EndfieldVertex and observe raw N/T and face only; a separately written CPU reference in original operation order produces per-pixel expectations and is first checked against all180 original-instruction fixtures. This validates real nonunit raster interpolation and normal-gate independence, not captured BC7 filtering, original VS/skinning, full scene lighting or final-frame parity.";
        }

        public static void RunBatch()
        { try { Run();EditorApplication.Exit(0); } catch(Exception e) { Debug.LogException(e);EditorApplication.Exit(1); } }

        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use the original Viewer D3D11 device.");
            Need(QualitySettings.activeColorSpace==ColorSpace.Linear,"Decoded normal samples require a Linear project.");
            Need(string.Equals(Path.GetFullPath(Application.dataPath).TrimEnd('/','\\'),
                Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject/Assets").TrimEnd('/','\\'),
                StringComparison.OrdinalIgnoreCase),"Use the sole original Viewer project.");
            var data=JsonUtility.FromJson<Document>(File.ReadAllText(FixturePath));
            Need(data?.passed==true && data.schema=="endfield-ardelia-opaque-fur-normal-source-v1"
                &&data.fixtures?.Length==180 &&data.opaquePS?.sha256==OpaqueSource &&data.shellPS?.sha256==ShellSource
                &&Hash(data.opaquePS.path)==OpaqueSource &&Hash(data.shellPS.path)==ShellSource,"Original opaque/shell source fixtures changed.");
            var report=new Report {graphicsApi=SystemInfo.graphicsDeviceType.ToString(),colorSpace=QualitySettings.activeColorSpace.ToString(),
                fixtureSchema=data.schema,fixtureSHA256=Hash(FixturePath),sourceMesh=SourceMeshPath,sourceMeshSHA256=Hash(SourceMeshPath)};
            foreach(var fixture in data.fixtures)
            {
                Vector3 actual=Reference(V3(fixture.normal),V(fixture.tangent),V(fixture.packed),fixture.scale,fixture.frontBackFactor);
                report.maxReferenceKernelFixtureError=Mathf.Max(report.maxReferenceKernelFixtureError,Error(actual,V3(fixture.expected)));
            }
            Need(report.maxReferenceKernelFixtureError<=Tolerance,"Independent scalar reference disagrees with original instruction fixtures.");

            Shader probeShader=Shader.Find("Hidden/HoShader/Endfield/Tests/OpaqueFurNormal");
            Shader characterShader=Shader.Find("HoShader/Endfield/URP/Character");
            Need(probeShader!=null&&probeShader.isSupported&&characterShader!=null&&characterShader.isSupported,"Production/probe shader missing.");
            var probe=new Material(probeShader){hideFlags=HideFlags.HideAndDontSave};
            var material=new Material(characterShader){hideFlags=HideFlags.HideAndDontSave};
            var bump=FloatTexture(1,1);var white=FloatTexture(1,1);white.SetPixel(0,0,Color.white);white.Apply(false,false);
            var readback=FloatTexture(Size,Size);
            var target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)
            {name="Transient opaque source normal contract",hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point};
            var mesh=new Mesh {name="Transient restored Ardelia N/T triangle",hideFlags=HideFlags.HideAndDontSave};
            mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(3,-1,0),new Vector3(-1,3,0)};
            mesh.uv=new[]{Vector2.zero,Vector2.zero,Vector2.zero};mesh.uv2=new[]{Vector2.zero,Vector2.zero,Vector2.zero};
            mesh.triangles=new[]{0,1,2};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*100);
            var command=new CommandBuffer {name="Opaque source normal independent-light GPU validation"};
            var oldVectors=new Dictionary<string,Vector4>();var oldFloats=new Dictionary<string,float>();
            var vectors=new Dictionary<string,Vector4>();var floats=new Dictionary<string,float>();
            Matrix4x4 oldView=Shader.GetGlobalMatrix("unity_MatrixV"),oldProjection=Shader.GetGlobalMatrix("glstate_matrix_projection");
            RenderTexture oldTarget=RenderTexture.active;bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSrgb=GL.sRGBWrite;
            try
            {
                Need(target.Create(),"RGBAFloat target failed.");ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;
                var source=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EndfieldLocal/Ardelia/SourceTextures/T_actor_ardelia_fur_04_D.asset");
                Need(source!=null&&source.width==512&&source.height==512&&source.mipmapCount==10&&source.format==TextureFormat.BC7
                    &&GraphicsFormatUtility.IsSRGBFormat(source.graphicsFormat),"Source t16 must retain BC7 sRGB512/10mip.");
                report.sourceBC7SRGBPreserved=true;
                ConfigureMaterial();int forward=material.FindPass("ForwardLit");Need(forward>=0,"ForwardLit missing.");
                report.furKeywordDisabled=!material.IsKeywordEnabled("_CHARACTER_FUR")&&!probe.IsKeywordEnabled("_CHARACTER_FUR");
                Need(report.furKeywordDisabled,"Opaque normal test must never select shell geometry.");
                SetVector("_WorldSpaceCameraPos",new Vector4(0,0,2,1));SetVector("_MainLightPosition",new Vector4(0,0,1,0));
                SetVector("_MainLightColor",Vector4.one);SetVector("_EndfieldNativeSurfaceSampling",new Vector4(1,-1,0,0));
                foreach(string name in new[]{"_EndfieldNativeMipBias","_GlobalMipBias","_EndfieldExternalFlags","_EndfieldPunctualState",
                    "_EndfieldPunctualResources","_EndfieldForcedSceneShadow","_AdditionalLightsCount"})SetVector(name,Vector4.zero);
                SetVector("_EndfieldIlluminationState",new Vector4(1,0,0,0));
                for(int i=0;i<17;i++)SetVector("_EndfieldCharacterParams"+i,Vector4.zero);
                SetVector("_EndfieldCharacterParams1",new Vector4(0,0,0,1));SetVector("_EndfieldCharacterParams11",new Vector4(0,0,1,0));
                SetVector("_EndfieldCharacterParams12",new Vector4(1,0,0,0));SetVector("_EndfieldSceneEnvironment0",Vector4.one);
                SetVector("_EndfieldSceneExposure",Vector4.one);SetVector("_EndfieldSceneAutoIVMain",Vector4.zero);
                foreach(string name in new[]{"_EndfieldFurRoleShadowValid","_EndfieldIlluminationScreenMaskValid","_EndfieldHairTShadowInputsValid",
                    "_EndfieldSecondaryCharacterShadowValid","_EndfieldCharacterCubemapValid"})SetFloat(name,0);
                report.nativeStateValid=true;
                for(int pass=0;pass<4;pass++)ShaderUtil.CompilePass(probe,pass,true);
                ShaderUtil.CompilePass(material,forward,true);CheckShaders();
                probe.SetTexture("_BumpMap",bump);probe.SetFloat("_MaterialType",1);probe.SetFloat("_NormalEncoding",1);probe.SetFloat("_UseBumpMap",1);
                for(int i=0;i<data.fixtures.Length;i++)
                {
                    Fixture f=data.fixtures[i];SetTexel(V(f.packed));probe.SetVector("_ProbeRawNormal",V(f.normal));
                    probe.SetVector("_ProbeRawTangent",V(f.tangent));probe.SetFloat("_ProbeFrontBackFactor",f.frontBackFactor);probe.SetFloat("_BumpScale",f.scale);
                    foreach(float illumination in new[]{0f,1f})
                    {
                        probe.SetFloat("_NativeIllumination",illumination);Color[] pixels=Draw(probe,0,true);
                        Vector4 expected=V(f.expected);expected.w=1;float error=PixelError(pixels,_=>expected);
                        report.rows.Add(new Row{kind="function",fixture=i,frame=-1,pixels=pixels.Length,nativeIllumination=illumination,
                            bumpScale=f.scale,frontBackFactor=f.frontBackFactor,error=error,actual=pixels[Size*Size/2],expected=expected,passed=error<=Tolerance});
                        report.maxFunctionError=Mathf.Max(report.maxFunctionError,error);report.functionDraws++;
                    }
                }
                // SourcePacked encoding1 is the only changed selection. Keep
                // Unity encoding0 on its old sampler/decode/normalized-TBN path.
                probe.SetFloat("_NormalEncoding",0);
                foreach(Fixture f in data.fixtures.Where(x=>(x.scale==.54f||x.scale==2.12f)
                    &&x.frontBackFactor>0&&x.frontBackFactor<.99f&&Exact(x.packed,.45f,.61f,.23f,.8f)))
                {
                    SetTexel(V(f.packed));probe.SetVector("_ProbeRawNormal",V(f.normal));probe.SetVector("_ProbeRawTangent",V(f.tangent));
                    probe.SetFloat("_ProbeFrontBackFactor",f.frontBackFactor);probe.SetFloat("_BumpScale",f.scale);
                    foreach(float illumination in new[]{0f,1f})
                    {
                        probe.SetFloat("_NativeIllumination",illumination);Color[] expected=Draw(probe,3,true),pixels=Draw(probe,0,true);
                        float error=PixelError(pixels,i=>expected[i]);report.maxLegacyEncodingError=Mathf.Max(report.maxLegacyEncodingError,error);
                        report.rows.Add(new Row{kind="legacyUnityEncoding",fixture=-1,frame=-1,pixels=pixels.Length,nativeIllumination=illumination,
                            bumpScale=f.scale,frontBackFactor=f.frontBackFactor,error=error,actual=pixels[Size*Size/2],expected=expected[Size*Size/2],passed=error<=Tolerance});
                        report.legacyEncodingControls++;
                    }
                }
                Need(report.legacyEncodingControls==12,"Expected twelve independent Unity encoding0 controls.");
                probe.SetFloat("_NormalEncoding",1);
                Mesh sourceMesh=AssetDatabase.LoadAssetAtPath<Mesh>(SourceMeshPath);
                Need(sourceMesh!=null&&sourceMesh.isReadable&&sourceMesh.vertexCount>475,"Restored source Fur mesh missing/unreadable.");
                Vector3[] normals=sourceMesh.normals;Vector4[] tangents=sourceMesh.tangents;
                Need(normals.Length==sourceMesh.vertexCount&&tangents.Length==sourceMesh.vertexCount,"Restored source N/T incomplete.");
                int[][] ordinalControls={new[]{0,158,317},new[]{20,180,400},new[]{55,236,475}};
                Vector4[] texels=data.fixtures.Where(x=>x.scale==.54f&&x.frontBackFactor==1&&Exact(x.normal,0,0,1))
                    .Select(x=>V(x.packed)).ToArray();Need(texels.Length==5,"Expected five source .54 normal controls.");
                for(int frame=0;frame<ordinalControls.Length;frame++)
                {
                    int[] ordinals=ordinalControls[frame];mesh.normals=ordinals.Select(i=>normals[i]).ToArray();mesh.tangents=ordinals.Select(i=>tangents[i]).ToArray();
                    for(int winding=0;winding<2;winding++)foreach(float flip in new[]{0f,.65f})
                    {
                        mesh.triangles=winding==0?new[]{0,1,2}:new[]{0,2,1};probe.SetFloat("_BackFaceNormalFlip",flip);material.SetFloat("_BackFaceNormalFlip",flip);
                        Color[] rawN=Draw(probe,1,false),rawT=Draw(probe,2,false);report.frameProbeDraws+=2;
                        float nLength=rawN.Min(p=>new Vector3(p.r,p.g,p.b).magnitude),tLength=rawT.Min(p=>new Vector3(p.r,p.g,p.b).magnitude);
                        report.minRawNormalLength=Mathf.Min(report.minRawNormalLength,nLength);report.minRawTangentLength=Mathf.Min(report.minRawTangentLength,tLength);
                        report.frames.Add(new Frame{frame=frame,winding=winding,sourceVertexOrdinals=ordinals,backFaceNormalFlip=flip,
                            minNormalLength=nLength,minTangentLength=tLength,centerRawNormalAndFacing=rawN[Size*Size/2],centerRawTangent=rawT[Size*Size/2]});
                        foreach(Vector4 texel in texels)
                        {
                            SetTexel(texel);material.SetFloat("_BumpScale",.54f);
                            foreach(float illumination in new[]{0f,1f})
                            {
                                material.SetFloat("_NativeIllumination",illumination);Color[] pixels=Draw(material,forward,false);
                                Vector4 Expected(int pixel){Color n=rawN[pixel],t=rawT[pixel];Vector3 value=Reference(new Vector3(n.r,n.g,n.b),t,texel,.54f,n.a);
                                    return new Vector4(value.x*.5f+.5f,value.y*.5f+.5f,value.z*.5f+.5f,1);}
                                float error=PixelError(pixels,Expected);report.rows.Add(new Row{kind="actualForward",fixture=-1,frame=frame,winding=winding,
                                    pixels=pixels.Length,nativeIllumination=illumination,bumpScale=.54f,backFaceNormalFlip=flip,frontBackFactor=rawN[0].a,
                                    error=error,actual=pixels[Size*Size/2],expected=Expected(Size*Size/2),passed=error<=Tolerance});
                                report.maxForwardError=Mathf.Max(report.maxForwardError,error);report.forwardDraws++;
                            }
                        }
                    }
                }
                report.passed=report.furKeywordDisabled&&report.sourceBC7SRGBPreserved&&report.nativeStateValid&&report.functionDraws==360
                    &&report.forwardDraws==120&&report.frameProbeDraws==24&&report.legacyEncodingControls==12
                    &&report.minRawNormalLength<.999f&&report.minRawTangentLength<.999f
                    &&report.rows.TrueForAll(x=>x.passed);
                File.WriteAllText(OutputPath,JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_OPAQUE_FUR_NORMAL passed={report.passed} function={report.functionDraws} forward={report.forwardDraws} rawProbes={report.frameProbeDraws} maxFunction={report.maxFunctionError:R} maxForward={report.maxForwardError:R}");
                Need(report.passed,"Opaque source normal differs, or raw interpolation controls are insufficient.");
            }
            finally
            {
                try {command.Clear();command.SetViewProjectionMatrices(oldView,oldProjection);Graphics.ExecuteCommandBuffer(command);}
                finally
                {
                    foreach(var p in oldVectors)Shader.SetGlobalVector(p.Key,p.Value);foreach(var p in oldFloats)Shader.SetGlobalFloat(p.Key,p.Value);
                    ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSrgb;RenderTexture.active=oldTarget;
                    command.Release();target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(readback);Object.DestroyImmediate(mesh);
                    Object.DestroyImmediate(bump);Object.DestroyImmediate(white);Object.DestroyImmediate(probe);Object.DestroyImmediate(material);
                }
            }
            void SetTexel(Vector4 value){bump.SetPixel(0,0,new Color(value.x,value.y,value.z,value.w));bump.Apply(false,false);}
            void SetVector(string name,Vector4 value){if(!oldVectors.ContainsKey(name))oldVectors[name]=Shader.GetGlobalVector(name);vectors[name]=value;}
            void SetFloat(string name,float value){if(!oldFloats.ContainsKey(name))oldFloats[name]=Shader.GetGlobalFloat(name);floats[name]=value;}
            void CheckShaders(){foreach(Shader shader in new[]{probeShader,characterShader})foreach(var message in ShaderUtil.GetShaderMessages(shader))
                Need(message.severity.ToString()!="Error",message.file+":"+message.line+" "+message.message);}
            Color[] Draw(Material drawMaterial,int pass,bool procedural)
            {
                command.Clear();command.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.identity);
                foreach(var p in vectors)command.SetGlobalVector(p.Key,p.Value);foreach(var p in floats)command.SetGlobalFloat(p.Key,p.Value);
                command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,Size,Size));command.ClearRenderTarget(true,true,new Color(float.NaN,float.NaN,float.NaN,float.NaN),1);
                if(procedural)command.DrawProcedural(Matrix4x4.identity,drawMaterial,pass,MeshTopology.Triangles,3,1);
                else command.DrawMesh(mesh,Matrix4x4.identity,drawMaterial,0,pass);
                Graphics.ExecuteCommandBuffer(command);CheckShaders();RenderTexture.active=target;
                readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply(false,false);Color[] pixels=readback.GetPixels();
                foreach(Color pixel in pixels)for(int c=0;c<4;c++)Need(float.IsFinite(pixel[c]),"Nonfinite or uncovered opaque normal pixel.");
                report.checkedPixels+=pixels.Length;return pixels;
            }
            void ConfigureMaterial()
            {
                material.SetTexture("_BaseMap",white);material.SetTexture("_PackedMap",white);material.SetTexture("_BumpMap",bump);
                material.SetVector("_BaseMap_ST",new Vector4(1,1,0,0));
                foreach(string name in new[]{"_UseCharacterFur","_FurDyeEnable","_EnableCharacterVFX","_UsePackedMap","_UseSpecBumpMap","_UseDiffRamp","_UseSpecRamp",
                    "_SkinLutStrength","_AlphaClip","_ForwardAlphaClip","_ReceiveShadows","_ExternalSelfShadow","_ExternalScreenRim","_ExternalHairShadow","_ExternalGI",
                    "_Metallic","_DirectIntensity","_IndirectIntensity","_OcclusionStrength","_ZWrite","_Surface"})material.SetFloat(name,0);
                material.SetFloat("_MaterialType",1);material.SetFloat("_NormalEncoding",1);material.SetFloat("_UseBumpMap",1);material.SetFloat("_DebugMode",2);
                material.SetFloat("_Roughness",1);material.SetFloat("_RenderStateMode",1);material.SetFloat("_Cull",(float)CullMode.Off);
                material.SetFloat("_ZTest",(float)CompareFunction.Always);material.SetFloat("_SrcBlend",(float)BlendMode.One);material.SetFloat("_DstBlend",(float)BlendMode.Zero);
                material.SetFloat("_AlphaSrcBlend",(float)BlendMode.One);material.SetFloat("_AlphaDstBlend",(float)BlendMode.Zero);
                foreach(string keyword in new[]{"_CHARACTER_FUR","_CHARACTER_FUR_DYE","_CHARACTER_VFX_SPECIAL","_SURFACE_TYPE_TRANSPARENT","_CLEARCOAT","_SILK_STOCKINGS",
                    "_STROKE_ON","_SPECULAR_LINE","_EMOTION_MAP","_HIGHLIGHT_MAP"})material.DisableKeyword(keyword);
            }
        }

        // Independent reduction of opaque PS643 normal instructions113-121,
        // 126-138. Its result is checked against all180 original VM fixtures
        // before it is used with observed production-VS raster interpolants.
        static Vector3 Reference(Vector3 n,Vector4 t,Vector4 packed,float scale,float facing)
        {
            float x=packed.x*packed.w;x=x*2-1;float y=packed.y*2-1;
            float length=x*x+y*y;float z=Mathf.Sqrt(1-Mathf.Min(length,1));z=Mathf.Max(z,1e-16f);x*=scale;y*=scale;
            Vector3 b=new Vector3(n.y*t.z-n.z*t.y,n.z*t.x-n.x*t.z,n.x*t.y-n.y*t.x)*t.w;
            Vector3 v=y*b;v=new Vector3(x*t.x+v.x,x*t.y+v.y,x*t.z+v.z);
            v=new Vector3(z*n.x+v.x,z*n.y+v.y,z*n.z+v.z);
            float squared=v.x*v.x+v.y*v.y+v.z*v.z;float inverse=1/Mathf.Sqrt(Mathf.Max(squared,1.17549435e-38f));
            v*=inverse;return v*facing;
        }
        static float PixelError(Color[] pixels,Func<int,Vector4> expected){float e=0;for(int i=0;i<pixels.Length;i++){Vector4 value=expected(i);for(int c=0;c<4;c++)e=Mathf.Max(e,Mathf.Abs(pixels[i][c]-value[c]));}return e;}
        static float Error(Vector3 a,Vector3 b)=>Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y),Mathf.Abs(a.z-b.z));
        static bool Exact(float[] v,params float[] expected)=>v!=null&&v.SequenceEqual(expected);
        static Vector3 V3(float[] v)=>new Vector3(v[0],v[1],v[2]);
        static Vector4 V(float[] v)=>new Vector4(v[0],v[1],v[2],v.Length>3?v[3]:0);
        static Texture2D FloatTexture(int w,int h)=>new Texture2D(w,h,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        static string Hash(string path){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
    }
}
