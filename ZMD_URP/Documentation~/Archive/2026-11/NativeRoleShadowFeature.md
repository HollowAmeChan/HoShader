# 可选原生角色阴影 Renderer Feature

2026-11-15：`HoShader.ZMDURP.Universal` 现提供 `EndfieldNativeRoleShadowRendererFeature`、显式 `EndfieldNativeRoleShadowSubmission` 和当前 RenderGraph 内的 `EndfieldNativeRoleShadowProduct`。生产程序集中的实际相机请求和独立 raw 审计已经通过；基础材质仍不依赖安装此 Feature。原生 resolve 数学、真实 caster 链和精度修复见 [NativeRoleShadowResolve.md](NativeRoleShadowResolve.md)。

## 职责与输入

该 Feature 只把调用方已生成的真实资源调度到生产 `EndfieldNativeRoleShadowResolve`，不生成角色 atlas、重打包动画 palette、改变 cast 开关、应用 CMM 或发布全局纹理。当前实现严格限定已验证的 D3D11 reversed-Z、2560×1600、完整 viewport、非 XR/非 MSAA 的 Base camera；尺寸不符会拒绝，而非拉伸或沿用旧帧结果。

| 调用方资源 | 格式与尺寸 | 图内访问 |
| --- | --- | --- |
| 当前全分辨率 depth copy | 2560×1600 `R32_SFloat`，PointClamp、aniso0、mipBias0 | Read |
| 当前角色 atlas 的已验证采样资源 | 4096×2048 `R16_UNorm`，单 mip，显式 TrilinearClamp、aniso0、mipBias0 | Read |
| 原 receiver owner | 2560×1600 `A2B10G10R10_UNormPack32`，原 packed words | Read |
| 原 oct normal | 同尺寸同 packed 格式，保留原编码 | Read |
| 已填充 receiver depth/stencil | 2560×1600 `D32_SFloat_S8_UInt` | Read；生产 pass 保持其内容 |
| 调用方拥有的 mask output | 2560×1600 `R8G8_UNorm` | Write |

六个 GPU 对象必须互不别名。原 b0/b1/b3 字节窗口按此顺序传入构造函数，保持 raw bits。常量在 submission 内固定；当前角色矩阵、相机或光状态变化时，调用方必须创建匹配的新 submission，不能只更新部分纹理而沿用不匹配的旧常量。

## 一次性相机调度

1. 由调用方完成当前角色、当前光的 atlas，以及同相机 depth/owner/normal/stencil 生产，并保证执行顺序。
2. 构造 `EndfieldNativeRoleShadowSubmission(camera, shader, originalConstants, depthCopy, roleAtlas, owner, normals, receiverDepthStencil, output)`，然后 `Arm()`。
3. Feature 只在该相机的 `BeforeRenderingOpaques` 阶段取走此次提交，导入六个资源并登记一个 pass。原生输出保持 R=1，G 为 raw role visibility；分类为 `Ref4 / ReadMask7 / Equal`。
4. 下游通过当前 `frameData` 的 `EndfieldNativeRoleShadowProduct.ShadowMask` 读取，并在 RenderGraph builder 上显式声明 `AccessFlags.Read`。product 的 camera ID 与 submission serial 仅标识本次图内资源；它不是跨相机或跨帧缓存。
5. 未 Arm 的相机和其它相机不会复用旧 product。重复 Arm 拒绝，同时保留原待消费提交。

Feature 不自动调用材质全局绑定。真正的 opaque/HairT 消费、透明顺序、CMM gate 和最终画面仍需要各自接入；HairT 不消费这个 opaque raw-G product，不能直接共用。

## 资源生命周期

调用方必须把所有输入、输出及 submission 保留到图执行和全部 GPU 读者结束。`CommandsRecorded` 和 `IsRenderGraphPending == false` 都不是 GPU fence，也不代表可以立即释放资源。

从第一次 `ImportTexture` 尝试之前便保持 graph ownership；即使导入过程中异常且尚未成功登记 pass，也不能释放可能已被 registry 持有的 wrapper。此后异常会保留资源并向外抛出。若 owning renderer 丢弃了图，调用方只能在确认图已完全展开退出、相关 GPU 引用均已退休后，显式调用 `AcknowledgeDiscardedGraph()` 再释放。该方法本身不取消图、不等待 GPU；被丢弃的 submission 不能重新 Arm。

六项反射协议检查覆盖完成后误确认、Declared/Rejected 两种 pending 状态下的释放拒绝、owner 确认及禁止重新 Arm。它们是状态协议模拟，**不宣称已在引擎故障图上实际演练 GPU 恢复**。

## 实际验证及边界

生产包程序集重编译后的 V5 验证采用真实固定抓帧姿态：八个角色 receiver draws、九个原 caster、原 CB/IA/纹理、实际 D16 atlas 以及独立 R16 采样桥。all-original-casters 和 visor-excluded 各执行三次真实相机请求：其它相机、已 Arm owner、未 Arm owner。每组只登记一个生产 pass，导入六个资源，下游显式读取一次。

两组 direct RG8、Feature mask 和声明读取的下游各8,192,000字节全等于未修改原 PS 的真实 RG8 输出；direct RG32F 全 bits 相同。atlas、receiver D32S8 以及五个输入的前后 raw 均保持不变，无 shader 编译诊断。生产文件与已验证 Research 候选逐字节相同，SHA256 为 `F4A640E65A0EC4DEA787CC5FE8C735B47A5CDCDA60053F298068BEE249FE9C70`。

这仍是受控 tile/rasterizer/sampler 下的固定姿态程序与调度验收，未获得原 live atlas 像素或 rasterizer 创建描述。Animator、完整舞台、选择性面罩投射/接收、HairT/overlay、动态分辨率和最终游戏画面未因此验收。旧 cast 关闭预览场景保留，不全局恢复面罩阴影。

| 本机证据，相对 `Tests~/ZMD_URP` | SHA256 |
| --- | --- |
| `UnityProject/TestResults/UnityRoleCasterFeature-20261115-132153-954-v4/actual-role-caster-feature-v4.json` | `4BAB8280C200A8134764CE0385EFB48A796951F86A9D9BCEAD5AB7398B33D3E0` |
| `Research/UnityRoleCasterFeatureV4_20261115/IndependentActualAudit-v4-root-v1/independent-actual-audit-v1.json` | `D9632EF8E0530487564D735D964C933905019C06AF20934BC07C82F30569A0B4` |
| `UnityProject/TestResults/UnityRoleCasterProductionFeature-20261115-132714-586-v5/actual-role-caster-feature-v5.json` | `D651E2631426B817ADDB0B86DE28F61F5929DEDFD2D5FC420FADFD885475A065` |
| `Research/UnityRoleCasterProductionFeatureV5_20261115/IndependentActualAudit-v5-root-v1/independent-actual-audit-v1.json` | `928E3879EF7372A66A42AC1DA003B5426FAE73B05ECC6EB8C490B5DA685838FA` |

V4 同名 Research 源及其 meta 在提升前原样归档到隔离的 `Research/UnityRoleCasterProductionFeatureV5_20261115/ArchivedResearchInstall-v1`，避免与生产类重复编译；移动、安装及 hash 记录在同目录 `promotion-receipt-v1.json`。旧原始输出、失败证据和配置不覆写。原资产、checker、runner、manifest 与 raw 不随 UPM 分发。
