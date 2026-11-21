using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.WUWA.Viewer;
using UnityEditor;
using UnityEngine;

public static class WuwaNativeMaterialImport
{
    const string Root = "Assets/WuwaPreview";
    const string CapturePath = Root + "/Settings/SuomingNativeCapture.asset";
    const string Preshaders = "D:/WUWA_unpack/work/material-research/preshaders";
    public static readonly string[] Parts = { "Bangs", "Hair", "Face", "Up", "Down", "Cloth", "Eye" };
    [Serializable] class Preshader { public string capturedBuffer; }

    static Vector4[] ReadBuffer(string path, int count)
    {
        var bytes = File.ReadAllBytes(path);
        var result = new Vector4[count];
        if (bytes.Length < count * 16) throw new InvalidDataException("Native CB is truncated: " + path);
        for (int i = 0; i < count; i++)
            result[i] = new Vector4(BitConverter.ToSingle(bytes, i * 16), BitConverter.ToSingle(bytes, i * 16 + 4),
                BitConverter.ToSingle(bytes, i * 16 + 8), BitConverter.ToSingle(bytes, i * 16 + 12));
        return result;
    }

    public static WuwaNativeCapture ImportCapture()
    {
        var capture = AssetDatabase.LoadAssetAtPath<WuwaNativeCapture>(CapturePath);
        if (!capture) { capture = ScriptableObject.CreateInstance<WuwaNativeCapture>(); AssetDatabase.CreateAsset(capture, CapturePath); }
        capture.slots = Parts.Select(part =>
        {
            var record = JsonUtility.FromJson<Preshader>(File.ReadAllText(Preshaders + "/MI_R2T1SuomingMd10011" + part + ".json"));
            var materialPath = record.capturedBuffer;
            var directory = Path.GetDirectoryName(materialPath);
            var draw = Path.GetFileName(materialPath).Substring(0, 6);
            string Buffer(int index) => Directory.GetFiles(directory, draw + "-ps-cb" + index + "=*.buf").Single();
            using var sha = SHA256.Create();
            return new WuwaNativeCapture.Slot {
                part = part, shaderHash = Path.GetFileNameWithoutExtension(materialPath).Split(new[] { "-ps=" }, StringSplitOptions.None).Last(),
                materialSha256 = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(materialPath))).Replace("-", "").ToLowerInvariant(),
                material = ReadBuffer(materialPath, 192), primitive = ReadBuffer(Buffer(2), 64), lighting = ReadBuffer(Buffer(3), 64)
            };
        }).ToArray();
        EditorUtility.SetDirty(capture);
        return capture;
    }

    static Texture2D Texture(string name)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/External/Textures/" + name + ".png");
        if (!texture) throw new InvalidDataException("Missing native material texture: " + name);
        return texture;
    }

    public static Material[] DiagnosticMaterials() => Parts.Select(part =>
        AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/" + part + ".mat")).ToArray();

    public static Material[] ConfigureMaterials(WuwaNativeCapture capture)
    {
        Directory.CreateDirectory(Root + "/Materials/Forward");
        var sources = DiagnosticMaterials();
        var shader = Shader.Find("HoShader/WutheringWaves/URP/Character/ForwardRecovered");
        if (!shader) throw new InvalidDataException("Native recovered shader is missing.");
        return Parts.Select((part, index) =>
        {
            var path = Root + "/Materials/Forward/" + part + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material) { material = new Material(shader) { name = part + " ForwardRecovered" }; AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            foreach (var property in new[] { "_BaseMap", "_TypeMask", "_PackedNormal", "_RegionMap" })
                material.SetTexture(property, sources[index].GetTexture(property));
            material.SetFloat("_MaterialType", index <= 1 ? 0 : index == 2 ? 1 : index <= 5 ? 2 : 3);
            material.SetFloat("_BodyVariant", Mathf.Clamp(index - 3, 0, 2));
            material.SetTexture("_RampTex", Texture("T_R2T1SuomingMd10011_Skin"));
            material.SetTexture("_MatCapTex", Texture("T_MC_premake07_D"));
            if (index <= 1)
            {
                material.SetTexture("_HairRampTex", Texture("T_R2T1SuomingMd10011Hair_HR"));
                material.SetTexture("_HairNoiseTex", Texture(index == 0 ? "T_HairNoise02_M" : "T_HairNoise_M"));
                material.SetTexture("_HairUVTex", Texture("T_R2T1SuomingMd10011" + part + "_HN"));
                material.SetTexture("_VariantMaskTex", Texture("T_R2T1SuomingMd10011" + part + "_HM"));
            }
            if (index == 2) material.SetTexture("_VariantMaskTex", Texture("T_FemaleMFace_SDF"));
            if (index == 6)
            {
                // The native eye draw is double-sided; back-face culling drops
                // nearly the entire eye shell in the captured preview.
                material.SetFloat("_Cull", 0);
                // Resource hashes/pixel comparison are authoritative; MI parameter names cross these two slots.
                material.SetTexture("_EyeSecondLightTex", Texture("T_EyesSecondHeightLight07_EG"));
                material.SetTexture("_EyeHeightLightMap", Texture("T_HDMF03_EM"));
                material.SetTexture("_MainTex", Texture("T_R2T1SuomingMd10011Eye_D"));
                material.SetTexture("_VariantMaskTex", Texture("T_FemaleMFace_SDF"));
            }
            material.SetFloat("_WuwaEnableShadow", 0); material.SetFloat("_WuwaEnableAO", 0);
            material.SetFloat("_WuwaEnableSSR", 0); material.SetFloat("_WuwaEnableExposure", 0);
            material.SetFloat("_RecoveredDebug", 0);
            capture.Apply(material, index);
            EditorUtility.SetDirty(material);
            return material;
        }).ToArray();
    }

    public static void ConfigureViewer(WuwaViewerController viewer)
    {
        var capture = ImportCapture();
        viewer.diagnosticMaterials = DiagnosticMaterials();
        viewer.forwardMaterials = ConfigureMaterials(capture);
        var binder = viewer.skinnedRenderer.GetComponent<WuwaNativeCaptureBinder>();
        if (!binder) binder = viewer.skinnedRenderer.gameObject.AddComponent<WuwaNativeCaptureBinder>();
        binder.capture = capture; binder.targetRenderer = viewer.skinnedRenderer;
        binder.head = viewer.actor.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Bip001Head");
        binder.referenceHeadRotation = binder.head ? binder.head.rotation : Quaternion.identity;
        viewer.skinnedRenderer.sharedMaterials = viewer.forwardMaterials;
        binder.ApplyNow();
    }
}
