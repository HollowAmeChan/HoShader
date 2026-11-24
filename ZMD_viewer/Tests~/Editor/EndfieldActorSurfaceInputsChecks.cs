using System;
using System.Collections.Generic;
using System.IO;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldActorSurfaceInputsChecks
    {
        [Serializable] sealed class Row
        { public string name; public Vector4 actual, expected; public float maxError; }
        [Serializable] sealed class Report
        {
            public bool passed;
            public int apiAssertions, ownershipAssertions;
            public string scope = "Production surface-bias resolver and implicit texture sampling on synthetic mip sentinels. Independent actor/profile/camera/URP precedence, public API finite/clear behavior, real renderer and existing material-index MPB ownership and publisher lifecycle. Does not establish original BC7 content, residency or complete material/frame parity.";
            public List<Row> rows = new List<Row>();
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Use the sole Viewer project on D3D11.");
            var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/ActorSurfaceInputs");
            Need(shader != null && shader.isSupported, "Import EndfieldActorSurfaceInputsChecks.shader.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            ShaderUtil.CompilePass(material, 0, true);
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                Need(message.severity.ToString() != "Error", message.message);
            var texture = Sentinel();
            var mesh = new Mesh { name = "Surface input diagnostic triangle", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = new[] { new Vector3(-1,-1,0), new Vector3(-1,3,0), new Vector3(3,-1,0) };
            mesh.subMeshCount = 2; mesh.SetTriangles(new[] { 0,1,2 }, 0); mesh.SetTriangles(new[] { 0,1,2 }, 1);
            var target = new RenderTexture(16,16,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var pixels = new Texture2D(16,16,TextureFormat.RGBAFloat,false,true);
            var command = new CommandBuffer { name = "Independent actor surface input transport controls" };
            var actor = new GameObject("Surface input ownership diagnostic") { hideFlags = HideFlags.HideAndDontSave };
            actor.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = actor.AddComponent<MeshRenderer>(); renderer.sharedMaterials = new[] { material, material };
            var surface = actor.AddComponent<EndfieldSurfaceInputsPublisher>();
            var illumination = actor.AddComponent<EndfieldIlluminationPublisher>();
            var profile = ScriptableObject.CreateInstance<EndfieldIlluminationProfile>();
            profile.hideFlags = HideFlags.HideAndDontSave;
            var oldTarget = RenderTexture.active;
            string[] globals = { "_EndfieldActorSurfaceSampling", "_EndfieldNativeSurfaceSampling", "_EndfieldNativeMipBias", "_GlobalMipBias" };
            var oldGlobals = Array.ConvertAll(globals, Shader.GetGlobalVector);
            var report = new Report();
            var block = new MaterialPropertyBlock();
            var read = new MaterialPropertyBlock();
            try
            {
                target.Create(); material.SetTexture("_ProbeTexture", texture);
                material.SetFloat("_ProbeScale", Mathf.Pow(2,3.25f)/64f);
                material.SetFloat("_ProbeNative", 1);
                foreach (string name in globals) Shader.SetGlobalVector(name, Vector4.zero);

                block.SetFloat("_ProbeForeign", .375f);
                block.SetVector(EndfieldExternalInputs.NativeSurfaceSampling, new Vector4(1,.75f,0,0));
                EndfieldExternalInputs.BindNativeSurfaceMipBias(block, -1);
                Api(block.GetVector(EndfieldExternalInputs.ActorSurfaceSampling) == new Vector4(1,-1,0,0), "Actor API did not set its independent input.");
                foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
                {
                    bool threw = false;
                    try { EndfieldExternalInputs.BindNativeSurfaceMipBias(block, invalid); }
                    catch (ArgumentOutOfRangeException) { threw = true; }
                    Api(threw, "Nonfinite bias was accepted.");
                    Api(block.GetVector(EndfieldExternalInputs.ActorSurfaceSampling) == new Vector4(1,-1,0,0), "Invalid bias mutated the block.");
                }
                Globals(new Vector4(1,2,0,0), 1.5f);
                Check("independent actor wins through draw MPB", new Vector4(-1,2*32/255f,0,.375f), block);
                EndfieldExternalInputs.ClearNativeSurfaceMipBias(block);
                Api(block.GetFloat("_ProbeForeign") == .375f && block.GetVector(EndfieldExternalInputs.NativeSurfaceSampling).y == .75f,
                    "Actor API clear damaged foreign/profile properties.");
                Check("actor clear reveals captured profile", new Vector4(.75f,4*32/255f,0,.375f), block);
                block.SetVector(EndfieldExternalInputs.NativeSurfaceSampling, Vector4.zero);
                Check("profile clear reveals camera", new Vector4(2,5*32/255f,0,.375f), block);
                Globals(Vector4.zero, -.5f);
                Check("camera clear reveals URP", new Vector4(-.5f,3*32/255f,0,.375f), block);
                EndfieldExternalInputs.BindNativeSurfaceMipBias(block, .4f);
                Check("fractional actor bias selects point mip", new Vector4(.4f,4*32/255f,0,.375f), block);
                EndfieldExternalInputs.BindNativeSurfaceMipBias(block, -20);
                Check("negative actor bias clamps base mip", new Vector4(-20,0,0,.375f), block);
                EndfieldExternalInputs.BindNativeSurfaceMipBias(block, 20);
                Check("positive actor bias clamps final mip", new Vector4(20,6*32/255f,0,.375f), block);

                // The existing camera Clear API owns camera globals only.
                Globals(new Vector4(1,2,0,0), -.5f);
                EndfieldExternalInputs.BindNativeSurfaceMipBias(block, -1);
                command.Clear(); EndfieldExternalInputs.ClearNativeSurfaceMipBias(command); Graphics.ExecuteCommandBuffer(command);
                Check("camera API clear preserves actor MPB", new Vector4(-1,2*32/255f,0,.375f), block);
                Api(Shader.GetGlobalVector("_GlobalMipBias").x == -.5f, "Camera clear overwrote URP bias.");

                // Existing index blocks replace renderer blocks in Unity. Update them
                // in place, and verify that empty index 1 is never synthesized.
                block.Clear(); block.SetFloat("_ProbeForeign", .375f); renderer.SetPropertyBlock(block);
                block.Clear(); block.SetFloat("_ProbeForeign", .75f); renderer.SetPropertyBlock(block, 0);
                surface.targetRenderers = new Renderer[] { renderer };
                surface.nativeMipBiasEnabled = true; surface.nativeMipBias = -1; surface.nativeMipBiasEvidence = "Synthetic recovered-source control";
                surface.nativeVfxTimeEnabled = true; surface.nativeVfxTime = 390.3584f; surface.nativeVfxTimeEvidence = "Synthetic independent absolute time control";
                surface.Apply(); Owned(true, true);
                renderer.GetPropertyBlock(read,1); Own(read.isEmpty, "Publisher created an unnecessary index block.");
                Check("existing index keeps foreign value and actor input", new Vector4(-1,2*32/255f,0,.75f), null, 0);
                Check("empty index inherits renderer actor input", new Vector4(-1,2*32/255f,0,.375f), null, 1);

                illumination.targetRenderers = new Renderer[] { renderer };
                illumination.Apply(null); Owned(true,true);
                Check("invalid illumination profile cannot clear actor", new Vector4(-1,2*32/255f,0,.75f), null,0);
                profile.characterParams[1] = new Vector4(0,1,0,0);
                var channels = new List<EndfieldIlluminationProfile.ChannelEvidence>();
                for(int slot=0;slot<17;slot++)for(int component=0;component<4;component++)
                    channels.Add(new EndfieldIlluminationProfile.ChannelEvidence { channel="CP"+slot+"."+"xyzw"[component],
                        status=EndfieldIlluminationProfile.EvidenceStatus.Adapter, source="Synthetic ownership-only profile" });
                profile.evidence=channels.ToArray();profile.sceneInputEvidence="Synthetic ownership-only scene globals";
                profile.environmentGlobalParams0=new Vector4(1,0,0,0);profile.exposureWithMiscParams=new Vector4(1,1,0,0);
                profile.nativeSurfaceMipBiasEnabled=true;profile.nativeSurfaceMipBias=.75f;profile.nativeSurfaceMipBiasEvidence="Synthetic profile bias";
                Need(profile.CanPublish(out string reason),reason);
                illumination.profile=profile;illumination.permitGeometricProbeAdapter=true;illumination.Apply(null);Owned(true,true);
                Check("valid illumination profile cannot override independent actor",new Vector4(-1,2*32/255f,0,.75f),null,0);
                surface.enabled=false;Owned(false,false);ProfileOwned();
                Check("surface disable reveals retained profile",new Vector4(.75f,4*32/255f,0,.75f),null,0);
                surface.enabled=true;surface.Apply();illumination.enabled = false; Owned(true,true);
                Check("illumination disable cannot clear actor", new Vector4(-1,2*32/255f,0,.75f), null,0);

                surface.nativeMipBiasEvidence = " "; surface.Apply(); Owned(false,true);
                surface.nativeMipBiasEvidence = "Synthetic recovered-source control"; surface.nativeVfxTime = float.NaN;
                surface.Apply(); Owned(true,false);
                surface.nativeVfxTime = 390.3584f; surface.nativeMipBias = float.PositiveInfinity;
                surface.Apply(); Owned(false,true);
                surface.nativeMipBias = -1; surface.Apply(); Owned(true,true);
                surface.targetRenderers = Array.Empty<Renderer>(); surface.Apply(); Owned(false,false);
                surface.targetRenderers = new Renderer[] { renderer }; surface.Apply(); Owned(true,true);
                surface.enabled = false; Owned(false,false);
                surface.Apply(); Owned(false,false);
                surface.enabled = true; surface.Apply(); Owned(true,true);
                Object.DestroyImmediate(surface); Owned(false,false);

                report.passed = report.rows.TrueForAll(row => row.maxError < 2e-5f);
                Directory.CreateDirectory("TestResults/SurfaceInputs");
                File.WriteAllText("TestResults/SurfaceInputs/actor-surface-inputs-gpu.json",JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_ACTOR_SURFACE_INPUTS_GPU passed={report.passed} draws={report.rows.Count} api={report.apiAssertions} ownership={report.ownershipAssertions}");
                Need(report.passed, "Independent surface input transport differs; inspect actor-surface-inputs-gpu.json.");
            }
            finally
            {
                Object.DestroyImmediate(actor);
                Object.DestroyImmediate(profile);
                for (int i=0;i<globals.Length;i++) Shader.SetGlobalVector(globals[i],oldGlobals[i]);
                RenderTexture.active=oldTarget; command.Release(); target.Release();
                Object.DestroyImmediate(target); Object.DestroyImmediate(pixels); Object.DestroyImmediate(mesh);
                Object.DestroyImmediate(texture); Object.DestroyImmediate(material);
            }

            void Globals(Vector4 camera,float urp)
            {
                Shader.SetGlobalVector("_EndfieldNativeMipBias",camera);
                Shader.SetGlobalVector("_GlobalMipBias",new Vector4(urp,0,0,0));
            }
            void Api(bool valid,string error) { Need(valid,error);report.apiAssertions++; }
            void Own(bool valid,string error) { Need(valid,error);report.ownershipAssertions++; }
            void Owned(bool mip,bool time)
            {
                foreach(int index in new[] {-1,0})
                {
                    if(index<0)renderer.GetPropertyBlock(read);else renderer.GetPropertyBlock(read,index);
                    Own(read.GetVector(EndfieldExternalInputs.ActorSurfaceSampling)==(mip?new Vector4(1,-1,0,0):Vector4.zero),"Actor bias publication/clear is wrong.");
                    Own(read.GetVector(EndfieldExternalInputs.ActorVfxTime)==(time?new Vector4(1,390.3584f,0,0):Vector4.zero),"Independent time publication/clear is wrong.");
                    Own(read.GetFloat("_ProbeForeign")== (index<0?.375f:.75f),"Publisher modified a foreign MPB value.");
                }
            }
            void ProfileOwned()
            {
                foreach(int index in new[] {-1,0})
                {
                    if(index<0)renderer.GetPropertyBlock(read);else renderer.GetPropertyBlock(read,index);
                    Own(read.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==new Vector4(1,.75f,0,0),"Surface publisher damaged the illumination profile input.");
                }
            }
            void Check(string name,Vector4 expected,MaterialPropertyBlock drawBlock,int submesh=0)
            {
                command.Clear();command.SetRenderTarget(target);command.ClearRenderTarget(false,true,Color.magenta);
                if(drawBlock!=null)command.DrawMesh(mesh,Matrix4x4.identity,material,submesh,0,drawBlock);
                else command.DrawRenderer(renderer,material,submesh,0);
                Graphics.ExecuteCommandBuffer(command);
                RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,16,16),0,0);pixels.Apply(false,false);
                Vector4 actual=pixels.GetPixel(8,8);float error=0;
                for(int i=0;i<4;i++){Need(float.IsFinite(actual[i]),"Nonfinite surface-input output.");error=Mathf.Max(error,Mathf.Abs(actual[i]-expected[i]));}
                report.rows.Add(new Row{name=name,actual=actual,expected=expected,maxError=error});
            }
        }

        static Texture2D Sentinel()
        {
            var texture=new Texture2D(64,64,TextureFormat.RGBA32,true,true) {
                name="Point-mip sentinel",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=0
            };
            for(int mip=0;mip<texture.mipmapCount;mip++)
            {
                int length=Mathf.Max(1,64>>mip);var colors=new Color32[length*length];
                for(int i=0;i<colors.Length;i++)colors[i]=new Color32((byte)(mip*32),0,0,255);
                texture.SetPixels32(colors,mip);
            }
            texture.Apply(false,false);return texture;
        }
        static void Need(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    }
}
