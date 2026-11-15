# 历史能力集成目标与基线（2026-11-16）

本页保留查看器拆包前的 AO / DoF / Overlay / 角色阴影能力阶段记录。
现行目标见 [ActiveGoal](ActiveGoal.md)，工作分支为 `main`。同一个原工程随后已完整
移动到 `D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject`；以下
`Tests~/ZMD_URP/UnityProject` 路径为当时执行身份，不应据此创建或打开第二个工程。
历史 Player 结果也不替代当前查看器本轮的最终验收。

只交付一套正式 UPM 材质及其依赖的 URP Feature。原始程序回放仅作为测试参考，不扩张第二套预览。测试工程、游戏资源和结果保留在 `Tests~`，全程使用 CLI/API。

1. **当前第一优先：脚边AO与景深。** 复用已恢复原VisibilitySH/receiver、DoF图和Feature，补真实当前角色/舞台/相机输入及正式消费者。脚边遮蔽必须真实贡献，景深须保护角色与透明衣摆；原生链尚缺的输入须明确，不能只调现有SSAO/Gaussian参数后称完整。
2. **当前第一优先：眼影/影卡Overlay完整合成。** 补原灰度alpha、PreDepth、身份/深度拒绝及绘制顺序；使用原角色helper几何和纹理，并验证转头/动画。保持同一套Character体系，不以基础色fallback或任意multiply替代。
3. **当前第一优先：角色阴影与Rim遮挡。** 接真实动态caster、选择性receiver和逐灯/头发遮挡，替代当前无遮挡visibility；复用已有原生消费者。面罩阴影按原CMM/身份/捕获证据处理，不凭观感禁用全部投射。
4. **后置：LUT/Bloom、物理精调、动态表情。** 按用户最新指令保留当前可用状态，不占用本轮主线。保持白衣/黄肩/头发原材质与已修复MC1，不以额外曝光或改材质色掩盖新增Feature问题。
5. 三路能力均在**当时原工程 `Tests~/ZMD_URP/UnityProject`** 的同一正式场景验收，不创建额外工程副本。用户已关闭手动编辑器，根代理串行执行Unity6000.3.15f1；每次启动前核对原工程占用。要求真实角色开关A/B、足部/头部/背景局部、连续动画、保存重开及Player；源码/受控数值通过不代替可见贡献，测试、资产及中间输出仍放`Tests~`。

该阶段基线（当时路径）：`Tests~/ZMD_URP/UnityProject/TestResults/FormalBaseline-20261115-2205/`，实际 D3D11 渲染已通过；该阶段只在原工程的同一场景增补能力并保存。后续交付以此场景迭代，不采用更暗的原程序研究预览作为当前成品。

## 历史基线与已保留修复

- 该阶段工程位于 `Tests~/ZMD_URP/UnityProject`，同一原工程现已移到 `Tests~/ZMD_viewer/UnityProject`，Unity **6000.3.15f1**。不要打开旧目录或其上一级测试源码目录。
- `FormalIntegrated-20261115-v9/formal-preview.json`：同一场景保存重开、11张实际 D3D11 输出通过；13份角色材质文件 SHA 未变。补齐不透明 DepthOnly，修正 Hair Rim 片元线性深度，并在透明混合后补透明衣摆的景深深度。
- 同一正式链已接原 Floor / Wall / GridFar、32 slice 无遮挡 punctual producer、当前相机 depth、地板专用9 draw角色投影、URP AO / Gaussian DoF 与原 LUT 显示消费者。后处理输入已做开关图对照；透明深度 Feature 在无 DoF 时不改变 RGB，V8/V9 PNG 字节相同。
- `PlayerValidation-20261115-v9/player-validation.json`：6000.3.15f1 / D3D11 / RTX4060，原 overview 动作自然播放4.200246秒、9可见蒙皮 renderer、312骨、51069顶点；运行期0错误、0错误色、0不支持材质、0非有限顶点。12张自然播放图全部不同；地板投影 A/B 实际改变9940像素。
- MC1 头发翻折已定位为原 baked rest/constraint 坐标与导出 FBX 相差 Y180，现已对独立派生资产做完整空间适配；原15份数据、输入清单、拓扑、选择与物理参数保持不变。外套原空槽38经严格本地 SDK 兼容后启用，保留70槽与44个实际粒子。`MC1Activation-20261115-v2-five-groups` 五组真实求解/骨回写通过；`PlayerValidation-20261115-v10-mc1-fixed` 五组自然初始化、约4.215秒播放、12张不同动画图通过。此前V9仅证明初始化，未排除头发错误姿态，现已由图像及同帧Pre/Post诊断补足。详见 [Mc1PhysicsFix.md](Mc1PhysicsFix.md)。
- Player 构建成功，0 errors / 5 warnings：资源对象名与文件名不一致2条、MC1旧API1条、HLSL潜在未初始化2条。运行期无错误不表示这些构建警告已消除。

用户最新优先级已覆盖此前“角色自阴影暂缓”安排：现在推进AO/景深、Overlay、角色阴影/Rim三项缺失能力，LUT/Bloom与物理精调后置。当前已有SSAO/Gaussian/floor-only shadow为明确URP适配；后续原生链与动态桥须各自记录实际来源和验收范围，不以本轮出图或数值测试宣称原游戏完整等价。

## 2026-11-16 能力补齐进展

- `FormalCapabilities-20261116-v8`：原工程、Unity6000.3.15f1、D3D11 RenderGraph，三路新能力实际出图，保存重开逐像素相同，十份主角色材质SHA未变，runtimeErrors为空。
- 十胶囊脚边AO、原107–117十一阶段DoF；旧SSAO/Gaussian已禁用。已亲看脚边软接触、背景模糊及清晰角色/透明衣摆对照。
- Overlay恢复第二眼影槽，3draw/PreDepth1/iris1；隐藏面罩后眼部A/B1397像素，真实不透明前景挡住时A/B零差。
- 当前role atlas9caster、原两spot atlas共16caster、HairT独立1draw；修正Clear反向和capture absolute anchor。角色阴影头像AB28701像素，Rim遮挡AB1575像素，方向正确；硬件比较sampler的空区probe精确[0,1]。
- 资源退休按真实GPU完成回调；重开后AO/DoF各1state、0失败退休；退出不再出现旧34项Persistent allocation警告。异常重建先构造成功再替换，避免退休后缓存复用。
- `PlayerValidation-20261116-v11-capabilities/player-validation.json`：新Player实际PASS；6000.3.15f1/D3D11，原动作自然播放4.212225秒、221个观测动画帧、12张全部不同PNG；0运行错误。十胶囊/十一DoF阶段/Overlay3draw/role9与spot16draw均为当前camera和当前frame。五项关闭图分别改变40031/569113/126/16133/768像素，MC1五组自然初始化与坐标适配回归通过；已亲看Player主图及动作图序列。
- 本轮新Player构建Succeeded、0 errors/4 warnings；其中2条既有URP对象名/文件名不一致、2条既有HLSL潜在未初始化。运行另有既有temporary render texture的SetGlobalTexture警告，未视作已消除。
- 本轮三项能力的单链集成与本地实际验收完成。原游戏整帧/历史运动等价仍另列，不把当前显式适配写成彻底像素还原；LUT/Bloom、物理精调及动态灯投影通用化不在本轮完成声明内。

## 2026-11-16 普通启动遗漏修复

此前命令行验收强制D3D11，但未将图形API持久化，用户通过Hub普通启动实际进入D3D12，新增链被guard拒绝。这是交付配置遗漏，先前Editor/Player专项通过不能覆盖普通启动。

- 原工程ProjectSettings现明确WindowsStandaloneSupport仅D3D11、Automatic=0；`EndfieldPreviewGraphicsSetup`负责原工程启动/构建的一致配置和诊断。当前已重开原工程的真实Game窗口，未传任何API覆盖参数。
- `EditorStartup/ordinary-game-camera.json`：普通交互Editor在3840×2160实际Game相机执行，AO/DoF/Overlay/Shadow四类当前帧检查全部true，10胶囊/11阶段/3Overlay/9role/16spot。
- `OrdinaryStartup-20261116-v9`：不传force参数，读取用户已保存场景，不重跑场景安装或保存；保存文件hash未变。全部能力A/B/重开通过；原1280×896画面与v8逐像素一致。
- 修复奇数Game View尺寸的AO：1279×899使用640×450真实SH viewport，full depth/receiver坐标不变；AO关闭图实际改变89252像素。稳定拒绝原因不再每帧刷warning。
- `PlayerValidation-20261116-v12-ordinary-api`：新构建与Player验证均不传force参数；默认D3D11、自然原动作4.200924秒、全链/五组MC1通过、runtimeErrors为空。
- 这组Feature使用正式Game相机的角色专用合同；Scene View与Inspector的小相机预览不等同于Game最终效果。已提供`HoShader/Endfield/Open saved Game preview`入口。
