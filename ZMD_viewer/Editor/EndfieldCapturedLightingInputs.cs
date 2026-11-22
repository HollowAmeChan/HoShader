using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    internal static class EndfieldCapturedLightingInputs
    {
        internal static EndfieldIlluminationProfile CreateProfile(byte[] globals, byte[] lights, byte[] shadow,
            Matrix4x4 sourceToPreview, Cubemap cubemap, string profileName, string captureEvidence, string cubemapEvidence)
        {
            var profile = ScriptableObject.CreateInstance<EndfieldIlluminationProfile>();
            profile.name = profileName;
            profile.characterParams = Enumerable.Range(0, 17).Select(slot => Row(globals, 110 + slot)).ToArray();
            profile.characterParams[6] = MapDirection(profile.characterParams[6], sourceToPreview);
            profile.characterParams[11] = MapDirection(profile.characterParams[11], sourceToPreview);
            profile.evidence = Enumerable.Range(0, 68).Select(index => new EndfieldIlluminationProfile.ChannelEvidence
            {
                channel = "CP" + index / 4 + "." + "xyzw"[index % 4],
                source = captureEvidence + "; PS b1 row " + (110 + index / 4),
                status = EndfieldIlluminationProfile.EvidenceStatus.CapturedFrame
            }).ToArray();
            profile.sourceEvidence = captureEvidence + "; frozen camera-relative source inputs with explicit source-to-preview world map.";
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
            profile.nativeSurfaceMipBiasEvidence = captureEvidence + "; PS b1 row 26.x.";
            profile.directionalShadowStrength = Row(shadow, 34).x;
            profile.nativeForcedSceneShadow = Row(shadow, 35).w >= .99f;
            profile.forcedSceneShadowVisibility = Row(shadow, 35).z;
            profile.forcedSceneShadowEvidence = captureEvidence + "; original forced directional visibility R; role G is independent.";
            profile.sceneInputEvidence = captureEvidence + "; PS b1 globals, PS b3 LightData and resolve67 PS b3 ShadowData.";
            profile.characterCubemap = cubemap;
            profile.cubemapEvidence = cubemapEvidence;
            if (profile.CanPublish(out string reason)) return profile;
            UnityEngine.Object.DestroyImmediate(profile);
            throw new InvalidDataException(captureEvidence + ": captured illumination is incomplete: " + reason);
        }

        internal static EndfieldPunctualPublisher.Entry ReadLight(byte[] lights, int index, int expectedKind,
            string sourceIdPrefix, int nativeShadowIndex = -1, int visibilitySlice = 0)
        {
            int row = 6 + index * 8;
            Vector4 color = Row(lights, row), position = Row(lights, row + 1), axis = Row(lights, row + 2);
            Vector4 flags = Row(lights, row + 3), npr = Row(lights, row + 4), tail = Row(lights, row + 7);
            uint kind = Word(lights, row + 3, 3);
            bool spot = color.w == 0, shadowed = nativeShadowIndex >= 0;
            if (kind != expectedKind || (color.w != 0 && color.w != 1) || position.w <= 0
                || Row(lights, row + 5).w != 0 || tail.w != -1 || tail.y != 0 || flags.z != 1
                || (spot && flags.x != nativeShadowIndex)
                || (!spot && (!float.IsFinite(axis.z) || Word(lights, row + 2, 3) != 0x3fffffff
                    || Word(lights, row + 3, 0) != 0x3fffffff)))
                throw new InvalidDataException("Unsupported punctual record: " + sourceIdPrefix + index);

            float x = axis.y * .5f + .5f - Mathf.Abs(axis.x), y = axis.y - x;
            float z = Mathf.Max(1 - Mathf.Abs(x) - Mathf.Abs(y), .00048828125f);
            return new EndfieldPunctualPublisher.Entry
            {
                sourceId = sourceIdPrefix + index,
                kind = spot ? EndfieldPunctualPublisher.Kind.Spot : EndfieldPunctualPublisher.Kind.Point,
                nprKind = (EndfieldPunctualPublisher.NprKind)kind,
                publishedRGB = color,
                range = 1f / position.w,
                falloffExponent = Row(lights, row + 6).w,
                specularMultiplier = tail.z,
                npr = npr,
                characterOnly = true,
                tubeLength = spot ? 0 : Mathf.Max(0, axis.z),
                cosineOuter = spot ? axis.z : 0,
                inverseCosineGap = spot ? axis.w : 1,
                permitCapturedInfiniteSpotGap = spot && float.IsPositiveInfinity(axis.w),
                requiresShadow = shadowed,
                shadowVisibilitySlice = visibilitySlice,
                follow = EndfieldPunctualPublisher.FollowMode.Static,
                authoredSourcePosition = position,
                authoredSourceForward = new Vector3(x, y, axis.x >= 0 ? z : -z).normalized
            };
        }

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

        internal static uint Word(byte[] data, int row, int component) => BitConverter.ToUInt32(data, row * 16 + component * 4);

        internal static byte[] ReadWindow(string path, int offset, int byteCount, string expectedSha256)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("Missing exact capture 2 buffer.", path);
            using var reader = new BinaryReader(File.OpenRead(path));
            if (offset < 0 || offset > reader.BaseStream.Length - byteCount)
                throw new InvalidDataException("capture window is outside its buffer: " + path + " at " + offset);
            reader.BaseStream.Position = offset;
            byte[] bytes = reader.ReadBytes(byteCount);
            using var sha = SHA256.Create();
            string digest = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
            if (bytes.Length != byteCount || !string.Equals(digest, expectedSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("capture window SHA-256 mismatch: " + path + " at " + offset);
            return bytes;
        }
    }
}
