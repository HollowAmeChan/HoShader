using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Stress combinations which can exceed the D3D11 sampler budget even when default materials compile.
public static class MaterialVariantChecks
{
    [Serializable] sealed class Report {public bool passed;public int variants;public string error;public List<string> failures=new();}
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/"))throw new Exception("Private host only");
        string output=Environment.GetEnvironmentVariable("HO_MATERIAL_VARIANT_REPORT");
        if(string.IsNullOrEmpty(output)||!Path.IsPathRooted(output)||File.Exists(output))throw new Exception("Fresh external report required");
        var report=new Report();bool old=ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation=false;
            foreach(string name in new[]{"Ho/Cloth/URP/Cloth","Ho/Skin/URP/Stylized","Ho/Skin/URP/Eye","Ho/Environment/URP/Lit"})
            {
                var shader=Shader.Find(name);if(!shader)throw new Exception(name);
                var material=new Material(shader);
                try
                {
                    foreach(bool clustered in new[]{false,true})
                    {
                        var keywords=new List<string>{"_ALPHATEST_ON","_HO_GD_TENSION","_SKIN_FACE_SDF","_MAIN_LIGHT_SHADOWS","_ADDITIONAL_LIGHTS","_ADDITIONAL_LIGHT_SHADOWS","_LIGHT_LAYERS","_LIGHT_COOKIES","_SCREEN_SPACE_OCCLUSION","_REFLECTION_PROBE_BLENDING","_REFLECTION_PROBE_BOX_PROJECTION","FOG_LINEAR","LIGHTMAP_SHADOW_MIXING","SHADOWS_SHADOWMASK"};
                        if(clustered){keywords.Add("_CLUSTER_LIGHT_LOOP");keywords.Add("_REFLECTION_PROBE_ATLAS");}
                        material.shaderKeywords=keywords.ToArray();int pass=material.FindPass(name=="Ho/Environment/URP/Lit"?"ForwardLit":"Forward");
                        if(pass<0)throw new Exception("Forward missing "+name);
                        ShaderUtil.CompilePass(material,pass,true);report.variants++;
                        foreach(var message in ShaderUtil.GetShaderMessages(shader))
                            if(message.severity==UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)report.failures.Add(name+" "+message.line+" "+message.message);
                    }
                }
                finally{UnityEngine.Object.DestroyImmediate(material);}
            }
            if(report.failures.Count!=0)throw new Exception(string.Join("\n",report.failures));
            report.passed=true;
        }
        catch(Exception error){report.error=error.ToString();throw;}
        finally{ShaderUtil.allowAsyncCompilation=old;File.WriteAllText(output,JsonUtility.ToJson(report,true));}
    }
}
