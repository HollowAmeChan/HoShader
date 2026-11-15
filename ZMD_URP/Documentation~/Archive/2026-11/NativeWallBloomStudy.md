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

## 新组合的自然Play验证

2026-11-15北京时间08:31:28–08:31:46，`EndfieldNativeWallBloomDisplayPlayChecks` 实际进入并退出Play，在Unity 6000.3.15f1 / D3D11 / Linear / RTX 4060上通过。这里继续使用上面的同一保存scene与SHA256，以及已review的0811-v2非零墙面证据。Animator保持enabled、speed=1，由原预览控件的Start/Update/LateUpdate和普通动画系统推进；checker不设置Animator状态，不手工调用Apply、Play、Update或SampleAnimation。

| 自然推进观测 | sample 0 | sample 1 |
|---|---:|---:|
| 实际frame | 1017 | 1132 |
| 自然Play时间（秒） | 0.40041959325396825 | 0.800535933956916 |
| normalizedTime | 0.19067604839801788 | 0.3812076449394226 |
| pose SHA256 | `235C0FCE2D7FDC4701E8E6329C32AADEB675B593C65AA416D00F66F038A3BD20` | `953FABF279875B9A188AE47ECD5FF1E40599D7A5EDE1F7CE23BBA7BC9C242C3D` |

两次观测间隔0.40011634070294777秒，均为`A_actor_endminf_ui_overview_loop`、同一Animator state。每个时间点分别渲染两个LUT候选，保存新FP16 source、全部17级R11中间结果、FP32 encoded和sRGB presentation。独立审计实际读取80份唯一raw文件、502,442,480 bytes、229,375,860分量；格式、尺寸、row pitch、SHA256和有限性均通过。`frame.bloom`引用stage16同一文件，不另计一份。

同一时间点两个候选的source与全部17级R11 raw完全相同，encoded候选不同；跨两个自然时间，两个候选的source、最终Bloom、encoded和presentation raw均变化。独立对照图见下面证据表，已检查两时间×两LUT的输出。**这两份新动画输入尚未重新执行原DXBC oracle**，不能把上一节静态wall0811的36/36 exact结果直接套用到它们。墙面非零贡献来自固定的静态v2控制来源，不冒称每个动画时间点另做了wall-toggle控制。

实际source viewport两次都是640×480；原后期目标独立固定为2560×1600。测试在进入Play前显式设置`Overview.fixedCapturePreviewAspectOverride=1.6`，记录的camera aspect为1.600000023841858、FOV为22.169836044311523°，并核对`EvaluateVerticalFov(1.6)`。这个override控制投影，**不会调整Game View大小**。结束恢复原override=0与原aspect=1.3333333730697632。每次渲染均检查同一原墙binder Ready/enabled、原输入与shader、captured Overview与相机、12盏原灯和2盏显式无遮挡Rim。

报告与独立审计核对89个源资源及完整文件集合、15份实现身份和实际工程副本。19个被触及源对象保留完整稳定引用JSON，独立重新计算before/after相等及hash；scene dirty前后为false，wall bounds一致。仅清除此checker自己新增且序列化内容逐字相同的墙MeshRenderer临时dirty标记。姿势推进与每次render恢复属于冻结checker的运行时断言；221个half输运标记记录通过，但未逐个保留marker raw，不把它们描述为可独立重算的原始证据。

| 本次Play证据（相对 `Tests~/ZMD_URP/`） | SHA256 |
|---|---|
| `UnityProject/TestResults/NativeWallBloomPlay-20261115-0831/native-wall-bloom-display-play-checks.json` | `041D85ECA5AFEEE8ADA2E03013D835A013F51D8C872CA05A3AE29D771DFED3E4` |
| `Research/NativeWallBloomPlay_20261115/IndependentAudit0831-v1/independent-audit.json` | `4C66ADC9114505FE60312A393D51EF7F07CD6AC797B5164CF2854F6FB3930314` |
| `Research/NativeWallBloomPlay_20261115/IndependentAudit0831-v1/native-wall-play-two-times-two-luts-contact.png` | `D6A2E4FB455C2DA5CA798687E0214DEF425001566A8F6802EC76201DF5D4DC68` |
| `Editor/EndfieldNativeWallBloomDisplayPlayChecks.cs` | `8207A254B4FACCA35AB3B5B5F391BB02E543B9DBD01C3E68C4116152DD3F7D7E` |
| `Editor/EndfieldNativeWallBloomDisplayWindow.cs`（仅实现身份，窗口未打开验收） | `96CBF0FEDFEEF95F24FB03D8CD53824C857975D303121D9E684AC66B8E5E73A0` |

## 手动预览入口与固定机位合同

菜单为`HoShader/Endfield/Live original wall native352 Bloom candidates`。窗口不自动打开scene：由用户先打开上面已保存并通过hash验证的原墙研究scene，再选择原LUT profile、captured 2560×1600 spec、SceneStudy报告和0811-v2非零墙面报告；spec与两份报告的路径字段均有Browse。它会拒绝错误scene/hash、不同binder/原输入/shader/相机、额外stage或地面几何，以及不符合captured相机位置/朝向、Overview、aspect=1.6和FOV=22.169836°的配置。这里只提供native-wall固定机位研究入口。

用户可使用16:10 Game View；若实际viewport不是16:10，应在进入Play前主动将`Overview.fixedCapturePreviewAspectOverride`设为1.6。默认0保留普通viewport推导策略。窗口本身不应用姿态、不设置aspect/override/FOV、不禁用Animator、不采样clip；进入Play前检查scene与绑定，随后由普通控件建立Start/LateUpdate投影。可切换两个LUT、FPS上限、Live GPU、Render now、Fit/1:1以及显式Enter/Stop Play和Pause/Resume。Fit会重采样dither，1:1可能因窗口范围裁剪。

**这份Window实现尚未实际打开，未通过GUI/屏幕输运校准或显示验收。** 自然Play离屏raw通过不等于此窗口已显示正确，也不等于原游戏同帧画面；floor、脚AO、DoF、TAA/history和原raster差异仍按各自证据边界处理。

## CLI复现

在包目录运行。需先通过原墙面SceneStudy并保留它的报告与保存scene；输出目录必须不存在，同一隔离工程不并行运行Unity。

```powershell
& .\Tools~\Preview.ps1 -Action NativeWallBloomStudy `
  -NativeBloomDisplaySpec '<captured-2560x1600-spec.json>' `
  -NativeWallSceneEvidence '<native-wall-scene-study.json>' `
  -CaptureOutput '<fresh-output-directory>'
```

自然Play验证另用以下action，额外要求已review的静态v2集成证据；仍需全新输出目录，同一隔离工程不可并行启动Unity：

```powershell
& .\Tools~\Preview.ps1 -Action NativeWallBloomPlayChecks `
  -NativeBloomDisplaySpec '<captured-2560x1600-spec.json>' `
  -NativeWallSceneEvidence '<native-wall-scene-study.json>' `
  -NativeWallIntegrationEvidence '<native-wall-bloom-study-v2.json>' `
  -CaptureOutput '<fresh-output-directory>'
```

入口为`HoShader.ZMD.Tests.EndfieldNativeWallBloomDisplayPlayChecks.Run`。两项CLI均为隐藏D3D11 batch运行，不打开GUI、不操作桌面或游戏；后者确实进入/退出Play。固定2560×1600和捕获CB不能直接推广为自由机位、动态分辨率或通用场景方案。完整背景仍需外球与地面；地面投影和胶囊SH AO独立恢复，见 [NativeVisibilitySH.md](NativeVisibilitySH.md)。DoF当前仅前四核受控对照通过，不能通过任意blur掩盖材质/机位差异。
