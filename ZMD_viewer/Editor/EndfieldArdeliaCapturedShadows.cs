using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Original Ardelia role casters and the identified actor subset of Spot944. The extra captured instance is not fabricated.</summary>
    public static class EndfieldArdeliaCapturedShadows
    {
        public const string EvidencePrefix = "Ardelia capture2 025956 role13 / Spot944 actor10";
        public const string AuditPath = "TestResults/ArdeliaFurSource/shadow-caster-source-audit.json";
        static readonly string[] RoleNames = {
            "M_actor_ardelia_iris_01", "M_actor_ardelia_brow_01", "M_actor_ardelia_body_01", "M_actor_ardelia_face_01",
            "M_actor_ardelia_cloth_04", "M_actor_ardelia_cloth_01", "M_actor_ardelia_fur_01", "M_actor_ardelia_cloth_05",
            "M_actor_ardelia_fur_02", "M_actor_ardelia_hair_02", "M_actor_ardelia_hair_01", "M_actor_ardelia_cloth_02", "M_actor_ardelia_cloth_03"
        };
        static readonly string[] SpotNames = {
            "M_actor_ardelia_iris_01", "M_actor_ardelia_brow_01", "M_actor_ardelia_body_01", "M_actor_ardelia_face_01",
            "M_actor_ardelia_cloth_04", "M_actor_ardelia_cloth_01", "M_actor_ardelia_fur_01", "M_actor_ardelia_hair_01",
            "M_actor_ardelia_cloth_02", "M_actor_ardelia_cloth_03"
        };
        [Serializable] sealed class Proof { public string path, sha256; public long bytes; }
        [Serializable] sealed class Sources { public Proof meshManifest, rendererMaterialSlots; }
        [Serializable] sealed class Role { public int drawCount; public string[] materialSequence; public bool allIndicesExactlyMatched; }
        [Serializable] sealed class Spot { public int drawCount, identifiedArdeliaDrawCount, nativeRecordIndex; public string[] identifiedMaterialSequence; public int[] unidentifiedEvents; }
        [Serializable] sealed class Audit
        {
            public string schema, status, sourceBuild, capture;
            public bool passed, completeSourceCasterIdentity;
            public Proof log, programLinks, runtimeIndex;
            public Sources sourceInputs;
            public Role role;
            public Spot spot;
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-ardelia-captured-shadow-install-v1", scope, sourceAuditSHA256;
            public int roleActorCasters = 13, spotActorCasters = 10, originalSpotDraws = 11, missingExternalSpotCasters = 1;
            public bool completeCapturedSpotCasterSet, originalDepthPixelsVerified;
            public string[] roleMaterials, spotMaterials, stochasticMaterials, cutoutMaterials;
        }

        public static void Configure(EndfieldViewerCharacter entry, string captureDirectory,
            EndfieldArdeliaCapturedLighting.Configuration lighting)
        {
            if (entry?.definition?.characterId != EndfieldArdeliaCapturedLighting.CharacterId || entry.root == null
                || entry.controls?.previewCamera == null || lighting == null || !lighting.NativeLightDataReady)
                throw new ArgumentException("Install this saved Ardelia actor's captured light inputs first.");
            string auditText = File.ReadAllText(AuditPath);
            var audit = JsonUtility.FromJson<Audit>(auditText);
            Require(audit != null && audit.passed && audit.schema == "endfield-ardelia-shadow-caster-source-audit-v1"
                && audit.sourceBuild == "20261016_66da2b09"
                && Path.GetFullPath(audit.capture).TrimEnd('/', '\\').Equals(Path.GetFullPath(captureDirectory).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase)
                && audit.role?.drawCount == 13 && audit.role.allIndicesExactlyMatched
                && audit.role.materialSequence.SequenceEqual(RoleNames)
                && audit.spot?.drawCount == 11 && audit.spot.identifiedArdeliaDrawCount == 10 && audit.spot.nativeRecordIndex == 944
                && audit.spot.identifiedMaterialSequence.SequenceEqual(SpotNames)
                && audit.spot.unidentifiedEvents.SequenceEqual(new[] { 37 }) && !audit.completeSourceCasterIdentity,
                "Regenerate the exact role13 / actor Spot10 + unidentified external draw37 source audit; never silently substitute an actor LOD.");
            Check(audit.log); Check(audit.programLinks); Check(audit.runtimeIndex);
            Check(audit.sourceInputs.meshManifest); Check(audit.sourceInputs.rendererMaterialSlots);
            var actor = entry.root;
            var camera = entry.controls.previewCamera;
            Require(actor.scene.IsValid() && actor.scene == camera.gameObject.scene, "Use the actor and camera in the sole saved Viewer scene.");
            RequireFeatures(camera);
            var punctual = lighting.Punctual;
            int[] kinds = { 3, 0, 0, 0, 0, 3, 0, 4 };
            Require(punctual != null && punctual == actor.GetComponent<EndfieldPunctualPublisher>() && punctual.lights?.Length == 8
                && !punctual.lights.Where((light, index) => light == null || (int)light.nprKind != kinds[index]
                    || light.requiresShadow != (index == 5) || light.shadowVisibilitySlice != 0).Any(),
                "Ardelia has eight source lights and only index5 consumes Spot944 at stable slice0.");
            var renderers = actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var materials = renderers.SelectMany(renderer => renderer.sharedMaterials).Where(material => material != null).Distinct().ToArray();
            var byName = materials.ToDictionary(material => material.name, StringComparer.Ordinal);
            Require(RoleNames.All(byName.ContainsKey), "The original actor caster material inventory changed.");
            foreach (string name in RoleNames)
            {
                Material material = byName[name];
                Require(material.shader?.name == "HoShader/Endfield/URP/Character"
                    && material.GetShaderPassEnabled("ShadowCaster") && material.GetShaderPassEnabled("SHADOWCASTER")
                    && material.FindPass("EndfieldCharacterAtlasCaster") >= 0,
                    "An identified source caster is not enabled on its actual material: " + name);
                material.SetFloat("_AtlasCasterDitherAlpha", name == "M_actor_ardelia_cloth_05" || name == "M_actor_ardelia_fur_02" ? 1 : 0);
                bool cutout = name == "M_actor_ardelia_hair_02" || name == "M_actor_ardelia_cloth_02" || name == "M_actor_ardelia_cloth_03";
                material.SetFloat("_AtlasCasterCutout", cutout ? 1 : 0);
                if (cutout)
                    Require(Mathf.Abs(material.GetFloat("_Cutoff") - (name == "M_actor_ardelia_hair_02" ? .1f : .5f)) < 1e-6f,
                        "Preserve the captured cutout threshold on " + name);
                Require(material.GetColor("_BaseColor").a == 1, "The captured caster alpha multiplier was one: " + name);
                EditorUtility.SetDirty(material); AssetDatabase.SaveAssetIfDirty(material);
            }
            string recordPool = Path.Combine(captureDirectory, "deduped/7fddf79d.buf");
            byte[] spot = EndfieldCapturedLightingInputs.ReadWindow(recordPool, 270000, 96,
                "2dc2bc00032baaf95dcd219777c6bf93f7e2b3b284a68711bf34eb093f74066b");
            Require(EndfieldCapturedLightingInputs.Word(lighting.SourceShadowData, 65, 0) == 179376, "Original Spot record base changed.");
            var receiver = camera.GetComponent<EndfieldCharacterReceiver>() ?? camera.gameObject.AddComponent<EndfieldCharacterReceiver>();
            receiver.subject = actor.transform; receiver.roleIndex = 0; receiver.generateReceivers = true; receiver.enabled = true;
            var shadows = camera.GetComponent<EndfieldCharacterShadow>() ?? camera.gameObject.AddComponent<EndfieldCharacterShadow>();
            shadows.subject = actor.transform; shadows.punctualPublisher = punctual;
            shadows.SetCapturedRoleContract(lighting.SourceShadowData, lighting.SourceToPreview,
                EvidencePrefix + "; original actor role14-26 exact indices, nonexpanded carrier geometry; original4096x2048 role0 tile(0,0,.25,.5). Current animated source-identified geometry, not captured depth bytes.");
            shadows.SetCapturedPunctualContract(0, spot,
                EvidencePrefix + "; native record944 SHA256 2dc2bc00...; current ten identified actor casters only. Original external instance draw37 at sourceY298 remains unrepresented; full captured atlas is partial.");
            byte[] casterProjection = EndfieldCapturedLightingInputs.ReadWindow(Path.Combine(captureDirectory, "deduped/04752716.buf"),
                258816, 64, "a2042d3691ab356e29ca52096f434440519bbaca00f7a8dc24b29f47a3bc46dd");
            shadows.SetCapturedPunctualCasterProjection(0, casterProjection,
                EvidencePrefix + "; original VS cb2 first four columns, byte258816/64 SHA256 a2042d3691ab356e29ca52096f434440519bbaca00f7a8dc24b29f47a3bc46dd; all eleven captured Spot draws share these bytes. Receiver record remains independent.");
            shadows.roleExcludedCasters = Array.Empty<Renderer>();
            shadows.punctualExcludedCasters = Array.Empty<Renderer>();
            shadows.excludedCasterMaterials = materials.Where(material => !RoleNames.Contains(material.name, StringComparer.Ordinal)).ToArray();
            shadows.punctualExcludedCasterMaterials = materials.Where(material => RoleNames.Contains(material.name, StringComparer.Ordinal)
                && !SpotNames.Contains(material.name, StringComparer.Ordinal)).ToArray();
            shadows.excludeConfiguredCastersForDiagnostics = false;
            shadows.enableRoleShadows = true; shadows.enablePunctualShadows = true; shadows.enabled = true;
            punctual.disableRimShadowOcclusionForPreview = false; punctual.Apply(camera);
            punctual.sourceEvidence += " Ardelia actor13 Role / actor10 Spot944 cast producer installed; original Spot draw37 is a separate unrepresented instance.";
            Dirty(receiver); Dirty(shadows); Dirty(punctual);
            Directory.CreateDirectory("TestResults/ArdeliaFurSource");
            File.WriteAllText("TestResults/ArdeliaFurSource/captured-shadow-install.json", JsonUtility.ToJson(new Report {
                scope = "Current actor role13 and identified Spot10 caster geometry, original projection/bias/tile and alpha variants. One independent original Spot instance remains unidentified and omitted; no complete captured Spot/depth/frame claim.",
                sourceAuditSHA256 = Hash(File.ReadAllBytes(AuditPath)), roleMaterials = RoleNames, spotMaterials = SpotNames,
                stochasticMaterials = new[] { "M_actor_ardelia_cloth_05", "M_actor_ardelia_fur_02" },
                cutoutMaterials = new[] { "M_actor_ardelia_hair_02", "M_actor_ardelia_cloth_02", "M_actor_ardelia_cloth_03" }
            }, true));
            Debug.Log("ZMD_ARDELIA_SHADOWS_CONFIGURED Role13/Spot10 actor casters; source external Spot37 remains unresolved.");
        }

        static void RequireFeatures(Camera camera)
        {
            var pipeline = UniversalRenderPipeline.asset;
            var renderer = camera.GetUniversalAdditionalCameraData().scriptableRenderer;
            ScriptableRendererData data = null;
            if (pipeline != null)
                for (int index = 0; index < pipeline.rendererDataList.Length; index++)
                    if (pipeline.rendererDataList[index] != null && ReferenceEquals(pipeline.GetRenderer(index), renderer))
                    { data = pipeline.rendererDataList[index]; break; }
            Require(data != null && data.rendererFeatures.OfType<EndfieldCharacterReceiverRendererFeature>().Any(feature => feature.isActive)
                && data.rendererFeatures.OfType<EndfieldCharacterShadowRendererFeature>().Any(feature => feature.isActive),
                "The saved actor camera needs active existing Receiver and CharacterShadow features.");
        }
        static void Check(Proof proof)
        {
            Require(proof != null && File.Exists(proof.path), "A source shadow audit input is missing.");
            byte[] raw = File.ReadAllBytes(proof.path);
            Require(raw.LongLength == proof.bytes && Hash(raw).Equals(proof.sha256, StringComparison.OrdinalIgnoreCase), "Source shadow audit proof changed: " + proof.path);
        }
        static string Hash(byte[] data) { using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "").ToLowerInvariant(); }
        static void Dirty(Component component) { EditorUtility.SetDirty(component); PrefabUtility.RecordPrefabInstancePropertyModifications(component); }
        static void Require(bool valid, string reason) { if (!valid) throw new InvalidDataException(reason); }
    }
}
