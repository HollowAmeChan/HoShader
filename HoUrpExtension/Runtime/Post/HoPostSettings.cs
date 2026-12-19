using System;
using UnityEngine;

namespace HoUrpExtension.PostProcessing
{
    [Serializable]
    public sealed class HoPostSettings
    {
        [Tooltip("图像材质图层没有指定着色器时使用。")]
        public Shader defaultLayerShader;

        [Tooltip("屏幕材质图层没有指定着色器时使用。")]
        public Shader defaultSurfaceShader;

        [Tooltip("区域遮罩不可用时，投影备用遮罩包含的对象层。")]
        public LayerMask subjectLayerMask = -1;

        [Tooltip("投影备用遮罩包含的最低渲染队列。")]
        public int subjectMinRenderQueue = 0;

        [Tooltip("投影备用遮罩包含的最高渲染队列。")]
        public int subjectMaxRenderQueue = (int)UnityEngine.Rendering.RenderQueue.GeometryLast;

        [Tooltip("覆盖绘制投影备用遮罩时使用的 Shader。")]
        public Shader subjectMaskShader;
    }
}
