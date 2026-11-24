using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>One original-scene load after the fail-fast importer/resource microcheck.</summary>
    public static class EndfieldHairNormalSelectionSceneChecks
    {
        const string ScenePath="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Root="Assets/EndfieldLocal/Ardelia/";
        const string Output="TestResults/ArdeliaFurSource";
        const int Width=960,Height=720;
        [Serializable] sealed class ImportReport
        {
            public bool passed;public int sourceMaterialCount,targetMaterialCount,originalTextureCount;
            public string[] missingFiles,unmatchedMaterialSlots,unsupportedTextureSlots,missingTextureFiles,missingFeatureInputs,
                unmappedMaterialMappings,unmappedSourceKeywords,sourceKeywordMismatches,inactiveTextureSlots;
        }
        [Serializable] sealed class MaterialState
        {public string name,path;public float nativeIllumination,atlasCutout,atlasDither,hairEquality;}
        [Serializable] sealed class View
        {
            public string name;public Vector3 cameraPosition;public Quaternion cameraRotation;public float fieldOfView,aspect;
            public int changedPixels,changedPixelsAboveMicro,repeatChangedPixels,roleCasters,spotCasters,resolvedLights,hairTReceivers;
            public float maximumHDRDelta,maximumRepeatHDRDelta,maximumRepeatAlphaDelta;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-hair-normal-selection-scene-v1",utc,unity,graphicsApi,error,sceneSHA256Before,sceneSHA256After;
            public bool passed,microChecksPassed,formalImportPassed,nativeMaterialStatePreserved,outlineCameraProbeCompleted,akekuriOwnsFinalExit;
            public int draws;public string ordinaryNormalAsset,legacySplitNormalAsset,ordinaryNormalFormat,legacySplitNormalFormat;
            public string scope="Real original Viewer Hair02 Forward uses source-selected BC5 N after formal reimport, compared with a transient clone binding the old erroneous BC7 HN while retaining the same scalar/keyword gates, captured lighting and role/Spot geometry. Two views, shader/finite checks on every actual camera draw and exact warmed HDR restoration. Both caster exclusion lists are remapped with the material clone, preventing excluded Hair02 from joining Spot. This is an actual saved actor/resource/caller regression, not an original full-PS or same-frame game pixel parity claim. Scene camera/controller changes are transient; reimported material assets are intentionally saved. Source-lit material flags are preserved, not reconfigured. Outline input probe runs on the same opened scene; Akekuri regression owns the final Editor exit and has its own results.";
            public List<MaterialState> materialsBefore=new List<MaterialState>();
            public List<View> views=new List<View>();
        }

        public static void RunBatch()
        {
            var report=new Report{utc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            Directory.CreateDirectory(Output);
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Run the sole original Viewer on D3D11.");
                Need(Path.GetFullPath(Application.dataPath).TrimEnd('/','\\').Equals(Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject/Assets").TrimEnd('/','\\'),StringComparison.OrdinalIgnoreCase),"No project or scene copies are permitted.");
                report.sceneSHA256Before=Hash(ScenePath);
                // This method throws on failure and never opens a scene or exits.
                EndfieldHairNormalSelectionChecks.Run();report.microChecksPassed=true;
                var outlineProbeShader=Shader.Find(EndfieldOutlineCameraInputsProbe.ShaderName);
                Need(outlineProbeShader!=null&&outlineProbeShader.isSupported,"The Outline camera-input probe shader is unavailable.");
                var outlineProbeMaterial=new Material(outlineProbeShader){hideFlags=HideFlags.HideAndDontSave};
                try{ShaderUtil.CompilePass(outlineProbeMaterial,0,true);CheckShaderErrors(outlineProbeShader);}
                finally{Object.DestroyImmediate(outlineProbeMaterial);}
                SnapshotMaterials(report);
                EndfieldAdditionalActorFormalImports.RefreshArdeliaMaterialsWithoutExit();
                var imported=JsonUtility.FromJson<ImportReport>(File.ReadAllText("TestResults/ArdeliaIntegration/formal-import.materials.json"));
                Need(imported!=null&&imported.passed&&imported.sourceMaterialCount==18&&imported.targetMaterialCount==18&&imported.originalTextureCount==65,
                    "Formal Ardelia publication must preserve eighteen materials and sixty-five original textures.");
                Need(Empty(imported.missingFiles)&&Empty(imported.unmatchedMaterialSlots)&&Empty(imported.missingTextureFiles)
                    &&Empty(imported.missingFeatureInputs)&&Empty(imported.unmappedMaterialMappings)&&Empty(imported.sourceKeywordMismatches),"Formal Ardelia reimport has missing or mismatched active inputs.");
                Need((imported.unsupportedTextureSlots??Array.Empty<string>()).All(value=>value.StartsWith("M_fx_ardelia_toppotential_01:",StringComparison.Ordinal))
                    &&(imported.unmappedSourceKeywords??Array.Empty<string>()).All(value=>value.StartsWith("M_fx_ardelia_toppotential_01:",StringComparison.Ordinal)),
                    "Only the separately unported top-potential FX may retain unsupported inputs.");
                Need((imported.inactiveTextureSlots??Array.Empty<string>()).Any(value=>value.StartsWith("M_actor_ardelia_hair_02:_SplitNormalMap=",StringComparison.Ordinal)),
                    "The inactive split normal alias must be reported explicitly instead of overwriting Hair02's normal slot.");
                report.formalImportPassed=true;CheckPreservedMaterials(report);
                var ordinary=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"SourceTextures/T_actor_ardelia_hair_01_N.asset");
                var split=AssetDatabase.LoadAssetAtPath<Texture2D>(Root+"SourceTextures/T_actor_ardelia_hair_01_HN.asset");
                Need(ordinary!=null&&split!=null&&ordinary.format==TextureFormat.BC5&&split.format==TextureFormat.BC7
                    &&ordinary.width==2048&&ordinary.mipmapCount==12&&split.width==2048&&split.mipmapCount==12,"Reimport lost original BC5 N / BC7 HN formats or mip chains.");
                Need(LoadMaterial("M_actor_ardelia_hair_02").GetTexture("_BumpMap")==ordinary
                    &&LoadMaterial("M_actor_ardelia_hair_01").GetTexture("_BumpMap")==split
                    &&LoadMaterial("M_actor_ardelia_hairt_01").GetTexture("_BumpMap")==split,"Saved source-branch normal selection differs after formal reimport.");
                report.ordinaryNormalAsset=AssetDatabase.GetAssetPath(ordinary);report.legacySplitNormalAsset=AssetDatabase.GetAssetPath(split);
                report.ordinaryNormalFormat=ordinary.graphicsFormat.ToString();report.legacySplitNormalFormat=split.graphicsFormat.ToString();
                Need(Hash(ScenePath)==report.sceneSHA256Before,"Material reimport unexpectedly wrote the saved scene.");

                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                Need(viewer!=null,"The canonical scene has no Viewer controller.");
                int index=Array.FindIndex(viewer.characters,entry=>entry?.definition?.characterId=="chr_0025_ardelia");
                Need(index>=0&&viewer.SelectCharacter(index),"The saved Ardelia actor is unavailable.");
                CompareActualActor(viewer,ordinary,split,report);
                EndfieldOutlineCameraInputsChecks.RunConfiguredScene(viewer);report.outlineCameraProbeCompleted=true;
                report.sceneSHA256After=Hash(ScenePath);Need(report.sceneSHA256After==report.sceneSHA256Before,"Transient camera/input checks wrote the scene asset.");
                report.passed=true;report.akekuriOwnsFinalExit=true;Write(report);
                Debug.Log("ZMD_HAIR_NORMAL_SELECTION_SCENE_PASS; same-scene Outline probe complete; delegating final exit to Akekuri regression.");
                EndfieldAkekuriFurChecks.RunInOpenedSceneBatch();
                return; // Never replace Akekuri's own success or failure exit.
            }
            catch(Exception error)
            {
                report.error=error.ToString();report.passed=false;Write(report);Debug.LogException(error);
                if(Application.isBatchMode)EditorApplication.Exit(1);else throw;
            }
        }

        static void SnapshotMaterials(Report report)
        {
            foreach(string guid in AssetDatabase.FindAssets("t:Material",new[]{Root+"Materials"}))
            {
                string path=AssetDatabase.GUIDToAssetPath(guid);var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(material==null||!material.HasProperty("_NativeIllumination"))continue;
                report.materialsBefore.Add(new MaterialState{name=material.name,path=path,nativeIllumination=material.GetFloat("_NativeIllumination"),
                    atlasCutout=material.GetFloat("_AtlasCasterCutout"),atlasDither=material.GetFloat("_AtlasCasterDitherAlpha"),hairEquality=material.GetFloat("_HairNativeDepthEquality")});
            }
            Need(report.materialsBefore.Count==18&&report.materialsBefore.Count(value=>value.nativeIllumination>.5f)==14,
                "Validate the saved native configuration; do not recreate it or promote FX/Overlay materials.");
        }
        static void CheckPreservedMaterials(Report report)
        {
            foreach(var saved in report.materialsBefore)
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(saved.path);
                Need(material!=null&&material.GetFloat("_NativeIllumination")==saved.nativeIllumination
                    &&material.GetFloat("_AtlasCasterCutout")==saved.atlasCutout&&material.GetFloat("_AtlasCasterDitherAlpha")==saved.atlasDither
                    &&material.GetFloat("_HairNativeDepthEquality")==saved.hairEquality,"Reimport changed saved native/caster policy: "+saved.name);
            }
            report.nativeMaterialStatePreserved=true;
        }

        static void CompareActualActor(EndfieldViewerController viewer,Texture2D ordinary,Texture2D split,Report report)
        {
            var actor=viewer.Character;var camera=actor.controls.previewCamera;var cameraState=new CameraState(camera);
            bool paused=actor.controls.paused,showControls=actor.controls.showControls,interfaceVisible=viewer.interfaceVisible;
            bool documentEnabled=viewer.document!=null&&viewer.document.enabled,oldAsync=ShaderUtil.allowAsyncCompilation;
            var renderer=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(value=>value.name=="S_actor_ardelia_hair_02_lod0");
            Material[] saved=renderer.sharedMaterials;Need(saved.Length==1&&saved[0].GetTexture("_BumpMap")==ordinary,"Actual saved Hair02 renderer lost its source-selected BC5 normal.");
            var source=saved[0];var legacy=new Material(source){name="Hair02 previous erroneous HN control",hideFlags=HideFlags.HideAndDontSave};legacy.SetTexture("_BumpMap",split);
            var illumination=actor.root.GetComponent<EndfieldIlluminationPublisher>();var punctual=actor.root.GetComponent<EndfieldPunctualPublisher>();
            var surface=actor.root.GetComponent<EndfieldSurfaceInputsPublisher>();var shadow=camera.GetComponent<EndfieldCharacterShadow>();
            Need(illumination!=null&&illumination.profile!=null&&illumination.enabled&&punctual!=null&&punctual.enabled&&surface!=null&&surface.enabled
                &&shadow!=null&&shadow.enabled&&source.GetFloat("_NativeIllumination")==1,"Use the existing captured native inputs and shadow configuration.");
            var originalProfile=illumination.profile;var originalLights=punctual.lights;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;viewer.SetPaused(true);actor.controls.showControls=false;viewer.SetInterfaceVisible(false);if(viewer.document!=null)viewer.document.enabled=false;
                foreach(var material in new[]{source,legacy}){ShaderUtil.CompilePass(material,material.FindPass("ForwardLit"),true);CheckShaderErrors(material.shader);}
                Need(source.GetFloat("_UseBumpMap")==1&&source.GetFloat("_UseSpecBumpMap")==0,"Hair02 must retain its ordinary normal-map variant.");
                Vector3 front=Vector3.ProjectOnPlane(camera.transform.position-actor.root.transform.position,Vector3.up).normalized;
                Need(front.sqrMagnitude>.5f,"The saved camera has no usable front direction.");
                View("hair02-fullbody-source-camera");
                Bounds bounds=BakedBounds(renderer);camera.fieldOfView=30;
                float distance=Mathf.Max(.5f,(bounds.extents.magnitude+.05f)/Mathf.Tan(15*Mathf.Deg2Rad)/Mathf.Min(1,Mathf.Max(.1f,camera.aspect)));
                Vector3 direction=(front+.12f*Vector3.up+.15f*Vector3.Cross(Vector3.up,front)).normalized;
                Vector3 position=bounds.center+direction*distance;camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(bounds.center-position,Vector3.up));
                View("hair02-head-closeup");
                Need(report.views.Sum(value=>value.changedPixels)>0,"Source BC5 N and the previous incorrect HN produced no visible difference in either actual Forward view.");
                Need(report.views.All(value=>value.maximumRepeatHDRDelta==0&&value.maximumRepeatAlphaDelta==0),"Restoring source BC5 N failed exact warmed HDR restoration.");
                Need(source.GetTexture("_BumpMap")==ordinary&&source.GetFloat("_NativeIllumination")==1&&illumination.profile==originalProfile&&punctual.lights==originalLights,
                    "The image control altered an original material or captured input configuration.");

                void Apply(){surface.Apply();illumination.Apply(camera);punctual.Apply(camera);}
                void View(string name)
                {
                    renderer.sharedMaterials=saved;Apply();Render(camera,name+"-initial-submit.png",report);
                    Color[] baseline=Render(camera,name+"-source-n.png",report),pre=Render(camera,name+"-pre-control-repeat.png",report);
                    Need(MaxError(baseline,pre,out _,out _,out float preAlpha)==0&&preAlpha==0,"The actual camera must stabilize before the normal-map A/B.");
                    var row=new View{name=name,cameraPosition=camera.transform.position,cameraRotation=camera.transform.rotation,fieldOfView=camera.fieldOfView,aspect=camera.aspect,
                        roleCasters=shadow.LastRoleCasterDrawCount,spotCasters=shadow.LastPunctualCasterDrawCount,resolvedLights=shadow.LastResolvedLights,hairTReceivers=shadow.LastHairTReceiverDrawCount};
                    CheckCounts(row);
                    Color[] wrong;
                    using(new ShadowMapMaterialReferenceScope(shadow,source,legacy))
                    {renderer.sharedMaterials=new[]{legacy};Apply();wrong=Render(camera,name+"-legacy-wrong-hn.png",report);CheckCounts(row);}
                    renderer.sharedMaterials=saved;Apply();Color[] repeat=Render(camera,name+"-source-n-repeat.png",report);CheckCounts(row);
                    row.maximumHDRDelta=MaxError(baseline,wrong,out row.changedPixels,out row.changedPixelsAboveMicro,out _);
                    row.maximumRepeatHDRDelta=MaxError(baseline,repeat,out row.repeatChangedPixels,out _,out row.maximumRepeatAlphaDelta);
                    report.views.Add(row);Debug.Log($"ZMD_HAIR02_NORMAL_SCENE_AB {name} changed={row.changedPixels} maxHDR={row.maximumHDRDelta:R} repeat={row.maximumRepeatHDRDelta:R}");
                }
                void CheckCounts(View row)
                {
                    Need(shadow.LastRoleMaskValid&&shadow.LastPunctualVisibilityValid&&shadow.LastRoleCasterDrawCount==13&&shadow.LastPunctualCasterDrawCount==10
                        &&shadow.LastResolvedLights==1&&shadow.LastHairTReceiverDrawCount==2&&shadow.LastRoleCasterDrawCount==row.roleCasters
                        &&shadow.LastPunctualCasterDrawCount==row.spotCasters&&shadow.LastResolvedLights==row.resolvedLights&&shadow.LastHairTReceiverDrawCount==row.hairTReceivers,
                        "Normal-map clone changed source caster/receiver membership or reused invalid products: "+shadow.LastStatus);
                }
            }
            finally
            {
                renderer.sharedMaterials=saved;surface.Apply();illumination.Apply(camera);punctual.Apply(camera);cameraState.Restore();
                viewer.SetPaused(paused);actor.controls.showControls=showControls;viewer.SetInterfaceVisible(interfaceVisible);if(viewer.document!=null)viewer.document.enabled=documentEnabled;
                ShaderUtil.allowAsyncCompilation=oldAsync;Object.DestroyImmediate(legacy);
            }
        }

        sealed class ShadowMapMaterialReferenceScope:IDisposable
        {
            readonly EndfieldCharacterShadow shadow;readonly Material[] excluded,punctual;
            public ShadowMapMaterialReferenceScope(EndfieldCharacterShadow source,Material original,Material replacement)
            {shadow=source;excluded=source.excludedCasterMaterials;punctual=source.punctualExcludedCasterMaterials;shadow.excludedCasterMaterials=Remap(excluded);shadow.punctualExcludedCasterMaterials=Remap(punctual);
                Material[] Remap(Material[] values)=>values?.Select(material=>material==original?replacement:material).ToArray();}
            public void Dispose(){shadow.excludedCasterMaterials=excluded;shadow.punctualExcludedCasterMaterials=punctual;}
        }
        sealed class CameraState
        {
            readonly Camera camera;readonly Vector3 position;readonly Quaternion rotation;readonly float fov,aspect;
            public CameraState(Camera value){camera=value;position=value.transform.position;rotation=value.transform.rotation;fov=value.fieldOfView;aspect=value.aspect;}
            public void Restore(){camera.fieldOfView=fov;camera.aspect=aspect;camera.transform.SetPositionAndRotation(position,rotation);}
        }
        static Color[] Render(Camera camera,string filename,Report report)
        {
            var target=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            var image=new Texture2D(Width,Height,TextureFormat.RGBAHalf,false,true);var old=RenderTexture.active;
            try
            {
                target.Create();RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});CheckShaderErrors(Shader.Find("HoShader/Endfield/URP/Character"));
                RenderTexture.active=target;image.ReadPixels(new Rect(0,0,Width,Height),0,0);image.Apply(false,false);Color[] pixels=image.GetPixels();
                foreach(var pixel in pixels)Need(float.IsFinite(pixel.r)&&float.IsFinite(pixel.g)&&float.IsFinite(pixel.b)&&float.IsFinite(pixel.a),"Nonfinite actual Hair02 HDR output.");
                var png=new Texture2D(Width,Height,TextureFormat.RGB24,false,true);
                try{png.SetPixels(pixels.Select(pixel=>(pixel/(1+Mathf.Max(0,pixel.maxColorComponent))).gamma).ToArray());png.Apply(false,false);File.WriteAllBytes(Path.Combine(Output,filename),png.EncodeToPNG());}
                finally{Object.DestroyImmediate(png);}report.draws++;return pixels;
            }
            finally{RenderTexture.active=old;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
        static float MaxError(Color[] a,Color[] b,out int changed,out int micro,out float alpha)
        {
            float maximum=0;changed=micro=0;alpha=0;
            for(int i=0;i<a.Length;i++){Color delta=a[i]-b[i];float error=Mathf.Max(Mathf.Abs(delta.r),Mathf.Abs(delta.g),Mathf.Abs(delta.b));maximum=Mathf.Max(maximum,error);
                if(error>.003f)changed++;if(error>1e-6f)micro++;alpha=Mathf.Max(alpha,Mathf.Abs(delta.a));}return maximum;
        }
        static Bounds BakedBounds(SkinnedMeshRenderer renderer)
        {
            var mesh=new Mesh();try{renderer.BakeMesh(mesh);Vector3[] vertices=mesh.vertices;Need(vertices.Length>0,"The actual Hair02 mesh has no baked vertices.");
                var bounds=new Bounds(renderer.transform.TransformPoint(vertices[0]),Vector3.zero);foreach(var vertex in vertices)bounds.Encapsulate(renderer.transform.TransformPoint(vertex));return bounds;}
            finally{Object.DestroyImmediate(mesh);}
        }
        static Material LoadMaterial(string name)=>AssetDatabase.LoadAssetAtPath<Material>(Root+"Materials/"+name+".mat");
        static bool Empty(string[] values)=>values==null||values.Length==0;
        static string Hash(string path){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void CheckShaderErrors(Shader shader){Need(shader!=null,"Character shader missing.");foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);}
        static void Write(Report report)=>File.WriteAllText(Path.Combine(Output,"hair-normal-selection-scene-gpu.json"),JsonUtility.ToJson(report,true));
        static void Need(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    }
}
