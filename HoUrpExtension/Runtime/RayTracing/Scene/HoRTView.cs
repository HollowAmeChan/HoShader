using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.RT
{
    // Hit-material adapters remain effect-specific; their actual resource
    // lifetime belongs to the scene view, including its recorded GPU uses.
    internal interface IHoRTMaterialProfile : IDisposable
    {
        void BeginPrepare();
        Material Resolve(Material source);
        bool SupportsCutout(Material source);
        void EndPrepare();
        int Signature
        {
            get;
        }
    }

    internal sealed class HoRTViewRequest
    {
        internal readonly int geometryLayers;
        internal readonly Material[] excludedMaterials;
        internal readonly uint mask;
        internal readonly object profileKey;
        internal readonly Func<IHoRTMaterialProfile> createProfile;
        internal readonly HoRTGeometryPolicy geometryPolicy;

        internal HoRTViewRequest(int geometryLayers, IReadOnlyList<Material> excludedMaterials = null,
            uint mask = 255, object profileKey = null, Func<IHoRTMaterialProfile> createProfile = null,
            HoRTGeometryPolicy geometryPolicy = HoRTGeometryPolicy.Surface)
        {
            if (mask > 255)
                throw new ArgumentOutOfRangeException(nameof(mask));
            if (createProfile != null && profileKey == null)
                throw new ArgumentException("A material profile factory requires a stable profile key", nameof(profileKey));
            this.geometryLayers = geometryLayers;
            this.mask = mask;
            this.profileKey = profileKey;
            this.createProfile = createProfile;
            this.geometryPolicy = geometryPolicy;
            this.excludedMaterials = new Material[excludedMaterials?.Count ?? 0];
            for (int i = 0; i < this.excludedMaterials.Length; i++)
                this.excludedMaterials[i] = excludedMaterials[i];
        }
    }

    internal delegate HoRTViewRequest HoRTManagedViewPlanner(ref RenderingData renderingData);

    // A borrowed view is valid only in the renderer/camera epoch that produced
    // it. A later camera cannot silently make an earlier request valid again.
    internal readonly struct HoRTView
    {
        private readonly HoRTRendererFeature.Domain domain;
        private readonly HoRTRendererFeature.View resources;
        private readonly ulong epoch;
        internal HoRTView(HoRTRendererFeature.Domain domain, HoRTRendererFeature.View resources)
        {
            this.domain = domain;
            this.resources = resources;
            epoch = domain.epoch;
        }
        internal bool IsValid => domain != null && !domain.retired && domain.frozen && domain.epoch == epoch
            && domain.owner != null && domain.owner.isActive;
        internal HoRTScene Scene => IsValid ? resources.scene : throw new InvalidOperationException("Stale Ho-RT view");
        internal HoRTLightInputs GetLights(int layerMask, HoRTLightOrder order)
        {
            if (!IsValid)
                throw new InvalidOperationException("Stale Ho-RT view");
            return domain.lights.Select(layerMask, order);
        }
        internal int MaterialSignature => IsValid ? resources.profile?.Signature ?? 0 : 0;
        internal IHoRTMaterialProfile MaterialProfile => IsValid ? resources.profile : throw new InvalidOperationException("Stale Ho-RT material profile");
        internal HoRTScene.Inputs Read(RenderGraph graph, IUnsafeRenderGraphBuilder builder)
        {
            var scene = Scene;
            domain.capturedInput = true;
            return scene.Read(graph, builder);
        }
        // Consumer-owned GPU resources can outlive Create/Dispose while a
        // captured view is still executing. Reuse the host's completion fence.
        internal void ReleaseAfterUse(IDisposable resource)
        {
            HoRTRendererFeature.ReleaseAfterUse(domain, resource);
        }
    }
}
