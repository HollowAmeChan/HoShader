# 061736 原景深程序与输入

2026-11-15。仅离线分析用户已提供的 `061736` 抓帧及本机原始资源；未操作游戏、桌面或新增捕获。已识别实际使用的原生计算程序和绑定，**尚未完成11核 DoF 验证或景深画面对照**。

## 实际计算链

从本机 VFS 精确提取 `CircleDepthOfFieldCS` 及三种 graphics DoF shader 的四个包。原 ComputeShader 对象完整解析 `2,160,052/2,160,052` bytes，无未解析尾部；两平台各有16个 kernel、每 kernel 16个变体。仅展开本帧实际调用的 D3D11 路径：11个 event 对应 **11个不同原始 DXBC**，均与日志的3DMigoto FNV0命中。

| Event | 原 kernel | Dispatch groups X×Y | 输出尺寸 / 格式 |
|---:|---|---|---|
| 107 | `CircleDoFComputeCoC` | 320×200 | 2560×1600 / R16_FLOAT |
| 108 | `CircleDoFDownsample` | 160×100 | CoC：1280×800 / R16_FLOAT；颜色：R11G11B10_FLOAT |
| 109 | `CircleDoFTileCoC` | 40×25 | 320×200 / R16_FLOAT |
| 110 | `CircleDoFBlurTileCoC` | 40×25 | 320×200 / R16_FLOAT |
| 111 | `CircleDoFOneComponentVerticalFilter` | 160×100 | 两张1280×800 / RGBA16F；alpha：R16_FLOAT |
| 112 | `CircleDoFOneComponentHorizontalFilter` | 160×100 | 1280×800 / RGBA16F |
| 113 | `CircleDoFOneComponentDialteAlphaVertical` | 160×100 | 1280×800 / R16_FLOAT |
| 114 | `CircleDoFOneComponentDialteAlphaHorizontal` | 160×100 | 1280×800 / RGBA16F |
| 115 | `CircleDoFOneComponentVerticalFilterFar` | 160×100 | 两张1280×800 / RGBA16F |
| 116 | `CircleDoFOneComponentHorizontalFilterFar` | 160×100 | 1280×800 / R11G11B10_FLOAT |
| 117 | `CircleDoFComposition` | 320×200 | 2560×1600 / R11G11B10_FLOAT |

所有 selected kernel 的线程组均为8×8×1，dispatch Z均为1。保留原 `Dialte` 拼写。原字节码反汇编核对了实际CB、SRV、UAV槽位及编译后CB有效前缀；资源连接以实际日志pointer为准，已记录20条链内依赖。相同descriptor/hash但pointer不同的历史颜色、历史CoC不能当作同一张当前帧纹理。

单个DXBC可能被多个关键字变体共用。若这11次调用保持同一关键字集合，交集唯一为 `DOF_LOW_QUALITY + DOF_USE_R11G11B10F`，不含physical及no-downsample；这是跨调用约束，不冒称已抓到原关键字对象。`HGDepthOfField`、`HGDepthOfFieldHexagonal`、`HGDepthOfFieldMobile` 三种graphics候选在本帧没有实际pixel程序命中。

## 原CB与实际生效区间

11次调用绑定的 `_DepthOfFieldData` 前160个source-layout字节相同，API窗口按256 bytes对齐；每个kernel可只声明所需的较短前缀。

| 原字段 | 本帧值 |
|---|---|
| `_DepthOfFieldParam0` | `(0.4466778934,55.72306442,0.5,1)` |
| `_DepthOfFieldParam1` | `(0,0,0,0)` |
| `_DepthOfFieldParam2` | `(9,20,1.3333333731,0)` |
| `_DepthOfFieldParam3` | `(0,0,0,0)` |
| `_DepthOfFieldDownScreenSize` | `(1280,800,1/1280,1/800)`，实际float32位型保存在JSON |
| `_DepthOfFieldTileScreenSize` | `(320,200,1/320,1/200)`，实际float32位型保存在JSON |

原event107从depth重建眼空间深度；当前near CoC被明确的零值/相等守卫置为负零，far CoC为 `saturate((eyeDepth-9)/(20-9))`。因此9–20是当前远景CoC渐变区间，不能称作已恢复的物理镜头焦距。event117远景混合先计算 `t=saturate(farCoC*1.3333333731-0.5)`，再用 `t*t*(3-2*t)`；实数近似下约从eyeDepth13.125开始混合。

`Param3.x=0`旁路了原DoF调试配色分支，CB中的四组near/far调试颜色不代表当前画面启用了调试染色。当前near CoC为零也不证明未知历史纹理/整条near链最终贡献一定为零。角色近景的材质差异须继续独立校正，不能通过任意加大模糊或改焦点掩盖。

## 接入与证据边界

原DoF需要当前深度、HDR、运动向量、历史颜色/CoC、临时near/far/CoC纹理和跨像素调度；属于可选后期生产链，不改变基础材质零独立Feature的范围。已复用既有DXBC→可读计算源码→ExactSymbolCS流程，在隔离Research生成上述11个低质量R11候选源码：11次资源/CB别名反向全文还原检查通过，11个 `main/cs_5_0` CPU编译通过、无编译警告。这里只证明离线源码可读及符号替换/编译可行，未验证反编译器保留了原程序数值。

后续先补原DXBC受控数值对照，再决定接入现有HoURP调度或最小适配模块。native compute runner已有多SRV/UAV及多sampler，现已补齐实际CoC/alpha所需的标量 `R16_Float`：每texel2 bytes，decoded诊断每texel1个float32，无虚构的RGB/alpha通道。R32深度和R10运动的原始格式尚未因此获得支持；受控实验可显式使用合法float-returning typed SRV的RGBA32F替代资源，但必须标记为受控替代格式，不能冒称live资源或把整条链换成RGBAFloat后称为原始中间存储精度。

### R16工具校准

隔离 `Research/DoFOracleR16/Binary-v2` 的RDEF/SHEX两条路径均通过真实D3D11上传/UAV/readback校准：CPU decoder对全部65,536个half位型独立核对；GPU上传、Load、PointClamp采样及原位half复制覆盖全部63,488个有限位型（含正负零、subnormal），另7个重复，总计63,495 texel。249×255不规则尺寸、R16上传rowPitch512（紧密498）、float32上传rowPitch4000（紧密3984）与有界额外线程一起核对，误差均为0。NaN分类、无穷和有符号零的decoder校准不等于声明已测试GPU的NaN payload保真。

46个正负量化case覆盖half下溢、subnormal/normal边界、选定中点前/正中/后、奇偶tie及有限上溢中点前一float32值。在本机NVIDIA RTX4060路径，直接typed-UAV half写入和显式 `f32tof16` 都与独立整数RTZ参考逐位相等；对RNE参考均有16,564个texel差异。初版误用RNE作为预期的失败证据完整保留。新报告分别记录两种模型残差；这只是指定有限fixture和硬件路径的实测，不能推广成全部D3D设备的舍入规则。独立Python逐字节复核与原有三格式校准也通过，旧Bloom EXE/DLL未覆盖。

`tool-build-identity-r16-v2.json` SHA256为 `EBB0C1AE143AE23F0B12AECE3B63FE897926F8D198298D2D5EE99F479B8F9129`。后续隔离 `Binary-v3` 仅增加原event108所需的有界内部 `dcl_indexableTemp x0[9], 4` 声明识别，未增加外部资源类别；18项合法/重复/越界/不规范/资源伪装及slot-closure检查、旧162项严格检查、4套GPU工具校准通过。其冻结身份 `tool-build-identity-indexabletemps-v3.json` SHA256为 `32DB2B44E4FA4B26BB89A9539EAFEE38A366BDA5879B7B09C4BE75680D750FFA`，v2和旧Bloom二进制仍逐字节不变。工具校准不等于DoF生产compute或游戏画面验收。

### 前四核的Unity受控GPU对照

2026-11-15在Unity `6000.3.15f1`、Direct3D11、Linear、NVIDIA RTX4060上完成events107–110四核的24个受控用例。实际包内 `EndfieldNativeDepthOfField.compute` 仅包含上述四核；只作可逆入口名与Unity texture-owned sampler别名适配，四段完整源码均可反向还原到冻结ExactSymbolCS，未更改算术、线程组、边界或中间存储格式。

六条链为本帧焦点参数、显式near/far参数、局部near岛各配 `s0PointClamp` / `s0LinearClamp`，event108的s1固定LinearClamp。深度/运动使用明确标识的RGBA32F受控替代资源，历史颜色和CoC为已知合成输入；输出保留实际R16与R11存储。每条链依次把原DXBC的107→108 CoC、108→109 down-CoC、109→110 tile-CoC原始payload不变传递；Unity逐核消耗相同payload，不能把该实验描述成完整11核或真实历史链接入。

Unity读回报告24/24通过：4种格式坐标/行序marker通过，54次SRV上传均先进行raw读回精确核对，12次packed-R11上传经独立transport后也逐字节核对。24次正式dispatch产生30个UAV输出；**全部R16和R11 raw均与原DXBC逐字节相同**，不是仅在容差内接近。固定绝对/相对容差仍为各 `2e-5`，没有放宽；本轮实际最大误差为0。

独立Python仅读取保留文件，使用标准库half解码与独立R11整数位域解码重新核对350,208个raw bytes、199,680个decoded分量及199,680行逐分量CSV，30张XOR均全零；原始/Unity decoded字节、误差、固定allowance、坐标顺序、readback尺寸和逐case报告一致。另重新核对244项冻结文件身份、manifest/构建/生产compute/checker哈希与四核完整源码反向还原。局部near岛的109输出包含6个不同值、110包含28个不同值，均覆盖0–1，排除了tile/blur只有全0或全1的退化覆盖。

| 前四核证据 | SHA256 |
|---|---|
| `Research/NativeDoFControlsFirst4_v4Spatial_20261115/dof-controls-manifest.json` | `DBBBEDF9C8942AA4CD4011B2AD607FAA2B3F56264F31D8E600A69DE2093B6136` |
| `Runtime/Shaders/EndfieldNativeDepthOfField.compute` | `C43200DA7EB8D5EFB5FD2E65987224AB7066850002D843158A53B24D6D2849C8` |
| `UnityProject/TestResults/NativeDoFFirst4-20261115-0730/native-dof-checks.json` | `6223489D740E8B2D1CFCD5A51BBC9599C28DBCD6A59AF538B402A64A8AE53EFC` |
| `Research/NativeDoFControlsFirst4_v4Spatial_20261115/unity-0730-independent-audit-v1.json` | `B46C31A09AD98ED4AFF41EBB46C276FF17CADEA2E8D7CF350A7D784A3C4C5EFD` |

表中Research与UnityProject路径相对 `Tests~/ZMD_URP/`；Runtime路径相对UPM包。该结果只关闭指定硬件、格式及受控输入下前四核的数值对照。未验收剩余七核、原始深度/运动格式、跨帧历史、场景后期调度、原sampler创建描述或同帧游戏视觉。

### 第五核111的独立Unity GPU对照

另建 `Runtime/Shaders/EndfieldNativeDepthOfFieldVertical.compute`，仅机械移植原event111 `CircleDoFOneComponentVerticalFilter`。已验证的前四核compute、checker、fixture与期望raw保持原字节。新compute只适配入口名和Unity texture-owned sampler别名，完整正文反向还原到冻结ExactSymbolCS；换行规范化单独处理，不更改算术、CB/register、线程组或边界。

六组新受控用例直接引用上述first4-v4每组原108 u0的R16 CoC、原110 u0的R16 blur tile和原108 u1的R11颜色payload；没有重采样、解码再量化或重新生成这些上游输入。原日志pointer来源解释了 `_DepthOfFieldDownNearColorTexture` 与原108颜色输出的连接，不能只依据变量名判断它是另一份纹理。event111的b0与原108 b1的80个DoF字节保持相同，仅物理槽位/源码CB名不同。s0继续分别测PointClamp/LinearClamp，s1显式LinearClamp，均不冒称原创建描述。

已实际执行六次未修改原DXBC，保存18张输出：两张RGBA16F与一张R16各六份，共442,368 raw bytes / 221,184 decoded分量。独立读取原raw、SHA、diagnostic解码、有限性与上游payload身份均通过；局部near岛的alpha含多个0–9整数采样计数，保留空间覆盖。另将新compute移除Unity pragma后独立CPU编译，再用同一受控输入执行明确标识为self-compiled的候选DXBC：6/6用例、18/18输出raw与分别保留的原DXBC结果完全相同。这一候选程序对照与随后实际Unity验证分开保留。

2026-11-15北京时间08:49:33–08:49:34，在同一Unity 6000.3.15f1 / D3D11 / Linear / RTX4060路径实际执行新checker：6/6通过，18/18张原格式raw逐字节等于原DXBC，最大误差0，四格式marker校准通过，编译消息为空。18次SRV上传均保留raw读回，其中6次R11使用独立packed transport后再逐字节检查。

独立Python仅读取实际Unity保留文件，重新核对全部442,368 raw bytes、221,184个decoded分量和221,184行CSV；18张XOR均全零，独立half解码、raw hash、固定allowance、坐标/行序、readback尺寸及逐case报告一致。另逐文件读取18份保存的upload raw，与原输入payload相等，并复核140项冻结文件身份和完整源码反向还原。这里只把**第五个独立核的指定受控GPU数值对照**加入已验证范围；没有把原expected的跨核传递改称整条Unity链的传播，更未验收剩余六核、历史/场景调度或游戏画面。

新checker `Tests~/ZMD_URP/Editor/EndfieldNativeDepthOfFieldVerticalChecks.cs` 固定核对原first4 manifest、Unity结果、独立审计和旧compute身份，并逐coverage验证三个上游payload及原输出格式。入口为 `HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldVerticalChecks.Run`，CLI参数为 `-endfieldNativeDoF111Manifest` 和 `-endfieldNativeDoF111Output`；必须使用全新输出目录，同一隔离工程不并行启动Unity。此checkpoint不触及event114的seeded-UAV合同。

| Event111证据 | SHA256 |
|---|---|
| `Runtime/Shaders/EndfieldNativeDepthOfFieldVertical.compute` | `4ABB6A4F23C15204E27BBE31E734C45F3BA57F215DCA9371D7FC5B5866DC8460` |
| `Editor/EndfieldNativeDepthOfFieldVerticalChecks.cs` | `DBBD11175FD7B77F270CF58ECDA78066052A6F55CCC57FF48E1907DEE698FBB5` |
| `Research/NativeDoFControlsVertical111_20261115/dof-vertical-controls-manifest.json` | `CA473E70D715E3A0E90458A76BD56549C6D2CAA594896618BCBDE139DF6BC1D5` |
| `Research/NativeDoFControlsVertical111_20261115/IndependentAudit-v2/independent-checkpoint.json` | `BEA202CEEA9FD05FE8B083D5AF3284A99F256D5F26D101A1FDBCA373179051B2` |
| `UnityProject/TestResults/NativeDoF111-20261115-084923-913-v1/native-dof-111-checks.json` | `59B655B4599B6BD49145481210ABB6DF32A690B1F178FB5B7C895CEFE34BC46E` |
| `Research/NativeDoFControlsVertical111_20261115/unity-084923-independent-audit-v1.json` | `405ADDF6F774202F88353C66528FDC401CA34796AE6AA0727ECA3FBD835388D1` |

表中Runtime路径相对UPM包，Editor/Research/UnityProject路径相对 `Tests~/ZMD_URP/`。新原程序oracle、self-compiled候选与离线工具证据均只保留在Research隔离目录；未增加场景后期调度，也未宣称完整DoF或同帧游戏画面通过。

### 第六、七核112–113的独立Unity GPU对照

独立双核 `Runtime/Shaders/EndfieldNativeDepthOfFieldNearFilters.compute` 保留原112 `CircleDoFOneComponentHorizontalFilter` 与113 `CircleDoFOneComponentDialteAlphaVertical`。完整正文只作可逆入口名/sampler别名适配；不根据Vertical/Horizontal名称转置坐标或“修正”原采样方向。已冻结的first4与111源码、fixture、原期望和runner bin不变。早期Research-only `Fixtures-v1`及其自编译候选证据保留；新的 `ProductionBinding-v2` manifest只把相同compute字节绑定到实际包路径，case与期望payload不重算、不覆盖。

六组coverage各执行112、113，共12用例。112的四个输入依次是原110 blur R16、原111两个RGBA16F和原111 alpha R16；输出保留RGBA16F。113直接消耗同组原112输出，写R16 alpha。全部输入保留原raw；112使用显式s0 PointClamp/LinearClamp与s1 LinearClamp，113使用显式LinearClamp，原sampler创建描述仍未知。两个核都没有typed-UAV load，因此无需将114的历史合同提前混入本阶段。

2026-11-15，在Unity 6000.3.15f1 / D3D11 / Linear / RTX4060实际执行：12/12用例通过、编译消息为空、四格式marker通过、30次SRV上传逐raw读回核对。12/12张RGBA16F/R16输出均与分别执行的未修改原DXBC raw逐字节相同，最大误差0。先前隔离自编译候选的12/12 exact结果另行保留，不用它代替实际Unity证据。

独立Python重新读取245,760 raw bytes、122,880个decoded分量和122,880行CSV，12张XOR全零；30份保存upload raw、157项冻结文件身份、完整源码反向还原、六组各五条原payload生产/消费边和局部near岛非均匀alpha均复核通过。至此**events107–113共七个独立核的指定受控GPU对照通过**；每个Unity核仍消费canonical原程序payload，不冒称已完成整条Unity链的逐级传播。114–117、跨帧/seed历史、场景调度及原游戏画面继续分开验证。

| Events112–113证据 | SHA256 |
|---|---|
| `Runtime/Shaders/EndfieldNativeDepthOfFieldNearFilters.compute` | `69A1835B36BA56E12603D41DC852F2B60473B4EDF5362B1615D06E6E131EB26E` |
| `Editor/EndfieldNativeDepthOfFieldNearFiltersChecks.cs` | `2EB663F63DDC71F4A8C462CC7B14BED6FC84A16DAF7136778E8DA9E86C944D12` |
| `Research/NativeDoFControlsNear112113_20261115/Fixtures-v1/dof-nearfilters-controls-manifest.json` | `2A6BD2AF20B56478422993DE16D01B999709276827166860528AA9DA9F1205CB` |
| `Research/NativeDoFControlsNear112113_20261115/IndependentAudit-v1/independent-checkpoint.json` | `B00DDB0C573905963D3492764105563F758E8F6DF45E31F19604021968339B75` |
| `Research/NativeDoFControlsNear112113_20261115/ProductionBinding-v2/dof-nearfilters-controls-manifest.json` | `BB2293D1049DF65A39483E6CFAC0C8DC243C77B53E6897DD6E1C77C85082CE28` |
| `UnityProject/TestResults/NativeDoF112113-20261115-085558-860-v1/native-dof-nearfilters-checks.json` | `93499BAA541B4F5A9303C9970401CD4DB8E6B2993C2EA40FBC0F24C03A75972B` |
| `Research/NativeDoFControlsNear112113_20261115/unity-085558-independent-audit-v1.json` | `4985FADDE36B31C477944C8F89CF36AF729F7227D551FCE2B954CB88E1B75A45` |

Runtime路径相对UPM包，其余路径相对 `Tests~/ZMD_URP/`。实际Unity报告另由独立审计固定其绝对路径与SHA256。入口 `HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldNearFiltersChecks.Run`；参数为 `-endfieldNativeDoFNearManifest`、`-endfieldNativeDoFNearOutput`，仍须全新输出目录和同一隔离工程串行运行。

### Event114的反编译与UAV历史边界

原 `CircleDoFOneComponentDialteAlphaHorizontal` DXBC SHA256为 `2DF5333F31A4D080416CAF61824B6D11512CAD458ED5D39EAE32197D918E28CD`。其原反汇编明确执行typed-UAV load读取u0的RGB，再写回原RGB与新计算的alpha；u0是上一阶段已有内容的RGBA16F资源，不是可任意清空的全新输出。

现有通用反编译器在该核错误推断 `RWTexture2D<float>`，并把 `float4(原RGB,新alpha)` 截成 `.x`。因此已有“全文反向符号还原/CPU编译通过”不能证明该核语义正确；后续必须按原asm恢复float4读写，并验证RGB保留与alpha更新。冻结runner v1合同只有UAV的NaN/Zero初始化，没有上一阶段原始payload注入。完整114链的严格数值验证需要另行设计、校准并冻结seeded-UAV合同；当前不扩该合同，也不使用假RGB、全零历史或清空UAV结果冒充完整链通过。

当前dump没有深度/HDR/运动/历史/CoC/near/far/最终纹理像素，只有descriptor与CB。日志的sampler handle也没有filter/address创建描述；shader声明只能确认slot。FNV0是64位运行时程序标识匹配，缺独立live bytecode payload，不能写成已逐字节比对运行时代码。程序识别、公式移植、历史资源、GPU数值验证、同帧视觉分别验收；现已完成程序识别、实际绑定审计及events107–113七个独立核的受控GPU数值对照，其余边界仍按上述限制保留。

| 证据（相对 `Tests~/ZMD_URP/Research/Live061736CameraLight_20261115/`） | SHA256 |
|---|---|
| `dof-live-bindings.json` | `EB56B532AB497BB8A2B58341B5683B4D6BBE7EDE14FF4EABAD1D51EF170FB2D2` |
| `dof-live-bindings.md` | `BE62D0AB940E3B8A8485CE4D8932A5D7A6A2D1763B1ADA3202E382DAD12C69DC` |
| `dof-active-math-note.md` | `9D78281FD9EF343AFCF301DAB1F0D63A2A90F72691B23F2C518CD456F98BE39B` |
| `dof-selected-source-report.json`（11源码/符号还原/CPU编译） | `2ABB3D87AADF92E64D17B2C53DC1ECBB7101B9F962F9A341977B24F1B60D0FB8` |
| 共同160-byte DoF source payload | `44F33563AEA9B36BD44199BF38A6F952D9AC5238AC15DCF735F07A3DA0885891` |

原始bundle、完整程序及反汇编仅保留在隔离Research，不随UPM包分发。
