# 原地板 ShadowReceiver 与 SH 遮蔽

2026-11-15：原 061736 event105 的完整程序已在隔离 Unity 与未修改原始 DXBC 之间通过全身视角、原生 R11G11B10 HDR 目标的同输入物理 draw 对照。zero-SH / live-SH 两组颜色、D32、S8 共 **98,304,000 bytes 逐字节相同**。这是接收器在明确共同输入下的程序、物理目标与 `Record` 合同验证；不代表整个舞台 HDR、动画接触或最终游戏画面已经还原。

包内 `HoShader.ZMDURP.EndfieldNativeReceiver105Raster` 和 `Hidden/HoShader/Endfield/NativeReceiver105` 已完成生产迁移及新的实际 Unity 回归。独审确认运行类型来自 `HoShader.ZMDURP.Runtime` 程序集，shader 来自 `Packages/com.hoshader.zmd-urp`；zero/live 两组 R11、D32、S8 共 98,304,000 bytes 再次逐字节等于未修改原105，36项接收器前置资源保持不变。迁移只机械调整 namespace、类名、shader 名和 include 路径，原精确 VS/PS 内容逐字节保留；这次生产通过不扩大下文的固定姿态与共同输入资格。

## 原始格式与历史结果更正

原 `000105-o0=3315d2b5-vs=a94ba6c724889352-ps=62949e6e6656810e.dsc` 明确记载 `R11G11B10_FLOAT`、2560×1600、单 mip、单采样；原 PS 仅写 `SV_Target0`。没有证据支持 R11→RGBA16F 转换节点。

早期白色 RGBA16F destination 的原 DXBC/Unity 相同比对仍作为乘性响应和工作目标控制保留，不能称为原始格式验收。早期裁脚机位仅 2 个地板贡献像素的结果也保留；它不是下表最新全身实验的贡献计数。

## 最新已通过输入与状态

| 项目 | 已核查合同与资格 |
| --- | --- |
| 原程序 | VS `7846386A0F88303E21A4B2E751EE91DE07DD1D7A3438D076C9522DAB4DBB34EE`；PS `5AEBA88D729049446AA358D48A6B66D5A69F033F03BC433043D937B03A76697D` |
| ShadowPlane | 原 121 个顶点、600 个 UInt16 索引；position/normal Float32×3、stride24，逐 IA 字节往返相同 |
| 十个 CB | 按 VS/PS 各自实际窗口保留，字节范围为 720、320、65344、720、1696、96、16、6320、64、64 |
| HDR destination | 2560×1600 线性 `B10G11R11_UFloatPack32`，原生 4 bytes/pixel；共同给定已有颜色，接收器不清空或转换 |
| 给定 HDR 的来源 | Floor87 V4 的既有输出仅作为任意、固定的共同输入。Floor87 V4 已知不等于原87，**未获接受，也不继承前驱正确性** |
| 深度/stencil | 本次固定姿态真实角色42–49与地板54重建的全尺寸 D32S8；逐字节等于给定 HDR 的既有上下文 |
| VisibilitySH | 本次 source58/68/69 的实际 GPU 对象；另以全零 SH 作 A/B 控制；使用 Point RT 不构成采样器错误，shader 有显式 inline sampler |
| Role atlas | 已逐字节验证的原九 caster 固定姿态 R16 atlas；来自前次相同固定姿态 submission，**不是本次实时同 submission 产物** |
| 其它纹理 | 原 AB LUT；1×1 CSM/ASM、4×4 cloud 为明确中性控制，未恢复原 live 默认像素 |
| 接收状态 | Back、LEqual、ZWriteOff、`Blend Zero SrcColor`；Stencil NotEqual / Ref32 / ReadMask32 / Keep；两附件均 Load/Store |
| Native 对照映射 | FrontCCW、reversed-Z GreaterEqual、MinMagLinearMipPoint 为追溯明确的受控映射；未恢复原 live sampler/rasterizer 创建描述 |

当前实验使用真实 014649 全身相机与固定 061736 姿态；包内 `FramePacket` 的 camera/sourceFrame 在此实验中是专为接口负例构造的 fixture 标识，不能据此宣称统一帧调度已成立。

## 物理结果与边界

zero-SH 与 live-SH 每组各核对 R11 16,384,000 bytes、D32 16,384,000 bytes、S8 扩展 uint32 16,384,000 bytes，两组共 98,304,000 bytes，所有 uint32 与字节均精确相同。输入 R11 在每次 `Record` 前也完成全部 16,384,000 bytes 往返核对，无图像翻转、容差、重采样或颜色转换。

相对 zero-SH，live-SH 使 **411,900 个 Ref5 地板像素变暗**；角色 bit32、其它区域、变亮像素和非有限分量均为 0。36 项接收器前置资源共 448,305,910 bytes 保持不变。错误 camera、frame、viewport、invertCulling 和 GPU 尚未完成时更新 packet 的 5 项负例全部被拒绝。

此结果未接受：原 live sampler 描述、Floor87 前驱正确性、完整 lit character / stage / post、统一同 submission 动画产物、动画脚边接触、最终 HDR 或游戏画面一致性。原始角色皮肤、布料、头发等材质表现仍需独立验收，不能由这张地板接收器表代替。

## 包内接口与接入责任

构造函数固定精确源平面与 shader；`FramePacket` 深拷贝十个 CPU 常量窗口，并携带六张纹理、camera ID 和 source frame。`ApplyFramePacket` 先完整验证，再暂存并原子换入新的 material/buffers。`Record` 只向调用者已有的原生 R11 HDR 和当前全尺寸 D32S8 记录一次原索引 draw，明确 Load/Store，不执行 clear、blit、资源 import、全局纹理绑定、命令执行或 readback。

调用者须在 RenderGraph 声明六个只读纹理与 HDR/DS 附件读写，保证 SH、role atlas、常量、HDR 和 DS 来自相同 camera/source frame，并保持资源直到 GPU 完成。只有 graphics fence 或同步 readback 确认完成后才能调用 `AcknowledgeGpuCompletion`，随后才允许换 packet 或 `Dispose`。接口目前明确限定 D3D11 reversed-Z、2560×1600；不能以改变格式或分辨率绕过这些检查。

离线 R11 packed-word upload helper 只用于复现实验的任意初始内容，留在隔离测试目录，不属于运行时接收器或实时管线转换节点。

## 证据

相对路径均以 `Tests~/ZMD_URP` 为根；原资产、native runner 和测试工程不随 UPM 分发，历史失败与被后继结果更正的报告保留。

| 证据 | SHA256 |
| --- | --- |
| `Research/NativeReceiver105PhysicalR11V1_20261115/IndependentNativeAudit-v2/independent-original105-native-r11-audit-v2.json` | `7952189FC1006849FA9FEBB07BBCCF8E6671B649204ED2408137FD84EE163D3E` |
| `UnityProject/TestResults/NativeReceiver105R11RecordActual-20261115-153228-698-v3/actual-receiver105-r11-record-report-v3.json` | `0B37D835E0F2248BB7DB532549520E3A7FE389CBD7F46707658BBB2A6812A1A9` |
| `Research/NativeReceiver105R11RecordActualV3_20261115/IndependentActualAudit-v3/independent-actual-unity-original105-r11-record-audit-v3.json` | `19CE0055DC9B73EA92FEBE99AD8DAB83A6567CB8FA0E723E52AF9BDF3D55D001` |

生产实际回归独立保存于 `UnityProject/TestResults/Receiver105Production-20261115-160255-179-v1/actual-receiver105-production-regression-report-v1.json`，其 SHA256 为 `F750179BF3832A0D96FE26151143C0067AF90BEF7CD09B1C7E4E10BC374E085A`。独审 `Research/NativeReceiver105ProductionPromotionV1_20261115/IndependentProductionAudit-v1/independent-production-unity-original105-r11-record-audit-v1.json` 的 SHA256 为 `905A7585826A7E86DDDD0765751421862335655C047F251F0A7F2394A0A63749`。全部六项物理颜色/深度/stencil比较均为零差异；5项生命周期/相机负例仍通过。原 live sampler、Floor87前驱正确性、同submission动态场景、完整HDR链与游戏画面资格仍保持未通过。
