using System.Collections.Generic;
using UnityEngine.Rendering;

namespace HoUrpExtension.PostProcessing
{
    // Unity resets this container after executing the graph. Never recycle a copy
    // while a recorded pass (including the DoF radius prepass) may still read it.
    internal sealed class HoPostSampleFrame : ContextItem
    {
        readonly List<HoPostLayer> slots = new();
        int used;

        internal HoPostLayer Capture(HoPostLayer source, in HoPostSample sample)
        {
            if (used == slots.Count) slots.Add(new HoPostLayer());
            var copy = slots[used++];
            copy.CopyFrom(source);
            sample.Apply(copy);
            return copy;
        }

        public override void Reset()
        {
            for (int i = 0; i < used; i++) slots[i].ReleaseReferences();
            used = 0;
        }
    }

    public sealed partial class HoPostLayer
    {
        // A few legacy filters use zero to mean "unspecified". Keep explicit overrides
        // on the graph snapshot only. Reset every slot, even when the next clip is idle.
        [System.NonSerialized] internal UnityEngine.Vector4 explicitValues;

        // A graph snapshot retains its history key and shares read-only resources.
        // User-facing Duplicate() instead creates a new ID and an editable gradient.
        internal void CopyFrom(HoPostLayer source)
        {
            explicitValues = default;
            queryCached = false;
            layerId = source.layerId;
            name = source.name;
            bindingKey = source.bindingKey;
            enabled = source.enabled;
            effect = source.effect;
            materialOverride = source.materialOverride;
            shaderOverride = source.shaderOverride;
            passIndex = source.passIndex;
            intensity = source.intensity;
            blendMode = source.blendMode;
            color = source.color;
            texture = source.texture;
            ramp = source.ramp;
            logoTexture0 = source.logoTexture0;
            logoTexture1 = source.logoTexture1;
            logoTexture2 = source.logoTexture2;
            logoTexture3 = source.logoTexture3;
            logoTexture4 = source.logoTexture4;
            logoTexture5 = source.logoTexture5;
            logoTexture6 = source.logoTexture6;
            logoTexture7 = source.logoTexture7;
            parameters0 = source.parameters0;
            parameters1 = source.parameters1;
            parameters2 = source.parameters2;
            parameters3 = source.parameters3;
            parameters4 = source.parameters4;
            parameters5 = source.parameters5;
            parameters6 = source.parameters6;
            parameters7 = source.parameters7;
            parameters8 = source.parameters8;
            parameters9 = source.parameters9;
            parameters10 = source.parameters10;
            parameters11 = source.parameters11;
            parameters12 = source.parameters12;
            rtLightingMode = source.rtLightingMode;
            rtIndirectMode = source.rtIndirectMode;
            rtGain = source.rtGain;
            rtExposure = source.rtExposure;
            rtTint = source.rtTint;
            rtDiffuseWeight = source.rtDiffuseWeight;
            rtSpecularWeight = source.rtSpecularWeight;
            rtEmissionWeight = source.rtEmissionWeight;
            rtReceiver = source.rtReceiver;
            rtDepthRange = source.rtDepthRange;
            blurResolution = source.blurResolution;
            depthOfFieldFocusTarget = source.depthOfFieldFocusTarget;
            depthOfFieldFocusTargetPath = source.depthOfFieldFocusTargetPath;
            depthOfFieldFocusOffset = source.depthOfFieldFocusOffset;
            bokehZoomFocusTarget = source.bokehZoomFocusTarget;
            bokehZoomFocusTargetPath = source.bokehZoomFocusTargetPath;
            bokehZoomFocusOffset = source.bokehZoomFocusOffset;
            useMask = source.useMask;
            maskSource = source.maskSource;
            maskSemanticName = source.maskSemanticName;
            maskMaterialSemanticName = source.maskMaterialSemanticName;
            maskId = source.maskId;
            maskDomain = source.maskDomain;
            invertMask = source.invertMask;
            rtStrictExclusion = source.rtStrictExclusion;
            debugMask = source.debugMask;
        }

        internal void ReleaseReferences()
        {
            materialOverride = null;
            shaderOverride = null;
            texture = logoTexture0 = logoTexture1 = logoTexture2 = logoTexture3 = null;
            logoTexture4 = logoTexture5 = logoTexture6 = logoTexture7 = null;
            depthOfFieldFocusTarget = bokehZoomFocusTarget = null;
            ramp = null;
        }
    }
}
