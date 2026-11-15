using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Explicit local migration repair, never an automatic package initializer.</summary>
    public static class EndfieldMovedPackageRepair
    {
        [Serializable] sealed class Script { public string path, beforeType, afterType; }
        [Serializable] sealed class Report { public string utc, error; public bool passed; public List<Script> scripts = new List<Script>(); }
        [Serializable] sealed class ShaderGraphGuard { public string path, expectedType, actualType; public bool valid; }
        [Serializable] sealed class ShaderGraphAsset { public string name, type, status; public bool mainAsset, shaderHasError; }
        [Serializable] sealed class ShaderGraphEntry
        {
            public string path, error;
            public bool isSubGraph, importCompleted, passed;
            public int shaderCount, subGraphAssetCount, loggedErrors, dependencyOrder;
            public string[] assetDatabaseDependencies, sourceGuidDependencies, orderedDependencies;
            public List<ShaderGraphAsset> assets = new List<ShaderGraphAsset>();
        }
        [Serializable] sealed class ShaderGraphLog { public string path, type, message, stack; }
        [Serializable] sealed class ShaderGraphReport
        {
            public string schema = "zmd-official-shadergraph-repair-v2";
            public string utc, unity, project, error;
            public bool guardsPassed, completed, passed;
            public int requestedGraphs, importedGraphs, failedGraphs, requestedSubGraphs, importedSubGraphs, failedSubGraphs, loggedErrors;
            public string scope = "Explicit direct reimports of official URP / ShaderGraph .shadersubgraph files in dependency order, then .shadergraph files. No model, animation, material, or scene imports are requested; Unity may resolve graph dependencies.";
            public string subGraphDependencyPolicy = "Union of AssetDatabase direct dependencies and source GUID references matching registered official subgraphs; deterministic dependencies-first topological order, cycles fail closed.";
            public List<ShaderGraphGuard> guards = new List<ShaderGraphGuard>();
            public List<ShaderGraphEntry> subGraphs = new List<ShaderGraphEntry>();
            public List<ShaderGraphEntry> graphs = new List<ShaderGraphEntry>();
            public List<ShaderGraphLog> logs = new List<ShaderGraphLog>();
        }
        public static void Run()
        {
            var report = new Report { utc = DateTime.UtcNow.ToString("o") };
            const string output = "TestResults/MovedPackageRepair";
            Directory.CreateDirectory(output);
            try
            {
                string[] paths = AssetDatabase.GetAllAssetPaths().Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase)
                    && (p.StartsWith("Packages/com.unity.render-pipelines.", StringComparison.Ordinal)
                        || p.StartsWith("Packages/com.unity.shadergraph/", StringComparison.Ordinal))).ToArray();
                foreach (string path in paths)
                {
                    var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                    if (script != null) report.scripts.Add(new Script { path = path, beforeType = script.GetClass()?.AssemblyQualifiedName });
                }
                // Rebuild only the moved official packages' script/import metadata;
                // this does not reimport the user's eight GB of derived animation YAML.
                foreach (string path in paths) AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                foreach (string path in AssetDatabase.GetAllAssetPaths().Where(p => p.EndsWith(".scenetemplate", StringComparison.OrdinalIgnoreCase)))
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                foreach (var entry in report.scripts)
                    entry.afterType = AssetDatabase.LoadAssetAtPath<MonoScript>(entry.path)?.GetClass()?.AssemblyQualifiedName;
                report.passed = report.scripts.Where(s => s.path.EndsWith("/URPBasicScenePipeline.cs", StringComparison.Ordinal)
                    || s.path.EndsWith("/UniversalMetadata.cs", StringComparison.Ordinal)
                    || s.path.EndsWith("/UniversalRenderPipelineRuntimeShaders.cs", StringComparison.Ordinal))
                    .All(s => !string.IsNullOrWhiteSpace(s.afterType));
                if (!report.passed) report.error = "Force reimport did not restore the required official MonoScript-to-type mappings; this probe is not a successful repair.";
            }
            catch (Exception e) { report.error = e.ToString(); Debug.LogException(e); }
            File.WriteAllText(Path.Combine(output, "package-script-types.json"), JsonUtility.ToJson(report, true));
            if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
        }

        /// <summary>Explicit repair of graph artifacts produced while physical paths were shadowed by the outer local package.</summary>
        public static void RunShaderGraphRepair()
        {
            const string output = "TestResults/MovedPackageRepair/shadergraph-repair.json";
            var report = new ShaderGraphReport { utc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion, project = Path.GetFullPath(".") };
            var logGate = new object();
            string activePath = null;
            Application.LogCallback capture = (message, stack, type) =>
            {
                if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert && type != LogType.Warning) return;
                lock (logGate)
                    report.logs.Add(new ShaderGraphLog { path = activePath, type = type.ToString(), message = message, stack = stack });
            };
            Application.logMessageReceivedThreaded += capture;
            try
            {
                report.guards.Add(CheckShaderGraphGuard("Packages/com.unity.render-pipelines.universal/Editor/SceneTemplates/URPBasicScenePipeline.cs", "UnityEditor.Rendering.Universal.URPBasicScenePipeline"));
                report.guards.Add(CheckShaderGraphGuard("Packages/com.unity.render-pipelines.universal/Editor/ShaderGraph/UniversalMetadata.cs", "UnityEditor.Rendering.Universal.ShaderGraph.UniversalMetadata"));
                report.guards.Add(CheckShaderGraphGuard("Packages/com.unity.render-pipelines.core/Runtime/RenderPipeline/RenderPipelineResources.cs", "UnityEngine.Rendering.RenderPipelineResources"));
                report.guardsPassed = report.guards.Count == 3 && report.guards.All(guard => guard.valid);
                if (!report.guardsPassed) throw new InvalidOperationException("Official MonoScript-to-class identity guards failed. No ShaderGraph reimport was requested.");

                string[] officialPaths = AssetDatabase.GetAllAssetPaths().Where(IsOfficialShaderGraphPath)
                    .OrderBy(path => path, StringComparer.Ordinal).ToArray();
                string[] subGraphPaths = officialPaths.Where(path => path.EndsWith(".shadersubgraph", StringComparison.OrdinalIgnoreCase)).ToArray();
                string[] paths = officialPaths.Where(path => path.EndsWith(".shadergraph", StringComparison.OrdinalIgnoreCase)).ToArray();
                report.requestedSubGraphs = subGraphPaths.Length;
                report.requestedGraphs = paths.Length;
                if (paths.Length == 0) throw new InvalidOperationException("No official URP / ShaderGraph .shadergraph paths were found.");
                if (subGraphPaths.Length == 0) throw new InvalidOperationException("No official URP / ShaderGraph .shadersubgraph paths were found.");
                report.subGraphs = OrderSubGraphs(subGraphPaths);
                foreach (ShaderGraphEntry entry in report.subGraphs)
                {
                    lock (logGate) activePath = entry.path;
                    ReimportGraph(entry);
                }
                foreach (string path in paths)
                {
                    var entry = new ShaderGraphEntry { path = path, dependencyOrder = report.graphs.Count };
                    report.graphs.Add(entry);
                    lock (logGate) activePath = path;
                    ReimportGraph(entry);
                }
                report.completed = true;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                Application.logMessageReceivedThreaded -= capture;
                lock (logGate)
                {
                    activePath = null;
                    report.loggedErrors = report.logs.Count(IsShaderGraphError);
                    foreach (ShaderGraphEntry entry in report.subGraphs.Concat(report.graphs))
                    {
                        entry.loggedErrors = report.logs.Count(log => log.path == entry.path && IsShaderGraphError(log));
                        entry.passed = entry.importCompleted && string.IsNullOrEmpty(entry.error) && entry.loggedErrors == 0;
                    }
                    report.importedGraphs = report.graphs.Count(entry => entry.importCompleted);
                    report.failedGraphs = report.graphs.Count(entry => !entry.passed);
                    report.importedSubGraphs = report.subGraphs.Count(entry => entry.importCompleted);
                    report.failedSubGraphs = report.subGraphs.Count(entry => !entry.passed);
                    report.passed = report.guardsPassed && report.completed && string.IsNullOrEmpty(report.error)
                        && report.requestedGraphs > 0 && report.graphs.Count == report.requestedGraphs
                        && report.requestedSubGraphs > 0 && report.subGraphs.Count == report.requestedSubGraphs
                        && report.failedGraphs == 0 && report.failedSubGraphs == 0 && report.loggedErrors == 0;
                    Directory.CreateDirectory(Path.GetDirectoryName(output));
                    File.WriteAllText(output, JsonUtility.ToJson(report, true));
                }
                Debug.Log("ZMD_SHADERGRAPH_REPAIR " + (report.passed ? "PASS" : "FAIL") + " graphs=" + report.importedGraphs
                    + "/" + report.requestedGraphs + " subGraphs=" + report.importedSubGraphs + "/" + report.requestedSubGraphs
                    + " failed=" + (report.failedGraphs + report.failedSubGraphs) + " loggedErrors=" + report.loggedErrors);
                if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static bool IsOfficialShaderGraphPath(string path) => path.StartsWith("Packages/com.unity.render-pipelines.universal/", StringComparison.Ordinal)
            || path.StartsWith("Packages/com.unity.shadergraph/", StringComparison.Ordinal);

        static List<ShaderGraphEntry> OrderSubGraphs(string[] paths)
        {
            var entries = paths.ToDictionary(path => path, path => new ShaderGraphEntry { path = path, isSubGraph = true }, StringComparer.Ordinal);
            var guidPaths = paths.ToDictionary(path => AssetDatabase.AssetPathToGUID(path), path => path, StringComparer.OrdinalIgnoreCase);
            var packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().ToDictionary(package => package.name, package => package.resolvedPath, StringComparer.Ordinal);
            foreach (ShaderGraphEntry entry in entries.Values)
            {
                entry.assetDatabaseDependencies = AssetDatabase.GetDependencies(entry.path, false)
                    .Where(path => path != entry.path && entries.ContainsKey(path)).Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal).ToArray();
                string[] parts = entry.path.Split('/');
                string physicalPath = Path.Combine(packages[parts[1]], string.Join("/", parts.Skip(2)));
                // Corrupt imported artifacts may omit dependency metadata. Match source GUIDs
                // against the exact known subgraph meta identities as an independent fallback.
                var sourceDependencies = new HashSet<string>(StringComparer.Ordinal);
                foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(physicalPath), @"(?i)(?<![0-9a-f])[0-9a-f]{32}(?![0-9a-f])"))
                    if (guidPaths.TryGetValue(match.Value, out string dependency) && dependency != entry.path) sourceDependencies.Add(dependency);
                entry.sourceGuidDependencies = sourceDependencies.OrderBy(path => path, StringComparer.Ordinal).ToArray();
                entry.orderedDependencies = entry.assetDatabaseDependencies.Concat(entry.sourceGuidDependencies)
                    .Distinct(StringComparer.Ordinal).OrderBy(path => path, StringComparer.Ordinal).ToArray();
            }
            var ordered = new List<ShaderGraphEntry>();
            var state = new Dictionary<string, int>(StringComparer.Ordinal);
            var stack = new List<string>();
            Action<string> visit = null;
            visit = path =>
            {
                if (state.TryGetValue(path, out int current))
                {
                    if (current == 1) throw new InvalidOperationException("Official subgraph dependency cycle: " + string.Join(" -> ", stack.Concat(new[] { path })));
                    return;
                }
                state[path] = 1;
                stack.Add(path);
                foreach (string dependency in entries[path].orderedDependencies) visit(dependency);
                stack.RemoveAt(stack.Count - 1);
                state[path] = 2;
                entries[path].dependencyOrder = ordered.Count;
                ordered.Add(entries[path]);
            };
            foreach (string path in paths.OrderBy(path => path, StringComparer.Ordinal)) visit(path);
            return ordered;
        }

        static void ReimportGraph(ShaderGraphEntry entry)
        {
            try
            {
                AssetDatabase.ImportAsset(entry.path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                entry.importCompleted = true;
                UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(entry.path);
                foreach (UnityEngine.Object asset in assets ?? Array.Empty<UnityEngine.Object>())
                {
                    if (asset == null) { entry.assets.Add(new ShaderGraphAsset { status = "null" }); continue; }
                    var observed = new ShaderGraphAsset { name = asset.name, type = asset.GetType().AssemblyQualifiedName,
                        status = "loaded", mainAsset = AssetDatabase.IsMainAsset(asset) };
                    if (asset is Shader shader) { entry.shaderCount++; observed.shaderHasError = ShaderUtil.ShaderHasError(shader); }
                    if (asset.GetType().FullName == "UnityEditor.ShaderGraph.SubGraphAsset") entry.subGraphAssetCount++;
                    entry.assets.Add(observed);
                }
                if (entry.assets.Count == 0) entry.error = "LoadAllAssetsAtPath returned no assets.";
                else if (entry.isSubGraph && entry.subGraphAssetCount == 0) entry.error = "The imported subgraph has no loadable SubGraphAsset.";
                else if (!entry.isSubGraph && entry.shaderCount == 0) entry.error = "The imported graph has no loadable Shader asset.";
                else if (entry.assets.Any(asset => asset.status != "loaded" || asset.shaderHasError))
                    entry.error = "At least one graph subasset is null or its Shader reports an error.";
            }
            catch (Exception error) { entry.error = error.ToString(); Debug.LogException(error); }
        }

        static ShaderGraphGuard CheckShaderGraphGuard(string path, string expectedType)
        {
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            Type actual = script != null ? script.GetClass() : null;
            return new ShaderGraphGuard { path = path, expectedType = expectedType,
                actualType = actual?.AssemblyQualifiedName, valid = actual != null && actual.FullName == expectedType };
        }

        static bool IsShaderGraphError(ShaderGraphLog log) => log.type == LogType.Error.ToString()
            || log.type == LogType.Exception.ToString() || log.type == LogType.Assert.ToString();
    }
}
