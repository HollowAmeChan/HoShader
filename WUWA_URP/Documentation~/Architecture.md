# 架构与标准 URP 边界

规划日期：2026-11-20。已开始的实际输入/解码实现见
[锁暝表面合同](SuomingSurfaceContract.md)；下方渲染扩展仍为候选结构。

## 基线

- Unity `6000.3.15f1`，官方 URP `17.3.0`。
- 仅依赖标准 URP，不修改 PackageCache，不依赖 HoUrp 私有 API。
- 首个参考路径规划为 WWMI 的 D3D11 抓帧；实际 API 写入每份 session。
- 先闭合一个角色/服装/场景，再扩充变体。

包的版本声明在 `package.json`；唯一测试工程位于包外
`Tests~/WUWA_URP/UnityProject`。游戏资产不进入 UPM。

## 代码组织

| 目录 | 后续职责 |
| --- | --- |
| `Runtime/Shaders/Character` | 按实际材质/variant 划分的 Shader 入口 |
| `Runtime/Shaders/Character/Includes` | 已确认的采样、表面、光照、通道解码与 pass 共用逻辑 |
| `Runtime/Rendering` | 公开 URP Renderer Feature / RenderGraph 接入 |
| `Runtime/Materials` | 自有默认配置；完成输入合同后再创建 |
| `Editor/MaterialUI` | 中英参数 UI、分组、通道提示、来源索引 |
| `Editor/Importers` | 原资源到 Unity 的显式映射与一致性检查 |
| `Documentation~` | 技术合同、来源、验证范围 |
| `Tools~` | 不参与 Unity 导入的开发工具 |

首次加入 C# 时再建立 Runtime / Editor asmdef。不会预设 shader 数量、
贴图槽位数量或沿用终末地材质字段。

## 材质与渲染扩展候选

| 研究项 | 首选落点 | 需确认的原始证据 | 当前状态 |
| --- | --- | --- | --- |
| 表面颜色、法线与遮罩 | Character Shader/HLSL | PS 采样、纹理格式、sRGB 与通道运算 | 两帧与静态资产已匹配，Body 解码局部移植中 |
| Face / Hair / Eye / Cloth 分支 | 材质 variant / keywords | 原 material parent、开关、draw 与 shader 对应 | 待取证 |
| 描边与顶点通道 | 对应几何 pass | VS 输入、顶点色、额外 UV、法线/切线与 draw 状态 | 待取证 |
| 角色阴影与局部灯 | 材质输入或可选 Feature | caster/receiver、shadow RT、CB、空间变换 | 待取证 |
| 屏幕空间遮蔽/边缘与深度 | 可选 Renderer Feature | depth/normal/RT 读写、draw 顺序 | 待取证 |
| 曝光、Bloom、色调映射与合成 | URP 配置或必要的独立 pass | 角色之后的 RT 消费链与颜色空间 | 待取证 |
| 时间、抖动与上采样 | 独立验收项 | 多帧输入、历史 RT、运动向量与设置 | 待取证 |

“首选落点”是规划，不是对原游戏算法的判断。单个 PS 的近似不能作为整帧还原验收。
每项扩展先记录输入、输出、格式、坐标、pass 顺序和来源，
再决定标准 URP 材质本身是否足够、是否需要新增 Feature。

## 迁移验证顺序

先确认 mesh streams / 坐标与骨骼，再确认原始纹理与采样/颜色空间，
然后逐项实现材质、灯光与合成。每轮保留固定相机、姿势、光照和画质的参考帧。
动画只先接入一条可追溯的验证动作，不将动作库整理变成首个 Shader 闭环的前置任务。
