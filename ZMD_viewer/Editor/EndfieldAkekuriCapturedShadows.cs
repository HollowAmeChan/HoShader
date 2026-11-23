using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Installs the captured Akekuri role and two Rim-atlas contracts on live formal geometry.</summary>
    public static class EndfieldAkekuriCapturedShadows
    {
        const string CharacterId = "chr_0019_karin";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string Evidence = "Akekuri capture 2 (031607), role atlas14555788 draws15-23 and punctual atlas971957c7 draws25-32/34-41";
        static readonly string[] RoleCasterNames =
        {
            "M_actor_karin_iris_01", "M_actor_karin_brow_01", "M_actor_karin_body_01",
            "M_actor_karin_cloth_01", "M_actor_karin_face_01", "M_actor_karin_fur_02",
            "M_actor_karin_cloth_02", "M_actor_karin_fur_01", "M_actor_karin_hair_01"
        };

        public static void Configure(EndfieldViewerCharacter entry, string captureDirectory)
        {
            var actor = entry?.root;
            var camera = entry?.controls?.previewCamera;
            if (entry?.definition?.characterId != CharacterId || actor == null || camera == null
                || !actor.scene.IsValid() || actor.scene != camera.gameObject.scene || string.IsNullOrWhiteSpace(captureDirectory))
                throw new ArgumentException("Assign the saved Akekuri actor, its camera and audited capture 2 (031607).");

            var punctual = actor.GetComponent<EndfieldPunctualPublisher>();
            int[] kinds = { 0, 0, 3, 0, 1, 3, 4 };
            if (punctual == null || punctual.lights == null || punctual.lights.Length != kinds.Length
                || punctual.lights.Where((light, index) => light == null || (int)light.nprKind != kinds[index]
                    || light.requiresShadow != (index == 2 || index == 5)
                    || (index == 2 && light.shadowVisibilitySlice != 0)
                    || (index == 5 && light.shadowVisibilitySlice != 1)).Any())
                throw new InvalidDataException("Install Akekuri's exact seven captured source lamps and Rim records944/945 before their shadow contracts.");
            RequireRendererFeatures(camera);

            string pool = Path.Combine(captureDirectory, "deduped", "f599c23e.buf");
            byte[] shadowData = EndfieldCapturedLightingInputs.ReadWindow(pool, 151040, 6400,
                "461c11656e081a4ea24c99c20cb32ebd40966487a1f66c811fcd14e3af81fffe");
            byte[] drawBytes = EndfieldCapturedLightingInputs.ReadWindow(pool, 131328, 64,
                "cffdfbd4cbdebbdf5e4ef91150b9ad06292f84eb3bd7802535714ed30e09514e");
            uint recordBase = EndfieldCapturedLightingInputs.Word(shadowData, 65, 0);
            if (recordBase != 178112)
                throw new InvalidDataException("Akekuri's captured punctual shadow-record base changed.");
            string recordPool = Path.Combine(captureDirectory, "deduped", "73106706.buf");
            byte[] rim944 = EndfieldCapturedLightingInputs.ReadWindow(recordPool, checked((int)recordBase + 944 * 96), 96,
                "67231ddc1838bc94d59bd2768c9200ecd95b04493d2444dba0d9a9be0bdca313");
            byte[] rim945 = EndfieldCapturedLightingInputs.ReadWindow(recordPool, checked((int)recordBase + 945 * 96), 96,
                "0e17e4e4937078db0b9e88b23e53d43539a24451b0be92320df3be5419211944");
            var draw = new Matrix4x4();
            for (int index = 0; index < 16; index++) draw[index] = BitConverter.ToSingle(drawBytes, index * 4);
            Matrix4x4 sourceToPreview = actor.transform.localToWorldMatrix
                * Matrix4x4.Scale(new Vector3(-1, 1, -1)) * draw.inverse;
            if (Vector3.Distance(draw.GetColumn(3), new Vector3(-300, 300, -300)) > .0001f
                || Mathf.Abs(draw.determinant - 1f) > .0001f)
                throw new InvalidDataException("Akekuri requires the captured rigid actor basis, including its four-degree yaw.");

            var renderers = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length != 10 || renderers.Any(renderer => renderer.sharedMesh == null || renderer.sharedMesh.subMeshCount < 1))
                throw new InvalidDataException("Expected the ten saved Akekuri source renderers.");
            var materials = renderers.SelectMany(renderer => renderer.sharedMaterials).Where(material => material != null)
                .Distinct().ToDictionary(material => material.name, StringComparer.Ordinal);
            if (materials.Count != 13 || RoleCasterNames.Any(name => !materials.ContainsKey(name)))
                throw new InvalidDataException("Akekuri's source caster material inventory changed.");
            var candidateNames = renderers.SelectMany(renderer => renderer.sharedMaterials)
                .Where(material => material != null && material.shader != null && material.shader.name == CharacterShader
                    && material.GetFloat("_MaterialType") < 4.5f
                    && material.GetShaderPassEnabled("ShadowCaster") && material.GetShaderPassEnabled("SHADOWCASTER"))
                .Select(material => material.name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
            if (!candidateNames.SequenceEqual(RoleCasterNames.OrderBy(name => name, StringComparer.Ordinal), StringComparer.Ordinal))
                throw new InvalidDataException("Akekuri's enabled source slots must supply exactly the nine captured role casters.");
            var cloth = materials["M_actor_karin_cloth_02"];
            var furShell = materials["M_actor_karin_fur_01"];
            var furBase = materials["M_actor_karin_fur_02"];
            var hairT = materials["M_actor_karin_hairt_01"];
            if (cloth.GetFloat("_AlphaClip") != 1 || cloth.GetFloat("_ForwardAlphaClip") != 0
                || Mathf.Abs(cloth.GetFloat("_Cutoff") - .52f) > .000001f || cloth.GetColor("_BaseColor").a != 1
                || furShell.GetFloat("_Surface") != 1 || !furShell.IsKeywordEnabled("_CHARACTER_FUR")
                || furShell.GetColor("_BaseColor").a != 1 || furBase.IsKeywordEnabled("_CHARACTER_FUR")
                || furBase.GetFloat("_Surface") != 0 || hairT.GetShaderPassEnabled("ShadowCaster"))
                throw new InvalidDataException("Akekuri's cloth cutout, fur base/shell and HairT caster variants differ from the source.");
            foreach (string name in RoleCasterNames)
                if (materials[name].FindPass("EndfieldCharacterAtlasCaster") < 0)
                    throw new InvalidDataException("Missing live source-atlas caster pass for " + name + ".");

            // The source shadow VS does not expand the fur shells. The shared
            // atlas caster deliberately keeps that non-Fur vertex variant.
            cloth.SetFloat("_AtlasCasterCutout", 1);
            furShell.SetFloat("_AtlasCasterDitherAlpha", 1);
            EditorUtility.SetDirty(cloth);
            EditorUtility.SetDirty(furShell);
            var receiver = camera.GetComponent<EndfieldCharacterReceiver>() ?? camera.gameObject.AddComponent<EndfieldCharacterReceiver>();
            receiver.subject = actor.transform;
            receiver.roleIndex = 0;
            receiver.generateReceivers = true;
            receiver.enabled = true;
            var occlusion = camera.GetComponent<EndfieldCharacterShadow>() ?? camera.gameObject.AddComponent<EndfieldCharacterShadow>();
            occlusion.subject = actor.transform;
            occlusion.punctualPublisher = punctual;
            occlusion.SetCapturedRoleContract(shadowData, sourceToPreview,
                Evidence + "; source PSb5 ShadowData, role0 at4096x2048 rect(0,0,.25,.5); nine source material slots.");
            occlusion.SetCapturedPunctualContract(0, rim944,
                Evidence + "; source light2 Rim, native record944 at6144x4096 rect(0,0,1/6,1/4).");
            occlusion.SetCapturedPunctualContract(1, rim945,
                Evidence + "; source light5 Rim, native record945 at6144x4096 rect(0,1/4,1/6,1/2).");
            occlusion.roleExcludedCasters = Array.Empty<Renderer>();
            occlusion.punctualExcludedCasters = Array.Empty<Renderer>();
            occlusion.excludedCasterMaterials = new[] { hairT };
            // The source punctual atlas omits only the shell SLOT. Omitting
            // its whole renderer would incorrectly remove the opaque fur base.
            occlusion.punctualExcludedCasterMaterials = new[] { furShell };
            occlusion.excludeConfiguredCastersForDiagnostics = false;
            occlusion.enableRoleShadows = true;
            occlusion.enablePunctualShadows = true;
            occlusion.enabled = true;
            punctual.disableRimShadowOcclusionForPreview = false;
            punctual.Apply(camera);
            EditorUtility.SetDirty(receiver);
            EditorUtility.SetDirty(occlusion);
            EditorUtility.SetDirty(punctual);
            Debug.Log("ZMD_AKEKURI_SHADOWS_CONFIGURED role=9 caster slots, punctual=8 slots x2, Rim records944/945; native fur stochastic role casting and Cloth02 cutoff=.52.");
        }

        static void RequireRendererFeatures(Camera camera)
        {
            var pipeline = UniversalRenderPipeline.asset;
            var current = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            ScriptableRendererData data = null;
            if (pipeline != null)
                for (int index = 0; index < pipeline.rendererDataList.Length; index++)
                    if (pipeline.rendererDataList[index] != null && ReferenceEquals(pipeline.GetRenderer(index), current))
                    { data = pipeline.rendererDataList[index]; break; }
            if (data == null || !data.rendererFeatures.OfType<EndfieldCharacterReceiverRendererFeature>().Any(feature => feature.isActive)
                || !data.rendererFeatures.OfType<EndfieldCharacterShadowRendererFeature>().Any(feature => feature.isActive))
                throw new InvalidDataException("Akekuri's saved camera renderer requires active Receiver and CharacterShadow features.");
        }
    }
}
