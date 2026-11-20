# 工具与研究来源

调研日期：2026-11-20。以下保留公开上游资料与选型。
锁暝本机 build 的实际提取、准确版纹理和原始 shader 身份已验证，
当前范围见[锁暝表面合同](SuomingSurfaceContract.md)。

| 方向 | 上游 | 用法 |
| --- | --- | --- |
| 静态浏览与导出 | [4sval/FModel](https://github.com/4sval/FModel) | 已下载作为备用 GUI，未作为当前批处理主流程 |
| 底层解析 | [FabianFG/CUE4Parse](https://github.com/FabianFG/CUE4Parse) | 已构建版本固定的本地适配器，完成目标资源语义提取与 BC7Prep 修复 |
| FModel AES endpoint | [yarik0chka/wuwa-keys](https://github.com/yarik0chka/wuwa-keys) | 上游提供配置方法；密钥本地使用，不复制到本包 |
| ShaderMap | [WistfulHopes/UEShaderMapExtractor](https://github.com/WistfulHopes/UEShaderMapExtractor) | 材质 shader map、DXBC/DXIL、preshader 与 Material uniform buffer 关联候选 |
| 抓帧与注入 | [SpectrumQT/WWMI-Package](https://github.com/SpectrumQT/WWMI-Package) | 3DMigoto Hunting、FrameAnalysis、draw/shader/resource 证据 |
| Launcher | [SpectrumQT/XXMI-Launcher](https://github.com/SpectrumQT/XXMI-Launcher) | WWMI 配置与启动；以本机实际版本和 API 为准 |
| WWMI 模型/DCC 工具 | [SpectrumQT/WWMI-Tools](https://github.com/SpectrumQT/WWMI-Tools) | 从帧中抽取模型，辅助保留原始 vertex streams |
| 已有 WWMI 资源 | [SpectrumQT/WWMI-Assets](https://github.com/SpectrumQT/WWMI-Assets) | 对照角色资源结构，需核验版本与来源 |
| PSK/PSA 导入 | [DarklightGames/io_scene_psk_psa](https://github.com/DarklightGames/io_scene_psk_psa) | FModel → Blender 的候选桥接路线 |
| 现成材质实现 | [Hoyotoon/HoyoToon](https://github.com/Hoyotoon/HoyoToon) | 已包含鸣潮方向，但为 Built-in、GPLv3；作为有来源的算法对照 |
| 自动化候选 | [Herselfta/FModelCLI](https://github.com/Herselfta/FModelCLI) / [qzwtrp/vrepak](https://github.com/qzwtrp/vrepak) | GUI 同版本样本验证后再评估；原始 pak 提取不等于资源语义解析 |

当前三条链已建立：**CUE4Parse 静态资产 → WWMI 实际 GPU 绑定 → ShaderMap 交叉定位**。
精确覆盖范围见当前合同；工具支持不扩大为所有角色、版本或原游戏整帧等价。

## 版本与陷阱

- FModel 本次 `releases/latest` 指向 `nov-2026`，页面标记发布日期为 2026-10-31；
  实际安装时保留下载文件和 SHA256。
- 鸣潮需要 `GAME_WutheringWaves`，不能把普通 UE4.26 当作完整兼容设置。
- [CUE4Parse issue #375](https://github.com/FabianFG/CUE4Parse/issues/375)
  记录过游戏 3.5 的纹理数据变化；须核对解析器修复与实际 build。
- F8 帧转储不保证覆盖全部 shader 代码、无损纹理或 depth/stencil。
  [上游 Hunting 指南](https://github.com/SpectrumQT/WWMI-Package/blob/main/WWMI/Core/WWMI/Notifications/HuntingModeGuide.md)
  与 [d3dx.ini](https://github.com/SpectrumQT/WWMI-Package/blob/main/WWMI/d3dx.ini)
  分别说明标记导出与抓帧选项。
- 保留 HoyoToon 等第三方源码自身的许可；本包现有定制许可不自动覆盖它们，
  当前未将其代码移植进本包。

## Unity 一手资料

- [Unity 6.3 UPM 目录结构](https://docs.unity3d.com/6000.3/Documentation/Manual/cus-layout.html)
- [Unity Graphics / Unity 6.3 URP 包清单](https://github.com/Unity-Technologies/Graphics/blob/6000.3/staging/Packages/com.unity.render-pipelines.universal/package.json)：
  本次直接读取该分支确认 `version: 17.3.0`、`unity: 6000.3`。
  本地工程尚未执行 Package Manager 解析，安装结果仍待验证。

详细工具步骤、local WWMI 状态和抓帧清单在 `D:\WUWA_unpack\docs`。
