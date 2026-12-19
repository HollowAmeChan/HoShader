using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.GeometryBuffer
{
    [Serializable]
    public sealed class HoGeometryBufferSettings
    {
        [InspectorName("Layer Mask")]
        public LayerMask layerMask = -1;

        [InspectorName("Min Render Queue")]
        public int minRenderQueue = 0;

        [InspectorName("Max Render Queue")]
        public int maxRenderQueue = (int)RenderQueue.Overlay - 1;

        [InspectorName("Pass Event")]
        public RenderPassEvent passEvent = RenderPassEvent.BeforeRenderingOpaques;

        [InspectorName("Render Scale")]
        public HoGeometryBufferRenderScale renderScale = HoGeometryBufferRenderScale.Full;

        [InspectorName("Sky Render Scale")]
        public HoGeometryBufferRenderScale skyRenderScale = HoGeometryBufferRenderScale.Half;

        [InspectorName("Sky Pass Event")]
        public RenderPassEvent skyPassEvent = RenderPassEvent.AfterRenderingSkybox;

        [InspectorName("Sky Capture Shader")]
        public Shader skyCaptureShader;

        [InspectorName("Debug Shader")]
        public Shader debugShader;
    }

    public enum HoGeometryBufferRenderScale
    {
        [InspectorName("Full")]
        Full = 1,
        [InspectorName("Half")]
        Half = 2,
        [InspectorName("Quarter")]
        Quarter = 4
    }
}
