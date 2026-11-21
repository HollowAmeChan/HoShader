# 包开发工具

`Viewer.ps1` 用于打开、初始化和验证包外唯一 Unity Viewer 工程。
默认 `-Action Open` 只打开工程及正式场景，进入编辑器 Play Mode 即可使用。
`Setup` 复建场景，`Validate` 在编辑器 Play Mode 验证；无需构建独立程序。
`BuildPlayer` / `Player` 只保留作历史兼容入口，不属于常规工作流。
执行 batch 动作前保存并关闭 WUWA 工程；不会关闭其他 Unity 工程。
原始解包工具、第三方仓库与抓帧分析脚本位于 `D:\WUWA_unpack`。
测试场景、模型、贴图与报告位于包外唯一预览工程。

从仓库根运行 `python WUWA_URP/Tools~/documentation.py --check` 可离线检查当前文档链接和归档 SHA256；该命令不启动 Unity、不访问网络，也不读取被忽略的游戏资源。

P0 资源快照合同可用 `python WUWA_URP/Tools~/p0_reference_manifest.py` 生成到 `D:\\WUWA_unpack\\work\\viewer-validation\\p0-reference-manifest.json`。该清单保留 draw197 资源的文件 SHA256、格式和尺寸，并明确 JPEG 只能作 approximate-only 参考。

MRT6.w 的 AO/FFT 位域合同可用 `python WUWA_URP/Tools~/o6_contract.py --write D:\\WUWA_unpack\\work\\viewer-validation\\o6-contract.json` 验证。该检查遍历 256 个 AO 字节和 16 个 FFT nibble，确认解码保留 AO 高四位并独立返回 FFT 低四位。

Unity 菜单 `HoShader/WUWA/Render P1 Isolated Materials` 会按七个材质分区输出 fullbody 的 material、subsurface、shadow、normal、ramp 中间图。随后运行 `python WUWA_URP/Tools~/p1_approximate_report.py` 生成 `D:\\WUWA_unpack\\work\\viewer-validation\\p1-approximate-material-report.json`；它只用 native `o1/o3` JPEG 快照和隔离的 Unity 输出做差异排序，永远不会报告 lossless parity。
该报告同时写入本次 P1 的可重复合同：fullbody 相机/视口、烘焙网格 SHA256、P0 报告与资源 manifest SHA256，以及每个 slot 的 draw、VS/PS/output identity、尺寸和输入/输出 SHA256。
