# 061736 原景深程序与输入

2026-11-15。仅离线分析用户已提供的 `061736` 抓帧及本机原始资源；未操作游戏、桌面或新增捕获。已识别实际使用的原生计算程序和绑定，**events107–117共11个独立核、连续GPU链，以及默认归一化/显式原生D32S8与R10两路Graph和可选Feature的指定受控Unity对照全部通过；真实场景输入、跨帧历史及景深画面对照尚未验收**。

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

后续先补原DXBC受控数值对照，再决定接入现有HoURP调度或最小适配模块。native compute runner已有多SRV/UAV及多sampler，现已补齐实际CoC/alpha所需的标量 `R16_Float`：每texel2 bytes，decoded诊断每texel1个float32，无虚构的RGB/alpha通道。当时的通用runner尚未因此支持D32S8深度和R10运动；该阶段受控实验显式使用合法float-returning typed SRV的RGBA32F替代资源，并标记为受控替代格式。后续独立原生格式oracle及显式NativeDepthMotion接入见文末；各阶段都不能冒称live像素，也不把整条链换成RGBAFloat后称为原始中间存储精度。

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

通用反编译器在该核错误推断 `RWTexture2D<float>`、把原RGB读成 `.xxx`，并把 `float4(原RGB,新alpha)` 截成 `.x`。现已在隔离Research按原asm只修复上述三处；其余完整正文可反向还原到冻结通用反编译源码。原始源码与DXBC不覆盖。这里的seed来自**同帧112已经写入的UAV内容**，不等于恢复了跨帧历史。

冻结旧runner v1合同仍不变；另建隔离seeded-v4工具，使用独立 `endfield-native-compute-input-seeded-v2` 合同，当前仅允许显式RGBA16F RawPayload。文件路径、完整SHA256、rowPitch与精确长度均强制核对；从缓存原字节初始化实际GPU纹理，不清空seeded目标。唯一dispatch前先把该GPU纹理raw读回、保存并逐字节核对；Zero/NaN连 `rawPayload:null` 也拒绝。旧v1 schema逐字节不变，既有工具及202项旧证据身份均复核不变。

新工具六套GPU校准通过，包含四套旧校准及RDEF/SHEX两套seed校准；后者覆盖全部63,488种有限half位型、2112-byte带padding上传行距、RGB保留、alpha更新、766个未写边缘texel与3069个受保护额外线程。独立Python重新生成并核对全部seed与输出raw。旧162项严格检查、新seeded75项×两种反射路径、18项indexable检查均通过，严格检查不创建GPU。

六组114原DXBC受控dispatch分别消耗同coverage原112 RGBA16F seed、原113 R16 SRV及不变80-byte b0，s0显式LinearClamp，原sampler描述仍未知。六张输出共196,608 raw bytes / 98,304 half分量；全部RGB逐位保留，共4804个alpha texel发生变化。独立九点y向采样、每步float32与整数half-RTZ模型对全部原raw精确匹配；另一份自编译修复候选也6/6 raw完全相同，候选明确标识为非原游戏字节码。12份原/候选GPU seed预读回全部精确，未把清空UAV或假RGB当成seed。

114最小Unity checkpoint先在 `Research/DoFOracleSeeded114/UnityCheckpoint-v1/PreparedSource` 准备，再将相同字节复制至实际包与隔离Editor检查目录。检查器保留四格式marker，另先测试全部有限half位型的Texture2D→实际UAV raw拷贝；六个正式用例分别保存seed源上传与dispatch前UAV读回，再单独检查RGB保留、alpha和完整raw。完整三处修复及入口/sampler适配反向核对通过；Roslyn零警告/零错误，适配后HLSL的SHEX与已审计候选相同。

2026-11-15北京时间09:22:24–09:22:25，在Unity6000.3.15f1 / D3D11 / Linear / RTX4060实际执行：6/6正式用例通过，四格式marker、63,488种有限half seed传输校准通过，编译消息为空。独立Python重新读取全部196,608输出raw bytes、98,304个half分量及98,304行CSV，六张XOR全零、最大误差0；六份原113 scalar上传共49,152 bytes、六份seed源上传及六份实际UAV预读回各196,608 bytes均与canonical原payload相同。另核对全部seed校准66,820个分量、4804个alpha变化texel、202项旧证据身份与实际/准备源码原字节一致。

本节完成时，**events107–114共八个独立核的指定受控Unity GPU对照通过**。114仍消耗原112/113 canonical payload，尚未证明整条Unity链的逐级传播；后续115–117的独立结果见下一节。

| Event114隔离证据（相对 `Tests~/ZMD_URP/Research/DoFOracleSeeded114/`） | SHA256 |
|---|---|
| `tool-build-identity-seeded-v4.json` | `C0A5675B184A7FADD2312E7D91E4EBFF3E469B9C36AC71929BDA67D7928ABB60` |
| `Fixtures-v1/dof-seeded114-controls-manifest.json` | `D2D9BF61DA16A3126C82BE6C0EDBDB93AC014ACB8DA12F77BED6E03A32873F88` |
| `IndependentAudit-v1/independent-checkpoint.json` | `1483403A3C9995799D2CB4CC59E2CD76165A63100A9DED12361CFC261A98049A` |
| `UnityCheckpoint-v1/dof-seeded114-unity-manifest.json` | `E997FA556017123947651C3526D30F189923ABCE613B13EFD3EEDD0CD5D48BB0` |
| `UnityCheckpoint-v1/IndependentPreparedAudit-v1/preparation-checkpoint.json` | `EC22A2B6AAC82B4B627BCF2064C893EE5C545698715613CDE272B5CBF56B8523` |
| 实际Unity `NativeDoF114-20261115-092218-337-v1/native-dof-seeded114-checks.json`（位于隔离 `UnityProject/TestResults/`） | `C8D380EAD627069BA2A6B4A998B13E586BC7D564400F16068742FDE40D97386F` |
| `unity-092218-independent-audit-v1.json` | `A69F7FB682F266EE0F63805E8E9313A43EF7717A54345C82FC2417320FECC7BF` |

### 最后三核115–117的独立Unity GPU对照

新增独立 `Runtime/Shaders/EndfieldNativeDepthOfFieldFarComposition.compute`，保留115 `CircleDoFOneComponentVerticalFilterFar`、116 `CircleDoFOneComponentHorizontalFilterFar` 与117 `CircleDoFComposition`。完整正文仅适配入口名与Unity texture-owned sampler别名，三段均反向还原到冻结ExactSymbolCS；CPU编译的SHEX与已审计self-compiled候选相同，没有修改原算术。前八核的compute、checker和冻结原期望保持不变。

115直接消耗同coverage原108的R16 CoC与R11颜色，输出两张RGBA16F；116消耗原108 CoC与原115两张RGBA16F，输出R11；117消耗原108**输入**的同一份场景R11原payload、原107 CoC、原114 near和原116 far，输出全分辨率R11。117的b0保留原108相同16字节，b1保留完整160字节：前80与原108控制字节相同、尾80保持捕获原字节；只允许原108已声明的控制修改。显式s0 PointClamp/LinearClamp与s1 LinearClamp继续单独标识；没有捏造未知实时历史。

2026-11-15北京时间09:31:33–09:31:35，在Unity6000.3.15f1 / D3D11 / Linear / RTX4060实际执行18次正式dispatch，18/18用例、24/24输出通过。所有RGBA16F与packed-R11 **raw逐字节等于未修改原DXBC**，最大误差0，固定绝对/相对容差仍各2e-5；四格式marker通过、编译消息为空。54次SRV上传均保存GPU raw读回，其中18次packed-R11使用独立transport后逐字节核对。

独立Python仅读取实际保留文件，重新核对884,736输出raw bytes、565,248个独立half/R11解码分量与565,248行CSV，24张XOR均全零；54份上传raw共1,474,560 bytes、48条canonical producer边、6份原108场景源、202项旧冻结身份、实际/准备compute及checker与meta身份均复核通过。此前原DXBC与self-compiled候选18/18 exact证据另行保留，未用候选结果替代Unity实际结果。

本节关闭**events107–117共11个独立核的指定受控Unity GPU数值对照**。本节检查器仍逐核上传canonical原程序中间payload；后续同RenderTexture连续GPU传播的实际验收见下一节。

| Events115–117证据 | SHA256 |
|---|---|
| `Runtime/Shaders/EndfieldNativeDepthOfFieldFarComposition.compute` | `55C17FAE36090E9932998606B12E7A599450698B898CE3C1A6A56B9DAFE4B5CD` |
| `Editor/EndfieldNativeDepthOfFieldFarCompositionChecks.cs` | `359F70731E790EFB3F0C36B0E6C9D1891A6C11604D14D6CAFF4CC10EBCE76003` |
| `Research/NativeDoFFarComposition115117_20261115/Fixtures-v1/dof-farcomposition-controls-manifest.json` | `378D449190472EE74153BE6797D56FFF886C84EFCB0FE3FB172DF11B7501C901` |
| `Research/NativeDoFFarComposition115117_20261115/IndependentAudit-v1/independent-checkpoint.json` | `AF3F5B82E65B6B0BCF7D24F66C9397F7F33DA04D0EC68FAEEFE2D15ED35D657F` |
| `Research/NativeDoFFarComposition115117_20261115/UnityCheckpoint-v1/dof-farcomposition-unity-manifest.json` | `9028BA03CB78CE05E1581FD189F3A706E638C09E8E99E9273CD51BF25D7FAF10` |
| `UnityProject/TestResults/NativeDoF115117-20261115-093121-360-v1/native-dof-farcomposition-checks.json` | `A6D743B48D6ED84C3B535242B672821133F27B9D38677240DF00BE03B139A0ED` |
| `Research/NativeDoFFarComposition115117_20261115/unity-093121-independent-audit-v1.json` | `3EB44BB47541D0B6040AC634FCF015A5419979296F33886808010639243A7D21` |

Runtime路径相对UPM包，其余路径相对 `Tests~/ZMD_URP/`。检查器入口为 `HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldFarCompositionChecks.Run`，参数 `-endfieldNativeDoFFarManifest`、`-endfieldNativeDoFFarOutput`；使用新输出目录并在同一隔离工程串行执行。局部near/HDR输出按原signed half系数及真实HDR值检查有限性与非均匀覆盖，不施加不成立的0–1限制。

### 完整107–117连续Unity GPU纹理链

2026-11-15北京时间09:41:45–09:41:50，在Unity6000.3.15f1 / Direct3D11 / Linear / RTX4060完成六组连续11核链：共66次正式dispatch、90张输出；**全部2,119,680 raw bytes逐字节等于对应未修改原DXBC**，最大误差0，四格式marker通过，编译消息为空。实际执行复用上述五个冻结包compute，没有新增或改写任何核。

新checker `Editor/EndfieldNativeDepthOfFieldFullChainChecks.cs` 每条链仅上传六个外部输入：depth、water-depth、scene-R11、motion、synthetic previous-down-scene与synthetic previous-down-CoC。depth与water-depth即使控制raw相同，也按两个独立角色分别上传。六条链共36次上传、其中12次packed-R11 transport；上传GPU raw共5,259,264 bytes逐字节核对。其余120个producer SRV绑定均直接使用本次Unity上游实际RenderTexture对象；读回只用于比较和保留证据，没有把中间CPU结果重新上传。

114直接以112已写入的**同一个RGBA16F RenderTexture**作为UAV；113先读取112，114前保存实际UAV raw并验证原112内容，随后原位保留RGB并修改alpha。112快照在mutation前立即保留，链结束时不再把已更新的同一对象误当112旧内容比较。六条链的112/114实例ID完全相同，RGB全部逐位保留，共4804个alpha texel发生变化。117的scene绑定复用108的同一个外部场景对象，也没有二次上传或拷贝。

独立Python重新读取90张实际输出、1,207,296个标准库half/独立R11整数位域解码分量及1,207,296行CSV；90张XOR全零、固定各2e-5 allowance与坐标/行序/readback尺寸一致。另逐文件核对162份绑定前实际GPU raw，逐边核对120个producer instance ID与此前实际输出target ID、六个同UAV别名及六个同scene复用；每条链确有20个唯一纹理对象（14个独立输出对象与6个外部对象，112/114共享一个输出对象）。825项冻结证据身份、实际/准备checker与五个compute/meta均复核通过。

该结果关闭**指定六组外部控制输入、显式PointClamp/LinearClamp与原中间存储格式下的11核连续GPU传播**，不再只依赖独立核上传canonical中间raw。深度与运动仍是已声明RGBA32F替代资源，previous-scene/CoC仍是合成历史，原sampler创建描述和游戏纹理像素仍未知；尚未把该图接入真实相机深度、运动、水深与跨帧资源，也未验收原游戏景深或角色画面。图调度可作为后续runtime资源图的已验证依据，真实输入与场景集成仍单独验证。

| 连续11核证据 | SHA256 |
|---|---|
| `Editor/EndfieldNativeDepthOfFieldFullChainChecks.cs` | `07602CA682CD06059657009C67C4186DED39EF6533C7F16D83845AD887442A05` |
| `Research/NativeDoFFullChain107117_20261115/dof-fullchain-unity-manifest.json` | `79F54BB7E5C7301E9069E5F4F4A1EF63120CA03E815F02C72FDEFCBE1E2B0480` |
| `Research/NativeDoFFullChain107117_20261115/IndependentPreparedAudit-v1/preparation-checkpoint.json` | `B34B1A8CB44295AF6748132B62B5833483A9D61EA63904D307FAE5C0E2ED06C9` |
| `UnityProject/TestResults/NativeDoFFullChain-20261115-094136-256/native-dof-fullchain-checks.json` | `0ECFA535642D70E33F8CF886A76C7F66D13CC74BFC1FA775E75C3D2606C9AB77` |
| `Research/NativeDoFFullChain107117_20261115/NativeDoFFullChain-20261115-094136-256-independent-audit-v1.json` | `423024CE47242112CEAEBCC4CFC4037DB3783E7EBE02BD2FBF0AE3DBAC6574F9` |

路径均相对 `Tests~/ZMD_URP/`。入口 `HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldFullChainChecks.Run`，参数 `-endfieldNativeDoFFullChainManifest`、`-endfieldNativeDoFFullChainOutput`；保持新输出目录、相同工程串行运行和旧证据不覆盖。

当前dump没有深度/HDR/运动/历史/CoC/near/far/最终纹理像素，只有descriptor与CB。日志的sampler handle也没有filter/address创建描述；shader声明只能确认slot。FNV0是64位运行时程序标识匹配，缺独立live bytecode payload，不能写成已逐字节比对运行时代码。程序识别、公式移植、历史资源、GPU数值验证、同帧视觉分别验收；现已完成程序识别、实际绑定审计、events107–117全部11个独立核及六组连续GPU纹理链的受控Unity数值对照；真实输入/跨帧历史/场景调度和同帧画面仍按上述限制保留。

| 证据（相对 `Tests~/ZMD_URP/Research/Live061736CameraLight_20261115/`） | SHA256 |
|---|---|
| `dof-live-bindings.json` | `EB56B532AB497BB8A2B58341B5683B4D6BBE7EDE14FF4EABAD1D51EF170FB2D2` |
| `dof-live-bindings.md` | `BE62D0AB940E3B8A8485CE4D8932A5D7A6A2D1763B1ADA3202E382DAD12C69DC` |
| `dof-active-math-note.md` | `9D78281FD9EF343AFCF301DAB1F0D63A2A90F72691B23F2C518CD456F98BE39B` |
| `dof-selected-source-report.json`（11源码/符号还原/CPU编译） | `2ABB3D87AADF92E64D17B2C53DC1ECBB7101B9F962F9A341977B24F1B60D0FB8` |
| 共同160-byte DoF source payload | `44F33563AEA9B36BD44199BF38A6F952D9AC5238AC15DCF735F07A3DA0885891` |

原始bundle、完整程序及反汇编仅保留在隔离Research，不随UPM包分发。

### Production Graph.Record 107-117: actual controlled GPU acceptance

`Runtime/EndfieldNativeDepthOfFieldGraph.cs` now owns 14 unique exact-format targets, five compute clones and the explicit constant buffers. Each `Record` appends the original 11 kernels to one caller-owned CommandBuffer. It directly binds prior producer objects, retains the same 112/114 UAV, and reuses the same external scene at 108/117. Runtime code performs no texture upload, copy, readback, file access, hashing or command-buffer execution. All six external inputs remain caller-owned.

The first actual Graph v1 attempt stopped during construction: Unity reported `Sample=false` for `B10G11R11_UFloatPack32`, so the composite capability gate rejected it before any formal Record or dispatch. A separate storage probe recorded all capability queries and created 16 exact textures over four formats, two sizes and Point/Trilinear sampler properties. Only packed R11 had the query discrepancy; LoadStore and every actual descriptor remained exact. The prior continuous-chain GPU checks had already exercised packed-R11 sampling with exact original-DXBC output parity. Graph v2 therefore permits this one Sample-query exception only for packed R11 on D3D11; it still requires LoadStore, exact format creation, the D3D11 constructor guard and all descriptor/sampler checks. Other formats still require Sample support. The sole Runtime source delta is retained in the v2 manifest. All 125 v1 source/compiler/preparation/failed-output files were byte-frozen before preparing v2.

On 2026-11-15, Unity 6000.3.15f1 / D3D11 / Linear / RTX 4060 executed six actual production Graph.Record chains: six Record calls, six CommandBuffer executions, 66 formal dispatches and 90 outputs. Independent Python inspection verified all 2,119,680 raw bytes against the unchanged original-DXBC expected payloads, all 1,207,296 decoded components and CSV rows, and 90 all-zero XOR files. It also checked 162 saved GPU binding payloads, 120 direct producer object identities, six same-UAV 112/114 aliases, six same-scene 108/117 reuses, and 4,804 changed alpha texels with all seeded RGB bits retained. The 825 frozen earlier identities and all five compute/meta pairs remained unchanged; Unity reported no compiler messages.

The checker additionally verified 24 invalid source/history/size/alias Records emitted no GPU commands, 36 final external readbacks preserved caller pixels, and 84 graph-owned targets across six disposed graphs. Its 168 diagnostic GPU snapshot copies belong to the checker, not the graph, and use an independently calibrated same-format GPU-copy path covering all 63,488 finite-half bit patterns in 66,820 components. In-place output 112 was snapshotted before 114 changed it.

This Graph v2 checkpoint closes the production command scheduler under the six controlled normalized RGBA32F input/profile cases. Previous-scene/CoC are synthetic controls and original live sampler creation descriptors remain unknown. Later controlled native depth/R10 and optional RendererFeature acceptance is recorded below; per-camera temporal history, dynamic constants, real-scene producers and visual parity still require separate evidence.

| Historical production Graph v2 evidence (paths below `Tests~/ZMD_URP/` except Runtime; source hash records that revision) | SHA256 |
|---|---|
| `Runtime/EndfieldNativeDepthOfFieldGraph.cs` | `504CC32230B9C4077085B70671C887817CA47AD5DEE282283F41CB71BF505A1F` |
| `Editor/EndfieldNativeDepthOfFieldGraphChecks.cs` | `7E85D1CB656C0EF3BF52A0F5C9092029CD8CDCA24A6B14B1B7CC390D8F37577F` |
| `Research/NativeDoFGraphCheckpoint_20261115/Frozen-v1-100130/freeze-index.json` | `CF7AD0854760C8282A67D92D1D442B5645C575E7C2D5D5111FE0328E274B4F04` |
| `UnityProject/TestResults/NativeDoFStorageProbe-20261115-101058-810-v1/native-dof-storage-probe.json` | `A12E17E71E5CFF211A4D048BC78A40203C59B9A723ED93AD9A5D5732AE0F6A16` |
| `Research/NativeDoFGraphCheckpoint_20261115/StorageProbe-v1/unity-101058-independent-audit-v1.json` | `4C9CBA854823273CF438A201AB2AFE5F851BA7BEF39A952AFAAF1E61B8BFBF5C` |
| `Research/NativeDoFGraphCheckpointV2_20261115/dof-graph-unity-manifest.json` | `E4CC0531EAE0D59A082137FEBD2040DA1E16AABA1567A2106B125A8296D0B60A` |
| `Research/NativeDoFGraphCheckpointV2_20261115/IndependentPreparedAudit-v2/preparation-checkpoint.json` | `543C9DD75F50A21089E2AFC8A2F1B2E924FFC1E4A73ECEABBE6656CDF28763C2` |
| `UnityProject/TestResults/NativeDoFGraph-20261115-101639-953-v2/native-dof-graph-checks.json` | `86E4BB490749DE38EA5598930E5F6C53AC4242CFBD66B953DA88BB8BCC94B1A2` |
| `Research/NativeDoFGraphCheckpointV2_20261115/NativeDoFGraph-20261115-101639-953-v2-independent-audit-v2.json` | `216832D090537D228FD213191FEF6781BF142C2A51E2806D8EB59238A0B5CA14` |

Historical entry point: `HoShader.ZMD.Tests.EndfieldNativeDepthOfFieldGraphChecks.Run`; arguments: `-endfieldNativeDoFGraphManifest` and `-endfieldNativeDoFGraphOutput`. Its archived v2 manifest pins that revision's runtime source. Current-runtime rerun manifests and commands are listed in [NativeDepthOfFieldFeature.md](NativeDepthOfFieldFeature.md); always use a fresh output directory and the isolated project serially. The v1 failed report and its original manifest remain retained.

### Optional URP17 Feature checkpoint

The later v3 Graph adds a read-only `Validate(Inputs)` that reuses the existing Record input/output checks; numerical commands and all five compute assets are unchanged. The optional Universal assembly now schedules the graph through an actual RendererFeature, declares resource access, and publishes a current-graph product only after preflight and pass configuration. Its six controlled chains and downstream117 reads passed actual GPU and independent raw/CSV verification, together with18 pre-registration API negatives and registered-dispose/rearm controls. This v3 checkpoint used the normalized input contract; real scene depth/motion/history and visual acceptance remain pending. The registration-exception boundary and caller lifetime contract remain open as documented in [NativeDepthOfFieldFeature.md](NativeDepthOfFieldFeature.md).

### Explicit NativeDepthMotion and unchanged-default regression

The current Graph additionally accepts an explicit fourth constructor argument `InputViewMode.NativeDepthMotion`; the three-argument default remains `NormalizedRgba32`. Native depth/water are one shared true D32S8 RenderTexture bound through the Depth aspect; motion remains a color-only packed R10 RenderTexture. This follows the observed shared depth/water resource, not a newly inferred independent water producer. Original Point/Linear controlled sampler policies are retained; normalized float expansion was not substituted for native R10 Linear sampling.

Independent unchanged original107/108 DXBC executions first verified native D32S8 physical upload bits, explicit depth SRV aliasing and original R10 words. Original109–117 then ran with the resulting producer storage bytes, including original112 RawPayload seeding and predispatch readback at114. The full oracle manifest is `Research/NativeDoFGraphNativeDepthMotion_20261115/native-fullchain-oracle-manifest-v1.json`, SHA256 `127577DB16407EAF369DC94A3AC58974C74562E62E11AD8F07AF5BAC15CF7D45`; its independent original-program audit is `IndependentOriginalAudit-v1/checkpoint.json`, SHA256 `9D111E7A0512A48AEE0C858D12C9E97B815444461D16A7262B0148C8C09DF3E6`. These are controlled original-program outputs, not captured game texture pixels.

Actual Unity6000.3.15f1 / D3D11 / Linear / RTX4060 NativeDepthMotion Graph/Feature and a separate unchanged-default regression each passed six chains,66 dispatches,90 original-format outputs and2,119,680 exact raw bytes. Each independent audit reread1,207,296 decoded components/CSV rows,162 binding files,120 direct producer object edges,six112/114 aliases andsix108/117 scene reuses;4804 alpha texels changed with RGB bits retained. Native mode additionally passed12 explicit Depth-aspect bindings,six shared depth/water resources,55 zero-command mode/format negatives and25 pre-registration Feature rejects; the old default kept its18 rejects and all old checker/fixture/expected/tolerance bytes. Native/default imports are282/288. Five compute assets and825 earlier frozen identities remained unchanged.

The two current manifests, actual reports, independent audit SHA256 values and CLI entries are centralized in [NativeDepthOfFieldFeature.md](NativeDepthOfFieldFeature.md). This closes controlled native-format scheduling and default-regression boundaries only. Actual character/stage depth and original-encoded motion producers, independent water depth, temporal history, dynamic CBs, original live sampler descriptors and game-frame visual parity remain unaccepted. The registered-configuration-exception/no-callback wrapper-retention boundary is unchanged.
