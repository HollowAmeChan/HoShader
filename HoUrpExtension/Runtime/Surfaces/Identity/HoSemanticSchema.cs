using System;
using System.Collections.Generic;
using UnityEngine;

namespace HoUrpExtension.AttributeComposite
{
    /// <summary>How material coverage and object membership are combined by HoACSemanticCompose.hlsl.</summary>
    public enum HoSemanticSourceMode
    {
        [InspectorName("只用物体位")]
        ObjectOnly = 0,
        [InspectorName("只用表面语义")]
        SurfaceOnly = 1,
        [InspectorName("并集")]
        Union = 2,
        [InspectorName("表面覆盖物体")]
        SurfaceOverride = 3,
        [InspectorName("交集")]
        Intersection = 4
    }

    /// <summary>Each stable semantic ID maps to one packed channel and one object tag.</summary>
    public sealed class HoSemanticEntry
    {
        public readonly string name;
        public readonly string displayName;
        public readonly int semanticId;
        public readonly int laneIndex;
        public readonly HoSemanticSourceMode sourceMode;
        public readonly int objectTagBit;
        public readonly Color debugColor;

        internal HoSemanticEntry(int lane, int id, string key, string label, Color color,
            HoSemanticSourceMode mode = HoSemanticSourceMode.Intersection)
        {
            name = key;
            displayName = label;
            semanticId = id;
            laneIndex = objectTagBit = lane;
            sourceMode = mode;
            debugColor = color;
        }
    }

    /// <summary>Ordered by packed channel. The material and character passes use this same bit order.</summary>
    public static class HoSemanticSchema
    {
        public const int ResolvedLaneCount = HoRegionMaskSemanticShaderConstants.SemanticLaneCount;

        public static IReadOnlyList<HoSemanticEntry> Declarations { get; } =
            Array.AsReadOnly(new HoSemanticEntry[ResolvedLaneCount]
            {
                new(0, 1, "CharacterFull", "主体", Color.white),
                new(1, 2, "Face", "脸", new Color(1f, .72f, .45f)),
                new(2, 3, "FrontHair", "前发", new Color(.72f, .45f, 1f)),
                new(3, 4, "Eye", "眼睛", new Color(.35f, .95f, .95f)),
                new(4, 5, "EyeRevealArea", "眼透范围", new Color(.35f, .95f, .45f)),
                new(5, 6, "Accessory", "配件", new Color(.95f, .9f, .3f)),
                new(6, 7, "Body", "人体", new Color(.95f, .35f, .35f)),
                new(7, 8, "Reserved", "预留", Color.gray)
            });

        private static readonly Dictionary<string, HoSemanticEntry> ByName = new(StringComparer.Ordinal);
        private static readonly Dictionary<int, HoSemanticEntry> ById = new();

        static HoSemanticSchema()
        {
            foreach (var entry in Declarations)
            {
                ByName.Add(entry.name, entry);
                ById.Add(entry.semanticId, entry);
            }
        }

        public static bool TryGetByName(string name, out HoSemanticEntry entry) =>
            ByName.TryGetValue(name ?? string.Empty, out entry);

        public static bool TryGetBySemanticId(int semanticId, out HoSemanticEntry entry) =>
            ById.TryGetValue(semanticId, out entry);
    }
}
