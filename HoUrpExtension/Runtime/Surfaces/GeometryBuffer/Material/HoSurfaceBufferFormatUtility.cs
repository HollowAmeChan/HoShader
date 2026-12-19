using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace HoUrpExtension.SurfaceBuffer
{
    /// <summary>SB 的格式选择。与 OB 的同名工具同形：**平台不支持时明确回退，不静默降级**。</summary>
    internal static class HoSurfaceBufferFormatUtility
    {
        public static GraphicsFormat GetColorGraphicsFormat()
        {
            return IsUsable(GraphicsFormat.R16G16B16A16_SFloat)
                ? GraphicsFormat.R16G16B16A16_SFloat
                : GraphicsFormat.R8G8B8A8_UNorm;
        }

        public static GraphicsFormat GetUnormGraphicsFormat()
        {
            return IsUsable(GraphicsFormat.R8G8B8A8_UNorm) ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.B8G8R8A8_UNorm;
        }

        public static GraphicsFormat GetNormalGraphicsFormat(bool highPrecision)
        {
            if (highPrecision)
            {
                if (IsUsable(GraphicsFormat.R16G16B16A16_UNorm)) return GraphicsFormat.R16G16B16A16_UNorm;
                if (IsUsable(GraphicsFormat.R16G16B16A16_SFloat)) return GraphicsFormat.R16G16B16A16_SFloat;
            }
            return GetUnormGraphicsFormat();
        }

        // Emission must retain values above one; never fall back to UNorm.
        public static GraphicsFormat GetEmissionGraphicsFormat()
        {
            if (IsUsable(GraphicsFormat.R16G16B16A16_SFloat)) return GraphicsFormat.R16G16B16A16_SFloat;
            if (IsUsable(GraphicsFormat.R32G32B32A32_SFloat)) return GraphicsFormat.R32G32B32A32_SFloat;
            return GraphicsFormat.None;
        }

        /// <summary>Owner identity uses the high and low bytes of the red and green channels.</summary>
        public static GraphicsFormat GetOwnerGraphicsFormat()
        {
            return GetUnormGraphicsFormat();
        }

        public static bool IsUsable(GraphicsFormat format)
        {
            return format != GraphicsFormat.None
                && SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Render)
                && SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample);
        }

    }
}
