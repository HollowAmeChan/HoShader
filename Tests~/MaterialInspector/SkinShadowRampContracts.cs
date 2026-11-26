using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.SkinURP;
using HoShader.SkinURP.Editor;
using LWGUI;
using LWGUI.Runtime.LwguiGradient;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit authoring operations, only in a disposable private host.
public static class SkinShadowRampContracts
{
    private static int assertions;
    [Serializable] private sealed class Result { public int assertions; public string unity, project; }
    public static void Run()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        Need(project.StartsWith(Path.GetFullPath("D:/Temp/"), StringComparison.OrdinalIgnoreCase), "private host only");
        string output = Environment.GetEnvironmentVariable("HO_SKIN_RAMP_OUTPUT");
        Need(!string.IsNullOrEmpty(output) && Path.IsPathRooted(output) && !File.Exists(output), "new external evidence path");
        string folder = "Assets/HoSkinRampContracts-" + System.Guid.NewGuid().ToString("N").Substring(0, 8);
        Need(!AssetDatabase.IsValidFolder(folder), "new fixture folder");
        AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
        string[] palettePaths = SkinLutAssets.PaletteNames.Select((_, i) => SkinLutAssets.PalettePath(i)).ToArray();
        string[] paletteHashes = palettePaths.Select(p => Stamp(p)).ToArray();
        var material = new Material(Shader.Find("HoShader/Skin/URP/Skin"));
        AssetDatabase.CreateAsset(material, folder + "/Base.mat");
        SkinMaterialUtility.ValidateMaterial(material);
        var owner = SkinLutAssets.MaterialCurve(material);
        Need(owner && owner.LookupTexture && !owner.UseCurve, "existing Gradient is initial authority");
        Texture2D texture = owner.LookupTexture;
        long id = LocalId(texture);
        byte[] original = texture.GetRawTextureData<byte>().ToArray();
        Need(ShadowRampStorage.TryGetSource(texture, out var source), "commercial curve provider registered");
        Need(source.Owner == owner && source.Texture == texture && source.Editable, "provider retains resident owner");
        var displayed = source.ReadGradient();
        for (int i = 0; i < texture.width; ++i)
            Near(displayed.redCurve.Evaluate(i / (float)(texture.width - 1)), texture.GetPixel(i, 0).r, .0001f, "old scalar display");
        Need(!owner.UseCurve && original.SequenceEqual(texture.GetRawTextureData<byte>().ToArray()), "reading leaves old bake intact");

        Undo.IncrementCurrentGroup();
        var edited = FourCurves(.2f, .8f);
        ShadowRampStorage.Apply(texture, edited);
        Undo.FlushUndoRecordObjects();
        Need(owner.UseCurve, "explicit edit changes scalar authority");
        Near(texture.GetPixel(texture.width / 2, 0).r, .5f, .002f, "scalar edit bakes RHalf");
        Need(LocalId(texture) == id, "edit preserves local ID");
        Undo.PerformUndo();
        Need(!owner.UseCurve && original.SequenceEqual(texture.GetRawTextureData<byte>().ToArray()), "undo restores old Gradient and derived pixels");

        ShadowRampStorage.Apply(texture, FourCurves(.1f, .6f));
        ShadowRampStorage.Save(texture);
        byte[] saved = texture.GetRawTextureData<byte>().ToArray();
        ShadowRampStorage.Apply(texture, FourCurves(.6f, .9f));
        Need(ShadowRampStorage.IsDirty(texture), "provider session baseline tracks edits");
        ShadowRampStorage.Discard(texture);
        Need(saved.SequenceEqual(texture.GetRawTextureData<byte>().ToArray()), "discard restores saved scalar samples");
        Need(LocalId(texture) == id && !ShadowRampStorage.IsDirty(texture), "discard retains identity and baseline");

        var variant = new Material(material) { parent = material };
        AssetDatabase.CreateAsset(variant, folder + "/Variant.mat");
        SkinMaterialUtility.ValidateMaterial(variant);
        var other = SkinLutAssets.MaterialCurve(variant);
        Need(other && other != owner && other.LookupTexture != texture, "variant has its own owner");
        long otherId = LocalId(other.LookupTexture);
        // A material that points at a foreign authored scalar curve must copy Curve, UseCurve and Gradient.
        var copy = new Material(material);
        AssetDatabase.CreateAsset(copy, folder + "/Copy.mat");
        copy.SetTexture("_ShadowCurveLUT", texture);
        var copied = SkinLutAssets.MaterialCurve(copy);
        Need(copied && copied.UseCurve, "foreign material curve retains scalar authority");
        Need(saved.SequenceEqual(copied.LookupTexture.GetRawTextureData<byte>().ToArray()), "foreign material curve retains exact scalar bake");

        var preset = ShadowRampStorage.Create(folder + "/Preset.asset", FourCurves(.3f, .7f), 1024, ShadowRampSampling.Endpoints);
        Need(source is IShadowRampAssignmentSource, "resident assignment route exists");
        MaterialProperty property = MaterialEditor.GetMaterialProperties(new Object[] { material, variant }).Single(p => p.name == "_ShadowCurveLUT");
        Undo.IncrementCurrentGroup();
        Need(((IShadowRampAssignmentSource)source).Assign(property, preset.LookupTexture), "assignment imports selected curve");
        Undo.FlushUndoRecordObjects();
        foreach (var item in new[] { material, variant })
        {
            var resident = SkinLutAssets.MaterialCurve(item);
            Near(resident.LookupTexture.GetPixel(0, 0).r, .3f, .001f, "multi assignment scalar start");
            Near(resident.LookupTexture.GetPixel(254, 0).r, .7f, .001f, "multi assignment scalar end");
        }
        Need(LocalId(texture) == id && LocalId(other.LookupTexture) == otherId, "multi assignment preserves both local IDs");
        Undo.PerformUndo();
        Need(saved.SequenceEqual(texture.GetRawTextureData<byte>().ToArray()), "multi assignment undo restores first owner");
        Need(LocalId(texture) == id && LocalId(other.LookupTexture) == otherId, "undo preserves both local IDs");
        Need(((IShadowRampAssignmentSource)source).Assign(property, null), "None cannot detach resident scalar resource");
        Need(material.GetTexture("_ShadowCurveLUT") == texture && variant.GetTexture("_ShadowCurveLUT") == other.LookupTexture, "resident bindings remain after None");
        for (int i = 0; i < palettePaths.Length; ++i) Need(Stamp(palettePaths[i]) == paletteHashes[i], "palette PNG and meta unchanged");
        AssetDatabase.SaveAssets();
        File.WriteAllText(output, JsonUtility.ToJson(new Result { assertions = assertions, unity = Application.unityVersion, project = project }, true));
        Debug.Log("HO_SKIN_SHADOW_RAMP_CONTRACTS_OK assertions=" + assertions);
    }
    private static LwguiGradient FourCurves(float start, float end)
    {
        var value = new LwguiGradient();
        for (int i = 0; i < 3; ++i) value.rawCurves[i] = AnimationCurve.Linear(0, start, 1, end);
        value.rawCurves[3] = AnimationCurve.Linear(0, 1, 1, 1);
        return value;
    }
    private static string Stamp(string assetPath)
    {
        string file = Path.GetFullPath(assetPath);
        if (assetPath.StartsWith("Packages/"))
        {
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            file = Path.Combine(info.resolvedPath, assetPath.Substring(("Packages/" + info.name + "/").Length));
        }
        using var hash = SHA256.Create();
        return Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(file))) + ":" + Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(file + ".meta")));
    }
    private static long LocalId(Object item) { AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item, out string _, out long value); return value; }
    private static void Near(float actual, float expected, float tolerance, string message) => Need(Mathf.Abs(actual - expected) <= tolerance, message + " expected=" + expected + " actual=" + actual);
    private static void Need(bool condition, string message) { assertions++; if (!condition) throw new InvalidOperationException(message); }
}
