using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HoShader.ZMDURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Read-only saved-scene integration checks; no render, capture or asset save.</summary>
    public static class EndfieldHairTMaterialChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string MaterialName = "M_actor_endminf_hairt_01";
        const string OpaqueName = "M_actor_endminf_hair_01_ZMD";
        const string SourceRoot = "Assets/EndfieldLocal/Original/";
        const string MaterialPath = "Assets/EndfieldPreview/Materials/M_actor_endminf_hairt_01_ZMD.mat";

        [Serializable] sealed class Check { public string name, detail; public bool passed; }
        [Serializable] sealed class FileProof
        {
            public string path, beforeSha256, afterSha256;
            public long beforeBytes, afterBytes;
            public bool unchanged;
        }
        [Serializable] sealed class FloatState { public string name; public float value; }
        [Serializable] sealed class PassState { public string source, target; public bool exists, enabled; }
        [Serializable] sealed class TagState { public string name, value; }
        [Serializable] sealed class TextureProof
        {
            public string sourceSlot, targetSlot, sourceTexture, targetAsset, expectedNativeAsset;
            public Vector2 sourceScale, sourceOffset, targetScale, targetOffset;
            public bool sameNativeObject, exactScale, exactOffset;
        }
        [Serializable] sealed class State
        {
            public int renderQueue;
            public bool enableInstancing, doubleSidedGI;
            public string[] keywords;
            public List<FloatState> floats = new List<FloatState>();
            public List<PassState> passes = new List<PassState>();
            public List<TagState> tags = new List<TagState>();
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-hairt-saved-material-checks-v1";
            public string startedUtc, completedUtc, scene, error, material, renderer, mesh, rootBone;
            public string sourceMaterialInputs, sourceResourceSettings;
            public string cloneSerializedBeforeSha256, cloneSerializedAfterValidateFalseSha256;
            public bool passed, sourceAssetFilesUnchanged, sceneInitiallyClean, sceneFinallyClean;
            public bool sameRendererMeshBonesForBothSlots, cloneSerializedUnchangedAfterValidateFalse;
            public int materialSlots, subMeshes, vertexCount, indexCount, boneCount, primaryMaterialCount, gpuDraws;
            public int nativeSourceVertexCount = 7900;
            public string[] bones, primaryMaterials;
            public State savedState, afterValidateFalse, afterValidateTrue;
            public List<Check> checks = new List<Check>();
            public List<FileProof> files = new List<FileProof>();
            public List<TextureProof> textures = new List<TextureProof>();
            public string boundary = "Saved-scene source-derived HairT opt-in integration, not captured framebuffer/state equivalence. "
                + "No Unity render request, GPU draw, original-game capture, source asset edit or SaveAssets call is performed by this check. "
                + "Native Hair/HairT fragment arithmetic has separate original-DXBC fixtures; this check does not replace them. "
                + "Runtime target/depth ownership and source pipeline ordering remain open.";
        }

        static readonly string[] StateFloats = {
            "_RenderStateMode", "_MaterialType", "_HairNative", "_Surface", "_AlphaClip", "_Cull", "_ZWrite", "_ZTest",
            "_SrcBlend", "_DstBlend", "_AlphaSrcBlend", "_AlphaDstBlend", "_NativeAlphaPremultiply", "_BackFaceNormalFlip"
        };
        static readonly string[][] NativeTextureSlots = {
            new[] { "_BaseMap", "_BaseMap" }, new[] { "_MetallicGlossMap", "_PackedMap" },
            new[] { "_SplitNormalMap", "_BumpMap" }, new[] { "_DiffRampMap", "_DiffRampMap" },
            new[] { "_SpecRampMap", "_SpecRampMap" }, new[] { "_LineMap", "_HairLineMap" }
        };

        public static void Verify(string output)
        {
            if (string.IsNullOrWhiteSpace(output)) throw new ArgumentException("Supply an independent HairT verification output directory.");
            output = Path.GetFullPath(output);
            Directory.CreateDirectory(output);
            string reportPath = Path.Combine(output, "hairt-material-checks.json");
            if (File.Exists(reportPath)) throw new IOException("Preserve the existing HairT report: " + reportPath);
            var report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), sourceMaterialInputs = SourceRoot + "unity_material_inputs.json",
                sourceResourceSettings = SourceRoot + "unity_resource_settings.json", material = MaterialPath };
            Material clone = null;
            Exception failure = null;
            try
            {
                var scene = SceneManager.GetActiveScene();
                report.scene = scene.path; report.sceneInitiallyClean = !scene.isDirty;
                Require(report, scene.IsValid() && scene.isLoaded && scene.path == ScenePath, "expected saved preview is loaded", scene.path);
                Require(report, report.sceneInitiallyClean, "saved scene initially clean");
                Track(report, ScenePath);
                Track(report, report.sourceMaterialInputs);
                Track(report, report.sourceResourceSettings);
                var inputs = JsonUtility.FromJson<EndfieldOriginalMaterials.MaterialDocument>(File.ReadAllText(report.sourceMaterialInputs));
                var resources = JsonUtility.FromJson<EndfieldOriginalMaterials.ResourceDocument>(File.ReadAllText(report.sourceResourceSettings));
                var source = inputs.materials.Single(value => value.name == MaterialName);
                var settings = resources.materials.Single(value => value.name == MaterialName);
                var renderers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SkinnedMeshRenderer>(true)).ToArray();
                var hair = renderers.Single(renderer => renderer.name == "S_actor_endminf_hair_01_lod0");
                report.renderer = Hierarchy(hair.transform);
                var slots = hair.sharedMaterials;
                report.materialSlots = slots.Length;
                Require(report, slots.Length == 2 && slots.All(material => material != null), "hair renderer restores two non-null material slots");
                var opaque = slots[0]; var transparent = slots[1];
                Require(report, opaque.name == OpaqueName && transparent.name == MaterialName + "_ZMD" && opaque != transparent,
                    "slot0 opaque Hair and slot1 independent HairT", opaque.name + " / " + transparent.name);
                Require(report, EditorUtility.IsPersistent(transparent) && AssetDatabase.GetAssetPath(transparent) == MaterialPath,
                    "HairT is the saved independent material asset", AssetDatabase.GetAssetPath(transparent));
                Require(report, transparent.shader != null && transparent.shader.name == "HoShader/Endfield/URP/Character", "HairT uses production Character shader");
                Track(report, MaterialPath); Track(report, AssetDatabase.GetAssetPath(opaque));
                var uses = renderers.SelectMany(renderer => renderer.sharedMaterials.Select((material, slot) => new { renderer, material, slot }))
                    .Where(use => use.material == transparent).ToArray();
                Require(report, uses.Length == 1 && uses[0].renderer == hair && uses[0].slot == 1,
                    "HairT has one slot use on the original hair renderer, no duplicate renderer");
                Require(report, hair.sharedMesh != null, "shared hair mesh exists");
                report.subMeshes = hair.sharedMesh.subMeshCount; report.vertexCount = hair.sharedMesh.vertexCount;
                report.mesh = AssetDatabase.GetAssetPath(hair.sharedMesh);
                Require(report, report.subMeshes == 1, "two slots reuse the same single hair submesh");
                report.indexCount = checked((int)hair.sharedMesh.GetIndexCount(0));
                Require(report, report.vertexCount == 7908 && report.indexCount == 27615,
                    "current imported hair topology retained", report.vertexCount + " Unity vertices / " + report.indexCount
                    + " indices; native source has 7900 vertices before import splits");
                var bones = hair.bones;
                report.boneCount = bones.Length; report.rootBone = hair.rootBone != null ? Hierarchy(hair.rootBone) : "";
                report.bones = bones.Select(bone => bone != null ? Hierarchy(bone) : "<null>").ToArray();
                Require(report, hair.rootBone != null && bones.Length > 0 && bones.All(bone => bone != null), "shared animated bone palette and rootBone retained");
                report.sameRendererMeshBonesForBothSlots = true; // One SMR owns both slots: a second mesh/skin cannot be substituted per material.
                Require(report, true, "both materials necessarily share the same SMR mesh, bones, rootBone and animation");
                if (!string.IsNullOrEmpty(report.mesh)) Track(report, report.mesh);
                var primary = renderers.SelectMany(renderer => renderer.sharedMaterials).Where(material => material != null
                    && material.shader != null && material.shader.name == "HoShader/Endfield/URP/Character"
                    && material.HasProperty("_MaterialType") && material.GetFloat("_MaterialType") < 4.5f).Distinct().ToArray();
                report.primaryMaterialCount = primary.Length; report.primaryMaterials = primary.Select(material => material.name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
                Require(report, primary.Length == 10 && primary.Contains(transparent), "HairT is the tenth independent ordinary character material", string.Join(", ", report.primaryMaterials));

                Require(report, source.shader == "HGRP/CharacterNPR_Hair", "original DTO classifies HairT as Hair family");
                foreach (var expected in new[] {
                    new FloatState { name = "_SurfaceType", value = 1 }, new FloatState { name = "_AlphaClip", value = 0 },
                    new FloatState { name = "_Cull", value = 2 }, new FloatState { name = "_ZWrite", value = 1 },
                    new FloatState { name = "_ZTest", value = 2 }, new FloatState { name = "_SrcBlend", value = 5 },
                    new FloatState { name = "_DstBlend", value = 10 }, new FloatState { name = "_AlphaSrcBlend", value = 1 },
                    new FloatState { name = "_AlphaDstBlend", value = 10 }, new FloatState { name = "_AlphaPremultiply", value = 0 }
                }) Require(report, SourceFloat(source, expected.name) == expected.value, "source DTO " + expected.name, expected.value.ToString("R"));
                Require(report, settings.renderQueue == 2985, "source HairT queue is 2985");
                CheckSavedState(report, transparent, source, settings);
                foreach (var mapping in NativeTextureSlots)
                {
                    var expected = source.textures.Single(value => value.name == mapping[0]);
                    Require(report, !string.IsNullOrEmpty(expected.textureName), "source texture exists " + mapping[0]);
                    var native = EndfieldOriginalTexturePayloads.Load(expected.textureName);
                    var actual = transparent.GetTexture(mapping[1]);
                    var proof = new TextureProof { sourceSlot = mapping[0], targetSlot = mapping[1], sourceTexture = expected.textureName,
                        targetAsset = actual != null ? AssetDatabase.GetAssetPath(actual) : "", expectedNativeAsset = native != null ? AssetDatabase.GetAssetPath(native) : "",
                        sourceScale = expected.scale, sourceOffset = expected.offset, targetScale = transparent.GetTextureScale(mapping[1]), targetOffset = transparent.GetTextureOffset(mapping[1]),
                        sameNativeObject = native != null && actual == native };
                    proof.exactScale = Same(proof.sourceScale, proof.targetScale); proof.exactOffset = Same(proof.sourceOffset, proof.targetOffset);
                    report.textures.Add(proof);
                    Require(report, transparent.HasProperty(mapping[1]) && proof.sameNativeObject && proof.exactScale && proof.exactOffset,
                        "native texture object and exact ST " + mapping[0] + " -> " + mapping[1], proof.targetAsset);
                    Track(report, proof.targetAsset);
                }
                var sourceColor = source.colors.Single(value => value.name == "_BaseColor").value;
                Require(report, transparent.GetColor("_BaseColor") == sourceColor && sourceColor.a == 1, "BaseMap alpha tint retains source alpha 1");
                Require(report, transparent.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && transparent.IsKeywordEnabled("_SPECULAR_LINE")
                    && !transparent.IsKeywordEnabled("_STROKE_ON"), "native transparent/line/absent-Stroke keyword state retained");

                clone = new Material(transparent) { name = "__HairTValidationClone", hideFlags = HideFlags.HideAndDontSave };
                report.savedState = Snapshot(clone, settings);
                string before = EditorJsonUtility.ToJson(clone);
                report.cloneSerializedBeforeSha256 = Hash(Encoding.UTF8.GetBytes(before));
                EndfieldMaterialUtility.Validate(clone, false);
                report.afterValidateFalse = Snapshot(clone, settings);
                string after = EditorJsonUtility.ToJson(clone);
                report.cloneSerializedAfterValidateFalseSha256 = Hash(Encoding.UTF8.GetBytes(after));
                report.cloneSerializedUnchangedAfterValidateFalse = before == after;
                Require(report, JsonUtility.ToJson(report.savedState) == JsonUtility.ToJson(report.afterValidateFalse)
                    && report.cloneSerializedUnchangedAfterValidateFalse, "Validate(false) preserves full explicit material, queue, pass set, flags and tags");
                CheckSavedState(report, clone, source, settings);
                EndfieldMaterialUtility.Validate(clone, true);
                report.afterValidateTrue = Snapshot(clone, settings);
                foreach (var expected in new[] {
                    new FloatState { name = "_RenderStateMode", value = 0 }, new FloatState { name = "_ZTest", value = 4 },
                    new FloatState { name = "_ZWrite", value = 0 }, new FloatState { name = "_SrcBlend", value = 5 },
                    new FloatState { name = "_DstBlend", value = 10 }, new FloatState { name = "_AlphaSrcBlend", value = 1 },
                    new FloatState { name = "_AlphaDstBlend", value = 10 }, new FloatState { name = "_Surface", value = 1 }
                }) FloatEquals(report, clone, expected.name, expected.value, "Validate(true) Auto ");
                Require(report, clone.renderQueue == 3000 && clone.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")
                    && clone.GetTag("RenderType", false, "") == "Transparent", "Validate(true) restores conventional transparent queue/tag/keyword");
                Require(report, !clone.GetShaderPassEnabled("ShadowCaster") && !clone.GetShaderPassEnabled("DepthOnly")
                    && !clone.GetShaderPassEnabled("DepthNormalsOnly"), "Validate(true) conventional transparent shadow/depth passes remain disabled");
                Require(report, !clone.doubleSidedGI, "Validate(true) conventional GI flag follows Cull2 without changing saved source asset");
            }
            catch (Exception error)
            {
                failure = error; report.error = error.ToString();
            }
            finally
            {
                if (clone != null) Object.DestroyImmediate(clone);
                foreach (var proof in report.files)
                {
                    try
                    {
                        byte[] bytes = File.ReadAllBytes(proof.path); proof.afterBytes = bytes.LongLength; proof.afterSha256 = Hash(bytes);
                        proof.unchanged = proof.beforeBytes == proof.afterBytes && proof.beforeSha256 == proof.afterSha256;
                    }
                    catch (Exception error) { proof.unchanged = false; report.error += "\nAsset rehash failed: " + error; }
                }
                report.sourceAssetFilesUnchanged = report.files.Count > 0 && report.files.All(proof => proof.unchanged);
                report.sceneFinallyClean = !SceneManager.GetActiveScene().isDirty;
                if (!report.sourceAssetFilesUnchanged || !report.sceneFinallyClean)
                {
                    var error = new InvalidOperationException("HairT verification changed a source file or left the saved scene dirty.");
                    if (failure == null) failure = error;
                    report.error = (report.error ?? "") + "\n" + error;
                }
                report.completedUtc = DateTime.UtcNow.ToString("O");
                report.passed = failure == null && string.IsNullOrEmpty(report.error) && report.checks.All(check => check.passed);
                File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            }
            if (failure != null) throw new InvalidOperationException("HairT saved-material verification failed; see " + reportPath, failure);
            Debug.Log("ENDFIELD_HAIRT_MATERIAL_CHECKS passed=true " + reportPath);
        }

        static void CheckSavedState(Report report, Material material, EndfieldOriginalMaterials.MaterialInput source, EndfieldOriginalMaterials.MaterialSettings settings)
        {
            foreach (var expected in new[] {
                new FloatState { name = "_RenderStateMode", value = 1 }, new FloatState { name = "_MaterialType", value = 3 },
                new FloatState { name = "_HairNative", value = 1 }, new FloatState { name = "_Surface", value = 1 },
                new FloatState { name = "_AlphaClip", value = 0 }, new FloatState { name = "_Cull", value = 2 },
                new FloatState { name = "_ZWrite", value = 1 }, new FloatState { name = "_ZTest", value = 2 },
                new FloatState { name = "_SrcBlend", value = 5 }, new FloatState { name = "_DstBlend", value = 10 },
                new FloatState { name = "_AlphaSrcBlend", value = 1 }, new FloatState { name = "_AlphaDstBlend", value = 10 },
                new FloatState { name = "_NativeAlphaPremultiply", value = 0 },
                new FloatState { name = "_BackFaceNormalFlip", value = SourceFloat(source, "_BackFaceNormalFlip") }
            }) FloatEquals(report, material, expected.name, expected.value, "saved explicit ");
            Require(report, material.renderQueue == settings.renderQueue && material.enableInstancing == settings.enableInstancing
                && material.doubleSidedGI == settings.doubleSidedGI, "source queue, instancing and double-sided GI preserved independently of cull mode");
            foreach (var tag in settings.tags ?? Array.Empty<EndfieldOriginalMaterials.TagInput>())
                Require(report, material.GetTag(tag.name, false, "<missing>") == tag.value, "source tag " + tag.name, tag.value);
            foreach (string sourcePass in settings.disabledPasses ?? Array.Empty<string>())
            {
                string pass = MapPass(material, sourcePass);
                Require(report, !material.GetShaderPassEnabled(pass), "source disabled pass " + sourcePass + " -> " + pass,
                    material.FindPass(pass) >= 0 ? "Implemented package pass is disabled." : "Disabled-name record retained; no package producer/pass is claimed.");
            }
            Require(report, material.GetShaderPassEnabled("ForwardLit") && material.GetShaderPassEnabled("CharacterOutline"), "source enabled ForwardLit and CharacterOutline retained");
        }

        static State Snapshot(Material material, EndfieldOriginalMaterials.MaterialSettings source)
        {
            var state = new State { renderQueue = material.renderQueue, enableInstancing = material.enableInstancing,
                doubleSidedGI = material.doubleSidedGI, keywords = material.shaderKeywords.OrderBy(keyword => keyword, StringComparer.Ordinal).ToArray() };
            foreach (string name in StateFloats) state.floats.Add(new FloatState { name = name, value = material.GetFloat(name) });
            var passNames = Enumerable.Range(0, material.passCount).Select(material.GetPassName)
                .Concat((source.disabledPasses ?? Array.Empty<string>()).Select(name => MapPass(material, name)))
                .Concat(new[] { "ForwardLit", "CharacterOutline", "ShadowCaster", "DepthOnly", "DepthNormalsOnly" }).Distinct().OrderBy(name => name, StringComparer.Ordinal);
            foreach (string name in passNames) state.passes.Add(new PassState { source = name, target = name, exists = material.FindPass(name) >= 0, enabled = material.GetShaderPassEnabled(name) });
            var tagNames = (source.tags ?? Array.Empty<EndfieldOriginalMaterials.TagInput>()).Select(tag => tag.name)
                .Concat(new[] { "RenderType", "Queue", "ChildMaterial", "RenderPipeline", "IgnoreProjector", "DisableBatching", "ForceNoShadowCasting" }).Distinct().OrderBy(name => name, StringComparer.Ordinal);
            foreach (string name in tagNames) state.tags.Add(new TagState { name = name, value = material.GetTag(name, false, "<missing>") });
            return state;
        }

        static void Track(Report report, string path)
        {
            if (string.IsNullOrEmpty(path)) throw new InvalidDataException("Cannot track an empty source asset path.");
            string absolute = Path.GetFullPath(path);
            if (report.files.Any(proof => string.Equals(proof.path, absolute, StringComparison.OrdinalIgnoreCase))) return;
            byte[] bytes = File.ReadAllBytes(absolute);
            report.files.Add(new FileProof { path = absolute, beforeBytes = bytes.LongLength, beforeSha256 = Hash(bytes) });
            string meta = absolute + ".meta";
            if (File.Exists(meta))
            {
                byte[] metaBytes = File.ReadAllBytes(meta);
                report.files.Add(new FileProof { path = meta, beforeBytes = metaBytes.LongLength, beforeSha256 = Hash(metaBytes) });
            }
        }
        static void FloatEquals(Report report, Material material, string property, float expected, string prefix)
            => Require(report, material.HasProperty(property) && material.GetFloat(property) == expected, prefix + property, expected.ToString("R"));
        static float SourceFloat(EndfieldOriginalMaterials.MaterialInput source, string name)
            => source.floats.Single(value => value.name == name).value;
        static bool Same(Vector2 left, Vector2 right) => left.x == right.x && left.y == right.y;
        static string MapPass(Material material, string source) => material.FindPass(source) >= 0 ? source
            : source.Equals("SHADOWCASTER", StringComparison.OrdinalIgnoreCase) ? "ShadowCaster" : source;
        static string Hierarchy(Transform transform) => transform.parent == null ? transform.name : Hierarchy(transform.parent) + "/" + transform.name;
        static string Hash(byte[] bytes) { using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", ""); }
        static void Require(Report report, bool condition, string name, string detail = "")
        {
            report.checks.Add(new Check { name = name, passed = condition, detail = detail });
            if (!condition) throw new InvalidOperationException(name + (string.IsNullOrEmpty(detail) ? "" : ": " + detail));
        }
    }
}
