# 原地板 ShadowReceiver 与 SH 遮蔽

2026-11-15：原061736 event105的完整程序已在隔离 Unity 与未修改的原始DXBC之间完成同输入物理draw对照。该结果验证真实地板接收的程序与资源合同；当前仍是Research候选，尚未把整条动态预览/舞台HDR合成提升为已完成。

## 已验证输入及状态

| 项目 | 本次输入 |
| --- | --- |
| ShadowPlane | 原121个顶点、600个索引，逐IA字节往返一致 |
| 程序 | 原VS `7846386A0F88303E21A4B2E751EE91DE07DD1D7A3438D076C9522DAB4DBB34EE`、原PS `5AEBA88D729049446AA358D48A6B66D5A69F033F03BC433043D937B03A76697D` |
| 常量 | 十个原CB字节窗口，保留每stage实际绑定 |
| 深度/stencil | 同次绘制八个真实角色draw与地板54得到的全分辨率D32S8 |
| VisibilitySH | 同次source58/68/69实际GPU对象；另有全零SH作明确的A/B控制 |
| role atlas | 已逐字节验证的固定姿态原caster D16/R16数据；该资源来自另一次相同固定姿态submission，未宣称实时动画链 |
| 其它纹理 | 原AB LUT；1×1 CSM/ASM与4×4 cloud为明确中性控制，未恢复原live默认像素 |
| 接收状态 | 原Back、LEqual、ZWriteOff、`Blend Zero SrcColor`；Stencil NotEqual / Ref32 / ReadMask32 / Keep |

native执行显式选FrontCCW、reversed-Z GreaterEqual及MinMagLinearMipPoint；它们是可追溯的受控映射，不是已恢复的live rasterizer/sampler创建描述。白色RGBA16F destination只用于测量乘性响应，不能当作完成的舞台颜色。

## 物理对照结果

zero-SH与live-SH两组各比较RGBA16F 32,768,000 bytes、D32 16,384,000 bytes与S8扩展字32位16,384,000 bytes，合计131,072,000 bytes全部逐字节相同。原IA、十个CB、六张纹理GPU上传的来源和回读也独立核对。SH和深度/stencil均保持不变，非有限值为0；角色bit32区域没有被修改。

原105实际消费SH后，当前机位只有2个Ref5地板像素变暗；两组原DXBC与Unity的贡献mask和数值一致。该机位裁掉脚部，因此本次不验收“脚边AO”或最终观感，后续使用一致的全身相机输入继续。

V1原生runner在创建blend state时失败，未执行正式draw：错误地把SourceColor填入alpha blend因子。V2保留RGB Zero/SourceColor，alpha显式使用Zero/SourceAlpha，并初始化全部八个RT描述。实际D3D11在IndependentBlend=false时会把全部描述规范化为RT0；旧独审对此元数据误判的失败也保留，V3独审按有效RT0及规范化语义核查，没有放宽任何raw比较或修改shader公式。

## 证据与后续

相对路径均以`Tests~/ZMD_URP`为根，原资产与runner不随UPM分发。

| 证据 | SHA256 |
| --- | --- |
| `UnityProject/TestResults/NativeReceiver105Scene-20261115-132340-886-v1/actual-receiver105-scene-report-v1.json` | `DB8A3C127B7016E581847569FD4F2AAD5A0C9B19E364BBEAF3347DF0A74CD59E` |
| `Research/NativeReceiver105PhysicalOracleV1_20261115/IndependentActualContribution-v1/independent-source105-actual-contribution-audit-v1.json` | `889739CC302DB866B1E4EFDC2C04C3ED6FCB14EECEDD75E1F4DDCEDF558E80E8` |
| `Research/NativeReceiver105PhysicalOracleV1_20261115/IndependentWholeDrawAudit-v3/independent-original105-whole-physical-audit-v3.json` | `77A84017CA03C82596099F8A66E17FCED2E91FA6F58F2791B7A7C5DFA74E0A62` |

继续工作：全身相机下重新生成同一视图的depth/normal/stencil/SH，确认脚与地板接触，再接舞台实际HDR；完成实时palette、capsule更新和Feature图内消费者。不能用屏幕暗斑、通用SSAO或旧帧SH替代这条链。
