# Cloth Weighted OIT 阴影接收面测试

夹具从 Cloth 包绘制生产的 `HoOITShadowReceiver` 和 `HoOIT` pass。它以私有深度绘制两层接收面，并读回实际 `HoOIT` 的 revealage，核对显示覆盖。每层候选使用 `R32G32_UInt`，R 保存设备深度的原始位，G 的低 16 位保存完整 owner，高 16 位保存 UNorm16 覆盖率。夹具在取样时将设备深度转换成线性眼深。

| 验证项 | 通过条件 |
| --- | --- |
| 显示覆盖和遮挡 | alpha floor、材质 Cull 及相机不透明深度对接收面和实际 OIT 的影响一致。 |
| 接收 Pass | 禁用接收 Pass 的材质无候选。相同材质仍贡献相同的 OIT revealage。 |
| 绘制顺序 | 用渲染队列反转前后片元的提交顺序，两层的 RGBAFloat 整图 SHA-256 保持一致。 |
| 身份和深度 | 不同 owner、同 owner 不同深度分别匹配自己的层。没有唯一匹配时返回全亮。 |
| 第三层 | 第三层查询全亮，仍参与真实 OIT 混合，且前两层候选保持原值。 |

## 复跑

使用 Unity `6000.3.15f1`，在启用屏幕阴影 ABI 1 的独立 HoURP 17.3 工程接入当前 Cloth 包。可用上一级说明中的 `prepare_validation.py` 创建工程。将本目录的 `.cs` 和 `.shader` 复制到该工程的 `Assets/Editor`。需要 RenderGraph、线性色彩空间和图形设备。

```powershell
$env:HO_CLOTH_RECEIVER_OUTPUT = 'D:/Temp/ClothOITReceiver/d3d11'
New-Item -ItemType Directory -Path $env:HO_CLOTH_RECEIVER_OUTPUT | Out-Null
unity run $project --editor-version 6000.3.15f1 --timeout 300 --no-tail --no-accelerator `
  --log-file "$env:HO_CLOTH_RECEIVER_OUTPUT/unity.log" -- `
  -force-d3d11 --burst-disable-compilation -executeMethod HoClothReceiverProbe.Run
```

D3D12 使用新的输出目录与 `-force-d3d12`。通过时日志包含 `HO_CLOTH_RECEIVER_P3C_OK`，`cloth-receiver-report.json` 的 `passed` 为 `true`。报告记录左右探针、覆盖数、整图哈希和线性 EXR。

旧预览版在 D3D11 与 D3D12 各通过 26 个样本，26 对 EXR 文件哈希一致。预览关闭后候选覆盖为 0，OIT revealage 仍为 `0.5200195`。双层的 OIT revealage 为 0.10，第三层阴影查询中性时，三层的 OIT revealage 为 0.06。

实测视图为全视口、全分辨率、单采样正交 Base Camera 和默认 stencil。夹具自行调度 pass，并用 0.25 和 0.75 标记可见度取自哪一层。完整 WeightedOITRendererFeature 接线、逐层光照、Capture、相机堆栈和自定义 stencil 需要各自的集成验证。
