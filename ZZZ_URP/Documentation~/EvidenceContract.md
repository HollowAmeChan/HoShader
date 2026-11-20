# 材料输入与证据合同

建立日期：2026-11-20。合同用于约束后续分析，不表示对应数据已齐全。

## 最小身份与来源

每份结论必须能回到游戏 build/资源版本、角色/服装、场景、工具版本和一次 capture session。
记录图形 API、输出/内部尺寸、render scale、AA/上采样、画质、时间与 Mods 状态。
未取得的字段写为 `unknown`，不能将文件夹日期当作已验证的游戏 build。

原始 ZZMI `FrameAnalysis-*` 的目录名、文件名和资源去重关系保留。原始 shader
bytecode/ASM 与反编译 HLSL 分开登记；派生图、DCC 导出和人工标注留在本地 analysis/output。
初期清点原始路径不要求改写 launcher，也不要求复制整批抓帧。

## 输入字段

| 类别 | 最小字段 |
| --- | --- |
| Static asset | 源 bundle/文件、对象类型与 pathID、工具与配置、依赖闭包、可用的原名称 |
| Draw / pass | session、draw ID、VS/PS/CS hash、RT 输入输出、blend/depth/stencil 状态 |
| Texture | stage/register、resource hash、原路径、格式、尺寸/mip、sRGB、sampler |
| Buffer / CB | stage/register、resource hash、原路径、byte offset/length、stride、原始字节 |
| Material | 静态对象引用、shader/keyword、scalar/vector/texture 参数、draw 匹配依据 |
| Mesh | 顶点/索引/submesh、输入布局、UV/顶点色、法线/切线、骨架/权重、坐标变换 |
| Animation | 原 clip/依赖、骨骼映射、bind pose、采样率/时长、根运动与导出变换 |
| Unity | 属性/keyword/pass、源证据 ID、解码/变换规则、导入配置和验证结果 |

3DMigoto shader hash、resource hash、Unity 对象标识与文件 SHA256 是不同命名域。
跨工具匹配必须写明字节范围、算法或绑定/引用依据，不按相似文件名直接等同。
GPU dump 的每个槽位先以原 stage/register 登记，再建立语义命名；不预先套用其他游戏字段。

## 材质合同最低闭环

1. 一个可定位的 draw 对应一组 mesh streams、shader、纹理/CB 与渲染状态。
2. 每个 Unity 材质属性有对应的原始槽位、参数或明确标为假设的来源。
3. 明确原纹理颜色空间、通道语义、采样器、UV 和必要的坐标/数据变换。
4. 固定参考条件，分别检查表面、光照、描边、阴影和后处理。
5. 保留误差、未知项和不覆盖的变体；单材质通过后再扩展角色与场景。

## 结论等级

- `observed`：由原文件、指令、引用、绑定或运行状态直接观察。
- `validated`：经控制实验或数值/图像对照支持，记录范围与操作。
- `hypothesis`：经验或推断，保留可反证条件。
- `unknown`：缺少证据。

PNG 预览不能替代原 GPU 纹理、mip、格式或 sRGB 记录。DCC 中不覆盖原始顶点通道；
法线重算、合并顶点、轴变换、缩放与动画重采样必须输出派生版本并记录操作。

## 验收层次

目录/JSON 静态检查、Unity 包导入、Shader 编译、单材质数值/图像、固定帧视觉、
动画/时序和 Player 分开记录。当前已有独立 Unity 导入、动画与材质局部数值/渲染验证；
各批次范围以 [ResearchStatus](ResearchStatus.md) 和对应机器报告为准，不能合并称为完整原游戏像素验收。
