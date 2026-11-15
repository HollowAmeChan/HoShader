# 原墙面与角色的原352/Bloom组合预览

2026-11-15，独立保存的原墙面研究场景已实际接入当前角色相机、FP16 HDR、17级R11 Bloom和原352完整LUT/暗角消费者。这次输入包含原网格墙面、原BC7和原raw CB，不再使用XIYAG替代背景。这里验证的是固定捕获机位下的组合与后期计算；地面、脚AO、DoF、TAA及原游戏最终同帧画面仍未验收。

## 独立场景与运行边界

输入场景来自 [NativeWallSceneStudy.md](NativeWallSceneStudy.md) 的保存重载测试：

```text
Assets/EndfieldStudies/NativeWall061736-20261115-075803-381/NativeWallComposite061736.unity
SHA256 DBD21738299B2B8C58FF3A9DE8B0A00B65997D9A3BED7884A8E3B037AB47D798
```

场景与原资产都只在 `Tests~/ZMD_URP/UnityProject` 内。checker重新读取上游报告、核对保存scene hash、打开该scene，再检查真实蒙皮角色、原墙面资源binder、绑定的captured Overview、12盏原灯和显式无遮挡Rim研究设置。原默认预览与原captured scene不被覆盖。没有新增RendererFeature，没有用背景图片替代网格。

这里沿用原墙面研究的受控Clamp、background queue、raster状态和URP投影方向适配。**不能将后期逐字节相同扩大为墙面的原raster逐像素相同**：direct/camera跨路径仍有5,060分量超出既定2e-5，最大误差0.0004884004592895508；PS `SV_Position.y` 与导数的通用适配亦未闭合。原始结果和边界继续保留，未放宽容差。

## 五组真实GPU控制

新checker `Tests~/ZMD_URP/Editor/EndfieldNativeWallBloomStudyChecks.cs` 复用已冻结的Bloom Display Session。隐藏D3D11 Unity运行在2560×1600下保存五组：empty、wall-only、actor-only、composite、composite-alternate-lut。静态控制期间临时冻结Animator，结束恢复；不能用这次静态控制代替该新组合的自然Play验证。

| 独立重新计算的观测 | 结果 |
|---|---:|
| wall-only相对empty有实际贡献 | 4,096,000像素 |
| 角色有贡献 | 744,045像素 |
| 纯背景上墙面贡献可见 | 3,351,955像素 |
| 纯背景组合未保持wall-only值 | **0像素** |
| 组合中逐FP16 RGB位保持actor-only值 | 691,782像素 |
| 组合相对wall-only有变化 | 744,045像素 |

角色边缘的透明合成会受背景影响，故不要求全部角色区域等于actor-only。两个LUT候选的HDR与全部17级Bloom完全相同，encoded结果不同；不自动指定原环境winner。221个不对称half标记通过。独立审计共核对49份纹理、595,285,240 bytes，格式、尺寸、row pitch、hash与有限性均通过。

新v2运行保存89个源文件逐before/after身份并验证完整文件集合，包括EndfieldPreview、该study目录和EndfieldDisplay。18个被触及对象保存完整JSON与dirty前后值，墙renderer bounds、相机矩阵和临时enabled设置恢复；scene dirty前后均为false。仅在已证明序列化内容逐字相同时，清除此checker自己产生的对象临时dirty标记，不清除预先存在的标记。

早期0808运行保留为历史，不作为这份v2验收。独立review发现“墙没有绘制仍可能通过”的缺口后，新门槛明确要求墙非零贡献及纯背景上可见墙贡献。独立审计使用实际empty/actor raw构造CPU零墙反例：旧门槛会通过，新门槛拒绝。这是CPU反例，不冒称额外GPU运行。

## 对同一新输入重新执行原程序

对v2刚保存的composite FP16输入，重新实际执行17个未修改原compute DXBC和两个未修改原352像素DXBC。新fixture单独冻结，没有把旧输入的期望套到新背景。

两候选共34份R11中间结果与两份FP32 encoded输出，合计152,917,240 bytes / 49,151,930诊断分量，36/36逐raw字节相同，最大误差0。固定abs/rel 2e-5与packed R11必须exact的规则不变。presentation只检查身份/域/有限性，不声称等于原捕获的UNORM目标。

| 本机证据（相对 `Tests~/ZMD_URP/`） | SHA256 |
|---|---|
| `UnityProject/TestResults/NativeWallBloomStudy-20261115-0811-v2/native-wall-bloom-study.json` | `C10137A58A016D57CA54FBA9BD066439C837C9D85BE1849B692F8F61CBB2E921` |
| `Research/NativeWallBloom_20261115/IndependentAudit0811-v2/independent-audit.json` | `23EB11B8CF0BE6215F33823D04E7777468C758985022847A5A21170F9210A292` |
| `Research/NativeBloomChain_20261115/fixtures-wall0811-v1/native-bloom-chain-fixtures.json` | `078DCE7CA98832470945447A173FAAE9CEE50E963A2B8637B9F147E05132B12E` |
| `Research/NativeBloomChain_20261115/wall0811-original-chain-audit-v1.json` | `26EF0EEC561A93A4242762ED5F97ACB7DF0B977E9FFDE6BA659BDEDC9AB15182` |
| `Research/NativeWallBloom_20261115/OracleComparison0811-v1/direct-original-dxbc-comparison.json` | `FCD8DA66C9EF3F554F2D003F586D9035C3120E3C29E594FFD3FF3AA368FE66D4` |

## CLI复现

在包目录运行。需先通过原墙面SceneStudy并保留它的报告与保存scene；输出目录必须不存在，同一隔离工程不并行运行Unity。

```powershell
& .\Tools~\Preview.ps1 -Action NativeWallBloomStudy `
  -NativeBloomDisplaySpec '<captured-2560x1600-spec.json>' `
  -NativeWallSceneEvidence '<native-wall-scene-study.json>' `
  -CaptureOutput '<fresh-output-directory>'
```

这是隐藏batch API渲染，不打开GUI、不操作桌面或游戏。固定2560×1600和捕获CB不能直接推广为自由机位、动态分辨率或通用场景方案。完整背景仍需外球与地面；地面投影和胶囊SH AO独立恢复，见 [NativeVisibilitySH.md](NativeVisibilitySH.md)。DoF当前仅前四核受控对照通过，不能通过任意blur掩盖材质/机位差异。
