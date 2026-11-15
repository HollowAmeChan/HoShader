using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.PackageManager;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Read-only path / MonoScript identity evidence. Nulls are observations, not a passing repair.</summary>
    public static class EndfieldPackageIdentityProbe
    {
        [Serializable] public sealed class PackageIdentity
        {
            public string name, source, assetPath, resolvedPath;
        }

        [Serializable] public sealed class Entry
        {
            public string label, logicalPath, expectedType, physicalPath, logicalFromPhysical, physicalRoundTrip;
            public bool scriptLoaded, compiledTypeExists, compiledTypeAbstract, compiledTypeIsScriptableObject;
            public string monoScriptClass, monoScriptAssembly, compilationAssemblyLogical, compilationAssemblyAbsolute;
            public string compiledType, compiledAssemblyLocation, scriptCreatedFromMenu;
            public PackageIdentity registeredPackage, packageLogical, packageAbsolute, packagePhysicalLogical;
            public string reverseStatus, reverseScriptPath, reverseScriptClass, reverseScriptAssembly;
            public bool temporaryObjectDestroyed;
            public List<string> errors = new List<string>();
        }

        [Serializable] public sealed class Report
        {
            public string schema = "zmd-package-identity-probe-v1";
            public string utc, unity, project, error;
            public bool completed;
            public int loadedScripts, unresolvedScriptClasses;
            public string scope = "Path and script identity evidence only. No repair, saved asset write, scene change, reimport, or health/pass verdict.";
            public List<Entry> entries = new List<Entry>();
        }

        static readonly BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly BindingFlags StaticMembers = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Run()
        {
            const string output = "TestResults/PackageIdentityProbe/package-identity.json";
            var report = new Report { utc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion, project = Path.GetFullPath(".") };
            int exitCode = 1;
            try
            {
                report.entries.Add(InspectSafely("Assets MonoBehaviour", "Assets/EndfieldMc1Preview.cs", "HoShader.ZMD.Tests.EndfieldMc1Preview"));
                report.entries.Add(InspectSafely("Local viewer MonoBehaviour", "Packages/com.hoshader.zmd-viewer/Runtime/EndfieldViewerController.cs", "HoShader.ZMD.Viewer.EndfieldViewerController"));
                report.entries.Add(InspectSafely("Local viewer ScriptableObject", "Packages/com.hoshader.zmd-viewer/Runtime/EndfieldCharacterDefinition.cs", "HoShader.ZMD.Viewer.EndfieldCharacterDefinition"));
                report.entries.Add(InspectSafely("Official URP scene pipeline", "Packages/com.unity.render-pipelines.universal/Editor/SceneTemplates/URPBasicScenePipeline.cs", "UnityEditor.Rendering.Universal.URPBasicScenePipeline"));
                report.entries.Add(InspectSafely("Official URP metadata", "Packages/com.unity.render-pipelines.universal/Editor/ShaderGraph/UniversalMetadata.cs", "UnityEditor.Rendering.Universal.ShaderGraph.UniversalMetadata"));
                report.entries.Add(InspectSafely("Official Core resource base", "Packages/com.unity.render-pipelines.core/Runtime/RenderPipeline/RenderPipelineResources.cs", "UnityEngine.Rendering.RenderPipelineResources"));
                report.loadedScripts = report.entries.Count(entry => entry.scriptLoaded);
                report.unresolvedScriptClasses = report.entries.Count(entry => entry.scriptLoaded && string.IsNullOrEmpty(entry.monoScriptClass));
                report.completed = true;
                exitCode = 0;
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); }
            finally
            {
                Directory.CreateDirectory(Path.GetDirectoryName(output));
                File.WriteAllText(output, JsonUtility.ToJson(report, true));
                Debug.Log("ZMD_PACKAGE_IDENTITY_PROBE_WRITTEN completed=" + report.completed + " loaded=" + report.loadedScripts
                    + " unresolved=" + report.unresolvedScriptClasses + " (evidence only; no pass verdict)");
                if (Application.isBatchMode) EditorApplication.Exit(exitCode);
            }
        }

        static Entry InspectSafely(string label, string logicalPath, string expectedType)
        {
            try { return Inspect(label, logicalPath, expectedType); }
            catch (Exception error)
            {
                var entry = new Entry { label = label, logicalPath = logicalPath, expectedType = expectedType };
                entry.errors.Add("Entry inspection: " + error);
                return entry;
            }
        }

        static Entry Inspect(string label, string logicalPath, string expectedType)
        {
            var entry = new Entry { label = label, logicalPath = logicalPath, expectedType = expectedType };
            entry.packageLogical = Package(logicalPath, "FindForAssetPath(logical)", entry);
            if (logicalPath.StartsWith("Packages/", StringComparison.Ordinal))
            {
                string[] parts = logicalPath.Split('/');
                PackageInfo registered = PackageInfo.GetAllRegisteredPackages().FirstOrDefault(package => package.name == parts[1]);
                entry.registeredPackage = Identity(registered);
                // Resolve by explicit package name independently of the path lookup being diagnosed.
                if (registered == null) throw new InvalidOperationException("Package is not registered: " + parts[1]);
                entry.physicalPath = Path.GetFullPath(Path.Combine(registered.resolvedPath, string.Join("/", parts.Skip(2))));
            }
            else entry.physicalPath = Path.GetFullPath(logicalPath);
            entry.packageAbsolute = Package(entry.physicalPath, "FindForAssetPath(absolute)", entry);
            entry.logicalFromPhysical = Observe(() => FilePath("GetLogicalPath", entry.physicalPath), "FileUtil.GetLogicalPath(absolute)", entry);
            entry.physicalRoundTrip = Observe(() => FilePath("GetPhysicalPath", logicalPath), "FileUtil.GetPhysicalPath(logical)", entry);
            if (!string.IsNullOrEmpty(entry.logicalFromPhysical))
                entry.packagePhysicalLogical = Package(entry.logicalFromPhysical, "FindForAssetPath(logicalFromPhysical)", entry);
            entry.compilationAssemblyLogical = Observe(() => CompilationPipeline.GetAssemblyNameFromScriptPath(logicalPath), "CompilationPipeline(logical)", entry);
            entry.compilationAssemblyAbsolute = Observe(() => CompilationPipeline.GetAssemblyNameFromScriptPath(entry.physicalPath), "CompilationPipeline(absolute)", entry);

            MonoScript script = null;
            Observe(() => { script = AssetDatabase.LoadAssetAtPath<MonoScript>(logicalPath); return script != null ? "loaded" : null; }, "LoadAssetAtPath<MonoScript>", entry);
            entry.scriptLoaded = script != null;
            if (script != null)
            {
                entry.monoScriptClass = Observe(() => script.GetClass()?.AssemblyQualifiedName, "MonoScript.GetClass", entry);
                entry.monoScriptAssembly = Observe(() => MonoScriptValue(script, "GetAssemblyName"), "MonoScript.GetAssemblyName", entry);
                entry.scriptCreatedFromMenu = Observe(() => MonoScriptValue(script, "GetScriptTypeWasJustCreatedFromComponentMenu"), "MonoScript.GetScriptTypeWasJustCreatedFromComponentMenu", entry);
            }
            Type type = AppDomain.CurrentDomain.GetAssemblies().Select(assembly => assembly.GetType(expectedType, false)).FirstOrDefault(candidate => candidate != null);
            entry.compiledTypeExists = type != null;
            if (type == null) { entry.reverseStatus = "not attempted: compiled type absent"; return entry; }
            entry.compiledType = type.AssemblyQualifiedName;
            entry.compiledAssemblyLocation = Observe(() => type.Assembly.Location, "Compiled assembly location", entry);
            entry.compiledTypeAbstract = type.IsAbstract;
            entry.compiledTypeIsScriptableObject = typeof(ScriptableObject).IsAssignableFrom(type);
            if (!entry.compiledTypeIsScriptableObject) { entry.reverseStatus = "not attempted: type is not ScriptableObject"; return entry; }
            if (type.IsAbstract) { entry.reverseStatus = "not attempted: abstract ScriptableObject"; return entry; }
            ScriptableObject temporary = null;
            try
            {
                temporary = ScriptableObject.CreateInstance(type);
                if (temporary == null) { entry.reverseStatus = "CreateInstance returned null"; return entry; }
                temporary.hideFlags = HideFlags.HideAndDontSave;
                MonoScript reverse = MonoScript.FromScriptableObject(temporary);
                entry.reverseStatus = reverse != null ? "resolved" : "FromScriptableObject returned null";
                if (reverse != null)
                {
                    entry.reverseScriptPath = AssetDatabase.GetAssetPath(reverse);
                    entry.reverseScriptClass = Observe(() => reverse.GetClass()?.AssemblyQualifiedName, "Reverse MonoScript.GetClass", entry);
                    entry.reverseScriptAssembly = Observe(() => MonoScriptValue(reverse, "GetAssemblyName"), "Reverse MonoScript.GetAssemblyName", entry);
                }
            }
            catch (Exception error) { entry.reverseStatus = "exception"; entry.errors.Add("ScriptableObject reverse lookup: " + error); }
            finally
            {
                if (temporary != null) UnityEngine.Object.DestroyImmediate(temporary);
                entry.temporaryObjectDestroyed = temporary == null;
            }
            return entry;
        }

        static PackageIdentity Package(string path, string operation, Entry entry)
        {
            try
            {
                PackageInfo package = PackageInfo.FindForAssetPath(path);
                return Identity(package);
            }
            catch (Exception error) { entry.errors.Add(operation + ": " + error); return null; }
        }

        static PackageIdentity Identity(PackageInfo package) => package == null ? null
            : new PackageIdentity { name = package.name, source = package.source.ToString(), assetPath = package.assetPath, resolvedPath = package.resolvedPath };

        static string FilePath(string method, string path)
        {
            MethodInfo member = typeof(FileUtil).GetMethod(method, StaticMembers, null, new[] { typeof(string) }, null);
            if (member == null) throw new MissingMethodException(typeof(FileUtil).FullName, method);
            return member.Invoke(null, new object[] { path }) as string;
        }

        static string MonoScriptValue(MonoScript script, string method)
        {
            MethodInfo member = typeof(MonoScript).GetMethod(method, InstanceMembers, null, Type.EmptyTypes, null);
            if (member == null) throw new MissingMethodException(typeof(MonoScript).FullName, method);
            return member.Invoke(script, null)?.ToString();
        }

        static string Observe(Func<string> operation, string label, Entry entry)
        {
            try { return operation(); }
            catch (Exception error) { entry.errors.Add(label + ": " + error); return null; }
        }
    }
}
