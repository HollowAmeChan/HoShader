using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    internal static class EndfieldCharacterTexturePayloads
    {
        [Serializable]
        sealed class Mip
        {
            public int level, width, height, offset, bytes;
            public string sha256;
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
        sealed class PayloadDocument
        {
            public string schema, sourceBuild;
            public int exported, failures;
            public Payload[] textures;
        }

        [Serializable]
        sealed class Sampler
        {
            public string name, sourceFormat;
            public int width, height, sourceMipCount, filterMode, anisoLevel, wrapModeU, wrapModeV, wrapModeW;
            public float mipMapBias;
            public bool sRGB;
        }

        [Serializable]
        sealed class ResourceDocument
        {
            public string schema, sourceBuild;
            public Sampler[] textures;
        }

        internal static IReadOnlyDictionary<string, Texture2D> Import(string actorRoot, string expectedBuildId)
        {
            var result = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
            string sourceRoot = Path.Combine(actorRoot, "OriginalTextures");
            if (!Directory.Exists(sourceRoot)) return result;

            var manifest = JsonUtility.FromJson<PayloadDocument>(File.ReadAllText(
                Path.Combine(sourceRoot, "unity_texture_payloads.json")));
            var resources = JsonUtility.FromJson<ResourceDocument>(File.ReadAllText(
                Path.Combine(sourceRoot, "unity_resource_settings.json")));
            if (string.IsNullOrWhiteSpace(expectedBuildId) || manifest?.schema != "endfield-unity-texture-payloads-v1"
                || resources?.schema != "endfield-unity-resource-settings-v1"
                || manifest.sourceBuild != expectedBuildId || resources.sourceBuild != expectedBuildId
                || manifest.failures != 0 || manifest.textures == null || resources.textures == null
                || manifest.exported == 0 || manifest.exported != manifest.textures.Length)
                throw new InvalidDataException("Texture payload and resource manifests must describe a complete export for " + expectedBuildId + ".");

            var settingsByName = new Dictionary<string, Sampler>(StringComparer.Ordinal);
            foreach (Sampler sampler in resources.textures)
                if (sampler == null || string.IsNullOrEmpty(sampler.name) || !settingsByName.TryAdd(sampler.name, sampler))
                    throw new InvalidDataException("The texture resource manifest contains a missing or duplicate texture name.");

            string targetDirectory = actorRoot.TrimEnd('/', '\\').Replace('\\', '/') + "/SourceTextures";
            string rawDirectory = Path.GetFullPath(Path.Combine(sourceRoot, "RawTextures")) + Path.DirectorySeparatorChar;
            var inputs = new List<(Payload payload, TextureFormat format, Sampler sampler, byte[] bytes)>();
            var sourceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var sha = SHA256.Create();
            foreach (Payload payload in manifest.textures)
            {
                if (payload?.status != "exported" || string.IsNullOrWhiteSpace(payload.name)
                    || payload.name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                    || !sourceNames.Add(payload.name))
                    throw new InvalidDataException("The texture payload manifest contains an unexported, invalid or duplicate texture name.");
                if (!settingsByName.TryGetValue(payload.name, out Sampler sampler)
                    || sampler.width != payload.width || sampler.height != payload.height
                    || sampler.sourceMipCount != payload.mipCount || sampler.sourceFormat != payload.format
                    || sampler.sRGB != payload.sRGB || !Enum.IsDefined(typeof(FilterMode), sampler.filterMode)
                    || !Enum.IsDefined(typeof(TextureWrapMode), sampler.wrapModeU)
                    || !Enum.IsDefined(typeof(TextureWrapMode), sampler.wrapModeV)
                    || !Enum.IsDefined(typeof(TextureWrapMode), sampler.wrapModeW)
                    || !float.IsFinite(sampler.mipMapBias))
                    throw new InvalidDataException("Texture payload and source resource settings differ for " + payload.name + ".");
                if (!Enum.TryParse(payload.format, out TextureFormat format) || format.ToString() != payload.format
                    || (int)format != payload.formatId || !SystemInfo.SupportsTextureFormat(format))
                    throw new NotSupportedException("Original texture format is unavailable: " + payload.name + " (" + payload.format + ").");

                string path = Path.GetFullPath(Path.Combine(sourceRoot, payload.relativePath ?? string.Empty));
                if (!path.StartsWith(rawDirectory, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Raw texture payload path escaped its actor's RawTextures directory.");
                byte[] bytes = File.ReadAllBytes(path);
                ValidateMips(sha, payload, bytes);
                inputs.Add((payload, format, sampler, bytes));
            }

            if (!Directory.Exists(targetDirectory))
            {
                Directory.CreateDirectory(targetDirectory);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }

            foreach (var input in inputs)
            {
                Payload payload = input.payload;
                string assetPath = targetDirectory + "/" + payload.name + ".asset";
                Object existing = AssetDatabase.LoadMainAssetAtPath(assetPath);
                if (existing != null && !(existing is Texture2D))
                    throw new InvalidDataException("The texture asset path is occupied by a different type: " + assetPath);
                var texture = existing as Texture2D;
                if (Matches(sha, texture, payload, input.sampler))
                {
                    result.Add(payload.name, texture);
                    continue;
                }

                string originalGuid = texture != null ? AssetDatabase.AssetPathToGUID(assetPath) : null;
                Texture2D replacement = null;
                try
                {
                    // Keep the compressed GPU blocks and every authored mip. Apply uploads the data without regeneration.
                    replacement = new Texture2D(payload.width, payload.height, input.format, payload.mipCount, !payload.sRGB)
                    {
                        name = payload.name,
                        filterMode = (FilterMode)input.sampler.filterMode,
                        anisoLevel = input.sampler.anisoLevel,
                        mipMapBias = input.sampler.mipMapBias,
                        wrapModeU = (TextureWrapMode)input.sampler.wrapModeU,
                        wrapModeV = (TextureWrapMode)input.sampler.wrapModeV,
                        wrapModeW = (TextureWrapMode)input.sampler.wrapModeW
                    };
                    replacement.LoadRawTextureData(input.bytes);
                    replacement.Apply(false, false);
                    if (!Matches(sha, replacement, payload, input.sampler))
                        throw new InvalidDataException("Unity changed the original texture bytes, format or sampler: " + payload.name);

                    if (texture == null)
                    {
                        AssetDatabase.CreateAsset(replacement, assetPath);
                        texture = replacement;
                        replacement = null;
                    }
                    else
                    {
                        EditorUtility.CopySerialized(replacement, texture);
                        EditorUtility.SetDirty(texture);
                    }
                    AssetDatabase.SaveAssetIfDirty(texture);
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                    texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
                    if ((originalGuid != null && originalGuid != AssetDatabase.AssetPathToGUID(assetPath))
                        || !Matches(sha, texture, payload, input.sampler))
                        throw new InvalidDataException("The saved texture does not preserve its original GUID, bytes, format or sampler: " + assetPath);
                    result.Add(payload.name, texture);
                }
                finally
                {
                    if (replacement != null) Object.DestroyImmediate(replacement);
                }
            }

            return result;
        }

        static void ValidateMips(SHA256 sha, Payload payload, byte[] bytes)
        {
            if (payload.width <= 0 || payload.height <= 0 || payload.mipCount <= 0
                || payload.mips == null || payload.mips.Length != payload.mipCount
                || payload.bytes <= 0 || payload.bytes != bytes.Length
                || !HasHash(sha, bytes, 0, bytes.Length, payload.sha256))
                throw new InvalidDataException("Texture payload has invalid dimensions, mip count, length or SHA-256: " + payload.name);
            int offset = 0;
            int width = payload.width, height = payload.height;
            for (int level = 0; level < payload.mipCount; level++)
            {
                Mip mip = payload.mips[level];
                if (mip == null || mip.level != level || mip.width != width || mip.height != height
                    || mip.offset != offset || mip.bytes <= 0 || mip.bytes > bytes.Length - offset
                    || !HasHash(sha, bytes, offset, mip.bytes, mip.sha256))
                    throw new InvalidDataException("Texture payload has an invalid mip range or hash: " + payload.name + " mip " + level);
                offset += mip.bytes;
                width = Math.Max(1, width / 2);
                height = Math.Max(1, height / 2);
            }
            if (offset != bytes.Length)
                throw new InvalidDataException("Texture payload contains bytes outside its authored mip chain: " + payload.name);
        }

        static bool Matches(SHA256 sha, Texture2D texture, Payload payload, Sampler sampler)
        {
            if (texture == null || !texture.isReadable || texture.name != payload.name
                || texture.width != payload.width || texture.height != payload.height
                || (int)texture.format != payload.formatId || texture.mipmapCount != payload.mipCount
                || GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat) != payload.sRGB
                || (int)texture.filterMode != sampler.filterMode || texture.anisoLevel != sampler.anisoLevel
                || !Mathf.Approximately(texture.mipMapBias, sampler.mipMapBias)
                || (int)texture.wrapModeU != sampler.wrapModeU || (int)texture.wrapModeV != sampler.wrapModeV
                || (int)texture.wrapModeW != sampler.wrapModeW)
                return false;
            var bytes = texture.GetRawTextureData<byte>();
            return bytes.Length == payload.bytes && HasHash(sha, bytes.ToArray(), 0, bytes.Length, payload.sha256);
        }

        static bool HasHash(SHA256 sha, byte[] data, int offset, int bytes, string expected)
        {
            string actual = BitConverter.ToString(sha.ComputeHash(data, offset, bytes)).Replace("-", string.Empty);
            return string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase);
        }
    }
}
