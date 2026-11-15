# DoF 历史诊断与复现准备

更新：2026-11-16。本目录收口深度填充和原生格式输入传输两项研究，
不是当前预览链的另一套景深实现。正式能力与边界见
[Shader 集成指南](../../../../ZMD_URP/Documentation~/FeatureIntegration.md)。

## 已有执行证据

两项诊断都已完成过实际 D3D11 执行；“执行完成”不等于“正式 DoF 通过”。
来源、当前可定位路径、原报告与 checker 的物理 SHA256 / bytes 统一保存在
[evidence.json](evidence.json)，不把 raw、游戏资产或完整报告加入源码包。

| 诊断 | 已有结果 | 必须保留的结论 |
| --- | --- | --- |
| DepthPopulation v4（仍用 V3 类名） | 15 cases、12 depth draws、3 echo draws、48 depth-read dispatches；零编译消息 | Single / ColorAndDepth 的实际填充及三种 source echo 可精确匹配；NoneAndDepth 与 clear 观察不是全通过。`completed=true` 仅表示矩阵跑完，`nativeDoFAccepted=false`。 |
| InputTransport v3 | 六个 profile、24 formal dispatches；四项校准通过、零编译消息 | 三个 PointClamp profile 通过，三个 LinearClamp profile 的 motion 采样与 108 u1 均存在差异，整体 `passed=false`。 |

InputTransport 的三个 108 u1 对比各差 1 / 3 / 10 bytes。
原生 R10 与 RGBA32F 的线性采样不能据此视为逐字节等价；不能放宽阈值、
替换 expected 或套用经验 UNORM16 量化后宣称解决。
107 原程序对照与改过 integer-motion 输入的 108 双路对照范围不同，不能合并计为原程序全链通过。

2026-11-16 的只读复核确认：历史 checker 与执行时 manifest 身份一致，
五个正式 compute / meta 保持冻结 hash；InputTransport 的 94 组 raw SHA、XOR
和差异计数均与报告一致。没有重新运行 Unity，也没有改写旧失败。

## 原始证据与工程迁移

原报告、manifest 和审计中的 `Tests~/ZMD_URP/UnityProject` 绝对路径保留执行时原文。
同一批报告和 raw 随唯一工程迁移到仓库根 `Tests~/ZMD_viewer/UnityProject`；
索引使用当前存在文件的仓库相对路径，hash 仍核对原字节，不能重写冻结证据来消除旧路径。
Research 下的原控制输入、辅助源文件及独立审计继续保留在 Git 忽略目录。

复现准备只能读取并核验这些旧文件，为唯一工程生成一份**新的** manifest；
准备与实际 Unity/GPU 执行分别记录。它不自动启动编辑器、不复制工程，
不覆盖历史输出，也不修改正式场景或材质。

## 本轮源码边界

DepthProbe 本轮收口只修复输出目录 ownership：调用被拒绝、未获得新输出目录时，
不能在 `finally` 向旧目录写报告。历史运行对应的旧 checker 另保留精确身份；
该 ownership 修订尚未再次 GPU 执行，不能继承旧运行的源码身份或当作新验收。
InputTransport 保留能复现已知 Linear 差异的检查，不把失败改成通过。

当前编辑器打开时不要运行第二个 Unity。后续执行仍使用 Unity `6000.3.15f1`、
Linear / D3D11 和唯一工程，采用新的输出目录并串行运行。

## 准备新的运行

从 HoShader 仓库根运行；下面两条命令只写 Git 忽略的准备目录，不启动 Unity：

```powershell
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
python Tests~/ZMD_URP/Tools/DoFDiagnostics/prepare.py --probe depth `
  --output "Tests~/DoFDiagnostics/$stamp-depth"
python Tests~/ZMD_URP/Tools/DoFDiagnostics/prepare.py --probe transport `
  --output "Tests~/DoFDiagnostics/$stamp-transport"
```

脚本读取 `evidence.json`，校验旧 manifest、报告、审计、原 checker 与全部控制输入。
只允许两条已知工程迁移映射，且每份文件仍须匹配原 SHA256 / bytes；不按同名猜资源。
缺失原始本地证据时直接失败，不生成假 fixture 或自动下载游戏资产。
新输出必须位于 `Tests~/DoFDiagnostics/` 的命名子目录；拒绝已有目录、越界和 junction / symlink。

输出包含新的 `manifest.json`、`preparation.json` 和 `Stage/Editor/` 下的两份精确 checker。
DepthProbe 会标记 `checkerChangedSinceHistoricalRun=true`，InputTransport 本轮保持旧源码身份。
`unityProjectWritten=false`、`unityGpuExecuted=false`、`productionDoFAccepted=false` 是准备结果，
不能解读为执行通过。

若之后需要 GPU 重跑：先保存并关闭唯一工程，精确复制这两份 staged checker 到原工程的
`Assets/Editor/`，再用 `preparation.json` 的 `unityArguments` 配合 Unity `6000.3.15f1`
串行启动。新 manifest 的 `productionChecker` 钉住实际安装位置，漏复制或版本不一致会拒绝。
不要通配复制整个研究 Editor 目录，也不要创建工程副本。结果写入该准备目录的 `Result/`。
InputTransport 的已知反例仍应报告 `passed=false` 并返回非零退出码；DepthProbe 的成功退出仅表示矩阵完成。

## 本轮离线检查

两份 C# 使用安装的 Unity `6000.3.15f1` managed 引用经 Roslyn 编译，0 errors / 0 warnings。
四份 helper 的 14 个 Shader Model 5 入口经 Windows `D3DCompile` 严格编译通过。
深度 / 传输新 manifest 分别核验 15 / 871 个独立输入身份；已有输出保留、越界拒绝、
工程路径拒绝和实际安装 checker pin 均检查通过。
这些检查没有启动 Unity、写入现有工程或执行新 GPU 回归；本机记录位于
`Tests~/DoFCommitReview-20261116/`，摘要见 `evidence.json` 的 `currentSourceReview`。
