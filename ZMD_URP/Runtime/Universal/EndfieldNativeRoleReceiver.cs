using System;
using UnityEngine;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Explicit source74 receiver profile. Presence requests native
    /// inputs even when disabled/invalid: it must never select old geometry.</summary>
    [ExecuteAlways,DisallowMultipleComponent,RequireComponent(typeof(Camera))]
    public sealed class EndfieldNativeRoleReceiver : MonoBehaviour
    {
        public Transform subject;
        public EndfieldPunctualPublisher sourceFrame;
        public Matrix4x4 sourceToWorld=Matrix4x4.identity;
        [TextArea] public string sourceEvidence;
        public string LastStatus {get;internal set;}="Not rendered.";
        public bool LastPublished {get;internal set;}
        public sealed class Readback
        {public string label,error;public byte[] bytes;public int camera,frame,width,height;}
        Action<Readback> pending;
        public void RequestInputReadbacks(Action<Readback> callback)
        {if(callback==null||pending!=null)throw new ArgumentException("Require one next-camera native Role readback.");pending=callback;}
        internal Action<Readback> TakeReadbacks(){var result=pending;pending=null;return result;}
        // Transient A/B:1 geometric normal,2 source40-49 rather than58 depth.
        [NonSerialized] public int inputsForDiagnostics;
        static readonly string[] Programs={"e24a99a76178cdf5","e24a99a76178cdf5","78015be8a27acd24",
            "69107d3c6860ba9a","816908364e93e433","816908364e93e433","816908364e93e433",
            "00cf31fc5c40c10d","f3926abc95fa801a","f3926abc95fa801a"};
        static readonly int[] Modes={2,2,3,2,3,3,3,1,3,3};
        internal bool TryBuild(EndfieldNativePreGB normals,EndfieldNativeRimDepth depth,
            EndfieldCharacterShadow shadow,out string reason)
        {
            if(!isActiveAndEnabled||subject==null||sourceFrame==null||!sourceFrame.isActiveAndEnabled
                ||!sourceFrame.transform.IsChildOf(subject)||!EndfieldNativeRimDepth.Rigid(sourceToWorld)
                ||!sourceFrame.sourceToWorld.Equals(sourceToWorld)||normals==null||!normals.isActiveAndEnabled
                ||normals.subject!=subject||normals.bindings?.Length!=10||depth==null||!depth.isActiveAndEnabled
                ||depth.subject!=subject||depth.sourceFrame!=sourceFrame||!depth.sourceToWorld.Equals(sourceToWorld)
                ||shadow==null||shadow.subject!=subject||shadow.punctualPublisher!=sourceFrame
                ||!shadow.CapturedSourceToWorld.Equals(sourceToWorld)||string.IsNullOrWhiteSpace(sourceEvidence))
            {reason="Require explicitly installed source74 actor/profile, ten original PreGB draws and complete50-58 depth with matching source map.";return false;}
            for(int i=0;i<10;i++)
            {
                var binding=normals.bindings[i];
                if(binding==null||binding.sourceEvent!=40+i||binding.packedOwner!=258||binding.normalMode!=Modes[i]
                    ||binding.sourceProgram==null||!binding.sourceProgram.Contains("/PS"+Programs[i]+"; PS DXBC ")
                    ||binding.renderer==null||!binding.renderer.transform.IsChildOf(subject))
                {reason="Source74 requires the qualified Ardelia40-49 programs, mapped normals and exact owner258.";return false;}
            }
            reason=string.Empty;return true;
        }
    }
}
