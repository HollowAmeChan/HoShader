using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    public static class EndfieldAkekuriPassState
    {
        const string ActorRoot = "Assets/EndfieldLocal/Akekuri/";
        const string SettingsPath = ActorRoot + "OriginalTextures/unity_resource_settings.json";
        const string Build = "20261016_66da2b09";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string Cloth02 = "M_actor_karin_cloth_02";

        static readonly string[] Names =
        {
            "M_actor_karin_body_01", "M_actor_karin_brow_01", "M_actor_karin_cloth_01", Cloth02,
            "M_actor_karin_face_01", "M_actor_karin_fur_01", "M_actor_karin_fur_02",
            "M_actor_karin_hair_01", "M_actor_karin_hairt_01", "M_actor_karin_iris_01",
            "M_eyeshadow_common_03", "M_eyewhiteshadow_common_01", "M_hairshadow_common_03"
        };

        [Serializable] sealed class SourceMaterial
        {
            public string name;
            public string[] disabledPasses;
        }

        [Serializable] sealed class SourceSettings
        {
            public string schema, sourceBuild;
            public SourceMaterial[] materials;
        }

        internal static bool Apply(Material material)
        {
            if (material == null || !Names.Contains(material.name, StringComparer.Ordinal)) return false;
            var source = ReadSettings().Single(value => value.name == material.name);
            ValidateMaterial(material);
            Apply(material, source);
            return true;
        }

        static void ValidateMaterial(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != CharacterShader)
                throw new InvalidDataException("Akekuri requires its saved Character material: " + material?.name);
            if (material.name == Cloth02 && (!material.HasProperty("_ForwardAlphaClip")
                || material.GetFloat("_AlphaClip") != 1f))
                throw new InvalidDataException("Akekuri Cloth02 must preserve source alpha testing and expose the Forward-only gate.");
        }

        static void Apply(Material material, SourceMaterial source)
        {
            bool Disabled(string name) => source.disabledPasses.Contains(name, StringComparer.OrdinalIgnoreCase);

            // Add only source-disabled ordinary routes. An installed compositor
            // may already disable other ordinary passes; preserve that binding.
            if (Disabled("ForwardOnly")) Disable("ForwardLit", "UniversalForwardOnly");
            if (Disabled("CharacterOutline")) Disable("CharacterOutline", "SRPDefaultUnlit");
            if (Disabled("DepthOnly")) Disable("DepthOnly", "DepthNormalsOnly");
            if (Disabled("ShadowCaster")) Disable("ShadowCaster");

            // Captured Forward PS 3de34f817ea737cb contains no discard. Its
            // ShadowCaster is a separate alpha-tested program (044b75548e7c9fd7).
            if (material.name == Cloth02) material.SetFloat("_ForwardAlphaClip", 0f);

            void Disable(params string[] passes)
            {
                foreach (string pass in passes) material.SetShaderPassEnabled(pass, false);
            }
        }

        static SourceMaterial[] ReadSettings()
        {
            var source = JsonUtility.FromJson<SourceSettings>(File.ReadAllText(SettingsPath));
            if (source == null || source.schema != "endfield-unity-resource-settings-v1" || source.sourceBuild != Build
                || source.materials == null || source.materials.Length != Names.Length
                || source.materials.Any(material => material == null || material.disabledPasses == null)
                || !source.materials.Select(material => material.name).OrderBy(name => name, StringComparer.Ordinal)
                    .SequenceEqual(Names.OrderBy(name => name, StringComparer.Ordinal), StringComparer.Ordinal))
                throw new InvalidDataException("Akekuri pass settings must contain the exact thirteen source materials from " + Build + ".");
            return source.materials;
        }

        [MenuItem("HoShader/Endfield Viewer/Repair Akekuri ordinary pass state")]
        public static void RepairImportedMaterials()
        {
            var source = ReadSettings();
            var materials = source.Select(value => AssetDatabase.LoadAssetAtPath<Material>(
                ActorRoot + "Materials/" + value.name + ".mat")).ToArray();
            foreach (var material in materials) ValidateMaterial(material);
            for (int index = 0; index < materials.Length; index++)
            {
                Apply(materials[index], source[index]);
                EditorUtility.SetDirty(materials[index]);
                AssetDatabase.SaveAssetIfDirty(materials[index]);
            }
            Debug.Log("ZMD_AKEKURI_PASS_STATE 13 source material pass states applied; Cloth02 Forward alpha clip disabled, source alpha test retained.");
        }
    }
}
