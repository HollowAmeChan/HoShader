using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Installs Ardelia's own frozen captured light inputs. This does not install shadow producers or claim image parity.</summary>
    public static class EndfieldArdeliaCapturedLighting
    {
        public const string CharacterId = "chr_0025_ardelia";
        public const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        public const string ActorRoot = "Assets/EndfieldLocal/Ardelia";
        public const string ProfilePath = ActorRoot + "/CapturedIllumination.asset";
        public const string AuditPath = "TestResults/ArdeliaFurSource/native-lighting-source-audit.json";
        public const string CapturedSourceEvidencePrefix = "Ardelia capture2 025956";
        const string PrefabPath = ActorRoot + "/ArdeliaFormal.prefab";
        const string CubemapPath = "Assets/EndfieldLocal/CharInfoCubemap/T_hdri_reflection_char_01.asset";
        const string CharacterShader = "HoShader/Endfield/URP/Character";
        const string Evidence = "Ardelia capture2 025956 Fur draw110 PS6c2a09200fc882b9; own physical CB windows, eight binned native lights and CharInfo reflection.";
        static readonly Matrix4x4 NativeToImported = Matrix4x4.Scale(new Vector3(-1, 1, -1));
        static readonly string[] SurfaceMaterialNames = {
            "M_actor_ardelia_body_01", "M_actor_ardelia_brow_01", "M_actor_ardelia_face_01", "M_actor_ardelia_iris_01",
            "M_actor_ardelia_cloth_01", "M_actor_ardelia_cloth_02", "M_actor_ardelia_cloth_03", "M_actor_ardelia_cloth_04", "M_actor_ardelia_cloth_05",
            "M_actor_ardelia_fur_01", "M_actor_ardelia_fur_02", "M_actor_ardelia_hair_01", "M_actor_ardelia_hair_02", "M_actor_ardelia_hairt_01"
        };

        /// <summary>Material-refresh retention gate only. The caller must also verify this actor's original surface and source-shader contracts.</summary>
        public static bool HasCapturedMaterial(string materialName)
        {
            if (!SurfaceMaterialNames.Contains(materialName, StringComparer.Ordinal)) return false;
            var profile = AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>(ProfilePath);
            return profile != null && profile.CanPublish(out _) && profile.nativeDirectionalInputs && profile.nativeDirectionalDirection
                && (profile.sourceEvidence ?? string.Empty).StartsWith(CapturedSourceEvidencePrefix, StringComparison.Ordinal);
        }

        public sealed class Configuration
        {
            public Matrix4x4 SourceToPreview { get; internal set; }
            public EndfieldIlluminationProfile Profile { get; internal set; }
            public EndfieldIlluminationPublisher Illumination { get; internal set; }
            public EndfieldPunctualPublisher Punctual { get; internal set; }
            public Renderer[] Renderers { get; internal set; }
            public Material[] Materials { get; internal set; }
            public Renderer[] WithheldFrameRenderers { get; internal set; }
            public byte[] SourceShadowData { get; internal set; }
            public bool NativeLightDataReady { get; internal set; }
            public bool WholeActorReady => false;
            public string Scope { get; internal set; }
        }

        [Serializable] sealed class Proof { public string path, sha256; public long bytes; }
        [Serializable] sealed class Program { public Proof originalDXBC; public string runtimeHash; }
        [Serializable] sealed class Programs { public Program pixel, vertex; }
        [Serializable] sealed class ProgramIdentity { public int nativeEntry, reflectionEntry; public Programs programs; }
        [Serializable] sealed class Identity { public string key, cab, pathId; }
        [Serializable] sealed class Pointer { public int m_FileID; public long m_PathID; }
        [Serializable] sealed class SourceTree { public Pointer m_RootBone, m_GameObject; }
        [Serializable] sealed class Node { public Identity identity, transform; public string path; }
        [Serializable] sealed class NativePrefab { public Node[] nodes; }
        [Serializable] sealed class Frame
        {
            public string rendererPath, rootBonePath;
            public Identity rendererIdentity, rootBoneTransformIdentity;
            public Pointer rootBonePPtr;
            public Proof sourceRendererTree;
            public double maximumConjugationError;
            public bool withinStaticRestTolerance;
        }
        [Serializable] sealed class Frames { public Proof sourcePrefab, savedUnityPrefab; public Frame[] rootBoneBindings; }
        [Serializable] sealed class Audit
        {
            public string schema, status, sourceBuild, capture;
            public bool passed;
            public int @event;
            public Proof extractor;
            public ProgramIdentity programIdentity;
            public Frames sourceFrames;
        }
        [Serializable] sealed class MaterialSource { public string name, shader_name; }
        [Serializable] sealed class MaterialDocument { public MaterialSource[] materials; }
        [Serializable] sealed class RendererSource { public string name, path; public string[] materials; }
        [Serializable] sealed class RendererDocument { public RendererSource[] renderers; }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-ardelia-captured-lighting-install-v1";
            public string scene, evidence, scope, auditSHA256;
            public bool NativeLightDataReady, WholeActorReady;
            public string[] renderers, materials, withheldFrames;
            public int capturedLightCount, capturedShadowDependentLightCount;
        }
        sealed class Inputs
        {
            internal byte[] Globals, Lights, Shadow, Instance;
            internal Audit Audit;
            internal NativePrefab SourcePrefab;
            internal string AuditSha;
        }

        /// <summary>All mapped ordinary source surface renderers, excluding Overlay and the separate CharacterNPR_VFX shader.</summary>
        public static Renderer[] GetSourceSurfaceRenderers(EndfieldViewerCharacter entry)
        {
            RequireActor(entry);
            var materials = ReadMaterials();
            var slots = ReadSlots();
            return entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(renderer =>
            {
                string path = AnimationUtility.CalculateTransformPath(renderer.transform, entry.root.transform);
                var source = slots.Single(value => value.path == path);
                return source.materials.All(name => materials.Any(material => material.name == name && SourceType(material) >= 0));
            }).Cast<Renderer>().ToArray();
        }

        /// <summary>Explicit initial Fur scope; Configure also accepts wider verified surface sets.</summary>
        public static Renderer[] GetFurRenderers(EndfieldViewerCharacter entry)
        {
            RequireActor(entry);
            return new Renderer[] { entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(renderer => renderer.name == "S_actor_ardelia_fur_01_lod0") };
        }

        /// <summary>
        /// Call on the already-loaded unique actor/scene. Renderer and material sets are explicit and complete.
        /// Unverified Cloth frames may be withheld only when the caller opts into the separately proved dormant-reference consumer contract.
        /// </summary>
        public static Configuration Configure(EndfieldViewerCharacter entry, string captureDirectory,
            Renderer[] targetRenderers, Material[] targetMaterials, bool useWhiteRimShadowAdapter = true,
            bool allowDormantClothReferenceFrames = false)
        {
            RequireActor(entry);
            var actor = entry.root;
            var camera = entry.controls.previewCamera;
            Require(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(actor) == PrefabPath,
                "Use the existing connected Ardelia formal actor in the original Viewer scene.");
            Require(targetRenderers != null && targetRenderers.Length > 0 && targetRenderers.All(renderer => renderer != null)
                && targetRenderers.Distinct().Count() == targetRenderers.Length,
                "Supply a nonempty, unique explicit renderer set.");
            Require(targetMaterials != null && targetMaterials.Length > 0 && targetMaterials.All(material => material != null)
                && targetMaterials.Distinct().Count() == targetMaterials.Length,
                "Supply a nonempty, unique explicit material set.");
            Require(targetRenderers.All(renderer => renderer is SkinnedMeshRenderer && renderer.transform.IsChildOf(actor.transform)),
                "Every selected renderer must be a skinned renderer belonging to this actor.");
            var actualMaterials = targetRenderers.SelectMany(renderer => renderer.sharedMaterials).Distinct().ToArray();
            Require(actualMaterials.Length == targetMaterials.Length && actualMaterials.All(targetMaterials.Contains),
                "The explicit material set must exactly cover all slots on the selected renderers.");
            Require(!actor.GetComponentsInChildren<Renderer>(true).Except(targetRenderers)
                .Any(renderer => renderer.sharedMaterials.Any(targetMaterials.Contains)),
                "Include every actor renderer sharing a selected material, so native mode never leaks outside the configured set.");
            Require(!actor.GetComponentsInChildren<EndfieldIlluminationPublisher>(true)
                .Any(writer => writer.gameObject != actor && (writer.targetRenderers ?? Array.Empty<Renderer>()).Any(targetRenderers.Contains)),
                "A child illumination writer already owns a selected renderer.");
            Require(!actor.GetComponentsInChildren<EndfieldPunctualPublisher>(true)
                .Any(writer => writer.gameObject != actor && (writer.targetRenderers ?? Array.Empty<Renderer>()).Any(targetRenderers.Contains)),
                "A child punctual writer already owns a selected renderer.");

            var inputs = Load(captureDirectory);
            RequireRigid(actor.transform.localToWorldMatrix, "current actor root");
            Matrix4x4 draw = Matrix4x4.zero;
            for (int column = 0; column < 4; column++)
                draw.SetColumn(column, ReadVector(inputs.Instance, column * 16));
            RequireRigid(draw, "captured complete actor instance");
            Matrix4x4 sourceToPreview = actor.transform.localToWorldMatrix * NativeToImported * draw.inverse;
            RequireRigid(sourceToPreview, "source-to-preview coordinate map");
            var materials = ReadMaterials();
            var slots = ReadSlots();
            var bindings = targetRenderers.Select(renderer =>
            {
                string path = AnimationUtility.CalculateTransformPath(renderer.transform, actor.transform);
                var source = slots.Single(value => value.path == path);
                Require(source.materials.SequenceEqual(renderer.sharedMaterials.Select(material => material.name)),
                    "Selected material order differs from original renderer slots: " + path);
                var frame = inputs.Audit.sourceFrames.rootBoneBindings.Single(value => value.rendererPath == path);
                var bone = VerifyFrameIdentity(inputs, frame, actor);
                bool verified = frame.withinStaticRestTolerance && frame.maximumConjugationError < 2e-5;
                foreach (var material in renderer.sharedMaterials)
                {
                    var original = materials.Single(value => value.name == material.name);
                    int sourceType = SourceType(original);
                    Require(sourceType >= 0 && material.shader != null && material.shader.name == CharacterShader
                        && Mathf.Abs(material.GetFloat("_MaterialType") - sourceType) < .1f
                        && AssetDatabase.GetAssetPath(material).StartsWith(ActorRoot + "/Materials/", StringComparison.Ordinal),
                        "Selected material does not match its original ordinary surface shader family: " + material.name);
                    if (!verified)
                        Require(allowDormantClothReferenceFrames && sourceType == 1
                            && original.shader_name == "HGRP/CharacterNPR" && ReadVector(inputs.Globals, 118 * 16) == new Vector4(0, 0, 0, 1),
                            "The selected frame has not passed static source TRS comparison; only explicitly proved dormant Cloth reference consumers may proceed: " + path);
                }
                if (!verified)
                {
                    var existing = renderer.GetComponent<EndfieldSkinReferenceFrame>();
                    Require(new[] { "S_actor_ardelia_cloth_01_lod0", "S_actor_ardelia_cloth_05_lod0", "S_actor_ardelia_cloth_06_lod0" }.Contains(renderer.name),
                        "The dormant Cloth exception covers only its three source-audited renderer consumers: " + path);
                    Require(existing == null || (existing.targetRenderers ?? Array.Empty<Renderer>()).All(target => target == renderer),
                        "A shared frame writer cannot be disabled while configuring only one dormant Cloth renderer: " + path);
                }
                return (renderer, frame, bone, verified);
            }).ToArray();
            var face = inputs.Audit.sourceFrames.rootBoneBindings.Single(frame => frame.rendererPath.EndsWith("/S_actor_ardelia_face_01_lod0", StringComparison.Ordinal));
            Require(face.withinStaticRestTolerance && face.maximumConjugationError < 2e-5, "The profile's Face palette origin is not verified.");
            var paletteOrigin = VerifyFrameIdentity(inputs, face, actor);
            var existingIllumination = actor.GetComponent<EndfieldIlluminationPublisher>();
            Require(existingIllumination == null || existingIllumination.profile == null
                || AssetDatabase.GetAssetPath(existingIllumination.profile) == ProfilePath,
                "A different illumination profile is already installed on this actor.");
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(CubemapPath);
            Require(cube != null && cube.width == 128 && cube.mipmapCount == 8 && cube.format == TextureFormat.BC6H,
                "Install the original shared CharInfo BC6H cubemap before captured illumination.");

            var profile = EndfieldCapturedLightingInputs.CreateProfile(inputs.Globals, inputs.Lights, inputs.Shadow,
                sourceToPreview, cube, "Ardelia captured illumination 2", Evidence,
                "Ardelia draw110 PS t21 hash2e9b2b86; original CharInfo BC6H_UF16 128x128/6faces/8mip; source payload SHA256 898FF663C8D447456666612E55697F7AECDE13C03B19B74F9DF5B73735E2C9DF.");
            profile.cameraFollow = false;
            profile.allowURPAdditionalLights = false;
            // The generic constructor mentions another character's resolve67.
            // Ardelia's independently verified character resolve is draw74;
            // its PSb3 window is byte-identical to Fur draw110 PSb5 ShadowData.
            profile.sceneInputEvidence = Evidence
                + " Fur draw110 PSb1 Globals/CP0-16 and PSb3 LightData; PSb5 ShadowData physical138752/6400"
                + " matches character ScreenSpaceShadowResolve draw74 PSb3. Forced scene visibility is 1; Role/Spot producers remain separately qualified.";
            profile.sourceEvidence += " CP11 remains the frozen captured direction; no live follower relationship is inferred.";
            var saved = AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>(ProfilePath);
            if (saved == null) AssetDatabase.CreateAsset(profile, ProfilePath);
            else
            {
                EditorUtility.CopySerialized(profile, saved);
                Object.DestroyImmediate(profile);
                profile = saved;
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);

            foreach (var binding in bindings.Where(value => value.verified))
            {
                string source = Evidence + " Source SMR " + binding.frame.rendererIdentity.key + " rootBone PPtr -> "
                    + binding.frame.rootBoneTransformIdentity.key + "; serialized rest conjugation C=diag(-1,1,-1), error "
                    + binding.frame.maximumConjugationError.ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                    + "; audit SHA256 " + inputs.AuditSha + ". This is a live frame attachment, not a captured-pose calibration.";
                var skin = GetOrAdd<EndfieldSkinReferenceFrame>(binding.renderer.gameObject);
                skin.referenceFrame = binding.bone;
                skin.nativeToReference = NativeToImported;
                skin.evidenceKind = EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified;
                skin.sourceEvidence = source;
                skin.targetRenderers = new[] { binding.renderer };
                skin.enabled = true;
                skin.Apply();
                Dirty(skin);
                if (!binding.renderer.sharedMaterials.Any(material => material.GetFloat("_MaterialType") == 3)) continue;
                var hair = GetOrAdd<EndfieldHairReferenceFrame>(binding.renderer.gameObject);
                hair.referenceFrame = binding.bone;
                hair.nativeToReference = NativeToImported;
                hair.sourceEvidence = source;
                hair.targetRenderers = new[] { binding.renderer };
                hair.enabled = true;
                hair.Apply();
                Dirty(hair);
            }
            foreach (var binding in bindings.Where(value => !value.verified))
            {
                var skin = binding.renderer.GetComponent<EndfieldSkinReferenceFrame>();
                if (skin == null) continue;
                skin.enabled = false;
                skin.Apply();
                Dirty(skin);
            }
            var illumination = GetOrAdd<EndfieldIlluminationPublisher>(actor);
            illumination.profile = profile;
            illumination.targetRenderers = targetRenderers;
            illumination.verifiedPaletteOrigin = paletteOrigin;
            illumination.verifiedPaletteOriginLocalOffset = Vector3.zero;
            illumination.paletteOriginEvidence = Evidence + " Face original rootBone " + face.rootBoneTransformIdentity.key
                + "; source hierarchy path " + face.rootBonePath + "; static rest comparison passed. Audit " + inputs.AuditSha;
            illumination.permitGeometricProbeAdapter = false;
            illumination.enabled = true;
            illumination.Apply(camera);
            Dirty(illumination);

            int[] kinds = { 3, 0, 0, 0, 0, 3, 0, 4 };
            var lightEntries = kinds.Select((kind, index) => EndfieldCapturedLightingInputs.ReadLight(inputs.Lights,
                index, kind, "Ardelia2:nativeBufferIndex=", index == 5 ? 944 : -1, 0)).ToArray();
            var punctual = GetOrAdd<EndfieldPunctualPublisher>(actor);
            punctual.lights = lightEntries;
            punctual.targetRenderers = targetRenderers;
            punctual.sourceToWorld = sourceToPreview;
            punctual.orderMode = EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter;
            punctual.verifiedPriorityDistanceSort = false;
            punctual.disableRimShadowOcclusionForPreview = useWhiteRimShadowAdapter;
            punctual.sourceEvidence = Evidence + " Actual tile/Z mask union=255: indices0-7, NPR kinds3/0/0/0/0/3/0/4; index5 alone references Spot944."
                + (useWhiteRimShadowAdapter ? " Its visibility is explicitly white until the independent shadow producer is installed."
                    : " Shadow-dependent visibility is required from the separately installed current-camera producer.");
            punctual.orderEvidence = "Frozen captured buffer-index order only; no recovered light PPtr, live priority, follower or per-pixel binning is claimed.";
            punctual.enabled = true;
            punctual.Apply(camera);
            Require(!actor.activeInHierarchy || punctual.LastPublishedCount == 8,
                "Captured eight-light publication failed: " + punctual.LastPublicationStatus);
            Dirty(punctual);
            foreach (var material in targetMaterials)
            {
                material.SetFloat("_NativeIllumination", 1);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }
            var withheld = bindings.Where(value => !value.verified).Select(value => value.renderer).ToArray();
            string scope = "Native light input data and selected ordinary surface consumers installed. "
                + "Role/Spot atlas behavior, captured deformation/camera, Overlay, Outline, postprocessing and original-image parity remain independent. "
                + (withheld.Length == 0 ? "Every selected reference frame passed its static audit."
                    : "Unmatched Cloth rest frames are withheld; CP8.rgb=0 is the explicit dormant-reference condition. No bone adjustment was applied.");
            var result = new Configuration { SourceToPreview = sourceToPreview, Profile = profile,
                Illumination = illumination, Punctual = punctual, Renderers = targetRenderers, Materials = targetMaterials,
                WithheldFrameRenderers = withheld, SourceShadowData = (byte[])inputs.Shadow.Clone(), NativeLightDataReady = true, Scope = scope };
            Directory.CreateDirectory("TestResults/ArdeliaFurSource");
            File.WriteAllText("TestResults/ArdeliaFurSource/captured-lighting-install.json", JsonUtility.ToJson(new Report {
                scene = actor.scene.path, evidence = Evidence, scope = scope, auditSHA256 = inputs.AuditSha,
                NativeLightDataReady = true, WholeActorReady = false,
                renderers = targetRenderers.Select(renderer => AnimationUtility.CalculateTransformPath(renderer.transform, actor.transform)).ToArray(),
                materials = targetMaterials.Select(material => material.name).ToArray(),
                withheldFrames = withheld.Select(renderer => renderer.name).ToArray(),
                capturedLightCount = lightEntries.Length, capturedShadowDependentLightCount = 1 }, true));
            return result;
        }

        [MenuItem("HoShader/Endfield Viewer/Install Ardelia captured surface lighting")]
        public static void InstallBatch()
        {
            try
            {
                string capture = Environment.GetEnvironmentVariable("ENDFIELD_ARDELIA_CAPTURE");
                for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                    Require(!UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty, "Save open scene changes before installing captured illumination.");
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                Require(viewer != null, "Saved Viewer controller is missing.");
                int selected = viewer.selectedCharacter;
                var entry = viewer.characters.Single(value => value?.definition?.characterId == CharacterId);
                var renderers = GetSourceSurfaceRenderers(entry);
                var materials = renderers.SelectMany(renderer => renderer.sharedMaterials).Distinct().ToArray();
                Require(renderers.Length == 12 && materials.Length == 14,
                    "Require the twelve ordinary surface renderers and fourteen materials; Overlay and the separate source FX remain excluded.");
                var result = Configure(entry, capture, renderers, materials, useWhiteRimShadowAdapter: true, allowDormantClothReferenceFrames: true);
                Require(viewer.selectedCharacter == selected, "Installation must preserve the original Viewer selection.");
                entry.renderContractEvidence = (entry.renderContractEvidence + " " + Evidence + " " + result.Scope).Trim();
                EditorUtility.SetDirty(viewer);
                EditorSceneManager.MarkSceneDirty(scene);
                Require(EditorSceneManager.SaveScene(scene), "Could not save the original Viewer scene.");
                Debug.Log("ZMD_ARDELIA_CAPTURED_LIGHTING_INSTALLED NativeLightDataReady=true WholeActorReady=false; twelve surface renderers/fourteen materials; three dormant Cloth frames withheld; white Spot944 preview adapter.");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }

        static Inputs Load(string captureDirectory)
        {
            Require(!string.IsNullOrWhiteSpace(captureDirectory) && Directory.Exists(captureDirectory)
                && Path.GetFileName(captureDirectory.TrimEnd('/', '\\')).StartsWith("FrameAnalysis-2026-11-16-025956-", StringComparison.Ordinal),
                "Set ENDFIELD_ARDELIA_CAPTURE to the original Ardelia capture2 025956 directory.");
            var audit = JsonUtility.FromJson<Audit>(File.ReadAllText(AuditPath));
            Require(audit != null && audit.schema == "endfield-ardelia-native-lighting-source-audit-v1" && audit.passed
                && audit.sourceBuild == "20261016_66da2b09" && audit.@event == 110
                && Path.GetFullPath(audit.capture).TrimEnd('/', '\\').Equals(Path.GetFullPath(captureDirectory).TrimEnd('/', '\\'), StringComparison.OrdinalIgnoreCase)
                && audit.programIdentity?.nativeEntry == 769 && audit.programIdentity.reflectionEntry == 198,
                "Regenerate the source lighting audit for this exact actor/capture before publication.");
            Require(EndfieldArdeliaFurInputs.TryLoad(ActorRoot, out _),
                "The original material/texture manifests must retain their separately verified surface-input contract.");
            CheckProof(audit.extractor);
            var pixel = audit.programIdentity.programs.pixel;
            var vertex = audit.programIdentity.programs.vertex;
            Require(pixel.runtimeHash == "6c2a09200fc882b9" && vertex.runtimeHash == "2a196905f2a6b8f5"
                && pixel.originalDXBC.sha256 == "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
                && vertex.originalDXBC.sha256 == "3e9e90c237f9ac952e154d822477cb1d8be7a139a9c7039a03991dbb580d67de", "Original program identity differs.");
            CheckProof(pixel.originalDXBC); CheckProof(vertex.originalDXBC);
            Require(audit.sourceFrames?.rootBoneBindings?.Length == 15, "Require complete original rootBone provenance.");
            CheckProof(audit.sourceFrames.sourcePrefab);
            // The static-rest evidence belongs to these exact prefab bytes,
            // not just an asset path. Re-run the offline source audit after
            // changing the prefab; scene-only components do not change it.
            CheckProof(audit.sourceFrames.savedUnityPrefab);
            Require(Path.GetFullPath(audit.sourceFrames.savedUnityPrefab.path).Equals(Path.GetFullPath(PrefabPath), StringComparison.OrdinalIgnoreCase),
                "The source frame audit belongs to a different Unity prefab.");
            string log = File.ReadAllText(Path.Combine(captureDirectory, "log.txt"));
            Require(Regex.Matches(log, @"(?m)^000110 PSSetShader\([^\r\n]*hash=6c2a09200fc882b9\r?$").Count == 1
                && Regex.Matches(log, @"(?m)^000110 VSSetShader\([^\r\n]*hash=2a196905f2a6b8f5\r?$").Count == 1,
                "Capture draw110 does not select the audited source program.");
            string pool = Path.Combine(captureDirectory, "deduped/04752716.buf");
            var inputs = new Inputs {
                Audit = audit, AuditSha = Hash(File.ReadAllBytes(AuditPath)),
                SourcePrefab = JsonUtility.FromJson<NativePrefab>(File.ReadAllText(audit.sourceFrames.sourcePrefab.path)),
                Globals = EndfieldCapturedLightingInputs.ReadWindow(pool, 66048, 3328, "7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6"),
                Lights = EndfieldCapturedLightingInputs.ReadWindow(pool, 21760, 33024, "9ec065ac8752162829f3596d30172a74b0a72a695fe268ea939bab09f35dd010"),
                Shadow = EndfieldCapturedLightingInputs.ReadWindow(pool, 138752, 6400, "07eda6636fc7474092345f84d35e3a02d15d12717eb99083a31e59778ae31e8a"),
                Instance = EndfieldCapturedLightingInputs.ReadWindow(pool, 147456, 64, "9ba7e5df9105d976df6a0f276de5f7a758478f85b5f8121206691bca88b048c5") };
            byte[] culling = EndfieldCapturedLightingInputs.ReadWindow(pool, 54784, 256, "e21c7a5509e40640319cd78aa3824e0f4ddbfa53087427be34a280c3b777c220");
            byte[] binning = EndfieldCapturedLightingInputs.ReadWindow(Path.Combine(captureDirectory, "deduped/e3913c87.buf"), 0, 213632,
                "d850098becc48a251d0fa4161a30b6614b1d1757e015caed55de06efcedba50a");
            Require(BitConverter.ToUInt32(culling, 0) == 8 && BitConverter.ToUInt32(culling, 8) == 0
                && BitConverter.ToUInt32(culling, 12) == 32000, "The captured eight-light binning header changed.");
            for (int group = 0; group < 8; group++)
            {
                uint tileMask = 0, zMask = 0;
                for (int tile = 0; tile < 4000; tile++) tileMask |= BitConverter.ToUInt32(binning, (tile * 8 + group) * 4);
                for (int z = 0; z < 2048; z++) zMask |= BitConverter.ToUInt32(binning, (32000 + z * 8 + group) * 4);
                Require((tileMask & zMask) == (group == 0 ? 255u : 0), "Captured source-light membership changed.");
            }
            Require(ReadVector(inputs.Globals, 111 * 16).y == 1 && ReadVector(inputs.Globals, 118 * 16) == new Vector4(0, 0, 0, 1),
                "AutoIV or autoRim branches differ from the qualified captured inputs.");
            return inputs;
        }

        static Transform VerifyFrameIdentity(Inputs inputs, Frame frame, GameObject actor)
        {
            Require(frame.rootBonePPtr?.m_FileID == 0 && frame.rendererIdentity != null && frame.rootBoneTransformIdentity != null
                && frame.rootBoneTransformIdentity.key == frame.rendererIdentity.cab + ":" + frame.rootBonePPtr.m_PathID,
                "Original rootBone PPtr identity is incomplete.");
            CheckProof(frame.sourceRendererTree);
            var tree = JsonUtility.FromJson<SourceTree>(File.ReadAllText(frame.sourceRendererTree.path));
            Require(tree?.m_RootBone?.m_FileID == 0 && tree.m_GameObject?.m_FileID == 0
                && tree.m_RootBone.m_PathID == frame.rootBonePPtr.m_PathID, "Original SMR tree/rootBone contract differs.");
            var originalBone = inputs.SourcePrefab.nodes.Single(node => node.transform?.key == frame.rootBoneTransformIdentity.key);
            var originalRenderer = inputs.SourcePrefab.nodes.Single(node => node.identity?.key == frame.rendererIdentity.cab + ":" + tree.m_GameObject.m_PathID);
            Require(originalBone.path == frame.rootBonePath && originalRenderer.path == frame.rendererPath,
                "Original resolved renderer/rootBone hierarchy differs.");
            return actor.transform.Find(frame.rootBonePath)
                ?? throw new InvalidDataException("The exact original rootBone path is missing in the selected actor: " + frame.rootBonePath);
        }

        static MaterialSource[] ReadMaterials() => JsonUtility.FromJson<MaterialDocument>(File.ReadAllText(ActorRoot + "/material_properties.json")).materials;
        static RendererSource[] ReadSlots() => JsonUtility.FromJson<RendererDocument>(File.ReadAllText(ActorRoot + "/renderer-material-slots.json")).renderers;
        static int SourceType(MaterialSource source)
        {
            switch (source.shader_name)
            {
                case "HGRP/CharacterNPR": return 1;
                case "HGRP/CharacterNPR_Hair": return 3;
                case "HGRP/CharacterNPR_Eye": return 4;
                case "HGRP/CharacterNPR_Skin": return source.name.IndexOf("face", StringComparison.OrdinalIgnoreCase) >= 0 ? 2 : 0;
                default: return -1;
            }
        }
        static void RequireActor(EndfieldViewerCharacter entry)
        {
            Require(entry?.definition?.characterId == CharacterId && entry.root != null && entry.controls?.previewCamera != null
                && entry.root.scene.IsValid() && entry.root.scene == entry.controls.previewCamera.gameObject.scene,
                "Assign the saved Ardelia actor and its own camera in the unique Viewer scene.");
        }
        static void CheckProof(Proof proof)
        {
            Require(proof != null && File.Exists(proof.path), "Original source proof is missing.");
            byte[] raw = File.ReadAllBytes(proof.path);
            Require(raw.LongLength == proof.bytes && Hash(raw).Equals(proof.sha256, StringComparison.OrdinalIgnoreCase),
                "Source proof changed; regenerate its offline audit: " + proof.path);
        }
        static string Hash(byte[] bytes) { using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static Vector4 ReadVector(byte[] data, int offset) => new Vector4(BitConverter.ToSingle(data, offset), BitConverter.ToSingle(data, offset + 4),
            BitConverter.ToSingle(data, offset + 8), BitConverter.ToSingle(data, offset + 12));
        static void RequireRigid(Matrix4x4 matrix, string label)
        {
            for (int i = 0; i < 16; i++) Require(float.IsFinite(matrix[i]), "Nonfinite " + label);
            Vector3 x = matrix.GetColumn(0), y = matrix.GetColumn(1), z = matrix.GetColumn(2);
            Require(Mathf.Abs(x.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(y.sqrMagnitude - 1) < 1e-4f && Mathf.Abs(z.sqrMagnitude - 1) < 1e-4f
                && Mathf.Abs(Vector3.Dot(x, y)) < 1e-4f && Mathf.Abs(Vector3.Dot(x, z)) < 1e-4f && Mathf.Abs(Vector3.Dot(y, z)) < 1e-4f
                && Mathf.Abs(Vector3.Dot(Vector3.Cross(x, y), z) - 1) < 1e-4f
                && Mathf.Abs(matrix.m30) + Mathf.Abs(matrix.m31) + Mathf.Abs(matrix.m32) + Mathf.Abs(matrix.m33 - 1) < 1e-4f,
                "Require a rigid " + label);
        }
        static T GetOrAdd<T>(GameObject owner) where T : Component => owner.GetComponent<T>() ?? owner.AddComponent<T>();
        static void Dirty(Component component) { EditorUtility.SetDirty(component); PrefabUtility.RecordPrefabInstancePropertyModifications(component); }
        static void Require(bool valid, string reason) { if (!valid) throw new InvalidDataException(reason); }
    }
}
