using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldNativePoseChecks
    {
        static readonly Matrix4x4 SourceBasis = Matrix4x4.Scale(new Vector3(-1, 1, -1));

        [Serializable] sealed class PrefabEvidence
        {
            public string schema;
            public PrefabRoot[] roots;
            public PrefabNode[] nodes;
        }

        [Serializable] sealed class PrefabRoot { public string key, name, pathId; }

        [Serializable] sealed class PrefabNode
        {
            public string root;
            public string path;
            public GameObjectIdentity identity;
            public float[] localPosition, localRotation, localScale;
        }

        [Serializable] sealed class GameObjectIdentity { public string key, name; }

        [Serializable] sealed class NativeRestPose
        {
            public string schema, characterId;
            public NativeRestNode[] nodes;
        }

        [Serializable] sealed class NativeRestNode
        {
            public string path;
            public float[] position, rotation, scale;
        }

        [Serializable] sealed class MotionProof
        {
            public string motion, worstPublishedBone, worstWeightedBone;
            public Vector3 expectedWorldPosition, actualWorldPosition;
            public Vector3 expectedLocalPosition, actualLocalPosition;
            public Quaternion expectedLocalRotation, actualLocalRotation;
            public string[] publishedRestChannels = Array.Empty<string>();
            public string[] convertedRestChannels = Array.Empty<string>();
            public string[] sourceWorstBoneChannels = Array.Empty<string>();
            public string[] publishedWorstBoneChannels = Array.Empty<string>();
            public int sourceBindingCount, publishedBindingCount, convertedBindingCount;
            public float rawSkinError;
            public float publishedPositionError, publishedMatrixError, publishedSkinError, weightedBonePositionError, weightedBoneMatrixError;
            public float rawWeightedBonePositionError, publishedWeightedBonePositionError, publishedWeightedBoneMatrixError;
            public float convertedPositionError, convertedMatrixError, convertedSkinError;
            public int samples;
        }

        [Serializable] sealed class Report
        {
            public string characterId, sourceHierarchy, error;
            public string skinReference = "Original source bone world pose applied to the same imported mesh, weights and bindposes.";
            public string[] repairedMotions = Array.Empty<string>();
            public string[] motionsRequiringHumanoidBake = Array.Empty<string>();
            public string nativeRestPoseSource;
            public int addedNativeRestCurveCount;
            public int synchronizedControllerStateCount;
            public EndfieldSkinningAudit.Result formalSkinning;
            public MotionProof[] motions;
        }

        public static void Run()
        {
            EndfieldDirectPlaybackRestChecks.Check();
            string asset = Argument("-zmdPoseAsset");
            if (asset == "Laevatain") CreateLaevatainRestPoseSidecar();
            string output = Argument("-zmdPoseOutput");
            var report = ProcessCharacter(asset, Argument("-zmdPoseHierarchy"),
                OptionalArgument("-zmdPosePathId"), OptionalArgument("-zmdPoseRepair") == "1",
                OptionalArgument("-zmdPoseMotion"));
            WriteReport(output, report);
            if (Application.isBatchMode) EditorApplication.Exit(Passed(report) ? 0 : 1);
        }

        [MenuItem("HoShader/Endfield Viewer/Repair and audit all actor animation bases")]
        public static void RunAll()
        {
            EndfieldDirectPlaybackRestChecks.Check();
            CreateLaevatainRestPoseSidecar();
            var actors = new[]
            {
                new ActorInput("Wulfa", "D:/ZMD_unpack/work/rossi_20261122/model-prefab-evidence/prefab-evidence.json"),
                new ActorInput("Ardelia", "D:/ZMD_unpack/work/ardelia_20261122/model-prefab-evidence/prefab-evidence.json"),
                new ActorInput("Pelica", "D:/ZMD_unpack/work/pelica_20261122/model-prefab-evidence/prefab-evidence.json"),
                new ActorInput("Aglina", "D:/ZMD_unpack/work/gilberta_20261122/model-prefab-evidence/prefab-evidence.json"),
                new ActorInput("Akekuri", "D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/akekuri_v1/work/source-hierarchy.json"),
                new ActorInput("Azrila", "D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/ember_v1/work/source-hierarchy.json"),
                new ActorInput("Laevatain", "TestResults/AnimationSkinning/Laevatain/SourceHierarchy/prefab-evidence.json"),
                new ActorInput("Yvonne", "TestResults/AnimationSkinning/Yvonne/SourceHierarchy/prefab-evidence.json", "9040000568069456470"),
                new ActorInput("Jue", "D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/jue_v1/work/source-hierarchy.json"),
                new ActorInput("Lifeng", "D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/character_workspaces/lifeng_v1/work/source-hierarchy.json")
            };
            string outputRoot = OptionalArgument("-zmdPoseOutput");
            if (string.IsNullOrWhiteSpace(outputRoot))
                outputRoot = Path.Combine("TestResults/AnimationSkinning",
                    "Audit-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
            bool repair = OptionalArgument("-zmdPoseRepair") == "1";
            Directory.CreateDirectory(outputRoot);
            var reports = new List<Report>();
            foreach (ActorInput actor in actors)
            {
                Report report = ProcessCharacter(actor.asset, actor.hierarchy, actor.pathId, repair, string.Empty);
                reports.Add(report);
                WriteReport(Path.Combine(outputRoot, actor.asset + ".json"), report);
                Debug.Log("ZMD_ACTOR_POSE " + actor.asset + " passed=" + Passed(report)
                    + " motions=" + (report.motions?.Length ?? 0) + " error=" + report.error);
            }
            var summary = new BatchReport { actors = reports.ToArray() };
            string summaryPath = Path.Combine(outputRoot, "summary.json");
            WriteReport(summaryPath, summary);
            bool passed = reports.Count > 0 && reports.All(Passed);
            Debug.Log("ZMD_ACTOR_POSE_BATCH passed=" + passed + " report=" + summaryPath);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        [MenuItem("HoShader/Endfield Viewer/Synchronize audited actor motion states")]
        public static void SynchronizeAllControllers()
        {
            var assets = new[] { "Wulfa", "Ardelia", "Pelica", "Aglina", "Akekuri", "Azrila", "Laevatain", "Yvonne", "Jue", "Lifeng" };
            var result = new List<ControllerSyncResult>();
            foreach (string asset in assets)
            {
                try
                {
                    var definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(
                        "Assets/EndfieldPreview/Viewer/" + asset + ".asset");
                    if (definition == null) throw new InvalidDataException("Character definition is missing: " + asset);
                    result.Add(new ControllerSyncResult
                    {
                        asset = asset,
                        synchronizedStates = SynchronizeControllerStates(asset, definition, true)
                    });
                }
                catch (Exception error)
                {
                    result.Add(new ControllerSyncResult { asset = asset, error = error.ToString() });
                    Debug.LogException(error);
                }
            }
            string output = Argument("-zmdControllerSyncOutput");
            bool passed = result.Count == assets.Length && result.All(entry => string.IsNullOrEmpty(entry.error));
            WriteReport(output, new ControllerSyncBatchReport { passed = passed, actors = result.ToArray() });
            Debug.Log("ZMD_CONTROLLER_SYNC passed=" + passed + " report=" + output);
            if (Application.isBatchMode) EditorApplication.Exit(passed ? 0 : 1);
        }

        [Serializable] sealed class ControllerSyncBatchReport
        {
            public bool passed;
            public ControllerSyncResult[] actors;
        }

        [Serializable] sealed class ControllerSyncResult
        {
            public string asset, error;
            public int synchronizedStates;
        }

        static Report ProcessCharacter(string asset, string hierarchyPath, string pathId, bool repair, string motionFilter)
        {
            var report = new Report { sourceHierarchy = hierarchyPath };
            try
            {
                var hierarchy = LoadHierarchy(hierarchyPath, pathId);
                var definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>("Assets/EndfieldPreview/Viewer/" + asset + ".asset");
                var prefab = LoadActorPrefab(asset);
                if (prefab == null || definition == null || definition.characterId != hierarchy.characterId)
                    throw new InvalidDataException("The source hierarchy and formal actor must have the same identity.");
                TextAsset nativeRestPose = asset == "Laevatain"
                    ? AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/EndfieldLocal/Laevatain/NativeRestPose.json")
                    : null;
                if (asset == "Laevatain" && nativeRestPose == null)
                    throw new InvalidDataException("Laevatain native rest-pose sidecar was not imported.");
                if (nativeRestPose != null) report.nativeRestPoseSource = AssetDatabase.GetAssetPath(nativeRestPose);
                if (repair)
                {
                    RepairPublishedMotions(asset, definition, report, nativeRestPose, prefab);
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>("Assets/EndfieldPreview/Viewer/" + asset + ".asset");
                    prefab = LoadActorPrefab(asset);
                    if (asset == "Laevatain")
                        nativeRestPose = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/EndfieldLocal/Laevatain/NativeRestPose.json");
                }
                report.characterId = definition.characterId;
                var motions = definition.motions.Where(m => m != null && m.IsPlayable
                    && (string.IsNullOrEmpty(motionFilter) || string.Equals(m.id, motionFilter, StringComparison.Ordinal))).ToArray();
                if (motions.Length == 0) throw new InvalidDataException("No playable motion matches the requested audit: " + motionFilter);
                report.synchronizedControllerStateCount = SynchronizeControllerStates(asset, definition, repair);
                report.motions = Check(prefab, motions, hierarchy, nativeRestPose, definition.characterId);

                string modelPath = "Assets/EndfieldLocal/" + asset + "/model.fbx";
                GameObject sourceModel = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (sourceModel == null) throw new InvalidDataException("Source model is missing: " + modelPath);
                else
                {
                    var instance = Object.Instantiate(prefab);
                    var sourceInstance = Object.Instantiate(sourceModel);
                    try { report.formalSkinning = EndfieldSkinningAudit.Inspect(instance, sourceInstance); }
                    finally { Object.DestroyImmediate(instance); Object.DestroyImmediate(sourceInstance); }
                }

                if (!string.IsNullOrEmpty(report.error)) return report;
            }
            catch (Exception error)
            {
                report.error = error.ToString();
                Debug.LogException(error);
            }
            return report;
        }

        static bool Passed(Report report) => string.IsNullOrEmpty(report.error) && report.motions != null
            && report.motions.Length > 0 && report.motions.All(m => m.publishedSkinError < .0005f
                && m.publishedWeightedBonePositionError < .0002f && m.publishedWeightedBoneMatrixError < .003f
                && m.convertedSkinError < .0005f)
            && report.formalSkinning != null && report.formalSkinning.valid;

        static void CreateLaevatainRestPoseSidecar()
        {
            const string evidencePath = "TestResults/AnimationSkinning/Laevatain/SourceHierarchy/prefab-evidence.json";
            const string sidecarPath = "Assets/EndfieldLocal/Laevatain/NativeRestPose.json";
            var evidence = JsonUtility.FromJson<PrefabEvidence>(File.ReadAllText(evidencePath));
            if (evidence.schema != "endfield-prefab-evidence-v1" || evidence.roots == null || evidence.nodes == null)
                throw new InvalidDataException("Laevatain prefab evidence cannot build the native rest-pose sidecar.");
            const string pathId = "2646101520071399814";
            var root = evidence.roots.Single(candidate => candidate.pathId == pathId);
            var nodes = evidence.nodes.Where(node => node.root == root.key).GroupBy(node => node.path, StringComparer.Ordinal)
                .Select(group =>
                {
                    PrefabNode[] candidates = group.ToArray();
                    if (candidates.Any(node => !SameTrs(candidates[0], node)))
                        throw new InvalidDataException("Conflicting native rest transforms share path " + group.Key);
                    return candidates[0];
                }).ToArray();
            PrefabNode rootNode = nodes.Single(node => node.path.Length == 0);
            if (rootNode.identity.name != "chr_0016_laevat_uimodel")
                throw new InvalidDataException("Laevatain native rest evidence has the wrong root identity.");
            var restPose = new NativeRestPose
            {
                schema = "zmd-animation-rest-pose-v1",
                characterId = "chr_0016_laevat",
                nodes = nodes.Select(node => new NativeRestNode
                {
                    path = node.path,
                    position = node.localPosition,
                    rotation = node.localRotation,
                    scale = node.localScale
                }).ToArray()
            };
            Directory.CreateDirectory(Path.GetDirectoryName(sidecarPath));
            File.WriteAllText(sidecarPath, JsonUtility.ToJson(restPose, true));
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (AssetDatabase.LoadAssetAtPath<TextAsset>(sidecarPath) == null)
                throw new InvalidDataException("Unity failed to import the Laevatain native rest-pose sidecar.");
        }

        [Serializable] sealed class ActorInput
        {
            public readonly string asset, hierarchy, pathId;
            public ActorInput(string asset, string hierarchy, string pathId = "")
            { this.asset = asset; this.hierarchy = hierarchy; this.pathId = pathId; }
        }

        [Serializable] sealed class BatchReport { public Report[] actors; }

        static void WriteReport<T>(string path, T report)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path, JsonUtility.ToJson(report, true));
        }
        static void RepairPublishedMotions(string asset, EndfieldCharacterDefinition definition, Report report,
            TextAsset nativeRestPose, GameObject actor)
        {
            var repaired = new List<string>();
            var needsHumanoidBake = new List<string>();
            var retained = new List<EndfieldMotionEntry>();
            foreach (EndfieldMotionEntry entry in definition.motions)
            {
                if (entry == null)
                {
                    retained.Add(null);
                    continue;
                }
                if (asset == "Yvonne" && (entry.id == "A_actor_yvonne_relax_loop" || entry.id == "A_actor_yvonne_relax_sp_02"))
                {
                    needsHumanoidBake.Add(entry.id);
                    continue;
                }
                if (entry == null || !entry.IsPlayable)
                {
                    retained.Add(entry);
                    continue;
                }

                AnimationClip source = AssetDatabase.LoadAssetAtPath<AnimationClip>(entry.source);
                string targetPath = AssetDatabase.GetAssetPath(entry.clip);
                if (source == null || string.IsNullOrEmpty(targetPath) || targetPath == entry.source)
                    throw new InvalidDataException("Raw source or separate converted asset is missing: " + entry.id);

                string targetGuid = AssetDatabase.AssetPathToGUID(targetPath);
                AnimationClip target = PublishToImportedBasis(source, targetPath,
                    nativeRestPose, definition.characterId, actor);
                if (AssetDatabase.AssetPathToGUID(targetPath) != targetGuid)
                    throw new InvalidDataException("Converted animation GUID changed during repair: " + targetPath);

                var sourceKeys = AnimationUtility.GetCurveBindings(source)
                    .Select(binding => binding.path + "\n" + binding.type.FullName + "\n" + binding.propertyName)
                    .OrderBy(key => key, StringComparer.Ordinal).ToArray();
                var targetKeys = AnimationUtility.GetCurveBindings(target)
                    .Select(binding => binding.path + "\n" + binding.type.FullName + "\n" + binding.propertyName)
                    .OrderBy(key => key, StringComparer.Ordinal).ToArray();
                bool sourceChannelsPreserved = sourceKeys.All(key => targetKeys.Contains(key, StringComparer.Ordinal));
                bool channelsMatch = nativeRestPose == null
                    ? sourceKeys.SequenceEqual(targetKeys, StringComparer.Ordinal)
                    : sourceChannelsPreserved;
                if (!channelsMatch)
                    throw new InvalidDataException("Converted animation added or removed source channels: " + entry.id);
                report.addedNativeRestCurveCount += targetKeys.Length - sourceKeys.Length;

                entry.clip = target;
                entry.bindingStatus = entry.bindingStatus.Split(';')[0] + (nativeRestPose == null
                    ? "; verified sparse imported-space conversion"
                    : "; verified imported-space conversion with native rest channels");
                retained.Add(entry);
                repaired.Add(entry.id);
            }

            definition.motions = retained.ToArray();
            EditorUtility.SetDirty(definition);

            report.repairedMotions = repaired.ToArray();
            report.motionsRequiringHumanoidBake = needsHumanoidBake.ToArray();
        }

        static int SynchronizeControllerStates(string asset, EndfieldCharacterDefinition definition, bool publish)
        {
            string controllerPath = asset == "Laevatain"
                ? "Assets/EndfieldLocal/Laevatain/Laevatain.controller"
                : "Assets/EndfieldLocal/" + asset + "/" + asset + "Formal.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null) throw new InvalidDataException("Formal AnimatorController is missing: " + controllerPath);
            var stateMachine = controller.layers[0].stateMachine;
            int synchronized = 0;
            foreach (EndfieldMotionEntry entry in definition.motions.Where(entry => entry != null && entry.IsPlayable))
            {
                var state = stateMachine.states.FirstOrDefault(candidate => candidate.state.motion == entry.clip).state
                    ?? stateMachine.states.FirstOrDefault(candidate => candidate.state.name == entry.clip.name).state;
                if (state == null)
                {
                    if (!publish) continue;
                    state = stateMachine.AddState(entry.clip.name);
                }
                if (publish)
                {
                    state.name = entry.clip.name;
                    state.motion = entry.clip;
                }
                if (state.name != entry.clip.name || state.motion != entry.clip)
                    throw new InvalidDataException("Animator state does not reference its published clip: " + entry.id);
                synchronized++;
            }
            int playableCount = definition.motions.Count(entry => entry != null && entry.IsPlayable);
            if (synchronized != playableCount)
                throw new InvalidDataException("Animator state count does not match the playable motion count: " + asset);
            if (publish)
            {
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
            }
            return synchronized;
        }

        static MotionProof[] Check(GameObject prefab, EndfieldMotionEntry[] motions,
            EndfieldSeraphIntegration.Hierarchy hierarchy, TextAsset nativeRestPose, string characterId)
        {
            var source = EndfieldSeraphIntegration.BuildSourceHierarchy(hierarchy);
            var rawPublished = InstantiateRestPose(prefab);
            var published = InstantiateRestPose(prefab);
            var converted = InstantiateRestPose(prefab);
            var reference = InstantiateRestPose(prefab);
            var bakedMeshes = new[] { new Mesh(), new Mesh(), new Mesh(), new Mesh() };
            try
            {
                var sourceNodes = Paths(source);
                var rawNodes = Paths(rawPublished);
                var publishedNodes = Paths(published);
                var convertedNodes = Paths(converted);
                var referenceNodes = Paths(reference);
                var common = sourceNodes.Keys.Intersect(publishedNodes.Keys, StringComparer.Ordinal).ToArray();
                var meshes = published.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var weightedPaths = new HashSet<string>(StringComparer.Ordinal);
                foreach (var mesh in meshes)
                {
                    if (mesh.bones.Any(b => b == null || !sourceNodes.ContainsKey(AnimationUtility.CalculateTransformPath(b, published.transform))))
                        throw new InvalidDataException("The source hierarchy must cover every weighted bone: " + mesh.name);
                    AddWeightedPaths(mesh, published.transform, weightedPaths);
                }
                var meshPaths = meshes.Select(m => AnimationUtility.CalculateTransformPath(m.transform, published.transform)).ToArray();
                var rawMeshes = meshPaths.Select(path => rawNodes[path].GetComponent<SkinnedMeshRenderer>()).ToArray();
                var convertedMeshes = meshPaths.Select(path => convertedNodes[path].GetComponent<SkinnedMeshRenderer>()).ToArray();
                var referenceMeshes = meshPaths.Select(path => referenceNodes[path].GetComponent<SkinnedMeshRenderer>()).ToArray();
                var sourceRest = Capture(sourceNodes.Values);
                var rawRest = Capture(rawNodes.Values);
                var publishedRest = Capture(publishedNodes.Values);
                var convertedRest = Capture(convertedNodes.Values);
                var referenceRest = Capture(referenceNodes.Values);
                var results = new List<MotionProof>();
                foreach (var motion in motions)
                {
                    sourceRest();
                    rawRest();
                    publishedRest();
                    convertedRest();
                    referenceRest();
                    var raw = AssetDatabase.LoadAssetAtPath<AnimationClip>(motion.source);
                    if (raw == null) throw new InvalidDataException("Native clip unavailable: " + motion.source);
                    var clip = ConvertToImportedBasis(raw, nativeRestPose, characterId, converted);
                    try
                    {
                        var sourceCurveKeys = AnimationUtility.GetCurveBindings(raw)
                            .Select(BindingKey).ToHashSet(StringComparer.Ordinal);
                        var publishedCurveKeys = AnimationUtility.GetCurveBindings(motion.clip)
                            .Select(BindingKey).ToHashSet(StringComparer.Ordinal);
                        var convertedCurveKeys = AnimationUtility.GetCurveBindings(clip)
                            .Select(BindingKey).ToHashSet(StringComparer.Ordinal);
                        var proof = new MotionProof
                        {
                            motion = motion.id,
                            sourceBindingCount = sourceCurveKeys.Count,
                            publishedBindingCount = publishedCurveKeys.Count,
                            convertedBindingCount = convertedCurveKeys.Count,
                            publishedRestChannels = publishedCurveKeys.Except(sourceCurveKeys).OrderBy(key => key, StringComparer.Ordinal).ToArray(),
                            convertedRestChannels = convertedCurveKeys.Except(sourceCurveKeys).OrderBy(key => key, StringComparer.Ordinal).ToArray()
                        };
                        foreach (float fraction in new[] { 0f, .07f, .233f, .419f, .637f, .811f, .991f })
                        {
                            sourceRest(); rawRest(); publishedRest(); convertedRest(); referenceRest();
                            float time = fraction * raw.length;
                            raw.SampleAnimation(source, time);
                            raw.SampleAnimation(rawPublished, time);
                            motion.clip.SampleAnimation(published, time);
                            clip.SampleAnimation(converted, time);
                            foreach (string path in common)
                            {
                                var src = sourceNodes[path];
                                var expected = SourceBasis * src.localToWorldMatrix * SourceBasis;
                                float baselineError = Vector3.Distance(expected.GetColumn(3), rawNodes[path].position);
                                if (baselineError > proof.publishedPositionError)
                                {
                                    proof.publishedPositionError = baselineError;
                                    proof.worstPublishedBone = path;
                                }
                                proof.publishedMatrixError = Mathf.Max(proof.publishedMatrixError, Difference(expected, rawNodes[path].localToWorldMatrix));
                                if (weightedPaths.Contains(path))
                                {
                                    float rawPositionError = Vector3.Distance(expected.GetColumn(3), rawNodes[path].position);
                                    float publishedPositionError = Vector3.Distance(expected.GetColumn(3), publishedNodes[path].position);
                                    if (rawPositionError > proof.rawWeightedBonePositionError) proof.rawWeightedBonePositionError = rawPositionError;
                                    if (publishedPositionError > proof.publishedWeightedBonePositionError)
                                    {
                                        proof.publishedWeightedBonePositionError = publishedPositionError;
                                        proof.worstWeightedBone = path;
                                        proof.expectedWorldPosition = expected.GetColumn(3);
                                        proof.actualWorldPosition = publishedNodes[path].position;
                                        proof.expectedLocalPosition = new Vector3(-src.localPosition.x, src.localPosition.y, -src.localPosition.z);
                                        proof.actualLocalPosition = publishedNodes[path].localPosition;
                                        proof.expectedLocalRotation = new Quaternion(-src.localRotation.x, src.localRotation.y,
                                            -src.localRotation.z, src.localRotation.w);
                                        proof.actualLocalRotation = publishedNodes[path].localRotation;
                                    }
                                    proof.publishedWeightedBoneMatrixError = Mathf.Max(proof.publishedWeightedBoneMatrixError,
                                        Difference(expected, publishedNodes[path].localToWorldMatrix));
                                }
                                proof.convertedPositionError = Mathf.Max(proof.convertedPositionError, Vector3.Distance(expected.GetColumn(3), convertedNodes[path].position));
                                proof.convertedMatrixError = Mathf.Max(proof.convertedMatrixError, Difference(expected, convertedNodes[path].localToWorldMatrix));
                                referenceNodes[path].SetLocalPositionAndRotation(SourceBasis.MultiplyPoint3x4(src.localPosition),
                                    new Quaternion(-src.localRotation.x, src.localRotation.y, -src.localRotation.z, src.localRotation.w));
                                referenceNodes[path].localScale = src.localScale;
                            }
                            for (int i = 0; i < meshes.Length; i++)
                            {
                                referenceMeshes[i].BakeMesh(bakedMeshes[0]);
                                rawMeshes[i].BakeMesh(bakedMeshes[1]);
                                meshes[i].BakeMesh(bakedMeshes[2]);
                                convertedMeshes[i].BakeMesh(bakedMeshes[3]);
                                var expected = bakedMeshes[0].vertices;
                                proof.rawSkinError = Mathf.Max(proof.rawSkinError, VertexError(expected, bakedMeshes[1].vertices));
                                proof.publishedSkinError = Mathf.Max(proof.publishedSkinError, VertexError(expected, bakedMeshes[2].vertices));
                                proof.convertedSkinError = Mathf.Max(proof.convertedSkinError, VertexError(expected, bakedMeshes[3].vertices));
                            }
                            proof.samples++;
                        }
                        proof.sourceWorstBoneChannels = AnimationUtility.GetCurveBindings(raw)
                            .Where(binding => binding.path == proof.worstWeightedBone).Select(BindingKey).ToArray();
                        proof.publishedWorstBoneChannels = AnimationUtility.GetCurveBindings(motion.clip)
                            .Where(binding => binding.path == proof.worstWeightedBone).Select(BindingKey).ToArray();
                        results.Add(proof);
                        Debug.Log("ZMD_NATIVE_POSE " + motion.id + " raw=" + proof.rawSkinError
                            + " published=" + proof.publishedSkinError + " converted=" + proof.convertedSkinError);
                    }
                    finally { Object.DestroyImmediate(clip); }
                }
                return results.ToArray();
            }
            finally
            {
                Object.DestroyImmediate(source); Object.DestroyImmediate(rawPublished); Object.DestroyImmediate(published);
                Object.DestroyImmediate(converted); Object.DestroyImmediate(reference);
                foreach (var mesh in bakedMeshes) Object.DestroyImmediate(mesh);
            }
        }

        static void AddWeightedPaths(SkinnedMeshRenderer renderer, Transform root, HashSet<string> paths)
        {
            var mesh = renderer.sharedMesh;
            if (mesh == null) throw new InvalidDataException("Skinned renderer has no mesh: " + renderer.name);
            var bones = renderer.bones;
            using (var counts = mesh.GetBonesPerVertex())
            using (var weights = mesh.GetAllBoneWeights())
            {
                if (counts.Length == 0 || weights.Length == 0)
                {
                    foreach (Transform bone in bones.Where(bone => bone != null))
                        paths.Add(AnimationUtility.CalculateTransformPath(bone, root));
                    return;
                }
                int cursor = 0;
                foreach (byte count in counts)
                for (int i = 0; i < count; i++)
                {
                    var weight = weights[cursor++];
                    if (weight.weight > 0f && weight.boneIndex < bones.Length && bones[weight.boneIndex] != null)
                        paths.Add(AnimationUtility.CalculateTransformPath(bones[weight.boneIndex], root));
                }
                if (cursor != weights.Length) throw new InvalidDataException("Mesh bone weight stream is inconsistent: " + renderer.name);
            }
        }

        static EndfieldSeraphIntegration.Hierarchy LoadHierarchy(string path, string pathId = "")
        {
            string json = File.ReadAllText(path);
            if (json.IndexOf("endfield-actor-source-hierarchy-v1", StringComparison.Ordinal) >= 0)
                return JsonUtility.FromJson<EndfieldSeraphIntegration.Hierarchy>(json);
            var prefab = JsonUtility.FromJson<PrefabEvidence>(json);
            if (prefab.schema != "endfield-prefab-evidence-v1" || prefab.nodes == null || prefab.nodes.Length == 0)
                throw new InvalidDataException("Require an audited source hierarchy or prefab evidence file.");
            var roots = prefab.roots ?? Array.Empty<PrefabRoot>();
            string requestedPathId = string.IsNullOrEmpty(pathId) ? OptionalArgument("-zmdPosePathId") : pathId;
            PrefabRoot[] selectedRoots = string.IsNullOrEmpty(requestedPathId)
                ? roots.Take(1).ToArray()
                : roots.Where(root => string.Equals(root.pathId, requestedPathId, StringComparison.Ordinal)).ToArray();
            if (selectedRoots.Length != 1) throw new InvalidDataException("Prefab evidence root PathID was absent or ambiguous.");
            string rootKey = selectedRoots[0].key;
            var selectedNodes = prefab.nodes.Where(node => node.root == rootKey).ToArray();
            var uniqueNodes = new List<PrefabNode>();
            foreach (var group in selectedNodes.GroupBy(node => node.path, StringComparer.Ordinal))
            {
                var candidates = group.ToArray();
                var first = candidates[0];
                if (candidates.Any(node => !SameTrs(first, node)))
                    throw new InvalidDataException("Ambiguous source rest transforms share the same hierarchy path: " + group.Key);
                uniqueNodes.Add(first);
            }
            const string suffix = "_uimodel";
            string root = uniqueNodes.Single(node => node.path.Length == 0).identity.name;
            if (!root.EndsWith(suffix, StringComparison.Ordinal)) throw new InvalidDataException("Require the original UI model root.");
            return new EndfieldSeraphIntegration.Hierarchy
            {
                schema = prefab.schema,
                characterId = root.Substring(0, root.Length - suffix.Length),
                nodes = uniqueNodes.Select(node => new EndfieldSeraphIntegration.Node
                {
                    path = node.path,
                    name = node.identity.name,
                    position = node.localPosition,
                    rotation = node.localRotation,
                    scale = node.localScale
                }).ToArray()
            };
        }

        static bool SameTrs(PrefabNode a, PrefabNode b) => a.localPosition.SequenceEqual(b.localPosition)
            && a.localRotation.SequenceEqual(b.localRotation) && a.localScale.SequenceEqual(b.localScale);

        static GameObject LoadActorPrefab(string asset)
        {
            string folder = "Assets/EndfieldLocal/" + asset + "/";
            return AssetDatabase.LoadAssetAtPath<GameObject>(folder + asset + "Formal.prefab")
                ?? AssetDatabase.LoadAssetAtPath<GameObject>(folder + asset + ".prefab");
        }

        static Dictionary<string, Transform> Paths(GameObject root) => root.GetComponentsInChildren<Transform>(true)
            .ToDictionary(t => AnimationUtility.CalculateTransformPath(t, root.transform), StringComparer.Ordinal);

        static GameObject InstantiateRestPose(GameObject prefab)
        {
            var instance = Object.Instantiate(prefab);
            foreach (Animator animator in instance.GetComponentsInChildren<Animator>(true))
                animator.enabled = false;
            return instance;
        }

        static Action Capture(IEnumerable<Transform> nodes)
        {
            var snapshot = nodes.Select(t => (node: t, position: t.localPosition, rotation: t.localRotation, scale: t.localScale)).ToArray();
            return () =>
            {
                foreach (var pose in snapshot)
                {
                    pose.node.SetLocalPositionAndRotation(pose.position, pose.rotation);
                    pose.node.localScale = pose.scale;
                }
            };
        }

        static float Difference(Matrix4x4 a, Matrix4x4 b)
        {
            float maximum = 0;
            for (int i = 0; i < 16; i++) maximum = Mathf.Max(maximum, Mathf.Abs(a[i] - b[i]));
            return maximum;
        }

        static float VertexError(Vector3[] a, Vector3[] b)
        {
            if (a.Length == 0 || a.Length != b.Length) throw new InvalidDataException("Mesh sampling did not preserve vertex count.");
            float maximum = 0;
            for (int i = 0; i < a.Length; i++)
            {
                float error = Vector3.Distance(a[i], b[i]);
                if (float.IsNaN(error) || float.IsInfinity(error)) throw new InvalidDataException("Nonfinite skin sample.");
                maximum = Mathf.Max(maximum, error);
            }
            return maximum;
        }

        static string BindingKey(EditorCurveBinding binding)
            => binding.path + "\n" + binding.type.FullName + "\n" + binding.propertyName;

        static AnimationClip ConvertToImportedBasis(AnimationClip source, TextAsset nativeRestPose,
            string characterId, GameObject actor)
        {
            Type adapter = ProductionAnimationBasisAdapter();
            string methodName = nativeRestPose == null ? "Convert" : "ConvertWithRest";
            System.Reflection.MethodInfo convert = adapter?.GetMethod(methodName, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (convert == null) throw new MissingMethodException("The production animation basis adapter is not loaded.");
            object[] arguments = nativeRestPose == null
                ? new object[] { source }
                : new object[] { source, nativeRestPose, characterId, actor };
            try { return (AnimationClip)convert.Invoke(null, arguments); }
            catch (System.Reflection.TargetInvocationException error) when (error.InnerException != null)
            { throw error.InnerException; }
        }

        static AnimationClip PublishToImportedBasis(AnimationClip source, string path, TextAsset nativeRestPose,
            string characterId, GameObject actor)
        {
            Type adapter = ProductionAnimationBasisAdapter();
            string methodName = nativeRestPose == null ? "Publish" : "PublishWithRest";
            System.Reflection.MethodInfo publish = adapter?.GetMethod(methodName, System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (publish == null) throw new MissingMethodException("The production animation basis publisher is not loaded.");
            object[] arguments = nativeRestPose == null
                ? new object[] { source, path }
                : new object[] { source, path, nativeRestPose, characterId, actor };
            try { return (AnimationClip)publish.Invoke(null, arguments); }
            catch (System.Reflection.TargetInvocationException error) when (error.InnerException != null)
            { throw error.InnerException; }
        }

        static Type ProductionAnimationBasisAdapter()
        {
            var assembly = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(candidate => candidate.GetName().Name == "HoShader.ZMD.Viewer.Editor");
            return assembly?.GetType("HoShader.ZMD.Viewer.Editor.EndfieldAnimationBasisAdapter", false);
        }

        static string Argument(string name)
        {
            var argv = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(argv, name);
            if (index < 0 || index + 1 >= argv.Length) throw new ArgumentException("Missing " + name);
            return argv[index + 1];
        }

        static string OptionalArgument(string name)
        {
            var argv = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(argv, name);
            return index >= 0 && index + 1 < argv.Length ? argv[index + 1] : string.Empty;
        }
    }
}
