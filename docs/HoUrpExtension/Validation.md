# 隔离验证与发布

[架构](README.md) · [用户指南](../../HoUrpExtension/Documentation~/index.md) · [仓库发布流程](../../.github/RELEASING.md)

## 只检查发布内容

在仓库根目录使用 Python 3.10 以上版本和 Git。开发中附带未跟踪文件时用 `--worktree` 检查草稿。正式构建前把准备发出的文件提交并确认工作区干净。

```powershell
python -m unittest discover -s .github/tests -v
python Tools~/HoUrpExtension/check_package.py
python Tools~/ShaderLibrary/sync.py --check
python Tools~/ShaderLibrary/check_ho_pass_encoding.py
python .github/scripts/build_release.py
python Tools~/HoUrpExtension/check_package.py --release _dist
```

本地打包不上传。`_dist` 须为空或不存在，如需保留之前的包，给构建脚本传 `--output` 并将同一目录传给 `--release`。检查涵盖包清单、日期号、Unity 包版本、散列值、资产引用、Shader 引入路径、文档链接、旧执行入口和模块循环依赖。静态检查通过后仍需在 Unity 验证编译和渲染。

## 用源码和安装包分别运行

验证使用 Windows、已激活的 Unity 6.3、Windows 构建支持、Unity CLI、DX12 和支持硬件光追的显卡。默认编辑器为 6000.3.15f1。`unity editors --installed --format json` 应能列出它。测试使用编辑器自带的 3D 模板设置，首次运行需要能解析默认 UPM 依赖。

以下命令使用相邻的两个 HoURP 仓库。`--hourp` 和 `--config` 也可以传对应的安装包。为两次运行各选一个**尚不存在**的输出目录，放在仓库和其他 Unity 工程之外。

```powershell
$runner = 'Tools~/HoUrpExtension/validate_unity.py'
$checks = Join-Path $env:TEMP ('HoUrpCheck-' + [guid]::NewGuid())
$source = Join-Path $checks 'source'
$installed = Join-Path $checks 'installed'
$pipeline = @('--hourp', '../HoUrp17.3.0', '--config', '../HoUrpConfig17.0.3')
python $runner --out $source @pipeline --source --player
if ($LASTEXITCODE) { throw 'Source validation failed' }

$package = Get-Item '_dist/com.hoshader.urp-extension-*.tgz'
python $runner --out $installed @pipeline --archive $package.FullName --compare $source --player
if ($LASTEXITCODE) { throw 'Installed package validation failed' }
```

- `--source` 复制本次源码及测试，带上 Cloth 和 Hair，执行 EditMode 测试。测试位于[扩展包 Tests](../../HoUrpExtension/Tests/Editor)，正式安装包不含测试程序集。
- `--archive` 通过 Unity Package Manager 安装指定的 `.tgz`，核对工程清单，再独立验证扩展。需要播放器时才安装同目录、同日期的 Cloth 包。
- `--player` 额外构建并运行 Windows x64 Player。只验证编辑器时可在两条命令中同时省略此参数。
- `--compare` 指向第一轮结果目录，保留 `results.json`、`player` 和各组截图。比较时尽量使用同一台机器和相同驱动、管线和编辑器，避免把环境差异混入改动。
- 测试入口位于 [Tests~/HoUrpExtension](../../Tests~/HoUrpExtension)。[运行脚本](../../Tools~/HoUrpExtension/validate_unity.py) 每次创建独立工程，不写入现有项目和场景。验证结果保存后可自行清理生成的临时工程。

## 判读结果

| 检查 | 通过条件 | 失败时先看 |
| --- | --- | --- |
| 编辑器测试 | 至少 202 项，无失败或跳过 | `editmode.xml`、`editmode.log` |
| 相机与后期边界 | 68 项，24 张图 | `camera/checks.tsv` |
| 渲染比例、视口与叠加相机 | 478 项，37 张图 | `scale/checks.tsv` |
| 时间历史与切镜 | 146 项，4 张图 | `history/checks.tsv` |
| 角色局部阴影 | 29 项，26 张图 | `shadows/checks.tsv` |
| Windows 播放器 | 至少 126 项，包含 95 个 Shader 检查、15 个入口、区域色阶、光追与关闭还原。退出时不能有垃圾回收器代为释放资源的警告 | `build.log`、`player/player.txt`、`player/player.log` |

`--compare` 对编辑器 91 张图和播放器 7 张固定画面逐文件比较 SHA-256。播放器的第八张 `lighting.png` 跨越实际游戏帧，降噪会用到未缩放的帧间隔。脚本另报是否完全一致，并对生成这张图的 256×144 RGBA8 像素比较。按 0 到 255 的通道值直接比较。Alpha 必须一致，RGB 所有通道的平均绝对差不超过 0.1，单通道最大差不超过 16。这些阈值只用于该固定测试镜头。失败时保留两次输出，先对照 `warm.png` 和同帧重复采样的 `sampling.png`，再检查跨帧历史。

这些检查覆盖固定输入和输出边界。真实项目仍要单独确认机位、动作、材质裁切、灯光、Volume 权重与高质量出片。不要用首次导入的画面当基准。固定时间与采样起点后，分别检查 `BeforePost`、`Program` 和相机最终画面。此流程不采集性能数据。

## 发到同一页

默认分支上的 **Actions → Auto Release Unity Installers → Run workflow** 可一键发布，推送 `main` 也会触发同一流程。留空日期使用 UTC 时间。工作流先校验所有安装包，再在一次 Release 中上传同批安装包、清单和 SHA-256 文件。日期号用于标签和文件名，Package Manager 读取各自 `package.json` 的版本。不要给每个子包分别建一个 Release。
