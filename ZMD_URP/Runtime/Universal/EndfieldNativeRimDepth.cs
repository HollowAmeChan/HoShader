using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Original actor50..52 hulls and stage53..54. These continue a
    /// private copy of source40..49, not URP scene depth or normal attachments.</summary>
    [ExecuteAlways,DisallowMultipleComponent,RequireComponent(typeof(Camera))]
    public sealed class EndfieldNativeRimDepth : MonoBehaviour
    {
        [Serializable] public sealed class HullBinding
        {
            public int sourceEvent;
            public SkinnedMeshRenderer renderer;
            public Material material;
            public int materialSlot;
            public string sourceProgram;
        }
        [Serializable] public sealed class StageBinding
        {
            public int sourceEvent;
            public Mesh mesh;
            public Matrix4x4 sourceObjectToWorld;
            public string sourceProgram;
        }
        public Transform subject;
        public EndfieldPunctualPublisher sourceFrame;
        public Matrix4x4 sourceToWorld=Matrix4x4.identity;
        public HullBinding[] hulls=Array.Empty<HullBinding>();
        public StageBinding[] stage=Array.Empty<StageBinding>();
        [TextArea] public string sourceEvidence;
        // Transient A/B only: 0 source58, 1 URP depth, 2 no Forward inputs,
        // 3 source58 without negative-shadow-index radial eligibility.
        [NonSerialized] public int forwardHairRimForDiagnostics;
        public string LastForwardHairRimStatus {get;internal set;}="Not rendered.";
        public int LastExecutedCameraInstanceId {get;internal set;}
        public int LastExecutedFrame {get;internal set;}=-1;
        public int LastExecutedHullDrawCount {get;internal set;}
        public int LastExecutedStageDrawCount {get;internal set;}
        public string LastStatus {get;internal set;}="Not rendered.";
        public sealed class Readback
        {public string label,error;public byte[] bytes;public int camera,frame,width,height;}
        Action<Readback> pending;
        public void RequestReadback(Action<Readback> callback)
        {
            if(callback==null||pending!=null)throw new ArgumentException("Require one next-camera source-depth readback.");
            pending=callback;
        }
        internal Action<Readback> TakeReadback(){var result=pending;pending=null;return result;}
        internal readonly struct HullDraw
        {
            internal readonly SkinnedMeshRenderer renderer;
            internal readonly Material material;
            internal readonly int submesh,pass;
            readonly int slot;
            readonly EndfieldNativePreGB.Draw preGB;
            readonly float[] values;
            readonly Texture mask;
            static readonly string[] Scalars={"_OutlineWidth","_OutlineOffsetZ","_OutlineAverageNormal","_OutlineMaskEnable"};
            internal HullDraw(HullBinding binding,EndfieldNativePreGB.Binding original)
            {
                renderer=binding.renderer;material=binding.material;slot=binding.materialSlot;
                submesh=Mathf.Min(slot,renderer.sharedMesh.subMeshCount-1);pass=material.FindPass("EndfieldNativeRimDepthHull");
                preGB=new EndfieldNativePreGB.Draw(original);values=new float[Scalars.Length];
                for(int i=0;i<values.Length;i++)values[i]=material.GetFloat(Scalars[i]);
                mask=material.GetTexture("_OutlineMask");
            }
            internal bool Matches()
            {
                if(!preGB.MatchesMaterial()||pass<0||material.FindPass("EndfieldNativeRimDepthHull")!=pass
                    ||!material.GetShaderPassEnabled("EndfieldNativeRimDepthHull")||material.GetTexture("_OutlineMask")!=mask)return false;
                var rendererBlock=new MaterialPropertyBlock();var indexBlock=new MaterialPropertyBlock();
                renderer.GetPropertyBlock(rendererBlock);renderer.GetPropertyBlock(indexBlock,slot);
                for(int i=0;i<values.Length;i++)
                {
                    int id=Shader.PropertyToID(Scalars[i]);
                    if(!float.IsFinite(values[i])||material.GetFloat(id)!=values[i]
                        ||rendererBlock.HasFloat(id)&&rendererBlock.GetFloat(id)!=values[i]
                        ||indexBlock.HasFloat(id)&&indexBlock.GetFloat(id)!=values[i])return false;
                }
                int maskId=Shader.PropertyToID("_OutlineMask");
                return (!rendererBlock.HasTexture(maskId)||rendererBlock.GetTexture(maskId)==mask)
                    &&(!indexBlock.HasTexture(maskId)||indexBlock.GetTexture(maskId)==mask);
            }
        }
        internal readonly struct StageDraw
        {
            internal readonly Mesh mesh;
            internal readonly Matrix4x4 objectToSource;
            internal readonly int pass;
            readonly int vertices,indices;
            internal StageDraw(StageBinding binding,Material material)
            {
                mesh=binding.mesh;objectToSource=binding.sourceObjectToWorld;
                vertices=mesh.vertexCount;indices=(int)mesh.GetIndexCount(0);
                pass=material.FindPass(binding.sourceEvent==53?"EndfieldNativeRimDepthSphere":"EndfieldNativeRimDepthFloor");
            }
            internal bool Matches()=>mesh!=null&&mesh.vertexCount==vertices&&mesh.subMeshCount==1
                &&mesh.GetIndexCount(0)==indices&&mesh.GetTopology(0)==MeshTopology.Triangles&&pass>=0;
        }
        internal bool TryBuild(EndfieldNativePreGB original,out HullDraw[] hullDraws,out StageDraw[] stageDraws,
            out Material utility,out string reason)
        {
            hullDraws=null;stageDraws=null;utility=null;
            if(!isActiveAndEnabled||subject==null||original==null||!original.isActiveAndEnabled||original.subject!=subject||original.bindings?.Length!=10
                ||sourceFrame==null||!sourceFrame.transform.IsChildOf(subject)||!sourceFrame.sourceToWorld.Equals(sourceToWorld)
                ||hulls?.Length!=3||stage?.Length!=2||string.IsNullOrWhiteSpace(sourceEvidence)||!Rigid(sourceToWorld))
                return Fail("Require the complete source50..54 contract and matching source40..49 actor/frame.",out reason);
            var hs=new List<HullDraw>();
            for(int i=0;i<3;i++)
            {
                var binding=hulls[i];EndfieldNativePreGB.Binding pre=null;
                if(binding==null||binding.sourceEvent!=50+i||binding.renderer==null||binding.material==null
                    ||string.IsNullOrWhiteSpace(binding.sourceProgram))return Fail("Incomplete source hull identity/order.",out reason);
                foreach(var entry in original.bindings)
                    if(entry.sourceEvent==47+i&&entry.renderer==binding.renderer&&entry.material==binding.material
                        &&entry.materialSlot==binding.materialSlot){pre=entry;break;}
                if(pre==null)return Fail("A source hull must reuse its original47..49 actor/material slot.",out reason);
                var draw=new HullDraw(binding,pre);
                if(!draw.Matches())return Fail("Source hull material/clip/stencil/outline inputs changed.",out reason);
                hs.Add(draw);
            }
            utility=hulls[0].material;
            if(utility.FindPass("EndfieldNativeRimDepthCopy")<0)return Fail("Source depth-copy pass missing.",out reason);
            var ss=new List<StageDraw>();
            for(int i=0;i<2;i++)
            {
                var binding=stage[i];
                if(binding==null||binding.sourceEvent!=53+i||binding.mesh==null||binding.mesh.subMeshCount!=1
                    ||binding.mesh.vertexCount!=(i==0?509:4)||binding.mesh.GetIndexCount(0)!=(i==0?2304:6)
                    ||string.IsNullOrWhiteSpace(binding.sourceProgram)||!Affine(binding.sourceObjectToWorld))
                    return Fail("Require the exact source SphereOutside/CharFloorEffect geometry/order and transforms.",out reason);
                var draw=new StageDraw(binding,utility);
                if(!draw.Matches())return Fail("Source stage geometry/pass changed.",out reason);
                ss.Add(draw);
            }
            hullDraws=hs.ToArray();stageDraws=ss.ToArray();reason=string.Empty;return true;
        }
        internal static bool Rigid(Matrix4x4 m)
        {
            if(!Affine(m))return false;
            Vector3 x=m.GetColumn(0),y=m.GetColumn(1),z=m.GetColumn(2);
            return Mathf.Abs(x.sqrMagnitude-1)<1e-4f&&Mathf.Abs(y.sqrMagnitude-1)<1e-4f&&Mathf.Abs(z.sqrMagnitude-1)<1e-4f
                &&Mathf.Abs(Vector3.Dot(x,y))<1e-4f&&Mathf.Abs(Vector3.Dot(x,z))<1e-4f&&Mathf.Abs(Vector3.Dot(y,z))<1e-4f
                &&Mathf.Abs(Vector3.Dot(Vector3.Cross(x,y),z)-1)<1e-4f;
        }
        static bool Affine(Matrix4x4 m)
        {for(int i=0;i<16;i++)if(!float.IsFinite(m[i]))return false;return m.m30==0&&m.m31==0&&m.m32==0&&m.m33==1;}
        static bool Fail(string message,out string reason){reason=message;return false;}
    }
}
