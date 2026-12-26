# Hair URP 验证记录

> 研发档案，保留当时的条件、结论与参考路径。当前功能见 [Hair_URP 使用手册](../../../Hair_URP/Documentation~/index.md)。

2026-11-25 · Unity 6000.3.15f1／URP 17.3.0

| 路径 | 验证范围 |
| --- | --- |
| 编译 benchmark | 标准 URP 的 D3D11 和 D3D12 各执行 68 组同步请求，覆盖三种模式及对应 Pass。结果记录导入与编译请求耗时、设备、依赖哈希和缓存状态。 |
| PBR 输入与造型 | HoURP D3D11 逐像素对照独立与打包输入，覆盖方向、偏移、次瓣遮罩、各自 UV 和模式切回。标准 URP D3D11／D3D12 实际相机读回三种 Ramp、双瓣、烘焙与混合 AO、MatCap、普通 Rim 和附加灯光。 |
| 三种材质模式 | HoURP D3D11 验证队列、关键词、混合、深度、阴影、Ho OIT 启停、原型材质迁移、撤销与重开。显式 GPU Pass 读回裁切孔、半透明混合、发片内线和半透明 DepthOnly。 |
| 立体发束轮廓 | 标准 URP D3D11 的正交、透视与远景实读目标 4 px。零宽和零宽度遮罩均只保留主体。HoURP D3D11／D3D12 实际相机另读回轮廓专用的深度、owner 和语义权重，物理 Geometry Buffer 在壳外侧仍为空。 |
| Ho 实线路径 | D3D11 与 D3D12 使用实际 Geometry／Object／Surface、常规语义与 Correlated Scalar V1。Object Buffer 协商到 4× MSAA，前发被登记并正确写入。D3D12 额外读取 Selection、别名和独立材质法线。实际 Ho Rim 对已登记部件有效，关闭后还原，未登记对象不接收。纯 Alpha 孔洞在两个 API 的 Geometry、Object、Surface 和两条语义路径均为空。 |
| Ho OIT | HoURP 的 D3D11／D3D12 RenderGraph 和 D3D11 兼容模式使用实际相机验证单张发片、OIT 独占贡献、重叠顺序交换、实体遮挡与普通混合回退。含相机切换、合成结束和 Feature 释放的状态复位。 |
| Windows Player | 标准 URP 实际构建，在 D3D11／D3D12 分别读回不透明红色 1、裁切孔 0、裁切保留绿色 1 和半透明蓝色 0.5。 |
| MotionVectors 与 Meta | D3D11 读回刚体静止、前帧投影偏差和裁切有效像素。Meta 读回主图与材质色相乘，并走同一裁切规则。蒙皮上一帧顶点流留作资产集成检查。 |

## 复测入口

Hair 自有 benchmark 和可复制的编辑器夹具见 [Tests](../../../Hair_URP/Tests~/README.md)。Ho 数据测试使用实际 Renderer Features 和已登记的 Front Hair 网格。要复测轮廓归属，可以在裁切之前由 Ho 物体注册件登记一件闭合发束，在轮廓外扩位置同时观察物理 Geometry Buffer 与 Outline Normal Depth。纯 Alpha 发卡则分别观察可见孔、Object 覆盖、Surface 写入标记和语义。

项目接入需确认实际 1× 的 Object Buffer 策略。当前 Ho 的 1× 由上游不透明回退提供覆盖。半透明的 Ho OIT 需要可用的不透明深度和正确的阶段顺序。DXR 命中适配为独立的 HoRTGI 接入项。

Ho 渲染包需使用包含当前 `HoOIT`、专用 Rim 相机绑定和语义 MRT 清屏修正的版本。D3D12 在修正之前可于 Alpha 孔洞读到上一帧常规语义 lane，按稀疏写入配置附件后，两种 API 的孔洞读回都通过。

## 2026-11-26 描边迁移补齐

标准 URP、无 lilToon 的 D3D11 / D3D12 几何与 Stencil GPU 读回均通过，详细输入、证据和未决资产见 [描边兼容记录](OutlineCompatibility.md)。本轮没有修改 BREAK_URP 材质。

## 组分开关运行记录

2026-11-26 实测：Unity 6000.3.15f1／D3D12，605 项断言通过；七条功能路径关闭后均与零强度参考一致，普通相机与不透明／透明 Ho 描边的运行时、MPB 开关均通过。
