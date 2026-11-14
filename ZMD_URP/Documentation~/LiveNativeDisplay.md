# 隔离预览的原304显示候选

2026-11-15。本轮按“暂停投射阴影，先对齐贴图通道和常规材质颜色”的优先级，将已经验证的原304无Bloom消费者接入独立实时EditorWindow。它接收当前角色相机的GPU画面，提供两份明确命名的原LutBuilder输出候选。普通Game View仍保留原有Neutral临时适配；窗口没有把未知的环境winner固定为任一候选。

## 启动

在 `ZMD_URP` 目录运行：

```powershell
& .\Tools~\Preview.ps1 -Action NativeDisplay
& .\Tools~\Preview.ps1 -Action NativeDisplayChecks
& .\Tools~\Preview.ps1 -Action NativeDisplayPlayChecks
& .\Tools~\Preview.ps1 -Action NativeDisplayScreenChecks
```

同一个隔离工程只能运行一个Unity进程。已打开时，用户可使用 `HoShader/Endfield/Live original304 display candidates` 或 `Check native display screen transport` 菜单。`-Project` 可覆盖隔离工程路径，检查用 `-CaptureOutput` 指定新的结果目录；历史结果不覆盖。**本任务现按用户要求仅通过CLI/API及后台离屏检查推进，不自动运行上述两个交互窗口入口，也不控制桌面或游戏。** 屏幕检查必须有独立的实际呈现证据，不能用batch/RT读回冒充屏幕验收。

原始资源不分发。第一次使用前，隔离工程需有 `ProjectSettings/EndfieldNativeDisplayInputs.json`，格式为：

```json
{
  "schema": "endfield-native-display-inputs-v1",
  "fixture": {
    "path": "<absolute path to preserved consumer-fixtures.json>",
    "sha256": "<SHA256 of that file>"
  }
}
```

本机使用 `Tests~/ZMD_URP/Research/NativePostConsumerCurrent_20261114/consumer-fixtures.json`，SHA256 `E7991B6D568FAE58C216669FE520E97E0DBBF3D10273DD78AAC752E274FCE7CC`。fixture所引用的原实验报告和两份raw LUT也必须存在且hash相符。导入器仅创建忽略工程中的 `Assets/EndfieldDisplay/` 资源；已有资源逐字节核验，未知资源不覆盖。不能修改profile向量或LUT后继续使用“原输入”身份。

## 当前路线

1. 临时关闭源相机的URP post/AA/dither，HDR开启、MSAA关闭，通过SingleCameraRequest获取当前scene-linear画面。
2. 使用整数Load反转完整物理行，解决本机D3D11相机RT方向；不做RGB运算或插值。
3. 执行包内 `Hidden/HoShader/Endfield/NativePost` 的原304无Bloom消费者，使用原1024×32、linear RGBAHalf LUT、原暗角与split参数，以及显式exposure1。
4. 保留non-sRGB RGBAFloat `EncodedOutput`。这里已经是sRGB编码值并包含原dither，不得再次当scene-linear编码。独立GUI transport负责呈现。

两份LUT分别为 `CharInfo_Env` 和 `Env_Migrated_CharInfo_Volume`。其raw SHA256为 `47F9B87D1BA7367B3F8EEA5BFBA81B325CD9BE16B447DB4E958592F9D2B9D47E`、`764FDF43CEEDF714B119D454B4674104D6E05A23609C12C567A2EDC4AD2B07B0`。它们是原完整Builder的GPU输出，不是identity占位或解析近似曲线。窗口可切换候选、进入/退出Play、暂停/单帧和切换1:1设备像素显示。

Session在同步finally中恢复源相机和URP AdditionalData，核对完整序列化数据、aspect/projection/worldToCamera和dirty状态。Camera setter可能在数据完全恢复后留下组件dirty；只有本次操作前clean、操作无异常、完整数据/矩阵相同、场景与AdditionalData dirty均未变时，才清除此临时组件标记。绝不清除原有dirty或场景dirty。关闭、异常、reload和Play切换均释放临时GPU资源。

默认按源相机aspect计算RT高度，避免把固定投影拉伸到任意输出比例；用户可显式选择自定义尺寸。原Overview rest镜头与“全身检查镜头”用途不同，原相机本来就可能裁切腿部，不为补全身而移动原相机。4:3集成检查显式调用现有SourceOverview适配并记录FOV；Session本身不重写相机投影。

## 已保存的GPU证据

| 检查 | 本机忽略目录与结果 |
|---|---|
| 正立camera/三动作/两候选集成 | `UnityProject/TestResults/NativeDisplayUpright-20261115-054646/native-display-integration.json`；SHA256 `856C5F1F8424531BD3DC22A42FDDCC34AE08300D70071C238673D57BAC8D9B4C`；6帧、完整行反转逐字节相等、相机恢复、finite、resize/double Dispose、保存资源hash不变 |
| 独立未改原DXBC复算 | `UnityProject/TestResults/NativeDisplayUprightDxbc-20261115-0550/original-dxbc-display-checks.json`；SHA256 `295737FB0D32A8CE8ACF552CE45269DD160F05AEBA05D826BC9532A7022E232E`；6帧、16,588,800个RGBA分量全部误差0 |
| 显式4:3 Overview集成 | `UnityProject/TestResults/NativeDisplayAspect-20261115-0602/native-display-integration.json`；SHA256 `84C838771E4E18CD02677B39B5F12C2402707DF7AD6DAE3B44B0778D04713100`；6帧PASS，aspect1.33333337、FOV26°，保存文件不变、相机恢复及Dispose通过 |
| 上述4:3输出的独立原DXBC复算 | `UnityProject/TestResults/NativeDisplayAspectDxbc-20261115-0604/original-dxbc-display-checks.json`；SHA256 `61193E56BC9D7FD44FCB8B8700C312E62BE2A36405D5FA327ACACC5F2DF1B94A`；6帧、16,588,800个RGBA分量全部误差0 |
| 真实Play自然推进 | `UnityProject/TestResults/NativeDisplayPlay-20261115-055942/native-display-play-checks.json`；SHA256 `8F630BC7352453B46BE528EF3F5474DCC09143B5EA5848AFE022CFABEC8EF680`；进入/退出真实Play、跨domain reload状态机，两次自然时间0.400221→0.800394秒、帧1012→1187，pose/HDR/encoded均改变；相机恢复、文件不变、资源释放 |

上述路径相对 `Tests~/ZMD_URP/`。独立复算器为研究目录 `SurfaceChannelAudit_20261115/verify-live-native-display.py`：重新核验fixture、float32向量、原LUT、runner与依赖、归一化行次序，再运行未改原VS/PS；没有用Unity当前输出生成expected。先前upside-down输出及相机dirty失败记录均保留；只数值相等不能证明画面方向正确。

05:46的六帧输入使用当时保存相机的投影，**不作为正确4:3 Overview合同的证据**；之后Checks新增显式4:3适配。原文件及结论不追溯改写。静态采样恢复的是保存场景的基准姿态；该场景曾保存clip0采样姿态，所以对未键控骨骼通道的真实rest恢复仍是独立待办。两份LUT候选的同动作输入必须相同、输出必须不同；三动作输入不同只证明采样改变了像素。

Play检查没有调用SampleAnimation或手动Animator.Update推动两帧，但固定1280×720读回沿用4:3源投影，故只证明自然动画/显示/生命周期，**不证明目标画幅的Overview投影**。投影验证以06:02的960×720检查为准。

## GUI呈现边界

06:04独立桌面截图检查按预设±2 UNorm8、20个3×3区域中位数判定，结果FAIL、最大误差10；报告 `UnityProject/TestResults/NativeDisplayScreen-20261115-0604/screen-patch-checks.json` SHA256 `65A026928B408A118A0681F871D618127FA4A6E8F95A86343EA1FCFDBD2A2E70`。普通sRGB纹理面板和encoded-float显式GUI面板在灰阶中心值一致；截图是缩放JPEG，小角标有色度串扰，不能将这一失败归因于双重sRGB，也不能放宽阈值宣布通过。之后扩大色块至640×480，`NativeDisplayScreen-20261115-0614-large`只生成内部证据，未完成外部呈现验证。用户要求停止桌面控制后已结束本任务的交互检查进程；后续仅做CLI/API和离屏验证。GUI最终呈现仍未验收。

## 不能据此验收的内容

- 游戏两帧实际使用Uber352加Bloom，当前窗口明确为304无Bloom。原17步Bloom尺寸/格式/CB和exposure1已经从现有捕获离线确认，见 [LivePostBindings.md](LivePostBindings.md)。后续352消费者独立GPU对照已通过，见 [NativePost352.md](NativePost352.md)；它不追溯改变本窗口的304身份，也不等于Bloom生成链和实时352集成已完成。
- 捕获缺少HDR、Bloom、LUT和最终输出像素；没有观察到LutBuilder action，实时环境winner仍未知。
- 完整原模型动态TBN、HairT专用目标/深度合成、HairBrowMask另pass、动态表情、未键控通道rest，以及原游戏同帧图像仍需各自验证。
- 本轮继续关闭预览投射阴影；角色/场景分离、发影、屏幕阴影和HoURP Feature适配待办依原表保留，见 [SurfaceChannelCoverage.md](SurfaceChannelCoverage.md) 与 [FeatureIntegration.md](FeatureIntegration.md)。

该窗口用于避免临时Neutral影响颜色判断，不代替原作最终效果验收。
