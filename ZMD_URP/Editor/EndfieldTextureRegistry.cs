using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace HoShader.ZMDURP.Editor
{
    /// <summary>The JSON is the shared contract for the inspector and maintained texture table.</summary>
    internal static class EndfieldTextureRegistry
    {
        internal const string PackageRoot = "Packages/com.hoshader.zmd-urp/";
        internal const string RegistryPath = PackageRoot + "Editor/EndfieldTextureRegistry.json";
        [Serializable] internal sealed class Document
        {
            public int schemaVersion;
            public string revision;
            public Slot[] slots;
            public RuntimeInput[] runtimeInputs;
        }
        [Serializable] internal sealed class Slot
        {
            public string id, shader, property, labelZh, labelEn, status, colorSpace, channelsZh, channelsEn;
            public string samplingZh, samplingEn, notesZh, notesEn;
            public int[] families;
            public string[] originalProperties, consumers, evidence;
            public bool scaleOffset;
            public bool AppliesTo(int family) => family < 0 || families == null || families.Contains(family);
            public string Label(bool english) => english ? labelEn : labelZh;
            public string Channels(bool english) => english ? channelsEn : channelsZh;
            public string Sampling(bool english) => english ? samplingEn : samplingZh;
            public string Notes(bool english) => english ? notesEn : notesZh;
        }
        [Serializable] internal sealed class RuntimeInput
        {
            public string id, property, producer, channels, evidence;
        }

        private static Document cached;
        internal static void Invalidate() => cached = null;
        internal static Document Read()
        {
            if (cached != null) return cached;
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(RegistryPath);
            if (asset == null) throw new FileNotFoundException("Endfield texture slot registry is missing.", RegistryPath);
            var loaded = JsonUtility.FromJson<Document>(asset.text);
            if (loaded == null || loaded.schemaVersion != 1 || loaded.slots == null
                || loaded.slots.Select(s => s.shader + "/" + s.property).Distinct().Count() != loaded.slots.Length)
                throw new InvalidDataException("Endfield texture registry has an unsupported schema or duplicate slots.");
            cached = loaded;
            return loaded;
        }

        internal static string InspectImport(Texture texture, Slot slot, bool english)
        {
            if (texture == null) return string.Empty;
            string assetPath = AssetDatabase.GetAssetPath(texture);
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            bool isSrgb = GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat);
            bool wrongSpace = slot.colorSpace == "Linear" && isSrgb || slot.colorSpace == "sRGB" && !isSrgb;
            string result = wrongSpace ? (english ? "Color space differs from slot contract. " : "颜色空间与槽位合同不同。 ") : string.Empty;
            if (importer != null)
            {
                if (importer.textureType == TextureImporterType.NormalMap)
                    result += english ? "NormalMap import swizzles channels; native raw RG/BA requires Default. " : "NormalMap 导入会重排通道；原生 RG/BA 数据需 Default。 ";
                if (importer.alphaIsTransparency)
                    result += english ? "Alpha transparency dilation can alter data channels. " : "透明 Alpha 扩边可能改变数据通道。 ";
                if (importer.crunchedCompression)
                    result += english ? "Crunch import is not an original-payload preservation path. " : "Crunch 导入不属于原始 payload 保真流程。 ";
            }
            return result.Trim();
        }

        internal static void OpenDocument(string filename)
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(RegistryPath);
            if (package != null) EditorUtility.OpenWithDefaultApp(Path.Combine(package.resolvedPath, "Documentation~", filename));
        }
    }

    internal sealed class EndfieldTextureRegistryImportRefresh : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Concat(movedFrom)
                .Any(path => path == EndfieldTextureRegistry.RegistryPath)) EndfieldTextureRegistry.Invalidate();
        }
    }
}
