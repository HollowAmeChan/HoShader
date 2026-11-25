using System;
using HoShader.ClothURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class ClothAdvancedChecks
{
    public static void Run()
    {
        PlayerSettings.colorSpace=ColorSpace.Linear;
        var data=ScriptableObject.CreateInstance<UniversalRendererData>();
        GraphicsSettings.defaultRenderPipeline=UniversalRenderPipelineAsset.Create(data); QualitySettings.renderPipeline=GraphicsSettings.defaultRenderPipeline;
        var shader=Shader.Find("HoShader/Cloth URP"); var material=new Material(shader);
        material.SetFloat("_HoTesionEnabled",1); material.SetFloat("_UseHoShadowCast",1); ClothShaderGUI.SyncMaterial(material);
        string[] keywords={"_CLUSTER_LIGHT_LOOP","_MAIN_LIGHT_SHADOWS_CASCADE","_ADDITIONAL_LIGHT_SHADOWS","_SHADOWS_SOFT_HIGH","_HO_HAIR_RIM_AVAILABLE","_LIGHT_COOKIES","_LIGHT_LAYERS","_WRITE_RENDERING_LAYERS","_REFLECTION_PROBE_ATLAS","PROBE_VOLUMES_L2"};
        try
        {
            foreach(string keyword in keywords) Shader.EnableKeyword(keyword);
            ShaderUtil.CompilePass(material,material.FindPass("Forward"),true);
            if(ShaderUtil.ShaderHasError(shader))
            {
                foreach(var message in ShaderUtil.GetShaderMessages(shader)) Debug.LogError(message.message+" "+message.file+":"+message.line);
                throw new InvalidOperationException("Cloth maximal representative Forward variant failed");
            }
            Debug.Log("CLOTH_ADVANCED_CHECKS_OK Linear Forward+ APV-L2 Ho-shadows Tension Ho-rim layers cookies probe-atlas");
        }
        finally {foreach(string keyword in keywords) Shader.DisableKeyword(keyword); UnityEngine.Object.DestroyImmediate(material);}
        ClothReadbackChecks.Run();
    }
}
