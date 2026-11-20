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
            ZZZMaterialSurfaceRenderChecks.Run();
            Debug.Log("ZZZ_MATERIAL_VALIDATION passed installed Standard surface qualification; zero Renderer Features.");
        }
    }
}
#endif
