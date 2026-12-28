using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
namespace HoUrpExtension.RTShadow
{
    public enum HoRTShadowProductStatus
    {
        Available, Unsupported, NoReceivers, BudgetExceeded
    }
    public enum HoRTShadowPixelStatus
    {
        Unrequested = 0, Valid = 1, InvalidSurface = 2, OutsideLightDomain = 3, RayLimitTooShort = 4
    }
    public readonly struct HoRTShadowLightInfo
    {
        public readonly Light Light;
        public readonly long LightId;
        public readonly int Slot, Width, Height, HistoryFrame;
        public readonly HoRTShadowReconstruction Reconstruction;
        public readonly bool HistoryReset;
        public readonly float AngularDiameter;
        public readonly int Samples, Receivers, Estimates;
        internal HoRTShadowLightInfo(Light light, long id, int slot, int width, int height, HoRTShadowReconstruction reconstruction, bool reset, int frame,
            float angle, int samples, int receivers, int estimates)
        {
            Light = light;
            LightId = id;
            Slot = slot;
            Width = width;
            Height = height;
            Reconstruction = reconstruction;
            HistoryReset = reset;
            HistoryFrame = frame;
            AngularDiameter = angle;
            Samples = samples;
            Receivers = receivers;
            Estimates = estimates;
        }
    }
    // Texture handles are borrowed only in this current camera RenderGraph.
    public readonly struct HoRTShadowProduct
    {
        public readonly long LightId, RenderSerial, SceneLifetime;
        public readonly Light Light;
        public readonly int Slot, Width, Height, Samples, Estimates;
        public readonly uint SceneRevision;
        public readonly HoRTShadowReconstruction Reconstruction;
        public readonly HoRTShadowProductStatus Status;
        public readonly string Reason;
        public readonly TextureHandle Raw, Visibility;
        /// <summary>The SurfaceBuffer depth sampled by an available Render Graph product.</summary>
        public readonly TextureHandle SourceDepth;
        /// <summary>Captured Light.shadowStrength. Visibility is published before applying this value.</summary>
        public readonly float LightShadowStrength;
        internal HoRTShadowProduct(Light light, long id, int slot, long serial, int width, int height, int samples, int estimates,
            long sceneLifetime, uint sceneRevision, HoRTShadowReconstruction mode, TextureHandle raw, TextureHandle visibility,
            HoRTShadowProductStatus status = HoRTShadowProductStatus.Available, string reason = null,
            TextureHandle sourceDepth = default, float lightShadowStrength = 0)
        {
            Light = light;
            LightId = id;
            Slot = slot;
            RenderSerial = serial;
            Width = width;
            Height = height;
            Samples = samples;
            Estimates = estimates;
            SceneLifetime = sceneLifetime;
            SceneRevision = sceneRevision;
            Reconstruction = mode;
            Raw = raw;
            Visibility = visibility;
            Status = status;
            Reason = reason;
            SourceDepth = sourceDepth;
            LightShadowStrength = lightShadowStrength;
        }
    }
    public sealed class HoRTShadowRenderGraphResources : ContextItem
    {
        private readonly List<HoRTShadowProduct> products = new();
        public IReadOnlyList<HoRTShadowProduct> Products => products;
        public Camera Camera
        {
            get; internal set;
        }
        public bool TryGet(long lightId, out HoRTShadowProduct product)
        {
            foreach (var item in products)
                if (item.LightId == lightId)
                {
                    product = item;
                    return true;
                }
            product = default;
            return false;
        }
        internal void Add(HoRTShadowProduct product) => products.Add(product);

        public override void Reset()
        {
            products.Clear();
            Camera = null;
        }
    }
}
