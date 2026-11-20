# 证据合同

建立日期：2026-11-20。

## 最小身份

每份研究结论必须能回到游戏 build、角色/服装、场景、工具版本与一次 capture session。
记录图形 API、输出/内部尺寸、render scale、AA/上采样、画质、光追、
时间/天气和 Mods 状态。缺失数据写为未知，不使用“默认”代替实际核验。

原始 WWMI `FrameAnalysis-*` 保留完整目录、文件名、日志及去重资源关系；
shader bytecode/ASM 与反编译 HLSL 分开标明。ASM/字节码是原指令证据，
HLSL 是辅助阅读结果。派生图片、Blender 导出与人工标注放 `analysis` 或 `output`。

## 关联字段

| 类别 | 必需信息 |
| --- | --- |
| Draw / pass | session、draw ID、VS/PS/CS hash、输入输出 RT、深度/模板/混合状态 |
| Texture / buffer | stage、register、resource hash、格式、尺寸/stride、原始路径 |
| Material | Unreal asset path、材质实例/父链、参数名、scalar/vector/texture 与开关 |
| Mesh | 顶点/索引数、submesh、UV、顶点色、法线/切线、骨骼/权重与坐标变换 |
| ShaderMap | 原材质、ResourceHash/ResourceIndex、shader 类型/平台与工具版本 |
| Unity 实现 | 属性/keyword/pass、源证据 ID、变换/解码方式、验证结果 |

区分 UE ShaderMap hash、3DMigoto shader/resource hash 和文件 SHA256，
不能因为名称都是 hash 就直接等同。对跨工具匹配记录所用算法、字节范围或绑定依据。

## 结论等级

- **observed**：原文件、指令、绑定或运行状态可直接观察。
- **validated**：由控制实验/数值比对进一步支持，记录操作与范围。
- **hypothesis**：上游经验或本项目推断，保留待验证条件。
- **unknown**：尚缺证据。

导出 PNG 便于查看，但不能替代原始 GPU 纹理数据、格式、mip、采样器和 sRGB 记录。
原游戏顶点通道不在 DCC 中擅自合并、重算法线或清理；派生转换必须可追溯。

## 验收边界

分别记录：目录/JSON 静态检查、Unity 包导入、Shader 编译、单材质数值/图像、
固定帧视觉、动画/时序和 Player。某层通过不代表其余层已通过。
当前已取得锁暝静态资产、两份 WWMI 帧和精确 shader/参数证据，并实际启动官方 URP 工程；
已验证范围见[锁暝表面合同](SuomingSurfaceContract.md)。最终材质光照与整帧视觉仍待实现，
不能由资产导入或局部解码通过扩大验收范围。
