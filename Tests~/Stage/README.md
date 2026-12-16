# 舞台材质 GPU 回归

`HoStageMaterialProbe.Run` 用六张平面色卡验证 [附加光控制](../../docs/material-platform/20-additional-light-response.md)、屏幕参数和场地材质。所有场景对象、测试用材质和纹理均在内存中创建。探针只在带 GPU 的批处理 Editor 中运行，不加载角色预制件。

## 执行

1. 准备独立的 Unity 6000.3、URP 17.3 测试工程，安装当前 Skin、Hair、Cloth、Fur、Effect 和 Environment 六个 URP 包。使用线性颜色、逐像素附加光和 Forward+，令 Renderer 0 可用。关闭工程再由命令行启动。
2. 将 [HoStageMaterialProbe.cs](Editor/HoStageMaterialProbe.cs) 复制到测试工程 `Assets/Editor`。若使用自定义程序集，需引用 URP、`HoShader.EffectURP.Runtime` 和 `HoShader.EnvironmentURP.Editor`。
3. 从仓库根目录执行以下命令，把改动前的六个 Shader 与当前十一份样例一起写入临时工程。目标目录须尚未创建。生成器从 Git 读取基线提交，只替换旧版 Shader 的显示名称并保留原有相对引用。样例及旧版文件由 Unity 分配独立 GUID。
4. 用同一个测试工程启动带 GPU 的批处理。检查 `result.txt`、`checks.tsv`、`readings.tsv` 和 `comparisons.tsv`。

```powershell
python -B Tests~/Stage/prepare_reference.py --output "$Project/Assets/StageReferenceAssets"
& $Unity -batchmode -quit -force-d3d12 -projectPath $Project -executeMethod HoStageMaterialProbe.Run -stageReference -stageMaterialOut Review/StageMaterials -logFile "$Project/ReviewMaterial.log"
```

`$Project` 是独立测试工程路径，`$Unity` 是 Unity Editor 可执行文件路径。完整对照需本地存在提交 `a369b86c9992561e026a053c2b9ba36efd23c56c`。只验证当前版时可跳过生成器并移除 `-stageReference`，执行 94 项基础检查。不要使用 `-nographics`。

## 实测记录

Unity 6000.3.15f1、GeForce RTX 4060、Direct3D 12。见[运行结果](Results/D3D12/result.txt)、[检查清单](Results/D3D12/checks.tsv)、[线性 RGB 均值](Results/D3D12/readings.tsv)和[旧版逐像素差异](Results/D3D12/comparisons.tsv)。完整模式 129 项通过。

每张色卡占 128 × 128 像素。相机关闭后处理，使用线性 ARGBHalf 目标。每次更改状态后先渲染两次再读回。计算中心 64 × 64 区域，避开边缘和抗锯齿。材质使用相同的浅灰底色。旧版对照另启用第二盏方向光、点光和聚光。

| 检查 | 实测结果 |
| --- | --- |
| 新旧 Shader，混合光、材质阴影模式、已有强度值 0.37 | 18 组，73,728 个位置的 RGB 峰值差均为 0 |
| 仅主光且调整附加灯参数 | 六组均值差为 0 |
| 仅红色点光，强度减半 | 六组红通道均值比为 0.5 |
| 仅红色点光，饱和度 0 | 中性底色相对预期亮度的绝对误差小于 0.000022 |
| 点光与蓝色聚光同时开启，限幅 0.07 | 六组峰值为 0.0699463，通道比例通过 |
| 在限幅后的点光、聚光上叠加主光 | 与单独渲染相加的差值小于 0.00037 |
| 解除限幅 | 六组均值恢复，差值为 0 |
| 新增直接高光开关 | Skin、Eye、Hair、Cloth、Fuzz 的红通道均有正增量 |
| UPM 样例 | 6 份显示材质、5 份表面材质与 API 预设相符，环境材质关键词一致 |

对照使用固定的通用材质参数和灯位。这里只检查材质阴影模式，灯和相机关闭了投影。该测试未覆盖其他图形 API、XR、顶点附加光、真实阴影图遮挡、摄像机回授、解码器或具体角色的材质美术效果。
