# 正确捕获 basis 的角色界面组合

2026-11-15。此阶段只通过 CLI、隐藏 Unity 和离线 raw 审计完成；没有操作桌面、游戏或抓取新帧。

## 新场景与适用范围

隔离工程中新建：

`Assets/EndfieldStudies/NativeFloorBasis061736-20261115-094307-951/OriginalWallFloorBasisComposite061736.unity`

scene SHA256：`3EFE45E3B936FC9700B157EA48091EC6C2C6FE5523A0890C5069258363090FAF`。

它保留真实女管理员 Animator、三段原动作、12条原灯记录及两条显式无遮挡 Rim。相机固定2560×1600、aspect1.6、FOV22.169836；该 Overview 构图裁腿，不为露出脚而改镜头。原墙和 Floor87 使用已验证的 IdentityRows basis，详见 [NativeFloorCameraTransport](NativeFloorCameraTransport.md)。

新 `EndfieldNativeFloorBasisSceneStudy` 只发布实例材质的原始CB、纹理与选项；没有全局 Shader 或 pipeline 写入。旧 Floor binder、旧反射shader、默认预览、captured副本、旧墙面scene和首次失败组合均保留。新墙使用显式shader资产引用，删除重复wrapper Y反射，不替换旧shader。

这是固定捕获 basis 的组合研究。Floor使用受控Clamp、opaque queue2000、CullOff、LEqual和ZWriteOn；原authored为CullBack，live raster/stencil/sampler仍未完整取得。墙的reference是既有受控Unity direct，不冒称有未修改原DXBC的独立墙面native raster oracle。自由机位、外球剩余数据和游戏整帧仍分别验证。

## 实际静态组合与后期

实际 Unity 6000.3.15f1 / D3D11 / Linear / RTX4060 完成七组完整贡献帧，保存并重新打开新scene后再次核对专用binder及两个显式shader：

| 检查 | 实际结果 |
|---|---|
| 原地板完整覆盖 | 643,261像素 |
| 合成后可见地板 | 643,226像素 |
| 角色覆盖 | 744,045像素 |
| 纯背景检查 | 3,351,955像素，0失败 |
| 原源文件集合、bounds、scene恢复 | 全部通过 |
| 两份LUT输入HDR及17级Bloom | 相同 |
| 两份LUT最终encoded | 不同，winner继续未知 |

两次OpenScene后，旧LUT profile引用实际变为Unity-null；post前重新加载**已存在**profile并验证后成功。没有创建全局profile或重建LUT。首次失败现场单独保留，不将这次通过覆盖旧结果。

随后以这个新scene的FP16 HDR原字节重新执行17个原DXBC Bloom dispatch，以及两个原352 VS/PS draw。两候选共34级R11 raw和2份encoded raw均与本次Unity输出逐字节相同，无行或颜色拟合。此后期对照只覆盖该静态新输入，不冒称自然Play每一帧都重新执行原oracle。

## 显示行序的独立校准

不能对所有离屏raw使用同一种转PNG规则。独立GPU探针先用普通MVP、world-Up非对称标记确定相机方向，再走未修改的DisplaySession/BloomSession、原Vertex352的UV诊断及presentation存储。

| raw阶段 | 转为图片顶左原点 |
|---|---|
| 原相机Scene HDR | 反转完整行 |
| row-normalized NativeInput | 原行序不变 |
| 原352 encoded | 原行序不变 |
| presentation | 原行序不变 |

原DisplaySession已经进行整行normalize，之后half transport为整数Load；原352此次flip为0/0、split为identity，presentation也按同physical XY读取。完整GPU marker验证这些预声明关系；presentation逐字节最大误差1 LSB，IdentityRows零失败，额外反行负控有10,783,638个失败字节。编译消息为空，140份源文件不变。

最初将presentation再次反行的离线PNG保留在Research的`basis-composite-encoded-review-v1`并明确标为未验收；正确导出在`basis-composite-encoded-review-v2`，两张全尺寸PNG解码后与原presentation raw逐字节相同，没有额外调色或裁剪。

## 真实自然播放

另一个隐藏batch实际EnterPlay并ExitPlay，不调用手动采样器替代Animator。两时刻相隔约0.400237秒，实际播放供给的 `A_actor_endminf_ui_overview_loop`；312根骨骼中296根localPose变化。原HDR、Bloom和encoded均随时间变化。

独立审计重读80份raw及两份骨骼JSON，核对相机、两个binder、12灯/2 Rim、两LUT共享输入及不同输出；21个对象的完整序列化状态与dirty标记、137份源文件完整集合和18份实现全部恢复/保持。没有创建GUI或可见窗口。

本scene仍没有AO、DoF或cast。用户最新允许三者使用可选专用Feature；它们的真实输入、历史、对象身份、选择性接收与生产调度各自验收，不以当前组合或原后期数值通过替代。

## 本机证据

下列路径相对 `Tests~/ZMD_URP/`，原资产、raw、生成scene和研究输出不随包分发。

| 证据 | SHA256 |
|---|---|
| `UnityProject/TestResults/NativeFloorBasisComposite-20261115-094307-951-v1/original-floor-wall-basis-composite-study.json` | `7BACB5C16C962B549D0BE8C687BDDA06F3FA443DB6E41FA42C5F1788DDE05CAC` |
| `Research/NativeFloorCameraTransport_20261115/basis-composite-independent-review-v1.json` | `AB971B7CB9F1AE0D95205987302D649C006434CFA370188F8FD325DE6D528B49` |
| `Research/NativeFloorCameraTransport_20261115/DisplayRowsProbeV1/independent-review-v1.json` | `84D2F6D82BAA6BD960D950BE0E7C60D62D8628B0F95383A90BFC47EF14FEA7B5` |
| `Research/NativeFloorCameraTransport_20261115/BasisPlayProbeV1/independent-review-v1.json` | `E27D2B0E8E520C5E3D59D539CF2E1FEA57341A68EC48882D917A05F3419A2D95` |
| `Research/NativeFloorCameraTransport_20261115/basis-composite-post-original-independent-cross-review-v1.json` | `33A9D80D921E28FF08434D899A3F0EF35A2CC5A29D431557EFF3358ECFC85502` |
