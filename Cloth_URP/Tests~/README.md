# Cloth URP 隔离验证

测试代码不随 UPM 编译，在新的私有工程中复制到 `Assets/Editor`。不操作 BREAK_URP，不安装 lilToon 或其它 HoShader 材质包。

准备示例（PowerShell，路径可更换）：

```powershell
python -X utf8 Cloth_URP/Tools~/prepare_validation.py --project D:/Temp/ClothChecks/Project --urp D:/Unity_Fork/HoUrp17.3.0 --config D:/Unity_Fork/HoUrpConfig17.0.3
unity run D:/Temp/ClothChecks/Project --editor-path 'C:/Program Files/Unity/Hub/Editor/6000.3.15f1/Editor/Unity.exe' --timeout 1200 --log-file D:/Temp/ClothChecks/validation.log --no-tail --format json -- -force-d3d12 -executeMethod ClothValidation.Run
```

`ClothValidation.Run` 设置隔离工程为 Linear，然后执行：

- 包解析、无 lilToon 依赖、15 个 Pass 和少量有代表性的关键字组合编译。
- Forward+ / APV L2 / Tension / Ho 阴影 / Ho Rim / Layers / Cookies / Probe Atlas 组合编译，覆盖采样器上限风险。
- 七 MRT 的实际输入与 Owner 读回；独立／打包输入等价、缺图回退、默认贴图倍率、F0 权重、Tension 拉伸／压缩／无数据回退与法线输出。
- 真实 URP 逐灯 GGX、丝向方向、退化切线、Cubemap 与直接高光独立、旧 PLR 全局输入不影响 Cloth、预乘透明及裁切的 GPU 读回。
- 描边附件的屏幕宽度、Owner、关闭和透明回退。清除读回目标独立于可能被渲染列表剔除的空 Pass，避免读取上次绘制。
- 当前材质编辑器（原版 LWGUI 或原生回退）、多选 Layout / Repaint 不改材质数据或 dirty 状态；显式修改的 Undo；保存、卸载并重载材质资产。框架切换后不再检查已退役的自研语言与折叠缓存。

每组均有 `CLOTH_*_OK` 标志，完整入口最终输出 `CLOTH_VALIDATION_OK`。可按类单独运行受修改影响的检查；不需要重复进行全变体编译。

这是程序生成的少量代表夹具，不代表 BREAK_URP 已迁移、旧材质逐个视觉等价、所有平台／所有变体通过。实际结果与版本见 `Documentation~/Validation.md`。

## 物体描边与 Stencil

复制 `Editor/ClothOutlineCompatibilityChecks.cs` 到私有标准 URP 工程，以 `-executeMethod ClothOutlineCompatibilityChecks.Run` 在 D3D11 或 D3D12 运行。夹具自行建立相机与目标，验证物体宽度、近距因子、顶点／GD 修正和安全回退、可见／Ho 壳覆盖一致，以及真实 DepthOnly 写入、Forward／Geometry 比较与独立 Outline Stencil。结果与未决项见 [兼容记录](../Documentation~/OutlineCompatibility.md)。

## Weighted OIT 阴影接收面

[双层接收面 GPU 夹具](HoOITReceiver/README.md)使用当前 Cloth 包的接收 pass 和实际 `HoOIT` pass，验证覆盖、队列顺序和深度身份匹配。
