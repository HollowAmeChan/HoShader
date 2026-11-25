using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>One displayed actor's live role atlas and source punctual
    /// occlusion. The role projection, receiver bias and light ray come from a
    /// captured ShadowData contract; geometry comes from current formal draws.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [AddComponentMenu("HoShader/Endfield/Character Cast Occlusion")]
    public sealed class EndfieldCharacterShadow : MonoBehaviour
    {
        public Transform subject;
        public EndfieldPunctualPublisher punctualPublisher;
        public bool enableRoleShadows = true;
        public bool enablePunctualShadows = true;
        // 0 source Role9, 1 legacy Gather16, 2 black, 3 white. Never serialized.
        [NonSerialized] public int furRoleFilterForDiagnostics;
        [Tooltip("Diagnostic A/B only. Default all original caster-enabled materials; no visor-name special case.")]
        public bool excludeConfiguredCastersForDiagnostics;
        public Renderer[] diagnosticExcludedCasters = Array.Empty<Renderer>();
        [TextArea] public string capturedRoleEvidence;
        [SerializeField] float[] capturedShadowConstants;
        [SerializeField] Matrix4x4 capturedSourceToWorld = Matrix4x4.identity;
        internal Matrix4x4 CapturedSourceToWorld=>capturedSourceToWorld;
        [Serializable] public sealed class CapturedPunctualContract
        {
            public int visibilitySlice;
            public Matrix4x4 sourceWorldToShadow;
            public Vector4 biasAndFade, tileMinMax;
            public string evidence;
            public bool hasCapturedCasterProjection;
            public Matrix4x4 sourceCasterWorldToClip;
            public string casterProjectionEvidence;
        }
        [SerializeField] CapturedPunctualContract[] capturedPunctualContracts=Array.Empty<CapturedPunctualContract>();
        [Tooltip("Renderers absent only from the captured role atlas caster set.")]
        public Renderer[] roleExcludedCasters = Array.Empty<Renderer>();
        public Renderer[] punctualExcludedCasters=Array.Empty<Renderer>();
        [Tooltip("Material slots absent from the captured role and punctual caster sets.")]
        public Material[] excludedCasterMaterials = Array.Empty<Material>();
        [Tooltip("Material slots absent only from the punctual atlas. Preserves other slots on the same Renderer.")]
        public Material[] punctualExcludedCasterMaterials = Array.Empty<Material>();

        public void SetCapturedPunctualContract(int stableSlice,byte[] exact96Record,string evidence)
        {
            if(stableSlice<0||stableSlice>=EndfieldPunctualPublisher.MaximumLights||exact96Record==null||exact96Record.Length!=96||string.IsNullOrWhiteSpace(evidence))
                throw new ArgumentException("Require one exact original 96-byte punctual record, stable slice and provenance.");
            var values=new float[24];Buffer.BlockCopy(exact96Record,0,values,0,96);
            foreach(float value in values)if(!float.IsFinite(value))throw new ArgumentException("Nonfinite punctual record.");
            var matrix=Matrix4x4.zero;for(int c=0;c<4;c++)matrix.SetColumn(c,Row(values,c));
            var item=new CapturedPunctualContract {visibilitySlice=stableSlice,sourceWorldToShadow=matrix,
                biasAndFade=Row(values,4),tileMinMax=Row(values,5),evidence=evidence};
            var list=new List<CapturedPunctualContract>(capturedPunctualContracts??Array.Empty<CapturedPunctualContract>());
            list.RemoveAll(x=>x!=null&&x.visibilitySlice==stableSlice);list.Add(item);capturedPunctualContracts=list.ToArray();
        }

        /// <summary>Original caster VS columns, independent of the receiver record's rounded UV projection.</summary>
        public void SetCapturedPunctualCasterProjection(int stableSlice, byte[] exact64Columns, string evidence)
        {
            if (exact64Columns == null || exact64Columns.Length != 64 || string.IsNullOrWhiteSpace(evidence))
                throw new ArgumentException("Supply the exact four original caster matrix columns and provenance.");
            CapturedPunctualContract contract = null;
            foreach (var item in capturedPunctualContracts ?? Array.Empty<CapturedPunctualContract>())
                if (item != null && item.visibilitySlice == stableSlice) contract = item;
            if (contract == null) throw new ArgumentException("Install this stable slice's original receiver record first.");
            Matrix4x4 matrix = Matrix4x4.zero;
            for (int index = 0; index < 16; index++)
            {
                float value = BitConverter.ToSingle(exact64Columns, index * 4);
                if (!float.IsFinite(value)) throw new ArgumentException("Captured caster projection must be finite.");
                matrix[index] = value;
            }
            if (Mathf.Abs(matrix.determinant) < 1e-12f) throw new ArgumentException("Captured caster projection must be nonsingular.");
            contract.hasCapturedCasterProjection = true;
            contract.sourceCasterWorldToClip = matrix;
            contract.casterProjectionEvidence = evidence;
        }

        public int LastExecutedCameraInstanceId { get; internal set; }
        public int LastExecutedFrame { get; internal set; } = -1;
        public int LastRoleCasterDrawCount { get; internal set; }
        public int LastPunctualCasterDrawCount { get; internal set; }
        public int LastHairTReceiverDrawCount { get; internal set; }
        public int LastResolvedLights { get; internal set; }
        public bool LastRoleMaskValid { get; internal set; }
        public bool LastPunctualVisibilityValid { get; internal set; }
        public string LastStatus { get; internal set; } = "Not recorded.";

        public void SetCapturedRoleContract(byte[] shadowData, Matrix4x4 sourceToWorld, string evidence)
        {
            if (shadowData == null || shadowData.Length < 395 * 16 || shadowData.Length % 16 != 0)
                throw new ArgumentException("Supply the aligned captured ShadowData b3 window.", nameof(shadowData));
            if (string.IsNullOrWhiteSpace(evidence) || !Rigid(sourceToWorld))
                throw new ArgumentException("Require a finite rigid source-to-preview transform and capture provenance.");
            var values = new float[395 * 4];
            Buffer.BlockCopy(shadowData,0,values,0,values.Length*4);
            for (int i = 0; i < values.Length; i++)
                if (!float.IsFinite(values[i])) throw new ArgumentException("Captured ShadowData contains non-finite values.");
            if (values[35*4+2] != 1 || values[35*4+3] < .99f || values[234*4+2] < 1)
                throw new ArgumentException("Require captured forced-scene R=1 and a populated role0 tile.");
            capturedShadowConstants = values;
            capturedSourceToWorld = sourceToWorld;
            capturedRoleEvidence = evidence;
        }

        internal struct Draw
        {
            public SkinnedMeshRenderer renderer;
            public Material material;
            public int submesh, casterPass, hairTPass;
        }
        internal sealed class Frame
        {
            public EndfieldCharacterShadow source;
            public Draw[] draws, hairTDraws,punctualDraws;
            public Matrix4x4 worldToShadow, roleGpuVP;
            public Vector3 roleLightRay, furRoleLightRay;
            public Vector2 roleBias;
            public Vector4 roleAtlasInfo;
            public Rect roleViewport;
            public int roleAtlasWidth, roleAtlasHeight;
            public float strength;
            public float[] transformConstants, globalConstants, shadowConstants;
            public EndfieldPunctualPublisher.ShadowLight[] punctualLights;
            public CapturedPunctualContract[] punctualContracts;
            public Matrix4x4[] punctualMatrices;
            public Matrix4x4[] punctualCasterGpuVPs;
        }

        internal bool TryBuild(Camera camera, int width, int height, Matrix4x4 gpuProjection,
            Matrix4x4 view, out Frame frame, out string reason)
        {
            frame = null;
            if (!isActiveAndEnabled || camera != GetComponent<Camera>() || subject == null)
            { reason = "Require an enabled current-camera shadow component and displayed actor."; return false; }
            if (capturedShadowConstants == null || capturedShadowConstants.Length != 395*4
                || string.IsNullOrWhiteSpace(capturedRoleEvidence) || !Rigid(capturedSourceToWorld))
            { reason = "The captured role0 matrix/bias/light contract has not been configured."; return false; }
            var draws = new List<Draw>(); var hairT = new List<Draw>();
            var excluded = new HashSet<Renderer>(diagnosticExcludedCasters ?? Array.Empty<Renderer>());
            var excludedMaterials = new HashSet<Material>(excludedCasterMaterials ?? Array.Empty<Material>());
            foreach (var renderer in subject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sharedMesh == null || renderer.sharedMesh.subMeshCount==0
                    || (camera.cullingMask & (1 << renderer.gameObject.layer)) == 0) continue;
                var materials = renderer.sharedMaterials;
                for (int slot=0; slot<materials.Length; slot++)
                {
                    var material = materials[slot];
                    if (material == null || material.shader == null || material.shader.name != "HoShader/Endfield/URP/Character"
                        || material.GetFloat("_MaterialType") > 4.5f) continue;
                    int casterPass = material.FindPass("EndfieldCharacterAtlasCaster");
                    int hairTPass = material.FindPass("EndfieldCharacterHairTShadowResolve");
                    var draw = new Draw {renderer=renderer, material=material, submesh=Mathf.Min(slot,renderer.sharedMesh.subMeshCount-1),
                        casterPass=casterPass, hairTPass=hairTPass};
                    bool hairFamily = material.GetFloat("_MaterialType") > 2.5f && material.GetFloat("_MaterialType") < 3.5f;
                    // Fur resolves the original Role9 continuously in Forward,
                    // rather than writing an opaque-filter result through RG8.
                    if (hairFamily && material.GetFloat("_Surface") > .5f && hairTPass >= 0) hairT.Add(draw);
                    if (casterPass < 0 || !material.GetShaderPassEnabled("ShadowCaster") || !material.GetShaderPassEnabled("SHADOWCASTER")
                        || excludedMaterials.Contains(material)
                        || excludeConfiguredCastersForDiagnostics && excluded.Contains(renderer)) continue;
                    draws.Add(draw);
                }
            }
            if (draws.Count == 0) { reason = "No original caster-enabled formal Character submeshes are available."; return false; }
            var shadow = (float[])capturedShadowConstants.Clone();
            Matrix4x4 sourceWorldToShadow = Matrix4x4.zero;
            for (int column=0; column<4; column++)
                sourceWorldToShadow.SetColumn(column, Row(shadow,128+column));
            Matrix4x4 worldToShadow = sourceWorldToShadow * capturedSourceToWorld.inverse;
            for (int column=0; column<4; column++) Put(shadow,128+column,worldToShadow.GetColumn(column));
            Vector3 ray = capturedSourceToWorld.MultiplyVector(Row(shadow,203));
            if (!Finite(ray) || ray.sqrMagnitude < 1e-8f) { reason = "Captured role light direction is invalid."; return false; }
            Vector3 furRoleRay = ray; // Original Fur uses the captured ray without a second normalization.
            ray.Normalize(); Put(shadow,203,new Vector4(ray.x,ray.y,ray.z,0));
            // The shared receiver writer allocates exactly one displayed role,
            // owner packed=256. This is a current registry, not the capture's
            // historical population count or a synthesized game hash.
            shadow[234*4+2] = 1;
            var atlasInfo = Row(shadow,233); var tile = Row(shadow,218);
            int atlasWidth = Mathf.RoundToInt(atlasInfo.z), atlasHeight = Mathf.RoundToInt(atlasInfo.w);
            if (atlasWidth < 1 || atlasHeight < 1 || atlasWidth > SystemInfo.maxTextureSize || atlasHeight > SystemInfo.maxTextureSize
                || tile.z <= 0 || tile.w <= 0)
            { reason = "Captured atlas dimensions or role0 tile are invalid."; return false; }
            var transform = new float[45*4]; var global = new float[106*4];
            Matrix4x4 inverse = (gpuProjection*view).inverse;
            // Original EFRR consumes uint pixel rather than pixel+.5. Fold the
            // exact current raster pixel-centre offset into the inverse matrix.
            inverse.SetColumn(3,inverse.GetColumn(3)+inverse.GetColumn(0)/width-inverse.GetColumn(1)/height);
            for (int column=0; column<4; column++) Put(transform,24+column,inverse.GetColumn(column));
            Put(global,0,new Vector4(width,height,1f/width,1f/height));
            var clipFromShadow = Matrix4x4.identity;
            clipFromShadow.m00=2; clipFromShadow.m03=-1;
            clipFromShadow.m11=-2; clipFromShadow.m13=1;
            var lights = Array.Empty<EndfieldPunctualPublisher.ShadowLight>();
            var contracts=new List<CapturedPunctualContract>();var spotMatrices=new List<Matrix4x4>();
            var spotCasterMatrices=new List<Matrix4x4>();
            // The disabled cast policy still needs the same source lamps and
            // valid current-camera white visibility, rather than skipping Rim.
            {
                if (punctualPublisher == null)
                { reason = "Assign the current-camera punctual publisher before enabling punctual shadows."; return false; }
                if (!punctualPublisher.TryGetShadowLights(camera,out lights,out reason)) return false;
                foreach (var light in lights)
                {
                    if (light.kind != EndfieldPunctualPublisher.Kind.Spot || light.cosineOuter <= 0
                        || light.cosineOuter >= 1 || light.range <= 0)
                    { reason = "Live punctual occlusion currently supports the recovered shadowed spot lights only: " + light.sourceId; return false; }
                    CapturedPunctualContract contract=null;
                    foreach(var entry in capturedPunctualContracts??Array.Empty<CapturedPunctualContract>())
                        if(entry!=null&&entry.visibilitySlice==light.slice)contract=entry;
                    if(contract==null||string.IsNullOrWhiteSpace(contract.evidence))
                    {reason="Missing original punctual matrix/bias/tile record for stable source slice "+light.slice;return false;}
                    Matrix4x4 receiverMatrix = contract.sourceWorldToShadow * capturedSourceToWorld.inverse;
                    Matrix4x4 casterMatrix = clipFromShadow * receiverMatrix;
                    if (contract.hasCapturedCasterProjection)
                    {
                        if (string.IsNullOrWhiteSpace(contract.casterProjectionEvidence))
                        { reason = "Missing source caster projection provenance for stable slice " + light.slice; return false; }
                        for (int element = 0; element < 16; element++)
                            if (!float.IsFinite(contract.sourceCasterWorldToClip[element]))
                            { reason = "Nonfinite source caster projection for stable slice " + light.slice; return false; }
                        casterMatrix = contract.sourceCasterWorldToClip * capturedSourceToWorld.inverse;
                    }
                    contracts.Add(contract);spotMatrices.Add(receiverMatrix);spotCasterMatrices.Add(casterMatrix);
                }
            }
            var punctualExcluded=new HashSet<Renderer>(punctualExcludedCasters??Array.Empty<Renderer>());
            var punctualMaterialExcluded=new HashSet<Material>(punctualExcludedCasterMaterials??Array.Empty<Material>());
            var spotDraws=draws.FindAll(draw=>!punctualExcluded.Contains(draw.renderer)&&!punctualMaterialExcluded.Contains(draw.material));
            var roleExcluded = new HashSet<Renderer>(roleExcludedCasters ?? Array.Empty<Renderer>());
            var roleDraws = draws.FindAll(draw => !roleExcluded.Contains(draw.renderer));
            frame = new Frame {source=this,draws=roleDraws.ToArray(),hairTDraws=hairT.ToArray(),worldToShadow=worldToShadow,
                roleGpuVP=clipFromShadow*worldToShadow,roleLightRay=ray,furRoleLightRay=furRoleRay,roleBias=new Vector2(shadow[188*4],shadow[188*4+1]),
                roleAtlasInfo=atlasInfo,roleAtlasWidth=atlasWidth,roleAtlasHeight=atlasHeight,
                roleViewport=new Rect(tile.x*atlasWidth,tile.y*atlasHeight,tile.z*atlasWidth,tile.w*atlasHeight),
                strength=shadow[34*4], transformConstants=transform,globalConstants=global,shadowConstants=shadow,punctualLights=lights,
                punctualDraws=spotDraws.ToArray(),punctualContracts=contracts.ToArray(),punctualMatrices=spotMatrices.ToArray(),
                punctualCasterGpuVPs=spotCasterMatrices.ToArray()};
            reason=null; return true;
        }

        static Vector4 Row(float[] values,int index) => new Vector4(values[index*4],values[index*4+1],values[index*4+2],values[index*4+3]);
        static void Put(float[] values,int index,Vector4 row)
        { for(int c=0;c<4;c++) values[index*4+c]=row[c]; }
        static bool Finite(Vector3 value) => float.IsFinite(value.x)&&float.IsFinite(value.y)&&float.IsFinite(value.z);
        static bool Rigid(Matrix4x4 matrix)
        {
            for(int i=0;i<16;i++) if(!float.IsFinite(matrix[i])) return false;
            Vector3 x=matrix.GetColumn(0),y=matrix.GetColumn(1),z=matrix.GetColumn(2);
            return Mathf.Abs(x.sqrMagnitude-1)<.001f&&Mathf.Abs(y.sqrMagnitude-1)<.001f&&Mathf.Abs(z.sqrMagnitude-1)<.001f
                &&Mathf.Abs(Vector3.Dot(x,y))<.001f&&Mathf.Abs(Vector3.Dot(x,z))<.001f&&Mathf.Abs(Vector3.Dot(y,z))<.001f
                &&Vector3.Dot(Vector3.Cross(x,y),z)>.999f&&Mathf.Abs(matrix.m30)+Mathf.Abs(matrix.m31)+Mathf.Abs(matrix.m32)<1e-5f&&Mathf.Abs(matrix.m33-1)<1e-5f;
        }
    }
}
