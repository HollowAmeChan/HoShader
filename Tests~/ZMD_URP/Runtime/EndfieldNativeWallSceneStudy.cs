using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMD.Tests
{
    /// <summary>Local fixed-capture wall in an isolated copied scene. Not a free-camera stage material.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class EndfieldNativeWallSceneStudy : MonoBehaviour
    {
        public const string InputSha = "94B15125CFE510E15231E28F23EFCC3467D7236F3DB7AB0325E753EA669B64F6";
        public string capturedInput;
        public Mesh originalMesh;
        public Shader studyShader;
        public Camera fixedCamera;
        public string boundary = "Fixed captured raw projection, original source mesh/BC7/CBs. Controlled Clamp/background queue/URP target orientation; no live raster or game-frame parity.";
        public bool Ready => material != null && constants != null;
        public MeshRenderer WallRenderer => GetComponent<MeshRenderer>();
        public Bounds OriginalMeshBounds { get; private set; }
        static readonly string[] Names = { "EndfieldWallVertexObjectCB", "EndfieldWallVertexViewCB", "EndfieldWallVertexGlobalCB", "EndfieldWallVertexDrawCB", "EndfieldWallVertexMaterialCB", "EndfieldWallViewCB", "EndfieldWallGlobalCB", "EndfieldWallDrawCB", "EndfieldWallMaterialCB" };
        static readonly int[] Extents = { 32, 1312, 1760, 65520, 304, 448, 1760, 65360, 464 };
#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class Input { public string schema; public int width, height, textureWidth, textureHeight, textureMips; public bool textureSRGB; public FileId texture, controlledNoise; public FileId[] vertexConstants, pixelConstants; }
#pragma warning restore CS0649
        ComputeBuffer[] constants;
        Material material;
        Texture2D wall, noise;

        void OnEnable() { if (!string.IsNullOrEmpty(capturedInput) && originalMesh != null && studyShader != null && fixedCamera != null) Rebuild(); }
        void OnDisable() => Release();
        void OnDestroy() => Release();
        void LateUpdate() { if (Ready && fixedCamera != null) KeepVisibleForFixedCamera(); }

        public void Rebuild()
        {
            Release();
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new NotSupportedException("D3D11 only.");
            if (!File.Exists(capturedInput) || Hash(File.ReadAllBytes(capturedInput)) != InputSha) throw new InvalidDataException("Captured wall input changed.");
            var input = JsonUtility.FromJson<Input>(File.ReadAllText(capturedInput));
            if (input == null || input.schema != "endfield-captured-wall-unity-input-v1" || input.width != 2560 || input.height != 1600 || !input.textureSRGB || input.textureWidth != 2048 || input.textureHeight != 2048 || input.textureMips != 12 || input.vertexConstants.Length != 5 || input.pixelConstants.Length != 4) throw new InvalidDataException("Unexpected captured wall contract.");
            if (originalMesh == null || originalMesh.vertexCount != 1028 || originalMesh.subMeshCount != 1 || originalMesh.GetIndexCount(0) != 5400 || originalMesh.indexFormat != IndexFormat.UInt16 || studyShader == null || studyShader.name != "Hidden/EndfieldTests/NativeWallSceneStudy" || fixedCamera == null) throw new InvalidDataException("Original mesh/study shader/fixed camera unavailable.");
            var raw = input.vertexConstants.Concat(input.pixelConstants).Select(Read).ToArray();
            for (int i = 0; i < raw.Length; i++) if (raw[i].Length != Extents[i]) throw new InvalidDataException("Raw CB extent mismatch.");
            if (BitConverter.ToUInt32(raw[3], 76) != 0 || BitConverter.ToSingle(raw[2], 0) != 2560 || BitConverter.ToSingle(raw[2], 4) != 1600) throw new InvalidDataException("Captured rigid/screen contract differs.");
            foreach (var pair in new[] { new[] { 1, 5, 448 }, new[] { 2, 6, 1760 }, new[] { 3, 7, 65360 }, new[] { 4, 8, 304 } }) if (!raw[pair[0]].Take(pair[2]).SequenceEqual(raw[pair[1]].Take(pair[2]))) throw new InvalidDataException("Shared VS/PS prefixes differ.");
            try
            {
                byte[] blocks = Read(input.texture), controlledNoise = Read(input.controlledNoise);
                wall = new Texture2D(2048, 2048, TextureFormat.BC7, 12, false) { name = "Original BC7 wall — SceneStudy", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat, anisoLevel = 1 };
                wall.LoadRawTextureData(blocks); wall.Apply(false, false);
                if (wall.mipmapCount != 12 || !wall.GetRawTextureData<byte>().ToArray().SequenceEqual(blocks)) throw new InvalidDataException("BC7 payload changed.");
                noise = new Texture2D(4, 4, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Repeat };
                noise.LoadRawTextureData(controlledNoise); noise.Apply(false, false);
                material = new Material(studyShader) { name = "Original wall — controlled fixed-capture background study", hideFlags = HideFlags.HideAndDontSave, renderQueue = 1000 };
                constants = new ComputeBuffer[9];
                for (int i = 0; i < raw.Length; i++) { var words = new uint[raw[i].Length / 4]; Buffer.BlockCopy(raw[i], 0, words, 0, raw[i].Length); constants[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); constants[i].SetData(words); material.SetConstantBuffer(Shader.PropertyToID(Names[i]), constants[i], 0, raw[i].Length); }
                material.SetTexture("_MainTex", wall); material.SetTexture("_InkWashDistortNoiseTex", noise);
                GetComponent<MeshFilter>().sharedMesh = originalMesh; OriginalMeshBounds = originalMesh.bounds;
                var renderer = WallRenderer; renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off; renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                KeepVisibleForFixedCamera(); renderer.enabled = true;
            }
            catch { Release(); throw; }
        }

        public void KeepVisibleForFixedCamera()
        {
            // Renderer-only culling override. Original local vertex data and original Mesh.bounds are untouched.
            WallRenderer.bounds = new Bounds(fixedCamera.transform.position, Vector3.one * 10000f);
        }
        void Release()
        {
            if (constants != null) foreach (var cb in constants) cb?.Dispose(); constants = null;
            if (material != null) { if (WallRenderer != null && WallRenderer.sharedMaterial == material) WallRenderer.sharedMaterial = null; DestroyLocal(material); material = null; }
            if (wall != null) { DestroyLocal(wall); wall = null; } if (noise != null) { DestroyLocal(noise); noise = null; }
        }
        static void DestroyLocal(UnityEngine.Object value) { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
        static byte[] Read(FileId id) { if (id == null || !File.Exists(id.path)) throw new InvalidDataException("Source file missing."); var raw = File.ReadAllBytes(id.path); if (raw.LongLength != id.bytes || Hash(raw) != id.sha256) throw new InvalidDataException("Pinned source file changed: " + id.path); return raw; }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
    }
}
