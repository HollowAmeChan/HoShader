# 研究状态与实施顺序

截至 2026-11-21，首个角色静态输入、动画及独立 Unity 工程已验收，现暂停 Viewer 交互开发，
逐项还原材质。首批安装版 Standard 的 UV/法线/TBN/五区与 M/A 通道已实现并通过 GPU 数值验证，
最终光照仍为候选。用户提供的 ZZMI 帧已建立角色和纹理的对应，capture build 与安装版的 shader
身份未匹配，且 CB 布局不同；两者不能混用偏移。完整来源、限制和机器报告以
`D:\ZZZ_unpack\docs\ExtractionProgress.md` 与 `D:\ZZZ_unpack\work` 为准。

## 推进顺序

1. **已完成：**清点现有帧、容器和配置；九组 DDS payload 精确对应，包含四张 Diffuse 的 draw/纹理槽映射。安装版 shader/CB 名称与偏移已导出；抓帧版本另行保留未知。
2. **已完成：**记录当前安装版为 ZZZ 3.3.0，固定 ZZZ 专用 AnimeStudioUltimate 和 CAB/source/offset 提取方式。
3. **已完成：**首个角色选择为“照”（`XiaoZhao`），模型、18 个纹理对象、八个材质、Avatar/骨架和来源链已导出。
4. **已完成：**`Avatar_Female_Size00_XiaoZhao_Ani_UI_MainPage_01` 已导出并在 Blender 验证绑定及五点姿态/网格变化。
5. **进行中：**第四批已将完整 Standard 显式输入颜色链接入生产 Forward，45 组光栅 fixture 与 12 项实际 uniform 上传检查通过；Eye 完整颜色/雾/天气/预乘链再通过 8,192 个样本，累计 53,248 个 GPU 样本。所有四个可见网格已恢复原生 RGBA，Face UV3 已恢复。详见 [完整消费者与 Eye](SuppliedForwardAndEye.md)。下一步接入 Eye 实际 Forward 并验证 Face 完整消费者；actor/global/overlay/MatCap 等未闭合的生产者保持不可用，场景普通 URP 受光仍标候选。
6. **已有验证基线：**固定标准 URP 工程可编译渲染、采样动画并输出机器报告；这些检查不等同于原游戏画面一致。需要独立 Feature 的生产者先记录在 [DeferredFeatureContract](DeferredFeatureContract.md)，当前保持不可用接口与零 Feature。

## 工具与参考边界

- 工具支持必须对应具体版本与实际导入结果，不能仅凭支持 Unity 就认定支持本地资源。
- 抓帧侧、静态导出侧、DCC 和参考材质实现分别登记来源、版本与许可证。
- 外部 Shader 可用于算法对照；纳入本包前单独核对许可，不默认复制代码。
- 无需改运行中的游戏、launcher 或其他研究工作区来完成本轮目录准备。

详细工具来源与验证优先级记录在本地 `D:\ZZZ_unpack\docs`，通过验证后再将
与包实现直接有关的结论写回本目录。
