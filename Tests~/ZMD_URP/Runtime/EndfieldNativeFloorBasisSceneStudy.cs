using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMD.Tests
{
    /// <summary>Local fixed-captured-camera Floor87 in the already-native offscreen basis. The old reflected binder is untouched.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class EndfieldNativeFloorBasisSceneStudy : MonoBehaviour
    {
        public const string InputSha = "239BE41322E91CA22696B25A4332A805888F387DE0C0BD4A9E98B3A3EFEE3C5A";
        public string capturedInput;
        public Mesh originalMesh;
        public Shader studyShader;
        public Camera fixedCamera;
        public bool controlledRepeat;
        public string boundary = "Floor87 RT0 original mesh/linear BC7/rawCB at fixed captured2560x1600 and IdentityRows native offscreen clip/SV_Position basis. Controlled Clamp opaque queue2000/CullOff/ZWriteOn/LEqual; not authored HGRP stencil/live sampler or free camera. No shadow/AO/DoF/final-game acceptance. New scene binder only; no global shader state.";
        public bool Ready => material != null && constants != null;
        public MeshRenderer FloorRenderer => GetComponent<MeshRenderer>();

#pragma warning disable CS0649
        [Serializable] sealed class FileId { public string path, sha256; public long bytes; }
        [Serializable] sealed class TextureInput { public int width, height, mipCount; public bool sRGB; public FileId payload; }
        [Serializable] sealed class Row { public int @event; public FileId[] vertexConstants, pixelConstants; }
        [Serializable] sealed class Input { public string schema; public int width, height; public TextureInput[] textures; public Row[] rows; public FileId[] production; }
#pragma warning restore CS0649
        static readonly string[] Names = { "EFFV_RawCB0", "EFFV_RawCB1", "EFFV_RawCB2", "EFF87_RawCB0", "EFF87_RawCB1", "EFF87_RawCB2" };
        static readonly int[] Extents = { 1312, 320, 65456, 720, 1408, 112 };
        ComputeBuffer[] constants;
        Texture2D sdf, floor;
        Material material;

        void OnEnable() { if (!string.IsNullOrEmpty(capturedInput) && originalMesh != null && studyShader != null && fixedCamera != null) Rebuild(); }
        void OnDisable() => Release();
        void OnDestroy() => Release();
        void LateUpdate() { if (Ready && fixedCamera != null) KeepVisibleForFixedCamera(); }

        public void Rebuild()
        {
            Release();
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11) throw new NotSupportedException("Fixed D3D11 candidate only.");
            if (!File.Exists(capturedInput) || Hash(File.ReadAllBytes(capturedInput)) != InputSha) throw new InvalidDataException("Original floor input changed.");
            var input = JsonUtility.FromJson<Input>(File.ReadAllText(capturedInput));
            if (input == null || input.schema != "endfield-captured-floor-unity-input-v1" || input.width != 2560 || input.height != 1600 || input.textures?.Length != 2 || input.rows?.Length != 2) throw new InvalidDataException("Complete original Floor contract required.");
            foreach (var file in input.production) Read(file);
            if (originalMesh == null || originalMesh.vertexCount != 4 || originalMesh.subMeshCount != 1 || originalMesh.GetIndexCount(0) != 6 || originalMesh.indexFormat != IndexFormat.UInt16 || fixedCamera == null || studyShader == null || studyShader.name != "Hidden/EndfieldTests/NativeFloorBasisSceneStudy") throw new InvalidDataException("Original Floor mesh / explicit study camera and shader required.");
            var row = input.rows.Single(r => r.@event == 87);
            var raw = row.vertexConstants.Concat(row.pixelConstants).Select(Read).ToArray();
            if (raw.Length != Extents.Length) throw new InvalidDataException("Six original raw CBs required.");
            for (int i = 0; i < raw.Length; i++) if (raw[i].Length != Extents[i]) throw new InvalidDataException("Original raw CB extent changed.");
            if (BitConverter.ToSingle(raw[4], 83 * 16 + 8) != 0) throw new InvalidDataException("Captured scattering-off branch required; no invented 3D input.");
            try
            {
                sdf = Load(input.textures[0], 1, "Original SDF BC7 — floor candidate");
                floor = Load(input.textures[1], 12, "Original floor BC7 — floor candidate");
                material = new Material(studyShader) { name = "Original Floor87 — controlled already-native basis", hideFlags = HideFlags.HideAndDontSave, renderQueue = 2000 };
                if (controlledRepeat) material.EnableKeyword("EFFT_REPEAT");
                material.SetFloat("_EFTransportCamera", 0); material.SetFloat("_EFTransportRestoreNativeY", 0); material.SetFloat("_EFBasisCameraRoute", 0); material.SetFloat("_EFTransportTarget", 0); material.SetFloat("_EFTransportDiagnostic", 0);
                material.SetTexture("_EndfieldFloorSDF", sdf); material.SetTexture("_EndfieldFloorBase", floor);
                constants = new ComputeBuffer[6];
                for (int i = 0; i < constants.Length; i++) { var words = new uint[raw[i].Length / 4]; Buffer.BlockCopy(raw[i], 0, words, 0, raw[i].Length); constants[i] = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); constants[i].SetData(words); material.SetConstantBuffer(Shader.PropertyToID(Names[i]), constants[i], 0, raw[i].Length); }
                GetComponent<MeshFilter>().sharedMesh = originalMesh;
                var renderer = FloorRenderer; renderer.sharedMaterial = material; renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false; renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off; renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                KeepVisibleForFixedCamera(); renderer.enabled = true;
            }
            catch { Release(); throw; }
        }

        Texture2D Load(TextureInput input, int mips, string label)
        {
            if (input.width != 2048 || input.height != 2048 || input.mipCount != mips || input.sRGB) throw new InvalidDataException("Original linear BC7 layout changed.");
            byte[] raw = Read(input.payload);
            var texture = new Texture2D(2048, 2048, TextureFormat.BC7, mips, true) { name = label, hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = controlledRepeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, anisoLevel = 1 };
            try { texture.LoadRawTextureData(raw); texture.Apply(false, false); if (texture.mipmapCount != mips || UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat) || !texture.GetRawTextureData<byte>().ToArray().SequenceEqual(raw)) throw new InvalidDataException("Original linear BC7 payload changed during upload."); return texture; }
            catch { DestroyLocal(texture); throw; }
        }
        public void KeepVisibleForFixedCamera() { FloorRenderer.bounds = new Bounds(fixedCamera.transform.position, Vector3.one * 10000); }
        void Release()
        {
            if (constants != null) foreach (var cb in constants) cb?.Dispose(); constants = null;
            if (material != null) { if (FloorRenderer != null && FloorRenderer.sharedMaterial == material) FloorRenderer.sharedMaterial = null; DestroyLocal(material); material = null; }
            if (sdf != null) { DestroyLocal(sdf); sdf = null; } if (floor != null) { DestroyLocal(floor); floor = null; }
        }
        static byte[] Read(FileId file) { if (file == null || !File.Exists(file.path)) throw new InvalidDataException("Pinned floor input missing."); var raw = File.ReadAllBytes(file.path); if (raw.LongLength != file.bytes || Hash(raw) != file.sha256) throw new InvalidDataException("Pinned floor input changed: " + file.path); return raw; }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static void DestroyLocal(UnityEngine.Object value) { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
    }
}
