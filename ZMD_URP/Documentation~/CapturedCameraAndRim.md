# 061736机位与原Rim灯对照

2026-11-15。仅分析用户提供的061736 dump，通过CLI及后台Unity离屏验证；没有控制桌面、游戏或抓取新帧。

## 机位与光照

body draw83给出source-relative相机位置 `(-0.1214599609375,0.894073486328125,3.49249267578125)`，forward `(0.0408602431,0.0942540839,-0.9947092533)`、up `(-0.0038684672,0.9955481291,0.0941746756)`。画幅2560×1600、aspect约1.6、FOV22.1698358°、near.1/far50；符合20°@16:9/max26°原aspect规则，目标仍接近 `(.022,1.225,0)`。

captured pose保留authored-rest参数，使用同一SourceToPreview转换。仅恢复未抖动构图：原投影含约 `(-.249926,-.166643)`像素TAA jitter，300m世界坐标另有float32残差，不能称为逐位VP或同时间样本重放。该Overview近景仍裁腿，不移动镜头来凑全身。

本帧CP8.rgb为0，CP8/9 AutoRim加色为0。实际高强度右侧边光优先来自两盏punctual Rim；两者确实在原body灯表及tile/Z候选列表：

| 原索引/身份 | 位置source-relative | 原线性RGB | NPR | shadow index |
|---|---|---|---|---|
| 1 / RimLight_2 | `(-.5929871,.9429932,.4219971)` | `(11.5499458,15.9081554,16)` | `(.3,.4,0,0)` | 944 |
| 9 / RimLight_2 (1) | `(-.4240112,1.6839905,-.1359863)` | `(18,15.145298,10.357996)` | `(.569,.5,0,0)` | 945 |

12条原source灯颜色/NPR指纹均与本帧绑定命中。两盏Rim负sourceX在屏幕右侧，分别覆盖腰/外套和头肩。

## 显式无阴影预览

`EndfieldPunctualPublisher.disableRimShadowOcclusionForPreview` 默认false，缺生产者时仍跳过shadow-dependent Rim。副本显式开启后，仅将 `requiresShadow && nprKind==Rim` 两条发布metadata.x清0，使原消费者使用visibility=1。不改原Entry、records、类型、身份、顺序或材质公式。`LastShadowDependentCount`仍记2，`LastPreviewUnshadowedRimCount`单独记2并写诊断；清空发布时归零。

这是“暂停投射阴影”的无遮挡灯光对照，不是恢复shadow944/945。不透明Hair偏移深度仍缺，原Hair depth守卫未改。角色自阴影、地面投影、脚AO不由此关闭待办。

## 实际结果

后台三组×两份原304 LUT，共6张1280×800离屏图，同一保存动画姿态保持不动。新机位相对authored pose改变3,013,165个RGBA分量；同机位Rim开启改变14,267个分量，最大变化.936329。PNG目视确认右侧外套强边光出现；这些数字不是还原率。

独立场景位于忽略工程 `Tests~/ZMD_URP/UnityProject/Assets/EndfieldPreview/EndministratorCapture061736.unity`，SHA256 `B88666A8E8E812101EBF533DA3BA151EF109ACFF8B4AAA0DBC2226B3A1FCCEE5`。保留真实Animator，Play下 `[C]`选captured pose、`[0]`回authored镜头。普通Game View仍是临时Neutral；后台图使用原304无Bloom候选，无DoF。原场景SHA保持 `E762045C20FB5CC5399713D1A058D45004F60DFCF4B113CC69FE2D05BE9AE8D0`，材质文件不变。

| 证据（相对Tests~/ZMD_URP） | SHA256 |
|---|---|
| `Research/Live061736CameraLight_20261115/camera-061736.json` | `ED6E96E2BA36CADF222C0D08297134655F86CA245A73C7CE463898A366FA2A04` |
| DTO钉住的body Transform CB | `AD8AC2BB8BE184975E9BB4676EDF04EE91CD7AC4C967B7E977563B5BD20DD4D3` |
| `Research/Live061736CameraLight_20261115/camera-light-comparison.json` | `C46D84AF3603FFEDA12476D6F0221E5005DC85DE100D92C5EFC184072F324DBE` |
| `UnityProject/TestResults/CapturedPreview-20261115-063311/captured-preview-checks.json`（首次创建副本） | `71A0289A81F262C8EFAE2F1049C51E4318B487963DD9B52DCAC845C8E6101BB2` |
| `UnityProject/TestResults/CapturedPreviewFinal-20261115-0637/captured-preview-checks.json`（最终NoSave） | `570B7D79D6292F613D59A039C4801111D3226A91F00130B829F9BE7E7DC6DB15` |

最终NoSave检查覆盖HDR/encoded finite、两候选同HDR、固定骨骼姿态、完整相机恢复、默认Rim守卫、只变两条shadow flag及精确roundtrip、源文件未变。之后仅补Clear诊断计数归零，未改绘制行为。

```powershell
& .\Tools~\Preview.ps1 -Action CapturedPreviewChecks
```

本机 `ProjectSettings/EndfieldCapturedPreviewInputs.json` schema为 `endfield-captured-preview-inputs-v1`，`camera:{path,sha256}`指向DTO，再钉住实际CB。该动作后台运行、默认NoSave；首次创建副本可直接调用 `EndfieldCapturedPreviewChecks.Run` 且不传 `-endfieldCapturedPreviewNoSave`，存在副本即拒绝覆盖。

本帧仍只有纹理descriptor而无HDR/LUT/Bloom/阴影/深度像素。背景摆位、地面投影/脚AO、景深及完整原后期继续分开收敛；相机、灯记录及候选mask不等于最终可见性或整帧验收。
