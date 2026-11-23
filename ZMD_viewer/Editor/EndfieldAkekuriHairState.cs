using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMD.Viewer.Editor
{
    internal static class EndfieldAkekuriHairState
    {
        const string ActorMaterials = "Assets/EndfieldLocal/Akekuri/Materials/";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string Hair = "M_actor_karin_hair_01";
        const string HairT = "M_actor_karin_hairt_01";

        internal static bool Apply(Material material)
        {
            if (material == null || (material.name != Hair && material.name != HairT)) return false;

            bool transparent = material.name == HairT;
            if (material.shader == null || material.shader.name != CharacterShader
                || material.GetFloat("_MaterialType") != 3
                || material.GetFloat("_Surface") != (transparent ? 1f : 0f))
                throw new InvalidDataException("Akekuri hair material does not match its source family: " + material.name);

            // The raw Unity custom queues were 2450 and 2985. Keep the latter
            // in the transparent draw range despite the source queue offset.
            material.renderQueue = transparent ? 2985 : 2450;
            material.SetFloat("_RenderStateMode", 1);
            material.SetFloat("_ZWrite", 1);
            material.SetFloat("_ZTest", (float)(transparent ? CompareFunction.Less : CompareFunction.LessEqual));
            // The original opaque material is Equal (3), not LEqual (4).
            // Its selected PreGB holes must survive the ordinary-forward adapter.
            material.SetFloat("_HairNativeDepthEquality", !transparent && material.GetFloat("_NativeIllumination") > .5f ? 1 : 0);
            material.SetShaderPassEnabled("ForwardLit", true);
            material.SetShaderPassEnabled("UniversalForwardOnly", true);
            material.SetShaderPassEnabled("ShadowCaster", !transparent);
            material.SetShaderPassEnabled("DepthOnly", !transparent);
            material.SetShaderPassEnabled("DepthNormalsOnly", !transparent);
            // Keep the ordinary preview outline until the captured HairT
            // outline's own color, lighting and stencil variant is recovered.
            return true;
        }

        [MenuItem("HoShader/Endfield Viewer/Repair Akekuri hair render state")]
        public static void RepairImportedMaterials()
        {
            var hair = Load(Hair);
            var hairT = Load(HairT);
            foreach (var material in new[] { hair, hairT })
            {
                Apply(material);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }
            Debug.Log("ZMD_AKEKURI_HAIR_STATE Hair=2450 HairT=2985; HairT depth-only, normals and shadow caster disabled.");
        }

        static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>(ActorMaterials + name + ".mat")
            ?? throw new InvalidDataException("Akekuri's saved hair material is missing: " + name);
    }
}
