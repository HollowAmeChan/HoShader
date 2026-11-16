using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static partial class EndfieldSeraphIntegration
    {
        [Serializable] sealed class NativeMotion { public string name, asset, source, cab, pathId, sha256; public long bytes; }
        [Serializable] sealed class MotionInventory { public string schema, reportSha256; public NativeMotion[] motions; }
        [Serializable] sealed class MotionResult
        {
            public string name, status, sourceSha256, outputSha256, error;
            public int sourceBindings, convertedBindings, sampledPoses;
            public float duration, maximumPosePositionError, maximumPoseMatrixError, maximumVertexTravel;
            public Bounds maximumBounds;
            public string[] dynamicRootChannels, preservedControlChannels;
        }
        [Serializable] sealed class MotionReport
        {
            public string schema = "endfield-seraph-native-motion-integration-v1", utc, error;
            public string boundary = "Original Transform curves, exact actor-local basis and typed original Animator control curves. Weapon mesh/FX and MC1 consumers remain separate. Dynamic abstract root motion is explicitly withheld until its runtime policy is verified. Audio events remain source evidence and are not called by the viewer.";
            public bool passed;
            public int sourceMotions, playableMotions;
            public List<MotionResult> motions = new List<MotionResult>();
        }

        public static void ImportMotions()
        {
            string output = Output + "/Motions"; Directory.CreateDirectory(output);
            var report = new MotionReport { utc = DateTime.UtcNow.ToString("o") };
            GameObject source = null, target = null;
            var generated = new List<AnimationClip>();
            try
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                var inventory = JsonUtility.FromJson<MotionInventory>(File.ReadAllText(Source + "/raw-motion-provenance.json"));
                if (inventory.schema != "endfield-local-native-motion-staging-v1" || inventory.motions?.Length != 25)
                    throw new InvalidDataException("Require the completed, resolved 25-motion source inventory.");
                var hierarchy = JsonUtility.FromJson<Hierarchy>(File.ReadAllText(Source + "/source-hierarchy.json"));
                source = BuildSourceHierarchy(hierarchy);
                target = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Source + "/SeraphMaterialCandidate.prefab"));
                target.name = "chr_0011_seraph_uimodel";
                var sourceRest = Snapshot(source); var targetRest = Snapshot(target);
                var c = Matrix4x4.Scale(new Vector3(-1, 1, -1));
                var targetNodes = target.GetComponentsInChildren<Transform>(true).ToDictionary(t => AnimationUtility.CalculateTransformPath(t, target.transform));
                var sourceNodes = source.GetComponentsInChildren<Transform>(true).ToDictionary(t => AnimationUtility.CalculateTransformPath(t, source.transform));
                report.sourceMotions = inventory.motions.Length;
                var entries = new List<EndfieldMotionEntry>();
                foreach (var item in inventory.motions.OrderBy(m => m.name))
                {
                    var row = new MotionResult { name = item.name, sourceSha256 = item.sha256 }; report.motions.Add(row);
                    string rawPath = Source + "/" + item.asset;
                    if (HashFile(rawPath) != item.sha256) throw new InvalidDataException("Staged original clip changed: " + item.name);
                    var raw = AssetDatabase.LoadAssetAtPath<AnimationClip>(rawPath);
                    if (raw == null) throw new InvalidDataException("Native animation failed to import: " + rawPath);
                    row.duration = raw.length;
                    var rawBindings = AnimationUtility.GetCurveBindings(raw); row.sourceBindings = rawBindings.Length;
                    row.dynamicRootChannels = rawBindings.Where(b => b.type == typeof(Animator) && (b.propertyName.StartsWith("Root") || b.propertyName.StartsWith("Motion")))
                        .Where(b => { var keys = AnimationUtility.GetEditorCurve(raw, b).keys; return keys.Max(k => k.value) - keys.Min(k => k.value) > .000001f; })
                        .Select(b => b.propertyName).ToArray();
                    row.preservedControlChannels = rawBindings.Where(b => b.type == typeof(Animator) && b.propertyName.StartsWith("typetree_")).Select(b => b.propertyName).ToArray();
                    if (row.dynamicRootChannels.Length > 0)
                    { row.status = "withheld-dynamic-abstract-root-motion"; continue; }
                    var clip = ConvertNativeBasis(raw, hierarchy); generated.Add(clip);
                    row.convertedBindings = AnimationUtility.GetCurveBindings(clip).Length;
                    var beforeVertices = new Dictionary<SkinnedMeshRenderer, Vector3[]>();
                    bool firstBounds = true;
                    foreach (float fraction in new[] { 0f, .073f, .217f, .371f, .513f, .677f, .829f, .947f, .999f })
                    {
                        Restore(sourceRest); Restore(targetRest);
                        float time = raw.length * fraction; raw.SampleAnimation(source, time); clip.SampleAnimation(target, time);
                        foreach (var pair in sourceNodes)
                        {
                            var expected = c * pair.Value.localToWorldMatrix * c; var actual = targetNodes[pair.Key];
                            row.maximumPosePositionError = Mathf.Max(row.maximumPosePositionError, Vector3.Distance(expected.GetColumn(3), actual.position));
                            for (int j = 0; j < 16; j++) row.maximumPoseMatrixError = Mathf.Max(row.maximumPoseMatrixError, Mathf.Abs(expected[j] - actual.localToWorldMatrix[j]));
                        }
                        foreach (var renderer in target.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        {
                            var baked = new Mesh(); renderer.BakeMesh(baked); var vertices = baked.vertices;
                            if (!beforeVertices.TryGetValue(renderer, out var initial)) beforeVertices.Add(renderer, initial = vertices);
                            for (int v = 0; v < vertices.Length; v++)
                            {
                                var point = renderer.transform.TransformPoint(vertices[v]);
                                if (!Finite(point)) throw new InvalidDataException("Non-finite native skin: " + item.name);
                                if (firstBounds) { row.maximumBounds = new Bounds(point, Vector3.zero); firstBounds = false; }
                                else row.maximumBounds.Encapsulate(point);
                                row.maximumVertexTravel = Mathf.Max(row.maximumVertexTravel, Vector3.Distance(initial[v], vertices[v]));
                            }
                            Object.DestroyImmediate(baked);
                        }
                        row.sampledPoses++;
                    }
                    if (row.maximumPosePositionError > .00001f || row.maximumPoseMatrixError > .00002f || row.maximumVertexTravel < .00001f
                        || row.maximumBounds.size.y < .5f || row.maximumBounds.size.y > 3f || row.maximumBounds.size.x > 5f || row.maximumBounds.size.z > 5f)
                        throw new InvalidDataException("Native clip basis/skin validation failed: " + item.name);
                    bool loop = item.name.EndsWith("_loop") || item.name.Contains("_uiteam_idle_");
                    var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = loop; AnimationUtility.SetAnimationClipSettings(clip, settings);
                    entries.Add(new EndfieldMotionEntry { id = item.name, displayName = item.name.Replace("A_actor_seraph_", ""),
                        category = item.name.Contains("_uiteam_") ? "Team" : item.name.Contains("_relax_") ? "Relax" : item.name.Contains("gacha") ? "Gacha" : "Overview",
                        clip = clip, loop = loop, source = rawPath,
                        provenance = "Native build 20261016_66da2b09; " + item.cab + ":" + item.pathId + "; SHA256=" + item.sha256,
                        bindingStatus = "verified-native-transform-basis-and-skin; typed controls preserved; attachment/FX/MC1 consumers separate" });
                    row.status = "verified-native-transform-basis-and-skin";
                    Debug.Log("SERAPH_NATIVE_MOTION_VALIDATED " + item.name + " poses=" + row.sampledPoses);
                }
                if (entries.Count < 20) throw new InvalidDataException("Unexpectedly few native motions passed; no profile publication.");
                // Publish only after the complete non-root-motion candidate batch passes.
                string destination = Source + "/Motions"; Directory.CreateDirectory(destination); AssetDatabase.Refresh();
                foreach (var entry in entries)
                {
                    string path = destination + "/" + entry.clip.name + ".anim";
                    var asset = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                    if (asset != null) { EditorUtility.CopySerialized(entry.clip, asset); EditorUtility.SetDirty(asset); }
                    else { asset = Object.Instantiate(entry.clip); AssetDatabase.CreateAsset(asset, path); }
                    entry.clip = asset;
                }
                string controllerPath = Source + "/Seraph.controller";
                var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) ?? AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
                foreach (string parameter in new[] { "WeaponHide", "MagicaClothWeight", "StaticWeaponHide" })
                    if (!controller.parameters.Any(p => p.name == parameter)) controller.AddParameter(parameter, AnimatorControllerParameterType.Float);
                var stateMachine = controller.layers[0].stateMachine;
                foreach (var entry in entries)
                {
                    var state = stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == entry.clip.name) ?? stateMachine.AddState(entry.clip.name);
                    state.motion = entry.clip; state.writeDefaultValues = true;
                    if (entry.id == "A_actor_seraph_ui_overview_loop") stateMachine.defaultState = state;
                }
                string avatarPath = Source + "/SeraphAvatar.asset";
                var avatar = AssetDatabase.LoadAssetAtPath<Avatar>(avatarPath);
                if (avatar == null)
                {
                    avatar = AvatarBuilder.BuildGenericAvatar(target, ""); avatar.name = "Seraph original hierarchy Generic";
                    if (!avatar.isValid) throw new InvalidDataException("Source hierarchy did not produce a valid Generic avatar.");
                    AssetDatabase.CreateAsset(avatar, avatarPath);
                }
                // BuildGenericAvatar may create/remove a temporary Animator internally.
                // Resolve the live component only after that native operation completes.
                var animator = target.GetComponent<Animator>();
                if (animator == null) animator = target.AddComponent<Animator>();
                animator.avatar = avatar; animator.runtimeAnimatorController = controller; animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Restore(targetRest); PrefabUtility.SaveAsPrefabAsset(target, Source + "/Seraph.prefab");
                string definitionPath = "Assets/EndfieldPreview/Viewer/Seraph.asset";
                var definition = AssetDatabase.LoadAssetAtPath<EndfieldCharacterDefinition>(definitionPath);
                if (definition == null) { definition = ScriptableObject.CreateInstance<EndfieldCharacterDefinition>(); AssetDatabase.CreateAsset(definition, definitionPath); }
                definition.characterId = "chr_0011_seraph"; definition.displayName = "赛希 / Seraph"; definition.height = 1.78f;
                definition.sourceEvidence = inventory.reportSha256 + "; " + report.boundary; definition.motions = entries.OrderBy(e => e.id == "A_actor_seraph_ui_overview_loop" ? 0 : 1).ThenBy(e => e.id).ToArray();
                EditorUtility.SetDirty(definition); EditorUtility.SetDirty(controller); AssetDatabase.SaveAssets();
                foreach (var entry in entries) report.motions.Single(r => r.name == entry.id).outputSha256 = HashFile(AssetDatabase.GetAssetPath(entry.clip));
                report.playableMotions = entries.Count; report.passed = true;
            }
            catch (Exception e) { report.error = e.ToString(); Debug.LogException(e); }
            finally
            {
                foreach (var clip in generated) if (clip != null) Object.DestroyImmediate(clip);
                if (source != null) Object.DestroyImmediate(source); if (target != null) Object.DestroyImmediate(target);
                File.WriteAllText(output + "/native-motions.json", JsonUtility.ToJson(report, true));
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }
        static bool Finite(Vector3 v) => !(float.IsNaN(v.x) || float.IsInfinity(v.x) || float.IsNaN(v.y) || float.IsInfinity(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.z));
        static string HashFile(string path) { using var stream = File.OpenRead(path); using var sha = SHA256.Create(); return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
    }
}
