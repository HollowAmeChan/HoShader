using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.SkinURP;
using HoShader.SkinURP.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Copy into a disposable host Assets/Editor; no menus or production scanning.
public static class ThreeBandNativeLifecycleChecks
{
    [Serializable] private sealed class Identity
    {
        public string type, name, guid;
        public long localId;
    }
    [Serializable] private sealed class IdentityList { public Identity[] items; }
    [Serializable] private sealed class Result
    {
        public bool passed;
        public string project, unity, materialGuid, curvePixelsSha256;
        public int assertions, threeBandAssetCount, nativeAssetCount;
        public Identity[] nativeIdentities;
    }
    private static int assertions;
    private static void Need(bool value, string message)
    {
        ++assertions;
        if (!value) throw new InvalidOperationException("SKIN_NATIVE_LIFECYCLE: " + message);
    }
    private static Identity[] Identities(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).Where(asset => asset != null).Select(asset =>
        {
            Need(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string guid, out long id), "saved object has persistent identity");
            return new Identity { type = asset.GetType().FullName, name = asset.name, guid = guid, localId = id };
        }).OrderBy(item => item.localId).ToArray();
    }
    private static string Hash(Texture2D texture)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(texture.GetRawTextureData())).Replace("-", "").ToLowerInvariant();
    }
    public static void Run()
    {
        assertions = 0;
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\', '/');
        Need(project.StartsWith("D:/Temp/", StringComparison.OrdinalIgnoreCase), "disposable D:/Temp host only");
        string output = Environment.GetEnvironmentVariable("HO_SKIN_NATIVE_LIFECYCLE_REPORT");
        Need(!string.IsNullOrEmpty(output) && Path.IsPathRooted(output) && !File.Exists(output), "fresh absolute external report path");
        string assetRoot = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/') + "/";
        Need(!Path.GetFullPath(output).Replace('\\', '/').StartsWith(assetRoot, StringComparison.OrdinalIgnoreCase), "report stays outside imported Assets");
        Need(Directory.Exists(Path.GetDirectoryName(output)), "report parent already exists");
        var result = new Result { project = project, unity = Application.unityVersion };
        string leaf = "__SkinNativeLifecycle_" + Guid.NewGuid().ToString("N");
        string folder = "Assets/" + leaf;
        string absoluteFolder = Path.GetFullPath(Path.Combine(project, folder)).Replace('\\', '/');
        Need(absoluteFolder.StartsWith(assetRoot, StringComparison.OrdinalIgnoreCase), "generated folder remains under private Assets");
        Need(!AssetDatabase.IsValidFolder(folder) && !Directory.Exists(absoluteFolder), "new isolated fixture folder");
        Need(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", leaf)), "fixture folder created");
        string path = folder + "/Material.mat";
        Material material = null;
        try
        {
            var shader = Shader.Find("Ho/Skin/URP/Commercial");
            Need(shader != null && !ShaderUtil.ShaderHasError(shader), "Commercial shader imports without errors");
            material = new Material(shader) { name = "Saved ThreeBand Lifecycle" };
            // Import must observe ThreeBand from the material's first saved state.
            material.SetFloat("_ShadowMode", 1);
            material.SetTexture("_ShadowCurveLUT", null);
            material.SetTexture("_SkinResponseLUT", null);
            AssetDatabase.CreateAsset(material, path);
            Need(AssetDatabase.IsMainAsset(material) && material.GetFloat("_ShadowMode") == 1, "material saved in ThreeBand mode");
            string guid = AssetDatabase.AssetPathToGUID(path);
            Need(!string.IsNullOrEmpty(guid), "material has GUID");
            SkinMaterialUtility.ValidateMaterial(material);
            AssetDatabase.SaveAssetIfDirty(material);
            Object[] initial = AssetDatabase.LoadAllAssetsAtPath(path);
            result.threeBandAssetCount = initial.Length;
            Need(initial.Length == 1 && initial[0] == material, "ThreeBand validation creates no extra subassets");
            Need(!initial.OfType<SkinShadowCurve>().Any() && !initial.OfType<Texture2D>().Any(), "no native curve or LUT created");
            Need(SkinLutAssets.FindMaterialCurve(material) == null, "passive curve query stays empty");
            Need(material.GetTexture("_ShadowCurveLUT") == null && material.GetTexture("_SkinResponseLUT") == null, "unused native slots stay null");
            Need(material.GetFloat("_HasShadowCurveLUT") == 0 && material.GetFloat("_HasSkinResponseLUT") == 0, "native presence flags absent");

            material.SetFloat("_ShadowMode", 0);
            SkinMaterialUtility.ValidateMaterial(material);
            AssetDatabase.SaveAssets();
            var owner = SkinLutAssets.FindMaterialCurve(material);
            Need(owner != null && owner.LookupTexture != null, "Native initializes curve and LUT");
            Texture2D texture = owner.LookupTexture;
            Texture palette = material.GetTexture("_SkinResponseLUT");
            Need(palette != null, "Native palette initialized");
            Need(AssetDatabase.GetAssetPath(owner) == path && AssetDatabase.GetAssetPath(texture) == path, "material owns native subassets");
            Need(material.GetTexture("_ShadowCurveLUT") == texture, "native LUT bound");
            Identity[] identities = Identities(path);
            result.nativeAssetCount = identities.Length;
            Need(identities.Length == 3, "Native owns material, curve and LUT");
            Need(identities.All(item => item.guid == guid && item.localId != 0), "native local IDs share original GUID");
            string identitySnapshot = JsonUtility.ToJson(new IdentityList { items = identities });
            string ownerSnapshot = EditorJsonUtility.ToJson(owner);
            string pixels = Hash(texture);

            material.SetFloat("_ShadowMode", 1);
            SkinMaterialUtility.ValidateMaterial(material);
            AssetDatabase.SaveAssets();
            Need(AssetDatabase.AssetPathToGUID(path) == guid, "returning ThreeBand preserves GUID");
            Need(material.GetTexture("_ShadowCurveLUT") == texture && material.GetTexture("_SkinResponseLUT") == palette, "native texture references retained");
            Need(SkinLutAssets.FindMaterialCurve(material) == owner && owner.LookupTexture == texture, "native owner retained");
            Need(EditorJsonUtility.ToJson(owner) == ownerSnapshot && Hash(texture) == pixels, "curve and pixels unchanged");
            Need(JsonUtility.ToJson(new IdentityList { items = Identities(path) }) == identitySnapshot, "all local IDs and counts retained");
            Need(material.GetFloat("_HasShadowCurveLUT") == 1 && material.GetFloat("_HasSkinResponseLUT") == 1, "existing native flags remain readable");
            result.materialGuid = guid;
            result.nativeIdentities = identities;
            result.curvePixelsSha256 = pixels;
        }
        finally
        {
            Need(folder == "Assets/" + leaf && absoluteFolder.StartsWith(assetRoot, StringComparison.OrdinalIgnoreCase), "cleanup remains isolated");
            if (AssetDatabase.IsValidFolder(folder)) Need(AssetDatabase.DeleteAsset(folder), "private fixture folder removed");
            if (material != null && !AssetDatabase.Contains(material)) Object.DestroyImmediate(material);
        }
        result.passed = true;
        result.assertions = assertions;
        File.WriteAllText(output, JsonUtility.ToJson(result, true));
        Debug.Log("SKIN_NATIVE_LIFECYCLE_OK assertions=" + assertions + " report=" + output);
    }
}
