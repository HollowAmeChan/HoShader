# 原角色 + 原墙体的独立场景研究入口

更新：2026-11-15。主任务已在隐藏 Unity 后台实际运行此入口并通过组合控制；离线独立审核也已完成。该通过结果只覆盖下述 HDR 场景组合，跨 direct/camera 两条 raster 路径的像素一致性仍未通过。

## 最小组合

从已保存的 `Assets/EndfieldPreview/EndministratorCapture061736.unity` 复制到新的 `Assets/EndfieldStudies/<fresh-root>/NativeWallComposite061736.unity`。新目录必须不存在；原场景不保存、不覆盖。

副本保留真实角色、SkinnedMesh、当前材质、原灯光、Animator Controller 及动作 clips，只关闭原 XIYAG stage root。新增 MeshRenderer 使用已独立验证的原 `GeoSphere001`，并在 `EndfieldNativeWallSceneStudy` 中重新绑定完整原 BC7、九组未修改 captured raw CB。

该组合使用真实网格和 shader 绘制背景，没有背景截图替代物，也没有新增 renderer feature。

| 接入问题 | 独立研究处理 |
|---|---|
| 原绝对坐标/原 mesh bounds 导致剔除 | 仅覆盖新 MeshRenderer 的 world bounds，使固定相机包含于包围盒；不改 Mesh.bounds、顶点、索引、原 CB 或相机 |
| URP pass 路由 | 新单 pass study shader 显式 `LightMode=SRPDefaultUnlit` |
| 背景与角色顺序 | `Queue=Background`，runtime material queue=1000，检查所有启用角色材质 queue 均更晚 |
| 研究状态 ZTestAlways | 墙先画，ZWriteOff；角色后画，避免墙在角色之后无条件覆盖 |
| 原 clip 与 URP 相机 target 方向 | wrapper 仅将最终 clip Y 乘 URP `_ProjectionParams.x`；不改原矩阵或估算自由相机 |
| 材质/CB 重载 | 新副本序列化 binder 的原 mesh、study shader、固定相机和本地 fixture 路径；保存后重载场景，要求完整 native 资源重新建立 |

当前主纹理 sampler 为明确的 Clamp 控制，噪声为显式控制输入。原 live raster/depth/blend/sampler 仍未闭合；study 名称、场景名、报告和组件说明均保留 fixed-capture/control 标签。

## 四个真实渲染控制

checker 在副本内暂时冻结相同角色姿态，关闭相机内建后期、MSAA、AA 与 dithering，用 `RenderPipeline.SubmitRenderRequest` 输出 2560×1600 float 相机目标：

1. empty-control：角色/原墙均关闭。
2. native-wall-only：只启用新原网格墙体 MeshRenderer。
3. real-character-only：只启用原角色当前已启用的 renderers。
4. real-character-native-wall：原角色与原网格墙体共同渲染。

原 Animator Controller/clips 保留在保存的副本中；姿态冻结只发生在数值控制阶段，随后重开原场景。现有灯光和反射环境保留，cast shadows 仍要求关闭。

检验包括：所有 raw finite；角色贡献超过 1,000 像素；组合中至少 1,000 角色像素保持角色单独渲染值（固定 abs/rel `2e-5`）；组合与墙单独渲染明显不同；角色单独渲染与空控制逐位相同的纯背景像素，在组合中必须逐位保留墙单独渲染值。没有根据最后图像拟合遮罩。

每个控制保存完整 raw 和诊断 PNG。PNG 使用明确的 linear→sRGB 与 [0,1] clamp，只作查看；raw 是证据。此 checker 不做原游戏/后期/DoF/temporal 图像一致声明，也不修改冻结的 Bloom/Post/helpers。

## 运行

先将两个新增 C# 文件复制到本地隔离工程相应目录：

```text
Tests~/ZMD_URP/Runtime/EndfieldNativeWallSceneStudy.cs -> Assets/Scripts/
Tests~/ZMD_URP/Editor/EndfieldNativeWallSceneStudyChecks.cs -> Assets/Editor/
```

shader 由 checker 从参数来源复制到新的隔离资产目录，不需要提前覆盖任何 shader。

```powershell
-executeMethod HoShader.ZMD.Tests.EndfieldNativeWallSceneStudyChecks.Run `
-endfieldWallSceneStudyInput D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\NativeMenuWallVertex_20261115\captured-unity-v1\captured-wall-unity-input.json `
-endfieldWallSceneStudyOutput <新的结果目录> `
-endfieldWallSceneStudyShader D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Shaders\EndfieldNativeMenuWallSceneStudy.shader `
-endfieldWallSceneStudyAssetRoot Assets/EndfieldStudies/<新的目录名>
```

真实 Unity/URP 程序集离线 C# 编译已通过，0 warnings/errors。运行结果查看 `<output>/native-wall-scene-study.json`。

## 实际 GPU checkpoint

Unity `6000.3.15f1` / D3D11 / RTX 4060 的实际运行：

```text
Tests~/ZMD_URP/UnityProject/TestResults/NativeWallSceneStudy-20261115-075803-381/native-wall-scene-study.json

新保存场景：
Assets/EndfieldStudies/NativeWall061736-20261115-075803-381/NativeWallComposite061736.unity
  SHA256 DBD21738299B2B8C58FF3A9DE8B0A00B65997D9A3BED7884A8E3B037AB47D798

原 source scene before/after：
B88666A8E8E812101EBF533DA3BA151EF109ACFF8B4AAA0DBC2226B3A1FCCEE5
```

实际副本保留 12 个角色 renderer，其中 9 个启用；原 `PreviewAnimation` controller 保留 3 个 clips。旧 stage 的两个 renderer 被副本中的 inactive root 关闭。新墙 queue=1000，最低角色 queue=2000。`Mesh.bounds` 保持原值；新 renderer world bounds 仅作剔除覆盖。保存后重载的 binder 成功恢复原 mesh、原 BC7、raw CB、study shader 和固定相机。

四组图像的 raw、范围、有限性及保存资产被独立脚本重新读取；再次计算得出：

| 组合观测 | 独立结果 |
|---|---:|
| 有可见角色贡献的像素 | 744,045 |
| 在组合图中保持 actor-only 值的角色像素（固定 2e-5 abs/rel） | 692,213 |
| actor-only 与 empty 逐位相同的纯背景像素 | 3,351,955 |
| 上述纯背景在组合中未保持 wall-only 值的像素 | **0** |
| 组合相对 wall-only 有可见变化的像素 | 744,045 |

四份 raw 共 65,536,000 float 全部有限。checker 检查的 79 个原 source 文件无变化；独立复核重新确认当前原 source scene、保存副本、原 mesh、复制 shader 和 fixture 身份均与报告相符。保存 YAML 中原 mesh / study shader / camera 的 binder 引用也通过检查。

```text
Tests~/ZMD_URP/Research/NativeMenuWallVertex_20261115/scene-study-independent-review-v1.json
  SHA256 89EBFDE93D5B9B389B16AD7A23AEAC3C180769A2A67A7DBF442C25B2682B14FF
```

## 跨 direct/camera 路径的方向与采样边界

方向关系由源码约定预先决定，而不是比较图像后选择误差较小的 flip：HoURP `UnityInput.hlsl` 定义 `_ProjectionParams.x=-1` 表示投影翻转，`UniversalCameraData` 对 D3D11 render-texture target 使用翻转的 GPU 投影；study wrapper 对原最终 clip Y 乘该符号。因此将相机 raw 还原到 direct native 方向的预定操作是**完整行 reverse**，不做其他重采样、UV 调整或拟合。

将归一化后的 `native-wall-only.raw` 与先前 direct `clamp-rt0.raw` 比较：

- 总计 16,384,000 分量，12,761,772 个逐位相同。
- 原固定 `2e-5` abs/rel 下有 **5,060 分量 / 1,265 像素失败**，各 RGBA 通道均为 1,265 个失败分量。
- 最大绝对差为 **0.0004884004592895508**。
- 没有扩大容差、剔除失败像素、选择拟合方向、增加后期或修改 UV 来消去差异。

因此 `crossRoutePixelParityPassed=false`。当前差异尚不能归因于某个已证明的单一原因；光栅插值和纹理采样的有限精度是待检方向，不能写成已确定结论。

另外，v1 study **只翻最终 clip Y**，传给原 PS 的 `SV_Position / gl_FragCoord.y` 仍是翻转目标的像素坐标，没有还原成 `H-y`。它还不是通用的“同一 native 像素、相同原 PS 输入”适配器。当前捕获参数为 surface=0、per-draw opacity row4.x=1000、near-camera fade=0、InkWash 控制全 0，使受此坐标影响的 fade/dither/noise/ddy 等分支在当前材质下没有可见作用。不能将 v1 结果推广到这些开关或透明/MV 分支。

未来通用入口必须分别闭合 PS 像素坐标和导数方向；不能仅在 CPU 翻转最终图像后宣布输入一致。原 frozen PS/VS 数学、已有 GPU fixtures 和本次 v1 场景证据均保留，不通过改写它们来掩盖该缺口。
