using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Creates a capture-sized FurMap mip window from the audited BC7 source blocks.</summary>
    internal static class EndfieldAkekuriFurMipSource
    {
        const string TextureName = "T_actor_karin_fur_01_M";
        const string ResidentAssetName = "T_actor_karin_fur_01_M_Stream32_SourceMip2";
        const string ResidentPath = "SourceTextures/" + ResidentAssetName + ".asset";
        const string ResidentSha256 = "7BE044A124B667CECCDEDD62CEFCD60102CAED180A319005CFABB0A5DFA322D1";
        const string OriginalSha256 = "9EAB6076C307B4F2480715C77BBD600838B52BDE7DFD4D1F1FDD5EF92C822790";
        const int FirstSourceMip = 2;
        const int ResidentMipCount = 6;
        const int ResidentBytes = 1392;

        [Serializable]
        sealed class PayloadDocument
        {
            public string schema, sourceBuild;
            public Payload[] textures;
        }

        [Serializable]
        sealed class Payload
        {
            public string name, status, relativePath, format, sha256;
            public int width, height, mipCount, formatId, bytes;
            public bool sRGB;
            public Mip[] mips;
        }

        [Serializable]
        sealed class Mip
        {
            public int level, width, height, offset, bytes;
            public string sha256;
        }

        [Serializable]
        sealed class ResourceDocument
        {
            public string schema, sourceBuild;
            public Resource[] textures;
        }

        [Serializable]
        sealed class Resource
        {
            public string name;
            public int filterMode, anisoLevel, wrapModeU, wrapModeV, wrapModeW;
            public float mipMapBias;
            public bool sRGB;
        }

        internal static Texture2D LoadOrCreate(string actorRoot, string expectedBuild, Texture2D importedOriginal)
        {
            string originalAssetPath = actorRoot + "/SourceTextures/" + TextureName + ".asset";
            string originalGuid = AssetDatabase.AssetPathToGUID(originalAssetPath);
            if (importedOriginal == null || AssetDatabase.GetAssetPath(importedOriginal) != originalAssetPath
                || importedOriginal.width != 128 || importedOriginal.height != 128 || importedOriginal.mipmapCount != 8
                || importedOriginal.format != TextureFormat.BC7 || GraphicsFormatUtility.IsSRGBFormat(importedOriginal.graphicsFormat))
                throw new InvalidDataException("Akekuri FurMap must retain its full 128x128 linear BC7 source asset.");

            string originalTextureRoot = actorRoot + "/OriginalTextures";
            var document = JsonUtility.FromJson<PayloadDocument>(File.ReadAllText(originalTextureRoot + "/unity_texture_payloads.json"));
            var resources = JsonUtility.FromJson<ResourceDocument>(File.ReadAllText(originalTextureRoot + "/unity_resource_settings.json"));
            if (document?.schema != "endfield-unity-texture-payloads-v1" || document.sourceBuild != expectedBuild
                || resources?.schema != "endfield-unity-resource-settings-v1" || resources.sourceBuild != expectedBuild)
                throw new InvalidDataException("Akekuri FurMap mip derivation requires its matching build-locked payload and resource manifests.");

            Payload payload = document.textures?.SingleOrDefault(texture => texture?.name == TextureName);
            Resource sampler = resources.textures?.SingleOrDefault(texture => texture?.name == TextureName);
            if (payload == null || sampler == null || payload.status != "exported" || payload.width != 128 || payload.height != 128
                || payload.mipCount != 8 || payload.format != "BC7" || payload.formatId != (int)TextureFormat.BC7
                || payload.sRGB || sampler.sRGB || payload.bytes != 21872 || payload.mips?.Length != 8)
                throw new InvalidDataException("The audited Akekuri FurMap is not the expected 128x128 BC7 mip chain.");

            string rawRoot = Path.GetFullPath(Path.Combine(originalTextureRoot, "RawTextures")) + Path.DirectorySeparatorChar;
            string rawPath = Path.GetFullPath(Path.Combine(originalTextureRoot, payload.relativePath));
            if (!rawPath.StartsWith(rawRoot, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Akekuri FurMap payload escaped its local RawTextures directory.");
            byte[] sourceBytes = File.ReadAllBytes(rawPath);
            RequireHash(sourceBytes, OriginalSha256, TextureName + " selected source payload");
            RequireHash(sourceBytes, payload.sha256, TextureName + " manifest payload");
            ValidateMipLayout(payload, sourceBytes);

            int firstOffset = payload.mips[FirstSourceMip].offset;
            int endOffset = payload.mips[FirstSourceMip + ResidentMipCount - 1].offset
                + payload.mips[FirstSourceMip + ResidentMipCount - 1].bytes;
            if (endOffset - firstOffset != ResidentBytes)
                throw new InvalidDataException("The resident FurMap mip slice does not have the expected byte length.");
            byte[] residentBytes = new byte[ResidentBytes];
            Buffer.BlockCopy(sourceBytes, firstOffset, residentBytes, 0, residentBytes.Length);
            RequireHash(residentBytes, ResidentSha256, "Akekuri resident FurMap mip 2-7 slice");

            string residentAssetPath = actorRoot.TrimEnd('/', '\\') + "/" + ResidentPath;
            string earlyAssetPath = actorRoot.TrimEnd('/', '\\') + "/" + ResidentAssetName + ".asset";
            if (AssetDatabase.LoadMainAssetAtPath(residentAssetPath) == null
                && AssetDatabase.LoadAssetAtPath<Texture2D>(earlyAssetPath) != null)
            {
                string moveError = AssetDatabase.MoveAsset(earlyAssetPath, residentAssetPath);
                if (!string.IsNullOrEmpty(moveError)) throw new InvalidDataException(moveError);
            }
            var occupied = AssetDatabase.LoadMainAssetAtPath(residentAssetPath);
            if (occupied != null && !(occupied is Texture2D))
                throw new InvalidDataException("Akekuri resident mip asset path is occupied by another asset type.");
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(residentAssetPath);
            string residentGuid = existing != null ? AssetDatabase.AssetPathToGUID(residentAssetPath) : null;
            if (!Matches(existing, residentBytes, sampler))
            {
                var replacement = new Texture2D(32, 32, (TextureFormat)payload.formatId, ResidentMipCount, !payload.sRGB)
                {
                    name = ResidentAssetName,
                    filterMode = (FilterMode)sampler.filterMode,
                    anisoLevel = sampler.anisoLevel,
                    mipMapBias = sampler.mipMapBias,
                    wrapModeU = (TextureWrapMode)sampler.wrapModeU,
                    wrapModeV = (TextureWrapMode)sampler.wrapModeV,
                    wrapModeW = (TextureWrapMode)sampler.wrapModeW
                };
                try
                {
                    replacement.LoadRawTextureData(residentBytes);
                    replacement.Apply(false, false);
                    if (existing == null)
                    {
                        AssetDatabase.CreateAsset(replacement, residentAssetPath);
                        existing = replacement;
                        replacement = null;
                    }
                    else
                    {
                        EditorUtility.CopySerialized(replacement, existing);
                        EditorUtility.SetDirty(existing);
                        Object.DestroyImmediate(replacement);
                    }
                    AssetDatabase.SaveAssetIfDirty(existing);
                    AssetDatabase.ImportAsset(residentAssetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                    existing = AssetDatabase.LoadAssetAtPath<Texture2D>(residentAssetPath);
                }
                catch
                {
                    if (replacement != null) Object.DestroyImmediate(replacement);
                    throw;
                }
            }
            if (!Matches(existing, residentBytes, sampler))
                throw new InvalidDataException("The saved resident FurMap does not preserve the captured-size BC7 mip slice.");
            if (AssetDatabase.AssetPathToGUID(originalAssetPath) != originalGuid
                || residentGuid != null && AssetDatabase.AssetPathToGUID(residentAssetPath) != residentGuid)
                throw new InvalidDataException("Saving the resident FurMap changed an original or resident texture GUID.");
            return existing;
        }

        static void ValidateMipLayout(Payload payload, byte[] bytes)
        {
            int offset = 0, width = payload.width, height = payload.height;
            for (int level = 0; level < payload.mipCount; level++)
            {
                Mip mip = payload.mips[level];
                if (mip == null || mip.level != level || mip.width != width || mip.height != height
                    || mip.offset != offset || mip.bytes <= 0 || mip.bytes > bytes.Length - offset)
                    throw new InvalidDataException("Akekuri FurMap mip layout is invalid at level " + level);
                using var hash = SHA256.Create();
                string actual = BitConverter.ToString(hash.ComputeHash(bytes, offset, mip.bytes)).Replace("-", string.Empty);
                if (!string.Equals(actual, mip.sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Akekuri FurMap source mip hash differs at level " + level);
                offset += mip.bytes;
                width = Math.Max(1, width / 2);
                height = Math.Max(1, height / 2);
            }
            if (offset != bytes.Length) throw new InvalidDataException("Akekuri FurMap has bytes outside its mip chain.");
        }

        static bool Matches(Texture2D texture, byte[] expected, Resource sampler)
        {
            if (texture == null || !texture.isReadable || texture.name != ResidentAssetName || texture.width != 32
                || texture.height != 32 || texture.mipmapCount != ResidentMipCount || texture.format != TextureFormat.BC7
                || GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat)
                || texture.filterMode != (FilterMode)sampler.filterMode || texture.anisoLevel != sampler.anisoLevel
                || texture.wrapModeU != (TextureWrapMode)sampler.wrapModeU || texture.wrapModeV != (TextureWrapMode)sampler.wrapModeV
                || texture.wrapModeW != (TextureWrapMode)sampler.wrapModeW || !Mathf.Approximately(texture.mipMapBias, sampler.mipMapBias))
                return false;
            byte[] actual = texture.GetRawTextureData<byte>().ToArray();
            using var hash = SHA256.Create();
            string actualHash = BitConverter.ToString(hash.ComputeHash(actual)).Replace("-", string.Empty);
            return actual.Length == expected.Length && string.Equals(actualHash, ResidentSha256, StringComparison.OrdinalIgnoreCase)
                && actual.SequenceEqual(expected);
        }

        static void RequireHash(byte[] bytes, string expected, string description)
        {
            using var hash = SHA256.Create();
            string actual = BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", string.Empty);
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(description + " SHA-256 mismatch.");
        }
    }
}
