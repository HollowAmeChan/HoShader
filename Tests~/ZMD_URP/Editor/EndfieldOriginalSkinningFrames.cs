using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    // Public DTO fields below are populated by JsonUtility, not assignments.
#pragma warning disable 0649
    // Game source data is read only in the isolated project, never bundled in the UPM.
    public static class EndfieldOriginalSkinningFrames
    {
        const string InputsPath="ProjectSettings/EndfieldSkinningFrames.json";
        [Serializable] public sealed class Node
        {
            public string path,pathId,cab;
            public Vector4 columnX,columnY,columnZ,origin;
            public Matrix4x4 Matrix=>new Matrix4x4(columnX,columnY,columnZ,origin);
        }
        [Serializable] public sealed class SourceRenderer { public string name,cab,pathId,rootBoneCab,rootBonePathId; }
        [Serializable] sealed class NativeNode
        {
            public string path,pathId,cab;
            public float[] nativeWorldColumnX,nativeWorldColumnY,nativeWorldColumnZ,nativeWorldPosition;
        }
        [Serializable] sealed class NativeRenderer { public string name,cab,rendererPathId;public NativeNode rootBoneSource; }
        [Serializable] sealed class NativeDocument { public string schema;public int rendererCount,transformCount;public NativeNode[] transforms;public NativeRenderer[] renderers; }
        [Serializable] public sealed class Inputs
        {
            public string schema,source,sha256,qualification;
            public Node[] nodes;
            public SourceRenderer[] renderers;
        }
        [Serializable] sealed class Binding
        {
            public string renderer,rendererPathId,sourceRootBone,sourceRootBonePathId,importedRootBone;
            public float[] sourceRest,importedRest,nativeToReference;
            public float restPositionError,restMatrixReconstructionError;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-source-palette-binding-v1",source,sha256,qualification;
            public string producer="Current UnityPlayer 0x75C90 -> 0x76AB0 resolves renderer rootBone (fallback component Transform); 0x76390 localToWorld -> 0x8BC60 affine -> 0xC8BD70 header rows; bone matrices start at +0x30. See native_palette_header_emulation.json in source work area.";
            public float[] sourceToPreview;
            public int validatedBonePositions;
            public float maximumBonePositionResidual;
            public List<Binding> bindings=new List<Binding>();
        }
        static Inputs inputs;
        static Transform paletteOrigin;
        static Vector3 paletteOriginOffset;
        static string paletteEvidence;
        public static Matrix4x4 SourceToPreview { get; private set; }=Matrix4x4.identity;
        struct ReferenceBinding { public Transform reference;public Matrix4x4 correction; }
        static readonly Dictionary<string,ReferenceBinding> sourceReferences=new Dictionary<string,ReferenceBinding>();
        public static void Configure(GameObject actor,SkinnedMeshRenderer[] renderers,string results)
        {
            paletteOrigin=null;paletteOriginOffset=Vector3.zero;paletteEvidence=null;
            sourceReferences.Clear();SourceToPreview=Matrix4x4.identity;
            if(!EndfieldOriginalMaterials.Enabled)return;
            if(!File.Exists(InputsPath))throw new FileNotFoundException("Recovered original palette evidence is required; regenerate the isolated inputs.",InputsPath);
            inputs=JsonUtility.FromJson<Inputs>(File.ReadAllText(InputsPath));
            if(inputs?.schema!="endfield-isolated-skinning-frames-v1"||inputs.nodes==null||inputs.renderers?.Length!=12
                ||string.IsNullOrWhiteSpace(inputs.sha256))throw new InvalidDataException("Incomplete original palette frame DTO.");
            ValidateSource(inputs,renderers);
            var nodes=inputs.nodes.ToDictionary(n=>Identity(n.cab,n.pathId));
            var transforms=actor.GetComponentsInChildren<Transform>(true);
            Node Source(string name)=>One(inputs.nodes.Where(n=>n.path.EndsWith("/"+name,StringComparison.Ordinal)),"source "+name);
            Transform Target(string name)=>One(transforms.Where(t=>t.name==name),"imported "+name);
            Matrix4x4 sourceFrame=AnatomicalFrame(Source("Bip001_Pelvis").origin,Source("Bip001_Head").origin,
                Source("Bip001_L_Clavicle").origin,Source("Bip001_R_Clavicle").origin);
            Matrix4x4 targetFrame=AnatomicalFrame(Target("Bip001_Pelvis").position,Target("Bip001_Head").position,
                Target("Bip001_L_Clavicle").position,Target("Bip001_R_Clavicle").position);
            Matrix4x4 sourceToPreview=targetFrame*sourceFrame.inverse;
            SourceToPreview=sourceToPreview;
            // Capture corrections in actual imported REST, before the builder samples
            // an animation. Followers must not derive a new correction from a posed rig.
            foreach(var source in inputs.nodes)
            {
                string relative=source.path.Substring(source.path.IndexOf('/')+1);
                var matching=transforms.Where(t=>AnimationUtility.CalculateTransformPath(t,actor.transform)==relative).ToArray();
                if(matching.Length!=1)continue;
                sourceReferences.Add(Identity(source.cab,source.pathId),new ReferenceBinding{
                    reference=matching[0],correction=matching[0].worldToLocalMatrix*sourceToPreview*source.Matrix});
            }
            var report=new Report{source=inputs.source,sha256=inputs.sha256,qualification=inputs.qualification,sourceToPreview=Array(sourceToPreview)};
            foreach(var source in inputs.nodes.Where(n=>n.path.Contains("/Bip001")&&n.path.Split('/').Last().StartsWith("Bip001",StringComparison.Ordinal)))
            {
                string name=source.path.Split('/').Last();var matching=transforms.Where(t=>t.name==name).ToArray();
                if(matching.Length!=1)continue;
                report.maximumBonePositionResidual=Mathf.Max(report.maximumBonePositionResidual,
                    Vector3.Distance(sourceToPreview.MultiplyPoint3x4(source.origin),matching[0].position));
                report.validatedBonePositions++;
            }
            if(report.validatedBonePositions<30||report.maximumBonePositionResidual>0.001f)
                throw new InvalidDataException("Source/preview rest-coordinate mapping failed: "+report.validatedBonePositions+" bones, residual="+report.maximumBonePositionResidual);
            foreach(var group in inputs.renderers.GroupBy(r=>Identity(r.rootBoneCab,r.rootBonePathId)))
            {
                if(!nodes.TryGetValue(group.Key,out Node source))throw new InvalidDataException("Missing source rootBone "+group.Key);
                string relative=source.path.Substring(source.path.IndexOf('/')+1);
                var reference=One(transforms.Where(t=>AnimationUtility.CalculateTransformPath(t,actor.transform)==relative),"exact rootBone path "+relative);
                Matrix4x4 expected=sourceToPreview*source.Matrix;
                Matrix4x4 correction=reference.worldToLocalMatrix*expected;
                if(!EndfieldHairReferenceFrame.IsValidFrame(correction))throw new InvalidDataException("Invalid recovered frame correction.");
                var targets=group.Select(r=>One(renderers.Where(t=>t.name==r.name),"renderer "+r.name)).ToArray();
                string evidence="SOURCE IDENTIFIED: renderer rootBone PPtr "+source.cab+"/"+source.pathId+" -> "+source.path
                    +"; current native palette header producer; imported fixed coordinate correction from source-rest evidence SHA256="+inputs.sha256
                    +". Current pose follows imported animation; this does not claim a captured current-game animation frame.";
                var skin=reference.gameObject.AddComponent<EndfieldSkinReferenceFrame>();
                skin.referenceFrame=reference;skin.nativeToReference=correction;skin.evidenceKind=EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified;
                skin.sourceEvidence=evidence;skin.targetRenderers=targets;skin.Apply();
                var hairTargets=targets.Where(t=>t.sharedMaterials.Any(m=>m!=null&&m.GetFloat("_MaterialType")>2.5f&&m.GetFloat("_MaterialType")<3.5f)).ToArray();
                if(hairTargets.Length>0)
                {
                    var hair=reference.gameObject.AddComponent<EndfieldHairReferenceFrame>();hair.referenceFrame=reference;
                    hair.nativeToReference=correction;hair.sourceEvidence=evidence;hair.targetRenderers=hairTargets;hair.Apply();
                }
                foreach(var entry in group)
                {
                    var binding=new Binding{renderer=entry.name,rendererPathId=entry.pathId,sourceRootBone=source.path,
                        sourceRootBonePathId=source.pathId,importedRootBone=relative,sourceRest=Array(expected),
                        importedRest=Array(reference.localToWorldMatrix),nativeToReference=Array(correction),
                        restPositionError=Vector3.Distance(expected.GetColumn(3),reference.position),
                        restMatrixReconstructionError=Difference(reference.localToWorldMatrix*correction,expected)};
                    if(binding.restPositionError>0.001f||binding.restMatrixReconstructionError>1e-5f)throw new InvalidDataException("Recovered frame rest binding failed: "+entry.name);
                    report.bindings.Add(binding);
                    if(entry.name.Contains("_face_")){paletteOrigin=reference;paletteOriginOffset=correction.GetColumn(3);paletteEvidence=evidence;}
                }
            }
            if(report.bindings.Count!=renderers.Length||paletteOrigin==null)throw new InvalidDataException("Original renderer/frame coverage is incomplete.");
            File.WriteAllText(Path.Combine(results,"source-palette-bindings.json"),JsonUtility.ToJson(report,true));
        }
        public static void BindOrigin(EndfieldIlluminationPublisher publisher)
        {
            if(publisher==null)return;
            if(paletteOrigin==null)throw new InvalidDataException("Native Face palette origin was not configured.");
            publisher.verifiedPaletteOrigin=paletteOrigin;publisher.verifiedPaletteOriginLocalOffset=paletteOriginOffset;
            publisher.paletteOriginEvidence=paletteEvidence;publisher.permitGeometricProbeAdapter=false;
        }
        public static void GetSourceReference(string cab,string pathId,out Transform reference,out Matrix4x4 correction)
        {
            if(!sourceReferences.TryGetValue(Identity(cab,pathId),out var binding)||binding.reference==null)
                throw new InvalidDataException("Missing source-rest follower reference: "+cab+"/"+pathId);
            reference=binding.reference;correction=binding.correction;
        }
        public static void GetFollowerReference(string pathId,string expectedName,out Transform reference,out Matrix4x4 correction)
        {
            var node=One(inputs.nodes.Where(n=>n.pathId==pathId&&n.path.EndsWith("/"+expectedName,StringComparison.Ordinal)),"source follower CAB/PPtr/path");
            GetSourceReference(node.cab,node.pathId,out reference,out correction);
        }
        static T One<T>(IEnumerable<T> values,string description)
        {var result=values.ToArray();if(result.Length!=1)throw new InvalidDataException("Expected exactly one "+description+", found "+result.Length);return result[0];}
        static Matrix4x4 AnatomicalFrame(Vector3 pelvis,Vector3 head,Vector3 left,Vector3 right)
        {
            Vector3 up=(head-pelvis).normalized,x=Vector3.ProjectOnPlane(right-left,up).normalized,z=Vector3.Cross(x,up).normalized;
            if(up.sqrMagnitude<.99f||x.sqrMagnitude<.99f||z.sqrMagnitude<.99f)throw new InvalidDataException("Degenerate source rest frame.");
            return Matrix4x4.TRS(pelvis,Quaternion.LookRotation(z,up),Vector3.one);
        }
        static float[] Array(Matrix4x4 matrix){var values=new float[16];for(int i=0;i<16;i++)values[i]=matrix[i];return values;}
        static float Difference(Matrix4x4 a,Matrix4x4 b){float max=0;for(int i=0;i<16;i++)max=Mathf.Max(max,Mathf.Abs(a[i]-b[i]));return max;}
        static string Identity(string cab,string id)
        {if(string.IsNullOrWhiteSpace(cab)||string.IsNullOrWhiteSpace(id))throw new InvalidDataException("Missing original object identity.");return cab+":"+id;}
        static void ValidateSource(Inputs input,SkinnedMeshRenderer[] actual)
        {
            if(input.nodes.Length<30||input.renderers.Select(r=>r.name).Distinct().Count()!=12
                ||input.renderers.Select(r=>Identity(r.cab,r.pathId)).Distinct().Count()!=12
                ||!input.renderers.Select(r=>r.name).OrderBy(x=>x).SequenceEqual(actual.Select(r=>r.name).OrderBy(x=>x)))
                throw new InvalidDataException("Source and actual renderer identities are not one-to-one.");
            if(!File.Exists(input.source))throw new FileNotFoundException("Original source-frame evidence missing.",input.source);
            string hash;using(var sha=SHA256.Create())using(var stream=File.OpenRead(input.source))hash=BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
            if(!string.Equals(hash,input.sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original palette evidence hash changed.");
            var original=JsonUtility.FromJson<NativeDocument>(File.ReadAllText(input.source));
            if(original?.schema!="endfield-endmin-native-palette-source-rest-frames-v2"||original.rendererCount!=12
                ||original.transforms?.Length!=original.transformCount||original.renderers?.Length!=12)
                throw new InvalidDataException("Original palette evidence schema/coverage is invalid.");
            var originalNodes=original.transforms.ToDictionary(n=>Identity(n.cab,n.pathId));
            if(originalNodes.Count!=input.nodes.Length)throw new InvalidDataException("Source Transform coverage changed.");
            foreach(var node in input.nodes)
            {
                if(!originalNodes.TryGetValue(Identity(node.cab,node.pathId),out var source)||node.path!=source.path
                    ||!Matches(node.columnX,source.nativeWorldColumnX,0)||!Matches(node.columnY,source.nativeWorldColumnY,0)
                    ||!Matches(node.columnZ,source.nativeWorldColumnZ,0)||!Matches(node.origin,source.nativeWorldPosition,1))
                    throw new InvalidDataException("Prepared frame differs from original Transform: "+node.path);
            }
            foreach(var renderer in input.renderers)
            {
                var source=One(original.renderers.Where(r=>Identity(r.cab,r.rendererPathId)==Identity(renderer.cab,renderer.pathId)),"original renderer PPtr");
                if(source.name!=renderer.name||Identity(source.rootBoneSource.cab,source.rootBoneSource.pathId)!=Identity(renderer.rootBoneCab,renderer.rootBonePathId))
                    throw new InvalidDataException("Prepared rootBone PPtr differs from original renderer: "+renderer.name);
            }
        }
        static bool Matches(Vector4 value,float[] original,float w)
        {
            if(original?.Length!=3||value.w!=w)return false;
            for(int i=0;i<3;i++)if(float.IsNaN(value[i])||float.IsInfinity(value[i])||value[i]!=original[i])return false;
            return true;
        }
    }
#pragma warning restore 0649
}
