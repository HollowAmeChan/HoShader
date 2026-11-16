using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>
    /// Reads only Seraph's staged source contracts. This helper does not open or
    /// save a scene, infer imported bones, create a light rig, or start Unity.
    /// Each Configure method is deliberately separate from renderer-feature setup.
    /// </summary>
    public static class EndfieldSeraphRenderInputs
    {
        public const string Root = "Assets/EndfieldLocal/Seraph/RenderContracts";
        public const string PunctualShadowRoot = Root + "/PunctualShadow";
        const string Schema = "endfield-seraph-captured-render-contract-v1";
        const string Pixel = "bb456dacd421499c", Vertex = "5869b530fc5ca4cf";
        const string PixelSha = "4D824BF8B7339CC1D12449C4EA9CC52082A1B6AEBDCA948D467E0EA17D58D245";
        const string VertexSha = "4375F5834448E05F55CB9BEA6C391B5D03315E0854C174E95B60427CCD4E8BD1";
        static readonly string[] DofPrograms = { "462823980d41999b", "504c88d34a0d2d32", "f5246a72d67c9598",
            "49c431af86a7a3a8", "9cee3e3bbf815d50", "fc85695ab33a7e55", "033cb108e2dea421",
            "b7b9e675409df023", "5eac4738d00f1d3c", "9ed0956e298a9cb8", "8fe699f07f6aba81" };

        [Serializable] public sealed class AssetRef { public string asset, sha256; public int bytes; }
        [Serializable] public sealed class Proof { public string path, sha256, runtimeHash; public long bytes; }
        [Serializable] public sealed class ProgramPair { public Proof ps, vs; }
        [Serializable] public sealed class HashPair { public string ps, vs; }
        [Serializable] public sealed class Window
        {
            public string stage, status, pool, windowSha256;
            public int slot, firstConstant, numConstants, byteOffset, byteLength, bindEvent;
        }
        [Serializable] public sealed class NamedField
        {
            public string name, buffer;
            public int slot, byteOffset;
            public float[] float32;
            public uint[] uint32;
        }
        // Some packed light words represent infinity or uint subnormals. Read
        // the JSON's uint32 values; never round-trip those bits through text floats.
        [Serializable] public sealed class PackedRegister { public int row; public uint[] uint32; }
        [Serializable] public sealed class PackedLight
        {
            public int nativeBufferIndex;
            public uint nprKindUInt32;
            public PackedRegister[] records;
        }
        [Serializable] public sealed class Punctual
        {
            public uint[] binningHeaderRaw, maskUnionWords;
            public int[] capturedNativeIndices;
            public PackedLight[] lights;
            public string boundary;
        }
        [Serializable] public sealed class CameraInput
        {
            public float[] sourceWorldPosition, sourceForward, sourceUp, sourceDrawOrigin, sourcePositionRelativeToDrawOrigin;
            public float verticalFovDegrees, aspect, nearClip, farClip;
            public string qualification;
        }
        [Serializable] public sealed class DofStage { public string cs; public int @event; public Window binding; }
        [Serializable] public sealed class Dof { public AssetRef profile160; public DofStage[] stages; public string boundary; }
        [Serializable] public sealed class ShadowProgram { public string passName, runtimePixelHash, runtimeVertexHash; }
        [Serializable] public sealed class Shadow
        {
            public int @event;
            public ShadowProgram program;
            public Window binding;
            public AssetRef asset;
        }
        [Serializable] public sealed class Receiver { public int @event; public Window binding; public AssetRef material64; public ProgramPair programs; }
        [Serializable] public sealed class CaptureData
        {
            public string capture;
            public Proof cbIndex, log;
            public int @event;
            public HashPair programHashes;
            public Window[] windows;
            public AssetRef[] assets;
            public EndfieldIlluminationProfile.ChannelEvidence[] channelEvidence;
            public NamedField[] namedFields;
            public CameraInput camera;
            public Punctual punctual;
            public Dof dof;
            public Shadow[] shadow;
            public Receiver receiver;
        }
        [Serializable] sealed class Manifest
        {
            public string schema, characterId, boundary;
            public Proof extractor, sourceCbExtractor, sourceSymbols;
            public ProgramPair programs;
            public AssetRef capsules, characterHelper;
            public CaptureData[] captures;
        }
        [Serializable] sealed class PunctualShadowRecord
        {
            public int nativeBufferIndex, originalShadowIndex, byteOffset, sourceBaseByteOffset;
            public uint nprKindUInt32;
            public AssetRef asset;
        }
        [Serializable] sealed class PunctualShadowCapture
        {
            public int captureNumber, @event;
            public string capture;
            public Proof sourceT2;
            public PunctualShadowRecord[] records;
        }
        [Serializable] sealed class PunctualShadowManifest
        {
            public string schema, characterId;
            public Proof extractor, renderContract, exactConsumer;
            public PunctualShadowCapture[] captures;
        }
        [Serializable] sealed class SourceIdentity { public string key, cab, pathId; }
        [Serializable] sealed class SourcePointer { public int m_FileID; public long m_PathID; }
        [Serializable] sealed class RootBoneBinding
        {
            public string rendererPath, sourceRootBonePath;
            public SourceIdentity rendererIdentity, sourceRootBoneTransformIdentity;
            public SourcePointer rootBonePPtr;
            public Proof sourceRendererTree;
        }
        [Serializable] sealed class RootBoneManifest
        {
            public string schema, characterId, paletteOriginRendererPath, paletteOriginSourceRootBonePath;
            public Proof extractor, sourcePrefab;
            public RootBoneBinding[] records;
        }
        [Serializable] sealed class NativeRendererTree { public SourcePointer m_RootBone, m_GameObject; }
        [Serializable] sealed class NativePrefabNode { public SourceIdentity identity, transform; public string path; }
        [Serializable] sealed class NativePrefab { public NativePrefabNode[] nodes; }
        public sealed class SourceFrames
        {
            public Transform PaletteOrigin { get; internal set; }
            public Vector3 PaletteOriginLocalOffset { get; internal set; }
            public string PaletteOriginEvidence { get; internal set; }
            public int BoundRenderers { get; internal set; }
            public int BoundHairRenderers { get; internal set; }
        }

        public sealed class Capture
        {
            public int Number { get; internal set; }
            public string AssetRoot { get; internal set; }
            public string ManifestSha256 { get; internal set; }
            public bool SourcePoolsVerified { get; internal set; }
            public CaptureData Data { get; internal set; }
            public TextAsset CapsuleAsset { get; internal set; }
            public TextAsset FloorReceiverAsset { get; internal set; }
            public TextAsset DofAsset { get; internal set; }
            public string Evidence => Data.capture + ":event" + Data.@event + "; manifest SHA256=" + ManifestSha256
                + (SourcePoolsVerified ? "; assets rechecked against original D3D11.1 pool slices" : "; staged asset integrity only; original pools not rechecked");
            internal byte[][] constants;
            internal byte[] roleShadow;
            public byte[] ReadConstantWindow(int slot)
            {
                if (slot < 0 || slot >= constants.Length) throw new ArgumentOutOfRangeException(nameof(slot));
                return (byte[])constants[slot].Clone();
            }
            public Vector4 ConstantRow(int slot, int row) => ReadVector(constants[slot], checked(row * 16));
            public uint ConstantWord(int slot, int row, int component)
            {
                if (component < 0 || component > 3) throw new ArgumentOutOfRangeException(nameof(component));
                return BitConverter.ToUInt32(constants[slot], checked(row * 16 + component * 4));
            }
        }

        /// <summary>Default verifies the immutable staged assets AND their original pools.</summary>
        public static Capture Load(int captureNumber = 2, bool verifySourcePools = true)
        {
            if (captureNumber < 1 || captureNumber > 3) throw new ArgumentOutOfRangeException(nameof(captureNumber));
            byte[] manifestBytes = File.ReadAllBytes(Root + "/render-contract.json");
            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(Root + "/render-contract.json"));
            if (manifest == null || manifest.schema != Schema || manifest.characterId != "chr_0011_seraph" || manifest.captures?.Length != 3
                || manifest.programs?.ps?.sha256 != PixelSha || manifest.programs?.vs?.sha256 != VertexSha
                || manifest.programs.ps.runtimeHash != Pixel || manifest.programs.vs.runtimeHash != Vertex)
                throw new InvalidDataException("Require the actor-local, exact-program Seraph render contract.");
            var data = manifest.captures[captureNumber - 1];
            var separate = JsonUtility.FromJson<CaptureData>(File.ReadAllText(Root + "/capture" + captureNumber + "/render-inputs.json"));
            if (data == null || separate == null || JsonUtility.ToJson(data) != JsonUtility.ToJson(separate)
                || data.programHashes?.ps != Pixel || data.programHashes?.vs != Vertex
                || !data.capture.EndsWith("赛希" + captureNumber, StringComparison.Ordinal))
                throw new InvalidDataException("The manifest and selected capture disagree.");
            var result = new Capture { Number = captureNumber, AssetRoot = Root, Data = data,
                ManifestSha256 = Sha(manifestBytes), SourcePoolsVerified = verifySourcePools, constants = new byte[8][] };
            var pools = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            if (verifySourcePools)
            {
                foreach (Proof proof in new[] { manifest.extractor, manifest.sourceCbExtractor, manifest.sourceSymbols,
                    manifest.programs.ps, manifest.programs.vs, data.cbIndex, data.log }) CheckProof(proof);
            }
            for (int slot = 0; slot < 8; slot++)
            {
                string name = "capture" + captureNumber + "/silk-ps-b" + slot + ".bytes";
                var asset = Unique(data.assets, x => x.asset == name, "constant asset " + slot);
                byte[] raw = CheckedAsset(asset);
                var window = Unique(data.windows, x => x.stage == "ps" && x.slot == slot, "PS window " + slot);
                ValidateWindow(raw, window, data, verifySourcePools, pools);
                result.constants[slot] = raw;
            }
            if (data.channelEvidence?.Length != 68) throw new InvalidDataException("All CP0..16 component evidence is required.");
            for (int i = 0; i < 17; i++) for (int c = 0; c < 4; c++)
            {
                string name = "CP" + i + "." + "xyzw"[c];
                var evidence = Unique(data.channelEvidence, x => x.channel == name, name + " evidence");
                if (evidence.status != EndfieldIlluminationProfile.EvidenceStatus.CapturedFrame || string.IsNullOrWhiteSpace(evidence.source)
                    || !Finite(result.ConstantRow(1, 110 + i)[c])) throw new InvalidDataException("Incomplete captured " + name);
            }
            result.CapsuleAsset = CheckedTextAsset(manifest.capsules);
            CheckedAsset(manifest.characterHelper);
            if (data.dof?.stages?.Length != DofPrograms.Length) throw new InvalidDataException("Require all eleven captured DoF stages.");
            for (int i = 0; i < DofPrograms.Length; i++)
                if (data.dof.stages[i].cs != DofPrograms[i] || data.dof.stages[i].binding?.slot != (i == 0 || i == 1 || i == 10 ? 1 : 0))
                    throw new InvalidDataException("Original DoF stage identity changed.");
            result.DofAsset = CheckedTextAsset(data.dof.profile160);
            if (result.DofAsset.bytes.Length != 160) throw new InvalidDataException("Require the exact DoF160 prefix.");
            if (verifySourcePools) foreach (DofStage stage in data.dof.stages)
                ValidatePrefix(result.DofAsset.bytes, stage.binding, data, pools);
            var role = Unique(data.shadow, x => x.program?.passName == "ScreenSpaceShadowResolve_Character", "role resolve");
            if (role.program.runtimePixelHash != "1be870a2fa6e28c3" || role.program.runtimeVertexHash != "7012cccc7727b990"
                || role.binding?.stage != "ps" || role.binding.slot != 3) throw new InvalidDataException("Role resolve identity changed.");
            result.roleShadow = CheckedAsset(role.asset);
            ValidateWindow(result.roleShadow, role.binding, data, verifySourcePools, pools);
            if (data.receiver?.programs?.ps?.runtimeHash != "62949e6e6656810e" || data.receiver.programs.vs?.runtimeHash != "a94ba6c724889352")
                throw new InvalidDataException("Original floor receiver program identity changed.");
            result.FloorReceiverAsset = CheckedTextAsset(data.receiver.material64);
            if (result.FloorReceiverAsset.bytes.Length != 64) throw new InvalidDataException("Require the complete original floor material64.");
            if (verifySourcePools) ValidatePrefix(result.FloorReceiverAsset.bytes, data.receiver.binding, data, pools);
            ValidateCamera(result);
            ValidatePunctual(result);
            return result;
        }

        /// <summary>Explicitly map the captured actor's local draw coordinates to preview world.</summary>
        public static Matrix4x4 SourceToPreview(Capture capture, Matrix4x4 verifiedPreviewDrawLocalToWorld)
        {
            Require(capture); RequireRigid(verifiedPreviewDrawLocalToWorld, nameof(verifiedPreviewDrawLocalToWorld));
            Matrix4x4 capturedDraw = Matrix4x4.zero;
            for (int c = 0; c < 4; c++) capturedDraw.SetColumn(c, capture.ConstantRow(2, c));
            RequireRigid(capturedDraw, "captured actor draw transform");
            Matrix4x4 result = verifiedPreviewDrawLocalToWorld * capturedDraw.inverse;
            RequireRigid(result, "derived source-to-preview transform"); return result;
        }

        public static EndfieldIlluminationProfile CreateIllumination(Capture capture, Matrix4x4 sourceToPreview,
            Cubemap verifiedCubemap = null, string cubemapEvidence = null)
        {
            Require(capture); RequireRigid(sourceToPreview, nameof(sourceToPreview));
            if (verifiedCubemap != null && string.IsNullOrWhiteSpace(cubemapEvidence))
                throw new ArgumentException("A supplied cubemap needs its own provenance.");
            var profile = ScriptableObject.CreateInstance<EndfieldIlluminationProfile>();
            try
            {
                profile.name = "Seraph captured illumination " + capture.Number;
                profile.characterParams = Enumerable.Range(0, 17).Select(i => capture.ConstantRow(1, 110 + i)).ToArray();
                // CP6 and CP11 are world-space vectors. CP9.xy is a 2D world or
                // camera direction, not a generic three-component world vector.
                profile.characterParams[6] = MapDirection(profile.characterParams[6], sourceToPreview);
                profile.characterParams[11] = MapDirection(profile.characterParams[11], sourceToPreview);
                Vector4 cp8 = profile.characterParams[8], cp9 = profile.characterParams[9], cp15 = profile.characterParams[15];
                if ((cp8.x != 0 || cp8.y != 0 || cp8.z != 0) && cp8.w != 0 && cp15.w < 1)
                {
                    Vector3 mapped = sourceToPreview.MultiplyVector(new Vector3(cp9.x, cp9.y, 0));
                    if (Mathf.Abs(mapped.z) > 1e-5f)
                        throw new InvalidOperationException("This source-to-preview rotation cannot represent the active world-XY auto-Rim direction.");
                    cp9.x = mapped.x; cp9.y = mapped.y; profile.characterParams[9] = cp9;
                }
                profile.evidence = capture.Data.channelEvidence.Select(x => new EndfieldIlluminationProfile.ChannelEvidence
                    { channel = x.channel, status = x.status, source = x.source + "; source-world directions remapped by the explicit rigid coordinate map" }).ToArray();
                profile.permitConstructorFallbacks = false; profile.cameraFollow = false;
                profile.sourceEvidence = capture.Evidence + "; CP11 is a captured direction, not a recovered live camera-follow configuration.";
                profile.nativeDirectionalInputs = true; profile.nativeDirectionalDirection = true;
                profile.directionalDirection = MapDirection(Field(capture, "_DirectionalLightDirection", 3, 0, 4), sourceToPreview);
                profile.directionalColor = capture.ConstantRow(3, 1);
                profile.directionalCustomData1 = Field(capture, "_DirectionalLightCustomData1", 3, 48, 4);
                profile.directionalCustomData2 = capture.ConstantRow(3, 4);
                profile.environmentGlobalParams0 = Field(capture, "_EnvironmentGlobalParams0", 1, 464, 4);
                profile.exposureWithMiscParams = Field(capture, "_ExposureWithMiscParams", 1, 432, 4);
                profile.directionalShadowStrength = ReadVector(capture.roleShadow, 34 * 16).x;
                profile.nativeSurfaceMipBiasEnabled = true;
                profile.nativeSurfaceMipBias = Field(capture, "_GlobalMipBias", 1, 416, 1).x;
                profile.nativeSurfaceMipBiasEvidence = capture.Evidence + "; PSb1 byte416 _GlobalMipBias";
                Vector4 forced = ReadVector(capture.roleShadow, 35 * 16);
                profile.nativeForcedSceneShadow = forced.w >= .99f;
                profile.forcedSceneShadowVisibility = forced.z;
                profile.forcedSceneShadowEvidence = capture.Evidence + "; actual character ScreenSpaceShadowResolve PSb3 row35; scene R only, role G remains independent";
                profile.sceneInputEvidence = capture.Evidence + "; own PSb1 globals and PSb3 directional records; native directionalColor retained, CustomData1 consumed";
                profile.resolvedAutoIV = false; profile.allowURPAdditionalLights = false;
                profile.characterCubemap = verifiedCubemap; profile.cubemapEvidence = cubemapEvidence;
                if (!profile.CanPublish(out string reason)) throw new InvalidDataException(reason);
                return profile;
            }
            catch { UnityEngine.Object.DestroyImmediate(profile); throw; }
        }

        public static EndfieldIlluminationPublisher ConfigureIllumination(Capture capture, GameObject actor, Camera camera,
            EndfieldIlluminationProfile profile, Transform verifiedPaletteOrigin, Vector3 verifiedPaletteOriginLocalOffset,
            string paletteOriginEvidence)
        {
            Require(capture);
            if (actor == null || camera == null || profile == null || verifiedPaletteOrigin == null || !Finite(verifiedPaletteOriginLocalOffset)
                || string.IsNullOrWhiteSpace(paletteOriginEvidence))
                throw new ArgumentException("Supply this actor, camera, profile and independently verified native rootBone palette origin/basis offset.");
            if (!profile.CanPublish(out string error)) throw new InvalidDataException(error);
            var publisher = GetOrAdd<EndfieldIlluminationPublisher>(actor);
            publisher.profile = profile; publisher.targetRenderers = actor.GetComponentsInChildren<Renderer>(true);
            publisher.verifiedPaletteOrigin = verifiedPaletteOrigin; publisher.verifiedPaletteOriginLocalOffset = verifiedPaletteOriginLocalOffset;
            publisher.paletteOriginEvidence = paletteOriginEvidence; publisher.permitGeometricProbeAdapter = false;
            publisher.enabled = true; publisher.Apply(camera); EditorUtility.SetDirty(publisher); return publisher;
        }

        public static SourceFrames ConfigureSourceFrames(Capture capture, GameObject actor,
            Matrix4x4 verifiedNativeToImportedBoneBasis, string importedBasisEvidence)
        {
            Require(capture); RequireRigid(verifiedNativeToImportedBoneBasis, nameof(verifiedNativeToImportedBoneBasis));
            if (actor == null || string.IsNullOrWhiteSpace(importedBasisEvidence))
                throw new ArgumentException("Require this actor and its independently verified imported-bone conjugation evidence.");
            string path = Root + "/source-rootbone-bindings.json";
            var manifest = JsonUtility.FromJson<RootBoneManifest>(File.ReadAllText(path));
            if (manifest == null || manifest.schema != "endfield-seraph-rootbone-bindings-v1" || manifest.characterId != "chr_0011_seraph"
                || manifest.records?.Length != 13 || actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length != 13)
                throw new InvalidDataException("Require the complete thirteen-renderer Seraph rootBone source contract.");
            NativePrefab native = null;
            if (capture.SourcePoolsVerified)
            {
                CheckProof(manifest.extractor); CheckProof(manifest.sourcePrefab);
                native = JsonUtility.FromJson<NativePrefab>(File.ReadAllText(manifest.sourcePrefab.path));
            }
            var result = new SourceFrames(); var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (var binding in manifest.records)
            {
                if (binding == null || !paths.Add(binding.rendererPath) || binding.rootBonePPtr?.m_FileID != 0
                    || binding.sourceRootBoneTransformIdentity?.key != binding.rendererIdentity?.cab + ":" + binding.rootBonePPtr.m_PathID)
                    throw new InvalidDataException("Duplicate/unresolved source renderer rootBone.");
                if (native != null)
                {
                    CheckProof(binding.sourceRendererTree);
                    var tree = JsonUtility.FromJson<NativeRendererTree>(File.ReadAllText(binding.sourceRendererTree.path));
                    if (tree.m_RootBone?.m_FileID != 0 || tree.m_GameObject?.m_FileID != 0 || tree.m_RootBone.m_PathID != binding.rootBonePPtr.m_PathID)
                        throw new InvalidDataException("RootBone contract differs from the original serialized SMR PPtr.");
                    var sourceBone = Unique(native.nodes, x => x.transform?.key == binding.sourceRootBoneTransformIdentity.key, "source rootBone Transform");
                    var sourceRenderer = Unique(native.nodes, x => x.identity?.key == binding.rendererIdentity.cab + ":" + tree.m_GameObject.m_PathID, "source renderer GameObject");
                    if (sourceBone.path != binding.sourceRootBonePath || sourceRenderer.path != binding.rendererPath)
                        throw new InvalidDataException("RootBone paths differ from their original resolved identities.");
                }
                Transform rendererTransform = actor.transform.Find(binding.rendererPath), bone = actor.transform.Find(binding.sourceRootBonePath);
                var renderer = rendererTransform != null ? rendererTransform.GetComponent<SkinnedMeshRenderer>() : null;
                if (renderer == null || bone == null) throw new InvalidDataException("Exact source renderer/bone hierarchy path missing: " + binding.rendererPath);
                string evidence = path + "; SMR " + binding.rendererIdentity.key + " original rootBone Transform "
                    + binding.sourceRootBoneTransformIdentity.key + "; imported basis: " + importedBasisEvidence;
                var skin = GetOrAdd<EndfieldSkinReferenceFrame>(renderer.gameObject);
                skin.referenceFrame = bone; skin.nativeToReference = verifiedNativeToImportedBoneBasis;
                skin.evidenceKind = EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified;
                skin.sourceEvidence = evidence; skin.targetRenderers = new Renderer[] { renderer }; skin.enabled = true; skin.Apply();
                EditorUtility.SetDirty(skin); result.BoundRenderers++;
                if (renderer.sharedMaterials.Any(m => m != null && m.HasProperty("_MaterialType") && Mathf.Abs(m.GetFloat("_MaterialType") - 3) < .1f))
                {
                    var hair = GetOrAdd<EndfieldHairReferenceFrame>(renderer.gameObject);
                    hair.referenceFrame = bone; hair.nativeToReference = verifiedNativeToImportedBoneBasis;
                    hair.sourceEvidence = evidence; hair.targetRenderers = new Renderer[] { renderer }; hair.enabled = true; hair.Apply();
                    EditorUtility.SetDirty(hair); result.BoundHairRenderers++;
                }
                if (binding.rendererPath == manifest.paletteOriginRendererPath)
                {
                    if (binding.sourceRootBonePath != manifest.paletteOriginSourceRootBonePath)
                        throw new InvalidDataException("Palette origin differs from its exact source face rootBone.");
                    result.PaletteOrigin = bone; result.PaletteOriginLocalOffset = verifiedNativeToImportedBoneBasis.MultiplyPoint3x4(Vector3.zero);
                    result.PaletteOriginEvidence = evidence + "; original frame origin, with the explicit native-to-imported basis applied";
                }
            }
            if (result.PaletteOrigin == null) throw new InvalidDataException("Original face rootBone palette origin was not bound.");
            return result;
        }

        /// <summary>Frozen captured lights only. Does not claim recovered source PPtrs, followers, priorities or live culling.</summary>
        public static EndfieldPunctualPublisher ConfigurePunctual(Capture capture, GameObject actor, Camera camera,
            Matrix4x4 sourceToPreview, string capturedStaticAdapterEvidence)
        {
            Require(capture); RequireRigid(sourceToPreview, nameof(sourceToPreview));
            if (actor == null || camera == null || string.IsNullOrWhiteSpace(capturedStaticAdapterEvidence))
                throw new ArgumentException("Require this actor/camera and an explicit captured-static light adapter description.");
            var entries = new List<EndfieldPunctualPublisher.Entry>();
            foreach (PackedLight light in capture.Data.punctual.lights)
            {
                int index = light.nativeBufferIndex, row = 6 + index * 8;
                Vector4 r0 = capture.ConstantRow(3, row), r1 = capture.ConstantRow(3, row + 1), r2 = capture.ConstantRow(3, row + 2),
                    r3 = capture.ConstantRow(3, row + 3), r4 = capture.ConstantRow(3, row + 4), r5 = capture.ConstantRow(3, row + 5),
                    r6 = capture.ConstantRow(3, row + 6), r7 = capture.ConstantRow(3, row + 7);
                if ((r0.w != 0 && r0.w != 1) || light.nprKindUInt32 > 4 || r1.w <= 0 || !Finite(r1.w) || r5.w != 0 || r7.w != -1
                    || (r0.w == 1 && r2.z > 0) || r7.y != 0 || (r3.z != 0 && r3.z != 1))
                    throw new InvalidDataException("Captured light requires an unimplemented native kind/volume/cookie/tube/radius feature at index " + index);
                bool shadow = false;
                if (r0.w == 0)
                {
                    if (!Finite(r3.x) || (r3.x >= 0 && r3.x != Mathf.Floor(r3.x))) throw new InvalidDataException("Invalid native spot shadow index.");
                    shadow = r3.x >= 0;
                }
                else
                {
                    uint first = capture.ConstantWord(3, row + 2, 3), second = capture.ConstantWord(3, row + 3, 0);
                    foreach (uint word in new[] { first, second }) for (int shift = 0; shift <= 20; shift += 10)
                        if (((word >> shift) & 1023) != 1023) throw new InvalidDataException("Captured point light needs a separate six-face shadow producer.");
                }
                var entry = new EndfieldPunctualPublisher.Entry
                {
                    sourceId = capture.Data.capture + ":nativeBufferIndex=" + index,
                    enabled = true, kind = (EndfieldPunctualPublisher.Kind)(int)r0.w,
                    nprKind = (EndfieldPunctualPublisher.NprKind)light.nprKindUInt32,
                    // Priority is not recovered and is not consulted by the
                    // explicitly selected captured-sequence adapter.
                    priority = 0, publishedRGB = r0, range = 1 / r1.w, falloffExponent = r6.w,
                    specularMultiplier = r7.z, npr = r4, characterOnly = r3.z == 1,
                    cosineOuter = r0.w == 0 ? r2.z : 0, inverseCosineGap = r0.w == 0 ? r2.w : 1,
                    permitCapturedInfiniteSpotGap = r0.w == 0 && float.IsPositiveInfinity(r2.w),
                    requiresShadow = shadow, shadowVisibilitySlice = shadow ? entries.Count(x => x.requiresShadow) : 0,
                    follow = EndfieldPunctualPublisher.FollowMode.Static,
                    authoredSourcePosition = r1, authoredSourceForward = DecodeAxis(new Vector2(r2.x, r2.y))
                };
                entries.Add(entry);
            }
            var publisher = GetOrAdd<EndfieldPunctualPublisher>(actor);
            publisher.lights = entries.ToArray(); publisher.targetRenderers = actor.GetComponentsInChildren<Renderer>(true);
            publisher.sourceToWorld = sourceToPreview; publisher.orderMode = EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter;
            publisher.verifiedPriorityDistanceSort = false; publisher.disableRimShadowOcclusionForPreview = false;
            publisher.sourceEvidence = capture.Evidence + "; exact seven native mask-union records, frozen positions/directions/RGB; sourceId is a capture-local identity, not a recovered game PPtr; " + capturedStaticAdapterEvidence;
            publisher.orderEvidence = capture.Evidence + "; captured native buffer index order retained; source priority/distance schedule not inferred; stable shadow slices follow shadow-dependent entries in this frozen snapshot (single original shadow944 uses slice0)";
            publisher.enabled = true; publisher.Apply(camera);
            if (publisher.LastPublishedCount != entries.Count) throw new InvalidDataException(publisher.LastPublicationStatus);
            EditorUtility.SetDirty(publisher); return publisher;
        }

        public static void ApplyCapturedCamera(Capture capture, Camera camera, Matrix4x4 sourceToPreview)
        {
            Require(capture); RequireRigid(sourceToPreview, nameof(sourceToPreview));
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            CameraInput data = capture.Data.camera;
            camera.transform.SetPositionAndRotation(sourceToPreview.MultiplyPoint3x4(V3(data.sourceWorldPosition)),
                Quaternion.LookRotation(sourceToPreview.MultiplyVector(V3(data.sourceForward)), sourceToPreview.MultiplyVector(V3(data.sourceUp))));
            camera.orthographic = false; camera.fieldOfView = data.verticalFovDegrees;
            camera.nearClipPlane = data.nearClip; camera.farClipPlane = data.farClip;
            // Camera aspect follows the real viewport. Captured aspect is retained
            // in the contract; changing it here would distort a differently sized UI.
            EditorUtility.SetDirty(camera); EditorUtility.SetDirty(camera.transform);
        }

        public static EndfieldGroundContactOcclusion ConfigureAO(Capture capture, Camera camera, Transform subject,
            MeshRenderer floor, Matrix4x4 verifiedSourceLocalToImportedBone, string basisEvidence,
            Texture2D originalLogShLut, Texture2D originalAbLut, string lutEvidence)
        {
            Require(capture); RequireRigid(verifiedSourceLocalToImportedBone, nameof(verifiedSourceLocalToImportedBone));
            if (camera == null || subject == null || floor == null || originalLogShLut == null || originalAbLut == null
                || string.IsNullOrWhiteSpace(basisEvidence) || string.IsNullOrWhiteSpace(lutEvidence))
                throw new ArgumentException("Require this actor/floor, verified Seraph bone basis and the original AO LUTs with provenance.");
            var result = GetOrAdd<EndfieldGroundContactOcclusion>(camera.gameObject);
            result.subject = subject; result.floor = floor; result.sourceLocalCapsules = capture.CapsuleAsset;
            result.sourceLocalToImportedBone = verifiedSourceLocalToImportedBone;
            result.originalLogShLut = originalLogShLut; result.originalAbLut = originalAbLut;
            result.receiverMaterial64 = capture.FloorReceiverAsset; result.visualEnabled = true; result.enabled = true;
            result.sourceEvidence = capture.Evidence + "; own ten exact HGCapsuleShadowHelper records and ShadowReceiver material64; bone basis: "
                + basisEvidence + "; LUTs: " + lutEvidence + "; original global capsule-helper dynamic culling/intensity policy is retained as evidence, not reconstructed here";
            EditorUtility.SetDirty(result); return result;
        }

        public static EndfieldCameraNativeDepthOfField ConfigureDoF(Capture capture, Camera camera,
            bool allowAlignedResolutionAdapter = false, Transform subjectForFarRangeAdapter = null,
            float subjectSharpPadding = .25f, float farTransitionLength = 11f)
        {
            Require(capture);
            if (camera == null || !Finite(subjectSharpPadding) || subjectSharpPadding < 0 || !Finite(farTransitionLength) || farTransitionLength < .1f)
                throw new ArgumentException("Require a real camera and finite explicit adapter distances.");
            var result = GetOrAdd<EndfieldCameraNativeDepthOfField>(camera.gameObject);
            result.capturedProfile160 = capture.DofAsset; result.allowAlignedResolutionAdapter = allowAlignedResolutionAdapter;
            result.adaptFarRangeToSubject = subjectForFarRangeAdapter != null; result.subject = subjectForFarRangeAdapter;
            result.subjectSharpPadding = subjectSharpPadding; result.farTransitionLength = farTransitionLength;
            result.visualEnabled = true; result.enabled = true;
            result.sourceEvidence = capture.Evidence + "; all eleven native DoF profile160 prefixes agree; temporal reuse remains disabled"
                + (allowAlignedResolutionAdapter ? "; explicit aligned-resolution adapter enabled" : "")
                + (subjectForFarRangeAdapter != null ? "; explicit subject far-range adapter enabled, original focus distances are modified" : "; captured optical/focus values retained");
            EditorUtility.SetDirty(result); return result;
        }

        public static EndfieldCharacterReceiver ConfigureReceiver(Camera camera, Transform subject)
        {
            if (camera == null || subject == null) throw new ArgumentNullException("Assign the current actor and camera.");
            var result = GetOrAdd<EndfieldCharacterReceiver>(camera.gameObject);
            result.subject = subject; result.roleIndex = 0; result.generateReceivers = true; result.enabled = true;
            EditorUtility.SetDirty(result); return result;
        }

        public static EndfieldCharacterOverlay ConfigureOverlay(Capture capture, Camera camera, Transform subject,
            Matrix4x4 sourceToPreview, Texture3D originalIntegratedScattering = null, float opaqueOcclusionTolerance = .002f)
        {
            Require(capture); RequireRigid(sourceToPreview, nameof(sourceToPreview));
            if (camera == null || subject == null || !Finite(opaqueOcclusionTolerance) || opaqueOcclusionTolerance < 0)
                throw new ArgumentException("Assign the real actor/camera and explicit opaque depth tolerance.");
            if (capture.ConstantRow(1, 83).z > 0 && originalIntegratedScattering == null)
                throw new InvalidOperationException("Captured volumetric fog requires its original integrated-scattering texture.");
            var result = GetOrAdd<EndfieldCharacterOverlay>(camera.gameObject);
            result.subject = subject; result.integratedLightScattering = originalIntegratedScattering;
            result.opaqueOcclusionTolerance = opaqueOcclusionTolerance;
            result.sourceDirectionalLightX = capture.ConstantRow(3, 0).x;
            result.SetFogContract(capture.ReadConstantWindow(1), sourceToPreview, capture.Evidence + "; own globals rows71..87; unrotated native directional X for Overlay offset; current geometry/receiver adapter");
            result.visualEnabled = true; result.enabled = true; EditorUtility.SetDirty(result); return result;
        }

        /// <summary>Punctual light identities/followers and 96-byte shadow records are separate contracts.</summary>
        public static EndfieldCharacterShadow ConfigureRoleShadow(Capture capture, Camera camera, Transform subject,
            Matrix4x4 sourceToPreview, EndfieldPunctualPublisher verifiedPunctualPublisher, bool enablePunctualShadows)
        {
            Require(capture); RequireRigid(sourceToPreview, nameof(sourceToPreview));
            if (camera == null || subject == null || verifiedPunctualPublisher == null)
                throw new ArgumentException("The current role-shadow runtime also requires an explicit valid current-camera punctual publisher.");
            var result = GetOrAdd<EndfieldCharacterShadow>(camera.gameObject);
            result.subject = subject; result.punctualPublisher = verifiedPunctualPublisher;
            result.SetCapturedRoleContract(capture.roleShadow, sourceToPreview, capture.Evidence + "; exact character ScreenSpaceShadowResolve PSb3 window; original role0 matrix/bias/tile");
            result.enableRoleShadows = true; result.enablePunctualShadows = enablePunctualShadows;
            result.excludeConfiguredCastersForDiagnostics = false; result.diagnosticExcludedCasters = Array.Empty<Renderer>();
            result.punctualExcludedCasters = Array.Empty<Renderer>(); result.enabled = true;
            // No name-based visor/cloth exclusions, stable light slices or
            // punctual shadow records are borrowed from another actor.
            EditorUtility.SetDirty(result); return result;
        }

        /// <summary>The caller supplies a stable slice only after independently resolving this frame-local light's identity.</summary>
        public static void ConfigureCapturedPunctualShadow(Capture capture, EndfieldCharacterShadow component,
            int capturedNativeBufferIndex, int verifiedStableSlice, string stableLightIdentityEvidence)
        {
            Require(capture);
            if (component == null || string.IsNullOrWhiteSpace(stableLightIdentityEvidence))
                throw new ArgumentException("Require the current-camera component and independent stable light identity mapping.");
            var manifest = JsonUtility.FromJson<PunctualShadowManifest>(File.ReadAllText(PunctualShadowRoot + "/punctual-shadow-contract.json"));
            if (manifest == null || manifest.schema != "endfield-seraph-punctual-shadow-contract-v1" || manifest.characterId != "chr_0011_seraph"
                || manifest.renderContract?.sha256 != capture.ManifestSha256)
                throw new InvalidDataException("Require the matching Seraph punctual-shadow supplement.");
            var source = Unique(manifest.captures, x => x.captureNumber == capture.Number && x.capture == capture.Data.capture && x.@event == capture.Data.@event,
                "punctual-shadow capture");
            var record = Unique(source.records, x => x.nativeBufferIndex == capturedNativeBufferIndex, "captured spot record");
            byte[] raw = CheckedAsset(record.asset, PunctualShadowRoot);
            if (raw.Length != 96 || record.originalShadowIndex < 0 || record.nprKindUInt32 != capture.ConstantWord(3, 6 + capturedNativeBufferIndex * 8 + 3, 3)
                || capture.ConstantRow(3, 6 + capturedNativeBufferIndex * 8).w != 0
                || capture.ConstantRow(3, 6 + capturedNativeBufferIndex * 8 + 3).x != record.originalShadowIndex
                || record.sourceBaseByteOffset != capture.ConstantWord(5, 65, 0)
                || record.byteOffset != checked(record.sourceBaseByteOffset + record.originalShadowIndex * 96))
                throw new InvalidDataException("Spot shadow metadata disagrees with the actual source light and byte-offset equation.");
            if (capture.SourcePoolsVerified)
            {
                CheckProof(manifest.extractor); CheckProof(manifest.exactConsumer); CheckProof(source.sourceT2);
                byte[] buffer = File.ReadAllBytes(source.sourceT2.path);
                if (record.byteOffset < 0 || record.byteOffset > buffer.Length - raw.Length) throw new InvalidDataException("Spot record exceeds its original t2 resource.");
                for (int i = 0; i < raw.Length; i++) if (raw[i] != buffer[record.byteOffset + i])
                    throw new InvalidDataException("Spot shadow record disagrees with its original t2 resource.");
            }
            component.SetCapturedPunctualContract(verifiedStableSlice, raw, capture.Evidence + "; own original t2 shadow record "
                + record.originalShadowIndex + ", frame-local native index " + capturedNativeBufferIndex + "; stable identity: " + stableLightIdentityEvidence);
            EditorUtility.SetDirty(component);
        }

        /// <summary>Updates the dedicated floor-only adapter, retaining its explicit preview filter settings.</summary>
        public static EndfieldStageShadow ConfigureStageShadow(Capture capture, Camera camera, Transform subject,
            MeshRenderer floor, Matrix4x4 sourceToPreview, string previewSettingsEvidence)
        {
            Require(capture); RequireRigid(sourceToPreview, nameof(sourceToPreview));
            if (camera == null || subject == null || floor == null || string.IsNullOrWhiteSpace(previewSettingsEvidence))
                throw new ArgumentException("Require this camera, actor, floor and explicit preview-adapter settings provenance.");
            var result = GetOrAdd<EndfieldStageShadow>(camera.gameObject);
            result.subject = subject; result.floor = floor; result.sourceSun = null;
            result.directionToLightWS = -sourceToPreview.MultiplyVector(capture.ConstantRow(3, 0)).normalized;
            result.sourceEvidence = capture.Evidence + "; captured directional ray with an explicit world map; dedicated floor-only current-geometry shadow adapter, not the original atlas/filter; "
                + previewSettingsEvidence;
            result.RefreshCasters(); result.enabled = true; EditorUtility.SetDirty(result); return result;
        }

        static void ValidateCamera(Capture c)
        {
            CameraInput camera = c.Data.camera;
            if (camera == null || !Finite(camera.verticalFovDegrees) || camera.verticalFovDegrees <= 0 || camera.verticalFovDegrees >= 180
                || !Finite(camera.aspect) || camera.aspect <= 0 || !Finite(camera.nearClip) || !Finite(camera.farClip)
                || camera.nearClip <= 0 || camera.farClip <= camera.nearClip) throw new InvalidDataException("Invalid captured camera.");
            Vector3 position = V3(camera.sourceWorldPosition), origin = V3(camera.sourceDrawOrigin), forward = V3(camera.sourceForward), up = V3(camera.sourceUp);
            if (Vector3.Distance(position, c.ConstantRow(0, 44)) > 1e-5f || Vector3.Distance(origin, c.ConstantRow(2, 3)) > 1e-5f
                || Vector3.Distance(position - origin, V3(camera.sourcePositionRelativeToDrawOrigin)) > 1e-5f
                || Mathf.Abs(forward.sqrMagnitude - 1) > 1e-4f || Mathf.Abs(up.sqrMagnitude - 1) > 1e-4f || Mathf.Abs(Vector3.Dot(forward, up)) > 1e-4f
                || Vector3.Distance(forward, -(Vector3)c.ConstantRow(0, 6)) > 1e-4f || Vector3.Distance(up, c.ConstantRow(0, 5)) > 1e-4f
                || camera.nearClip != c.ConstantRow(1, 3).y || camera.farClip != c.ConstantRow(1, 3).z)
                throw new InvalidDataException("Camera JSON disagrees with the original transform/global windows.");
            Matrix4x4 viewProjection = Matrix4x4.zero, inverseViewRotation = Matrix4x4.zero;
            for (int column = 0; column < 4; column++)
            { viewProjection.SetColumn(column, c.ConstantRow(0, 32 + column)); inverseViewRotation.SetColumn(column, c.ConstantRow(0, 4 + column)); }
            inverseViewRotation.SetColumn(3, new Vector4(0, 0, 0, 1));
            Matrix4x4 projection = viewProjection * inverseViewRotation;
            float fov = 2 * Mathf.Atan(1 / Mathf.Abs(projection.m11)) * Mathf.Rad2Deg;
            if (Mathf.Abs(fov - camera.verticalFovDegrees) > .001f || Mathf.Abs(Mathf.Abs(projection.m11 / projection.m00) - camera.aspect) > .0001f)
                throw new InvalidDataException("Derived captured projection disagrees with the original matrix equations.");
        }

        static void ValidatePunctual(Capture c)
        {
            Punctual punctual = c.Data.punctual;
            if (punctual?.capturedNativeIndices?.Length != 7 || punctual.lights?.Length != 7 || punctual.maskUnionWords?.Length != 8)
                throw new InvalidDataException("Require the seven genuinely binned captured source lights.");
            string binName = "capture" + c.Number + "/global-binning-buffer.bytes";
            byte[] binning = CheckedAsset(Unique(c.Data.assets, x => x.asset == binName, "captured binning buffer"));
            uint tileStart = c.ConstantWord(4, 0, 2), zStart = c.ConstantWord(4, 0, 3);
            Vector4 dimensions = c.ConstantRow(4, 2);
            int tiles = checked((int)dimensions.y * (int)dimensions.z), slices = checked((int)dimensions.w);
            if (tiles <= 0 || slices <= 0 || Math.Max((long)tileStart + tiles * 8L, (long)zStart + slices * 8L) * 4 > binning.LongLength)
                throw new InvalidDataException("Captured binning extents exceed the real resource.");
            var indices = new List<int>();
            for (int group = 0; group < 8; group++)
            {
                uint tileMask = 0, zMask = 0;
                for (int tile = 0; tile < tiles; tile++) tileMask |= BitConverter.ToUInt32(binning, checked((int)(tileStart + tile * 8L + group) * 4));
                for (int slice = 0; slice < slices; slice++) zMask |= BitConverter.ToUInt32(binning, checked((int)(zStart + slice * 8L + group) * 4));
                uint mask = tileMask & zMask;
                if (mask != punctual.maskUnionWords[group]) throw new InvalidDataException("Captured light mask union changed.");
                for (int bit = 0; bit < 32; bit++) if ((mask & (1u << bit)) != 0) indices.Add(group * 32 + bit);
            }
            if (!indices.SequenceEqual(punctual.capturedNativeIndices)) throw new InvalidDataException("Captured light membership changed.");
            for (int i = 0; i < 7; i++)
            {
                var light = punctual.lights[i];
                if (light == null || light.nativeBufferIndex != punctual.capturedNativeIndices[i] || light.records?.Length != 8)
                    throw new InvalidDataException("Punctual record identity mismatch.");
                for (int r = 0; r < 8; r++) for (int component = 0; component < 4; component++)
                    if (light.records[r].uint32?.Length != 4 || light.records[r].uint32[component] != c.ConstantWord(3, 6 + 8 * light.nativeBufferIndex + r, component))
                        throw new InvalidDataException("Packed light bits disagree with their original CB record.");
                if (light.nprKindUInt32 != light.records[3].uint32[3]) throw new InvalidDataException("Packed NPR enum mismatch.");
            }
        }

        static Vector4 Field(Capture capture, string name, int slot, int byteOffset, int columns)
        {
            var field = Unique(capture.Data.namedFields, x => x.name == name, "native named field " + name);
            if (field.slot != slot || field.byteOffset != byteOffset || field.float32?.Length != columns || field.uint32?.Length != columns)
                throw new InvalidDataException("Native field layout changed: " + name);
            var value = Vector4.zero;
            for (int i = 0; i < columns; i++)
            {
                if (BitConverter.ToUInt32(capture.constants[slot], byteOffset + i * 4) != field.uint32[i] || !Finite(field.float32[i]))
                    throw new InvalidDataException("Native field data changed: " + name);
                value[i] = BitConverter.ToSingle(capture.constants[slot], byteOffset + i * 4);
            }
            return value;
        }

        static void ValidateWindow(byte[] raw, Window window, CaptureData data, bool verifyPool, Dictionary<string, byte[]> pools)
        {
            if (window == null || window.status != "extracted" || window.firstConstant < 0 || window.numConstants <= 0
                || window.byteOffset != checked(window.firstConstant * 16) || window.byteLength != checked(window.numConstants * 16)
                || raw.Length != window.byteLength || Sha(raw) != window.windowSha256)
                throw new InvalidDataException("Original D3D11.1 constant window mismatch.");
            if (!verifyPool) return;
            string poolPath = Below(Path.GetDirectoryName(data.log.path), window.pool);
            if (!pools.TryGetValue(poolPath, out byte[] pool)) pools.Add(poolPath, pool = File.ReadAllBytes(poolPath));
            if (window.byteOffset > pool.Length - raw.Length) throw new InvalidDataException("Constant window lies outside its source pool.");
            for (int i = 0; i < raw.Length; i++) if (raw[i] != pool[window.byteOffset + i])
                throw new InvalidDataException("Staged constant data disagrees with the original capture pool.");
        }
        static void ValidatePrefix(byte[] prefix, Window window, CaptureData data, Dictionary<string, byte[]> pools)
        {
            if (window == null || window.status != "extracted" || window.byteLength < prefix.Length || window.firstConstant < 0
                || window.byteOffset != checked(window.firstConstant * 16) || window.byteLength != checked(window.numConstants * 16))
                throw new InvalidDataException("Invalid original prefix window.");
            string path = Below(Path.GetDirectoryName(data.log.path), window.pool);
            if (!pools.TryGetValue(path, out byte[] pool)) pools.Add(path, pool = File.ReadAllBytes(path));
            if (window.byteOffset > pool.Length - window.byteLength) throw new InvalidDataException("Original prefix lies outside source pool.");
            var fullWindow = new byte[window.byteLength]; Buffer.BlockCopy(pool, window.byteOffset, fullWindow, 0, fullWindow.Length);
            if (Sha(fullWindow) != window.windowSha256) throw new InvalidDataException("Original prefix window hash changed.");
            for (int i = 0; i < prefix.Length; i++) if (prefix[i] != fullWindow[i])
                throw new InvalidDataException("Staged prefix disagrees with the original captured window.");
        }
        static byte[] CheckedAsset(AssetRef asset, string root = Root)
        {
            if (asset == null || asset.bytes <= 0) throw new InvalidDataException("Missing staged source asset.");
            byte[] raw = File.ReadAllBytes(Below(Path.GetFullPath(root), asset.asset));
            if (raw.Length != asset.bytes || Sha(raw) != asset.sha256) throw new InvalidDataException("Staged asset integrity mismatch: " + asset.asset);
            return raw;
        }
        static TextAsset CheckedTextAsset(AssetRef asset)
        {
            byte[] expected = CheckedAsset(asset);
            var imported = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/" + asset.asset.Replace('\\', '/'));
            if (imported == null || imported.bytes.Length != expected.Length || Sha(imported.bytes) != asset.sha256)
                throw new InvalidDataException("Refresh/import the exact staged TextAsset: " + asset.asset);
            return imported;
        }
        static void CheckProof(Proof proof)
        {
            if (proof == null || !File.Exists(proof.path)) throw new InvalidDataException("Original proof source is missing.");
            byte[] raw = File.ReadAllBytes(proof.path);
            if (raw.LongLength != proof.bytes || Sha(raw) != proof.sha256) throw new InvalidDataException("Original source changed: " + proof.path);
        }
        static string Below(string root, string relative)
        {
            if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative))
                throw new InvalidDataException("Require a relative evidence asset path.");
            string directory = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string path = Path.GetFullPath(Path.Combine(directory, relative));
            if (!path.StartsWith(directory, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Evidence path escaped its declared root.");
            return path;
        }
        static T Unique<T>(IEnumerable<T> values, Func<T, bool> predicate, string label)
        {
            var matches = (values ?? Enumerable.Empty<T>()).Where(predicate).ToArray();
            if (matches.Length != 1) throw new InvalidDataException("Require exactly one " + label); return matches[0];
        }
        static T GetOrAdd<T>(GameObject target) where T : Component => target.GetComponent<T>() ?? target.AddComponent<T>();
        static string Sha(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static void Require(Capture capture) { if (capture?.Data == null || capture.constants?.Length != 8) throw new ArgumentNullException(nameof(capture)); }
        static Vector4 ReadVector(byte[] raw, int at)
        {
            if (raw == null || at < 0 || at > raw.Length - 16) throw new InvalidDataException("Captured vector lies outside its window.");
            return new Vector4(BitConverter.ToSingle(raw, at), BitConverter.ToSingle(raw, at + 4), BitConverter.ToSingle(raw, at + 8), BitConverter.ToSingle(raw, at + 12));
        }
        static Vector3 V3(float[] value)
        {
            if (value?.Length != 3) throw new InvalidDataException("Require a three-component vector.");
            var result = new Vector3(value[0], value[1], value[2]);
            if (!Finite(result)) throw new InvalidDataException("Nonfinite captured vector."); return result;
        }
        static Vector4 MapDirection(Vector4 value, Matrix4x4 map)
        {
            Vector3 result = map.MultiplyVector(value); return new Vector4(result.x, result.y, result.z, value.w);
        }
        static Vector3 DecodeAxis(Vector2 encoded)
        {
            if (!Finite(encoded.x) || !Finite(encoded.y)) throw new InvalidDataException("Nonfinite captured light axis.");
            float x = encoded.y * .5f + .5f - Mathf.Abs(encoded.x), y = encoded.y - x;
            float magnitude = Mathf.Max(1 - Mathf.Abs(x) - Mathf.Abs(y), .00048828125f);
            return new Vector3(x, y, encoded.x >= 0 ? magnitude : -magnitude).normalized;
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        static void RequireRigid(Matrix4x4 value, string label)
        {
            for (int i = 0; i < 16; i++) if (!Finite(value[i])) throw new ArgumentException("Nonfinite " + label);
            Vector3 x = value.GetColumn(0), y = value.GetColumn(1), z = value.GetColumn(2);
            if (Mathf.Abs(x.sqrMagnitude - 1) > .0001f || Mathf.Abs(y.sqrMagnitude - 1) > .0001f || Mathf.Abs(z.sqrMagnitude - 1) > .0001f
                || Mathf.Abs(Vector3.Dot(x, y)) > .0001f || Mathf.Abs(Vector3.Dot(x, z)) > .0001f || Mathf.Abs(Vector3.Dot(y, z)) > .0001f
                || Mathf.Abs(Vector3.Dot(Vector3.Cross(x, y), z) - 1) > .0001f
                || Mathf.Abs(value.m30) + Mathf.Abs(value.m31) + Mathf.Abs(value.m32) + Mathf.Abs(value.m33 - 1) > .0001f)
                throw new ArgumentException("Require a rigid right-handed " + label);
        }
    }
}
