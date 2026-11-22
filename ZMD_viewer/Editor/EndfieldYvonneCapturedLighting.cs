using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    internal static class EndfieldYvonneCapturedLighting
    {
        const string CaptureEvidence = "Yvonne capture 2 (031414), opaque Hair79 ForwardLit and character shadow resolve67";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string ProfilePath = "Assets/EndfieldLocal/Yvonne/CapturedIllumination.asset";
        const string CubemapPath = "Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset";
        const string PelvisPath = "Root/Bip001/Bip001_Pelvis";
        const string SpinePath = PelvisPath + "/Bip001_Spine/Bip001_Spine1";
        const string HeadPath = SpinePath + "/Bip001_Spine2/Bip001_Neck/Bip001_Head/Head_Local";
        const int RimLightIndex = 3;
        const int RimShadowIndex = 944;
        const int RimVisibilitySlice = 0;
        static readonly int[] PunctualKinds = { 3, 1, 0, 3, 0, 2, 2, 0, 4 };
        static readonly string[] RendererParts =
        {
            "body_01", "brow_01", "cloth_01", "cloth_02", "cloth_03", "cloth_04",
            "eyeshadow_01", "face_01", "hair_01", "hairshadow_01", "iris_01", "vfxpart_01"
        };
        static readonly Matrix4x4 NativeToImported = Matrix4x4.Scale(new Vector3(-1, 1, -1));
        static readonly Vector3 CapturedDrawOrigin = new Vector3(-300, 300, -300);

        internal static Matrix4x4 CreateSourceToPreview(Transform actor)
        {
            if (actor == null) throw new ArgumentNullException(nameof(actor));
            // Opaque Hair79 VS b2 rows 0..3, in Unity column order.
            const float sourceTilt = 1.3315805347247078e-7f;
            Matrix4x4 draw = Matrix4x4.identity;
            draw.SetColumn(1, new Vector4(0, 1, sourceTilt, 0));
            draw.SetColumn(2, new Vector4(0, -sourceTilt, 1, 0));
            draw.SetColumn(3, new Vector4(CapturedDrawOrigin.x, CapturedDrawOrigin.y, CapturedDrawOrigin.z, 1));
            return actor.localToWorldMatrix * NativeToImported * draw.inverse;
        }

        internal static void Configure(GameObject actor, Camera camera, Matrix4x4 sourceToPreview,
            string captureDirectory, bool enableCapturedShadows = false)
        {
            if (actor == null || camera == null || string.IsNullOrWhiteSpace(captureDirectory))
                throw new ArgumentException("Assign Yvonne, her camera, and the capture 2 directory.");
            if (!actor.scene.IsValid() || actor.scene != camera.gameObject.scene || !IsRigid(sourceToPreview)
                || Vector3.Distance(sourceToPreview.MultiplyPoint3x4(CapturedDrawOrigin), actor.transform.position) > .001f)
                throw new InvalidDataException("Yvonne lighting requires actor and camera in the same scene and a rigid map rebasing capture origin (-300,300,-300) to the actor.");

            string pool = Path.Combine(captureDirectory, "deduped", "eb1b06f3.buf");
            byte[] globals = ReadWindow(pool, 66048, 3328, "6e154f9053fde70f0dce017f1db28eea1a62c75206418369ee7a5fabfe88a964");
            byte[] lights = ReadWindow(pool, 21760, 33024, "ccbdd90db1737c100099b298b6fa4b903b564eab9bdbaa34b9563501c8f79231");
            byte[] shadow = ReadWindow(pool, 151040, 6400, "685fd8e1953ad24e2cc82b9578af70a165b029002b275a61d71382a18b524d27");
            byte[] rimShadow = enableCapturedShadows
                ? ReadWindow(Path.Combine(captureDirectory, "deduped", "d136f023.buf"),
                    checked((int)Word(shadow, 65, 0) + RimShadowIndex * 96), 96,
                    "cb6bf8a34f3ecd2999a808bb1a1dad094eab2781df68980af8c20824f219a0f9")
                : null;
            var entries = Enumerable.Range(0, PunctualKinds.Length).Select(index => ReadLight(lights, index)).ToArray();

            Transform head = RequireBone(actor, HeadPath);
            Transform spine = RequireBone(actor, SpinePath);
            Transform pelvis = RequireBone(actor, PelvisPath);
            var meshes = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var rendererNames = new HashSet<string>(meshes.Select(mesh => mesh.name), StringComparer.Ordinal);
            if (meshes.Length != RendererParts.Length || !rendererNames.SetEquals(RendererParts.Select(part => "S_actor_yvonne_" + part + "_lod0")))
                throw new InvalidDataException("Expected the full audited twelve-renderer Yvonne prefab.");
            var materials = meshes.SelectMany(mesh => mesh.sharedMaterials).Where(material => material != null
                && material.shader != null && material.shader.name == CharacterShader
                && material.HasProperty("_NativeIllumination") && material.GetFloat("_MaterialType") < 4.5f
                && !material.name.StartsWith("M_fx_", StringComparison.Ordinal)).Distinct().ToArray();
            if (materials.Length != 10)
                throw new InvalidDataException("All ten Yvonne surface materials, including HairT, must use the formal Character shader.");

            var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(CubemapPath);
            if (cubemap == null || cubemap.width != 128 || cubemap.mipmapCount != 8 || cubemap.format != TextureFormat.BC6H)
                throw new InvalidDataException("The original CharInfo reflection cubemap must be installed: " + CubemapPath);
            var profile = CreateProfile(globals, lights, shadow, sourceToPreview, cubemap);
            var existingProfile = AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>(ProfilePath);
            if (existingProfile == null) AssetDatabase.CreateAsset(profile, ProfilePath);
            else
            {
                EditorUtility.CopySerialized(profile, existingProfile);
                UnityEngine.Object.DestroyImmediate(profile);
                profile = existingProfile;
            }
            EditorUtility.SetDirty(profile);

            foreach (var mesh in meshes)
            {
                if (mesh.name == "S_actor_yvonne_vfxpart_01_lod0") continue;
                Transform sourceRoot = mesh.name == "S_actor_yvonne_cloth_03_lod0" ? spine
                    : mesh.name.StartsWith("S_actor_yvonne_cloth_", StringComparison.Ordinal) || mesh.name == "S_actor_yvonne_body_01_lod0" ? pelvis : head;
                var skin = GetOrAdd<EndfieldSkinReferenceFrame>(mesh.gameObject);
                skin.referenceFrame = sourceRoot;
                skin.nativeToReference = NativeToImported;
                skin.sourceEvidence = "Yvonne uimodel PathID 9040000568069456470, original SMR rootBone PPtr; audited imported-bone basis C=diag(-1,1,-1).";
                skin.evidenceKind = EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified;
                skin.targetRenderers = new Renderer[] { mesh };
                skin.enabled = true;
                skin.Apply();
                EditorUtility.SetDirty(skin);
                if (mesh.name != "S_actor_yvonne_hair_01_lod0") continue;
                var hair = GetOrAdd<EndfieldHairReferenceFrame>(mesh.gameObject);
                hair.referenceFrame = head;
                hair.nativeToReference = NativeToImported;
                hair.sourceEvidence = skin.sourceEvidence + " Hair SMR PathID 8197430152890745430 points to Head_Local PathID -837437758971575722.";
                hair.targetRenderers = skin.targetRenderers;
                hair.enabled = true;
                hair.Apply();
                EditorUtility.SetDirty(hair);
            }

            var illumination = GetOrAdd<EndfieldIlluminationPublisher>(actor);
            illumination.profile = profile;
            illumination.targetRenderers = meshes;
            illumination.verifiedPaletteOrigin = head;
            illumination.verifiedPaletteOriginLocalOffset = Vector3.zero;
            illumination.paletteOriginEvidence = "Yvonne face SMR PathID 5955868793705071190 points to Head_Local Transform PathID -837437758971575722.";
            illumination.permitGeometricProbeAdapter = false;
            illumination.enabled = true;
            illumination.Apply(camera);
            EditorUtility.SetDirty(illumination);

            var punctual = GetOrAdd<EndfieldPunctualPublisher>(actor);
            punctual.lights = entries;
            punctual.targetRenderers = meshes;
            punctual.sourceToWorld = sourceToPreview;
            punctual.orderMode = EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter;
            punctual.verifiedPriorityDistanceSort = false;
            punctual.disableRimShadowOcclusionForPreview = !enableCapturedShadows;
            punctual.sourceEvidence = CaptureEvidence + "; nine actual binned PS b3 lights, frozen source positions and forward vectors.";
            punctual.orderEvidence = CaptureEvidence + "; native buffer indices 0 through 8 in captured order; 944 given slice 0 for this capture only.";
            punctual.enabled = true;
            punctual.Apply(camera);
            if (actor.activeInHierarchy && punctual.LastPublishedCount != entries.Length)
                throw new InvalidDataException(punctual.LastPublicationStatus);
            EditorUtility.SetDirty(punctual);

            if (enableCapturedShadows)
            {
                var receiver = GetOrAdd<EndfieldCharacterReceiver>(camera.gameObject);
                receiver.subject = actor.transform;
                receiver.roleIndex = 0;
                receiver.generateReceivers = true;
                receiver.enabled = true;
                EditorUtility.SetDirty(receiver);
                var occlusion = GetOrAdd<EndfieldCharacterShadow>(camera.gameObject);
                occlusion.SetCapturedRoleContract(shadow, sourceToPreview, CaptureEvidence + "; current Viewer caster geometry.");
                occlusion.SetCapturedPunctualContract(RimVisibilitySlice, rimShadow, CaptureEvidence + "; Hair79 PS t2, index 3, native record 944, current Viewer caster geometry.");
                occlusion.subject = actor.transform;
                occlusion.punctualPublisher = punctual;
                occlusion.enableRoleShadows = true;
                occlusion.enablePunctualShadows = true;
                occlusion.punctualExcludedCasters = Array.Empty<Renderer>();
                occlusion.excludeConfiguredCastersForDiagnostics = false;
                occlusion.enabled = true;
                EditorUtility.SetDirty(occlusion);
            }
            else if (camera.TryGetComponent(out EndfieldCharacterShadow oldOcclusion) && oldOcclusion.punctualPublisher == punctual)
            {
                oldOcclusion.enabled = false;
                EditorUtility.SetDirty(oldOcclusion);
            }

            foreach (var material in materials)
            {
                material.SetFloat("_NativeIllumination", 1);
                EditorUtility.SetDirty(material);
            }
        }

        static EndfieldIlluminationProfile CreateProfile(byte[] globals, byte[] lights, byte[] shadow,
            Matrix4x4 sourceToPreview, Cubemap cubemap)
        {
            var profile = ScriptableObject.CreateInstance<EndfieldIlluminationProfile>();
            profile.name = "Yvonne captured illumination 2";
            profile.characterParams = Enumerable.Range(0, 17).Select(slot => Row(globals, 110 + slot)).ToArray();
            profile.characterParams[6] = MapDirection(profile.characterParams[6], sourceToPreview);
            profile.characterParams[11] = MapDirection(profile.characterParams[11], sourceToPreview);
            profile.evidence = Enumerable.Range(0, 68).Select(index => new EndfieldIlluminationProfile.ChannelEvidence
            {
                channel = "CP" + index / 4 + "." + "xyzw"[index % 4],
                source = CaptureEvidence + "; PS b1 row " + (110 + index / 4),
                status = EndfieldIlluminationProfile.EvidenceStatus.CapturedFrame
            }).ToArray();
            profile.sourceEvidence = CaptureEvidence + "; frozen camera-relative source inputs with explicit source-to-preview world map.";
            profile.nativeDirectionalInputs = true;
            profile.nativeDirectionalDirection = true;
            profile.directionalDirection = MapDirection(Row(lights, 0), sourceToPreview);
            profile.directionalColor = Row(lights, 1);
            profile.directionalCustomData1 = Row(lights, 3);
            profile.directionalCustomData2 = Row(lights, 4);
            profile.exposureWithMiscParams = Row(globals, 27);
            profile.environmentGlobalParams0 = Row(globals, 29);
            profile.nativeSurfaceMipBiasEnabled = true;
            profile.nativeSurfaceMipBias = Row(globals, 26).x;
            profile.nativeSurfaceMipBiasEvidence = CaptureEvidence + "; PS b1 row 26.x.";
            profile.directionalShadowStrength = Row(shadow, 34).x;
            profile.nativeForcedSceneShadow = Row(shadow, 35).w >= .99f;
            profile.forcedSceneShadowVisibility = Row(shadow, 35).z;
            profile.forcedSceneShadowEvidence = CaptureEvidence + "; original forced directional visibility R; role G is independent.";
            profile.sceneInputEvidence = CaptureEvidence + "; PS b1 globals, PS b3 LightData and resolve67 PS b3 ShadowData.";
            profile.characterCubemap = cubemap;
            profile.cubemapEvidence = "Yvonne capture 2 Cloth PS cubemap hash 2e9b2b86 matches the shared CharInfo resource, BC6H 128x128, 6 faces and 8 mips.";
            if (profile.CanPublish(out string reason)) return profile;
            UnityEngine.Object.DestroyImmediate(profile);
            throw new InvalidDataException("Yvonne captured illumination is incomplete: " + reason);
        }

        static EndfieldPunctualPublisher.Entry ReadLight(byte[] lights, int index)
        {
            int row = 6 + index * 8;
            Vector4 color = Row(lights, row), position = Row(lights, row + 1), axis = Row(lights, row + 2);
            Vector4 flags = Row(lights, row + 3), npr = Row(lights, row + 4), tail = Row(lights, row + 7);
            uint kind = Word(lights, row + 3, 3);
            bool spot = color.w == 0, shadowed = index == RimLightIndex;
            if (kind != PunctualKinds[index] || (color.w != 0 && color.w != 1) || position.w <= 0
                || Row(lights, row + 5).w != 0 || tail.w != -1 || tail.y != 0 || flags.z != 1
                || (spot && flags.x != (shadowed ? RimShadowIndex : -1))
                || (!spot && (axis.z > 0 || Word(lights, row + 2, 3) != 0x3fffffff || Word(lights, row + 3, 0) != 0x3fffffff)))
                throw new InvalidDataException("Unsupported Yvonne punctual record at original light index " + index);

            float x = axis.y * .5f + .5f - Mathf.Abs(axis.x), y = axis.y - x;
            float z = Mathf.Max(1 - Mathf.Abs(x) - Mathf.Abs(y), .00048828125f);
            return new EndfieldPunctualPublisher.Entry
            {
                sourceId = "Yvonne2:nativeBufferIndex=" + index,
                kind = spot ? EndfieldPunctualPublisher.Kind.Spot : EndfieldPunctualPublisher.Kind.Point,
                nprKind = (EndfieldPunctualPublisher.NprKind)kind,
                publishedRGB = color,
                range = 1f / position.w,
                falloffExponent = Row(lights, row + 6).w,
                specularMultiplier = tail.z,
                npr = npr,
                characterOnly = true,
                cosineOuter = spot ? axis.z : 0,
                inverseCosineGap = spot ? axis.w : 1,
                permitCapturedInfiniteSpotGap = spot && float.IsPositiveInfinity(axis.w),
                requiresShadow = shadowed,
                shadowVisibilitySlice = RimVisibilitySlice,
                follow = EndfieldPunctualPublisher.FollowMode.Static,
                authoredSourcePosition = position,
                authoredSourceForward = new Vector3(x, y, axis.x >= 0 ? z : -z).normalized
            };
        }

        static T GetOrAdd<T>(GameObject owner) where T : Component => owner.GetComponent<T>() ?? owner.AddComponent<T>();

        static Transform RequireBone(GameObject actor, string path) => actor.transform.Find(path)
            ?? throw new InvalidDataException("Yvonne source rootBone path missing: " + path);

        static Vector4 MapDirection(Vector4 original, Matrix4x4 map)
        {
            Vector3 mapped = map.MultiplyVector(original);
            return new Vector4(mapped.x, mapped.y, mapped.z, original.w);
        }

        static Vector4 Row(byte[] data, int row)
        {
            int offset = row * 16;
            return new Vector4(BitConverter.ToSingle(data, offset), BitConverter.ToSingle(data, offset + 4),
                BitConverter.ToSingle(data, offset + 8), BitConverter.ToSingle(data, offset + 12));
        }

        static uint Word(byte[] data, int row, int component) => BitConverter.ToUInt32(data, row * 16 + component * 4);

        static byte[] ReadWindow(string path, int offset, int byteCount, string expectedSha256)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Missing exact Yvonne capture 2 buffer.", path);
            using var reader = new BinaryReader(File.OpenRead(path));
            if (offset < 0 || offset > reader.BaseStream.Length - byteCount)
                throw new InvalidDataException("Yvonne capture window is outside its buffer: " + path + " at " + offset);
            reader.BaseStream.Position = offset;
            byte[] bytes = reader.ReadBytes(byteCount);
            using var sha = SHA256.Create();
            string digest = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            if (bytes.Length != byteCount || !string.Equals(digest, expectedSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Yvonne capture window SHA-256 mismatch: " + path + " at " + offset);
            return bytes;
        }

        static bool IsRigid(Matrix4x4 map)
        {
            for (int i = 0; i < 16; i++) if (!float.IsFinite(map[i])) return false;
            Vector3 x = map.GetColumn(0), y = map.GetColumn(1), z = map.GetColumn(2);
            return Mathf.Abs(x.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(y.sqrMagnitude - 1) < 1e-4f
                && Mathf.Abs(z.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(Vector3.Dot(x, y)) < 1e-4f
                && Mathf.Abs(Vector3.Dot(x, z)) < 1e-4f && Mathf.Abs(Vector3.Dot(y, z)) < 1e-4f
                && Mathf.Abs(Vector3.Dot(Vector3.Cross(x, y), z) - 1) < 1e-4f
                && Mathf.Abs(map.m30) + Mathf.Abs(map.m31) + Mathf.Abs(map.m32) + Mathf.Abs(map.m33 - 1) < 1e-4f;
        }
    }
}
