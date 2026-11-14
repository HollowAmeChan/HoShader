# 原 CharInfo 舞台几何导入

2026-11-15，Unity 6000.3.15f1。继 [原舞台资源审计](CapturedMenuStage.md) 后，四个原 mesh 已真正导入隔离 Unity 工程，保存为独立 prefab，并在第二个 Unity 进程中只读重载通过。本阶段没有替换现有预览背景，四个 Renderer 保持禁用、无材质、禁用投射和接收阴影；原墙面/地面消费者、外球材质及 ShadowReceiver 的完成度分别验收。

## 资产与验证范围

本机生成资产仅在忽略目录：

```text
Tests~/ZMD_URP/UnityProject/Assets/EndfieldPreview/NativeStage061736/
  CharInfoChar_SourceAbsolute061736.prefab
  Meshes/{GeoSphere001,CharFloorEffect,ShadowPlane,SphereOutside}.asset
  SourceMeshJson/*.mesh.json
```

保留原 Lua root `(-300,300,-300)`、Mesh parent 和四个 child 的本地 TRS，不用画面拟合或替代平面。这个 prefab 使用源绝对坐标，不能直接把它作为相对原点的预览舞台启用后就认定机位一致。

| 原节点 | 顶点 / 索引 | 原 index format | 独立重载结果 |
|---|---:|---|---|
| GeoSphere001 | 1028 / 5400 | UInt16 | 原属性、索引、submesh、Bounds、TRS 一致 |
| CharFloorEffect | 4 / 6 | UInt16 | 同上；对应两个 captured draw |
| ShadowPlane | 121 / 600 | UInt16 | 同上；尚无阴影/AO producer |
| SphereOutside | 509 / 2304 | UInt16 | 同上；不补造缺失的外球 MRO |

检查逐一覆盖 positions、normals、tangents、colors、UV0–3 的存在性、维数和 float32 字节；不会调用平滑法线、重建切线、weld 或 remesh。原索引宽度、完整索引顺序、submesh 和原 AABB 均保留。五个 captured objectToWorld 与 Unity 计算矩阵实测最大误差为 `0`，预先固定的允许上限仍为 `1e-4`，没有为结果调整。

原 AABB/indexFormat 来自额外的只读 metadata sidecar。两个自带网格没有自身 type tree，使用游戏同一版本 `2021.3.34.5` 原 Mesh type tree 作为明确 donor，完整消费各自对象，并要求原始 index bytes 与已冻结 JSON 重编码完全相同；没有从顶点估计后冒称原 Bounds。

导入过程核验 70 个来源文件哈希及现有预览文件不变；第二进程再次核验保存资产、原 JSON 副本、禁用 Renderer 和阴影状态。首轮在持久写入前发现旧 50 文件 handoff 未单列五个 per-draw CB 切片，已保留失败报告。修复继续核验原 50 文件，并按固定 SHA 的 DTO 验证和纳入五个 CB 切片，不修改旧 handoff 或降低来源检查。

## 入口

`Tests~/ZMD_URP/Editor/EndfieldNativeStageImport.cs` 提供：

- `HoShader.ZMD.Tests.EndfieldNativeStageImport.Run`：只向不存在的新资产目录导入。
- `HoShader.ZMD.Tests.EndfieldNativeStageImport.CheckSaved`：第二进程只读回查，不重建或保存资产。

两者参数相同：

```text
-endfieldNativeStageDto <stage-consumer-dto.json>
-endfieldNativeStageManifest <handoff-manifest.json>
-endfieldNativeStageMetadata <source/stage-native-mesh-metadata-v1.json>
-endfieldNativeStageResults <不存在的新结果目录>
```

三个输入均在本机 `D:/ZMD_unpack/work/live_capture_20261114/stage-ground-audit-061736/`。原资源与生成 prefab 不随 UPM 分发。

## 固定证据

| 文件 | SHA256 |
|---|---|
| 导入器源码 | `801402A4A4BBE9E25A4FB838545F9D1D46C98C2527ACD178E07A860A53BCAA98` |
| 原 metadata sidecar | `37017C3052121ADF231C3E78C8779458DDC9C6437511AC76F1D56E1D9C2C9854` |
| 导入报告 `TestResults/NativeStageImportMatrixSources-20261115-0721/native-stage-geometry.json` | `A8C3B293418B3E60F01EED7868B93454F6DB583ADFC675E794BC3977E5DB265F` |
| 第二进程报告 `TestResults/NativeStageSavedChecks-20261115-0724/native-stage-geometry.json` | `CC1674E860890245956A97E75CD65E1386F5CA7134C7EA5458BC1735DCD8D3CB` |
| 保存 prefab | `9FE0BA44EFBD5EEFD5B66BABFC4CCE6686FF31DC86C7F8F2B5731F93CF71E966` |

报告路径相对隔离 `Tests~/ZMD_URP/UnityProject/`。这项通过证明原几何与层级已落地，不证明原 native vertex packing、完整材质、纹理运行时像素、原 draw state 或整景画面一致。
