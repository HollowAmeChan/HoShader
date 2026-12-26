# 首版验证记录

> 研发档案，保留当时的条件、结论与参考路径。当前功能见 [Cloth_URP 使用手册](../../../Cloth_URP/Documentation~/index.md)。

日期：2026-11-26。Unity **6000.3.15f1**、HoURP **17.3.0**、Direct3D12、Linear。

物理隔离工程：`HoClothUrpValidation-20261126/Project`。只安装 Cloth、URP 及其依赖，没有 lilToon 材质包或其它 HoShader 材质包，也没有改写 BREAK_URP。

## 已通过

| 范围 | 证据 |
| --- | --- |
| UPM / C# / 元数据 | 包解析、独立 Editor 程序集、首版 112 个属性登记（新增项见当前机器合同）、14 个 Pass；新增 GUID 无碰撞；没有 lilToon 材质包 include 或 Editor 引用 |
| Shader | 14 个基础 Pass，加裁切／Tension／Ho 阴影、Forward+、APV L1/L2、透明／OIT，共 24 个代表编译配置 |
| 高功能组合 | Linear Forward+、APV L2、Ho 阴影、Tension、Ho Rim、Layers、Cookies、Probe Atlas 同时启用，编译通过 |
| 表面七 MRT | 缺图标量回退；默认贴图倍率 1；独立／打包输入等价；金属度、感知粗糙度、F0 权重与 Owner 字节正确 |
| Tension | 实际结构化缓冲，拉伸槽输出红色、压缩槽输出蓝色，修改最终法线；无生产者或无效槽中性回退；保留 Owner |
| 高光与透明 | 真实 URP 灯光下 GGX；同一方向光切换切线方向，丝光输出约 0.040 / 0.362；退化切线只关闭丝向瓣；PLR 与直接高光开关／强度独立；alpha=0.25 的红色在蓝底上读回 (0.25, 0, 0.75)；裁切与不透明路径正确 |
| 描边附件 | 129×129 目标中，1 px / 4 px 的倒壳附件覆盖为 196 / 846 像素，Owner 为 ABCD；关闭描边与透明模式均无写入 |
| Inspector | 中英、单选／混选实际 Layout / Repaint 不改序列化内容与 dirty 状态；显式编辑 Undo；使用持久贴图资产保存、卸载并重载材质，保留队列、关键字与输入标志 |

实际日志为隔离目录下 `final.log`（Shader／高功能组合／表面／直接光／描边检查通过）及 `inspector-final.log`（最终 Inspector、Undo、保存重载通过）。最后一次 GUI 排版变更只重跑受影响的 Inspector 检查。中途测试夹具曾因直接绘制未上传 Renderer User Value、空渲染列表被剔除后读取旧附件、临时内存贴图不能持久化而失败；夹具分别改为真实渲染列表、独立清零和持久贴图资产后通过，不把这些失败日志当成通过记录。

## 实现修正

组合编译发现并修复了 Forward+ 循环宏的局部变量命名要求，以及表面／Tension／多阴影同时开启时超过 16 个 sampler 的问题。颜色／数据共享主色采样状态、法线共享基础法线采样状态；贴图各自的 ST 保留。

## 尚未覆盖

- APV、探针与 Ho 阴影生产者在 BREAK_URP 实际场景中的烘焙、遮挡和相机组合。代表编译与缓冲夹具不等于这些生产者的整体验收。
- 全变体、所有图形 API、实例化／XR／MSAA 的穷举性能和视觉测试。相关 ABI 分支已保留，未据此宣称全部通过。
- 旧多段阴影、TwoPassTransparent、透明描边与旧描边颜色／照明、旧 PLR 调节等资产的逐项等价迁移；头发及皮肤／眼部不归入 Cloth。
- 涂层、POM／高度、绒毛专用模型。本版不预铺这些功能。

后续先完成跨包契约对齐、Skin 眼部覆盖和 Ho 次级材质／裁切适配，再执行工程迁移与 lilToon 材质包卸载。

## 2026-11-26 描边迁移补齐

标准 URP、无 lilToon 的 D3D11 / D3D12 几何与 Stencil GPU 读回均通过，详细输入、证据和未决资产见 [描边兼容记录](OutlineCompatibility.md)。本轮没有修改 BREAK_URP 材质。

## 2026-11-29 Cloth 平面反射接口退役

Unity 6000.3.15f1 与 HoURP 17.3.0 的隔离工程在 D3D11 和 D3D12 通过 `ClothForwardReadback.Run`。固定颜色的 Cubemap 在直接高光关闭或强度为零时仍贡献环境反射。旧平面反射全局贴图与有效标记连同旧材质 MPB 均未改变读回结果。直接 GGX、丝向高光、预乘透明和裁切的既有读回也通过。

D3D 片元字节码对照覆盖 Forward 和 HoOIT 的默认与 Probe Atlas／SSAO 变体。每个变体各减少一个平面反射纹理绑定，Forward 为 25 → 24，HoOIT 为 26 → 25。各变体仍使用 7 个 sampler。
