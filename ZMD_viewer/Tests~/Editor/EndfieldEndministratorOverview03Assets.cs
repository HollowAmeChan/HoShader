using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests
{
    /// <summary>Publishes only the exact overview_03 source-space prefab.
    /// Uses identity-parented nodes and current typed native properties. No
    /// Viewer registration, scene edit, inferred attachment or rendering claim.</summary>
    public static class EndfieldEndministratorOverview03Assets
    {
        const string Local = "Assets/EndfieldLocal/Endministrator/Effects";
        const string RootName = "P_fxui_endminm003_overview_03";
        const string RootIdentity = "CAB-5eb203587bcaa0328a08de4960faeb59:6277198576094749248";
        const string MeshInputHash = "3B9C09602C1541B14E1DE56B8D89C6236B4E8B20AE8E55882340A16AF5723C2E";
        [Serializable] sealed class Root { public string identity, name; }
        [Serializable] sealed class Node
        {
            public string root, identity, transformIdentity, parentTransformIdentity, name, path;
            public int sourceSiblingIndex, layer;
            public bool active;
            public float[] position, rotation, scale;
        }
        [Serializable] sealed class Pointer { public string path, targetIdentity; public int token; }
        [Serializable] sealed class ComponentInput
        {
            public string identity, root, nodeIdentity, transformIdentity, path, type, scriptClass, serializedTemplate;
            public Pointer[] pointerTokens;
        }
        [Serializable] sealed class Source { public string schema; public Root[] roots; public Node[] nodes; public ComponentInput[] components; }
        [Serializable] sealed class Proof { public string path, sha256; }
        [Serializable] sealed class Uv { public int index, components; public float[] values; }
        [Serializable] sealed class Submesh { public int firstVertex, vertexCount, indexCount, baseVertex; public string topology; }
        [Serializable] sealed class MeshInput
        {
            public string identity, name; public int vertexCount;
            public float[] positions, normals, tangents, colors;
            public Uv[] uv; public int[] indices; public Submesh[] submeshes;
        }
        [Serializable] sealed class MeshDocument { public string schema; public Proof sourceManifest; public MeshInput[] meshes; }
        [Serializable] sealed class ProbeComponent
        {
            public string identity, root, error, sourceTemplateSha256;
            public bool particleMainReadbackPassed;
            public string[] absentNativeProperties, unsupportedNativeProperties;
        }
        [Serializable] sealed class Probe
        { public string schema, inputSha256; public bool passed; public ProbeComponent[] components; }
        [Serializable] sealed class Curve { public int minMaxState; public float scalar; }
        [Serializable] sealed class ParticleInput
        {
            public float lengthInSec, simulationSpeed; public bool looping, autoRandomSeed;
            public long randomSeed; public int scalingMode; public Curve startDelay;
        }
        [Serializable] sealed class RendererInput
        { public int m_RenderMode; public bool m_Enabled, m_UseCustomVertexStreams; public int[] m_VertexStreams; }
        [Serializable] public sealed class PointerRecord
        { public string componentIdentity, path, targetIdentity, disposition; public bool exactResolved, nativeReadbackPassed; }
        [Serializable] public sealed class ComponentRecord
        {
            public string identity, path, type, sourceTemplateSha256;
            public bool typedApplied, particleMainReadbackPassed, sourceForkAbsentSetUnchanged;
            public int assigned;
            public string[] absentNativeProperties, unsupportedNativeProperties;
        }
        [Serializable] public sealed class MeshRecord
        {
            public string identity, name, asset;
            public int vertices, indices, normalCount, tangentCount;
            public bool sourceStreamsReadbackPassed, missingColorAdaptedToWhite;
            public string colorBoundary;
            public int[] uvDimensions;
        }
        [Serializable] public sealed class RendererRecord
        {
            public string identity, path, meshIdentity;
            public string[] materialIdentities, activeVertexStreams;
            public bool enabled, useCustomVertexStreams, exactStreamsReadbackPassed, materialInputsAccepted;
            public bool normalRequired, vertexOffsetActive, normalInputVerified;
            public int renderMode;
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-endministrator-overview03-assets-v1", utc, unityVersion, error;
            public string input, inputSha256, meshes, meshesSha256, nativeProbe, nativeProbeSha256, prefabPath;
            public bool passed, hierarchyReadbackPassed, prefabReopenedVerified, previewSceneClosed, loadedSceneSetupUnchanged;
            public bool viewerRegistered, sceneSaved, actorAttachmentBasisVerified, renderParityVerified, fullSequenceVerified, fullForkSchemaMigrated;
            public string boundary = "Exact overview_03 source-space hierarchy, native particle/renderer transport, original decoded mesh surface streams and source material/texture inputs. Missing source COLOR in Loft003 is explicitly adapted to white; the original runtime stride-zero value is not certified. Game EffectSetting remains source-only. No scene installation, actor attachment, complete game-script/LOD policy, original shader global context, full sequence or rendering parity is certified.";
            public int nodeCount, particleSystems, particleRenderers, sourceOnlyEffectSettings;
            public List<MeshRecord> meshRecords = new List<MeshRecord>();
            public List<ComponentRecord> components = new List<ComponentRecord>();
            public List<PointerRecord> pointers = new List<PointerRecord>();
            public List<RendererRecord> renderers = new List<RendererRecord>();
        }
        public sealed class Result { public string prefabPath; public GameObject prefab; public Report report; }

        public static void RunBatch()
        {
            string output = Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_ASSET_REPORTS") ?? "TestResults/EndministratorEffects/Overview03AssetsV1";
            Build(output);
        }

        public static Result Build(string output)
        {
            output = Path.GetFullPath(output);
            if (Directory.Exists(output) && Directory.EnumerateFileSystemEntries(output).Any()) throw new IOException("Preserve nonempty asset factory report output: " + output);
            Directory.CreateDirectory(Path.Combine(output, "Snapshots"));
            string generated = Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_ASSET_OUTPUT") ?? Local + "/GeneratedOverview03";
            LocalPath(generated);
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), unityVersion = Application.unityVersion,
                input = Path.GetFullPath(Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_FX_INPUTS") ?? Local + "/Original/source-reconstruction.json"),
                meshes = Path.GetFullPath(Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_ASSET_MESHES") ?? Local + "/Original/overview03-meshes.json"),
                nativeProbe = Path.GetFullPath(Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_ASSET_PROBE") ?? "TestResults/EndministratorEffects/NativeProbeV3/probe-report.json") };
            string sceneSetup = SceneSetup(); Scene preview = default; GameObject reloaded = null;
            var result = new Result { report = report };
            try
            {
                byte[] bytes = File.ReadAllBytes(report.input), meshBytes = File.ReadAllBytes(report.meshes), probeBytes = File.ReadAllBytes(report.nativeProbe);
                report.inputSha256 = Hash(bytes); report.meshesSha256 = Hash(meshBytes); report.nativeProbeSha256 = Hash(probeBytes);
                var source = JsonUtility.FromJson<Source>(Encoding.UTF8.GetString(bytes));
                var meshes = JsonUtility.FromJson<MeshDocument>(Encoding.UTF8.GetString(meshBytes));
                var probe = JsonUtility.FromJson<Probe>(Encoding.UTF8.GetString(probeBytes));
                Require(source != null && source.schema == "endfield-endministrator-native-effect-sources-v1" && source.roots?.Length == 8,
                    "Require the complete exact Endministrator source staging.");
                var rootInput = source.roots.Single(r => r.identity == RootIdentity && r.name == RootName);
                Node[] nodes = source.nodes.Where(n => n.root == RootIdentity).ToArray();
                ComponentInput[] components = source.components.Where(c => c.root == RootIdentity).ToArray();
                Require(nodes.Length == 8 && components.Length == 13 && components.Count(c => c.type == "ParticleSystem") == 6
                    && components.Count(c => c.type == "ParticleSystemRenderer") == 6
                    && components.Count(c => c.type == "MonoBehaviour" && c.scriptClass == "Beyond.Gameplay.EffectSetting") == 1,
                    "overview_03 requires exactly 8 nodes, 6 ParticleSystems, 6 renderers and one source-only EffectSetting; unknown components fail closed.");
                Require(probe != null && probe.schema == "endfield-endministrator-native-effect-probe-v1" && probe.passed
                    && string.Equals(probe.inputSha256, report.inputSha256, StringComparison.OrdinalIgnoreCase) && probe.components != null,
                    "Require a passing typed native probe for the exact current source bytes.");
                Require(meshes != null && meshes.schema == "endfield-original-effect-meshes-v2" && meshes.meshes?.Length == 1
                    && report.meshesSha256 == MeshInputHash, "Require the exact audited original overview_03 surface stream document.");
                Verify(File.ReadAllBytes(meshes.sourceManifest.path), meshes.sourceManifest.sha256, "original mesh manifest");
                var imported = EndfieldEndministratorEffectMaterials.Import(
                    Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_MATERIAL_INPUTS") ?? Local + "/MaterialInputsV1",
                    Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_ASSET_MATERIALS") ?? Local + "/MaterialGeneratedV1", Path.Combine(output, "material-import.json"));
                var mapped = new Dictionary<string, Object>(StringComparer.Ordinal);
                foreach (var pair in imported.materials) mapped.Add(pair.Key, pair.Value);
                foreach (var pair in imported.textures) mapped[pair.Key] = pair.Value;
                var refract = EndfieldEndministratorRefractMaterials.Import(
                    Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_REFRACT_INPUTS") ?? Local + "/MaterialInputsRefractV1",
                    Environment.GetEnvironmentVariable("ENDFIELD_ENDMIN_REFRACT_OUTPUT") ?? Local + "/MaterialGeneratedRefractV1",
                    Path.Combine(output, "refract-material-import.json"));
                foreach (var pair in refract.materials) mapped.Add(pair.Key, pair.Value);
                foreach (var pair in refract.textures) mapped[pair.Key] = pair.Value;
                Folder(generated); Folder(generated + "/Meshes"); Folder(generated + "/Prefabs");
                ImportMeshes(meshes, generated + "/Meshes", mapped, report);
                preview = EditorSceneManager.NewPreviewScene();
                foreach (var n in nodes)
                {
                    Require(!mapped.ContainsKey(n.identity) && !mapped.ContainsKey(n.transformIdentity), "Duplicate source hierarchy identity.");
                    var go = new GameObject(n.name); go.SetActive(false); SceneManager.MoveGameObjectToScene(go, preview);
                    mapped.Add(n.identity, go); mapped.Add(n.transformIdentity, go.transform);
                }
                foreach (var n in nodes)
                {
                    var go = (GameObject)mapped[n.identity];
                    if (!string.IsNullOrEmpty(n.parentTransformIdentity))
                    {
                        Require(nodes.Any(p => p.transformIdentity == n.parentTransformIdentity), "External source parent is not allowed.");
                        go.transform.SetParent((Transform)mapped[n.parentTransformIdentity], false);
                    }
                    Pose(n, go);
                }
                foreach (var n in nodes.OrderBy(n => n.sourceSiblingIndex))
                    if (!string.IsNullOrEmpty(n.parentTransformIdentity)) ((GameObject)mapped[n.identity]).transform.SetSiblingIndex(n.sourceSiblingIndex);
                var root = (GameObject)mapped[rootInput.identity];
                Require(root.transform.parent == null && nodes.Count(n => string.IsNullOrEmpty(n.parentTransformIdentity)) == 1,
                    "Require exactly one identity root with no inferred wrapper.");
                foreach (var c in components.Where(c => c.type == "ParticleSystem"))
                {
                    var go = (GameObject)mapped[c.nodeIdentity]; var ps = go.AddComponent<ParticleSystem>();
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear); mapped.Add(c.identity, ps); report.particleSystems++;
                }
                foreach (var c in components.Where(c => c.type == "ParticleSystemRenderer"))
                {
                    var renderer = ((GameObject)mapped[c.nodeIdentity]).GetComponent<ParticleSystemRenderer>();
                    Require(renderer != null, "Source renderer has no exact ParticleSystem node."); mapped.Add(c.identity, renderer); report.particleRenderers++;
                }
                foreach (var c in components)
                {
                    var row = new ComponentRecord { identity = c.identity, path = c.path, type = c.type, sourceTemplateSha256 = Hash(Encoding.UTF8.GetBytes(c.serializedTemplate)) };
                    report.components.Add(row);
                    if (c.type == "MonoBehaviour")
                    {
                        Require(c.scriptClass == "Beyond.Gameplay.EffectSetting", "Unsupported game script.");
                        foreach (var pointer in c.pointerTokens ?? Array.Empty<Pointer>()) Resolve(c, pointer, mapped, report, false);
                        report.sourceOnlyEffectSettings++; continue;
                    }
                    var prior = probe.components.Single(p => p.identity == c.identity && p.root == RootIdentity);
                    Require(string.IsNullOrEmpty(prior.error) && string.Equals(prior.sourceTemplateSha256, row.sourceTemplateSha256, StringComparison.OrdinalIgnoreCase),
                        "Native migration proof is not associated with the exact component body.");
                    string payload = c.serializedTemplate;
                    foreach (var pointer in c.pointerTokens ?? Array.Empty<Pointer>())
                    {
                        var target = Resolve(c, pointer, mapped, report, true);
                        string token = "\"instanceID\":" + pointer.token.ToString(CultureInfo.InvariantCulture);
                        Require(Count(payload, token) == 1, "Minted source pointer token must occur exactly once.");
                        payload = payload.Replace(token, "\"instanceID\":" + target.GetInstanceID().ToString(CultureInfo.InvariantCulture));
                    }
                    var applied = EndfieldNativeSerializedJson.Apply(payload, mapped[c.identity]);
                    row.assigned = applied.assigned; row.absentNativeProperties = applied.absent.ToArray(); row.unsupportedNativeProperties = applied.unsupported.ToArray();
                    Require(applied.assigned > 0 && applied.unsupported.Count == 0, "Typed native property transport is incomplete.");
                    Require(new HashSet<string>(applied.absent, StringComparer.Ordinal).SetEquals(prior.absentNativeProperties ?? Array.Empty<string>()),
                        "Absent source fork-property set drifted from the passing native probe.");
                    row.sourceForkAbsentSetUnchanged = true; row.typedApplied = true;
                    VerifyPointers(c, mapped, report);
                    if (mapped[c.identity] is ParticleSystem ps)
                    { VerifyMain(c.serializedTemplate, ps); row.particleMainReadbackPassed = true; }
                    File.WriteAllText(Path.Combine(output, "Snapshots", IdentityFile(c.identity) + ".json"), EditorJsonUtility.ToJson(mapped[c.identity], true));
                }
                foreach (var c in components.Where(c => c.type == "ParticleSystemRenderer"))
                    report.renderers.Add(VerifyRenderer(c, (ParticleSystemRenderer)mapped[c.identity], mapped, imported));
                Require(report.renderers.Count == 6 && report.renderers.All(r => r.exactStreamsReadbackPassed && r.normalInputVerified && r.materialInputsAccepted),
                    "All thirteen renderers need exact physical input contracts.");
                foreach (var n in nodes.Where(n => n.identity != RootIdentity)) ((GameObject)mapped[n.identity]).SetActive(n.active);
                root.SetActive(nodes.Single(n => n.identity == RootIdentity).active);
                foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true)) ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                Require(nodes.All(n => HierarchyMatches(n, mapped)), "Source identity-parented TRS/sibling/active read-back failed.");
                report.hierarchyReadbackPassed = true; report.nodeCount = nodes.Length;
                // Unity serializes the prefab root name from the file name.
                // Keep that exact source name; source-space is a directory and
                // report contract, not a suffix that mutates native identity.
                report.prefabPath = generated + "/Prefabs/" + RootName + ".prefab";
                PrefabUtility.SaveAsPrefabAsset(root, report.prefabPath, out bool saved); Require(saved, "Could not save the exact overview_03 prefab.");
                AssetDatabase.SaveAssets();
                reloaded = PrefabUtility.LoadPrefabContents(report.prefabPath);
                var loaded = RebindLoaded(reloaded, nodes, components, mapped);
                Require(nodes.All(n => HierarchyMatches(n, loaded)), "Reopened prefab changed the exact source hierarchy.");
                foreach (var c in components.Where(c => c.type != "MonoBehaviour"))
                {
                    VerifyPointers(c, loaded, null);
                    if (loaded[c.identity] is ParticleSystem ps) VerifyMain(c.serializedTemplate, ps);
                    if (loaded[c.identity] is ParticleSystemRenderer renderer) VerifyRenderer(c, renderer, loaded, imported);
                }
                report.prefabReopenedVerified = true;
                result.prefabPath = report.prefabPath; result.prefab = AssetDatabase.LoadAssetAtPath<GameObject>(result.prefabPath);
                Require(result.prefab != null, "Published prefab asset is missing."); report.passed = true;
            }
            catch (Exception ex) { report.error = ex.ToString(); throw; }
            finally
            {
                if (reloaded != null) PrefabUtility.UnloadPrefabContents(reloaded);
                if (preview.IsValid()) EditorSceneManager.ClosePreviewScene(preview);
                report.previewSceneClosed = !preview.IsValid() || !preview.isLoaded;
                report.loadedSceneSetupUnchanged = SceneSetup() == sceneSetup;
                report.passed &= report.previewSceneClosed && report.loadedSceneSetupUnchanged;
                File.WriteAllText(Path.Combine(output, "assets-report.json"), JsonUtility.ToJson(report, true));
            }
            Require(report.passed, "Prefab factory changed loaded scene state or failed cleanup.");
            return result;
        }

        static Object Resolve(ComponentInput component, Pointer pointer, Dictionary<string, Object> mapped, Report report, bool native)
        {
            Require(pointer != null && !string.IsNullOrEmpty(pointer.targetIdentity) && mapped.TryGetValue(pointer.targetIdentity, out var target) && target != null,
                "Every nonzero source PPtr must have one exact identity binding: " + component.identity + pointer?.path + " -> " + pointer?.targetIdentity);
            target = mapped[pointer.targetIdentity];
            if (report != null) report.pointers.Add(new PointerRecord { componentIdentity = component.identity, path = pointer.path, targetIdentity = pointer.targetIdentity,
                exactResolved = true, disposition = native ? "exact-native-or-asset-identity" : "source-only-EffectSetting-reference-resolved; game script not instantiated" });
            return target;
        }
        static void VerifyPointers(ComponentInput component, Dictionary<string, Object> mapped, Report report)
        {
            var serialized = new SerializedObject(mapped[component.identity]); serialized.Update();
            foreach (var pointer in component.pointerTokens ?? Array.Empty<Pointer>())
            {
                string path = Regex.Replace(pointer.path.TrimStart('.'), @"\[(\d+)\]", ".Array.data[$1]");
                var property = serialized.FindProperty(path);
                Require(property != null && property.propertyType == SerializedPropertyType.ObjectReference
                    && property.objectReferenceValue == mapped[pointer.targetIdentity], "Native PPtr read-back differs from exact source identity at " + path);
                if (report != null) report.pointers.Single(r => r.componentIdentity == component.identity && r.path == pointer.path).nativeReadbackPassed = true;
            }
        }
        static RendererRecord VerifyRenderer(ComponentInput component, ParticleSystemRenderer renderer, Dictionary<string, Object> mapped, EndfieldEndministratorEffectMaterials.Result materials)
        {
            var input = JsonUtility.FromJson<RendererInput>(component.serializedTemplate);
            var streams = new List<ParticleSystemVertexStream>(); renderer.GetActiveVertexStreams(streams);
            var expected = (input.m_VertexStreams ?? Array.Empty<int>()).Select(x => (ParticleSystemVertexStream)x).ToArray();
            // Unity's serialized stream list is authoritative even when the
            // source marks custom packing false; preserve the exact list.
            Require(streams.SequenceEqual(expected),
                "Particle renderer ordinary/custom vertex packing differs from the exact source.");
            Require((int)renderer.renderMode == input.m_RenderMode && renderer.enabled == input.m_Enabled, "Renderer mode/enabled state changed.");
            var ids = (component.pointerTokens ?? Array.Empty<Pointer>()).Where(p => p.path.StartsWith(".m_Materials[", StringComparison.Ordinal))
                .OrderBy(p => int.Parse(Regex.Match(p.path, @"\[(\d+)\]").Groups[1].Value, CultureInfo.InvariantCulture)).Select(p => p.targetIdentity).ToArray();
            Require(ids.Length == renderer.sharedMaterials.Length && ids.All(id => mapped.TryGetValue(id, out var mappedMaterial) && mappedMaterial is Material), "Source material slots are unsupported or incomplete.");
            for (int i = 0; i < ids.Length; i++) Require(renderer.sharedMaterials[i] == mapped[ids[i]], "Renderer material slot identity drifted.");
            bool normal = false, offset = false;
            foreach (var material in renderer.sharedMaterials)
            {
                Require(material != null && material.shader != null && (material.shader.name == EndfieldEndministratorEffectMaterials.ShaderName || material.shader.name == "HoShader/Endfield/URP/Refract") && material.HasProperty("_EffectContractValid") && material.GetFloat("_EffectContractValid") == 1,
                    "Renderer cannot use an uncertified material input contract.");
                // Several source billboards have _InParticle=1 with ordinary streams.
                // Preserve their authored packing; do not invent Custom1 data or
                // reject the source because an unbound shader input reads zero.
                bool vert = material.IsKeywordEnabled("_ENDFIELD_EFFECT_VERTEX_OFFSET"); offset |= vert;
                normal |= material.IsKeywordEnabled("_ENDFIELD_EFFECT_FRESNEL") || vert && material.HasProperty("_OffsetSwitchDir") && material.GetFloat("_OffsetSwitchDir") == 2;
            }
            string meshId = component.pointerTokens?.SingleOrDefault(p => p.path == ".m_Mesh")?.targetIdentity;
            if (renderer.renderMode == ParticleSystemRenderMode.Mesh)
            {
                Require(!string.IsNullOrEmpty(meshId) && renderer.mesh != null && renderer.mesh == mapped[meshId], "Original particle Mesh identity is missing.");
                Require(!normal || renderer.mesh.HasVertexAttribute(VertexAttribute.Normal) && renderer.mesh.GetVertexAttributeDimension(VertexAttribute.Normal) == 3,
                    "Vertex-offset/Fresnel Mesh has no original three-component normal stream.");
            }
            Require(!normal || streams.Contains(ParticleSystemVertexStream.Normal), "The shader's normal input is not supplied by its particle renderer.");
            return new RendererRecord { identity = component.identity, path = component.path, enabled = renderer.enabled, renderMode = (int)renderer.renderMode,
                useCustomVertexStreams = input.m_UseCustomVertexStreams, activeVertexStreams = streams.Select(s => s.ToString()).ToArray(), exactStreamsReadbackPassed = true,
                materialIdentities = ids, materialInputsAccepted = true, meshIdentity = meshId, normalRequired = normal, vertexOffsetActive = offset, normalInputVerified = true };
        }
        static void VerifyMain(string payload, ParticleSystem system)
        {
            var input = JsonUtility.FromJson<ParticleInput>(payload); var main = system.main;
            Require(Close(main.duration, input.lengthInSec) && main.loop == input.looping && Close(main.simulationSpeed, input.simulationSpeed)
                && system.useAutoRandomSeed == input.autoRandomSeed && system.randomSeed == unchecked((uint)input.randomSeed)
                && (int)main.scalingMode == input.scalingMode && (input.startDelay == null || input.startDelay.minMaxState != 0 || Close(main.startDelay.constant, input.startDelay.scalar)),
                "Native particle duration, loop, speed, seed, scaling or delay differs from its source.");
        }
        static void ImportMeshes(MeshDocument source, string folder, Dictionary<string, Object> mapped, Report report)
        {
            foreach (var input in source.meshes)
            {
                Require(input.vertexCount > 0 && input.positions?.Length == input.vertexCount * 3 && input.normals?.Length == input.vertexCount * 3
                    && input.tangents?.Length == input.vertexCount * 4 && input.indices != null && input.submeshes?.Length == 1
                    && input.submeshes[0].topology == "Triangles" && input.submeshes[0].baseVertex == 0 && input.submeshes[0].indexCount == input.indices.Length
                    && input.indices.All(i => i >= 0 && i < input.vertexCount), "Unported source Mesh layout.");
                var mesh = new Mesh { name = input.name, indexFormat = input.vertexCount > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.vertices = Vectors3(input.positions); mesh.normals = Vectors3(input.normals); mesh.tangents = Vectors4(input.tangents);
                bool white = input.colors == null || input.colors.Length == 0;
                Require(white || input.colors.Length == input.vertexCount * 4, "Unexpected source Mesh COLOR dimension.");
                mesh.colors = white ? Enumerable.Repeat(Color.white, input.vertexCount).ToArray() : Enumerable.Range(0, input.vertexCount)
                    .Select(i => new Color(input.colors[i * 4], input.colors[i * 4 + 1], input.colors[i * 4 + 2], input.colors[i * 4 + 3])).ToArray();
                foreach (var uv in input.uv ?? Array.Empty<Uv>())
                {
                    Require(uv.index >= 0 && uv.index < 8 && uv.values?.Length == input.vertexCount * uv.components, "Malformed original UV channel.");
                    if (uv.components == 2) mesh.SetUVs(uv.index, Enumerable.Range(0, input.vertexCount).Select(i => new Vector2(uv.values[i * 2], uv.values[i * 2 + 1])).ToList());
                    else if (uv.components == 3) mesh.SetUVs(uv.index, Vectors3(uv.values).ToList());
                    else if (uv.components == 4) mesh.SetUVs(uv.index, Vectors4(uv.values).ToList());
                    else throw new InvalidDataException("One-component original UV requires a dedicated vertex-buffer importer; never expand its dimension silently.");
                }
                mesh.SetIndices(input.indices, MeshTopology.Triangles, 0, true, 0);
                string path = folder + "/" + IdentityFile(input.identity) + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (existing == null) { Require(AssetDatabase.LoadMainAssetAtPath(path) == null, "Unexpected existing asset at exact Mesh identity path."); AssetDatabase.CreateAsset(mesh, path); }
                else { EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); mesh = existing; EditorUtility.SetDirty(mesh); }
                Require(mesh.vertexCount == input.vertexCount && Flatten(mesh.vertices).SequenceEqual(input.positions)
                    && Flatten(mesh.normals).SequenceEqual(input.normals) && Flatten(mesh.tangents).SequenceEqual(input.tangents)
                    && mesh.GetIndices(0).SequenceEqual(input.indices), "Unity modified original Mesh position/normal/tangent/index values.");
                var actualColors = mesh.colors.SelectMany(c => new[] { c.r, c.g, c.b, c.a }).ToArray();
                Require(actualColors.SequenceEqual(white ? Enumerable.Repeat(1f, input.vertexCount * 4) : input.colors), "Mesh COLOR read-back changed.");
                foreach (var uv in input.uv)
                {
                    Require(mesh.GetVertexAttributeDimension((VertexAttribute)((int)VertexAttribute.TexCoord0 + uv.index)) == uv.components, "Unity changed the original UV dimension.");
                    var list = new List<Vector4>(); mesh.GetUVs(uv.index, list);
                    Require(list.SelectMany(v => new[] { v.x, v.y, v.z, v.w }.Take(uv.components)).SequenceEqual(uv.values), "Unity changed original UV values.");
                }
                mapped.Add(input.identity, mesh);
                report.meshRecords.Add(new MeshRecord { identity = input.identity, name = input.name, asset = path, vertices = input.vertexCount, indices = input.indices.Length,
                    normalCount = mesh.normals.Length, tangentCount = mesh.tangents.Length, sourceStreamsReadbackPassed = true, missingColorAdaptedToWhite = white,
                    colorBoundary = white ? "Original Mesh has no COLOR array. White is an explicit preview adaptation; original stride-zero GPU color is unverified." : "Original float COLOR preserved.",
                    uvDimensions = input.uv.Select(u => u.components).ToArray() });
            }
        }
        static Dictionary<string, Object> RebindLoaded(GameObject root, Node[] nodes, ComponentInput[] components, Dictionary<string, Object> original)
        {
            var result = original.Where(p => p.Value is Material || p.Value is Texture2D || p.Value is Mesh).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            var byTransform = nodes.ToDictionary(n => n.transformIdentity, StringComparer.Ordinal);
            GameObject Find(Node node)
            {
                if (result.TryGetValue(node.identity, out var found)) return (GameObject)found;
                var go = node.identity == RootIdentity ? root : Find(byTransform[node.parentTransformIdentity]).transform.GetChild(node.sourceSiblingIndex).gameObject;
                Require(go.name == node.name, "Reopened sibling-addressed node has a different source name: " + node.identity + "; expected=" + node.name + "; actual=" + go.name);
                result.Add(node.identity, go); result.Add(node.transformIdentity, go.transform); return go;
            }
            foreach (var n in nodes) Find(n);
            foreach (var c in components)
            {
                if (c.type == "MonoBehaviour") continue;
                var go = (GameObject)result[c.nodeIdentity];
                Object obj = c.type == "ParticleSystem" ? (Object)go.GetComponent<ParticleSystem>() : go.GetComponent<ParticleSystemRenderer>();
                Require(obj != null, "Reopened prefab lost a source native component."); result.Add(c.identity, obj);
            }
            return result;
        }
        static void Pose(Node n, GameObject go)
        {
            Require(n.layer >= 0 && n.layer < 32, "Invalid source layer."); go.layer = n.layer;
            go.transform.localPosition = V3(n.position); go.transform.localRotation = Q(n.rotation); go.transform.localScale = V3(n.scale);
        }
        static bool HierarchyMatches(Node n, Dictionary<string, Object> mapped)
        {
            var go = (GameObject)mapped[n.identity]; var tr = go.transform;
            return go.name == n.name && go.layer == n.layer && go.activeSelf == n.active
                && tr.parent == (string.IsNullOrEmpty(n.parentTransformIdentity) ? null : mapped[n.parentTransformIdentity] as Transform)
                && (tr.parent == null || tr.GetSiblingIndex() == n.sourceSiblingIndex)
                && (tr.localPosition - V3(n.position)).sqrMagnitude < 1e-12f && (tr.localScale - V3(n.scale)).sqrMagnitude < 1e-12f
                && Mathf.Abs(Quaternion.Dot(tr.localRotation, Q(n.rotation))) > .999999f;
        }
        static int Count(string text, string token) { int count = 0, at = 0; while ((at = text.IndexOf(token, at, StringComparison.Ordinal)) >= 0) { count++; at += token.Length; } return count; }
        static bool Close(float a, float b) => !float.IsNaN(a) && !float.IsInfinity(a) && Mathf.Abs(a - b) < 2e-6f;
        static Vector3 V3(float[] v) { Require(v?.Length == 3 && v.All(Finite), "Require finite source float3."); return new Vector3(v[0], v[1], v[2]); }
        static Quaternion Q(float[] v) { Require(v?.Length == 4 && v.All(Finite), "Require finite source quaternion."); return new Quaternion(v[0], v[1], v[2], v[3]); }
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static Vector3[] Vectors3(float[] v) { Require(v != null && v.Length % 3 == 0 && v.All(Finite), "Invalid original float3 array."); return Enumerable.Range(0, v.Length / 3).Select(i => new Vector3(v[i * 3], v[i * 3 + 1], v[i * 3 + 2])).ToArray(); }
        static Vector4[] Vectors4(float[] v) { Require(v != null && v.Length % 4 == 0 && v.All(Finite), "Invalid original float4 array."); return Enumerable.Range(0, v.Length / 4).Select(i => new Vector4(v[i * 4], v[i * 4 + 1], v[i * 4 + 2], v[i * 4 + 3])).ToArray(); }
        static IEnumerable<float> Flatten(Vector3[] v) => v.SelectMany(x => new[] { x.x, x.y, x.z });
        static IEnumerable<float> Flatten(Vector4[] v) => v.SelectMany(x => new[] { x.x, x.y, x.z, x.w });
        static string IdentityFile(string value) => Hash(Encoding.UTF8.GetBytes(value)).Substring(0, 24).ToLowerInvariant();
        static string Hash(byte[] bytes) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", ""); }
        static void Verify(byte[] bytes, string expected, string label) { Require(string.Equals(Hash(bytes), expected, StringComparison.OrdinalIgnoreCase), "Original proof changed: " + label); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
        static void LocalPath(string path) { Require(!string.IsNullOrEmpty(path) && path.StartsWith(Local + "/", StringComparison.Ordinal) && !path.Contains("..") && !path.Contains('\\'), "Generated Endministrator assets must remain in the sole ignored local directory."); }
        static void Folder(string path) { if (AssetDatabase.IsValidFolder(path)) return; int slash = path.LastIndexOf('/'); Folder(path.Substring(0, slash)); AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1)); }
        static string SceneSetup() => string.Join("|", EditorSceneManager.GetSceneManagerSetup().Select(s => s.path + ":" + s.isLoaded + ":" + s.isActive))
            + "#" + string.Join("|", Enumerable.Range(0, SceneManager.sceneCount).Select(i => SceneManager.GetSceneAt(i).path + ":" + SceneManager.GetSceneAt(i).isDirty));
    }
}
