#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZZZPreview
{
    public static class ZZZMaterialValidation
    {
        public static void Run()
        {
            bool previousAsyncCompilation = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                ZZZCharacterPreviewBuilder.BuildAndValidate();
                ZZZStandardSurfaceChecks.Run();
                ZZZBaseColorChecks.Run();
                ZZZStandardLightingChecks.Run();
                ZZZMatCapChecks.Run();
                ZZZMatCapStageChecks.Run();
                ZZZVertexAdditionalLightingChecks.Run();
                ZZZShadowCasterGeometryChecks.Run();
                ZZZFaceEyeSurfaceChecks.Run();
                ZZZStandardCompositionChecks.Run();
                ZZZFaceLightingChecks.Run();
                ZZZEyeLightingChecks.Run();
                ZZZFaceCompositionChecks.Run();
                ZZZOutlineChecks.Run();
                ZZZMaterialSurfaceRenderChecks.Run();
                ZZZEyeLookupRenderChecks.Run();
                ZZZLocalMaterialRenderChecks.Run();
                ZZZStandardForwardRenderChecks.Run();
                ZZZEyeForwardRenderChecks.Run();
                ZZZFaceForwardRenderChecks.Run();
                ZZZMatCapStageRenderChecks.Run();
                ZZZAssetBaseRenderChecks.Run();
                ZZZVertexAdditionalRenderChecks.Run();
                Debug.Log("ZZZ_MATERIAL_VALIDATION passed installed Standard surface qualification; zero Renderer Features.");
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = previousAsyncCompilation;
            }
        }
    }
}
#endif
