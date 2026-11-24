using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldArdeliaFurChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Character = "chr_0025_ardelia";
        const string Output = "TestResults/ArdeliaFurSource";
        const string FurKeyword = "_CHARACTER_FUR";
        const int Width = 960, Height = 720;
        const float SourceTime = 390.3583984375f;

        [Serializable] sealed class TextureRow
        {
            public int slot;
            public string property, name, asset, graphicsFormat;
            public int width, height, mips;
            public bool activeConsumer;
            public Vector2 scale, offset;
        }
        [Serializable] sealed class Comparison
        {
            public string view, control, baselinePng, controlPng;
            public int affectedMaterialSlot = 1, changedPixels, changedPixelsAbove1e6;
            public float maxHDRDelta, meanAbsoluteHDRDelta, maxAlphaDelta;
            public bool isRepeat, isInitialization;
        }
        [Serializable] sealed class ViewRow
        {
            public string name, beautyPng;
            public Vector3 cameraPosition;
            public Quaternion cameraRotation;
            public float fieldOfView, aspect;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-ardelia-actual-scene-fur-v1";
            public string utc, unity, graphicsApi, scene = ScenePath, character = Character, error;
            public bool passed, nativeIlluminationEnabled, shaderErrorsCheckedAfterEveryDraw = true;
            public string scope = "Actual saved Viewer actor, original imported BC7/RGBA32 textures and authored two-submesh/20-layer mesh. The initial camera submit is archived separately; a second baseline and a pre-control exact HDR repeat must stabilize before A/B controls. Beauty and shell-slot-only Fur/Dye/Noise/normal/VFX controls plus exact HDR repeats at a fixed independently published captured absolute shader time and native surface bias. Preview camera and generic URP lighting are explicit adapters: no recovered native-light/camera/shadow/Outline or same-frame original pixel parity is claimed. Fur-off also changes expansion and clipping; it is not a color-only control. Zero per-feature image differences are reported, not treated as proof a branch is absent.";
            public int rendererCount, furVertexCount, furSubmeshCount, sourceBoundSlots, activeShellTextureConsumers, draws;
            public int[] authoredLayerVertexCounts;
            public uint baseIndexCount, shellIndexCount;
            public Vector4 baseST, shellST, actorSampling, actorVfxTime;
            public Bounds carrierBounds;
            public string publisherStatus, mipBiasEvidence, vfxTimeEvidence;
            public List<TextureRow> textures = new List<TextureRow>();
            public List<ViewRow> views = new List<ViewRow>();
            public List<Comparison> comparisons = new List<Comparison>();
        }

        public static void RunBatch()
        {
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion,
                graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Validate the sole original Viewer on D3D11.");
                ShaderUtil.allowAsyncCompilation = false;
                Directory.CreateDirectory(Output);
                Run(report);
                report.passed = true;
                Debug.Log("ZMD_ARDELIA_FUR_SCENE_PASS draws=" + report.draws);
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync;
                Directory.CreateDirectory(Output);
                File.WriteAllText(Path.Combine(Output,"actual-scene-fur-gpu.json"),JsonUtility.ToJson(report,true));
            }
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        static void Run(Report report)
        {
            // Open the one canonical scene once. Every state change below is
            // transient; no SaveScene, SetDirty or material asset mutation.
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
            Need(viewer != null, "The original scene has no Viewer controller.");
            int targetIndex = Array.FindIndex(viewer.characters, entry => entry?.definition?.characterId == Character);
            Need(targetIndex >= 0, "Ardelia is not registered in the original scene.");
            int originalSelection = viewer.selectedCharacter;
            int originalMotion = viewer.SelectedMotion;
            float originalTime = viewer.NormalizedTime;
            bool originalPaused = viewer.Controls != null && viewer.Controls.paused;
            bool originalInterface = viewer.interfaceVisible;
            bool documentEnabled = viewer.document != null && viewer.document.enabled;
            var originalCamera = viewer.Controls?.previewCamera;
            var originalCameraState = originalCamera != null ? new CameraState(originalCamera) : null;
            var targetActor = viewer.characters[targetIndex];
            var targetCamera = targetActor.controls.previewCamera;
            var targetCameraState = new CameraState(targetCamera);
            Material[] saved = null;
            SkinnedMeshRenderer fur = null;
            var controls = new List<Material>();
            try
            {
                if(viewer.document!=null)viewer.document.enabled=false;
                viewer.SetInterfaceVisible(false);
                Need(viewer.SelectCharacter(targetIndex), "The saved Ardelia actor is unavailable.");
                viewer.SetPaused(true);
                targetActor.controls.showControls=false;
                var renderers=targetActor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                report.rendererCount=renderers.Length;
                fur=renderers.Single(renderer=>renderer.name=="S_actor_ardelia_fur_01_lod0");
                saved=fur.sharedMaterials;
                CheckAssets(fur,saved,report);
                var publisher=targetActor.root.GetComponent<EndfieldSurfaceInputsPublisher>();
                Need(publisher!=null && publisher.isActiveAndEnabled && publisher.targetRenderers.Contains(fur),
                    "Ardelia lacks the saved independently owned surface input publisher.");
                Need(publisher.nativeMipBiasEnabled && publisher.nativeMipBias==-1f && !string.IsNullOrWhiteSpace(publisher.nativeMipBiasEvidence)
                    && publisher.nativeVfxTimeEnabled && publisher.nativeVfxTime==SourceTime && !string.IsNullOrWhiteSpace(publisher.nativeVfxTimeEvidence),
                    "The actor must publish its verified bias -1 and capture2 absolute shader time, independent of a lighting profile.");
                publisher.Apply();
                CheckPublished(fur,report);
                report.publisherStatus=publisher.LastPublicationStatus;
                report.mipBiasEvidence=publisher.nativeMipBiasEvidence;report.vfxTimeEvidence=publisher.nativeVfxTimeEvidence;
                report.nativeIlluminationEnabled=saved.Any(material=>material.GetFloat("_NativeIllumination")>.5f);
                Need(!report.nativeIlluminationEnabled,"This bounded test expects the explicit generic-light adapter; a native profile requires its own source validation.");

                string[] names={"fur-off","dye-off","noise-off","normal-off","vfx-off"};
                foreach(string name in names)
                {
                    var control=new Material(saved[1]){name="Ardelia transient "+name,hideFlags=HideFlags.HideAndDontSave};
                    switch(name)
                    {
                        case "fur-off":control.DisableKeyword(FurKeyword);control.SetFloat("_UseCharacterFur",0);break;
                        case "dye-off":control.DisableKeyword("_CHARACTER_FUR_DYE");control.SetFloat("_FurDyeEnable",0);break;
                        case "noise-off":control.SetFloat("_FurNoise",0);break;
                        case "normal-off":control.SetFloat("_UseBumpMap",0);break;
                        case "vfx-off":control.DisableKeyword("_CHARACTER_VFX_SPECIAL");control.SetFloat("_EnableCharacterVFX",0);break;
                    }
                    controls.Add(control);
                    ShaderUtil.CompilePass(control,control.FindPass("ForwardLit"),true);CheckShaderErrors(control.shader);
                }
                ShaderUtil.CompilePass(saved[1],saved[1].FindPass("ForwardLit"),true);CheckShaderErrors(saved[1].shader);
                var bounds=CarrierBounds(fur);report.carrierBounds=bounds;
                Vector3 front=Vector3.ProjectOnPlane(targetCamera.transform.position-targetActor.root.transform.position,Vector3.up).normalized;
                Need(front.sqrMagnitude>.5f,"The saved preview camera has no horizontal viewing direction.");
                Vector3 side=Vector3.Cross(Vector3.up,front).normalized;
                CompareView("fullbody-saved-camera");
                Closeup(front+.12f*Vector3.up);CompareView("fur-front-closeup");
                Closeup(side+.15f*front+.12f*Vector3.up);CompareView("fur-side-closeup");
                Need(report.comparisons.Where(row=>row.control=="fur-off").Sum(row=>row.changedPixels)>100,
                    "The actual saved Fur branch did not change more than 100 pixels across its three views.");
                Need(report.comparisons.Where(row=>row.isRepeat).All(row=>row.changedPixelsAbove1e6==0 && row.maxHDRDelta==0),
                    "Restoring the saved materials failed exact fixed-time HDR repeats.");
                CheckPublished(fur,report);
                Need(saved[1].IsKeywordEnabled(FurKeyword) && saved[1].IsKeywordEnabled("_CHARACTER_FUR_DYE")
                    && saved[1].IsKeywordEnabled("_CHARACTER_VFX_SPECIAL") && saved[1].GetFloat("_FurNoise")==1f
                    && saved[1].GetFloat("_UseBumpMap")==1f,"An A/B control mutated the saved material asset.");

                void Closeup(Vector3 direction)
                {
                    const float fov=30f;targetCamera.fieldOfView=fov;
                    float distance=Mathf.Max(.45f,(bounds.extents.magnitude+.08f)/Mathf.Tan(fov*Mathf.Deg2Rad*.5f)
                        /Mathf.Min(1f,Mathf.Max(.1f,targetCamera.aspect)));
                    Vector3 position=bounds.center+direction.normalized*distance;
                    targetCamera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(bounds.center-position,Vector3.up));
                }
                void CompareView(string view)
                {
                    fur.sharedMaterials=saved;publisher.Apply();
                    string initialPng=view+"-initial-submit.png";
                    Color[] initial=report.views.Count==0?Render(targetCamera,initialPng,report):null;
                    string beauty=view+"-beauty.png";
                    Color[] baseline=Render(targetCamera,beauty,report);
                    if(initial!=null)
                    {
                        Compare(initial,baseline,view,"cold-initialization",initialPng,beauty,false,report);
                        report.comparisons.Last().isInitialization=true;
                        report.comparisons.Last().affectedMaterialSlot=-1;
                        string readyPng=view+"-beauty-precontrol-repeat.png";
                        Compare(baseline,Render(targetCamera,readyPng,report),view,"precontrol-repeat",beauty,readyPng,true,report);
                        Need(report.comparisons.Last().maxHDRDelta==0,"The camera did not stabilize before any material A/B controls.");
                    }
                    report.views.Add(new ViewRow{name=view,beautyPng=Path.Combine(Output,beauty),cameraPosition=targetCamera.transform.position,
                        cameraRotation=targetCamera.transform.rotation,fieldOfView=targetCamera.fieldOfView,aspect=targetCamera.aspect});
                    for(int i=0;i<controls.Count;i++)
                    {
                        fur.sharedMaterials=new[]{saved[0],controls[i]};publisher.Apply();
                        string png=view+"-"+names[i]+".png";
                        Color[] off=Render(targetCamera,png,report);
                        Compare(baseline,off,view,names[i],beauty,png,false,report);
                    }
                    fur.sharedMaterials=saved;publisher.Apply();
                    string repeated=view+"-beauty-repeat.png";
                    Compare(baseline,Render(targetCamera,repeated,report),view,"beauty-repeat",beauty,repeated,true,report);
                }
            }
            finally
            {
                if(fur!=null && saved!=null)fur.sharedMaterials=saved;
                foreach(var control in controls)Object.DestroyImmediate(control);
                if(originalSelection>=0 && originalSelection<viewer.characters.Length && viewer.characters[originalSelection]?.IsAvailable==true)
                {
                    viewer.SelectCharacter(originalSelection);
                    if(originalMotion>=0)viewer.PlayMotion(originalMotion);
                    viewer.Seek(originalTime);viewer.SetPaused(originalPaused);
                }
                targetCameraState.Restore();originalCameraState?.Restore();
                viewer.SetInterfaceVisible(originalInterface);
                if(viewer.document!=null)viewer.document.enabled=documentEnabled;
            }
        }

        static void CheckAssets(SkinnedMeshRenderer fur,Material[] materials,Report report)
        {
            Need(fur.enabled && fur.gameObject.activeInHierarchy && !fur.forceRenderingOff,"The actual Fur renderer is hidden.");
            Need(materials!=null && materials.Length==2 && materials[0].name=="M_actor_ardelia_fur_01" && materials[1].name=="M_actor_ardelia_fur_02",
                "Ardelia's authored base/shell material order changed.");
            Need(!materials[0].IsKeywordEnabled(FurKeyword) && materials[1].IsKeywordEnabled(FurKeyword)
                && materials[1].IsKeywordEnabled("_CHARACTER_FUR_DYE") && materials[1].IsKeywordEnabled("_CHARACTER_VFX_SPECIAL"),
                "The saved shell must activate the audited Fur, Dye and mesh-UV VFX variants.");
            Need(materials[0].GetFloat("_UseCharacterFur")==0 && materials[1].GetFloat("_UseCharacterFur")==1
                && materials[1].GetFloat("_FurDyeEnable")==1 && materials[1].GetFloat("_EnableCharacterVFX")==1
                && materials[1].GetFloat("_UseBumpMap")==1 && materials[1].GetFloat("_NormalEncoding")==1
                && materials[1].GetFloat("_UseDiffRamp")==1 && materials[1].GetFloat("_UsePackedMap")==0,
                "The active shell's material/normal/ramp gates no longer match the source variant. Packed is assigned but source-disabled.");
            foreach(var pair in new[]{("_FurNoise",1f),("_FurDyeIntensity",.644f),("_BumpScale",2.12f),
                ("_FurLengthIntensity",1.78f),("_FurGravityStrength",.226f),("_FurFlowBaseStrength",.005f),
                ("_FurCutoffStart",0f),("_FurCutoffEnd",.394f),("_FurDirMapEnable",1f),("_FurSharpen",1f),
                ("_FurEdgeFade",.446f),("_FurAO",1f),("_FurTTIntensity",.618f),("_FurColorEnable",0f),
                ("_VFXMainUVSet",0f),("_UseBlendUVSet",0f),("_VFXAlphaAffectTotalMat",0f)})
                Need(Mathf.Abs(materials[1].GetFloat(pair.Item1)-pair.Item2)<1e-5f,"Source scalar differs: "+pair.Item1);
            Need(materials[1].renderQueue==3001 && materials[1].GetFloat("_Surface")==1 && materials[1].GetFloat("_ZWrite")==0
                && materials[1].GetFloat("_ZTest")==4 && materials[1].GetFloat("_Cull")==2 && materials[1].GetFloat("_SrcBlend")==5
                && materials[1].GetFloat("_DstBlend")==10,"Shell transparent render state differs from the source.");
            report.baseST=ST(materials[0],"_BaseMap");report.shellST=ST(materials[1],"_BaseMap");
            Need((report.baseST-new Vector4(1,1,0,0)).sqrMagnitude<1e-10f
                && (report.shellST-new Vector4(5.99f,5.22f,1.97f,.12f)).sqrMagnitude<1e-10f,"Authored BaseST was flattened or misplaced.");
            Texture(0,"_BaseMap","T_actor_ardelia_fur_01_D",2048,2048,12,GraphicsFormat.RGBA_BC7_SRGB,true);
            Texture(0,"_BumpMap","T_actor_ardelia_fur_04_D",512,512,10,GraphicsFormat.RGBA_BC7_SRGB,true);
            Texture(0,"_DiffRampMap","T_actor_ardelia_cloth_04_RD",256,1,1,GraphicsFormat.R8G8B8A8_UNorm,true,TextureWrapMode.Clamp);
            Texture(0,"_PackedMap","T_actor_dapan_body_01_P",1024,1024,11,GraphicsFormat.RGBA_BC7_UNorm,false);
            Texture(1,"_BaseMap","T_actor_ardelia_fur_02_D",1024,1024,11,GraphicsFormat.RGBA_BC7_SRGB,true);
            Texture(1,"_BumpMap","T_actor_ardelia_fur_04_D",512,512,10,GraphicsFormat.RGBA_BC7_SRGB,true);
            Texture(1,"_DiffRampMap","T_actor_ardelia_cloth_04_RD",256,1,1,GraphicsFormat.R8G8B8A8_UNorm,true,TextureWrapMode.Clamp);
            Texture(1,"_FurDirMap","T_actor_ardelia_fur_03_D",512,512,10,GraphicsFormat.RGBA_BC7_SRGB,true);
            Texture(1,"_FurDyeMap","T_actor_ardelia_fur_01_D",2048,2048,12,GraphicsFormat.RGBA_BC7_SRGB,true);
            Texture(1,"_FurMap","T_actor_ardelia_fur_01_M",512,512,1,GraphicsFormat.RGBA_BC7_UNorm,true);
            Texture(1,"_PackedMap","T_actor_dapan_body_01_P",1024,1024,11,GraphicsFormat.RGBA_BC7_UNorm,false);
            Texture(1,"_VFXSpecialMainTex","T_fx_lightning_302_02_M",512,512,1,GraphicsFormat.RGBA_BC7_SRGB,true);
            Texture(1,"_VFXSpecialBlendTex","T_fx_actor_ardelia_fur_02_D_M",1024,1024,1,GraphicsFormat.RGBA_BC7_SRGB,true);
            report.sourceBoundSlots=report.textures.Count(row=>row.slot==1);
            report.activeShellTextureConsumers=report.textures.Count(row=>row.slot==1 && row.activeConsumer);
            Need((ST(materials[1],"_FurMap")-new Vector4(.76f,1,0,0)).sqrMagnitude<1e-10f
                && (ST(materials[1],"_FurDyeMap")-new Vector4(1,1,0,0)).sqrMagnitude<1e-10f
                && (ST(materials[1],"_VFXSpecialMainTex")-new Vector4(1,1,0,.33f)).sqrMagnitude<1e-10f,
                "Fur noise, independent Dye or VFX Main ST differs from the source.");
            var mesh=fur.sharedMesh;
            Need(mesh!=null && mesh.vertexCount==20*476 && mesh.subMeshCount==2 && mesh.GetIndexCount(0)==2565 && mesh.GetIndexCount(1)==48735,
                "The original 20-layer Ardelia mesh or its two authored submeshes changed.");
            report.furVertexCount=mesh.vertexCount;report.furSubmeshCount=mesh.subMeshCount;
            report.baseIndexCount=mesh.GetIndexCount(0);report.shellIndexCount=mesh.GetIndexCount(1);
            var uv1=new List<Vector2>();mesh.GetUVs(1,uv1);
            Need(uv1.Count==mesh.vertexCount,"The actual Fur mesh has no original TEXCOORD1 layer stream.");
            report.authoredLayerVertexCounts=new int[20];
            foreach(var uv in uv1)
            {
                int layer=Mathf.RoundToInt(uv.x*19);
                Need(layer>=0 && layer<20 && Mathf.Abs(uv.x-layer/19f)<1e-6f && Mathf.Abs(uv.x-uv.y)<1e-6f,"The authored f32 Fur layer is invalid.");
                report.authoredLayerVertexCounts[layer]++;
            }
            Need(report.authoredLayerVertexCounts.All(count=>count==476) && mesh.GetIndices(0).All(index=>uv1[index].x==0)
                && mesh.GetIndices(1).All(index=>uv1[index].x>0),"Base and 19 authored shell layers no longer occupy the correct material submeshes.");

            void Texture(int slot,string property,string name,int width,int height,int mips,GraphicsFormat format,bool active,
                TextureWrapMode wrap=TextureWrapMode.Repeat)
            {
                var texture=materials[slot].GetTexture(property) as Texture2D;
                Need(texture!=null && texture.name==name && texture.width==width && texture.height==height && texture.mipmapCount==mips
                    && texture.graphicsFormat==format && texture.wrapModeU==wrap && texture.wrapModeV==wrap,
                    "The original source texture/format/residency differs: slot"+slot+" "+property+"; actual="+texture?.name+"/"+texture?.graphicsFormat);
                report.textures.Add(new TextureRow{slot=slot,property=property,name=texture.name,asset=AssetDatabase.GetAssetPath(texture),
                    width=texture.width,height=texture.height,mips=texture.mipmapCount,graphicsFormat=texture.graphicsFormat.ToString(),
                    activeConsumer=active,scale=materials[slot].GetTextureScale(property),offset=materials[slot].GetTextureOffset(property)});
            }
        }

        static void CheckPublished(SkinnedMeshRenderer renderer,Report report)
        {
            var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
            Check(block,"renderer");
            for(int index=0;index<renderer.sharedMaterials.Length;index++)
            {renderer.GetPropertyBlock(block,index);if(!block.isEmpty)Check(block,"index"+index);}
            void Check(MaterialPropertyBlock value,string level)
            {
                Vector4 sampling=value.GetVector(EndfieldExternalInputs.ActorSurfaceSampling),time=value.GetVector(EndfieldExternalInputs.ActorVfxTime);
                Need(sampling==new Vector4(1,-1,0,0) && time==new Vector4(1,SourceTime,0,0),"Actual Fur draw lost independent surface inputs at "+level+".");
                report.actorSampling=sampling;report.actorVfxTime=time;
            }
        }

        static Bounds CarrierBounds(SkinnedMeshRenderer renderer)
        {
            var mesh=new Mesh();
            try
            {
                renderer.BakeMesh(mesh);Vector3[] vertices=mesh.vertices;
                Vector3[] carrier=renderer.sharedMesh.GetIndices(0).Distinct().Select(index=>renderer.transform.TransformPoint(vertices[index])).ToArray();
                Need(carrier.Length>100,"The actual Fur carrier mesh has no usable bounds.");
                var bounds=new Bounds(carrier[0],Vector3.zero);foreach(var point in carrier)bounds.Encapsulate(point);return bounds;
            }
            finally{Object.DestroyImmediate(mesh);}
        }
        static void Compare(Color[] baseline,Color[] control,string view,string name,string baselinePng,string controlPng,bool repeat,Report report)
        {
            var row=new Comparison{view=view,control=name,baselinePng=Path.Combine(Output,baselinePng),controlPng=Path.Combine(Output,controlPng),isRepeat=repeat};
            double sum=0;
            for(int i=0;i<baseline.Length;i++)
            {
                Color delta=baseline[i]-control[i];float max=Mathf.Max(Mathf.Abs(delta.r),Mathf.Abs(delta.g),Mathf.Abs(delta.b));
                row.maxHDRDelta=Mathf.Max(row.maxHDRDelta,max);row.maxAlphaDelta=Mathf.Max(row.maxAlphaDelta,Mathf.Abs(delta.a));
                if(max>.003f)row.changedPixels++;if(max>1e-6f)row.changedPixelsAbove1e6++;
                sum+=Mathf.Abs(delta.r)+Mathf.Abs(delta.g)+Mathf.Abs(delta.b);
            }
            row.meanAbsoluteHDRDelta=(float)(sum/(baseline.Length*3));report.comparisons.Add(row);
            Debug.Log($"ZMD_ARDELIA_FUR_AB {view} {name} pixels={row.changedPixels} maxHDR={row.maxHDRDelta:R} repeat={repeat}");
        }
        static Color[] Render(Camera camera,string filename,Report report)
        {
            var target=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            var image=new Texture2D(Width,Height,TextureFormat.RGBAHalf,false,true);
            var previous=RenderTexture.active;
            try
            {
                target.Create();RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
                CheckShaderErrors(Shader.Find("HoShader/Endfield/URP/Character"));
                RenderTexture.active=target;image.ReadPixels(new Rect(0,0,Width,Height),0,0);image.Apply(false,false);
                Color[] pixels=image.GetPixels();
                foreach(var pixel in pixels)Need(float.IsFinite(pixel.r)&&float.IsFinite(pixel.g)&&float.IsFinite(pixel.b)&&float.IsFinite(pixel.a),
                    "Nonfinite HDR output in "+filename);
                var png=new Texture2D(Width,Height,TextureFormat.RGB24,false,true);
                try
                {
                    png.SetPixels(pixels.Select(pixel=>(pixel/(1+Mathf.Max(0,pixel.maxColorComponent))).gamma).ToArray());png.Apply(false,false);
                    File.WriteAllBytes(Path.Combine(Output,filename),png.EncodeToPNG());
                }
                finally{Object.DestroyImmediate(png);}
                report.draws++;return pixels;
            }
            finally{RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
        sealed class CameraState
        {
            readonly Camera camera;readonly Vector3 position;readonly Quaternion rotation;readonly float fov,aspect;
            public CameraState(Camera value){camera=value;position=value.transform.position;rotation=value.transform.rotation;fov=value.fieldOfView;aspect=value.aspect;}
            public void Restore(){if(camera==null)return;camera.fieldOfView=fov;camera.aspect=aspect;camera.transform.SetPositionAndRotation(position,rotation);}
        }
        static Vector4 ST(Material material,string property){Vector2 scale=material.GetTextureScale(property),offset=material.GetTextureOffset(property);return new Vector4(scale.x,scale.y,offset.x,offset.y);}
        static void CheckShaderErrors(Shader shader)
        {
            Need(shader!=null,"The Character shader is missing.");
            string[] errors=ShaderUtil.GetShaderMessages(shader).Where(message=>message.severity.ToString()=="Error")
                .Select(message=>message.file+":"+message.line+": "+message.message).ToArray();
            Need(errors.Length==0,"Character shader compilation failed: "+string.Join("\n",errors));
        }
        static void Need(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    }
}
