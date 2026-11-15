using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Research
{
    /// <summary>Research-only original-space Forward source adapter. All eight
    /// draws use captured Forward IA (including VB3), full raw stage CBs, original
    /// source texture/cube bytes, and exact raw/structured SRV storage. It records
    /// into caller-owned HDR/motion and the same camera's PreGB D32S8; it never
    /// clears, blits, skins an FBX, generates fallback textures, or changes a scene.
    /// Unity import/physical parity remain acceptance gates outside this adapter.</summary>
    public sealed class EndfieldNativeForwardCharacterV3 : IDisposable
    {
        [Serializable] public sealed class FileId { public string path,sha256; public int bytes; }
        [Serializable] public sealed class Attribute { public string attribute,format; public int dimension,stream,stride; public FileId data; }
        [Serializable] public sealed class MeshSpec { public int vertexCount,indexCount; public string indexFormat; public Attribute[] streams; public FileId indices; }
        [Serializable] public sealed class Constant { public string stage,name; public int slot,declaredBytes,capturedBytes; public FileId data; }
        [Serializable] public sealed class Slice { public int face,level,width,height,offset,bytes,rowPitch,slicePitch; public string sha256; }
        [Serializable] public sealed class TextureSpec { public int slot,width,height,mipCount; public string name,format; public bool cube; public FileId data; public Slice[] subresources; }
        [Serializable] public sealed class Resource { public int slot,stride; public string kind,name,property; public FileId data; public TextureSpec texture; }
        [Serializable] public sealed class Omitted { public int slot; public string name,reason; }
        [Serializable] public sealed class Row { public int @event,matchingPreGBEvent; public string shaderName; public MeshSpec mesh; public Constant[] constants; public FileId palette; public Resource[] resources; public Omitted[] omittedInactiveResources; }
        [Serializable] public sealed class Manifest { public string schema,status; public Row[] rows; public FileId[] inactiveProofs; }
        struct UInt4 { public uint x,y,z,w; }
        public sealed class Draw : IDisposable
        {
            public readonly Row Contract;
            public readonly Mesh Mesh;
            public readonly Material Material;
            internal readonly ComputeBuffer[] Constants;
            internal readonly byte[][] FrozenConstants;
            internal Draw(Row row,Shader shader,ResourceBank bank)
            {
                Contract=row;
                if(shader==null || shader.name!=row.shaderName) throw new InvalidDataException("Exact prepared Forward shader required: "+row.@event);
                Mesh=CreateMesh(row.mesh,row.@event);
                Material=new Material(shader){name="Captured source Forward "+row.@event,hideFlags=HideFlags.HideAndDontSave};
                Constants=new ComputeBuffer[row.constants.Length]; FrozenConstants=new byte[row.constants.Length][];
                try {
                    Need(Material.passCount==2 && Material.FindPass("CapturedForwardHDR")==0 && Material.FindPass("CapturedForwardMotion")==1,"Exact ordered HDR-only and MV-only material passes required.");
                    for(int i=0;i<Constants.Length;i++) {
                        var c=row.constants[i]; var raw=Read(c.data); FrozenConstants[i]=raw;
                        Need(raw.Length==c.capturedBytes && raw.Length>=c.declaredBytes && raw.Length%16==0 && raw.Length<=65536,"Complete raw CB extent.");
                        var buffer=new ComputeBuffer(raw.Length/4,4,ComputeBufferType.Constant); Constants[i]=buffer;
                        buffer.SetData(Words(raw)); Material.SetConstantBuffer(Shader.PropertyToID(c.name),buffer,0,raw.Length);
                    }
                    Material.SetBuffer("EFF_SourceSkinMatrices",bank.Palette);
                    foreach(var r in row.resources) {
                        if(r.kind=="Texture") Material.SetTexture(r.texture.name,bank.Texture(r.texture));
                        else Material.SetBuffer(r.property,bank.Buffer(r));
                    }
                } catch { Dispose(); throw; }
            }
            public void Dispose(){if(Constants!=null)foreach(var b in Constants)b?.Dispose();Destroy(Material);Destroy(Mesh);}
        }

        /// <summary>Copies CPU bytes at creation. SourceFrame and camera identity
        /// must be the same immutable packet used by PreGB/casters/DoF. Material
        /// and light CBs remain captured; inactive branch proof words are locked.
        /// Palette includes all original current AND previous rows. Products must
        /// remain alive and immutable until this packet's GPU work is complete.</summary>
        public sealed class FramePacket
        {
            public readonly int CameraInstanceId;
            public readonly ulong SourceFrame;
            internal readonly byte[][][] Constants;
            internal readonly byte[] Palette;
            internal readonly Texture ShadowMask,PunctualAtlas,CameraDepth;
            public FramePacket(int cameraInstanceId,ulong sourceFrame,byte[][][] constantsByDraw,byte[] completeCurrentAndPreviousPalette,
                Texture sameCameraShadowMask,Texture sameCameraPunctualAtlas,Texture sameCameraDepthCopy)
            {
                if(cameraInstanceId==0 || constantsByDraw==null || completeCurrentAndPreviousPalette==null)throw new ArgumentException("Complete immutable camera packet required.");
                CameraInstanceId=cameraInstanceId;SourceFrame=sourceFrame;
                Constants=constantsByDraw.Select(r=>r?.Select(v=>v==null?null:(byte[])v.Clone()).ToArray()).ToArray();
                Palette=(byte[])completeCurrentAndPreviousPalette.Clone();
                ShadowMask=sameCameraShadowMask;PunctualAtlas=sameCameraPunctualAtlas;CameraDepth=sameCameraDepthCopy;
            }
        }

        internal sealed class ResourceBank:IDisposable
        {
            readonly Dictionary<string,Texture> textures=new Dictionary<string,Texture>();
            readonly Dictionary<string,ComputeBuffer> buffers=new Dictionary<string,ComputeBuffer>();
            public readonly ComputeBuffer Palette;
            public readonly int PaletteBytes;
            public ResourceBank(FileId palette){var raw=Read(palette);PaletteBytes=raw.Length;Need(raw.Length%16==0,"Exact skin stride16.");Palette=new ComputeBuffer(raw.Length/16,16,ComputeBufferType.Structured);Palette.SetData(PaletteRows(raw));}
            public ComputeBuffer Buffer(Resource r)
            {
                if(r.property=="EFF_SourceSkinMatricesPS")return Palette;
                string key=r.kind+":"+r.stride+":"+r.data.sha256;
                if(buffers.TryGetValue(key,out var old))return old;
                var raw=Read(r.data);int stride=r.kind=="Raw"?4:r.stride;
                Need((r.kind=="Raw"&&r.stride==0)||(r.kind=="Structured"&&r.stride==4),"Only captured binning/raw punctual buffers and shared palette allowed.");
                Need(raw.Length%stride==0,"Exact SRV extent.");
                var value=new ComputeBuffer(raw.Length/stride,stride,r.kind=="Raw"?ComputeBufferType.Raw:ComputeBufferType.Structured);
                try{value.SetData(Words(raw));buffers.Add(key,value);return value;}catch{value.Dispose();throw;}
            }
            public Texture Texture(TextureSpec s)
            {
                string key=s.data.sha256+":"+s.format+":"+s.cube;
                if(textures.TryGetValue(key,out var old))return old;
                var raw=Read(s.data);var format=Format(s.format);Texture value=null;
                Need(s.subresources!=null && s.subresources.Length==s.mipCount*(s.cube?6:1),"Full authored subresources required.");
                try {
                    if(s.cube){
                        var cube=new Cubemap(s.width,format,s.mipCount>1?TextureCreationFlags.MipChain:TextureCreationFlags.None);value=cube;
                        Need(cube.mipmapCount==s.mipCount,"Complete authored cube mip extent.");
                        foreach(var part in s.subresources){var bytes=SliceBytes(raw,part);cube.SetPixelData(bytes,part.level,(CubemapFace)part.face);}
                        cube.Apply(false,false);
                        foreach(var part in s.subresources)Need(Hash(cube.GetPixelData<byte>(part.level,(CubemapFace)part.face).ToArray())==part.sha256,"Cube authored mip storage roundtrip.");
                    } else {
                        var texture=new Texture2D(s.width,s.height,format,s.mipCount>1?TextureCreationFlags.MipChain:TextureCreationFlags.None);value=texture;
                        Need(texture.mipmapCount==s.mipCount,"Do not synthesize or omit authored mip levels.");
                        foreach(var part in s.subresources)SliceBytes(raw,part);
                        texture.LoadRawTextureData(raw);texture.Apply(false,false);
                        Need(texture.GetRawTextureData<byte>().ToArray().SequenceEqual(raw),"Source texture CPU storage roundtrip.");
                    }
                    value.name="Frozen source "+s.name;value.hideFlags=HideFlags.HideAndDontSave;
                    value.filterMode=FilterMode.Bilinear;value.wrapMode=TextureWrapMode.Clamp;value.anisoLevel=0;value.mipMapBias=0;
                    Need(value.graphicsFormat==format && value.width==s.width && value.height==s.height,"Exact source texture format/extent.");
                    textures.Add(key,value);return value;
                }catch{Destroy(value);throw;}
            }
            public void Dispose(){Palette?.Dispose();foreach(var b in buffers.Values)b.Dispose();foreach(var t in textures.Values)Destroy(t);}
        }

        public readonly Draw[] Draws;
        readonly ResourceBank bank;
        bool disposed,packetApplied;
        int cameraId;
        ulong frame;
        public EndfieldNativeForwardCharacterV3(FileId preparedManifest,Func<int,Shader> shaderResolver)
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11 && SystemInfo.usesReversedZBuffer,"Reversed-Z source D3D11 contract required.");
            var m=JsonUtility.FromJson<Manifest>(System.Text.Encoding.UTF8.GetString(Read(preparedManifest)));
            Need(m!=null && m.schema=="endfield-unity-original-forward-adapter-v3" && m.status=="CPU_PREPARED_UNITY_PHYSICAL_GATE_PENDING","Frozen Research adapter manifest required.");
            Need(m.rows.Select(r=>r.@event).SequenceEqual(Enumerable.Range(78,8)),"Ordered complete original Forward78-85 required.");
            foreach(var proof in m.inactiveProofs)Read(proof);
            Need(m.rows.All(r=>r.palette.sha256==m.rows[0].palette.sha256),"One complete current/previous source palette identity required.");
            bank=new ResourceBank(m.rows[0].palette);Draws=new Draw[m.rows.Length];
            try{for(int i=0;i<Draws.Length;i++)Draws[i]=new Draw(m.rows[i],shaderResolver(m.rows[i].@event),bank);}catch{Dispose();throw;}
        }

        public void ApplyFramePacket(FramePacket packet)
        {
            Alive();if(packet==null)throw new ArgumentNullException(nameof(packet));
            Need(packet.Constants.Length==Draws.Length && packet.Palette.Length==bank.PaletteBytes,"Complete eight-draw packet and full palette required.");
            // Validate every byte extent and inactive branch invariant before mutating any GPU buffer.
            for(int d=0;d<Draws.Length;d++){
                var draw=Draws[d];Need(packet.Constants[d]!=null&&packet.Constants[d].Length==draw.Constants.Length,"Complete stage constant order.");
                for(int c=0;c<draw.Constants.Length;c++){
                    var spec=draw.Contract.constants[c];var raw=packet.Constants[d][c];
                    Need(raw!=null&&raw.Length==spec.capturedBytes,"Complete CB extent before mutation.");
                    if(spec.stage=="ps"){
                        var frozen=draw.FrozenConstants[c];
                        if(spec.slot>=3)Need(raw.SequenceEqual(frozen),"Captured light/material/cluster CBs must retain inactive-cookie proof.");
                        if(spec.slot==1)foreach(int offset in new[]{1336,1780})Need(BitConverter.ToUInt32(raw,offset)==BitConverter.ToUInt32(frozen,offset),"Inactive IV/volumetric fog gate changed.");
                        if(spec.slot==2)Need(raw.Skip(208).Take(16).SequenceEqual(frozen.Skip(208).Take(16)),"Inactive per-instance rain/snow gate changed.");
                    }
                }
            }
            CheckProduct(packet.ShadowMask,GraphicsFormat.R8G8_UNorm,2560,1600,"same-camera shadow RG");
            CheckProduct(packet.PunctualAtlas,GraphicsFormat.R16_UNorm,6144,4096,"same-camera punctual atlas");
            CheckProduct(packet.CameraDepth,GraphicsFormat.R32_SFloat,2560,1600,"same-camera depth copy");
            for(int d=0;d<Draws.Length;d++){
                var draw=Draws[d];for(int c=0;c<draw.Constants.Length;c++)draw.Constants[c].SetData(Words(packet.Constants[d][c]));
                draw.Material.SetTexture("_ScreenSpaceShadowMask",packet.ShadowMask);draw.Material.SetTexture("_PunctualLightShadowTexV2",packet.PunctualAtlas);
                if(draw.Contract.resources.Any(r=>r.kind=="Texture"&&r.texture.name=="_CameraDepthTexture"))draw.Material.SetTexture("_CameraDepthTexture",packet.CameraDepth);
            }
            bank.Palette.SetData(PaletteRows(packet.Palette));cameraId=packet.CameraInstanceId;frame=packet.SourceFrame;packetApplied=true;
        }

        /// <summary>Records into the same camera's physical PreGB D32S8. HDR and
        /// motion can also receive floor87 before/after these draws. No clear is
        /// issued. Fixed captured construction is explicit when requirePacket=false.</summary>
        public void Record(CommandBuffer commands,RenderTexture hdr,RenderTexture motion,RenderTexture sameCameraDepthStencil,
            Rect viewport,bool unityInvertCulling,int expectedCameraInstanceId,ulong expectedSourceFrame,bool requirePacket)
        {
            Alive();if(commands==null)throw new ArgumentNullException(nameof(commands));
            CheckTarget(hdr,GraphicsFormat.B10G11R11_UFloatPack32,"Forward HDR");CheckTarget(motion,GraphicsFormat.A2B10G10R10_UNormPack32,"Forward motion");
            Need(sameCameraDepthStencil!=null&&sameCameraDepthStencil.IsCreated()&&sameCameraDepthStencil.width==2560&&sameCameraDepthStencil.height==1600
                &&sameCameraDepthStencil.depthStencilFormat==GraphicsFormat.D32_SFloat_S8_UInt&&sameCameraDepthStencil.antiAliasing==1,"Same-camera full D32S8 required.");
            Need(viewport.x==0&&viewport.y==0&&viewport.width==2560&&viewport.height==1600,"Exact captured full viewport.");
            if(requirePacket)Need(packetApplied&&cameraId==expectedCameraInstanceId&&frame==expectedSourceFrame,"PreGB/Forward/casters/DoF must consume the same immutable packet.");
            commands.SetRenderTarget(new[]{new RenderTargetIdentifier(hdr),new RenderTargetIdentifier(motion)},sameCameraDepthStencil);
            commands.SetViewport(viewport);commands.EnableScissorRect(viewport);commands.SetInvertCulling(unityInvertCulling);
            foreach(var draw in Draws){
                commands.DrawMesh(draw.Mesh,Matrix4x4.identity,draw.Material,0,0);
                commands.DrawMesh(draw.Mesh,Matrix4x4.identity,draw.Material,0,1);
            }
            commands.SetInvertCulling(false);commands.DisableScissorRect();
        }

        static Mesh CreateMesh(MeshSpec spec,int sourceEvent)
        {
            Need(spec!=null&&spec.vertexCount>0&&spec.indexCount>0&&spec.indexCount%3==0&&spec.indexFormat=="UInt16","Exact source triangle mesh.");
            var attrs=spec.streams.OrderBy(a=>(int)(VertexAttribute)Enum.Parse(typeof(VertexAttribute),a.attribute)).ToArray();
            int Group(Attribute a)=>a.attribute=="Position"||a.attribute=="Normal"||a.attribute=="Tangent"?0:a.attribute=="BlendWeight"||a.attribute=="BlendIndices"?2:1;
            var data=attrs.Select(a=>Read(a.data)).ToArray();
            for(int i=0;i<data.Length;i++)Need(data[i].Length==spec.vertexCount*attrs[i].stride,"Captured Forward channel extent.");
            var descriptors=attrs.Select(a=>new VertexAttributeDescriptor((VertexAttribute)Enum.Parse(typeof(VertexAttribute),a.attribute),(VertexAttributeFormat)Enum.Parse(typeof(VertexAttributeFormat),a.format),a.dimension,Group(a))).ToArray();
            var mesh=new Mesh{name="Real Forward IA "+sourceEvent,hideFlags=HideFlags.HideAndDontSave};
            try{
                mesh.SetVertexBufferParams(spec.vertexCount,descriptors);
                for(int g=0;g<3;g++){
                    int stride=attrs.Where(a=>Group(a)==g).Sum(a=>a.stride),offset=0;var interleaved=new byte[checked(stride*spec.vertexCount)];
                    for(int a=0;a<attrs.Length;a++)if(Group(attrs[a])==g){for(int v=0;v<spec.vertexCount;v++)Buffer.BlockCopy(data[a],v*attrs[a].stride,interleaved,v*stride+offset,attrs[a].stride);offset+=attrs[a].stride;}
                    Need(mesh.GetVertexBufferStride(g)==stride,"Unity attribute layout inserted unexpected padding.");
                    mesh.SetVertexBufferData(interleaved,0,0,interleaved.Length,g,MeshUpdateFlags.DontRecalculateBounds);
                }
                byte[] ib=Read(spec.indices);Need(ib.Length==spec.indexCount*2,"Exact index bytes.");var indices=new ushort[spec.indexCount];Buffer.BlockCopy(ib,0,indices,0,ib.Length);Need(indices.All(v=>v<spec.vertexCount),"Source index range.");
                mesh.SetIndexBufferParams(indices.Length,IndexFormat.UInt16);mesh.SetIndexBufferData(indices,0,0,indices.Length,MeshUpdateFlags.DontRecalculateBounds);mesh.subMeshCount=1;
                var bounds=new Bounds(Vector3.zero,Vector3.one*100000f);mesh.SetSubMesh(0,new SubMeshDescriptor(0,indices.Length,MeshTopology.Triangles){vertexCount=spec.vertexCount,bounds=bounds},MeshUpdateFlags.DontRecalculateBounds);mesh.bounds=bounds;return mesh;
            }catch{Destroy(mesh);throw;}
        }
        static GraphicsFormat Format(string name){switch(name){case "R16_UNorm":return GraphicsFormat.R16_UNorm;case "R8G8_UNorm":return GraphicsFormat.R8G8_UNorm;case "R8G8B8A8_UNorm":return GraphicsFormat.R8G8B8A8_UNorm;case "R32_Float":return GraphicsFormat.R32_SFloat;case "BC7_UNorm":return GraphicsFormat.RGBA_BC7_UNorm;case "BC7_UNorm_SRgb":return GraphicsFormat.RGBA_BC7_SRGB;case "BC5_UNorm":return GraphicsFormat.RG_BC5_UNorm;case "BC6H_Uf16":return GraphicsFormat.RGB_BC6H_UFloat;default:throw new InvalidDataException("Unapproved exact source texture format: "+name);}}
        static byte[] SliceBytes(byte[] raw,Slice part){Need(part.offset>=0&&part.bytes>0&&part.offset+part.bytes<=raw.Length,"Authored subresource range.");var result=new byte[part.bytes];Buffer.BlockCopy(raw,part.offset,result,0,part.bytes);Need(Hash(result)==part.sha256,"Authored mip payload hash.");return result;}
        static void CheckProduct(Texture t,GraphicsFormat f,int w,int h,string label){Need(t!=null&&t.dimension==TextureDimension.Tex2D&&t.graphicsFormat==f&&t.width==w&&t.height==h,"Exact "+label+" product required.");}
        static void CheckTarget(RenderTexture t,GraphicsFormat f,string label){CheckProduct(t,f,2560,1600,label);Need(t.IsCreated()&&t.antiAliasing==1&&!t.useMipMap,"Exact single-sample no-mip "+label+" target.");}
        static uint[] Words(byte[] raw){Need(raw.Length%4==0,"Complete uint storage.");var words=new uint[raw.Length/4];Buffer.BlockCopy(raw,0,words,0,raw.Length);return words;}
        static UInt4[] PaletteRows(byte[] raw){Need(raw.Length%16==0,"Complete source uint4 palette.");var words=Words(raw);var rows=new UInt4[words.Length/4];for(int i=0;i<rows.Length;i++)rows[i]=new UInt4{x=words[i*4],y=words[i*4+1],z=words[i*4+2],w=words[i*4+3]};return rows;}
        static string Hash(byte[] raw){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(raw)).Replace("-","");}
        static byte[] Read(FileId file){Need(file!=null&&Path.IsPathRooted(file.path)&&file.bytes>0&&!string.IsNullOrEmpty(file.sha256),"Frozen absolute source identity.");var raw=File.ReadAllBytes(file.path);Need(raw.Length==file.bytes&&Hash(raw).Equals(file.sha256,StringComparison.OrdinalIgnoreCase),"Frozen source changed: "+file.path);return raw;}
        static void Need(bool value,string message){if(!value)throw new InvalidDataException(message);}
        static void Destroy(Object value){if(value!=null){if(Application.isPlaying)Object.Destroy(value);else Object.DestroyImmediate(value);}}
        void Alive(){if(disposed)throw new ObjectDisposedException(nameof(EndfieldNativeForwardCharacterV3));}
        public void Dispose(){if(disposed)return;if(Draws!=null)foreach(var draw in Draws)draw?.Dispose();bank?.Dispose();disposed=true;}
    }
}
