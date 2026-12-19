using UnityEngine;

namespace HoUrpExtension.Debugging
{
    public static class HoDebugTileShaderConstants
    {
        public const string ShaderName = "Hidden/HoUrpExtension/Debug/DebugTile";
        public const string ShaderAssetPath = "Packages/com.hoshader.urp-extension/Runtime/Preview/Shaders/HoDebugTile.shader";
        public static readonly int ModeId = Shader.PropertyToID("_HoDebugTileMode");
    }
}
