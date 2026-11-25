using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Explicit source PreGB draw order and render-state contract for
    /// one actor/camera. Unsupported normals retain coverage zero; they still
    /// participate with their independently audited depth/stencil state.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class EndfieldNativePreGB : MonoBehaviour
    {
        [Serializable] public sealed class Binding
        {
            public SkinnedMeshRenderer renderer;
            public int materialSlot;
            public Material material;
            public int sourceEvent;
            public string sourceProgram;
            public uint packedOwner;
            public int normalMode, clipMode, stencilRef, stencilReadMask = 255, stencilWriteMask = 255;
            public int cull = 2;
            public CompareFunction stencilCompare = CompareFunction.Always;
        }
        public Transform subject;
        [TextArea] public string sourceEvidence;
        public Binding[] bindings = Array.Empty<Binding>();
        public int LastExecutedDrawCount { get; internal set; }
        public int LastMappedNormalDrawCount { get; internal set; }
        public int LastExecutedCameraInstanceId { get; internal set; }
        public int LastExecutedFrame { get; internal set; } = -1;
        public string LastStatus { get; internal set; } = "Not rendered.";
        public EndfieldOutlineMaterialNormalInputs.Frame LastMaterialNormalFrame { get; internal set; }
        public sealed class MatrixProbeReadback
        {
            public Vector4[] values;
            public string error;
            public EndfieldOutlineMaterialNormalInputs.Frame frame;
        }
        internal sealed class MatrixProbe
        { internal Material material;internal Vector3 carrier;internal Action<MatrixProbeReadback> callback; }
        MatrixProbe pendingMatrixProbe;
        /// <summary>Optional next-producer observation. The diagnostic draw has
        /// ColorMask0/ZWriteOff/StencilKeep and runs before owned inputs reset.</summary>
        public void RequestMatrixProbe(Material probe,Vector3 carrier,Action<MatrixProbeReadback> callback)
        {
            if(probe==null||probe.shader==null||probe.shader.name!="Hidden/HoShader/Endfield/Tests/NativePreGBMatrixProbe"
                ||callback==null||pendingMatrixProbe!=null)
                throw new ArgumentException("Require one known non-writing matrix probe and callback.");
            pendingMatrixProbe=new MatrixProbe{material=probe,carrier=carrier,callback=callback};
        }
        internal MatrixProbe TakeMatrixProbe(){var result=pendingMatrixProbe;pendingMatrixProbe=null;return result;}
        public sealed class Readback
        {
            public string label,error;
            public int camera,frame,width,height;
            public byte[] data;
        }
        Action<Readback> pendingReadback;
        /// <summary>One next-camera raw-format GPU readback, without RGBA8
        /// conversion of the R10 attachment. Does not run or save a scene.</summary>
        public void RequestReadback(Action<Readback> callback)
        {
            if(callback==null)throw new ArgumentNullException(nameof(callback));
            if(pendingReadback!=null)throw new InvalidOperationException("A native PreGB readback is already pending.");
            pendingReadback=callback;
        }
        internal Action<Readback> TakeReadback(){var result=pendingReadback;pendingReadback=null;return result;}

        internal readonly struct Draw
        {
            internal readonly SkinnedMeshRenderer renderer;
            internal readonly Material material;
            internal readonly int slot, submesh, pass, normalMode, clipMode, stencilRef, readMask, writeMask, compare, cull;
            internal readonly uint packedOwner;
            readonly Mesh mesh;
            readonly Shader shader;
            readonly int layer;
            readonly MaterialInputs inputs;

            // Freeze only actual PreGB consumers. In particular independent
            // BumpMap/Brow STs are NOT source consumers: all use BaseMap_ST.
            sealed class MaterialInputs
            {
                readonly string[] floats;
                readonly float[] values;
                readonly string[] textures;
                readonly Texture[] textureValues;
                readonly bool[] textureAssigned;
                readonly Vector2 baseScale,baseOffset;
                readonly float baseAlpha;
                readonly bool hasBaseAlpha,valid;
                readonly SourceBlock rendererBlock,indexBlock;
                sealed class SourceBlock
                {
                    static readonly int ActorBias=Shader.PropertyToID("_EndfieldActorSurfaceSampling");
                    static readonly int ProfileBias=Shader.PropertyToID("_EndfieldNativeSurfaceSampling");
                    readonly bool actorPresent,profilePresent,valid;
                    readonly Vector4 actorValue,profileValue;
                    internal SourceBlock(MaterialPropertyBlock block)
                    {
                        actorPresent=block.HasVector(ActorBias);profilePresent=block.HasVector(ProfileBias);
                        actorValue=actorPresent?block.GetVector(ActorBias):Vector4.zero;
                        profileValue=profilePresent?block.GetVector(ProfileBias):Vector4.zero;
                        valid=Finite(actorValue)&&Finite(profileValue);
                    }
                    internal bool Matches(MaterialPropertyBlock block)=>valid
                        &&block.HasVector(ActorBias)==actorPresent&&block.HasVector(ProfileBias)==profilePresent
                        &&(!actorPresent||block.GetVector(ActorBias).Equals(actorValue))
                        &&(!profilePresent||block.GetVector(ProfileBias).Equals(profileValue));
                    static bool Finite(Vector4 v)=>MaterialInputs.Finite(v.x)&&MaterialInputs.Finite(v.y)
                        &&MaterialInputs.Finite(v.z)&&MaterialInputs.Finite(v.w);
                }
                internal MaterialInputs(Material material,SkinnedMeshRenderer renderer,int slot,int normalMode,int clipMode)
                {
                    var fs=new List<string>{"_MaterialType","_Surface","_Cull",
                        "_NativePreGBNormalMode","_NativePreGBClipMode","_NativePreGBStencilRef",
                        "_NativePreGBStencilReadMask","_NativePreGBStencilWriteMask","_NativePreGBStencilComp"};
                    var ts=new List<string>();
                    if(normalMode>0)
                    {
                        fs.AddRange(new[]{"_UseBumpMap","_UseSpecBumpMap","_BumpScale","_BackFaceNormalFlip"});
                        if(normalMode!=2)ts.Add("_BumpMap");
                    }
                    hasBaseAlpha=clipMode==1;
                    if(hasBaseAlpha)
                    {fs.Add("_AlphaClip");fs.Add("_Cutoff");ts.Add("_BaseMap");}
                    if(clipMode==2)
                    {fs.Add("_HairBrowMaskThreshold");ts.Add("_HairBrowMask");}
                    floats=fs.ToArray();values=new float[floats.Length];
                    textures=ts.ToArray();textureValues=new Texture[textures.Length];textureAssigned=new bool[textures.Length];
                    bool ok=material!=null&&material.HasProperty("_BaseMap");
                    for(int i=0;i<floats.Length;i++)
                    {
                        ok=ok&&material.HasProperty(floats[i]);
                        values[i]=material.GetFloat(floats[i]);ok=ok&&Finite(values[i]);
                    }
                    for(int i=0;i<textures.Length;i++)
                    {
                        ok=ok&&material.HasProperty(textures[i]);
                        textureValues[i]=material.GetTexture(textures[i]);textureAssigned[i]=textureValues[i]!=null;
                        // Captured Ardelia Brow is an explicit null/ShaderLab white
                        // default. A managed null is not a missing source input here.
                        ok=ok&&(textureAssigned[i]||textures[i]=="_HairBrowMask");
                    }
                    baseScale=material.GetTextureScale("_BaseMap");baseOffset=material.GetTextureOffset("_BaseMap");
                    ok=ok&&Finite(baseScale.x)&&Finite(baseScale.y)&&Finite(baseOffset.x)&&Finite(baseOffset.y);
                    baseAlpha=hasBaseAlpha?material.GetColor("_BaseColor").a:0;
                    var rendererValues=new MaterialPropertyBlock();var indexValues=new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(rendererValues);renderer.GetPropertyBlock(indexValues,slot);
                    rendererBlock=new SourceBlock(rendererValues);indexBlock=new SourceBlock(indexValues);
                    valid=ok&&Finite(baseAlpha)&&OverridesMatch(rendererValues)&&OverridesMatch(indexValues);
                }
                bool OverridesMatch(MaterialPropertyBlock block)
                {
                    // Native source material fields cannot be silently replaced
                    // by an animation/diagnostic MPB. Equal overrides are safe;
                    // foreign CP, lighting, skin frame and physics fields remain unrelated.
                    for(int i=0;i<floats.Length;i++)
                    {
                        int id=Shader.PropertyToID(floats[i]);
                        if(block.HasFloat(id)&&block.GetFloat(id)!=values[i])return false;
                    }
                    for(int i=0;i<textures.Length;i++)
                    {
                        int id=Shader.PropertyToID(textures[i]);
                        if(block.HasTexture(id)&&block.GetTexture(id)!=textureValues[i])return false;
                    }
                    int baseST=Shader.PropertyToID("_BaseMap_ST");
                    if(block.HasVector(baseST)&&!block.GetVector(baseST).Equals(
                        new Vector4(baseScale.x,baseScale.y,baseOffset.x,baseOffset.y)))return false;
                    int color=Shader.PropertyToID("_BaseColor");
                    return !hasBaseAlpha||!block.HasVector(color)||block.GetVector(color).w==baseAlpha;
                }
                internal bool Matches(Material material,SkinnedMeshRenderer renderer,int slot,uint owner)
                {
                    if(!valid||material==null)return false;
                    for(int i=0;i<floats.Length;i++)
                        if(!material.HasProperty(floats[i])||material.GetFloat(floats[i])!=values[i])return false;
                    for(int i=0;i<textures.Length;i++)
                        if(textureAssigned[i]&&textureValues[i]==null||material.GetTexture(textures[i])!=textureValues[i])return false;
                    // Vector operator== has an epsilon; source inputs need exact component equality.
                    if(!material.GetTextureScale("_BaseMap").Equals(baseScale)
                        ||!material.GetTextureOffset("_BaseMap").Equals(baseOffset))return false;
                    if(hasBaseAlpha&&material.GetColor("_BaseColor").a!=baseAlpha)return false;
                    var rendererValues=new MaterialPropertyBlock();var indexValues=new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(rendererValues);renderer.GetPropertyBlock(indexValues,slot);
                    // Bias is a supported dynamic input: capture its current
                    // values each graph, never force source capture's fixed -1.
                    int ownerId=Shader.PropertyToID("_EndfieldNativePreGBOwnerPacked");
                    bool OwnerMatches(MaterialPropertyBlock block)=>!block.HasProperty(ownerId)
                        ||block.HasInteger(ownerId)&&unchecked((uint)block.GetInteger(ownerId))==owner;
                    return OwnerMatches(rendererValues)&&OwnerMatches(indexValues)
                        &&OverridesMatch(rendererValues)&&OverridesMatch(indexValues)
                        &&rendererBlock.Matches(rendererValues)&&indexBlock.Matches(indexValues);
                }
                static bool Finite(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value);
            }

            internal Draw(Binding source)
            {
                packedOwner=source.packedOwner;
                renderer=source.renderer;material=source.material;slot=source.materialSlot;
                mesh=renderer.sharedMesh;shader=material.shader;layer=renderer.gameObject.layer;
                submesh=Mathf.Min(slot,mesh.subMeshCount-1);
                pass=material.FindPass("EndfieldNativePreGBNormal");normalMode=source.normalMode;clipMode=source.clipMode;
                stencilRef=source.stencilRef;readMask=source.stencilReadMask;writeMask=source.stencilWriteMask;compare=(int)source.stencilCompare;
                cull=source.cull;inputs=new MaterialInputs(material,renderer,slot,normalMode,clipMode);
            }
            internal bool MatchesMaterial()
            {
                if(renderer==null||!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderer.gameObject.layer!=layer
                    ||mesh==null||renderer.sharedMesh!=mesh||submesh>=mesh.subMeshCount||material==null
                    ||shader==null||material.shader!=shader||slot<0)return false;
                var current=renderer.sharedMaterials;
                return slot<current.Length&&current[slot]==material
                    &&material.GetShaderPassEnabled("ForwardLit")&&material.GetShaderPassEnabled("EndfieldNativePreGBNormal")
                    &&material.FindPass("EndfieldNativePreGBNormal")==pass
                    &&material.GetFloat("_NativePreGBNormalMode")==normalMode&&material.GetFloat("_NativePreGBClipMode")==clipMode
                    &&material.GetFloat("_NativePreGBStencilRef")==stencilRef&&material.GetFloat("_NativePreGBStencilReadMask")==readMask
                    &&material.GetFloat("_NativePreGBStencilWriteMask")==writeMask&&material.GetFloat("_NativePreGBStencilComp")==compare
                    &&material.GetFloat("_Cull")==cull&&inputs.Matches(material,renderer,slot,packedOwner);
            }
        }

        internal bool TryBuild(UniversalCameraData cameraData,out Draw[] draws,
            out EndfieldOutlineCameraInputs.Frame cameraInputs,out string reason)
        {
            draws=null;cameraInputs=default;
            var camera=cameraData?.camera;
            if(!isActiveAndEnabled||camera==null||GetComponent<Camera>()!=camera||subject==null||string.IsNullOrWhiteSpace(sourceEvidence)
                ||bindings==null||bindings.Length==0)
                return Fail("Require the enabled actor/camera source PreGB order and provenance.",out reason);
            if(!EndfieldOutlineCameraInputs.TryBuild(cameraData,out cameraInputs,out reason))return false;
            var expected=new HashSet<(SkinnedMeshRenderer,int)>();
            foreach(var renderer in subject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if(!renderer.enabled||!renderer.gameObject.activeInHierarchy||renderer.sharedMesh==null
                    ||renderer.sharedMesh.subMeshCount==0||(camera.cullingMask&(1<<renderer.gameObject.layer))==0)continue;
                var materials=renderer.sharedMaterials;
                for(int slot=0;slot<materials.Length;slot++)
                {
                    var material=materials[slot];
                    if(material!=null&&material.shader!=null&&material.shader.name=="HoShader/Endfield/URP/Character"
                        &&material.GetFloat("_MaterialType")<4.5f&&material.GetFloat("_Surface")==0
                        &&material.GetShaderPassEnabled("ForwardLit"))expected.Add((renderer,slot));
                }
            }
            var seen=new HashSet<(SkinnedMeshRenderer,int)>();var result=new List<Draw>();int prior=-1,mapped=0;
            foreach(var binding in bindings)
            {
                if(binding==null||binding.renderer==null||binding.material==null||binding.sourceEvent<=prior
                    ||string.IsNullOrWhiteSpace(binding.sourceProgram)||!expected.Contains((binding.renderer,binding.materialSlot))
                    ||!seen.Add((binding.renderer,binding.materialSlot))||binding.materialSlot>=binding.renderer.sharedMaterials.Length
                    ||binding.renderer.sharedMaterials[binding.materialSlot]!=binding.material)
                    return Fail("Source PreGB order/renderer/material slot changed or is incomplete.",out reason);
                prior=binding.sourceEvent;
                if(binding.normalMode<0||binding.normalMode>3||binding.clipMode<0||binding.clipMode>2
                    ||binding.cull!=0&&binding.cull!=2
                    ||!Byte(binding.stencilRef)||!Byte(binding.stencilReadMask)||!Byte(binding.stencilWriteMask)
                    ||binding.stencilCompare!=CompareFunction.Always&&binding.stencilCompare!=CompareFunction.GreaterEqual)
                    return Fail("Unsupported source PreGB normal/clip/stencil variant.",out reason);
                var draw=new Draw(binding);
                if(draw.pass<0||!draw.MatchesMaterial())return Fail("Material PreGB states differ from the audited binding.",out reason);
                if(binding.clipMode==1&&binding.material.GetFloat("_AlphaClip")!=1)
                    return Fail("Base-alpha PreGB clip requires the source alpha-test gate.",out reason);
                if(binding.normalMode==1)
                {
                    if(binding.material.GetFloat("_MaterialType")!=3||binding.material.GetTexture("_BumpMap")==null
                        ||binding.material.GetFloat("_UseBumpMap")!=1||binding.material.GetFloat("_UseSpecBumpMap")!=1
                        ||binding.clipMode!=2)
                        return Fail("Mapped Hair PreGB requires its explicit source HN and Brow-clip variant.",out reason);
                    mapped++;
                }
                else if(binding.normalMode==2)
                {
                    float type=binding.material.GetFloat("_MaterialType");
                    if((type!=2&&type!=4)||binding.material.GetFloat("_UseBumpMap")!=0
                        ||binding.material.GetFloat("_UseSpecBumpMap")!=0||binding.clipMode!=0)
                        return Fail("Geometric native PreGB requires its source no-map Eye/Face variant.",out reason);
                    mapped++;
                }
                else if(binding.normalMode==3)
                {
                    float type=binding.material.GetFloat("_MaterialType");
                    if((type!=0&&type!=1)||binding.material.GetTexture("_BumpMap")==null
                        ||binding.material.GetFloat("_UseBumpMap")!=1||binding.material.GetFloat("_UseSpecBumpMap")!=0
                        ||binding.clipMode==2)
                        return Fail("RA mapped native PreGB requires its explicit source Skin/Cloth normal variant.",out reason);
                    mapped++;
                }
                result.Add(draw);
            }
            if(!expected.SetEquals(seen)||mapped==0)
                return Fail("Every active opaque actor slot must have a source raster contract; require at least one audited material normal.",out reason);
            draws=result.ToArray();reason=string.Empty;return true;
        }
        static bool Byte(int value)=>value>=0&&value<=255;
        static bool Fail(string value,out string reason){reason=value;return false;}
    }
}
