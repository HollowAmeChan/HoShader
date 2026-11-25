# 阶段四 B2：全量预览、真实所有者与生产纹理

2026-11-26。167 个旧源材质已在隔离工程生成全量提案；原生产材质、引用和包配置尚未迁移。此阶段确认最小原生能力、具体新模型决策和可回退的引用写入集合，不把旧 Shader 的全部字段搬进新包。

## 实际输出

只读复制了 810 个源文件（约 1.15 GB），保留材质／纹理原 GUID、meta 和导入设置。`clone_preview_corpus.py` 拒绝覆盖不同的目标输入，不复制场景／模型，不冒充引用迁移。

全量生成 173 个提案：167 个 anchor，加 6 个共享家族候选。第一轮 75 个无材质转换阻断，98 个有阻断；补齐有效输入和明确原生决策后，第二轮 Production 得到 140 个无阻断、33 个有阻断。六个原本隐藏的源另生成了 6 个无阻断提案，总计 146 个提案通过材质转换检查。共享角色行尚不计入普通原地批次。

`build_family_batches.py` 从具体报告形成新的分族计划，保留原 GUID，全部 `reviewed=false`，要求在实际目标工程重新 Preview。首批不含共享角色的 **143 个源**：Cloth 88、Environment 10、Skin 18、Hair 10、Eye 17。剩余 24 个源集中在 AO 遮罩、透明倒壳／独立 alpha、两个描边 HSVG、Eye 光滑度贴图、F0 范围、SSS 家族分流及一处发光采样域；不是已被通用开关忽略。

## 最小材质变化

- Skin 增加物体单位描边模式 2，保存值每单位为 `0.01` 物体单位。像素 0／世界米 1 保持原语义。物体模式消费近距因子、宽度／偏移 R 图、顶点方向／宽度及 GeometryData，和 Cloth/Hair 共享字段语义；实现仍在各 UPM 内，不增加公共 GUI／运行时材质包。
- Cloth/Hair/Skin 增加 `_OutlineColorMap`。RGB 使用自己的 ST 乘描边颜色，默认白；A 不定义覆盖。原生无光照壳替换旧描边受光／阴影混合，并输出明确模型差异。两张序列化颜色图 GUID 未解析，审计不把它们当作实际 GPU 绑定已证明。
- GPU 恒零证明覆盖实际导入纹理的全部 mip，严格判断 R 为零；近零、NaN、缺失 mip 或读取失败均不放行。Hiro Body 的金属图和光滑度图各 12 mip、5,592,405 texel 的 R 均为零：金属标量 .8 不代表有效金属 .8，保留 Skin，不能因此误转 Cloth。
- 模型决策有家族、限定 code 和具体理由，冻结在预览身份中。目前五项：`RetireZeroWidthOutline`、`RetireEyeOutline`、`UseNativeTransparentDepth`、`ReplaceTwoPassTransparency`、`PreserveHiddenCoverage`。默认仍严格阻断；不适用或未知 code 拒绝，也不能绕过其它空间／动态输入问题。
- 隐藏六材质仍属于同一个神乐铃 Renderer，不能关闭整个 Renderer。新映射用 Cloth 零裁切覆盖、关闭壳与发光。旧光栅隐藏保留；旧 RT 不读 `_Invisible` 造成的幽灵遮挡明确改为真正零覆盖。

GeometryData 回退具有资源前提：Ho 接口仍须绑定中性 Entries／Values SRV，再以 available=0 或无效条目回退。D3D12 完全未绑定声明的 SRV 时，会在 Shader 分支前跳过 draw。独立材质默认网格法线无此变体；测试不把“中性已绑定”称作“物理上没有任何资源”。

## 真实引用所有者

在 BREAK_URP 实际执行只读 `RunReferenceOwners`，不是只分析克隆：

| 输出 | 数量 |
| --- | ---: |
| 原始展开意图 | 243 |
| 实际可写槽所有者 | 43（29 fork、14 retain） |
| 当前需要变更的精确 importer remap | 0 |
| 保留原 GUID anchor 的模型默认意图 | 41 |
| 上述默认已满足请求家族／尚未细分 | 12／29 |
| 待建 wrapper | 4 |
| owner 阻断 | 0 |
| 被记录的依赖容器 | 36 |

WTD／羽啾 Head 的多个角色共用一个导入键，UV7 类似，222 的四个 alias 也不能由最终材质 GUID 猜原槽。当前明确保留模型默认 anchor；可写 Prefab／场景保留分族意图。4 个 wrapper 状态是 `NotCreated`，未声称原 FBX 根已按全部角色细分。

`HoMigrationReferenceOwners` 记录稳定 GUID/localID、真实源链、覆盖、typed importer key 和完整使用范围。PMX 通过精确类型／报告字段反射接入，验证 index、identifier 与 mesh 子资产身份；没有 PMX 程序集静态依赖。`ApplyRemaps` 只处理已证明唯一且完整的源键。

主事务在写入前重新验证 owner 报告、原始每条意图的 review、完整导入器 dirty 状态及 fork 双向唯一性。只备份实际写入位置；只读祖先／依赖记录哈希并在 Restore 保护。重绑后重新检查全部展开意图，模型默认例外数量另列。模型内纹理 subasset 同时作为目标直接输入且模型正在 remap 时，先要求提取纹理，不放宽输入哈希。

## 生产纹理

派生图默认 Production，Recipe v2 记录策略版本、实际编码、全部 mip 的误差／覆盖分类和候选拒绝原因。RGB 颜色按 sRGB 8 bit／Half／Float 选择，HDR 发光保 Half／Float，标量按 R8／RHalf／RFloat 选择；不默认再次 BC7。每级 Float 参考 mip 独立量化，避免 Unity 自动 sRGB mip 生成引入额外偏差。生产图保存后移除 CPU Readable 副本。

本轮 49 张派生图：RGBA32 12、RGBAHalf 16、R8 2、RHalf 16、RFloat 3。含 mip 的 GPU 数据载荷由 **2689.33 MiB 降至 1126.00 MiB，减少 58.13%**；这是全套资源总额，不是每帧全部驻留的断言。容差验证覆盖每级 texel 中心和当前阈值，不是连续双／三线性 UV 或未来阈值的数学等价。完整策略见 HoUnityTools `docs/guides/material-migration-texture-formats.md`，数值基准可选 ExactPreview。

## 验证

| 检查 | 结果 |
| --- | --- |
| Skin 描边 GPU | D3D11/D3D12：物体／米／像素、缩放、顶点 R／GD、bias-only、零宽裁切、可见／Ho 同壳和独立 ColorMap ST 通过 |
| Skin/Eye Inspector | D3D12：双语、三种宽度单位、多材质混合、被动重绘不写材质及 Undo 通过 |
| Cloth/Hair 描边 | 无 lilToon 的标准 URP，D3D12 完整兼容矩阵及新 ColorMap 独立 ST 通过 |
| 限定模型决策 | D3D11 234 项通过 |
| 恒零证明 | D3D11 33 项通过，包含不可读／压缩／sRGB／低 mip 非零及异常值反例 |
| 隐藏输出 | D3D11 73 项，真实 Forward/Depth/Shadow/Ho/Meta MRT／深度与空 Renderer 一致，并有可见 witness |
| 生产格式 | 45 项 + 跨进程 30 项；原精确烘焙 325 项通过 |
| 原生 owner | 49 项：真实 ModelImporter 别名、Prefab、PMX identifier 与元数据恢复 |
| owner 主事务 | 63 项：继承折叠／冲突 retain、精确 remap-only、写后故障回滚、dirty importer 和只读依赖保护 |
| 原 strict endpoint | 新宿主、默认 Production，原 72 项通过；6 份 Recipe 均 RGBA32、不可读；正常 Restore 和两次故障 Rollback 终态正确 |
| 计划／扫描器 | 23 项通过；七族契约检查通过 |
| 生产只读审计完整性 | 前后 428 文件哈希相同，完整 Git status 与阶段四 A 起始字节相同 |

证据根目录：`D:/Temp/ho-specialized-upm-stage4b2-20261126/`。主要为 `full-preview-v2-production.json`、`hidden-six-preview.json`、`native-production-owners-v1.json`、`family-batches/index.json`、`post-owner-production-integrity.json`、`reference-owner-validation.json`、`legacy-endpoint-summary.json` 及同目录 GPU 日志。生产材质、UPM manifest 和旧 lilToon 包本阶段均未替换。

下一阶段先处理剩余 24 个源及共享分族／wrapper，更新生成入口和 HoURP 默认材质的旧引用；再按这些具体计划安装目标 UPM、生成新的生产预览、分批应用／恢复校验，达到引用门槛后移除旧材质包。
