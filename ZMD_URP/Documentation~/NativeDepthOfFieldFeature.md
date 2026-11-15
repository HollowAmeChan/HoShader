# 原景深可选 Renderer Feature

2026-11-15。`Runtime/Universal/EndfieldNativeDepthOfFieldRendererFeature.cs` 已在隔离工程完成默认 `NormalizedRgba32` 与显式 `NativeDepthMotion` 两路实际 URP17 RenderGraph 检查。指定受控 D32S8/R10 输入下的完整链、Feature 调度和登记前拒绝路径已通过；来自真实角色场景的深度、运动、跨帧历史和最终景深画面仍未验收。

## 使用合同

可选程序集 `HoShader.ZMDURP.Universal` 引用基础 Runtime、Core 和 Universal；基础材质及基础 Runtime 不反向依赖此程序集。Feature 需显式加到使用 RenderGraph 的 renderer。未安装 Feature 或未提交当前相机时，不执行景深，不发布旧结果。

调用方创建 `EndfieldNativeDepthOfFieldGraph`，提供五个 compute、十一组精确尺寸/dispatch/raw CB，以及六类当前相机输入：depth、waterDepth、HDR scene、原编码 motion、previous down-scene 和 previous down-CoC。保留三参数构造 `new EndfieldNativeDepthOfFieldGraph(computes, stages, samplerPolicy)`，默认仍为 `InputViewMode.NormalizedRgba32`；其 depth/water/motion 的 RGBA32F 合同与原有验证不变。

显式第四参数 `InputViewMode.NativeDepthMotion` 直接接入原格式：depth 与 waterDepth 必须是**同一个**已创建、纯深度、单采样/单 mip 的 `D32_SFloat_S8_UInt` RenderTexture，107 两槽均明确绑定 `RenderTextureSubElement.Depth`；motion 必须是纯颜色 `A2B10G10R10_UNormPack32` RenderTexture，直接保留 R10 typed SRV 及硬件采样。独立水深 producer 尚无证据，不能用另一张 D32 纹理替代观测到的共享资源。未知 mode、错误格式/视图及采样合同均拒绝，不自动降级或转成 RGBA32F。R10 展开为 RGBA32F 后的 Linear 采样已实测不等价，不能放宽比较来绕过。

两种模式都由调用方保留 scene 的 packed R11、previous down-scene 的 packed R11 和 previous down-CoC 的 R16 输入。Feature 不负责生成、转换或猜测当前输入/历史，也不把普通 URP velocity 当成原 motion。

调用方用 `EndfieldNativeDepthOfFieldSubmission(camera, graph, inputs)` 包装资源，并在每次目标相机渲染前 `Arm()`。一次 Arm 只被该相机的下一次有效渲染消费；重复 Arm 会拒绝，`CancelPending()` 可取消尚未登记的提交。只支持固定尺寸、完整 viewport、非 MSAA、非 XR 的 base camera；Graph 当前限定已验证的 D3D11 路径。

Feature 在 `BeforeRenderingPostProcessing` 登记一个 unsafe pass，显式声明六类外部输入为 Read、十四个去重后的 Graph target 为 ReadWrite；如有诊断 observer，其每个写入目标也必须声明。实际 dispatch 仍调用已验证的 `Graph.Record`，保留 112/114 同一 UAV 和 108/117 同一 scene 输入。

下游通过当前 `ContextContainer` 的 `EndfieldNativeDepthOfFieldProduct` 获取 `Output`，并在自己的 pass 声明 Read。该 handle 仅在当前 RenderGraph 内有效。Feature 不自动替换 cameraColor，不写全局“有效”标记；后续 Bloom、调色或显示消费者需明确接入。产品只在输入预检和 pass 配置成功后发布。

Submission 只拥有非 owning 的 RTHandle wrapper；Graph、输入、诊断目标以及 GPU 完成时机均由调用方管理。`CommandsRecorded` 仅表示命令已追加，不能据此推断 GPU 已完成。待所有 GPU 读者完成后，调用方才可 Dispose submission、Graph 或输入。登记后、执行回调前调用 Dispose 会拒绝。登记前被拒绝的输入可正常释放，且不会删除同相机其他合法提交。

**仍开放的异常边界：** 如果 `AddUnsafePass` 已返回，而后续配置或 builder Dispose 抛异常且执行回调永远没有发生，当前实现保守保留 wrapper 并阻止 Dispose；尚无自动 RenderGraph 结束/丢弃通知与恢复 API。不得在 catch 中提前释放可能仍被图引用的资源，也不得把本轮结果描述为所有异常生命周期都已关闭。

## 实际验证

此前 v3 的默认归一化入口在 Unity 6000.3.15f1 / Direct3D11 / Linear / RTX4060 上通过：六条受控链经实际 renderer 和下游消费者运行，6 次 Graph.Record、66 次正式 dispatch、90 份原格式输出的 2,119,680 raw bytes 全部等于未修改原 DXBC。独审重新读取全部 1,207,296 个 decoded 分量及 CSV、90 份全零 XOR、162 份绑定 raw、120 个真实 producer 对象身份、112/114 alias、4,804 个 alpha 更新像素和六份下游 117 输出（393,216 bytes）。五个 compute、期望输出及固定容差未改。

新增 18 个实际 Feature API 负例覆盖构造 7 项、Arm 6 项、Declare 5 项。它们全部在任何 pass/import/Record/dispatch 前拒绝且不发布有效产品；11 个已创建 wrapper 的拒绝提交可释放，18 次后续合法 Arm 恢复成功。六条主链还分别检查登记期间 Dispose 拒绝和完成后重新 Arm/Cancel。未 Arm 前后、无关相机、重复 Arm 和取消检查保留。独审时全部 341 个本次预锁文件仍为原字节，包括 QualitySettings、GraphicsSettings 和旧场景。

此前 Feature v1 数值通过但独审发现 URP 修改了 Ultra AA 的一字节，因此源保全失败；原失败和按预锁 SHA 精确恢复的证据均保留。v2 检查器增加 AA/LOD/batching 恢复后通过。v3 再增加共享只读 `Graph.Validate`、登记前预检和上述真实负例。root 的第一次 v3 启动预建了输出目录，检查器正确拒绝且未执行 GPU 用例；改用全新输出和精确安装的 v3 checker 后才获得本页记录的通过结果。

| 证据（相对 `Tests~/ZMD_URP/`） | SHA256 |
|---|---|
| `Research/NativeDoFRendererFeatureV3_20261115/dof-feature-unity-manifest-v3.json` | `05AB9FD656341FE40DA9027C66B5AA40B013051E60FF16D78E7199C639B56765` |
| `UnityProject/TestResults/NativeDoFFeature-20261115-105259-990-v3/native-dof-feature-checks.json` | `163103C705B87747B725522384600E977282331AAAC6E6F013F96119412DACF9` |
| `Research/NativeDoFRendererFeatureV3_20261115/IndependentAudit-v3/feature-v3-actual-audit.json` | `02EFF7FEA68236DF2009E4469A1E693A16874D661F76D365E42686F0B62D5D7F` |
| `Research/NativeDoFRendererFeatureV3_20261115/root-installed-protected-before-v3.json` | `A2D525E56B8C015745F8F481CFF684969FDC0900B7F801D05A4EFE1AA86E2E78` |

上述历史 v3 的 Runtime Graph SHA256 为 `5C3B45FBFC11DC12E5E1FAEAD1A0E5F4B4397077F8D8A2C79DAD1C22C966FB7F`；Feature 为 `67F993169B6ECAB19A679E2EB131771A68D976E8CA93C51ABD8607CA96B798B6`；其默认模式 checker `383774894E037117EF31D9B8921DFB1FF4D0020121FCC3CDAF3D84A97538D622` 保留未改。

### NativeDepthMotion 与默认入口回归

随后以未修改原 DXBC 独立执行真 D32S8/R10 输入的 107/108，再将其输出的原存储字节传给原 109–117；114 使用新原 112 输出作为 RawPayload seed，并在 dispatch 前读回核对。新 oracle 保留 90 份原输出，没有把旧 RGBA32F expected 或 Unity 输出替作原程序预期。五个生产 compute 未改。

同一 Unity 6000.3.15f1 / D3D11 / Linear / RTX4060 实际执行 `NativeDepthMotion`：六次 Graph.Record、66 次正式 dispatch、90 份输出共 2,119,680 bytes 全部逐 raw 相同。独审重算 1,207,296 个 decoded 分量和 CSV 行、90 张全零 XOR、162 份绑定 raw、120 条实际 producer 对象边、六个 112/114 同 UAV 和六个 108/117 同 scene；4,804 个 alpha texel 改动而 RGB 位型保留。12 个深度槽明确使用 Depth aspect，六条链的 depth/water 共享同一 D32S8 对象；去重后每链 5 个外部资源，总 imports 为 282。Unity 深度诊断核对的是 depth-aspect float32 bits；原 DXBC oracle 另保留 D32S8 物理上传回读，二者不混称。

Native checker 另通过 4 个原格式 marker、55 个零命令 mode/format 拒绝控制及 25 个 Feature 登记前拒绝（构造 10、Arm 8、Declare 7）。全部拒绝均在 pass/import/Record/dispatch 前发生，不发布产品；15 个拒绝 wrapper 可释放，25 次后续合法 Arm、六次登记期间 Dispose 拒绝和完成后 rearm 也通过。上传 R10 的 structured buffer 与填充 D32S8 的 R32 source 均保留到实际 AsyncGPUReadback 等待和原 bytes 比较完成后才释放。

再用**未改的旧默认模式 checker、fixtures、expected 和阈值**复跑三参数入口：同样六链/66 dispatch/90 份原格式输出全 raw 相同，18 项旧 Feature 拒绝保留，imports 为 288。两次实测均无 compiler messages；825 项旧证据及五个 compute/meta 身份不变。当前 Graph SHA256 为 `34549BD0AC28B17D875D3CC8ACF80ACA8DAC91B9C7D28807E156DB1F611E7ABC`，Feature 为 `04E81C6DD876991E38450232474F37E40B6EDAFD935BB9CD5F8DF9C84B6932A3`，新 Native checker 为 `70C5F2288A84DDC3821F9054330B755308CA9832228AE3120E15A61981BA8CCD`。

| 本次证据（相对 `Tests~/ZMD_URP/`） | SHA256 |
|---|---|
| `Research/NativeDoFGraphNativeDepthMotion_20261115/dof-nativeviews-feature-unity-manifest-v2.json` | `CC8CDFDA45757E9A769AF905EABBD8DC2827E7F8A2B59C860E8E996C12737B18` |
| `UnityProject/TestResults/NativeDoFNativeViews-20261115-114144-656-v2/native-dof-nativeviews-checks.json` | `3DB6CB23B54A9E731B19F825D448320C47AF221405E93F9BABB909115EBC3ABD` |
| `Research/NativeDoFGraphNativeDepthMotion_20261115/IndependentActualAudit-v2/native-feature-actual-audit.json` | `FCB362C117E2581F1872FAA7FD1EDECA6272927538DE331AAC7664D686188530` |
| `Research/NativeDoFGraphNativeDepthMotion_20261115/dof-normalized-regression-unity-manifest-v2.json` | `C44416CAB3B9A839AA9F95EF63BDDEBD24BDB6F96444590098E2EC5ECFA924E5` |
| `UnityProject/TestResults/NativeDoFNormalizedRegression-20261115-114259-076-v2/native-dof-feature-checks.json` | `22FEE5F8042AC8A62C6656AA8F74280BA041D50B180F2181557CD578AD642F77` |
| `Research/NativeDoFGraphNativeDepthMotion_20261115/IndependentNormalizedAudit-v2/normalized-feature-actual-audit.json` | `F5D30320684379B87A304A6AA7F7BDED90E455D8A66EA03FC52EF2358139CA9B` |

当前版本复跑入口：

```powershell
& .\Tools~\Preview.ps1 -Action NativeDoFNativeViewsChecks -NativeDoFNativeViewsManifest '<dof-nativeviews-feature-unity-manifest-v2.json>'
& .\Tools~\Preview.ps1 -Action NativeDoFFeatureChecks -NativeDoFFeatureManifest '<dof-normalized-regression-unity-manifest-v2.json>'
```

使用隔离工程、上述对应模式的 v2 manifest 和不存在的输出目录，同一工程串行执行。受控原生格式通过不等于真实场景输入通过：角色/舞台 depth 与原编码 motion 的生产者、独立水深、跨帧历史、动态 CB、原 live sampler 创建描述和游戏同帧画面仍须分别验收；本模式未自动开启当前预览的景深。登记后配置异常且无回调的保守资源保留边界仍然开放。原算法及前阶段证据见 [CapturedDepthOfField.md](CapturedDepthOfField.md)。
