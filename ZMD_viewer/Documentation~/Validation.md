# 当前状态与验证入口

更新于 2026-11-24。唯一预览场景的 12 个角色、238 条当前可播放动作通过 Unity Editor Play Mode 的自然 Animator 播放和单相机渲染检查，暂停与继续状态保留通过。十个非基准角色另有逐动作姿态采样及源 FBX 蒙皮数据对照，结果见[动画与蒙皮专项审计](AnimationSkinningAudit.md)。

2026-11-25：艾尔黛拉Hair01 Forward独立接入源58深度和负shadow-index径向资格门，具体源程序、R24与边界见[表面技术档案](../../ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md)。`ArdeliaFurSource/forward-hair01-rim-production-gpu.json` 的35原指令生产核draw通过，最大误差4.77e-7；`ForwardHairRim/scene-gpu.json` 和保存材质后重开 `scene-saved-reopen-gpu.json` 各13render通过。关闭native Outline后，源／URP深度差2,115像素；无Rim灯或未启用该材质时差0。当前径向实物差0，CP8 AutoRim非零、原帧与共享材质多角色范围未验。`saved-material-audit.json` 确认377材质仅Hair01该flag0→1、其它字段和scene不变。秋栗既有两机位8render原描边回归通过。

Role owner的第四MRT基础另通过190draw／310原格式读回，原258字节02010000；前三MRT及独立Load与原指令值误差0。`ArdeliaFurSource/RoleReceiver/native-owner-fourth-mrt-gpu.json` 仅证明受控真实材质pass，保存的十件绑定尚未迁移258／切换Role消费者。MatrixProbe u4的8render／3probe和8份旧buffer逐SHA回归通过；不据此提升Role全链精度。

2026-11-23 在原场景检查了 12 个角色的选择和 Reset Camera，所有相机回到正面。
伊冯和莱万汀的 17 个普通不透明槽已迁移为 `LessEqual`。两人的预览相机没有给
普通前向绘制预填活动深度，原先的 `Equal` 会跳过几乎所有这些表面。
从保存场景复核的同机位、同动作对照见 `TestResults/ViewerRenderRegressions` 和
`TestResults/viewer-saved-render-regressions.log`，包括两人的 `equip_to_overview` 中点。
佩丽卡、洁尔佩塔、艾尔黛拉、余烬、秋栗的未接入眼部辅助片不再进入普通表面绘制，
对应角色的专用合成仍待配置。专用影卡不进入普通颜色与描边的 GPU 验证见
`TestResults/OverlayRoutingChecks/material-checks.json`。黎风保存场景的同机位对照中，
开关专用 Overlay 改变 243 个像素，单独关闭不透明描边改变 67 个像素。
HairT 接回与抓帧一致的 Alpha 路径，在本帧对照中没有像素变化。发顶偏黑仍未解决；
需在用户截图的近景机位复现，并继续核对原版不透明描边的绘制顺序、深度和模板状态。

随后秋栗接入了自己的原生 CP、七灯、Role/Rim 图集与三张 Overlay，并以原场景完成本轮 GPU 检查；
其余上列未接入角色仍保持影卡隔离。秋栗薄壳使用保留原 BC7 mip2–7 字节的 32² 驻留候选，
不替换完整原图，也不声称该候选与缺少载荷的原抓帧字节相同。

## 环境与范围

唯一预览工程为 `D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`，
场景为 `Assets/EndfieldPreview/EndministratorPreview.unity`。Unity 使用 `6000.3.15f1`，
工程保存的 Windows API 为 D3D11。GPU 验证串行运行。
唯一 Viewer Unity 工程保留正式角色资产、当前导入与场景验证报告，以及 `Player` 和 `Maintenance` 输出。
2026-11-19 之前的逐轮 Unity 输出已清理。
六个退役 shader 试验工程的可恢复压缩包及清理回执见[工作区说明](../../docs/README.md)。

## 角色状态

| 角色 | 已有资料 | 恢复工作时需要核实 |
| --- | --- | --- |
| 女管理员 | 历史 FBX 派生动作、材质与场景基线 | 原生动作、特效和连续物理仍有未完成项 |
| 赛希 | 原生动作转换、材质、相机与 Feature 的历史验证记录 | 用当前源码和同姿态画面复核，作为后续角色对照 |
| 莱万汀 | 23 个正式动作、13 个 Renderer、15 个原始材质槽、50 张原始 GPU 贴图。第 2 帧灯光、衣料 LUT、透明发影顺序和角色阴影通过 D3D11 检查 | 默认机位、同姿态帧对照、HairT 描边光照、原生特效、MC1、IK/LookAt 和后处理 |
| 伊冯 | 24 个可播 UI 动作、12 个 Renderer、14 个原始材质槽、37 张原始 GPU 贴图。第 2 帧灯光、三层 Overlay、清漆和角色及 Rim 阴影通过 D3D11 检查 | 同姿态帧对照、第 3 帧可见挂件、两条 Humanoid 放松动作、root-motion、Timeline、MC1、IK/LookAt、特效和后处理 |
| 黎风 | 11 个 Renderer、13 个原始材质槽。第 2 帧十一盏局部灯、三层 Overlay、角色及 Rim 阴影通过 D3D11 检查 | 默认机位、同姿态帧对照、AO/DoF、原生特效和连续物理 |
| 佩丽卡 | 19 个正式动作、12 个 Renderer、14 个原始材质槽、38 张原始 GPU 贴图。第 2 帧九盏局部灯、方向光和环境反射通过 D3D11 检查 | 捕获机位、Cloth01 裁切、Overlay/HairT 合成、角色阴影、AO/DoF、MC1、IK 和特效 |
| 艾尔黛拉 | 18 个发布动作、15 个原生网格、18 个原始材质槽、65 张 GPU 贴图。Fur/Dye/Noise/源法线/mesh-UV VFX已受控发布；12个普通Surface SMR／14材质接自己的8灯、BC6H cube、Role13及actor Spot10，通过原场景51次D3D11渲染控制 | 两个Funnel Point配件动作未发布；Hair02普通N与休眠HN覆盖已修并以保存资产/真实Forward核对；原BC7/mip完整字节、外部Spot实例37、源cluster/动态光照输入、屏幕UV、Outline、Overlay、同帧图像、AO/DoF、MC1、IK与独立特效待对齐 |
| 洁尔佩塔 | 20 个发布动作、10 个原生网格、14 个原始材质槽、39 张 GPU 贴图 | 8 个独立 VFX 材质槽未映射；VFX 挂接和时序、fur 差异、相机/灯光、Overlay、阴影、AO/DoF、MC1 和 IK 待接入 |
| 余烬 | 19 个发布动作、12 个原生网格、14 个原始材质槽、40 张 GPU 贴图 | 两个独立 VFX 材质槽未映射；原生状态机混合和场景父节点摆位、捕获机位与灯光、Overlay、阴影、AO/DoF、MC1、IK 与特效待对齐 |
| 洛茜 | 20 个发布动作、16 个原生网格、19 个原始材质槽、48 张 GPU 贴图 | 7 个独立源 shader 槽未映射；原生 VFX、捕获机位与灯光、Overlay、阴影、AO/DoF、MC1 和 IK 待对齐 |
| 秋栗 | 20 个发布动作、10 个原生网格、13 个原始材质槽、32 张 GPU 贴图。19层薄壳、两张毛发图、原CP/七灯、Role9/Rim8×2、三张Overlay、early主深度回写及选择性Hair深度控制通过 | 同帧图像、完整噪声流送字节、HairT后段描边及更多姿态的透明遮挡待精确对齐。VFX、AO/DoF、MC1和IK另测 |
| 诀 | 20 个发布动作、18 个原生网格、22 个原始材质槽、51 张 GPU 贴图 | 18 个源贴图槽待映射，包含衣料清漆遮罩和特效贴图。原生相机与灯光、Overlay、阴影、AO/DoF、MC1 和 IK 待对齐 |

详细来源分别见[角色源库存](CharacterSourceInventory.md)、[莱万汀合同](LaevatainAssetContract.md)
和[伊冯合同](YvonneAssetContract.md)。恢复时从实际 definition 读取动作清单。

## 最近的验证边界

以下路径相对唯一预览工程：

| 证据 | 覆盖范围 |
| --- | --- |
| `TestResults/Maintenance/scene-hierarchy.json` | 该报告记录早期四角色层级整理；随后角色注册各自通过场景保存重开 |
| `TestResults/LaevatainIntegration/formal-import.json` | 15 / 15 材质、13 Renderer、23 / 23 动作、NativeMeshStreams 通过 |
| `TestResults/YvonneIntegration/formal-import.json` | 14 / 14 材质、12 Renderer、26 / 26 动作、NativeMeshStreams 通过 |
| `TestResults/LaevatainIntegration/scene-setup.json` 和 `YvonneIntegration/scene-setup.json` | 两角色正式场景保存重开、独立相机和 material-preview actor 通过 |
| `TestResults/material-yvonne-overlay-lighting-gpu.log`、`material-yvonne-captured-body-shadow-gpu.log` | 伊冯三层 Overlay、九盏局部灯、8 个角色 caster、7 个 Rim caster 和一次 HairT 接收 |
| `TestResults/material-captured-native-lighting-gpu-v2.log` | 莱万汀九盏灯与 Cloth01 阴影 LUT，伊冯 ClearCoat 的局部灯差分 |
| `TestResults/material-laevatain-late-hair-overlay-gpu.log` 和 `material-laevatain-role-lifeng-light-gpu.log` | 莱万汀按眼影、HairT、发影卡顺序合成，角色图集使用十个原始 caster。黎风十一盏灯发布通过 |
| `TestResults/material-lifeng-shadow-overlay-gpu.log` | 黎风三张影卡实际改变画面，角色与 Rim 图集各六个 caster，保存回原场景 |
| `TestResults/material-pelica-light-gpu.log` | 佩丽卡发布九盏局部灯，同机位开关对照差异 62,929 个 HDR 像素，保存回原场景 |
| `TestResults/CapturedMaterialPose/pose.json` 与 `TestResults/material-captured-hair-pose-gpu.log` | 伊冯 8 个、莱万汀 11 个源网格与抓帧顶点、索引和蒙皮权重匹配。两件头发按原矩阵冻结后，以抓帧机位在原工程渲染，对保存姿态分别有 66,802 和 16,774 个 HDR 像素差异。测试的其它部件仍使用保存姿态 |
| `TestResults/YvonneIntegration/render-check.json` | 伊冯当前 14 个材质、26 个动作和 3 个实际渲染采样通过；92 个贴图槽已映射，4 个明确未支持槽和 1 个缺失源文件单独记录 |
| `TestResults/ViewerActors/natural-animator.json` | 四角色共 97 个动作，2768 个 PlayerLoop 帧，Avatar、动作、相机隔离和状态保持通过 |
| `TestResults/PelicaIntegration/formal-import.json` 和 `scene-setup.json` | 佩丽卡 12 / 12 原生网格、14 个原始材质槽、38 张原始 GPU 贴图、19 个动作，正式场景保存重开通过 |
| `TestResults/PelicaIntegration/Player/multi-actor-player.json` | Windows D3D11 Player 五角色回归通过，116 个动作、3338 帧，独立相机、材质渲染和状态保持通过 |
| `TestResults/PelicaIntegration/Player/chr_0004_pelica.png` | 1280 × 768 实际渲染，12 个可见网格、14 个有效材质槽，粉色像素比例为零 |
| `TestResults/ArdeliaIntegration/formal-import.json` 和 `scene-setup.json` | 艾尔黛拉 15 / 15 原生网格、18 / 18 材质、18 原始槽、65 张 GPU 贴图；场景保存重开通过 |
| `TestResults/ArdeliaIntegration/unity-actor-check.log` 和 `TestResults/ViewerActors/natural-animator.json` | 六名已注册角色截图有效；艾尔黛拉 18 / 18 已发布动作通过自然播放和蒙皮检查 |
| `TestResults/AglinaIntegration/formal-import.json`、`scene-setup.json` 和 `TestResults/GilbertaIntegration/unity-actor-check.log` | 洁尔佩塔 10 / 10 网格、14 / 14 材质、39 原始贴图、20 / 20 动作和场景保存重开通过；8 名已注册角色截图有效 |
| `TestResults/AzrilaIntegration/formal-import.json` 和 `scene-setup.json` | 余烬 12 / 12 原生网格、14 / 14 材质、40 张原始 GPU 贴图、19 / 19 动作绑定，场景保存重开通过 |
| `TestResults/EmberIntegration/natural-animator.json` 和 `chr_0009_azrila.png` | 余烬 19 / 19 动作通过自然播放与蒙皮检查，11 个网格和 13 个材质在 D3D11 场景可见，九角色截图检查通过 |
| `TestResults/WulfaIntegration/formal-import.json`、`scene-setup.json` 和 `TestResults/RossiIntegration/natural-animator.json` | 洛茜 16 / 16 mesh stream、16 材质、19 renderer slots、48 张原始贴图和 20 / 20 动作通过；D3D11 截图显示 15 个网格和 18 个材质 |
| `TestResults/AkekuriIntegration/formal-import.json`、`scene-setup.json` 和 `natural-animator.json` | 秋栗 10 / 10 mesh stream、13 材质、32 张原始贴图、20 / 20 动作和场景保存重开通过；11 角色截图检查通过 |
| `TestResults/AkekuriIntegration/formal-import.materials.json` | 秋栗从同一构建刷新 13 / 13 材质，保留 32 张原贴图，四个毛壳贴图引用均绑定，无缺失或未映射纹理槽 |
| `TestResults/akekuri-fur-role9-sm5-scene-gpu.log`、`AkekuriFurNative/fur-role9-gpu.json`、`ears/tail-role9-filter-contract.json` | Fur角色阴影改为原九比较tent直接读取D16，退出HairT RG8；21组原DXBC tap/生产GPU对照误差0。当前场景九槽role、两组八槽Rim、一个HairT receiver；毛壳黑/白控制改变15,465/56,706像素，角色开关11,001/251,249，Rim214/3,562，两处复测0。耳部新旧核29像素有微差、尾部此机位0差；所有请求后valid清零，每次渲染检查Shader编译错误。已查看实际耳/尾PNG。仍非原帧图像验收 |
| `TestResults/fur-dye-production-v2-gpu.log`、`ArdeliaFurSource/fur-dye-gpu.json`、`fur-dye-forward-gpu.json` | Dye已晋升正式 `EndfieldFurDye.hlsl`、原关键词和T30。原工程串行D3D11以source-audit v2输入（SHA256前缀 `b157c7a428763c1d`）通过208项函数/合成采样、31次实际Character ForwardLit albedo cutpoint及15组原秋栗夹具回归；Forward最大误差5.96e-8，含24次源颜色/关键词控制、2次mip/bias和5次空间ST检查，每次draw检查编译错误。MPB SetVector注入夹具已解码原始颜色，未覆盖普通ShaderLab Color序列化/Importer颜色传输、原BC7、完整光照或整帧 |
| `ardelia-native-install-and-scene-gpu.log`、`ardelia-native-saved-scene-gpu.log`、`ArdeliaFurSource/{actual-scene-native-lighting-gpu,caster-projection-uniform-gpu}.json` | 前次安装已保存原场景并重导18/18材质、65原图，保留14个native标志、2个stochastic与3个cutout caster；首次检查误期待1个透明Hair receiver而失败，源PS已确认为2。修正后从保存原场景重开，以51次实际相机绘制通过3视角CP主光/cube/8灯RGB归零、5个毛壳特征、Role/Spot、Fur黑白控制，6次稳定HDR/alpha复测最大差0；当前3次冷提交差0，只描述本次native-light条件，不宣布先前generic-light丝袜首帧问题修复。Role13/actor Spot10、1盏shadow lamp、2个透明Hair receiver均验证；3个动作时刻的9Skin＋2Hair按原rootBone和C basis跟随，42次renderer/index帧观察最大矩阵误差0，非源动画精度证明。RenderGraph实际caster矩阵四像素读回误差0；receiver反推与原VS差1.5258789e−5，receiver944保持独立。随后同一加载场景的秋栗Fur/mip字节、Role/Rim、Cloth02、Hair Equal、Overlay与early-depth回归通过，repeat差0。外部Spot37、当前蒙皮/姿态、源cluster与最终原帧仍partial |
| `hair-normal-selection-micro-v2-gpu.log`、`hair-normal-selection-saved-scene-gpu.log`、`ArdeliaFurSource/hair-normal-selection-{gpu,scene-gpu}.json` | 9个真实Importer用例与90次HairSetup cutpoint通过（独立原图采样差0、法线最大1.19e−7），保留BC5 N／BC7 HN原2048²/12mip与payload SHA。正式重导18材质/65原图后，Hair02保存N、Hair01/HairT保存HN，14个native及caster/equality状态保留；休眠别名单列inactiveTextureSlots。唯一原场景10次实际Forward绘制中，N对旧错误HN的全身/头部近景分别变化91/413像素，最大HDR差.0991211/.0698242；所有控制Role13/Spot10/1light/2透明Hair数量不变，恢复HDR/alpha差0。原scene SHA前后均4a1498c79f313128c5972a52404afea428331a834e452a2f45351580a36033b7。后续同会话秋栗回归通过。仅恢复此已识别源槽变体，非完整原PS/原帧或未来RGBA普通N验收 |
| `AkekuriFurNative/outline-camera-inputs-gpu.json` | 临时runtime feature在原秋栗相机opaque前/transparent后各1个ColorMask0实际draw，经同一导入像素UAV读取P/VP/V/screen，保持activeColor、不改rendererData/scene。两阶段Pyy=−5.10415411且匹配同cameraData的GL(true)，VP−P×V误差0、零depth-offset重投影误差0，screen倒数误差5.22e−8；当前无有效TAA jitter，history仅本次与独立no-jitter VP数值一致。未执行候选Outline几何/PS、真实Mask、非零jitter/MV或Player backbuffer；不能据此将history global视为任意camera的可靠producer |
| `outline-kernels-and-infrastructure-v2-gpu.log`、`AkekuriFurNative/outline-infrastructure-gpu.json` | 原工程串行先通过Lighting143draw（max1.19e−7）、Role4的30fixture/126draw（coords/raw visibility max0）、Prelight368draw（max2.98e−8）。随后唯一原scene重开，1次初始化warm＋1次实测render的两个RasterGraph阶段/6draw直接调用正式CameraInputs工具，VP/Projection/Screen/owner传输与Reset/wrong-camera负控均误差0。观测pipeline null→URP及renderer初始化重建、warm后稳定；首失败report独立保留。scene SHA仍4a1498c79f313128c5972a52404afea428331a834e452a2f45351580a36033b7，rendererData不改。只证明已测kernels和无TAA相机工具，不证明完整native Outline caller/PS/调度；Late迁移未启用 |
| `TestResults/ArdeliaFurSource/fur-variant-source-audit.json` | 三帧Noise1/Dye.644/Sharpen1；实例row13 mask均0，terrain/snow/rain休眠。活跃法线保留源R*A解码/TBN合同；VFX正确为t22 Main/t23 Blend，offset .61、threshold .22220002，不能判零。源选BaseST后的UV0并由_VFXParams0.w驱动非零Main滚动；mesh-UV/时间传递现已接生产并另行验证；screen/projected UV仍缺能力。可选整体透明度乘子关闭不代表VFX颜色关闭；源证据不等于生产或整材质通过 |
| `TestResults/fur-noise-final-micro-gpu.log`、`FurNoiseNativeSlice/{result-audit,fur-noise-production-gpu,fur-noise-tt-production-gpu,fur-noise-forward-gpu}.json` | 同设备D3D11原8条hash指令oracle和生产123组（含20个原UV1层号）、648组TT、16组横向camera/light gate及246次真实Forward空间流向/独立AO控制全部通过，最大误差0；15组秋栗生产夹具回归保持原误差范围。另 `fur-noise-akekuri-reimport.log` 的13/13材质/32原图重导与 `fur-noise-saved-scene-gpu.log` 的完整保存场景Fur/Role/Rim/Overlay/early-depth控制通过，复测差0。独立参考UV来自原指令flow，直接GPU采样R后按原12条指令解释，避免理想双线性精度差；使用合成RGBAFloat，不是原BC7/完整PS/最终画面。完整艾尔黛拉Fur的实例/场景输入与同帧图像仍待闭合 |
| `fur-normal-final-gpu.log`, `ArdeliaFurSource/fur-normal-production-gpu.json`, `fur-normal-forward-gpu.log`, `fur-normal-forward-gpu.json` | Source decode/raw-TBN/geometric no-map functions: 144 original-instruction fixtures x native illumination 0/1, 288 draws, max1.19e-7; actual Character ForwardLit mapped/no-map 16 fixtures x both states, 32 draws, max5.96e-8. no-map keeps dirty bound texture and BumpScale2.12 yet routes to geometry. Imported source t20 format confirmed BC7 sRGB512x512/10mip. Fixture map texels are decoded RGBAFloat, not original BC7 source sampling or frame parity |
| `cloth-vfx-forward-gpu.log`, `ArdeliaFurSource/cloth-vfx-{production,forward}-gpu.json` | 36组原指令/三捕获CB与时间夹具、UV边界与四个C#时间API控制共117draw通过，UV最大1.907e-6，coverage/Fresnel/HDR颜色误差0；实际Fur+VFX Forward的90个常量/空间纹理与actor/camera时间控制误差0，另7次native预乘绘制以alpha3/16、非零prior和flag0/.7/1核对完整输出及开关差分，误差0。mesh UV0/1、独立Blend UV、LOD0、滚动和整体透明度乘子已接生产；`cloth-vfx-akekuri-reimport.log` 的13/13材质/32原图及 `cloth-vfx-saved-scene-gpu.log` 的保存场景Fur/Role/Rim/Overlay/early-depth回归通过；不是原BC7、原全PS或整帧 |
| `cloth-vfx-color-after-gpu.log`, `ArdeliaFurSource/cloth-vfx-color-transport-gpu.json` | 真实FormalImporter.ApplyMaterial与原Properties/CBUFFER探针，Fur02三字段×三CB窗×两次应用共18观察，max0；修复前max45.3747063。仅该角色/材质/源shader的两个非零捕获字段在Linear项目做一次Color.linear到目标HDR，A不变；全零FresnelColor保持源值；5组UV边界/源关键词门控和未审计完整Ardelia关闭断言通过，未更改保存场景的完整Ardelia Fur或泛化其它颜色合同 |
| `TestResults/ArdeliaFurSource/fur-sampler-residency-audit.json` | 三帧四图共12/12描述符及源mip0创建CRC32C吻合：FurMap512²/1mip Linear，Dye2048²/12mip sRGB，FurDir/normal512²/10mip sRGB。全尺寸顶层有独立来源证据，不继承秋栗32²/mip2子链；未观察低mip、创建后更新或捕获GPU像素载荷 |
| `TestResults/AkekuriFurNative/outline-geometry-gpu.json` | 原Outline后蒙皮74条指令的33组候选VS核对通过，最大误差7.45e-9；wrapper的carrier/normal保持检查不等于生产适配。随后已推广为受限秋栗原生Runtime核，实际场景接线另行验收 |
| `TestResults/akekuri-fur-saved-gpu.log`、`TestResults/AkekuriFur` | D3D11 从保存场景核对 19 层 UV1、两张 BC7 贴图和 Hair/HairT 队列。耳、尾同机位薄壳开关分别改变 8,404 / 57,144 个像素，无非有限像素或错误材质色。完整 128² FurMap 与 source-derived 32² 子链的相机/UV A/B 另行记录；最终边缘法线调整通过 `akekuri-fur-forward-compile.log` 的 Forward 编译 |
| `TestResults/akekuri-native-material-inputs-gpu.log`、`TestResults/AkekuriFurNative` | 安装并保存秋栗原生 CP/七灯/角色和 Rim 图集/三张 Overlay 后，当前相机验证通过：Role9、punctual16、两盏 shadowed Rim、HairT+Fur 两路透明接收。耳/尾薄壳开关改变15,924/52,383像素；32²子链/128²原图改变29,314像素。三张 Overlay/一张 PreDepth 改变1,644像素；Cloth02 独立 Forward gate改变1,391像素且复测相同；MPB sampling=(1,-1,0,0)，完整/子链 BC7 SHA256 都吻合源载荷。此为当前链的检查，非原帧像素验收 |
| `TestResults/akekuri-fur-material-variants.log`、`TestResults/AkekuriFurNative/fur-instruction-oracle.json`、`fur-material-gpu.json` | SHA 锁定原 DXBC 的覆盖/流向1,320组、TT300组、位移240组、变体324组、染色25组通过。15组原指令生成夹具在原工程 D3D11 调用生产 Fur coverage/cutoff/color/expand，最大误差2.99e-8/0/0/7.46e-9；覆盖流向强度0/小数/1、锐化与染色、不同A/B。使用恒值 RGBAFloat 纹理，仅证明局部算术和零实例mask边界，不证明实际采样/mip或原帧一致 |
| `TestResults/akekuri-fur-sampling.log`、`TestResults/AkekuriFurNative/fur-sampling-gpu.json` | 生产 Fur 采样函数的11项真实 GPU mip哨兵/空间色块检查通过，最大误差0。覆盖 profile→camera→URP bias优先级、小数LOD最近mip、负bias、Repeat越界和双线性接缝；刻意相反的纹理filter/wrap设置不改变显式sampler语义。使用合成颜色链，不能据此声称游戏BC7或驻留字节相同 |
| `TestResults/akekuri-depth-transport-controls-gpu.log`、`TestResults/AkekuriFurNative/overlay-depth-contract.json` | 原工程串行D3D11通过。耳/尾Role开关改变11,061/251,248像素，Rim为214/3,557，恢复后重复差均0。early回写改变391个主深度像素，无PreDepth的负例深度/颜色差均0。Hair Equal实际网格黑遮罩控制改变39,839像素；原遮罩前视变化0。当前姿态HairT颜色贡献差0，报告仍明确未证明原HairT画面一致；无Receiver的SceneView/材质小球不支持该native opaque Hair门 |
| `TestResults/AkekuriFurNative/fur-resident-hash-audit.json` | 离线审计三帧FurMap/方向图/BaseMap共9/9资源CRC32C匹配；resident顶层32²/1024字节加实际desc=`e7ee6624`。仅desc/整链/顶层改字节负例不匹配；低mip改字节不改变hash，明确不证明低mip或创建后GPU更新。完整128原图和1392字节派生子链SHA仍分别锁定 |
| `TestResults/akekuri-variant-depth-retention.log`、`TestResults/fur-dye-akekuri-reimport.log`、`TestResults/fur-dye-saved-scene-gpu.log`、`AkekuriIntegration/formal-import.materials.json` | Dye发布后秋栗材质重导13/13、原图32及保存场景薄壳检查通过；unsupportedTextureSlots/unmappedSourceKeywords/missingFeatureInputs均0。保留Fur ColorEnable/Sharpen=0、DirEnable=1、native/dither=1和源Dye关闭；Hair native equality=1；Cloth02 alphaClip/cutout=1、ForwardClip=0、cutoff=.52。其余未映射历史属性并不因此算作完整材质能力已恢复 |
| `TestResults/JueIntegration/formal-import.json`、`scene-setup.json` 和 `natural-animator.json` | 诀 18 / 18 网格流、20 材质、22 个 Renderer 材质槽、51 张原始贴图，保存重开及 20 / 20 动作通过。D3D11 截图显示 13 个网格和 15 个材质 |
| `TestResults/JueIntegration/Player/multi-actor-player.json` | 12 / 12 角色、240 / 240 动作、6908 帧自然播放，全部角色材质渲染和选择切换通过，D3D11，errors / warnings 为空 |
| `TestResults/JueIntegration/Player/chr_0032_lizhiyan.png` | 1280 × 768 Windows Player 截图，诀的 13 个网格和 15 个活动材质可见，洋红像素比例为零 |
| `TestResults/PlayerValidation-20261121d/viewer-validation.json` | 女管理员基线 Player 通过；24 个动作、UI、Generic loop、AO、DoF、Overlay、Role/Rim shadow 通过 |
| `TestResults/Player/player-build.json` | 最新 Windows Player 构建成功；Unity `6000.3.15f1`，0 errors、4 warnings |

伊冯ClearCoat新增证据独立于上述历史局部灯检查：`YvonneClearCoat/source-audit.json` 将三捕获105／100／99的PS9c7e7b7df24d3228（native838／ref250）、真实CB及T25绑定闭合，8,622 indices／1,871 positions匹配10月源；当前saved prefab仍是7月几何，不能把源身份一致写成生产mesh／skin／pose对齐。

`YvonneClearCoat/production-gpu.json` 对生产 `EndfieldClearCoatCore.hlsl` 的55个正常、同适配器原token重放逐RGBA float32 bits零差；另1个serializer失败后的+Inf raw诊断也一致，但没有completed replay／adapter／实际上传报告，不取得同一oracle资格。共56生产draw及56旧式诊断draw，mismatch0，旧式NDF不同19行；`formalNativeOracleAccepted=false`、`formalNativeReplaySuitePassed=false`原样保留。主光恢复原两MAD／平方／DIV／等值1，去除NoH clamp和epsilon；点光原链正确，本轮未改。smoothness .85的6个有界NoH例中旧式不同3例，NoH1源1975.52417（44f6f0c6）对旧1975.30969（44f6e9e9），紧邻1下方源1974.59448对旧1974.38025；NoH−1.25等越界控制不当实景输入证据。

`YvonneClearCoat/scene-gpu.json` 两机位14render通过：source Mask对black为86,989／64,578像素，white对black为157,050／131,171，smoothness为86,947／64,685；alpha差0，repeat／restore差0，scene与材质磁盘hash不变。范围仅真实Forward涂层输入／激活与响应，不是旧／新NDF的最终HDR差或完整原PS／原帧验收。随后 `YvonneClearCoat/scene-saved-reopen-gpu.json` 的RunSavedLoaded从保存mat／scene读baseline，不Configure、不注入，又14render通过，贡献与首轮一致，repeat／restore的RGB／alpha差0，scene／mat SHA前后不变；仅Shader代码修复，没有mat／scene保存。当前7月geometry、skin／camera和源viewport等边界继续保留。

洛茜的两种透明 HairT 材质保留各自的原始 `_ZWrite` 值 1 和 0。运行检查验证透明关键字、渲染队列和深度写入值的合法性。

诀的 `overview_to_weapon_01` 在验收采样区间内，源 `Root/Bip001` 旋转约 176°，角色 `Root` 保持恒定。发辫和武器挂点的源曲线解释了全骨架采样中的大位移。原游戏同一时段的画面仍待对照。

静置姿态的材质槽和动作绑定已通过当前源码、资产和实际 Unity 场景检查。YvonneIntegration 的导入报告记录转换前的 26 条动作；当前 Generic Viewer 过滤两条需要 Humanoid 烘焙的动作，改以 24 条作为可播放基准。原生特效、物理、后处理和完整
捕获帧 parity 仍须单独验收；历史数字与测试范围摘要保留在
[2026-11-19 验证快照](Archive/2026-11/Validation-20261119.md)及[交付归档](Archive/2026-11/DeliveryValidation.md)。

## 复现 CLI

文档与注册表检查可离线运行。

```powershell
Set-Location 'D:/Unity_Fork/HoShader'
python ZMD_URP/Tools~/documentation.py --check
python ZMD_URP/Tools~/texture_registry.py --check
```

下列 Viewer.ps1 批处理入口须先保存并关闭唯一工程与 Player；Pipeline 检查复用唯一后台 Editor，不与批处理并发。

```powershell
& ./ZMD_viewer/Tools~/Viewer.ps1 -Action InspectorAudit
& ./ZMD_viewer/Tools~/Viewer.ps1 -Action BuildPlayer
& ./ZMD_viewer/Tools~/Viewer.ps1 -Action CheckPlayer -Output '<新的输出目录>'
```

通用蒙皮和机位检查入口见[测试说明](../Tests~/README.md)。完整历史命令、已知 warning、
固定输出路径和逐轮报告见[整理前验证页](Archive/2026-11/Validation-20261119.md#复现-cli)。

## 秋栗原生描边（2026-11-24）

源identity固定 native523/ref453，不把共享VS误当不透明材质。`native-outline-production-kernels-v2-gpu.log` 已通过真实运行模块：Main624draw／4.77e−7，Prelight368draw／2.98e−8，Role4三十组126draw的投影与可见度误差0，Geometry33组原VS截点，Fog117draw／2.03e−6。报告分别为 `AkekuriFurNative/outline-{main,prelight,role4,geometry,fog-rgb}-production-gpu.json`。注入texel／CB切点与合成D16证明各个核的边界，不等于实际骨架、当前场景或完整原帧。

`native-outline-production-extended-gpu.log` 的实际Spot核已通过28组／138draw及19项策略门禁：source投影及逐tap UV最大差0，最终可见度最大1.38e−6。`outline-punctual-contribution-production-gpu.json` 另有300次真实Runtime Default／Ramp调用，最大误差0，并记录13组独立分步舍入反例；保留source最终MAD而不先乘alpha再加。

`eye-stencil-source-publication-gpu.log` 正常exit0：全部24个正式Eye材质从独立源DTO发布同名PreZ标记并保存，再次dry-run无变化；实际Receiver／OverlayReceiver两种pass的27项D32S8检查验证36／52、Iris着色0／1与mask20／16／4，全部通过。首个纯算术脚手架使用identity clip时错误清深度0导致无几何，修为明确深度1并显式仅清Color；该控制不等于真实camera深度合同。另一轮GPU检查本身通过但在退出时遇到Burst缓存线程MonoManager崩溃，原日志保留，后续用进程级`--burst-disable-compilation`复核并正常退出，不混称前一进程成功。

`EndfieldAkekuriNativeOutlineChecks.RunBatch` 只在原工程加载一次既有场景，测试事务Core五个故障点后，接线已有单材质的early cards→HairT99→Outline100→深度回写；通过真实贡献、恢复重复、Mask／brightness／Tint与计数后才保存。正式场景报告 `AkekuriFurNative/NativeOutline/scene-gpu.json` 已通过并保存：`akekuri-native-outline-saved-scene-v2-gpu.log` 正常exit0，25draw，3视角Outline改变2,217／4,467／5,824像素，Mask改变3,541／14,007／18,908像素；6次还原HDR／alpha最大差0。计数为Overlay3／PreDepth1／IrisOverlay1／HairT+Outline2／bridge2、Role9／Spot16。真实Core五故障点回滚通过，含新renderer资产保留但未注册。首轮未保存的失败来自PSSetShader前缀误配PSSetShaderResources，已按exact命令及draw前边界修复并完成全部12项离线来源条件复核。原draw98、Floor101、原atlas像素、动态cluster、MRT/MV和原动作仍分开验收。

保存后的再次重开 `akekuri-native-outline-saved-reopen-gpu.log` 也正常exit0，报告 `NativeOutline/scene-saved-reopen-gpu.json` 确认loadedSavedNativeDeployment=true：未重配、未重存，scene SHA前后均f568650e…，又25draw的3视角贡献／6次恢复均与部署时相同。`saved-deployment-source-audit.json` 的实际YAML／GUID链亦核对hair layer10、camera／Late index3、renderer透明排除bit1024且opaque／prepass保留、native1和earlyfalse。

## 艾尔黛拉表面变体（2026-11-24）

`ardelia-fur-surface-reimport.log` 在唯一原工程完成18/18材质、65张原始贴图的正式重导；角色输入missingFeatureInputs、missingTextureFiles和unmappedMaterialMappings均为空。外部 `M_fx_ardelia_toppotential_01` 另有两个未支持的特效槽，不据此宣布外部特效完成。Fur02只有原始8张活跃图和3份CB1窗口合同齐备才放行；第9个绑定槽Packed在原关键词关闭时保持休眠。

`opaque-fur-normal-gpu.log`：360次函数、120次真实无Fur Forward、24次raw插值探针和12组编码0旧路径对照通过，最大误差1.19e-7。source普通Cloth法线独立于光照profile，源sRGB法线格式保留；注入控制本身不证明BC7采样或最终帧。

首轮 `ardelia-fur-actual-scene-gpu.log` 的21次实际绘制因默认机位冷帧与重复帧不一致而失败，原报告保留为 `ArdeliaFurSource/actual-scene-fur-cold-initialization-failed.json`。差异主要在普通光照路径的丝袜材质，第二次submit起双腿稳定，两个Fur近景的HDR重复精确为0。尚未从这些证据确定唯一GI/reflection/SSAO初始化原因；后续把冷帧单独保留，并要求任何材质A/B前已有精确稳定的baseline，不降低重复阈值。

复验 `ardelia-fur-actual-scene-stabilized-gpu.log` 已通过23次实际绘制：完整原始9520顶点／20层毛壳、8个活跃贴图消费者（9槽绑定）及独立bias/time均核对。前置稳定检查和三个视角最终repeat共4次，HDR最大差均为0。正面近景Fur／Dye／Noise／normal／VFX单项关闭分别改变35,252／34,673／85／31,607／2,142像素；侧面及默认机位各分支也都有非零变化。冷初始化本身仍改变13,114像素，单独记为初始化观察，不包装成已修复的运行时问题。该早期表面报告使用generic URP光照；当前已由capture2 native光照替代，旧结果不据此升级为原帧通过。

独立表面输入已通过 `actor-surface-inputs-gpu.log`：14次D3D11绘制、9项API断言与93项renderer/index MPB所有权及生命周期断言。明确验证角色采样bias不再依赖光照profile、相机Clear不覆盖角色、publisher禁用后恢复profile/camera/URP回退。合成mip哨兵和固定LOD控制仅验证传输与采样选择，不替代角色原纹理/原帧对照。

## 独立 native PreGB 材质法线

源40–49十draw的顺序／索引／Cull／clip／stencil和Depth0／Stencil0初始clear已冻结；新产品独立于旧几何Receiver。normal模式为Hair RG、Eye／Face无map几何、Skin／Cloth R×A/G；normal BA保留源类型值，独立R8 coverage只表示已审材质normal。普通normal和HN的原格式／色彩空间保留，Fur01底层PreGB t1是sRGB，不能统一转Linear。

`ardelia-native-pregb-all-normal-raw-gpu.log` 的前置微测已通过：Runtime Hair186draw／float最大2.39e−7，非Hair五PS570draw／最大1.20e−7；物理R10使用native4byte读回，packed RG最多一个10-bit码值，A2误差0。真实材质pass另有14组MRT／depth／stencil／clip控制通过（含显式null Brow的ShaderLab白默认及runtime输入快照），含源Base alpha bias−1拒绝与0保留。第一轮ReadPixels未证明packed格式，相关失败已归档；不通过提高容差掩盖。原Scene安装早期因未消费Eye Brow空槽的null／empty和JsonUtility将null class实例化为空对象而停下，均未保存；现在真实Unity材质／原图／CB检查先于Scene加载，10/10通过。R10的Sample查询false另造成一次门禁拒绝；实际RT→独立Load／Point误差0，writer已按Render用途检查，未换A2R布局。

当时真实Scene附件验收另记 `ArdeliaFurSource/NativePreGB/scene-gpu.json`，不得用前述函数／合成网格代替。后续opaque Hair01消费者进展见下节；源50–54深度／环境、原蒙皮与同帧最终像素仍独立开放。

当前Ardelia native光照已有保存重开报告 `ArdeliaFurSource/actual-scene-native-lighting-gpu.json`：51draw／14个native材质、8灯和BC6H原cube通过控制；完整角色18件材质及全帧仍为false。早期generic表面结果不是当前材质状态。

## 毛壳法线分层AO

`fur-normal-occlusion-production-gpu.json`：219draw，最大9.71e−7；极端Z source-floored bits检查576次，tiny-positive AO检查288次且相对误差／ULP均0。精确原HEX floor为0x24e69595，不能将decimal打印0当零。`fur-normal-occlusion-forward-gpu.json`：222次实际ForwardLit AO debug输出，最大3.11e−7，包括no-map／Packed路径回归；不作为有效native灯光最终颜色验证。正式接线复用单次normal采样、传递原下限后／缩放前Z，限定已核mapped/no-Packed；weather producer仍不支持。

真实已加载原Scene的可见消费另记 `ArdeliaFurSource/NormalOcclusion/scene-gpu.json`：同一次加载里检查原BC7法线AO与flat／no-map、原native beauty的FurAO控制及精确恢复，不新开工程或复制场景。

## 本轮真实Scene与持久化边界

`ardelia-material-normal-and-fur-ao-gpu.log` 正常exit0：PreGB8render与Fur AO9render均通过。normal覆盖239,680像素，Hair89,999；flat HN改变89,834个packed normal，在同深度几何对照中的RG码值最大差0；完整旧几何normal/depth重复相同。FurAO参数改变28,806个native-light像素，原BC7与flat normal的AO-debug改变4,404像素；flat／no-map、AO／beauty恢复差均0。

随后独立保存审计发现，旧全组件EditorJsonUtility恢复把scene PPtr清零，旧 `viewerStateFullyRestored` 字段只代表JSON相等，不能作为保存正确证明。原场景已逐字节恢复到f568650e…，问题保存保留在TestResults，GPU断言位于该恢复之前。测试helper已去掉所有scene JSON往返和保存；`EndfieldNativePreGBDeploymentChecks` 仅在原Scene直接配置未激活的Ardelia，不切角色／移动相机／采样动作。其 `NativePreGB/scene-deployment.json` 与磁盘引用审计单独决定持久化是否通过。

无状态改写部署的独立磁盘审计 `NativePreGB/saved-deployment-source-audit.json` 已PASS：881→882 serialized对象；仅新增1个native组件和旧camera的组件指针，0删除／0其它语义变更，10绑定与60材质标量正确，scene SHA9c2cda13…75ab4e0。known-broken保存文件另作负控被正确拒绝。C#保存后观察器的keyLight假空误报对应before／after ID均0，不能解释为非空引用丢失；磁盘所有旧引用的语义比较独立通过。没有另做保存重开GPU验证。

## 艾尔黛拉 opaque Hair01 描边（2026-11-25）

本轮仅安装原draw94、native526/ref455／PS75576a00d3d97fdf的Hair01程序，不放开全部opaque材质。`outline-main-production-gpu.json` 通过29组原HEX输入／326draw，最大4.77e−7；`outline-opaque-rim-production-gpu.json` 通过29组／203draw／812 scalar，最大9.54e−7、线性深度误差0。Main使用解码材质normal、非LUT阴影色、原始G；palette radial仅用于局部灯资格，PS归一化VS normal仅用于Spot bias。独立28组原HEX比较证明Arde Spot0可复用既有九tap核，所有中间截点及最终visibility差0。

`OutlineNormalInputs/outline-normal-production-gpu.json` 通过56draw，最大1.20e−7，覆盖源顺序carrier重投影、ftou、XZY decode、非均匀图的真实RG Load、coverage／状态拒绝。源ftou负值到0与Viewer越界拒绝分别记录，不能混称同一行为。PreGB实际VS改用producer自己冻结的VP；consumer通过同graph Publication取得执行时的Frame，校验camera／frame／subject／资源实例／origin。`producer-scene-gpu.json` 的8render／3次真实同pass探针已通过：本机origin=BottomLeft，owned VP、实际UNITY VP／View、投影坐标差0，owned clip差1.20e−7；五附件及HDR的所有重复／移除探针对照差0。

`native-pregb-raster-gpu.json` 本轮15项实际pass检查通过，新增D32S8复制后Iris bit16仍保护眼睛的负控；opaque描边使用该私有模板，不能假定URP Forward已有角色模板。Rim直接使用原PS position.w；原VS保留clipW及当前透视矩阵已和[微软D3D11.3 §16.3](https://microsoft.github.io/DirectX-Specs/d3d/archive/D3D11_3_FunctionalSpec.htm#PixelShaderInputs)交叉核实，不能再取倒数。53／54原球壳／地板的VB／IB／矩阵及无discard、58原PointClamp Blit也已找回，见 `outline-depth-producer-followup-source-audit.json`；这不等于当前已重放这些draw。

`OpaqueOutline/scene-gpu.json` 的8次原场景实际渲染通过：native Hair01改变17,261像素，扣除Forward变化后的Rim控制影响2,510像素；重复、normal producer移除与显式禁用对照、所有输入恢复的HDR／alpha差均0。无Overlay的角色独立持有原CB1 fog71–87行，不通过空Overlay伪装输入；既有Overlay复用相同fog传输。该早期报告当时使用URP Rim深度与旧几何Role receiver；后续source40–58、source74及source88–93入场产品分别见下段独立验收，原normal／atlas像素和原帧最终颜色仍开放。

只在唯一原工程使用Pipeline后台D3D11编辑器串行执行，未新增工程。DTO检查器通过Newtonsoft读写公开字段：Pipeline临时程序集中的JsonUtility会漏掉嵌套fixture，不能用primitive header成功冒充完整输入。配置保存前重新载入原磁盘Scene，不保留测试Select／Reset／相机状态；独立磁盘审计决定部署持久化是否通过。

`outline-position-w-raster-gpu.json` 另以实际D3D11三角形验证原PS输入语义：clipW为2／4／8的常量组和非均匀(2,4,8)组，共64像素，原始SV_Position.w与透视插值clipW差全0。这是实际PS输入读取，不只引用规范或VS矩阵。`AkekuriFurNative/NativeOutline/scene-shared-fog-loaded-gpu.json` 的2机位／8render回归也通过：秋栗原native描边贡献仍为2,217／4,467像素，恢复HDR／alpha差0、原LateHair调度计数不变。

原Scene已保存后再次从磁盘载入；`OpaqueOutline/scene-saved-reopen-gpu.json` 读取现存组件、材质及17行雾数据，不调用Configure、不保存，又8render通过，17,261／2,510像素贡献和精确恢复与部署前一致。磁盘scene SHA为acedc3af…c1f64bf4；最终对象／引用与材质改动以 `OpaqueOutline/saved-deployment-source-audit.json` 为准。

该独立磁盘审计已通过：882→883对象，仅新增opaque组件与原相机的一个组件指针；33,605处原PPtr检查无额外变化，无删除、无其它对象语义变化。Hair01材质只改 `_OutlineNative 0→1`；17行／68个雾float32逐位匹配原CB窗口，坐标映射与原publisher一致。

## 待办

- 为伊冯接入已解包的 root-motion、Timeline、MC1 和 FinalIK 数据，再单独验收依赖这些运行时输入的动作。
- 特效、IK / LookAt、表情、连续物理和后处理差异按角色登记。
- 莱万汀、伊冯和黎风仍需做同机位、同姿态、同曝光的原帧像素对照。伊冯和莱万汀第 2 帧已有姿态和机位证据，最终颜色附件只保留描述符。伊冯 Cloth01 和 Cloth03 还需要匹配对应抓帧的源网格。

本轮收尾：`reference-comparer.json` 的8个live/null/fake-null正反例通过；原始部署报告的假空误报保留，未事后改成通过。30个本轮临时staging文件移出Assets至TestResults；`native-material-normal-ao-clean-compile.log` 在唯一原工程D3D11／6000.3.15f1正常exit0，当前场景9c2cda13…的磁盘引用审计仍通过。没有新增工程副本。

本轮12个诊断staging文件已移出Assets至 `TestResults/NativeOpaqueOutlineHelpersArchive-20261125`，生产脚本编译通过、Character shader错误0；测试源码仅留在Tests~。


## 原始 Rim 深度序列（2026-11-25）

`EndfieldNativeRimDepth` 复用source40–49私有D32S8的复制，续写原Hair50／Cloth51–52扩壳和SphereOutside53／CharFloorEffect54，再作58的PointClamp／LOD0原始R32快照。55只写buffer UAV，56是额外深度copy，57是normalcopy；这项证明限于58的独立采样快照。**此前“58→94无再次写入”的记述不成立**：原finalDSV继续参与晚期draw，90–93描边的源状态会允许续写Depth／Stencil，详见下段定向audit。原viewport／scissor值没有导出，当前明确是完整noTAA相机网格，不冒充原捕获网格。

`ardelia_outline_final_dsv_continuation_audit.py` 的 `outline-final-dsv-continuation-source-audit.json` 已闭合55–94：40次实际执行、22次finalDSV draw，15次角色draw的IB／原VS-PS／动态材质状态一致，无未解析写状态。73–77不写DSV；78–87为Equal／Stencil Keep。88为独立GeoSphere001 Wall深度writer，实际CB仍启用约.001 camera径向offset；89必须显式重放source54 Floor几何／矩阵及Ref0／WriteMask32模板写。90–93为CullFront／Less／ZWrite1／Stencil Replace36；91／93的Mask R调width、G调Z，Repeat／LOD0共用BaseST，90／92不采Mask。不能直接克隆58作为94入场终态；原viewport／scissor数值和完整原DSV像素仍未导出。

三件扩壳的Width为.5／.6／.6、Average为1／0／0、Mask为1／1／0；共用源BaseST，Hair取Brow.R，Cloth取BaseAlpha×BaseColor.a−Cutoff。源同名`_Outline=0`、`_AlphaClip=0`不是编译门，实际EnableOutline／EnableAlphaTest及native关键词必须分别核对。Stage复用既有两份source Mesh，未建新Mesh；SourceToWorld与指定actor Punctual引用逐float一致。DepthOnly actor N/T的原FLT_MIN下限已补；投影XY normalize原来没有floor，保持原式。

`depth-only-outline-geometry-production-gpu.json`：102原VS夹具／408draw／1632scalar，最大7.46e−9。`outline-vertex-normalize-production-gpu.json`：54draw／216scalar，最大5.97e−8；zero精确0、tiny用相对／ULP阈值，不能以固定epsilon掩盖归零。`StageDepth/stage-production-kernel-gpu.json`：513原位置＋2个state0负控，共515draw／1545次原生float回读；relative、projection、实际StageVertex三个截点误差均0。捕获jitter单独冻结，预览noTAA的期望取独立pre-jitter bins。Capture别名的Windows link按实际读取字节核长度／SHA，避免拿link-entry长度误判原文件。

`StageDepth/scene-gpu.json` 的9次真实渲染通过：3Hull＋2Stage实际执行，2,359,296字节的PreGB DSV PointCopy与独立selectedDepth MRT逐字节相同；旧五份normal／depth产品完整不变。Hull改变14,768个深度像素、Stage改变333,854个，替换预览Rim深度后实际opaque Outline改变505个HDR像素（最大.7911377）。所有重复、producer禁用与明确禁用caller对照、错误source-map拒绝及完整恢复的HDR／alpha差0。

原Scene保存并重开后，`StageDepth/scene-saved-reopen-gpu.json` 再7render通过：不Configure、不保存，读取现存sourceFrame／hulls／stage／矩阵；同样逐byte深度copy、相同14,768／333,854深度变化及全部精确恢复。`saved-deployment-source-audit.json` 独立通过883→884对象，仅新增组件及原相机末尾指针，旧对象／PPtr无额外变化。快照内377材质、161 Mesh、18模型源及556个meta共1112文件集合与字节全部不变；不将此范围扩成纹理／Library／全资产断言。16个sourceMap和32个Stage矩阵float32逐位核原合同，保存scene SHA为aad3ba57…fea3f77f。

有source-depth组件时，opaque caller必须取得同graph、camera／frame／subject、normal资源身份、VP／origin匹配的完成产品；producer禁用、未完成或map错误均退出，不能改用URP深度。Forward Hair／Role74已分别接入所选source深度产品。当前显式 `EndfieldNativeOutlineEntry` 另从58切点D32S8复制，依序生产88 Wall＋89 Floor＋90–93 actor的94入场DSV，并取消这条源路径的旧URP深度桥；58的R32采样快照不变。source蒙皮／相机、noTAA网格、动态actor registry和最终原帧仍开放。

`OpaqueOutlinePrefix/Wall88/wall-production-kernel-gpu.json` 通过1,033个point的生产顶点切点：relative与pre-jitter clip误差0，radial offset最大2.328e−10。参考为实际CB上的CPU原VS指令，pre-jitter直接取168–171；不是原GPU oracle，也不验证Depth／Stencil状态或原栅格覆盖。

`ArdeliaFurSource/OutlineEntry/scene-gpu.json` 在原加载场景19render通过，六个生产DSV-only draw＋Native94正常执行；source58→entry改变285,376个深度像素，旧adapter→源entry改变4,983个HDR像素、最大.532959，alpha差0。90／93省略对照分别改变315／651个HDR像素；近景94贡献18,892像素、最大.7180481。重复、错误slot／Mask、缺Role与禁用entry拒绝、完整恢复均精确；共享PreGB五份／Rim三份产品不变。Floor89零深度差不许可省略其模板续写。首次报告为临时配置，后续保存重开另见下段；不能把该场景结果写成原Stencil像素或完整源帧验收。

`ArdeliaFurSource/OutlineEntry/State/state-gpu.json` 的12case另已通过，直接绘制生产Wall／Floor／Actor三Pass至D32S8，以八次硬件Stencil Equal位测试观察完整模板字节52／20／36，并精确读深度。Floor的LEqual在equal深度将52清bit32为20；Actor的strict Less在equal深度保52，近处写36。Cull／拒绝门／ColorMask0及透明／AlphaClip输入无clip均通过。夹具已修正ClearRenderTarget逻辑深度转换、ShaderLab探针float属性和直出RT绕序，未改生产。该报告限当前受控D3D11状态；原viewport／scissor、原DSV像素与完整源帧仍未验收。

新entry持久化已独立闭合：`OutlineEntry/Deployment/scene-deployment.json` 与 `saved-reopen-audit.json` 通过，原885→886只新增组件及camera pointer；885旧文档除该pointer字节不变，33,638处PPtr核对通过。保存前原10,769内存对象／106,093处PPtr保持相同；5,898份scope资产字节全同。该scope仅Assets内既有mat／meta／prefab／unity／controller／overrideController、模型源及非Texture2D serialized asset，排除Texture2D payload asset、animation clips、脚本／shader和Library，不写成所有工程文件均不变。首次SaveScene flush三份旧diagnostic材质cache／defaults，被严格门拦截，记录在 `scene-deployment-first-save-rejected.json`；冻结证据逐SHA恢复三mat及原scene后重开重试通过，未保留意外参数。保存scene SHA为 `050e73da97fc5acc710fa7e77da9a2cc671235f4de4de58cc698e2815f160be4`。

只读typed重开后，`OutlineEntry/scene-saved-reopen-gpu.json` 的RunSavedLoaded不Configure／不Save再19render通过，贡献与恢复保持前述结果、共享产品不变。健康帧紧接disable且preview flag为true仍拒绝；wrong-slot预期error读回单次清队列。`saved-fullbody-source-entry.png`、`saved-fullbody-previous-preview-adapter.png`、`saved-closeup-source-entry.png`、`saved-closeup-native94-off.png` 四图在OutlineEntry目录。保存重开通过不提升当前camera／Unity skin／noTAA、原viewport未知与完整源帧partial边界。

本阶段6个shader staging文件已归档至 `TestResults/NativeRimDepthHelpersArchive-20261125`，真实源码保留Tests~；刷新后生产脚本正常编译，Character shader错误0。秋栗 `AkekuriFurNative/NativeOutline/scene-shared-fog-loaded-gpu.json` 的2机位8render仍通过，贡献2,217／4,467、合计6,684像素，HDR／alpha恢复精确，scene SHA保持2da0e8af…2d306b5e；艾尔黛拉新entry另已通过上段独立保存重开报告。

2026-11-25源Role74：`ArdeliaFurSource/RoleReceiver/kernel-original14-gpu.json` 的37项原核／元数据／模板结果和14项API负控通过。实际 `scene-gpu.json` 16render、保存重开 `scene-saved-reopen-gpu.json` 15render通过；owner258覆盖253,090像素，Role G非白65,953像素。原mapped normal／最终58深度分别有独立可见贡献，旧HairT／Spot／geometry路径逐字节或SHA不变；缺Role时Outline绘制及后续深度发布都被拒绝，与明确禁用HDR／alpha差0。独立保存审计884→885，只新增组件与十个owner字段，1112个材质／网格／模型／meta文件不变，scene SHA2da0e8af…2d306b5e。当前skin／view／atlas等适配边界与[技术档案](../../ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md)一致，不是原帧精度验收。

Rim tint精度：`ArdeliaFurSource/RimTint` 的234原token GPU job、234 Runtime核心draw与479真正Forward切点draw逐float32 bits相同；无CPU期望替代。另216明确分步负控产生138行差异，原生金属越界值与端点不同，证明无clamp资格。原场景两视角各16render的当前最终ARGBHalf差0，重复／无NPR3／恢复差0；不宣称肉眼变化或非零AutoRim贡献。干净保存与同步重导入后再次16render通过，377材质仅Hair01/Fur02的 `_NativeRimTintSource` flag0→1，其他字段／377meta及scene字节不变。详见[表面档案](../../ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md)及 `saved-material-source-audit.json`；原GPU是修改wrapper的MAD切片，不是完整原PS。

## 洛茜服装 RS 模式（2026-11-25）

`RossiSpecRamp/NativeOracle/result-audit.json` 的64输入／192原token GPU job完成；128次Runtime Query／environment F0与原RGBA32F逐bits全同。`actual-forward-gpu.json` 的140draw通过，128个direct／environment切点逐bits一致，另4空间色带／4末端Clamp区域／4禁用RS控制通过，最大颜色误差0；末端区域检查不宣称原UV恰好等于1。通过Metal1／Reflectivity0与raw颜色注入，显式隔离另一个F0前缀的舍入。原GPU wrapper／signature／MOV已修改，不是完整原PS原样运行。`importer-checks.json` 的4个真实ApplyMaterial案例覆盖源mode1、关闭关键词、Hair隔离与连续mode1.3；加载RS的262144字节SHA匹配原payload。

`scene-inputs-gpu.json` 与磁盘重开后的 `scene-inputs-saved-reopen-gpu.json` 各32render只验输入传递：实际查询UV变化4,450像素，黑白RS的F0响应5,130像素，重复／禁用与完整恢复差0。**这两个机位的原图F0和beauty模式变化仍为0，不是外观验收通过。** 初始非零外观门失败保留在 `scene-gpu.json`／`scene-beauty-initially-no-contribution.json`；平均法线机位的 `view-probe.json` 也未获得非零模式颜色，不据此推广为原相机或原光照已对齐。单独scalar／UV probe确认实际参数和查询有变化，故不能归因于代码未读模式。当前Rossi的NativeIllumination仍0，原生IBL仅在受控Forward切点验证，后续继续源相机／法线／原图采样区域与照明链联合检查。

仅将源mode1与单位RS权重保存到现有Cloth03资产；`material-deployment-audit.json` 严格确认377材质仅这件的mode缺省→1、weight.35→1，其余目标字节、376材质、3场景与5206meta不变，主场景SHA仍2da0e8af…2d306b5e。未保存场景或全材质重序列化。保存重开后输入检查复现同样计数，秋栗2机位8render与艾尔黛拉2机位16render回归通过。T05补充查询／F0用途，并登记该Linear RGBA32源对象；29槽／27同帧输入／178资源静态检查通过。完整角色表现与毛壳总目标继续保持partial。

本轮唯一诊断shader及meta已从Assets移至 `RossiSpecRamp/DiagnosticShaderArchive`，源文件留Tests~。`material-deployment-final-clean-audit.json` 以显式 `--allow-archived-probe` 仅接受该具名meta移位，并验证归档shader／meta原SHA；其余5205个meta、377材质的非授权内容及3场景仍逐byte一致。复跑核心检查需先将归档的shader及meta按原名暂存回Assets/Editor；C# helper通过Pipeline从Tests~执行，不长期留在Assets。

## 莱万汀最终材质调色（SURF-022，2026-11-25）

`LaevatainVfxColorAdjustment/source-audit.json` 以三捕获实际Cloth03 draw97／88／98的10,698个indices、原VS／PS pair及真实CB6窗口确认 `_EnableVFXColorAdjustment=1`。原PS `168c2bd7f2a0ccdb` 对应native675／ref117；row3／4／8／9提供BSC、width／intensity、blend及线性rim色。此尾核消费全部punctual之后、exposure之前的完整RGB与signed NoV，独立于Overlay blend／alpha分支；捕获BlendAlpha0不关闭rim。尾核不新增纹理slot，原有表面贴图与注册表不变。source审计内的production hashes保留修复前缺口快照，当前实现由生产报告另行锁定；源窗口与详细顺序见[表面档案](../../ZMD_URP/Documentation~/TechnicalAudit/01-SurfaceMaterials.md)。

`NativeOracle/result-audit.json` 的44job与 `production-gpu.json` 的44次实际生产函数绘制，在同一D3D11 adapter上RGB逐float32 bits完全相同，生产alpha1独立逐位相同。原2254–2276的23条指令共756字节SHEX连续保留（含gate／endif及20条内核），无CPU颜色期望；wrapper／签名／MOV输入输出已改。case覆盖enable .5前后、BlendAlpha0／1、BSC、signed NoV、width阈值及0／1、intensity与源线性色。比较保留全部raw bits且未过滤非有限值；本批包括width0的实际RGB均finite，不据此声称不同NaN／Inf类型已被测试。

`importer-checks.json` 另通过真实Laevatain专用 `ApplyMaterial` 的4个不保存clone控制。限定源RimColor从不可变作者值执行一次 `Color.linear`，传到目标HDR后对三捕获CB的实际最大误差0；同源重入不二次转换、disabled开关、非匹配第二材质不转换均通过。原内存材质与scope磁盘字节不变；generic Importer本轮未新增Laevatain转换。此报告仅验Importer传递，无GPU绘制，不升级为保存材质或Forward验收。

`scene-gpu.json` 在实际Laevatain Cloth03 Forward的两个当前机位共14render通过。临时源参数下，BlendAlpha0的rim对照分别改变26,583／32,961个HDR像素，最大RGB差.4124756／.395751953；所有alpha差0，repeat、enable0忽略非零rim的控制及完整恢复均差0。原scene／material磁盘SHA相同；`transient-source-view0/1.png` 与 `transient-rim-off-view0/1.png` 已独立查看。

`material-deployment.json` 已通过：在原Cloth03文本定点插入五项scalar及一行线性RimColor，再同步ImportAsset，不调用SaveAssets／SaveScene。377材质／3场景／5206meta严格diff仅这一个材质改变；删除六行即逐byte恢复原文，原enable／blend及其它字段不变。材质8055→8328字节，SHA be39f09f…fd1ec→ `e1785b5cedf27decf7d685b919dfd9f826d1fc7dfb0ce819af423254463703b4`，其它scope文件集合与字节全同。

`scene-saved-reopen-gpu.json` 的savedMaterial=true，磁盘重开后不注入基线，逐位读取六项scalar及颜色RGBA，再14render得到相同26,583／32,961个HDR像素贡献与最大差；alpha、repeat、disabled及完整恢复仍差0。材质SHA e1785b5c…63703b4与scene SHA `050e73da97fc5acc710fa7e77da9a2cc671235f4de4de58cc698e2815f160be4` 前后不变。保存部署与只读重开已通过；selected-source函数与当前Forward贡献不提升原蒙皮／相机／上游光照、完整原PS或同帧图像资格，SURF-022及整体仍为partial。

## 发光颜色属性传递（SURF-003，2026-11-25）

`EmissionColorTransport/source-audit.json`（SHA68443415…c39f816）锁12个实际draw：秋栗3、佩丽卡3、黎风6，PS `c459aece0e923e44` 精确对应native667／ref114及已启用 `_EMISSION`。源普通Color与真实CB6证明两件非白颜色需要独立的作者值到线性uniform转换：秋栗Cloth01 `(1,.9254902,0)` → `(1,.838799119,0)`、亮度2；佩丽卡Cloth02 `(1,.86019504,.40566033)` → `(1,.710930109,.136869937)`、亮度8。黎风白色仅为identity控制，不推广其它颜色。T14发光图的sRGB、payload及原SampleBias合同与该颜色uniform转换分开，未新增slot或重写源图。

`importer-checks.json` 的8个真实generic ApplyMaterial clone通过；限定两件精确源身份执行一次 `Color.linear`，同源重入不二次转换、disabled及另一真实材质身份均受控。`gpu-probe.json` 的8次相同HDR属性、直接include `EndfieldInput.hlsl` 的uniform绘制，RGBA逐float32 bits等于物理源CB；不是原PS或纹理采样oracle。最初门控误用 `FileInfo.Length` 读取EFMI alias元数据，已改为真实 `ReadAllBytes` 长度及SHA，源bytes未变。

临时 `scene-gpu.json` 与保存后不注入基线的 `scene-saved-reopen-gpu.json` 各28render通过。实际秋栗两机位改变12／6个HDR像素、最大.0078125／.0023651123；佩丽卡改变221／36像素、最大.288085938／.116210938。repeat、emission0颜色负控及完整恢复的RGB／alpha差全部0，使用现有原图与原renderer。`material-deployment.json` 通过两行定点文本修改（两件原mat各一行），无SaveAssets／SaveScene；5586文件范围内377mat／3unity／5206meta严格diff仅两目标改变，其它集合与字节全同。保存材质SHA分别为秋栗 `7ba7faa31f5e616f8950e3ab71447622d45d7fc007f6f4f88b9bbd04f0efe524`、佩丽卡 `d855ba80b3d22a440f427803288403f6c3e080e2c4632942893dcf90b19e9304`；只读重开前后材质及scene SHA050e73da…160be4不变。证据只限定源颜色传递、持久化与当前Forward贡献，完整材质、原相机／变形／照明和同帧图像仍partial。
