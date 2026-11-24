using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldNativeOutlineBatchChecks
    {
        public static void PublishEyeAndCheck()
        {
            var dry=HoShader.ZMD.Viewer.Editor.EndfieldEyePreGBStencilInputs.RefreshVerifiedMaterials(true);
            if(!dry.passed||dry.Count!=24)throw new Exception("Source Eye preflight incomplete.");
            var result=HoShader.ZMD.Viewer.Editor.EndfieldEyePreGBStencilInputs.RefreshVerifiedMaterials();
            if(!result.passed||result.Count!=24)throw new Exception("Source Eye publication incomplete.");
            AssetDatabase.SaveAssets();
            var again=HoShader.ZMD.Viewer.Editor.EndfieldEyePreGBStencilInputs.RefreshVerifiedMaterials(true);
            if(again.ChangedCount!=0)throw new Exception("Saved Eye stencil inputs did not remain stable.");
            System.IO.File.WriteAllText("TestResults/AkekuriFurNative/eye-pregb-stencil-publication.json",JsonUtility.ToJson(result,true));
            EndfieldEyePreGBStencilChecks.Run();
            Debug.Log("ZMD_EYE_STENCIL_PUBLICATION_PASS materials="+result.Count+" changed="+result.ChangedCount);
        }
        public static void RunExtended()
        {
            CompileAndFog();
            EndfieldOutlineProductionSpotChecks.Run();
            EndfieldOutlinePunctualContributionChecks.RunProduction();
            EndfieldEyePreGBStencilChecks.Run();
            Debug.Log("ZMD_NATIVE_OUTLINE_EXTENDED_PASS");
        }
        public static void CompileAndFog()
        {
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new Exception("D3D11 required.");
            bool old=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;
                var m=AssetDatabase.LoadAssetAtPath<Material>("Assets/EndfieldLocal/Akekuri/Materials/M_actor_karin_hairt_01.mat");
                if(m==null||!m.HasProperty("_OutlineNative"))throw new Exception("Native Outline gate missing.");
                foreach(string name in new[]{"CharacterOutline","EndfieldLateHairOutline","ForwardLit"})
                {
                    int pass=m.FindPass(name);if(pass<0)throw new Exception("Missing "+name);
                    ShaderUtil.CompilePass(m,pass,true);
                    var errors=ShaderUtil.GetShaderMessages(m.shader).Where(e=>e.severity.ToString()=="Error").ToArray();
                    if(errors.Length!=0)throw new Exception(string.Join("\n",errors.Select(e=>e.message)));
                }
                EndfieldOutlineFogRGBChecks.RunProduction();
                EndfieldOutlineProductionMainChecks.Run();
                EndfieldOutlineProductionRole4Checks.Run();
                EndfieldOutlineProductionPrelightChecks.Run();
                EndfieldOutlineProductionGeometryChecks.Run();
                Debug.Log("ZMD_NATIVE_OUTLINE_COMPILE_AND_FOG_PASS");
            }
            finally{ShaderUtil.allowAsyncCompilation=old;}
        }
    }
}
