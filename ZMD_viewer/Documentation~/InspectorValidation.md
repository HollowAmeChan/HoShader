# 材质 Inspector 与贴图注册表验收

本页维护查看器工程对唯一 `ZMD_URP` Shader Inspector 的集成验证。
不把静态源码检查、Editor 真实资源加载、GUI 交互和 GPU 画面合并成一个通过结论。

## 已完成的静态检查

2026-11-16，在 `D:/Unity_Fork/HoShader` 执行：

```powershell
python ZMD_URP/Tools~/texture_registry.py --check
```

结果：`passed=true`，22 个 Character 固定材质槽、15 个同帧纹理输入、39 个原始
Texture 元数据对象，0 errors。注册表 SHA256：
`4fa196ca1f36721388d2484d4cd32fc4fce269f30d90ec67a7ae7d2b81b66516`。

该检查核对 Shader texture property 覆盖、重复 ID、直接消费者源码、证据文档与
JSON / 生成 Markdown 同步。它不运行 HLSL，不证明画面一致，也不替代完整 mip
payload 校验。

## Editor 真实加载审计

本地测试源码：`ZMD_viewer/Tests~/Editor/EndfieldViewerInspectorAudit.cs`（相对仓库根）。
唯一工程现位于仓库根 `Tests~/ZMD_viewer/UnityProject`，绝对路径为
`D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`。审计在该工程读取 AssetDatabase、ShaderUtil 和生产 registry
实现，不导入纹理、不保存材质、不更改选中场景。另用两份未保存临时材质调用真实
贴图中控应用/Undo 路径，完成后只销毁自身临时对象。

```powershell
& ZMD_viewer/Tools~/Viewer.ps1 -Action InspectorAudit
```

执行入口：
`HoShader.ZMD.Viewer.Tests.Editor.EndfieldViewerInspectorAudit.Run`。
非退出 API 为 `Audit()` 或 `Audit(string outputDirectory)`，供根代理串行集成。
默认报告：`TestResults/ViewerInspector/inspector-audit.json`（相对唯一 Unity 工程）。

工程此前曾嵌套在本地 viewer UPM 包的 `ZMD_viewer/Tests~/UnityProject` 内。
[移动前身份探针](../../Tests~/ZMD_URP/Research/ViewerMigration_20261116/nested-path-identity-before.json)
证明：对应编译 Type 存在时，三个抽查官方包 MonoScript 的 `GetClass` 仍为空，且
`FileUtil.GetLogicalPath` 将 PackageCache 脚本映射到了外层 viewer 包的 Tests~ 路径。
完整重建 Library 后仍观测到相同异常。当前采用移动同一原工程到包根之外的目录布局，
未创建测试工程副本；新位置对照与本审计结果仍待实际执行后补入。详情见
[工程路径与脚本身份记录](ProvenanceAndStageAudit.md#唯一测试工程的路径与脚本身份问题)。

审计分别记录：

- AssetDatabase 实际加载 registry TextAsset，并与磁盘 JSON 比较。
- ShaderUtil 的全部 texture property 与生产 registry 的固定槽精确相等。
- 实例化生产 ShaderGUI，调用生产 registry `Read` 与真实 assigned 资源的导入提示。
- 每份主体材质至少有本家族适用的原始纹理观测；默认 builtin 纹理单列，不将其
  当作用户导入资源制造颜色空间警告。
- 真实 Texture2D 尺寸、格式、sRGB 和 mip 数与该 build 的原 header 逐绑定比较。
- 全部枚举材质的文件前后 SHA256，另列十份已保留的主体材质。
- 使用临时 Character / URP Unlit 混合材质选择，按稳定 slot ID 暂存候选并调用
  生产 `Apply`：匹配 Shader 得到候选，非 Endfield 的同名 `_BaseMap` 保持原值，双方
  ST 和关键词保持。`Undo.PerformUndo` 必须恢复；临时材质与贴图最终销毁。
- 39 个 baseline build 对象与至少 15 个既有 runtime 输入身份；允许注册表以后追加
  其它 build。原资源的 payload SHA 仅作为来源记录，不冒称此审计重新读取了 raw bytes。

当前新增审计源码已完成，实际 Unity 运行结果由根代理串行验证后补入；本页尚不宣称
这一步已通过。迁移前的旧报告不能替代迁移后这一步。

## GUI 与画面边界

审计不会在非 `OnGUI` 上下文强行执行 ShaderGUI。其报告明确保持
`onGuiExecuted=false`、`gpuOrVisualParityClaim=false`。临时对象测试覆盖实际候选应用与
Undo 函数，但没有模拟鼠标或绘制 Inspector；面板布局与真实 Game / Player 渲染仍须
分别检查，不能仅凭 ShaderGUI 类型可创建就称所有交互已验收。

固定槽及通道见 [TextureRegistry](../../ZMD_URP/Documentation~/TextureRegistry.md)，
压缩、解压、保真导入和消费见
[TextureWorkflow](../../ZMD_URP/Documentation~/TextureWorkflow.md)。
`BC7 sRGB` skin LUT 与 `RGBA16F Linear` 后处理 log LUT 是不同合同，不能使用
“所有 LUT 都线性”的统一规则。
