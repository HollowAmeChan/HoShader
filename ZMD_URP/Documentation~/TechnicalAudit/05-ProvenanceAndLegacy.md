# 来源、遗留实现与替换规则

本审核将“当前生效实现”“兼容序列化/历史研究”“外部专有资产”分开。去除二次复刻依赖靠当前实际引用与输入替换证明；删除作者名或文件名不会改变来源。原证据、MIT等声明、付费SDK和游戏资源的各自边界继续保留。

## 来源分层

| 来源 | 用途与证据优先级 | 允许得出的结论 |
| --- | --- | --- |
| 用户游戏capture的DXBC/CB/资源；原bundle DTO/type tree/材质/mesh | 原目标身份、选中branch、实际运算/状态；有build/event/hash | 仅对明确捕获/variant/状态成立，不自动推广到未捕获角色 |
| 本机实现的受控原程序回放与未改oracle | 验证恢复公式/调度/格式；保留原expected与负例 | 该输入范围内算术或raw一致，不等于live producer或游戏整帧 |
| HoShader/HoURP自有集成 | URP Game相机、RenderGraph资源/receiver、UI、viewer | 自有适配可工作；仍须标出与原协议区别 |
| MIT公开Endfield社区项目 | 初期材质/贴图/场景研究，交叉验证命名和思路 | 不能盖过原程序证据，不能把社区约定称原式 |
| 新杨XIYAG Goo Blender工程 | 初始本地舞台/材质研究与比较 | 未查明其许可前不把其自编node/贴图/导出资源加入可分发包 |
| Warfarin Studio部署 | 当前交互和工程组织参考 | 未确认查看器本体source/license，仅独立实现概念 |
| Magica Cloth1本地SDK | 原MC1派生数据的本地预览 | 付费SDK不再分发；本地strict补丁要明确记录 |

## 仍在代码或资源里的历史项目

| 项目 | 截至 2026-11-16 的记录 | 处理原则 |
| --- | --- | --- |
| `_FaceSDFChannelMode`的GooAngle、`_FaceSDFGooCenter/Sharpness` | 仍在Character Properties/Input/Lighting；正式Face保存值3 NativeWrapped，不执行GooAngle分支 | UI放历史比较；保留序列化兼容。不改名继续当原式，不强行删属性破坏fixture |
| 旧Kajiya/broad/aniso/LUT BRG/Y-flip | 历史兼容/可调路径；原导入选择原公式与LUT layout、关闭额外艺术波瓣 | 不作为正式默认调参。删前按受控负例与历史研究依赖决定 |
| `EndfieldPreviewBuilder`的XIYAG stage material names | 旧研究builder仍存在；`Preview.ps1 -Action Build`现须显式`-AllowLegacyResearchBootstrap`，普通正式入口为viewer Configure | 正式setup走已保存原场景；历史初始化不能悄悄作为当前入口 |
| scene的旧stage root名 | Setup v3已按真实语义改名，历史来源继续留在审计 | 改名不改变网格/材质来源，也不单独证明依赖清理 |
| `EndfieldUIStage.fbx` prefab | Setup v3完全unpack一个旧实例，保存重开后155项依赖闭包中无`/MenuStage/`；原mesh/material仍保留来源身份 | 旧prefab依赖移除已有证据；同帧视觉A/B与其余环境来源单独验收，不删除历史忽略资产 |
| Goo环境equirect/reflection | 旧研究资源仍保留；正式场景的旧 StudioReflection 精确绑定已清理，保存重开后依赖命中为 0 | 正式绑定原 CharInfo cube，Cloth 继续原 BC6H；当前清理不替代原环境 winner / live exposure 或全场景视觉验收 |
| 旧独立native replay场景/shader | 受控oracle或研究，不是第二套交付预览 | 保留忽略研究；正式viewer只引用一个生产链 |

当前来源说明见[查看器指南](../../../ZMD_viewer/Documentation~/Guide.md#来源与许可)，实际修改、hash 和各轮回查边界留在[历史来源审计](../../../ZMD_viewer/Documentation~/Archive/2026-11/ProvenanceAndStageAudit.md)。本次文档归档没有删除资源、重命名旧 research 或更改 shader 算法。

## 现有引用与许可

[历史研究记录](../Archive/2026-11/Research.md)保留固定快照来源，当前许可规则统一见[查看器指南](../../../ZMD_viewer/Documentation~/Guide.md#来源与许可)：

- `congyuxiaoyoudao/Endfield_Character_Rendering`，commit `2634c570011f0dd2c9199dc0e719136c69ca933e`，MIT；[项目许可](https://github.com/congyuxiaoyoudao/Endfield_Character_Rendering/blob/2634c570011f0dd2c9199dc0e719136c69ca933e/LICENSE.txt)。
- `chris0214/Arknights-Endfield-MME-Shader`，commit `f9e90932a25678101e3e28a8d91663fa0706a4ed`，MIT及游戏资产边界；[项目许可](https://github.com/chris0214/Arknights-Endfield-MME-Shader/blob/f9e90932a25678101e3e28a8d91663fa0706a4ed/LICENSE)。
- `ShiyumeMeguri/FractalMiner` 固定资源/元数据研究目录；不能从其软件许可推导游戏素材分发权。

上表是已有研究记录，并非本次重新授权。若实际复制或改写第三方可版权源码，需保留对应全文notice和准确文件清单；仅在研究文档放链接不能替代应随源分发的声明。本档案不把已恢复的原程序、第三方实现或专有资源自动声明成Hollow独有。

`ZMD_URP/LICENSE.md`只覆盖Hollow创作并拥有权利的部分，原文已经排除Unity、第三方SDK/素材和客户资源。新viewer独立实现自己的C#/UXML/USS，不复制未确认许可的网页代码，也不打包其字体/图标/游戏资产。

## 来源替换的验收条件

必须同时记录旧引用/来源、替代的原source identity、数据/算法差异、实际当前引用闭包、保存重开与A/B。若原资源尚缺，公开标记未支持/适配，不以社区近似默认值填入后声称原生。兼容属性保留和当前依赖清除不矛盾；前者服务可复核历史，后者服务唯一正式生产链。
