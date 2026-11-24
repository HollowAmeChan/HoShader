using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Explicitly selected original opaque Outline94 caller. This is
    /// qualified only for Ardelia Hair01; other opaque variants remain separate.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class EndfieldNativeOpaqueOutline : MonoBehaviour
    {
        public const string Program = "75576a00d3d97fdf";
        public Transform subject;
        public SkinnedMeshRenderer sourceRenderer;
        public Material sourceMaterial;
        public int materialSlot;
        public string sourceProgram;
        [TextArea] public string sourceEvidence;
        [SerializeField] Vector4[] capturedFog;
        [SerializeField] Matrix4x4 sourceToWorld=Matrix4x4.identity;
        [SerializeField,TextArea] string sourceFogEvidence;
        public void SetFogContract(byte[] sourceGlobals,Matrix4x4 sourceToPreview,string evidence)
        {
            capturedFog=EndfieldSourceFogInputs.ReadGlobals(sourceGlobals,sourceToPreview,evidence);
            sourceToWorld=sourceToPreview;sourceFogEvidence=evidence;
        }
        internal bool TryGetFog(Camera camera,out Vector4[] fog,out Matrix4x4 worldToSource,
            out Vector4 sourceCamera,out Vector4 sourceBackward,out string reason)
            =>EndfieldSourceFogInputs.TryGet(camera,capturedFog,sourceToWorld,sourceFogEvidence,null,
                out fog,out worldToSource,out sourceCamera,out sourceBackward,out reason);
        public int LastExecutedCameraInstanceId { get; internal set; }
        public int LastExecutedFrame { get; internal set; } = -1;
        public int LastExecutedDrawCount { get; internal set; }
        public string LastStatus { get; internal set; } = "Not rendered.";

        internal readonly struct Draw
        {
            internal readonly SkinnedMeshRenderer renderer;
            internal readonly Material material;
            internal readonly int slot, submesh, pass;
            readonly Mesh mesh;
            readonly Shader shader;
            readonly string[] keywords;
            // These define the selected source caller, not arbitrary opaque Hair.
            static readonly string[] Names = { "_OutlineNative", "_MaterialType", "_Surface", "_NativeIllumination",
                "_UseDiffRamp", "_SkinLutStrength", "_HairDrawUnderBrow", "_HairBrowMaskThreshold",
                "_NativeAlphaPremultiply", "_OutlineTintEnable", "_EnableVFXColorAdjustment" };
            static readonly float[] Expected = { 1, 3, 0, 1, 1, 0, 1, .5f, 0, 0, 0 };
            internal Draw(EndfieldNativeOpaqueOutline source)
            {
                renderer=source.sourceRenderer;material=source.sourceMaterial;slot=source.materialSlot;
                mesh=renderer.sharedMesh;shader=material.shader;keywords=material.shaderKeywords;
                submesh=Mathf.Min(slot,mesh.subMeshCount-1);pass=material.FindPass("EndfieldNativeOpaqueOutline");
            }
            internal bool Matches()
            {
                if(renderer==null||material==null||mesh==null||shader==null||renderer.sharedMesh!=mesh
                    ||material.shader!=shader||!renderer.enabled||!renderer.gameObject.activeInHierarchy
                    ||slot<0||slot>=renderer.sharedMaterials.Length||renderer.sharedMaterials[slot]!=material
                    ||pass<0||material.FindPass("EndfieldNativeOpaqueOutline")!=pass
                    ||!material.GetShaderPassEnabled("EndfieldNativeOpaqueOutline")
                    ||!material.GetShaderPassEnabled("ForwardLit"))return false;
                string[] current=material.shaderKeywords;
                if(current.Length!=keywords.Length)return false;
                for(int i=0;i<keywords.Length;i++)if(current[i]!=keywords[i])return false;
                var rendererBlock=new MaterialPropertyBlock();var slotBlock=new MaterialPropertyBlock();
                renderer.GetPropertyBlock(rendererBlock);renderer.GetPropertyBlock(slotBlock,slot);
                for(int i=0;i<Names.Length;i++)
                {
                    int id=Shader.PropertyToID(Names[i]);
                    if(!material.HasProperty(id)||material.GetFloat(id)!=Expected[i]
                        ||rendererBlock.HasFloat(id)&&rendererBlock.GetFloat(id)!=Expected[i]
                        ||slotBlock.HasFloat(id)&&slotBlock.GetFloat(id)!=Expected[i])return false;
                }
                return true;
            }
        }

        internal bool TryBuild(UniversalCameraData cameraData,out Draw draw,out string reason)
        {
            draw=default;
            if(!isActiveAndEnabled||cameraData?.camera!=GetComponent<Camera>()||subject==null
                ||sourceRenderer==null||sourceMaterial==null||!sourceRenderer.transform.IsChildOf(subject)
                ||sourceProgram!=Program||string.IsNullOrWhiteSpace(sourceEvidence)
                ||sourceRenderer.sharedMesh==null||sourceRenderer.sharedMesh.subMeshCount==0
                ||materialSlot<0||materialSlot>=sourceRenderer.sharedMaterials.Length
                ||sourceMaterial.shader==null||sourceMaterial.shader.name!="HoShader/Endfield/URP/Character"
                ||(cameraData.camera.cullingMask&(1<<sourceRenderer.gameObject.layer))==0)
            {reason="Require the explicit audited original opaque Hair01 renderer/material/subject/camera caller.";return false;}
            draw=new Draw(this);
            if(!draw.Matches())
            {reason="Selected opaque Outline94 material no longer matches its implemented source variant.";return false;}
            reason=string.Empty;return true;
        }
    }
}
