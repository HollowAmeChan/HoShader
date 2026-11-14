using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>
    /// Audits the saved scene against raw source PPtrs and an independently generated
    /// Python/source-axis fixture. Does not call Configure or use its report as an oracle.
    /// </summary>
    public static class EndfieldSavedSkinningBindingAudit
    {
        const string ScenePath="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string ModelPath="Assets/EndfieldLocal/Original/endminf.fbx";
        const string InputPath="ProjectSettings/EndfieldSkinningFrames.json";
        const float MatrixTolerance=2e-4f;
        [Serializable] sealed class Check { public string name,detail;public bool passed; }
        [Serializable] sealed class ClipResult
        {public string clip,runtimeClipAssetPath,runtimeClipSha256;public int samples,validatedIdentityAnimatorRootChannels,runtimeTransformCurveCount;public float maximumExpectedMotion,maximumTransformError,maximumMpbError,maximumEditorRuntimeScalarDifference;public List<string> bindingKinds=new List<string>();public List<SampleDiagnostic> sampleDiagnostics=new List<SampleDiagnostic>();}
        [Serializable] sealed class SampleDiagnostic
        {public float time,maximumLocalMatrixError;public string maximumWorldErrorPath;public List<LocalDiagnostic> largestLocalDifferences=new List<LocalDiagnostic>();}
        [Serializable] sealed class LocalDiagnostic
        {public string path;public float matrixError,matrixErrorWithoutCurveQuaternionNormalization,positionError,scaleError,actualRotationSquaredLength,rawCurveRotationSquaredLength;public Vector3 actualPosition,expectedPosition,actualScale,expectedScale;public Quaternion actualRotation,expectedRotation,rawCurveRotation;public List<string> nearbyRuntimeKeys=new List<string>();}
        [Serializable] sealed class Report
        {
            public string schema="endfield-saved-skinning-binding-audit-v1",unity,error,sourceSha256,axisFixtureSha256;
            public string boundary="Saved scene bindings and actual renderer/material-index MPBs; independent FBX rest-local + serialized runtime TRS curve evaluation and external Python correction fixture. Editor rotation curves are diagnostic metadata, not runtime pose authority. Explicit Apply(camera), not camera-event/GPU or visual parity. No scene saved.";
            public bool passed;public int rendererCount,referenceGroups,sampledRendererFrames;
            public List<Check> checks=new List<Check>();public List<ClipResult> clips=new List<ClipResult>();
            public List<string> unsupportedBindings=new List<string>();
            public string savedPosePolicy="Final EndfieldPreviewBuilder saves overview_loop at 1.5 seconds; all saved transforms checked before reset.";
        }
        // JsonUtility assigns DTO fields through Unity serialization.
#pragma warning disable CS0649
        [Serializable] sealed class InputNode {public string path,pathId,cab;public Vector4 columnX,columnY,columnZ,origin;}
        [Serializable] sealed class InputRenderer {public string name,cab,pathId,rootBoneCab,rootBonePathId;}
        [Serializable] sealed class Input {public string schema,source,sha256;public InputNode[] nodes;public InputRenderer[] renderers;}
        [Serializable] sealed class RawNode
        {public string path,pathId,cab;public float[] nativeWorldPosition,nativeWorldColumnX,nativeWorldColumnY,nativeWorldColumnZ;}
        [Serializable] sealed class RawRenderer
        {public string name,rendererPath,rendererPathId,cab;public RawNode rootBoneSource;}
        [Serializable] sealed class RawSource
        {public string schema;public int rendererCount,transformCount;public RawRenderer[] renderers;public RawNode[] transforms;}
        [Serializable] sealed class AxisReference
        {public string rendererName,sourceReferencePath,sourceReferencePathId,unityReferencePath;public float[] sourceNativeWorldColumnMajor,nativeToReferenceFromFourAnchorFitColumnMajor;}
        [Serializable] sealed class AxisFit {public float maximumMeters;public float[] nativeWorldToDisplayedWorldColumnMajor;}
        [Serializable] sealed class AxisSource
        {public string schema,sourceSha256;public int commonNodeCount;public AxisReference[] references;public AxisFit fourAnchorFit;}
#pragma warning restore CS0649
        sealed class LocalPose {public Vector3 p,s;public Quaternion q;}
        sealed class RuntimeKey {public float time;public Vector4 value,inSlope,outSlope;public bool hasValue,hasInSlope,hasOutSlope;}
        sealed class RuntimeCurves {public string path,sha256;public KeyValuePair<EditorCurveBinding,AnimationCurve>[] curves;}
        static readonly Dictionary<AnimationClip,RuntimeCurves> runtimeCurveCache=new Dictionary<AnimationClip,RuntimeCurves>();
        sealed class Binding
        {public RawRenderer source;public SkinnedMeshRenderer renderer;public Transform reference;public string path;public Matrix4x4 correction;public EndfieldSkinReferenceFrame skin;}
        sealed class SavedBlocks
        {public Renderer renderer;public MaterialPropertyBlock whole;public MaterialPropertyBlock[] slots;}
        static Report report;
        static readonly int SkinEnabled=Shader.PropertyToID("_SkinNativeReferenceFrameEnabled");
        static readonly int[] SkinAxes={Shader.PropertyToID("_SkinNativeReferenceFrameX"),Shader.PropertyToID("_SkinNativeReferenceFrameY"),Shader.PropertyToID("_SkinNativeReferenceFrameZ")};
        static readonly int[] HairAxes={EndfieldHairReferenceFrame.XId,EndfieldHairReferenceFrame.YId,EndfieldHairReferenceFrame.ZId};
        static readonly int State=Shader.PropertyToID("_EndfieldIlluminationState"),Origin=Shader.PropertyToID("_EndfieldIlluminationPaletteOrigin");
        static readonly int Sentinel=Shader.PropertyToID("_EndfieldSavedAuditForeignSentinel");

        [MenuItem("HoShader/Endfield/Audit saved native skinning bindings")]
        public static void Run()
        {
            report=new Report{unity=Application.unityVersion};
            runtimeCurveCache.Clear();
            string output=Path.GetFullPath("TestResults/SavedSkinningBindingAudit");
            var setup=EditorSceneManager.GetSceneManagerSetup();
            GameObject restObject=null;SavedBlocks[] saved=null;
            try
            {
                var input=Read<Input>(InputPath);
                Require(input.schema=="endfield-isolated-skinning-frames-v1","Unexpected isolated DTO schema.");
                Require(File.Exists(input.source),"Original source report is required for independent identity checks: "+input.source);
                string sourceHash=Hash(input.source);report.sourceSha256=sourceHash;
                Require(string.Equals(sourceHash,input.sha256,StringComparison.OrdinalIgnoreCase),"Source SHA256 differs from DTO provenance.");
                var raw=Read<RawSource>(input.source);
                Require(raw.schema=="endfield-endmin-native-palette-source-rest-frames-v2"&&raw.rendererCount==12&&raw.renderers?.Length==12,"Unexpected raw source identity/count.");
                string fixture=Path.Combine(Path.GetDirectoryName(input.source),"native_reference_axes_audit.json");
                var axes=Read<AxisSource>(fixture);report.axisFixtureSha256=Hash(fixture);
                Require(axes.schema=="endfield-native-reference-axes-audit-v1"&&string.Equals(axes.sourceSha256,sourceHash,StringComparison.OrdinalIgnoreCase),"Independent axes fixture belongs to another source.");
                Require(axes.commonNodeCount==430&&axes.references?.Length==12&&axes.fourAnchorFit!=null&&Finite(axes.fourAnchorFit.maximumMeters)&&axes.fourAnchorFit.maximumMeters<5e-6f,"Independent frame fixture is incomplete or has excessive fit residual.");
                Require(input.nodes!=null&&raw.transforms!=null&&input.nodes.Length==430&&raw.transformCount==430&&raw.transforms.Length==430,"Expected complete 430-node source identity map.");
                Require(input.renderers?.Length==12&&input.renderers.Select(r=>r.name).Distinct().Count()==12&&input.renderers.Select(r=>r.cab+"/"+r.pathId).Distinct().Count()==12,"Isolated renderer identities must be unique, not only count 12.");
                Require(raw.renderers.Select(r=>r.name).Distinct().Count()==12&&raw.renderers.Select(r=>r.cab+"/"+r.rendererPathId).Distinct().Count()==12,"Raw renderer PPtrs are ambiguous.");
                var rawNodes=raw.transforms.ToDictionary(n=>n.cab+"/"+n.pathId);
                Require(input.nodes.Select(n=>n.cab+"/"+n.pathId).Distinct().Count()==430,"Duplicate isolated CAB/PathID node.");
                foreach(var node in input.nodes)
                {
                    Require(rawNodes.TryGetValue(node.cab+"/"+node.pathId,out var original)&&original.path==node.path,"Missing/changed source PPtr: "+node.path);
                    var matrix=RawMatrix(original);
                    Require(Near(node.columnX,matrix.GetColumn(0),2e-7f)&&Near(node.columnY,matrix.GetColumn(1),2e-7f)&&Near(node.columnZ,matrix.GetColumn(2),2e-7f)&&Near(node.origin,matrix.GetColumn(3),2e-7f),"Source value changed in isolated DTO: "+node.path);
                }
                CheckThat("430 source node CAB/PPtr/path/values match raw report",true);
                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                var publishers=Object.FindObjectsByType<EndfieldIlluminationPublisher>(FindObjectsInactive.Include,FindObjectsSortMode.None);
                Require(publishers.Length==1,"Expected one saved native illumination publisher.");
                var publisher=publishers[0];var actor=publisher.gameObject;
                var renderers=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Require(renderers.Length==12,"Expected exact 12 saved source renderers.");report.rendererCount=renderers.Length;
                var skin=actor.GetComponentsInChildren<EndfieldSkinReferenceFrame>(true);
                var hair=actor.GetComponentsInChildren<EndfieldHairReferenceFrame>(true);
                var groups=raw.renderers.GroupBy(r=>r.rootBoneSource.cab+"/"+r.rootBoneSource.pathId).ToArray();
                Require(groups.Length==6&&skin.Length==6,"Expected six distinct source rootBone groups and six saved publishers.");report.referenceGroups=groups.Length;
                Require(publisher.targetRenderers!=null&&publisher.targetRenderers.Length==12&&new HashSet<Renderer>(publisher.targetRenderers).SetEquals(renderers),"Illumination target coverage is not exactly the 12 source renderers.");
                Require(publisher.enabled&&!publisher.permitGeometricProbeAdapter,"Saved strict illumination publisher must be enabled without geometric fallback.");
                var bindings=new List<Binding>();
                foreach(var entry in raw.renderers)
                {
                    var identity=input.renderers.Single(r=>r.name==entry.name);
                    Require(identity.cab==entry.cab&&identity.pathId==entry.rendererPathId&&identity.rootBoneCab==entry.rootBoneSource.cab&&identity.rootBonePathId==entry.rootBoneSource.pathId,"Renderer source PPtr/rootBone PPtr mismatch: "+entry.name);
                    var renderer=renderers.Single(r=>r.name==entry.name);
                    string path=Relative(entry.rootBoneSource.path);
                    var reference=actor.transform.Find(path);Require(reference!=null,"Saved exact reference path missing: "+path);
                    Require(AnimationUtility.CalculateTransformPath(renderer.transform,actor.transform)==Relative(entry.rendererPath),"Saved renderer path differs from raw source: "+entry.name);
                    var owner=skin.Single(s=>s.targetRenderers!=null&&s.targetRenderers.Contains(renderer));
                    Require(owner.referenceFrame==reference&&owner.enabled&&owner.evidenceKind==EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified,"Saved Skin reference/evidence mismatch: "+entry.name);
                    Require(owner.sourceEvidence!=null&&owner.sourceEvidence.Contains(entry.rootBoneSource.cab+"/"+entry.rootBoneSource.pathId)&&owner.sourceEvidence.IndexOf(sourceHash,StringComparison.OrdinalIgnoreCase)>=0,"Skin evidence omits exact source identity/hash: "+entry.name);
                    var axis=axes.references.Single(a=>a.rendererName==entry.name);
                    Require(axis.sourceReferencePathId==entry.rootBoneSource.pathId&&axis.sourceReferencePath==entry.rootBoneSource.path&&axis.unityReferencePath==path,"Independent fixture identity mismatch.");
                    Require(Difference(Matrix(axis.sourceNativeWorldColumnMajor),RawMatrix(entry.rootBoneSource))<2e-7f,"Independent source frame changed.");
                    var correction=Matrix(axis.nativeToReferenceFromFourAnchorFitColumnMajor);
                    CheckThat("saved correction independently matches "+entry.name,Difference(owner.nativeToReference,correction)<2e-5f);
                    bindings.Add(new Binding{source=entry,renderer=renderer,reference=reference,path=path,correction=correction,skin=owner});
                }
                Require(bindings.Select(b=>b.renderer).Distinct().Count()==12,"Saved binding coverage is not bijective.");
                foreach(var group in groups)
                {
                    var expected=new HashSet<Renderer>(bindings.Where(b=>b.source.rootBoneSource.cab+"/"+b.source.rootBoneSource.pathId==group.Key).Select(b=>(Renderer)b.renderer));
                    var owner=skin.Single(s=>s.referenceFrame==bindings.First(b=>b.source.rootBoneSource.cab+"/"+b.source.rootBoneSource.pathId==group.Key).reference);
                    CheckThat("exact target set "+group.Key,owner.targetRenderers.Length==expected.Count&&new HashSet<Renderer>(owner.targetRenderers).SetEquals(expected));
                }
                var hairBinding=bindings.Single(b=>b.source.name=="S_actor_endminf_hair_01_lod0");
                Require(hair.Length==1&&hair[0].enabled&&hair[0].referenceFrame==hairBinding.reference&&hair[0].targetRenderers?.Length==1&&hair[0].targetRenderers[0]==hairBinding.renderer,"Hair saved source target/reference coverage is wrong.");
                CheckThat("Hair correction independently matches source",Difference(hair[0].nativeToReference,hairBinding.correction)<2e-5f&&!string.IsNullOrWhiteSpace(hair[0].sourceEvidence));
                var face=bindings.Single(b=>b.source.name=="S_actor_endminf_face_01_lod0");
                Require(publisher.verifiedPaletteOrigin==face.reference,"Illumination origin is not the source Face rootBone.");
                CheckThat("corrected face origin local offset",Near(publisher.verifiedPaletteOriginLocalOffset,(Vector3)face.correction.GetColumn(3),2e-5f));
                var animator=actor.GetComponent<Animator>();Require(animator!=null&&animator.runtimeAnimatorController!=null,"Saved animator/controller missing.");
                var clips=animator.runtimeAnimatorController.animationClips.Distinct().OrderBy(c=>c.name).ToArray();
                Require(clips.Length==3&&clips.All(c=>c!=null&&c.length>0),"Expected three real nonempty clips.");
                var model=AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);Require(model!=null,"Original FBX model missing.");
                restObject=Object.Instantiate(model);restObject.name="Skinning audit independent FBX rest";restObject.hideFlags=HideFlags.HideAndDontSave;restObject.SetActive(false);
                var rest=restObject.GetComponentsInChildren<Transform>(true).ToDictionary(t=>AnimationUtility.CalculateTransformPath(t,restObject.transform),t=>new LocalPose{p=t.localPosition,q=t.localRotation,s=t.localScale});
                var actual=actor.GetComponentsInChildren<Transform>(true).ToDictionary(t=>AnimationUtility.CalculateTransformPath(t,actor.transform));
                Require(actual.Keys.All(rest.ContainsKey),"Saved rig paths differ from independent FBX rest.");
                var presentation=actor.transform.parent!=null?actor.transform.parent.localToWorldMatrix:Matrix4x4.identity;
                // Close the fixture against this imported FBX before sampling: using an
                // old correction with a changed FBX rest must not remain self-consistent.
                var importedRest=EvaluateHierarchy(rest,Array.Empty<KeyValuePair<EditorCurveBinding,AnimationCurve>>(),0,presentation);
                var nativeWorldToDisplay=Matrix(axes.fourAnchorFit.nativeWorldToDisplayedWorldColumnMajor);
                foreach(var binding in bindings.GroupBy(b=>b.path).Select(g=>g.First()))
                {
                    float error=Difference(importedRest[binding.path]*binding.correction,nativeWorldToDisplay*RawMatrix(binding.source.rootBoneSource));
                    CheckThat("independent FBX rest / raw source closure "+binding.path,error<2e-5f,error.ToString("R"));
                    Require(error<2e-5f,"Current FBX/importer rest no longer matches the independent source-axis fixture.");
                }
                // The builder's final saved scene is a known overview pose, not rest.
                // Check it before resetting any channel; otherwise malformed saved
                // root/unanimated locals could be silently repaired by this audit.
                var overview=clips.Single(c=>c.name=="A_actor_endminf_ui_overview_loop");
                var savedCurves=ReadVerifiedCurves(overview,rest,new ClipResult{clip="saved overview pose"});
                var savedExpected=EvaluateHierarchy(rest,savedCurves,1.5f,presentation);
                float savedError=actual.Max(row=>Difference(row.Value.localToWorldMatrix,savedExpected[row.Key]));
                CheckThat("saved full hierarchy before reset matches overview 1.5s",savedError<MatrixTolerance,savedError.ToString("R"));
                Require(savedError<MatrixTolerance,"Saved pose differs from builder policy before any reset: "+savedError.ToString("R"));
                animator.enabled=false;
                saved=CaptureBlocks(renderers);
                // Force a real material-index precedence case while retaining foreign keys.
                foreach(var renderer in renderers)
                {
                    var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block,0);block.SetFloat(Sentinel,0.314159f);renderer.SetPropertyBlock(block,0);
                }
                foreach(var clip in clips)
                {
                    var result=new ClipResult{clip=clip.name};report.clips.Add(result);
                    var curves=ReadVerifiedCurves(clip,rest,result);
                    var first=new Dictionary<string,Matrix4x4>();
                    foreach(float fraction in new[]{0f,.137f,.413f,.811f})
                    {
                        float time=clip.length*fraction;
                        foreach(var item in actual){var pose=rest[item.Key];item.Value.localPosition=pose.p;item.Value.localRotation=pose.q;item.Value.localScale=pose.s;}
                        clip.SampleAnimation(actor,time);
                        var expected=EvaluateHierarchy(rest,curves,time,presentation);
                        result.sampleDiagnostics.Add(DiagnoseSample(rest,curves,time,actual,expected));
                        foreach(var frame in skin)frame.Apply();foreach(var frame in hair)frame.Apply();
                        var camera=Camera.main;Require(camera!=null,"Saved main camera missing.");publisher.Apply(camera);
                        foreach(var binding in bindings)
                        {
                            var referenceExpected=expected[binding.path];
                            float transformError=Difference(binding.reference.localToWorldMatrix,referenceExpected);
                            result.maximumTransformError=Mathf.Max(result.maximumTransformError,transformError);
                            var frameExpected=referenceExpected*binding.correction;
                            Require(Finite(frameExpected),"Nonfinite independent expected frame.");
                            float mpbError=CheckPublished(binding,frameExpected,expected[face.path]*face.correction,binding==hairBinding);
                            result.maximumMpbError=Mathf.Max(result.maximumMpbError,mpbError);
                            if(first.TryGetValue(binding.path,out var initial))result.maximumExpectedMotion=Mathf.Max(result.maximumExpectedMotion,Difference(initial,frameExpected));
                            else first[binding.path]=frameExpected;
                            report.sampledRendererFrames++;
                        }
                        result.samples++;
                    }
                    CheckThat("independent off-grid hierarchy "+clip.name,result.maximumTransformError<MatrixTolerance,result.maximumTransformError.ToString("R"));
                    CheckThat("renderer/material-index MPBs "+clip.name,result.maximumMpbError<MatrixTolerance,result.maximumMpbError.ToString("R"));
                    CheckThat("clip changes native frame "+clip.name,result.maximumExpectedMotion>1e-5f,result.maximumExpectedMotion.ToString("R"));
                }
                NegativeControls(publisher,skin,hair,renderers,Camera.main);
                CheckThat("three clips / 144 actual renderer frames",report.clips.Count==3&&report.sampledRendererFrames==144);
            }
            catch(Exception error){report.error=error.ToString();}
            finally
            {
                try{if(saved!=null)foreach(var item in saved){if(item.renderer==null)continue;item.renderer.SetPropertyBlock(item.whole);for(int i=0;i<item.slots.Length;i++)item.renderer.SetPropertyBlock(item.slots[i],i);}}
                catch(Exception error){report.error=(report.error??"")+"\nMPB restore: "+error;}
                try{if(restObject!=null)Object.DestroyImmediate(restObject);}
                catch(Exception error){report.error=(report.error??"")+"\nRest object cleanup: "+error;}
                try{if(setup.Length>0)EditorSceneManager.RestoreSceneManagerSetup(setup);}
                catch(Exception error){report.error=(report.error??"")+"\nScene restore: "+error;}
            }
            report.passed=string.IsNullOrEmpty(report.error)&&report.rendererCount==12&&report.referenceGroups==6&&report.sampledRendererFrames==144&&report.checks.Count>=30&&report.checks.All(c=>c.passed);
            try{Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"saved-skinning-binding-audit.json"),JsonUtility.ToJson(report,true));}
            catch(Exception error){report.passed=false;report.error=(report.error??"")+"\nReport write: "+error;}
            string summary="ZMD_SAVED_SKINNING_BINDING_AUDIT "+(report.passed?"PASS ":"FAIL ")+output+" "+report.error;
            if(report.passed)Debug.Log(summary);else Debug.LogError(summary);
            if(Application.isBatchMode)EditorApplication.Exit(report.passed?0:1);
        }
        static SavedBlocks[] CaptureBlocks(IEnumerable<SkinnedMeshRenderer> renderers)=>renderers.Select(r=>{var row=new SavedBlocks{renderer=r,whole=new MaterialPropertyBlock(),slots=new MaterialPropertyBlock[r.sharedMaterials.Length]};r.GetPropertyBlock(row.whole);for(int i=0;i<row.slots.Length;i++){row.slots[i]=new MaterialPropertyBlock();r.GetPropertyBlock(row.slots[i],i);}return row;}).ToArray();
        static float CheckPublished(Binding binding,Matrix4x4 expected,Matrix4x4 faceExpected,bool hair)
        {
            float maximum=0;
            foreach(var block in EffectiveBlocks(binding.renderer))
            {
                Require(block.GetFloat(SkinEnabled)==1&&block.GetVector(State).x==1&&block.GetVector(State).z==1,"Saved frame/origin publication disabled: "+binding.renderer.name);
                for(int axis=0;axis<3;axis++)
                {
                    maximum=Mathf.Max(maximum,VectorError(block.GetVector(SkinAxes[axis]),expected.GetColumn(axis)));
                    if(hair){Require(block.GetFloat(EndfieldHairReferenceFrame.EnabledId)==1,"Hair publication disabled.");maximum=Mathf.Max(maximum,VectorError(block.GetVector(HairAxes[axis]),expected.GetColumn(axis)));}
                }
                maximum=Mathf.Max(maximum,VectorError(block.GetVector("_SkinNativeReferenceFrameOrigin"),expected.GetColumn(3)));
                Vector4 origin=faceExpected.GetColumn(3);origin.w=0;
                maximum=Mathf.Max(maximum,VectorError(block.GetVector(Origin),origin));
            }
            var index=new MaterialPropertyBlock();binding.renderer.GetPropertyBlock(index,0);
            Require(index.GetFloat(Sentinel)==0.314159f,"Publication erased foreign material-index data.");
            return maximum;
        }
        static IEnumerable<MaterialPropertyBlock> EffectiveBlocks(Renderer renderer)
        {
            var whole=new MaterialPropertyBlock();renderer.GetPropertyBlock(whole);yield return whole;
            for(int i=0;i<renderer.sharedMaterials.Length;i++){var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block,i);if(!block.isEmpty)yield return block;}
        }
        static void NegativeControls(EndfieldIlluminationPublisher publisher,EndfieldSkinReferenceFrame[] skin,EndfieldHairReferenceFrame[] hair,Renderer[] targets,Camera camera)
        {
            var frame=skin[0];var correction=frame.nativeToReference;
            try
            {
                var invalid=correction;invalid.m00=float.NaN;frame.nativeToReference=invalid;frame.Apply();
                CheckThat("nonfinite Skin correction clears all effective MPBs",frame.targetRenderers.All(r=>EffectiveBlocks(r).All(b=>b.GetFloat(SkinEnabled)==0)));
            }
            finally{frame.nativeToReference=correction;frame.Apply();}
            try{hair[0].enabled=false;CheckThat("disabled Hair clears effective MPBs",hair[0].targetRenderers.All(r=>EffectiveBlocks(r).All(b=>b.GetFloat(EndfieldHairReferenceFrame.EnabledId)==0)));}
            finally{hair[0].enabled=true;hair[0].Apply();}
            var offset=publisher.verifiedPaletteOriginLocalOffset;
            try
            {
                publisher.verifiedPaletteOriginLocalOffset=new Vector3(float.NaN,0,0);publisher.Apply(camera);
                CheckThat("nonfinite corrected origin fails closed",targets.All(r=>EffectiveBlocks(r).All(b=>b.GetVector(State)==Vector4.zero&&b.GetFloat("_EndfieldCharacterCubemapValid")==0)));
            }
            finally{publisher.verifiedPaletteOriginLocalOffset=offset;publisher.Apply(camera);}
            string evidence=publisher.paletteOriginEvidence;
            try{publisher.paletteOriginEvidence="";publisher.Apply(camera);CheckThat("missing origin evidence fails closed",targets.All(r=>EffectiveBlocks(r).All(b=>b.GetVector(State)==Vector4.zero)));}
            finally{publisher.paletteOriginEvidence=evidence;publisher.Apply(camera);}
        }
        static readonly string[] RootProperties={"RootT.x","RootT.y","RootT.z","RootQ.x","RootQ.y","RootQ.z","RootQ.w"};
        static bool Supported(string name)=>new[]{"m_LocalPosition.","m_LocalRotation.","m_LocalScale.","localEulerAnglesRaw.","localEulerAngles."}.Any(prefix=>name.StartsWith(prefix,StringComparison.Ordinal));
        static KeyValuePair<EditorCurveBinding,AnimationCurve>[] ReadVerifiedCurves(AnimationClip clip,Dictionary<string,LocalPose> rest,ClipResult result)
        {
            var all=AnimationUtility.GetCurveBindings(clip).Select(b=>new KeyValuePair<EditorCurveBinding,AnimationCurve>(b,AnimationUtility.GetEditorCurve(clip,b))).ToArray();
            Require(all.Length>0&&AnimationUtility.GetObjectReferenceCurveBindings(clip).Length==0,"Clip has no verified float curves or has unsupported object-reference animation: "+clip.name);
            result.bindingKinds=all.GroupBy(c=>(c.Key.type?.Name??"NULL")+"/"+c.Key.propertyName).Select(g=>g.Key+" count="+g.Count()).OrderBy(x=>x).ToList();
            var unknown=all.Where(c=>c.Value==null||!(c.Key.type==typeof(Transform)&&rest.ContainsKey(c.Key.path)&&Supported(c.Key.propertyName)
                ||c.Key.type==typeof(Animator)&&c.Key.path==""&&RootProperties.Contains(c.Key.propertyName))).ToArray();
            foreach(var curve in unknown)report.unsupportedBindings.Add(clip.name+" | "+curve.Key.path+" | "+curve.Key.type+" | "+curve.Key.propertyName+" | curve="+(curve.Value!=null));
            Require(unknown.Length==0,"Clip has unsupported/unverified bindings: "+clip.name+"; see unsupportedBindings.");
            var motion=all.Where(c=>c.Key.type==typeof(Animator)).ToArray();
            Require(motion.Length==7&&motion.Select(c=>c.Key.propertyName).Distinct().Count()==7,"Expected explicit seven-channel Animator root-motion contract.");
            foreach(var channel in motion)
            {
                float identity=channel.Key.propertyName=="RootQ.w"?1:0;
                // These actual source clips contain constant identity RootT/Q metadata.
                // Validate every key AND zero slopes (including weighted curves), rather
                // than silently dropping motion curves or sampling only their endpoints.
                Require(channel.Value.keys.Length>0&&channel.Value.keys.All(k=>Finite(k.time)&&Finite(k.value)&&Mathf.Abs(k.value-identity)<1e-6f
                    &&Finite(k.inTangent)&&Finite(k.outTangent)&&Mathf.Abs(k.inTangent)<1e-6f&&Mathf.Abs(k.outTangent)<1e-6f),
                    "Nonidentity/dynamic Animator root motion is unsupported by this independent oracle: "+clip.name+"/"+channel.Key.propertyName);
                foreach(float fraction in new[]{0f,.137f,.413f,.811f,1f})
                    Require(Mathf.Abs(channel.Value.Evaluate(clip.length*fraction)-identity)<1e-6f,"Nonidentity Animator root motion between keys.");
                result.validatedIdentityAnimatorRootChannels++;
            }
            Require(!clip.isHumanMotion,"Humanoid body/muscle evaluation is outside the generic Transform oracle.");
            var editor=all.Where(c=>c.Key.type==typeof(Transform)).ToArray();
            var runtime=ReadSerializedRuntimeCurves(clip,rest);
            Require(new HashSet<string>(editor.Select(c=>c.Key.path+"|"+c.Key.propertyName)).SetEquals(runtime.curves.Select(c=>c.Key.path+"|"+c.Key.propertyName)),"Editor/runtime Transform binding sets disagree: "+clip.name);
            result.runtimeClipAssetPath=runtime.path;result.runtimeClipSha256=runtime.sha256;result.runtimeTransformCurveCount=runtime.curves.Length;
            var editorByBinding=editor.ToDictionary(c=>c.Key.path+"|"+c.Key.propertyName,c=>c.Value);
            foreach(var curve in runtime.curves)
            foreach(float fraction in new[]{0f,.137f,.413f,.811f,1f})
                result.maximumEditorRuntimeScalarDifference=Mathf.Max(result.maximumEditorRuntimeScalarDifference,
                    Mathf.Abs(curve.Value.Evaluate(clip.length*fraction)-editorByBinding[curve.Key.path+"|"+curve.Key.propertyName].Evaluate(clip.length*fraction)));
            return runtime.curves;
        }
        static RuntimeCurves ReadSerializedRuntimeCurves(AnimationClip clip,Dictionary<string,LocalPose> rest)
        {
            if(runtimeCurveCache.TryGetValue(clip,out var cached))return cached;
            string path=AssetDatabase.GetAssetPath(clip);
            Require(!string.IsNullOrEmpty(path)&&path.EndsWith(".anim",StringComparison.OrdinalIgnoreCase)&&File.Exists(path),"Independent runtime oracle requires a standalone serialized .anim: "+clip.name);
            var curves=new List<KeyValuePair<EditorCurveBinding,AnimationCurve>>();
            string section=null;int dimensions=0;bool started=false,complete=false;var keys=new List<RuntimeKey>();RuntimeKey key=null;
            using(var stream=new StreamReader(path))
            {
                string line;
                while((line=stream.ReadLine())!=null)
                {
                    if(line.StartsWith("  m_",StringComparison.Ordinal))
                    {
                        Require(keys.Count==0,"Unterminated serialized runtime track in "+path);
                        if(line.StartsWith("  m_RotationCurves:",StringComparison.Ordinal)){section="m_LocalRotation.";dimensions=4;started=true;continue;}
                        if(line.StartsWith("  m_PositionCurves:",StringComparison.Ordinal)){section="m_LocalPosition.";dimensions=3;continue;}
                        if(line.StartsWith("  m_ScaleCurves:",StringComparison.Ordinal)){section="m_LocalScale.";dimensions=3;continue;}
                        if(line.StartsWith("  m_CompressedRotationCurves:",StringComparison.Ordinal)||line.StartsWith("  m_EulerCurves:",StringComparison.Ordinal))
                        {Require(line.TrimEnd().EndsWith("[]",StringComparison.Ordinal),"Compressed/Euler runtime tracks require a separate independent evaluator.");section=null;continue;}
                        if(line.StartsWith("  m_FloatCurves:",StringComparison.Ordinal)){complete=true;break;}
                        if(started)section=null;
                        continue;
                    }
                    if(section==null)continue;
                    string text=line.Trim();
                    if(text.StartsWith("time: ",StringComparison.Ordinal)){key=new RuntimeKey{time=RuntimeFloat(text.Substring(6))};keys.Add(key);}
                    else if(text.StartsWith("value: ",StringComparison.Ordinal)){Require(key!=null,"Runtime value without time.");key.value=RuntimeVector(text,dimensions);key.hasValue=true;}
                    else if(text.StartsWith("inSlope: ",StringComparison.Ordinal)){Require(key!=null,"Runtime slope without time.");key.inSlope=RuntimeVector(text,dimensions);key.hasInSlope=true;}
                    else if(text.StartsWith("outSlope: ",StringComparison.Ordinal)){Require(key!=null,"Runtime slope without time.");key.outSlope=RuntimeVector(text,dimensions);key.hasOutSlope=true;}
                    else if(text.StartsWith("weightedMode: ",StringComparison.Ordinal))Require(text=="weightedMode: 0","Weighted runtime TRS requires an explicit independent evaluator.");
                    else if(text.StartsWith("m_PreInfinity: ",StringComparison.Ordinal)||text.StartsWith("m_PostInfinity: ",StringComparison.Ordinal))Require(text.EndsWith(": 2",StringComparison.Ordinal),"Runtime TRS curve is not source constant extrapolation.");
                    else if(line.StartsWith("    path: ",StringComparison.Ordinal))
                    {
                        string trackPath=text.Substring(6);Require(rest.ContainsKey(trackPath)&&keys.Count>0,"Invalid serialized runtime track path/count: "+trackPath);
                        Require(keys.All(k=>k.hasValue&&k.hasInSlope&&k.hasOutSlope),"Incomplete runtime TRS key.");
                        for(int axis=0;axis<dimensions;axis++)
                        {
                            int component=axis;
                            var curve=new AnimationCurve(keys.Select(k=>new Keyframe(k.time,k.value[component],k.inSlope[component],k.outSlope[component])).ToArray())
                                {preWrapMode=WrapMode.ClampForever,postWrapMode=WrapMode.ClampForever};
                            curves.Add(new KeyValuePair<EditorCurveBinding,AnimationCurve>(EditorCurveBinding.FloatCurve(trackPath,typeof(Transform),section+"xyzw"[axis]),curve));
                        }
                        keys.Clear();key=null;
                    }
                }
            }
            Require(started&&complete&&keys.Count==0&&curves.Count>0,"Incomplete serialized runtime TRS sections: "+path);
            cached=new RuntimeCurves{path=path,sha256=Hash(path),curves=curves.ToArray()};runtimeCurveCache[clip]=cached;return cached;
        }
        static float RuntimeFloat(string text){float value;Require(float.TryParse(text,NumberStyles.Float,CultureInfo.InvariantCulture,out value)&&Finite(value),"Invalid serialized runtime float: "+text);return value;}
        static Vector4 RuntimeVector(string text,int dimensions)
        {
            int start=text.IndexOf('{'),end=text.LastIndexOf('}');Require(start>=0&&end>start,"Invalid runtime vector: "+text);
            var components=text.Substring(start+1,end-start-1).Split(',');Require(components.Length==dimensions,"Runtime vector dimension differs.");var result=new Vector4();
            for(int axis=0;axis<dimensions;axis++){var pair=components[axis].Split(':');Require(pair.Length==2&&pair[0].Trim()=="xyzw"[axis].ToString(),"Runtime vector component differs.");result[axis]=RuntimeFloat(pair[1]);}
            return result;
        }
        static Dictionary<string,LocalPose> EvaluateLocalPoses(Dictionary<string,LocalPose> rest,KeyValuePair<EditorCurveBinding,AnimationCurve>[] curves,float time)
        {
            var evaluated=rest.ToDictionary(p=>p.Key,p=>new LocalPose{p=p.Value.p,q=p.Value.q,s=p.Value.s});
            var eulers=new Dictionary<string,Vector3>();
            var quaternionPaths=new HashSet<string>();
            foreach(var item in curves)
            {
                var binding=item.Key;var pose=evaluated[binding.path];float value=item.Value.Evaluate(time);Require(Finite(value),"Nonfinite animation curve.");
                string name=binding.propertyName;int axis="xyzw".IndexOf(name[name.Length-1]);Require(axis>=0,"Unknown animation axis.");
                if(name.StartsWith("m_LocalPosition.",StringComparison.Ordinal)){var v=pose.p;v[axis]=value;pose.p=v;}
                else if(name.StartsWith("m_LocalScale.",StringComparison.Ordinal)){var v=pose.s;v[axis]=value;pose.s=v;}
                else if(name.StartsWith("m_LocalRotation.",StringComparison.Ordinal)){var v=pose.q;v[axis]=value;pose.q=v;quaternionPaths.Add(binding.path);}
                else {if(!eulers.TryGetValue(binding.path,out var v))v=pose.q.eulerAngles;v[axis]=value;eulers[binding.path]=v;}
            }
            foreach(var row in eulers)
            {
                var eulerRotation=Quaternion.Euler(row.Value);
                if(quaternionPaths.Contains(row.Key))Require(Difference(Matrix4x4.Rotate(eulerRotation),Matrix4x4.Rotate(evaluated[row.Key].q.normalized))<5e-3f,"Euler and quaternion animation representations disagree: "+row.Key);
                else evaluated[row.Key].q=eulerRotation;
            }
            return evaluated;
        }
        static SampleDiagnostic DiagnoseSample(Dictionary<string,LocalPose> rest,KeyValuePair<EditorCurveBinding,AnimationCurve>[] curves,float time,Dictionary<string,Transform> actual,Dictionary<string,Matrix4x4> expected)
        {
            var locals=EvaluateLocalPoses(rest,curves,time);
            var diagnostic=new SampleDiagnostic{time=time,maximumWorldErrorPath=actual.OrderByDescending(row=>Difference(row.Value.localToWorldMatrix,expected[row.Key])).First().Key};
            var differences=actual.Select(row=>
            {
                var t=row.Value;var p=locals[row.Key];return new LocalDiagnostic{path=row.Key,
                    matrixError=Difference(Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale),Matrix4x4.TRS(p.p,p.q.normalized,p.s)),
                    matrixErrorWithoutCurveQuaternionNormalization=Difference(Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale),Matrix4x4.TRS(p.p,p.q,p.s)),
                    positionError=Vector3.Distance(t.localPosition,p.p),scaleError=Vector3.Distance(t.localScale,p.s),
                    actualPosition=t.localPosition,expectedPosition=p.p,actualScale=t.localScale,expectedScale=p.s,actualRotation=t.localRotation,expectedRotation=p.q.normalized,rawCurveRotation=p.q,
                    actualRotationSquaredLength=Quaternion.Dot(t.localRotation,t.localRotation),rawCurveRotationSquaredLength=Quaternion.Dot(p.q,p.q)};
            }).OrderByDescending(row=>row.matrixError).Take(5).ToList();
            diagnostic.maximumLocalMatrixError=differences.Max(row=>row.matrixError);
            foreach(var difference in differences)
            {
                foreach(var curve in curves.Where(c=>c.Key.path==difference.path))
                {
                    var keys=curve.Value.keys;int lower=0;while(lower+1<keys.Length&&keys[lower+1].time<=time)lower++;
                    for(int i=Math.Max(0,lower-1);i<=Math.Min(keys.Length-1,lower+2);i++)
                    {var k=keys[i];difference.nearbyRuntimeKeys.Add(curve.Key.propertyName+" key="+i+" t="+k.time.ToString("R")+" v="+k.value.ToString("R")+" in="+k.inTangent.ToString("R")+" out="+k.outTangent.ToString("R")+" weighted="+k.weightedMode+" weights="+k.inWeight.ToString("R")+","+k.outWeight.ToString("R"));}
                }
            }
            diagnostic.largestLocalDifferences=differences;return diagnostic;
        }
        static Dictionary<string,Matrix4x4> EvaluateHierarchy(Dictionary<string,LocalPose> rest,KeyValuePair<EditorCurveBinding,AnimationCurve>[] curves,float time,Matrix4x4 parent)
        {
            var evaluated=EvaluateLocalPoses(rest,curves,time);
            var result=new Dictionary<string,Matrix4x4>();
            foreach(var item in evaluated.OrderBy(p=>p.Key.Count(c=>c=='/')).ThenBy(p=>p.Key.Length))
            {
                string path=item.Key;var pose=item.Value;Require(Finite(pose.p)&&Finite(pose.s),"Nonfinite independent local pose.");
                Matrix4x4 preceding=path==""?parent:result[path.Contains("/")?path.Substring(0,path.LastIndexOf('/')):""];
                Require(Finite(pose.q.x)&&Finite(pose.q.y)&&Finite(pose.q.z)&&Finite(pose.q.w)
                    &&Quaternion.Dot(pose.q,pose.q)>1e-12f,"Invalid independent animation quaternion.");
                var q=pose.q.normalized;result[path]=preceding*Matrix4x4.TRS(pose.p,q,pose.s);
            }
            return result;
        }
        static T Read<T>(string path){if(!File.Exists(path))throw new FileNotFoundException("Required independent audit input missing.",path);return JsonUtility.FromJson<T>(File.ReadAllText(path));}
        static string Hash(string path){using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-","");}
        static string Relative(string path){int slash=path.IndexOf('/');Require(slash>=0,"Source root prefix missing.");return path.Substring(slash+1);}
        static Matrix4x4 RawMatrix(RawNode node)=>new Matrix4x4(Vector(node.nativeWorldColumnX,0),Vector(node.nativeWorldColumnY,0),Vector(node.nativeWorldColumnZ,0),Vector(node.nativeWorldPosition,1));
        static Vector4 Vector(float[] row,float w){Require(row?.Length==3&&row.All(Finite),"Invalid raw source vector.");return new Vector4(row[0],row[1],row[2],w);}
        static Matrix4x4 Matrix(float[] values){Require(values?.Length==16&&values.All(Finite),"Invalid independent fixture matrix.");var result=new Matrix4x4();for(int i=0;i<16;i++)result[i]=values[i];return result;}
        static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
        static bool Finite(Vector3 value)=>Finite(value.x)&&Finite(value.y)&&Finite(value.z);
        static bool Finite(Matrix4x4 value){for(int i=0;i<16;i++)if(!Finite(value[i]))return false;return true;}
        static float VectorError(Vector4 a,Vector4 b){Require(Finite(a.x)&&Finite(a.y)&&Finite(a.z)&&Finite(a.w)&&Finite(b.x)&&Finite(b.y)&&Finite(b.z)&&Finite(b.w),"Nonfinite published frame vector.");return Mathf.Max(Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y)),Mathf.Max(Mathf.Abs(a.z-b.z),Mathf.Abs(a.w-b.w)));}
        static bool Near(Vector4 a,Vector4 b,float tolerance)=>VectorError(a,b)<=tolerance;
        static float Difference(Matrix4x4 a,Matrix4x4 b){Require(Finite(a)&&Finite(b),"Nonfinite compared matrix.");float maximum=0;for(int i=0;i<16;i++)maximum=Mathf.Max(maximum,Mathf.Abs(a[i]-b[i]));return maximum;}
        static void Require(bool value,string message){if(!value)throw new InvalidDataException(message);}
        static void CheckThat(string name,bool passed,string detail=""){report.checks.Add(new Check{name=name,passed=passed,detail=detail});}
    }
}
