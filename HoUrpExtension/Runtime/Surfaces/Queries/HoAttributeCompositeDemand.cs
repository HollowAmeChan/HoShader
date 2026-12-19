using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoUrpExtension.AttributeComposite
{
    [Flags]
    public enum HoACDemandResources
    {
        None = 0, Identity = 1, Geometry = 2, Outline = 4, Selection = 8,
        SurfaceSemantic = 16, SingleSampleSemantic = 32, CorrelatedSemantic = 64,
        SurfaceAttributes = 128, SurfaceColor = 256, SurfaceNormal = 512,
        // Producer precision only: does not request an AC normal copy or semantic lane.
        HighPrecisionSurfaceNormal = 1024,
        // The numeric material surface bundle. Mask qualifiers have their own demand bits.
        MaterialSurface = 2048,
        CharacterShadowAtlas = 4096,
        CharacterScreenShadow = 8192
    }

    /// <summary>A single owner's requested inputs. Descriptors are reduced immediately.</summary>
    public readonly struct HoAttributeCompositeConsumerDeclaration
    {
        public HoACDemandResources Resources { get; }
        public uint LaneMask { get; }

#if UNITY_EDITOR
        public int OwnerId { get; }
        public string Consumer { get; }
        public IReadOnlyList<string> Names { get; }
        public IReadOnlyList<string> UnresolvedNames { get; }
        public int InvalidQueryCount { get; }
#endif

        internal static HoACQueryDescriptor[] ResolveNames(string[] names)
        {
            var result = new HoACQueryDescriptor[names?.Length ?? 0];
            for (int i = 0; i < result.Length; i++)
                result[i] = HoACQueryDescriptor.Resolve(HoACQueryKind.Semantic, names[i], 0, HoACMaskDomain.Screen);
            return result;
        }

        internal HoAttributeCompositeConsumerDeclaration(int ownerId, string consumer, IEnumerable<HoACQueryDescriptor> queries,
            IEnumerable<string> semanticNames, HoACDemandResources resources, uint attributeMask, uint laneMask)
        {
#if UNITY_EDITOR
            OwnerId = ownerId;
            Consumer = consumer;
            var names = semanticNames == null ? Array.Empty<string>() : new List<string>(semanticNames).ToArray();
            Names = names;
            List<string> missing = null;
            foreach (string name in names)
                if (!HoSemanticSchema.TryGetByName(name, out _))
                    (missing ??= new List<string>()).Add(name);
            UnresolvedNames = missing == null ? Array.Empty<string>() : missing.AsReadOnly();
            InvalidQueryCount = 0;
#endif
            foreach (HoACQueryDescriptor query in queries ?? Array.Empty<HoACQueryDescriptor>())
            {
                if (!query.IsValid)
                {
#if UNITY_EDITOR
                    InvalidQueryCount++;
#endif
                    continue;
                }
                if (query.NeedsIdentity) resources |= HoACDemandResources.Identity;
                if (query.NeedsGeometry) resources |= HoACDemandResources.Geometry;
                if (query.NeedsOutline) resources |= HoACDemandResources.Outline;
                if (query.NeedsSelection)
                {
                    resources |= HoACDemandResources.Selection | HoACDemandResources.Identity;
                    laneMask |= 1u << (query.Kind == HoACQueryKind.SelectionWithMaterial ? query.MaterialLane : query.Value);
                    if (HoSemanticSchema.TryGetBySemanticId(query.SemanticId, out HoSemanticEntry entry) &&
                        entry.sourceMode != HoSemanticSourceMode.ObjectOnly) resources |= HoACDemandResources.SurfaceSemantic;
                }
            }
            if (attributeMask != 0) resources |= HoACDemandResources.SurfaceAttributes | HoACDemandResources.Identity;
            Resources = resources;
            LaneMask = laneMask;
        }
    }

    /// <summary>One camera render invocation, including repeated RenderRequests within the same frame.</summary>
    public sealed class HoAttributeCompositeDemandSnapshot
    {
        public int CameraId { get; }
        public int Frame { get; }
        public long RenderSequence { get; }
        public HoACDemandResources Resources { get; }
        public uint LaneMask { get; }
#if UNITY_EDITOR
        public string CameraName { get; }
        public IReadOnlyList<HoAttributeCompositeConsumerDeclaration> Consumers { get; }
#endif
        public bool NeedsSelection => (Resources & HoACDemandResources.Selection) != 0;
        // Selection retains both inputs for approximate fallback; raw debug views can request them independently.
        public bool NeedsSingleSampleSemantic => NeedsSelection || (Resources & (HoACDemandResources.SurfaceSemantic | HoACDemandResources.SingleSampleSemantic)) != 0;
        public bool NeedsCorrelatedSemantic => NeedsSelection || (Resources & (HoACDemandResources.SurfaceSemantic | HoACDemandResources.CorrelatedSemantic)) != 0;
        public bool NeedsSurfaceSemantic => (Resources & (HoACDemandResources.SurfaceSemantic |
            HoACDemandResources.SingleSampleSemantic | HoACDemandResources.CorrelatedSemantic)) != 0;
        public bool NeedsHighPrecisionSurfaceNormal => (Resources & HoACDemandResources.HighPrecisionSurfaceNormal) != 0;
        private const HoACDemandResources CharacterShadowReceiverInputs =
            HoACDemandResources.CharacterShadowAtlas | HoACDemandResources.CharacterScreenShadow;

        public bool NeedsMaterialSurface => (Resources & (HoACDemandResources.MaterialSurface |
            HoACDemandResources.SurfaceAttributes | HoACDemandResources.SurfaceColor | HoACDemandResources.SurfaceNormal |
            HoACDemandResources.HighPrecisionSurfaceNormal)) != 0 ||
            (Resources & CharacterShadowReceiverInputs) == CharacterShadowReceiverInputs;

        internal HoAttributeCompositeDemandSnapshot(Camera camera, long sequence, int frame,
            IEnumerable<HoAttributeCompositeConsumerDeclaration> declarations)
        {
            CameraId = camera.GetInstanceID();
            Frame = frame;
            RenderSequence = sequence;
#if UNITY_EDITOR
            CameraName = camera.name;
            Consumers = new List<HoAttributeCompositeConsumerDeclaration>(declarations).AsReadOnly();
#endif
            foreach (var declaration in declarations)
            {
                Resources |= declaration.Resources;
                LaneMask |= declaration.LaneMask;
            }
        }
    }
}
