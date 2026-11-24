# 04 当前证据台账

更新：2026-11-24。台账区分原角色证据、独立研究实现与最终安装/渲染验收。首批裁片的完整观察、数值和本机图入口见 [05-ReferenceFindings](05-ReferenceFindings.md)。

## 已有成果与证据边界

| 项目 | 当前证据 | 可以证明 | 不能据此推出 |
|---|---|---|---|
| 原角色 UV/绑定 | 只读 Unity 导出，4 个 mesh、2 个 Prefab；首批 Seraph Cloth03、Yvonne Cloth03 有实际 GUID/local file ID/Material slot 关联 | 所选面片与材质/贴图配对不是按名称猜测 | 全部角色、全部 build 都有相同配对 |
| 私有参考裁片 | 2 个材质、4 块 UV 区域；Texture2D bytes → manifest/header/SHA → mip0 独立解码 → PNG 对应矩形像素 | 这四块 D/N/P/Coat 的原值与来源可追溯 | 原裁片可平铺、可再分发或已在自有角色上验证 |
| 私有图像分析 | analysis PASS，重新核验 38 个来源文件及全部裁片/metadata，分析前后输入未变 | 选区中的颜色、法线、光滑度和遮罩频率分布 | 高频量大小就是各通道的渲染贡献 |
| 原创程序化 swatch | 固定 seed 的 Base/Normal/Properties、hash 与 Unity 导入侧车 | 有一组无需游戏资产的织物研究输入 | 它等同于终末地原织物或任意真实织物扫描 |
| 独立 Shader | 已写入 URP-only 实现，分项开关和调试视图 | 可以把多个着色层分开研究 | 所有分支最终安装/运行均已验收，或已恢复完整原 PS |
| Fabric Lab | Builder 与检查入口已写入，四组 staging 布片/球体可生成；静态 Sample 与原生导入复验推进中 | 场景构建流程与测试输入已具体化 | Sample 登记即代表导入、保存重开和最终画面验证通过 |

## 首批样本状态

| 对象 | 实际绑定与发现 | 保留边界 |
|---|---|---|
| Seraph Cloth03 ×2 | 实际绑定 Seraph cloth01 D/N/P；Base 有低对比细纹、P.A 有交叉格纹，N 以宽缓起伏为主 | 当前材质 Advance=0、Mask 空，不能把其干燥外观归因于 T23 |
| Yvonne Cloth03 粉色片 | 实际绑定 Yvonne cloth01 D/N/P/M；N/P.A 主要体现褶皱，Coat.R=1 | 单片全覆盖不说明整张 mask 无区域变化 |
| Yvonne Cloth03 黑色片 | 同材质另一 UV；P.A 有细蜂窝/环状图案，Coat.R=0 | 与粉色片组成涂层覆盖对照，mask 自身不承担这两片的微细图案 |
| Endministrator 衣料 | 既有 registry 中有 Cloth01/03/04 D/N/P 库存 | Cloth01 已补两块真实裁片与场景 override 绑定，详见[07](07-EndministratorWovenNormal.md)；Cloth03/04 未纳入本批 |
| RD/RS | 既有审核说明它们是 Linear 响应查找纹理 | 没有把它们裁作 UV 平铺织纹；独立研究 Shader 当前没有恢复整套原 Ramp 响应 |

私有结果位于仓库根 Tests~/HoZmdTextureResearch/ReferenceCrops/reference-crops-20261124-final；统计报告位于 Tests~/HoZmdTextureResearch/LocalReports/reference-crops-20261124-final-analysis.json。具体相对链接与冻结 SHA 见 [05](05-ReferenceFindings.md)。

## 源材质和研究材质不要混用语义

源 cloth P.R/G/B/A 分别是 metallic、reflectivity、shadow/AO、smoothness。研究包的 Properties.R/G/B/A 是 roughness multiplier、anisotropy weight、ambient AO、silk weight；它是新布局，不能把原 P 图直接拖进来宣称等价。转换原则和着色分支见 [02](02-MaterialStack.md)。

独立研究 Shader 的 Source Dry Silk Study 使用原 NDF 组织方式作受控实验，半向量仍以标准 normalize(L+V) 近似。原角色 CP、相机、阴影、天气、Ramp 和环境反射输入不在本分支恢复范围。

## 仍需跟进的研究边界

1. 高级 T23：当前 Seraph 实例没有采样该图；需要实际开启高级遮罩的另一份源材质，才能做真实实例分析。
2. 其它衣料：本轮不外推到全部角色、皮肤或版本。新增面料要独立核验实际绑定与 UV。
3. 可复用制作：原裁片保持不可平铺；自制程序化素材的近中远尺度和着色贡献以实际场景报告为准。
4. 自有管线翻译：smoothness/roughness、切线方向、颜色域和新 Properties 布局都需按目标 renderer 明确转换。
5. 最终 Sample：静态资产导出、原生 UPM 导入与独立宿主渲染结果应写入单次验证报告，不用源码存在代替运行证据。

源机制参考：[TextureRegistry](../../ZMD_URP/Documentation~/TextureRegistry.md)、[SURF-020/021](../../ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md)、[EndfieldSilk](../../ZMD_URP/Runtime/Shaders/EndfieldSilk.hlsl)。研究资源边界见 [ZMD Viewer License](../../ZMD_viewer/LICENSE.md)。

女管理员补样使用只读场景 YAML 精确核对 source renderer、mesh 与 material slot，源内部可读层级无法从 stripped 节点恢复，未虚构路径。六块裁片的两批分析与原始报告各自冻结，不把它们合成全角色覆盖率。
