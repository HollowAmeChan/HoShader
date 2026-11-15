# 原景深可选 Renderer Feature

2026-11-15。`Runtime/Universal/EndfieldNativeDepthOfFieldRendererFeature.cs` 已在隔离工程完成实际 URP17 RenderGraph 检查。该检查关闭了指定受控输入下的 Feature 调度和登记前输入错误路径；真实角色预览的深度、运动、跨帧历史和最终景深画面仍未验收。

## 使用合同

可选程序集 `HoShader.ZMDURP.Universal` 引用基础 Runtime、Core 和 Universal；基础材质及基础 Runtime 不反向依赖此程序集。Feature 需显式加到使用 RenderGraph 的 renderer。未安装 Feature 或未提交当前相机时，不执行景深，不发布旧结果。

调用方创建 `EndfieldNativeDepthOfFieldGraph`，提供五个 compute、十一组精确尺寸/dispatch/raw CB，以及六个当前相机输入：depth、waterDepth、HDR scene、原编码 motion、previous down-scene 和 previous down-CoC。当前 Graph 的 depth/water/motion 入口是显式 RGBA32F 归一化合同；Feature 不负责生成、转换或猜测它们，也不把普通 URP velocity 当成原 motion。

调用方用 `EndfieldNativeDepthOfFieldSubmission(camera, graph, inputs)` 包装资源，并在每次目标相机渲染前 `Arm()`。一次 Arm 只被该相机的下一次有效渲染消费；重复 Arm 会拒绝，`CancelPending()` 可取消尚未登记的提交。只支持固定尺寸、完整 viewport、非 MSAA、非 XR 的 base camera；Graph 当前限定已验证的 D3D11 路径。

Feature 在 `BeforeRenderingPostProcessing` 登记一个 unsafe pass，显式声明六类外部输入为 Read、十四个去重后的 Graph target 为 ReadWrite；如有诊断 observer，其每个写入目标也必须声明。实际 dispatch 仍调用已验证的 `Graph.Record`，保留 112/114 同一 UAV 和 108/117 同一 scene 输入。

下游通过当前 `ContextContainer` 的 `EndfieldNativeDepthOfFieldProduct` 获取 `Output`，并在自己的 pass 声明 Read。该 handle 仅在当前 RenderGraph 内有效。Feature 不自动替换 cameraColor，不写全局“有效”标记；后续 Bloom、调色或显示消费者需明确接入。产品只在输入预检和 pass 配置成功后发布。

Submission 只拥有非 owning 的 RTHandle wrapper；Graph、输入、诊断目标以及 GPU 完成时机均由调用方管理。`CommandsRecorded` 仅表示命令已追加，不能据此推断 GPU 已完成。待所有 GPU 读者完成后，调用方才可 Dispose submission、Graph 或输入。登记后、执行回调前调用 Dispose 会拒绝。登记前被拒绝的输入可正常释放，且不会删除同相机其他合法提交。

**仍开放的异常边界：** 如果 `AddUnsafePass` 已返回，而后续配置或 builder Dispose 抛异常且执行回调永远没有发生，当前实现保守保留 wrapper 并阻止 Dispose；尚无自动 RenderGraph 结束/丢弃通知与恢复 API。不得在 catch 中提前释放可能仍被图引用的资源，也不得把本轮结果描述为所有异常生命周期都已关闭。

## 实际验证

Unity 6000.3.15f1 / Direct3D11 / Linear / RTX4060：六条受控链通过实际 renderer 和下游消费者运行，6 次 Graph.Record、66 次正式 dispatch、90 份原格式输出的 2,119,680 raw bytes 全部等于未修改原 DXBC。独审重新读取全部 1,207,296 个 decoded 分量及 CSV、90 份全零 XOR、162 份绑定 raw、120 个真实 producer 对象身份、112/114 alias、4,804 个 alpha 更新像素和六份下游 117 输出（393,216 bytes）。五个 compute、期望输出及固定容差未改。

新增 18 个实际 Feature API 负例覆盖构造 7 项、Arm 6 项、Declare 5 项。它们全部在任何 pass/import/Record/dispatch 前拒绝且不发布有效产品；11 个已创建 wrapper 的拒绝提交可释放，18 次后续合法 Arm 恢复成功。六条主链还分别检查登记期间 Dispose 拒绝和完成后重新 Arm/Cancel。未 Arm 前后、无关相机、重复 Arm 和取消检查保留。独审时全部 341 个本次预锁文件仍为原字节，包括 QualitySettings、GraphicsSettings 和旧场景。

此前 Feature v1 数值通过但独审发现 URP 修改了 Ultra AA 的一字节，因此源保全失败；原失败和按预锁 SHA 精确恢复的证据均保留。v2 检查器增加 AA/LOD/batching 恢复后通过。v3 再增加共享只读 `Graph.Validate`、登记前预检和上述真实负例。root 的第一次 v3 启动预建了输出目录，检查器正确拒绝且未执行 GPU 用例；改用全新输出和精确安装的 v3 checker 后才获得本页记录的通过结果。

| 证据（相对 `Tests~/ZMD_URP/`） | SHA256 |
|---|---|
| `Research/NativeDoFRendererFeatureV3_20261115/dof-feature-unity-manifest-v3.json` | `05AB9FD656341FE40DA9027C66B5AA40B013051E60FF16D78E7199C639B56765` |
| `UnityProject/TestResults/NativeDoFFeature-20261115-105259-990-v3/native-dof-feature-checks.json` | `163103C705B87747B725522384600E977282331AAAC6E6F013F96119412DACF9` |
| `Research/NativeDoFRendererFeatureV3_20261115/IndependentAudit-v3/feature-v3-actual-audit.json` | `02EFF7FEA68236DF2009E4469A1E693A16874D661F76D365E42686F0B62D5D7F` |
| `Research/NativeDoFRendererFeatureV3_20261115/root-installed-protected-before-v3.json` | `A2D525E56B8C015745F8F481CFF684969FDC0900B7F801D05A4EFE1AA86E2E78` |

Runtime Graph v3 SHA256 为 `5C3B45FBFC11DC12E5E1FAEAD1A0E5F4B4397077F8D8A2C79DAD1C22C966FB7F`；Feature 为 `67F993169B6ECAB19A679E2EB131771A68D976E8CA93C51ABD8607CA96B798B6`；checker 为 `383774894E037117EF31D9B8921DFB1FF4D0020121FCC3CDAF3D84A97538D622`。

复跑入口：

```powershell
& .\Tools~\Preview.ps1 -Action NativeDoFFeatureChecks -NativeDoFFeatureManifest '<dof-feature-unity-manifest-v3.json>'
```

使用隔离工程、当前 v3 manifest 和不存在的输出目录，同一工程串行执行。受控历史仍为合成数据；本页不验收真实输入格式、原 sampler 创建描述、相机 temporal history、动态 CB 或游戏同帧画面。原算法及前阶段证据见 [CapturedDepthOfField.md](CapturedDepthOfField.md)。
