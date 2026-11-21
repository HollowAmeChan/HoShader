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
5. **进行中：**完整 Standard、Eye、Face 显式输入、真实 MatCap 数组与资产本地 MainTex/Tint/Overlay 已接入生产 Forward；原Face_D固定UV/mip0基础RGBA与完整颜色对照精确，原始aniso5保留。batch11四记录顶点附加光公式通过8,192组GPU样本/16组独立精确常量；batch12实际VS逐顶点计算/透视插值/三族传播通过288条/611,958像素，18组最终颜色对照最大差7.152557373e-7。累计86,016个GPU样本、107项既有材质集成检查、17项Editor输入检查通过，见 [资产本地基础色](AssetLocalBase.md)、[顶点附加光公式](VertexAdditionalLighting.md) 与 [实际VS接入](VertexAdditionalForward.md)。7原生色材质保持新source0/provided0/qualified0；native count/records/global、actor/Overlay/MatCap层表未闭合部分保持不可用，场景整体受光仍标候选。继续按本机证据评估无需Feature的局部公式与生产者；未知版本帧级一致性独立保留。
6. **已有验证基线：**固定标准 URP 工程可编译渲染、采样动画并输出机器报告；这些检查不等同于原游戏画面一致。需要独立 Feature 的生产者先记录在 [DeferredFeatureContract](DeferredFeatureContract.md)，当前保持不可用接口与零 Feature。

## 工具与参考边界

- 工具支持必须对应具体版本与实际导入结果，不能仅凭支持 Unity 就认定支持本地资源。
- 抓帧侧、静态导出侧、DCC 和参考材质实现分别登记来源、版本与许可证。
- 外部 Shader 可用于算法对照；纳入本包前单独核对许可，不默认复制代码。
- 无需改运行中的游戏、launcher 或其他研究工作区来完成本轮目录准备。

详细工具来源与验证优先级记录在本地 `D:\ZZZ_unpack\docs`，通过验证后再将
与包实现直接有关的结论写回本目录。

第13批新增 Standard/Face ShadowCaster 局部顶点链：8,192组GPU对照、27组独立常量数值精确通过。object/pancake与mask精确，最终投影最大误差1.907348633e-6；缺失输入与native资格仍分离。现有Character实际caster未改，下一道验收为默认关闭显式输入接入及真实depthRT；见 [ShadowCaster局部公式](ShadowCasterGeometry.md)。
