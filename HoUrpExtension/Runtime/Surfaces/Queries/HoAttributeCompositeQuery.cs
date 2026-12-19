using UnityEngine;

namespace HoUrpExtension.AttributeComposite
{
    public enum HoACQueryKind
    {
        [InspectorName("物体总覆盖率")] TotalCoverage = 0,
        [InspectorName("材质语义覆盖率")] Semantic = 1,
        [InspectorName("区域遮罩范围")] Group = 2,
        [InspectorName("完整身份")] Identity = 3,
        [InspectorName("场景几何")] Geometry = 4,
        [InspectorName("描边视觉壳")] Outline = 5,
        [InspectorName("全屏")] Screen = 6,
        [InspectorName("具名选区")] SelectionGroup = 7,
        [InspectorName("具名选区 + 材质限定")] SelectionWithMaterial = 8
    }

    public enum HoACMaskDomain
    {
        [InspectorName("全屏")] Screen = 0,
        [InspectorName("已登记物体")] Objects = 1,
        [InspectorName("场景几何")] Geometry = 2,
        [InspectorName("描边视觉壳")] Outline = 3
    }

    /// <summary>名字只在 CPU 解析；GPU 接收类型、数值、范围和解析状态，不混用 ID 空间。</summary>
    public readonly struct HoACQueryDescriptor
    {
        public readonly HoACQueryKind Kind;
        public readonly int Value;
        public readonly HoACMaskDomain Domain;
        public readonly int SemanticId;
        public readonly int MaterialLane;
        public readonly string Error;
        public bool IsValid => SemanticId > 0 && Error == null;
        public bool NeedsIdentity => Kind == HoACQueryKind.TotalCoverage || Kind == HoACQueryKind.Group ||
            Kind == HoACQueryKind.Identity || NeedsNamedSelection || Domain == HoACMaskDomain.Objects;
        public bool NeedsNamedSelection => Kind is HoACQueryKind.SelectionGroup or HoACQueryKind.SelectionWithMaterial;
        public bool NeedsSelection => Kind is HoACQueryKind.Semantic or HoACQueryKind.SelectionWithMaterial;
        public bool NeedsGeometry => Kind == HoACQueryKind.Geometry || Domain == HoACMaskDomain.Geometry;
        public bool NeedsOutline => Kind == HoACQueryKind.Outline || Domain == HoACMaskDomain.Outline;
        // w = expected semantic ID (or 1 for other query kinds); 0 = resolution failed.
        public Vector4 ShaderValue => new Vector4((int)Kind, Value, (int)Domain,
            IsValid ? Kind == HoACQueryKind.SelectionWithMaterial ? MaterialLane * 256 + SemanticId : SemanticId : 0);

        internal string DescribeMissingInput(bool published, Vector4 flags)
        {
            if (!IsValid) return Error ?? "区域遮罩尚未解析。";
            if (!published) return "当前相机没有可用的区域数据。请在 Renderer 中把 Ho Region Mask 放在效果之前，并在 Volume 中启用它。";
            if (NeedsIdentity && flags.x < 0.5f) return "缺少表面身份，请检查 Ho Region Mask 的表面登记与图层范围。";
            if (NeedsSelection && flags.y < 0.5f) return "缺少材质限定通道，请检查 Ho Region Mask 和 Ho Geometry Buffer 的材质表面设置。";
            if (NeedsGeometry && flags.z < 0.5f) return "缺少场景几何，请在 Volume 中启用 Ho Geometry Buffer。";
            if (NeedsOutline && flags.w < 0.5f) return "缺少描边数据，请检查 Ho Geometry Buffer 和材质的描边通道。";
            return null;
        }

        private HoACQueryDescriptor(HoACQueryKind kind, int value, HoACMaskDomain domain, int semanticId, string error, int materialLane = 0)
        {
            Kind = kind; Value = value; Domain = domain; SemanticId = semanticId; Error = error; MaterialLane = materialLane;
        }

        internal static HoACQueryDescriptor ResolveLocalSelection(ObjectBuffer.HoObjectBufferGroup mask, string localId, HoACMaskDomain domain)
        {
            int id = HoACSurfaceCatalog.ResolveLocalSelection(mask, localId);
            return new HoACQueryDescriptor(HoACQueryKind.SelectionGroup, id, domain, 1, id == 0 ? "未指定有效的选区。" : null);
        }

        public static HoACQueryDescriptor Resolve(HoACQueryKind kind, string semanticName, int id, HoACMaskDomain domain, string materialSemantic = null)
        {
            string error = null;
            int value = id;
            int semanticId = 1;
            if (!System.Enum.IsDefined(typeof(HoACQueryKind), kind) ||
                !System.Enum.IsDefined(typeof(HoACMaskDomain), domain))
                error = "未知的遮罩来源或范围。";
            else if (kind == HoACQueryKind.Semantic)
            {
                if (!HoSemanticSchema.TryGetByName(semanticName, out HoSemanticEntry entry))
                    error = $"未声明的语义：'{semanticName}'。";
                else if (entry.laneIndex < 0 || entry.laneIndex >= HoSemanticSchema.ResolvedLaneCount)
                    error = $"语义 '{semanticName}' 尚无 Selection 产出。";
                else { value = entry.laneIndex; semanticId = entry.semanticId; }
            }
            else if (kind is HoACQueryKind.SelectionGroup or HoACQueryKind.SelectionWithMaterial)
            {
                value = HoACSurfaceCatalog.ResolveSharedSelection(semanticName);
                if (value == 0) error = $"找不到共享选区 '{semanticName}'。请检查区域遮罩中发布的共享名称。";
                else if (kind == HoACQueryKind.SelectionWithMaterial)
                {
                    var material = Resolve(HoACQueryKind.Semantic, materialSemantic, 0, domain);
                    if (!material.IsValid) error = material.Error;
                    else return new HoACQueryDescriptor(kind, value, domain, material.SemanticId, null, material.Value);
                }
            }
            else if (kind == HoACQueryKind.Group && (id < 1 || id > 255))
                error = "遮罩 ID 必须在 1..255。";
            else if (kind == HoACQueryKind.Identity && (id < 256 || id > 65535))
                error = "完整身份必须包含非零遮罩 ID，表面槽位可以为 0。";
            return new HoACQueryDescriptor(kind, value, domain, semanticId, error);
        }
    }
}
