using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Explicit source88..93 depth/stencil continuation before opaque
    /// Hair Outline94. The source58 Rim sampling snapshot remains independent.</summary>
    [ExecuteAlways,DisallowMultipleComponent,RequireComponent(typeof(Camera))]
    public sealed class EndfieldNativeOutlineEntry : MonoBehaviour
    {
        [Serializable] public sealed class ActorBinding
        {
            public int sourceEvent;
            public SkinnedMeshRenderer renderer;
            public Material material;
            public int materialSlot;
            public string sourceVertexProgram,sourcePixelProgram;
            public Texture2D outlineMask;
        }
        public Transform subject;
        public EndfieldNativeRimDepth sourceDepth;
        public Mesh wallMesh;
        public Matrix4x4 wallObjectToSource=Matrix4x4.identity;
        public ActorBinding[] actors=Array.Empty<ActorBinding>();
        [TextArea] public string sourceEvidence;
        // Explicit test adapter only. Disabled installed components never fall
        // back to preview depth; this opt-in is transient and is never saved.
        [NonSerialized] public bool previewRasterDepthForDiagnostics;
        [NonSerialized] public int omitSourceEventForDiagnostics;
        public bool LastPublished {get;internal set;}
        public int LastExecutedDrawCount {get;internal set;}
        public int LastExecutedCameraInstanceId {get;internal set;}
        public int LastExecutedFrame {get;internal set;}=-1;
        public string LastStatus {get;internal set;}="Not rendered.";
        void OnDisable()
        {
            // Disabled profiles are not enqueued by the renderer feature.
            // Revoke the previous publication immediately rather than leaving
            // a healthy prior camera's status visible as the current result.
            LastPublished=false;LastExecutedDrawCount=0;
            LastStatus="Source88..93 entry disabled; publication revoked.";
            RejectReadback(LastStatus);
        }
        public sealed class Readback {public string label,error;public byte[] bytes;public int camera,frame,width,height;}
        Action<Readback> pending;
        public void RequestReadback(Action<Readback> callback)
        {
            if(!isActiveAndEnabled)throw new InvalidOperationException("Cannot request source-entry depth from a disabled profile.");
            if(callback==null||pending!=null)throw new ArgumentException("Require one next-camera entry-depth readback.");pending=callback;
        }
        internal Action<Readback> TakeReadback(){var value=pending;pending=null;return value;}
        internal void RejectReadback(string reason)
        {
            var callback=TakeReadback();if(callback==null)return;
            var camera=GetComponent<Camera>();
            callback(new Readback{label="source94-entry-depth-r32",error=reason,
                camera=camera!=null?camera.GetInstanceID():0,frame=Time.frameCount});
        }

        internal readonly struct ActorDraw
        {
            internal readonly SkinnedMeshRenderer renderer;
            internal readonly Material material;
            internal readonly int slot,submesh,pass,sourceEvent;
            readonly Mesh mesh;
            readonly Shader shader;
            readonly string[] keywords;
            readonly Texture mask;
            readonly string vertexProgram,pixelProgram;
            readonly float[] expected;
            static readonly string[] Scalars={"_OutlineWidth","_OutlineOffsetZ","_OutlineAverageNormal","_OutlineMaskEnable"};
            internal ActorDraw(ActorBinding binding,float[] values)
            {
                renderer=binding.renderer;material=binding.material;slot=binding.materialSlot;sourceEvent=binding.sourceEvent;
                mesh=renderer.sharedMesh;shader=material.shader;keywords=material.shaderKeywords;
                submesh=Mathf.Min(slot,mesh.subMeshCount-1);pass=material.FindPass("EndfieldNativeOutlineEntryActor");
                expected=values;mask=binding.outlineMask;
                vertexProgram=binding.sourceVertexProgram;pixelProgram=binding.sourcePixelProgram;
            }
            internal bool MatchesBinding(ActorBinding binding)=>binding!=null&&binding.renderer==renderer&&binding.material==material
                &&binding.materialSlot==slot&&binding.sourceEvent==sourceEvent&&binding.sourceVertexProgram==vertexProgram
                &&binding.sourcePixelProgram==pixelProgram&&binding.outlineMask==mask;
            internal bool Matches()
            {
                if(renderer==null||material==null||mesh==null||renderer.sharedMesh!=mesh||material.shader!=shader
                    ||!renderer.enabled||!renderer.gameObject.activeInHierarchy||slot<0||slot>=renderer.sharedMaterials.Length
                    ||renderer.sharedMaterials[slot]!=material||pass<0||material.FindPass("EndfieldNativeOutlineEntryActor")!=pass
                    ||!material.GetShaderPassEnabled("EndfieldNativeOutlineEntryActor"))return false;
                string[] current=material.shaderKeywords;if(current.Length!=keywords.Length)return false;
                for(int i=0;i<current.Length;i++)if(current[i]!=keywords[i])return false;
                var whole=new MaterialPropertyBlock();var part=new MaterialPropertyBlock();renderer.GetPropertyBlock(whole);renderer.GetPropertyBlock(part,slot);
                for(int i=0;i<Scalars.Length;i++)
                {
                    int id=Shader.PropertyToID(Scalars[i]);
                    if(!material.HasProperty(id)||material.GetFloat(id)!=expected[i]
                        ||whole.HasProperty(id)&&(!whole.HasFloat(id)||whole.GetFloat(id)!=expected[i])
                        ||part.HasProperty(id)&&(!part.HasFloat(id)||part.GetFloat(id)!=expected[i]))return false;
                }
                var st=new Vector4(1,1,0,0);int uvId=Shader.PropertyToID("_BaseMap_ST");
                if(!material.GetTextureScale("_BaseMap").Equals(Vector2.one)||!material.GetTextureOffset("_BaseMap").Equals(Vector2.zero)
                    ||whole.HasProperty(uvId)&&(!whole.HasVector(uvId)||!whole.GetVector(uvId).Equals(st))
                    ||part.HasProperty(uvId)&&(!part.HasVector(uvId)||!part.GetVector(uvId).Equals(st)))return false;
                if(expected[3]==0)return true;
                int maskId=Shader.PropertyToID("_OutlineMask");
                return mask!=null&&material.GetTexture(maskId)==mask
                    &&(!whole.HasProperty(maskId)||whole.HasTexture(maskId)&&whole.GetTexture(maskId)==mask)
                    &&(!part.HasProperty(maskId)||part.HasTexture(maskId)&&part.GetTexture(maskId)==mask);
            }
        }
        static readonly string[] VertexPrograms={"784f11ae11c97112","ea3b0461ae572be3","303f45d5266d0369","1041f0408b0e4fc3"};
        static readonly string[] PixelPrograms={"e1a2c63553bc7635","5d6113a79b0bfd6f","2e8c1ab6b13038cf","2e8c1ab6b13038cf"};
        static readonly float[][] Geometry={new[]{.5f,0,1,0},new[]{.5f,.3f,1,1},new[]{.65f,0,0,0},new[]{.599f,.083f,0,1}};
        internal bool TryBuild(EndfieldNativePreGB normal,EndfieldNativeRimDepth depth,out ActorDraw[] draws,out Material utility,out string reason)
        {
            draws=null;utility=null;
            if(!isActiveAndEnabled||subject==null||sourceDepth==null||sourceDepth!=depth||!depth.isActiveAndEnabled
                ||depth.GetComponent<Camera>()!=GetComponent<Camera>()||depth.subject!=subject||normal==null||normal.subject!=subject
                ||normal.bindings?.Length!=10||actors?.Length!=4||wallMesh==null||wallMesh.vertexCount!=1028
                ||wallMesh.subMeshCount!=1||wallMesh.GetIndexCount(0)!=5400||wallMesh.GetTopology(0)!=MeshTopology.Triangles
                ||depth.stage?.Length!=2||depth.stage[1]==null||depth.stage[1].sourceEvent!=54
                ||depth.stage[1].mesh==null||depth.stage[1].mesh.vertexCount!=4||depth.stage[1].mesh.GetIndexCount(0)!=6
                ||string.IsNullOrWhiteSpace(sourceEvidence))return Fail("Require the complete explicit Wall88/Floor89/actor90-93 source contract.",out reason);
            for(int i=0;i<16;i++)if(!float.IsFinite(wallObjectToSource[i]))return Fail("Invalid source Wall88 matrix.",out reason);
            if(wallObjectToSource.m30!=0||wallObjectToSource.m31!=0||wallObjectToSource.m32!=0||wallObjectToSource.m33!=1)
                return Fail("Wall88 requires its source affine transform.",out reason);
            var frozen=new ActorDraw[4];
            for(int i=0;i<4;i++)
            {
                var item=actors[i];
                if(item==null||item.sourceEvent!=90+i||item.sourceVertexProgram!=VertexPrograms[i]||item.sourcePixelProgram!=PixelPrograms[i]
                    ||item.renderer==null||item.material==null||!item.renderer.transform.IsChildOf(subject)
                    ||item.renderer.sharedMesh==null||item.renderer.sharedMesh.subMeshCount==0||item.materialSlot<0
                    ||item.materialSlot>=item.renderer.sharedMaterials.Length||item.material.shader==null
                    ||item.material.shader.name!="HoShader/Endfield/URP/Character")return Fail("Original actor outline identity/order changed.",out reason);
                bool inNormal=false;
                foreach(var binding in normal.bindings)if(binding.renderer==item.renderer&&binding.material==item.material&&binding.materialSlot==item.materialSlot){inNormal=true;break;}
                if(!inNormal)return Fail("Each source outline must reuse its actual native actor/material slot.",out reason);
                frozen[i]=new ActorDraw(item,Geometry[i]);if(!frozen[i].Matches())return Fail("An original outline geometry/mask/material input changed.",out reason);
            }
            utility=frozen[0].material;
            if(utility.FindPass("EndfieldNativeOutlineEntryWall")<0||utility.FindPass("EndfieldNativeOutlineEntryFloor")<0
                ||utility.FindPass("EndfieldNativeRimDepthCopy")<0)return Fail("Source entry utility passes are missing.",out reason);
            draws=frozen;reason=string.Empty;return true;
        }
        static bool Fail(string text,out string reason){reason=text;return false;}
    }
}
