# 原墙体生产 include 严格回归

这里保留实际通过版本的六份源码及相对路径 SHA256 清单，不包含模型、纹理、原始帧、DXBC、期望 raw、本机配置或生成工程。此目录位于 `Tests~`，不会由 Unity 自动扫描；也不由常规预览脚本自动安装，避免与旧研究工程重复定义同名测试类。

该夹具直接 include 包内 `EndfieldNativeMenuWallCapturedProgram.hlsl`，使用真实 MeshVertex/Vertex/Core 四文件闭包。固定尺寸为 2560×1600。配置必须显式提供冻结的 beforeWall R11/R10/D32/S8、九组常量、网格、纹理及同输入原程序的输出，包含路径、字节数和 SHA256；测试代码不内置游戏资产路径。

复跑前，将本目录 `Editor`、`Shaders` 安装到隔离工程中与外置配置 `installed`/资产路径一致的唯一测试根。若相同类已经安装，应复用已有唯一副本，不要再复制到第二个目录。工程须通过本地 UPM 路径引用 `com.hoshader.zmd-urp`。Unity 入口与参数为：

```text
-batchmode -force-d3d11 -projectPath <isolated-project>
-executeMethod HoShader.ZMDURP.ResearchWallProductionIncludeV1c.EndfieldWallProductionIncludeActualV1c.RunBatch
-endfieldWallProductionIncludeConfig <frozen-config.json>
-endfieldWallProductionIncludeConfigSha <SHA256>
```

必须使用真实图形设备，不传 `-nographics`，并由入口完成后退出。一次只运行一个相同工程的 Unity；每次使用新的输出目录。外置配置同时需要与其相邻的安装清单、已冻结的源程序与资格证据。它们保留在本机数据集中，不随此源码目录分发。

独立 CPU 审计依赖 NumPy：

```powershell
python check_wall_production_include_same_input.py --config <frozen-config.json> --actual --output <fresh-audit.json>
```

`--installed` 只验证已安装源码及输入；不传这两个开关时仅做 CPU 预检。源文件在绘制前后都须 hash 一致；生产 include 展开必须与已经通过的精确候选一致。此 host 的 `AssetDatabase.GetDependencies` 只返回 shader 自身，该值保留为诊断，不用来推断 HLSL 依赖。

R11/R10 以原 packed words 导入；D32/S8 种子使用实际验证过的独立 `R32_UInt + SV_Depth` 形式。源 buffer GPU roundtrip、整数调试附件和四种初始原格式数据全部逐位一致后，才能执行一次墙体绘制。最终 HDR、D32、S8 的每一个 uint32 必须等于原 native 输出；容差为零。失败版本和原始期望必须保留。

该检查证明明确输入和校准状态下的墙体生产实现一致，不代表恢复了游戏 live GetDesc、任意镜头、动态分辨率或完整场景。
