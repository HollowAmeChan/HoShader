// Editor-only first-use compilation qualification. Material/scene parity is not asserted.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.ResearchShaderQualificationV1
{
    public static class NativeShaderPassQualificationV1
    {
        [Serializable] public sealed class PassRecord
        {
            public int index; public string name, exception; public bool before, after, compileRequested;
        }
        [Serializable] public sealed class MaterialRecord
        {
            public string ownerPath, materialName, shaderName, shaderPath, group, exception;
            public int instanceId, shaderInstanceId, passCount;
            public bool instancing, shaderHasError;
            public string[] keywords;
            public List<PassRecord> usedPasses = new List<PassRecord>();
            public List<string> compilerMessages = new List<string>();
        }
        [Serializable] public sealed class GroupRecord { public string name; public int expected, actual; }
        [Serializable] public sealed class Report
        {
            public string schema = "native-owned-material-sync-pass-qualification-v1";
            public string utc, ownerType, failure, restoreFailure, persistenceFailure;
            public bool synchronize, oldFlagKnown, allowAsyncBefore, allowAsyncDuring, allowAsyncAfter;
            public bool anythingCompilingBefore, anythingCompilingAfter, originalFlagRestored, qualified;
            public bool persisted;
            public int expectedFirstFrameMaterialCount = 56, expectedUsedPassCount = 66, actualMaterialCount, actualUsedPassCount, whitelistPaths;
            public List<GroupRecord> groups = new List<GroupRecord>();
            public List<MaterialRecord> materials = new List<MaterialRecord>();
        }
        [Serializable] public sealed class PreBindReport
        {
            public string schema="native-shader-prebind-prerecord-timing-qualification-v1", utc;
            public string qualification="TEMPORARY_DEFAULT_KEYWORD_VARIANT_ONLY_ACTUAL_MATERIAL_56_66_AND_GPU_OUTPUT_GATES_REMAIN_REQUIRED";
            public string failure, restoreFailure, cleanupFailure, persistenceFailure;
            public bool oldFlagKnown, allowAsyncBefore, allowAsyncDuring, allowAsyncAfter;
            public bool originalFlagRestored, temporaryMaterialDestroyed, qualified, persisted;
            public MaterialRecord variant=new MaterialRecord();
        }
        sealed class OwnedMaterial { internal Material material; internal string path; }

        // A timing experiment, not proof that compilation resets native bindings.
        // Call from the Shader loader before returning to any actual Material
        // constructor or command recording. No buffers/textures are bound here.
        public static PreBindReport PrepareShaderBeforeBinding(Shader shader, string shaderPath,
            int[] usedPasses, bool instancing, string newReportPath)
        {
            var report=new PreBindReport {utc=DateTime.UtcNow.ToString("o")};
            var row=report.variant;row.shaderPath=shaderPath;row.instancing=instancing;
            bool old=false;Material temporary=null;
            try
            {
                if(shader==null)throw new ArgumentNullException("shader");
                if(usedPasses==null || usedPasses.Length==0 || usedPasses.Distinct().Count()!=usedPasses.Length)
                    throw new ArgumentException("Supply every explicit used pass exactly once.");
                if(AssetDatabase.GetAssetPath(shader)!=shaderPath)
                    throw new ArgumentException("The loaded shader path differs from the explicit loader input.");
                old=ShaderUtil.allowAsyncCompilation;report.oldFlagKnown=true;report.allowAsyncBefore=old;
                ShaderUtil.allowAsyncCompilation=false;report.allowAsyncDuring=ShaderUtil.allowAsyncCompilation;
                temporary=new Material(shader) {name="Prebind timing qualification: "+shaderPath,
                    hideFlags=HideFlags.HideAndDontSave,enableInstancing=instancing};
                row.materialName=temporary.name;row.instanceId=temporary.GetInstanceID();
                row.shaderName=shader.name;row.shaderInstanceId=shader.GetInstanceID();
                row.passCount=temporary.passCount;row.keywords=temporary.shaderKeywords.OrderBy(k=>k).ToArray();
                // The actual owned Materials use the shader defaults with no
                // keyword mutations. Observe those defaults rather than clearing them.
                foreach(int pass in usedPasses)
                {
                    var state=new PassRecord {index=pass};row.usedPasses.Add(state);
                    if(pass<0 || pass>=row.passCount)throw new InvalidOperationException("Explicit used pass out of range.");
                    state.name=temporary.GetPassName(pass);state.before=ShaderUtil.IsPassCompiled(temporary,pass);
                    state.compileRequested=true;ShaderUtil.CompilePass(temporary,pass,true);
                    state.after=ShaderUtil.IsPassCompiled(temporary,pass);
                }
                row.shaderHasError=ShaderUtil.ShaderHasError(shader);
                foreach(var message in ShaderUtil.GetShaderMessages(shader))
                    row.compilerMessages.Add(message.severity+":"+message.file+":"+message.line+":"+message.message);
                report.qualified=!report.allowAsyncDuring && !row.shaderHasError && row.compilerMessages.Count==0 &&
                    row.usedPasses.Count==usedPasses.Length && row.usedPasses.All(p=>p.after);
            }
            catch(Exception ex) {report.failure=ex.ToString();report.qualified=false;}
            finally
            {
                if(report.oldFlagKnown)
                {
                    try {ShaderUtil.allowAsyncCompilation=old;report.allowAsyncAfter=ShaderUtil.allowAsyncCompilation;
                        report.originalFlagRestored=report.allowAsyncAfter==old;}
                    catch(Exception ex) {report.restoreFailure=ex.ToString();}
                }
                try {if(temporary!=null)UnityEngine.Object.DestroyImmediate(temporary);report.temporaryMaterialDestroyed=true;}
                catch(Exception ex) {report.cleanupFailure=ex.ToString();}
                if(!report.originalFlagRestored || !report.temporaryMaterialDestroyed ||
                    !String.IsNullOrEmpty(report.restoreFailure) || !String.IsNullOrEmpty(report.cleanupFailure))report.qualified=false;
            }
            try {report.persisted=true;SaveNew(newReportPath,report);}
            catch(Exception ex) {report.persisted=false;report.persistenceFailure=ex.ToString();report.qualified=false;}
            return report;
        }

        static readonly Dictionary<string, int> Expected = new Dictionary<string, int>
        {
            {"SourceInputs",36}, {"Forward",8}, {"DepthBridge",2}, {"Floor",2},
            {"Wall",1}, {"Visibility",1}, {"RoleBridge",1}, {"PunctualBridge",1},
            {"RoleResolve",1}, {"Receiver105",1}, {"Native352",1}, {"GuiDecode",1}
        };

        // Root must be the actual first-frame stages object AFTER all
        // recording has created frame-local role/receiver/post materials, BEFORE execution.
        // Only the 56 explicit current-owner field paths below are read.
        // No graph walk, Resources/global search, or property invocation occurs.
        // This is an observation/prewarm report: it deliberately never throws into
        // an already-recorded stream's lifecycle. Use the paired command scope as
        // the execution-time guarantee; retain every existing strict output gate.
        public static Report Capture(object owner, string newReportPath, bool synchronize)
        {
            var report = new Report { utc=DateTime.UtcNow.ToString("o"), synchronize=synchronize,
                ownerType=owner == null ? "<null>" : owner.GetType().FullName };
            bool oldFlag=false;
            try
            {
                if (owner == null) throw new ArgumentNullException("owner");
                oldFlag=ShaderUtil.allowAsyncCompilation; report.oldFlagKnown=true;
                report.allowAsyncBefore=oldFlag; report.anythingCompilingBefore=ShaderUtil.anythingCompiling;
                if (synchronize) ShaderUtil.allowAsyncCompilation=false;
                report.allowAsyncDuring=ShaderUtil.allowAsyncCompilation;
                var found = CollectFirstFrameMaterials(owner); report.whitelistPaths=56;
                report.actualMaterialCount=found.Count;
                foreach (var pair in found.OrderBy(p=>p.Value.material.name).ThenBy(p=>p.Key))
                {
                    var owned=pair.Value; var material=owned.material;
                    var row=new MaterialRecord { ownerPath=owned.path, instanceId=pair.Key };
                    report.materials.Add(row);
                    try
                    {
                        row.materialName=material.name; row.shaderName=material.shader.name;
                        row.shaderInstanceId=material.shader.GetInstanceID();
                        row.shaderPath=AssetDatabase.GetAssetPath(material.shader);
                        row.instancing=material.enableInstancing; row.keywords=material.shaderKeywords.OrderBy(k=>k).ToArray();
                        row.passCount=material.passCount;
                        int[] passes; row.group=Classify(row.materialName,out passes);
                        if (passes == null) throw new InvalidOperationException("Unknown owned material: "+row.materialName);
                        foreach (int pass in passes)
                        {
                            var state=new PassRecord {index=pass}; row.usedPasses.Add(state);
                            try
                            {
                                if (pass < 0 || pass >= row.passCount) throw new InvalidOperationException("Used pass out of range.");
                                state.name=material.GetPassName(pass); state.before=ShaderUtil.IsPassCompiled(material,pass);
                                if (synchronize) { state.compileRequested=true; ShaderUtil.CompilePass(material,pass,true); }
                                state.after=ShaderUtil.IsPassCompiled(material,pass);
                            }
                            catch(Exception ex) { state.exception=ex.ToString(); }
                        }
                        row.shaderHasError=ShaderUtil.ShaderHasError(material.shader);
                        foreach(var message in ShaderUtil.GetShaderMessages(material.shader))
                            row.compilerMessages.Add(message.severity+":"+message.file+":"+message.line+":"+message.message);
                    }
                    catch(Exception ex) { row.exception=ex.ToString(); }
                }
                foreach(var expected in Expected)
                    report.groups.Add(new GroupRecord {name=expected.Key,expected=expected.Value,
                        actual=report.materials.Count(m=>m.group==expected.Key)});
                report.actualUsedPassCount=report.materials.Sum(m=>m.usedPasses.Count);
                report.anythingCompilingAfter=ShaderUtil.anythingCompiling;
                report.qualified=report.actualMaterialCount==report.expectedFirstFrameMaterialCount &&
                    report.actualUsedPassCount==report.expectedUsedPassCount &&
                    report.groups.All(g=>g.actual==g.expected) && report.materials.All(m=>
                        String.IsNullOrEmpty(m.exception) && !m.shaderHasError && m.compilerMessages.Count==0 &&
                        m.usedPasses.Count>0 && m.usedPasses.All(p=>p.after && String.IsNullOrEmpty(p.exception)));
            }
            catch(Exception ex) { report.failure=ex.ToString(); report.qualified=false; }
            finally
            {
                if(report.oldFlagKnown)
                {
                    try
                    {
                        if(synchronize) ShaderUtil.allowAsyncCompilation=oldFlag;
                        report.allowAsyncAfter=ShaderUtil.allowAsyncCompilation;
                        report.originalFlagRestored=report.allowAsyncAfter==oldFlag;
                    }
                    catch(Exception ex) { report.restoreFailure=ex.ToString(); }
                }
                if(!report.originalFlagRestored) report.qualified=false;
            }
            // Write only after restoration, including failed/incomplete qualifications.
            try { report.persisted=true; SaveNew(newReportPath,report); }
            catch(Exception ex) { report.persisted=false; report.persistenceFailure=ex.ToString(); report.qualified=false; }
            return report;
        }

        static Dictionary<int,OwnedMaterial> CollectFirstFrameMaterials(object stages)
        {
            if(stages.GetType().Name!="EndfieldNativeAnimatedGpuStagesOutlineDoFPreviewV3")
                throw new ArgumentException("Pass the actual stages owner, not a session/global object.");
            var found=new Dictionary<int,OwnedMaterial>();
            for(int i=0;i<8;i++) Add(stages,"preGb.draws["+i+"].material",found);
            for(int i=0;i<3;i++) Add(stages,"outlines.draws["+i+"].material",found);
            Add(stages,"preGb.bridge.material",found); Add(stages,"afterFloorDepth.material",found);
            for(int i=0;i<9;i++) Add(stages,"casters["+i+"].material",found);
            for(int i=0;i<16;i++) Add(stages,"punctual.inner.producer.casters["+i+"].material",found);
            Add(stages,"punctual.inner.producer.bridge",found);
            for(int i=0;i<8;i++) Add(stages,"forward.Draws["+i+"].Material",found);
            Add(stages,"floor.material[0]",found);Add(stages,"floor.material[1]",found);
            Add(stages,"wall.material",found);Add(stages,"visibility.material",found);
            Add(stages,"active.RoleChain.bridge",found);Add(stages,"active.RoleChain.resolve.material",found);
            Add(stages,"receiver.material",found);
            Add(stages,"active.Post.<Bloom>k__BackingField.NativePost",found);
            Add(stages,"active.Post.<Bloom>k__BackingField.Decode",found);
            return found;
        }
        static void Add(object root,string path,Dictionary<int,OwnedMaterial> found)
        {
            object current=root;
            foreach(string part in path.Split('.'))
            {
                if(current==null)throw new InvalidOperationException("Null explicit owner path: "+path);
                string fieldName=part;int index=-1;int bracket=part.IndexOf('[');
                if(bracket>=0){fieldName=part.Substring(0,bracket);index=Int32.Parse(part.Substring(bracket+1,part.Length-bracket-2));}
                FieldInfo field=null;
                for(var at=current.GetType();at!=null && field==null;at=at.BaseType)
                    field=at.GetField(fieldName,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);
                if(field==null)throw new MissingFieldException(current.GetType().FullName,fieldName);
                current=field.GetValue(current);
                if(index>=0){var array=current as Array;if(array==null || index>=array.Length)throw new InvalidOperationException("Explicit owner array extent: "+path);current=array.GetValue(index);}
            }
            var material=current as Material;if(material==null)throw new InvalidOperationException("Expected live Material at "+path);
            int id=material.GetInstanceID();if(found.ContainsKey(id))throw new InvalidOperationException("Unexpected material alias at "+path);
            found.Add(id,new OwnedMaterial {material=material,path=path});
        }

        static string Classify(string name,out int[] passes)
        {
            passes=new[]{0};
            if(name.StartsWith("Research original input event ",StringComparison.Ordinal)) return "SourceInputs";
            if(name.StartsWith("Captured source Forward ",StringComparison.Ordinal)) {passes=new[]{0,1};return "Forward";}
            if(name=="Research source depth58/68 bridge") {passes=new[]{0,1};return "DepthBridge";}
            if(name.StartsWith("Same-packet source floor",StringComparison.Ordinal)) return "Floor";
            if(name=="Current same-packet original rigid wall86") return "Wall";
            if(name=="Research same-packet dynamic native VisibilitySH") {passes=new[]{1};return "Visibility";}
            if(name=="Research D16 to R16 exact Load bridge") return "RoleBridge";
            if(name=="Research punctual D16 to R16 full-size GPU Load") return "PunctualBridge";
            if(name=="Endfield original opaque raw-role resolve") {passes=new[]{1};return "RoleResolve";}
            if(name=="Original105 same-camera packet multiply") return "Receiver105";
            if(name=="Same-packet original352 explicit no-DLSS candidate") {passes=new[]{1};return "Native352";}
            if(name=="Encoded352 to linear GUI, decode once") return "GuiDecode";
            passes=null;return "Unknown";
        }

        internal static void SaveNew(string path,object value)
        {
            string full=Path.GetFullPath(path);Directory.CreateDirectory(Path.GetDirectoryName(full));
            using(var stream=new FileStream(full,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
            using(var writer=new StreamWriter(stream,new System.Text.UTF8Encoding(false)))
                writer.Write(JsonUtility.ToJson(value,true));
        }
    }

    // Optional complementary control for actual draw-time variants, including instancing.
    // Create immediately after commands.Clear(); Dispose appends Restore BEFORE execution.
    // Dispose also belongs in the recording-failure path before the existing cleanup executor.
    // This token records commands only: it does not launch a draw or execute the buffer.
    public sealed class NativeSynchronousShaderCommandScopeV1 : IDisposable
    {
        readonly CommandBuffer commands; bool closed;
        public NativeSynchronousShaderCommandScopeV1(CommandBuffer owner)
        {
            if(owner==null) throw new ArgumentNullException("owner");
            commands=owner;ShaderUtil.SetAsyncCompilation(commands,false);
        }
        public void Dispose()
        {
            if(closed)return;ShaderUtil.RestoreAsyncCompilation(commands);closed=true;
        }
        [Serializable] public sealed class ExecutionReport
        {
            public string schema="native-synchronous-command-shader-scope-v1",utc,failure,restoreFailure,persistenceFailure;
            public bool oldKnown,allowAsyncBefore,allowAsyncDuring,allowAsyncAfter,originalFlagRestored,restoreCommandAppended;
            public bool executionAttempted,executionReturned,qualified,persistenceRequested,persisted;
        }
        // Optional wrapper around the existing Graphics.ExecuteCommandBuffer call.
        // Both the paired recorded mode and the immediate call-site flag are restored.
        public ExecutionReport CloseExecuteAndReport(Action existingExecute,string newReportPath)
        {
            var report=new ExecutionReport {utc=DateTime.UtcNow.ToString("o"),persistenceRequested=!String.IsNullOrEmpty(newReportPath)};bool old=false;Exception failure=null;
            try
            {
                old=ShaderUtil.allowAsyncCompilation;report.oldKnown=true;report.allowAsyncBefore=old;
                Dispose();report.restoreCommandAppended=closed;
                ShaderUtil.allowAsyncCompilation=false;report.allowAsyncDuring=ShaderUtil.allowAsyncCompilation;
                if(existingExecute==null)throw new ArgumentNullException("existingExecute");report.executionAttempted=true;existingExecute();report.executionReturned=true;
            }
            catch(Exception ex){report.failure=ex.ToString();failure=ex;}
            finally
            {
                if(report.oldKnown)try {ShaderUtil.allowAsyncCompilation=old;report.allowAsyncAfter=ShaderUtil.allowAsyncCompilation;report.originalFlagRestored=report.allowAsyncAfter==old;}
                catch(Exception ex){report.restoreFailure=ex.ToString();}
            }
            report.qualified=report.executionReturned&&report.restoreCommandAppended&&report.oldKnown&&!report.allowAsyncDuring&&report.originalFlagRestored&&String.IsNullOrEmpty(report.restoreFailure)&&failure==null;
            if(report.persistenceRequested)
            {
                try{report.persisted=true;NativeShaderPassQualificationV1.SaveNew(newReportPath,report);}
                catch(Exception ex){report.persisted=false;report.persistenceFailure=ex.ToString();report.qualified=false;}
            }
            // Successful GPU submission must return to the owning session so it
            // can mark all snapshot streams submitted and finish the real barrier.
            // Diagnostic persistence/restoration failure is reported for a deferred
            // session gate after those owners have safely completed and released.
            if(failure!=null)throw new InvalidOperationException("Synchronous command scope execution failed; report saved.",failure);
            return report;
        }
    }
}
