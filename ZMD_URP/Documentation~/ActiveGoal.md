# 当前实施目标

更新于 2026-11-15，按用户最新指令继续实施。

只交付一套正式 UPM 材质及其依赖的 URP Feature。原始程序回放仅作为测试参考，不扩张第二套预览。测试工程、游戏资源和结果保留在 `Tests~`，全程使用 CLI/API。

1. 以已重新渲染的正式材质场景为基线，保留白衣、黄肩与头发的表现；不通过额外曝光补偿掩盖输入问题。
2. 在同一场景接入原舞台 Floor / Wall / GridFar、真实相机深度和 Rim visibility producer。地板使用独立动态投影 Feature，复杂角色自阴影继续明确关闭。
3. 接入可运行的 AO、景深和原始 LUT 显示转换，保存后重开验证，再验证真实动画与 Player。
4. 渲染完成后接入 MC1。未解决的原生投影、AO、景深差异须明确记录，不能以近似方案宣告原游戏逐像素还原。

当前基线：`Tests~/ZMD_URP/UnityProject/TestResults/FormalBaseline-20261115-2205/`，实际 D3D11 渲染已通过，正式场景文件保持不变。后续交付以此场景迭代，不采用更暗的原程序研究预览作为当前成品。

## 本轮已完成与下一步

- 正式工程固定 `Tests~/ZMD_URP/UnityProject`，Unity **6000.3.15f1**。不要把其上一级测试源码目录作为 Unity 工程打开。
- `FormalIntegrated-20261115-v9/formal-preview.json`：同一场景保存重开、11张实际 D3D11 输出通过；13份角色材质文件 SHA 未变。补齐不透明 DepthOnly，修正 Hair Rim 片元线性深度，并在透明混合后补透明衣摆的景深深度。
- 同一正式链已接原 Floor / Wall / GridFar、32 slice 无遮挡 punctual producer、当前相机 depth、地板专用9 draw角色投影、URP AO / Gaussian DoF 与原 LUT 显示消费者。后处理输入已做开关图对照；透明深度 Feature 在无 DoF 时不改变 RGB，V8/V9 PNG 字节相同。
- `PlayerValidation-20261115-v9/player-validation.json`：6000.3.15f1 / D3D11 / RTX4060，原 overview 动作自然播放4.200246秒、9可见蒙皮 renderer、312骨、51069顶点；运行期0错误、0错误色、0不支持材质、0非有限顶点。12张自然播放图全部不同；地板投影 A/B 实际改变9940像素。
- MC1 头发翻折已定位为原 baked rest/constraint 坐标与导出 FBX 相差 Y180，现已对独立派生资产做完整空间适配；原15份数据、输入清单、拓扑、选择与物理参数保持不变。外套原空槽38经严格本地 SDK 兼容后启用，保留70槽与44个实际粒子。`MC1Activation-20261115-v2-five-groups` 五组真实求解/骨回写通过；`PlayerValidation-20261115-v10-mc1-fixed` 五组自然初始化、约4.215秒播放、12张不同动画图通过。此前V9仅证明初始化，未排除头发错误姿态，现已由图像及同帧Pre/Post诊断补足。详见 [Mc1PhysicsFix.md](Mc1PhysicsFix.md)。
- Player 构建成功，0 errors / 5 warnings：资源对象名与文件名不一致2条、MC1旧API1条、HLSL潜在未初始化2条。运行期无错误不表示这些构建警告已消除。

剩余工作集中在：MC1 与原游戏同动作的摆幅/碰撞对照、角色选择性自阴影（用户已允许暂缓）、准确原环境 LUT / Bloom / 最终同机位画面对照。AO、景深、floor-only shadow 与透明衣摆深度均为明确的 URP 适配；MC1 为保留原参数的本机运行时加坐标/SDK兼容，不以本轮出图或数值测试宣称原游戏完整等价。
