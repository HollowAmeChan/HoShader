using System;
using System.Collections.Generic;
using HoUrpExtension.AttributeComposite;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoUrpExtension.Surfaces
{
    public enum HoMaterialRegionKind
    {
        Tag = 1,
        Weight = 2
    }

    /// <summary>Stable material key and optional actor scope. Scope 0 covers all visible writers.</summary>
    public readonly struct HoMaterialRegionRequest : IEquatable<HoMaterialRegionRequest>
    {
        public readonly string Key;
        public readonly HoMaterialRegionKind Kind;
        public readonly int Scope;

        public HoMaterialRegionRequest(string key, HoMaterialRegionKind kind, int scope = 0)
        {
            Key = key;
            Kind = kind;
            Scope = scope;
        }

        public bool IsValid => !string.IsNullOrWhiteSpace(Key) && Scope is >= 0 and <= 255
            && Kind is HoMaterialRegionKind.Tag or HoMaterialRegionKind.Weight;

        public bool Equals(HoMaterialRegionRequest other) =>
            Scope == other.Scope && Kind == other.Kind && string.Equals(Key, other.Key, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is HoMaterialRegionRequest other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Key, Kind, Scope);
    }

    /// <summary>
    /// Weighted coverage and written coverage already include the visible portion of the pixel.
    /// Read both for inversion. Consumers must declare graph reads on the handles they sample.
    /// </summary>
    public readonly struct HoMaterialRegionInputs
    {
        public readonly TextureHandle WeightedCoverage;
        public readonly TextureHandle WrittenCoverage;
        public readonly TextureHandle Owner;
        public readonly TextureHandle EyeDepth;

        public HoMaterialRegionInputs(TextureHandle weightedCoverage, TextureHandle writtenCoverage,
            TextureHandle owner, TextureHandle eyeDepth)
        {
            WeightedCoverage = weightedCoverage;
            WrittenCoverage = writtenCoverage;
            Owner = owner;
            EyeDepth = eyeDepth;
        }

        public bool IsValid => WeightedCoverage.IsValid() && WrittenCoverage.IsValid()
            && Owner.IsValid() && EyeDepth.IsValid();
    }

    /// <summary>
    /// Optional handoff between material writers and region consumers, during RecordRenderGraph only.
    /// Use the current camera's frozen request snapshot. Missing inputs skip the requested layer,
    /// including inverted masks. No existing material or renderer implicitly creates this item.
    /// </summary>
    public sealed class HoMaterialRegionFrame : ContextItem
    {
        private HoAttributeCompositeDemandSnapshot invocation;
        private readonly Dictionary<HoMaterialRegionRequest, HoMaterialRegionInputs> inputs = new();

        public bool TryPublish(HoAttributeCompositeDemandSnapshot current, in HoMaterialRegionRequest request,
            in HoMaterialRegionInputs data)
        {
            if (!HoAttributeCompositeConsumerRegistry.IsCurrent(current) ||
                (invocation != null && !ReferenceEquals(invocation, current)) || !request.IsValid || !data.IsValid)
                return false;

            invocation = current;
            return inputs.TryAdd(request, data);
        }

        public bool TryRead(HoAttributeCompositeDemandSnapshot current, in HoMaterialRegionRequest request,
            out HoMaterialRegionInputs data, out string error)
        {
            data = default;
            if (!request.IsValid)
                error = "材质区域名称、类型或角色范围无效。";
            else if (!HoAttributeCompositeConsumerRegistry.IsCurrent(current) ||
                     (invocation != null && !ReferenceEquals(invocation, current)))
                error = "材质区域与当前相机或渲染次数不匹配。";
            else if (!inputs.TryGetValue(request, out var value) || !value.IsValid)
                error = $"当前画面未提供材质区域「{request.Key}」，已跳过该层。";
            else
            {
                data = value;
                error = null;
                return true;
            }
            return false;
        }

        public override void Reset()
        {
            inputs.Clear();
            invocation = null;
        }
    }
}
