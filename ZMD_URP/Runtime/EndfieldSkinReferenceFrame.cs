using System.Collections.Generic;
using UnityEngine;

namespace HoShader.ZMDURP
{
    /// <summary>Explicit Skin frame input, with source and adapter provenance kept distinct.</summary>
    [ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(10000)]
    public sealed class EndfieldSkinReferenceFrame : MonoBehaviour
    {
        public enum FrameEvidence { Adapter, SourceIdentified, CapturedFrame }
        public Transform referenceFrame;
        public Matrix4x4 nativeToReference=Matrix4x4.identity;
        public FrameEvidence evidenceKind;
        [TextArea] public string sourceEvidence;
        public Renderer[] targetRenderers;
        MaterialPropertyBlock block;
        readonly HashSet<Renderer> previous=new HashSet<Renderer>();
        readonly HashSet<Renderer> current=new HashSet<Renderer>();
        void OnEnable(){Apply();}
        void OnValidate(){if(isActiveAndEnabled)Apply();}
        void LateUpdate(){Apply();}
        void OnDisable(){Clear();}
        void OnDestroy(){Clear();}
        public void Apply()
        {
            if(block==null)block=new MaterialPropertyBlock();current.Clear();
            if(!isActiveAndEnabled){Clear();return;}
            foreach(var target in targetRenderers??System.Array.Empty<Renderer>())if(target!=null)current.Add(target);
            foreach(var target in previous)if(target!=null&&!current.Contains(target))Publish(target,Matrix4x4.identity,false);
            Matrix4x4 matrix=referenceFrame!=null?referenceFrame.localToWorldMatrix*nativeToReference:Matrix4x4.identity;
            bool valid=referenceFrame!=null&&!string.IsNullOrWhiteSpace(sourceEvidence)&&EndfieldHairReferenceFrame.IsValidFrame(matrix);
            foreach(var target in current)Publish(target,matrix,valid);
            previous.Clear();foreach(var target in current)previous.Add(target);
        }
        void Publish(Renderer target,Matrix4x4 matrix,bool valid)
        {
            if(target==null)return;EndfieldPropertyBlocks.Modify(target,block,destination=>{
            destination.SetFloat("_SkinNativeReferenceFrameEnabled",valid?1:0);
            if(valid)
            {
                destination.SetVector("_SkinNativeReferenceFrameX",matrix.GetColumn(0));
                destination.SetVector("_SkinNativeReferenceFrameY",matrix.GetColumn(1));
                destination.SetVector("_SkinNativeReferenceFrameZ",matrix.GetColumn(2));
                destination.SetVector("_SkinNativeReferenceFrameOrigin",matrix.GetColumn(3));
            }
            });
        }
        void Clear()
        {
            if(block==null)block=new MaterialPropertyBlock();
            foreach(var target in previous)Publish(target,Matrix4x4.identity,false);previous.Clear();
        }
    }
}
