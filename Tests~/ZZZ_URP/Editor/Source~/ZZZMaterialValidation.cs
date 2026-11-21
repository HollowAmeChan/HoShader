#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

namespace HoShader.ZZZPreview
{
    public static class ZZZMaterialValidation
    {
        public static void Run()
        {
            ZZZCharacterPreviewBuilder.BuildAndValidate();
            ZZZStandardSurfaceChecks.Run();
            ZZZBaseColorChecks.Run();
            ZZZStandardLightingChecks.Run();
            ZZZMatCapChecks.Run();
            ZZZMatCapStageChecks.Run();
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
            Debug.Log("ZZZ_MATERIAL_VALIDATION passed installed Standard surface qualification; zero Renderer Features.");
        }
    }
}
#endif
