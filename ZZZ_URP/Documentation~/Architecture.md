# 架构与标准 URP 边界

更新：2026-11-21。架构与完整受光流程仍有候选部分；已资格验收的安装版局部输入见
[StandardSurfaceInputs](StandardSurfaceInputs.md)，外部生产者边界见 [DeferredFeatureContract](DeferredFeatureContract.md)。

## 基线

- Unity `6000.3.15f1` / 官方 URP `17.3.0`，以包清单声明为准。
- 不修改 PackageCache，不调用 HoUrp 私有 API，不依赖其他游戏还原包。
- 先闭合一个角色、服装、场景和姿势，再增加材质与状态变体。
- 独立验证工程位于 `Tests~/ZZZ_URP/UnityProject`，游戏数据留在包外。

## 代码组织

| 目录 | 后续职责 |
| --- | --- |
| `Runtime/Shaders/Character` | 由实际 draw/pass/variant 决定的 Shader 入口 |
| `Runtime/Shaders/Character/Includes` | 有来源的采样、解码、光照与 pass 共用逻辑 |
| `Runtime/Rendering` | 公开 URP Renderer Feature / RenderGraph 接入 |
| `Runtime/Materials` | 自有默认配置，不包含游戏纹理 |
| `Editor/MaterialUI` | 参数 UI、通道提示、来源索引与未知项提示 |
| `Editor/Importers` | 资源到 Unity 的显式映射和一致性检查 |
| `Documentation~` | 可提交的技术合同、来源边界和验收记录 |
| `Tools~` | 不参与 Unity 导入的开发辅助工具说明 |

当前运行时以 Character Shader/HLSL 为主，C# 验证工具在包外 `Tests~` 中。后续新增包内 C# 时再建立对应 asmdef。
材质槽位和参数按选定原生程序逐项核对，描边实现与额外 Shader 数量保留待研究。

## 研究项与实现候选

| 研究项 | 需取得的证据 | 实现候选 |
| --- | --- | --- |
| 表面颜色、法线、遮罩与 ramp | PS 采样、纹理格式/sRGB、sampler、通道计算 | Character Shader/HLSL |
| 脸、头发、眼睛、皮肤与服装分支 | 原始材质参数、draw/shader 关系、关键字 | 显式材质/variant |
| 描边、顶点通道与几何变形 | VS 输入布局、顶点色、UV、法线/切线、draw 状态 | 几何 pass 或独立策略 |
| 阴影、局部灯和受光 | shadow RT、CB、caster/receiver、空间变换 | 材质或必要的 Feature |
| 深度、屏幕空间与合成 | RT 读写、格式、深度/模板、顺序 | 公开 URP 扩展点 |
| 曝光、Bloom、色调映射 | 后处理消费链、颜色空间和输出设置 | URP 配置或专用 pass |
| 动画与时间变化 | 原骨架、bind pose、clip、参数及多帧证据 | 独立的动画/时序验收 |

先确认 mesh streams、坐标与骨架，再确认纹理采样与颜色空间，然后闭合材质和合成。
游戏静态导出与 GPU draw dump 分别保留；抓帧中的变形后网格不能自动视为原始蒙皮资产。

固定相机、姿势、灯光和输出尺寸建立对照。单张图的相似度不等同于动画、时序或整帧还原。
