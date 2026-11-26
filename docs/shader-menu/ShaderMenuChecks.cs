using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

// Copy into a disposable host with fixture-plan.json generated from the menu
// contract. This validates resolved Shader.Find names and actual pass compilation.
public static class ShaderMenuChecks
{
    [Serializable] public sealed class Entry { public string name,previousName,assetPath,guid;public bool builtIn; }
    [Serializable] public sealed class Plan { public Entry[] entries; }
    [Serializable] public sealed class Result { public string name,guid;public int compiledPasses; }
    [Serializable] public sealed class Report { public bool passed;public string unity,device;public Result[] shaders; }
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Private host only.");
        var plan=JsonUtility.FromJson<Plan>(File.ReadAllText(Path.Combine(Application.dataPath,"ShaderMenu/fixture-plan.json")));
        Require(plan.entries.Length==15,"13 material shaders and 2 MMD shaders");
        var oldDefault=GraphicsSettings.defaultRenderPipeline;var oldQuality=QualitySettings.renderPipeline;
        bool oldAsync=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
        var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline=UniversalRenderPipelineAsset.Create(renderer);
        var results=new List<Result>();
        try
        {
            foreach(var entry in plan.entries)
            {
                GraphicsSettings.defaultRenderPipeline=entry.builtIn?null:pipeline;
                QualitySettings.renderPipeline=entry.builtIn?null:pipeline;
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(entry.assetPath);
                Require(shader!=null&&shader.name==entry.name,"asset menu name "+entry.name);
                Require(Shader.Find(entry.name)==shader,"Shader.Find resolves "+entry.name);
                Require(Shader.Find(entry.previousName)==null,"old public alias is absent "+entry.previousName);
                Require(AssetDatabase.AssetPathToGUID(entry.assetPath)==entry.guid,"stable GUID "+entry.name);
                var material=new Material(shader);
                try
                {
                    Require(material.passCount>0,"material pass count "+entry.name);
                    for(int pass=0;pass<material.passCount;++pass)
                    {
                        ShaderUtil.CompilePass(material,pass,true);
                        string errors=string.Join("; ",ShaderUtil.GetShaderMessages(shader).Where(message=>message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).Select(message=>message.message+" "+message.file+":"+message.line));
                        Require(ShaderUtil.IsPassCompiled(material,pass)&&string.IsNullOrEmpty(errors),entry.name+" pass "+pass+" "+errors);
                    }
                    results.Add(new Result{name=entry.name,guid=entry.guid,compiledPasses=material.passCount});
                    Debug.Log("HO_SHADER_MENU_SHADER_OK "+entry.name+" passes="+material.passCount);
                }
                finally{Object.DestroyImmediate(material);}
            }
            string report=Environment.GetEnvironmentVariable("HO_SHADER_MENU_REPORT");
            if(string.IsNullOrEmpty(report))report="D:/Temp/ho-shader-menu-compile-20261126.json";
            var result=new Report{passed=true,unity=Application.unityVersion,device=SystemInfo.graphicsDeviceType.ToString(),shaders=results.ToArray()};
            using(var writer=new StreamWriter(new FileStream(report,FileMode.CreateNew)))writer.WriteLine(JsonUtility.ToJson(result,true));
            Debug.Log("HO_SHADER_MENU_CHECKS_OK shaders="+results.Count+" passes="+results.Sum(value=>value.compiledPasses));
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline=oldDefault;QualitySettings.renderPipeline=oldQuality;
            ShaderUtil.allowAsyncCompilation=oldAsync;Object.DestroyImmediate(pipeline);Object.DestroyImmediate(renderer);
        }
    }
    static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException("Shader menu: "+message);}
}
