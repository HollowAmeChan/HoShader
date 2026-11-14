# 同生产快照的完整 PS 受控回归审计（232 条）

日期：2026-11-14。结论：两份生产回放在同一 runner、同一组 19 份生产 shader 源文件上，分别 **83/83** 和 **149/149 PASS**；本独立 CPU 审计重新读取了原始输入、未修改原始 PS 的硬件报告／raw 输出、生产报告、资源字节与 EXR，确认当前文件仍与该冻结快照一致。这里的“完整 PS”指选定原始像素着色器程序完整执行；不表示全部材质变体、原模型顶点／蒙皮、真实生产器或动画整帧已完成验收。

本轮不是把不同历史版本的家族 PASS 数字相加。两个新聚合报告在下表的实际 UTC 时段重新运行，并共同记录 runner 与生产源码身份。本审计本身仅 CPU 读证，不启动 Unity、Player、D3D 或 GPU，不修改原始输入、expected、fixture flags 或生产 shader。

## 1. 执行身份与顶点路径

| 聚合 | 正式颜色条数 | UTC 开始 → 结束 | maxAbs | maxRel |
| --- | --- | --- | --- | --- |
| original-vertex | 83 | 2026-11-14T09:39:36.6525272Z → 2026-11-14T09:40:11.7128912Z | 2.384185791015625e-07 | 3.8808508406873443e-07 |
| raw-varying | 149 | 2026-11-14T09:41:42.6651915Z → 2026-11-14T09:42:21.8776036Z | 4.76837158203125e-07 | 2.534526970521256e-07 |

共同环境：Unity `6000.3.15f1`，`NVIDIA GeForce RTX 4060`，`Direct3D11`，`Linear`。每条正式颜色仅一次 draw；正式 ForwardLit 在第一次颜色 draw 前同步编译完成。每条另有一个独立 facing draw 和一个 normal 诊断 draw，诊断不会替代正式颜色。

- **83 条 Body／Face**：正式颜色 draw 直接使用未修改的生产 `EndfieldVertex` 与生产 fragment；没有临时 raw-varying adapter。报告内 `unmodifiedVertexChecked=false` 只表示没有再加一次额外顶点对照，不能解释成这些正式颜色没有经过真实生产 VS。
- **149 条 Iris／Eye frame／Hair／Brow／HairT／Cloth／Emission**：正式颜色使用临时 raw-varying VS adapter，随后调用未修改的生产 `EndfieldFragment`。四个单独 GPU read-back 每条读回 normal、tangent、UV/depth/w、position，共 596 draw；本审计核对 manifest、原始 controlled VS 字面量、生产 observation 和 EXR 中心的 float32 位值。
- 149 条里有 **87 条默认 frame** 额外再走未修改的生产 VS，对照原始 expected；分布为 Iris 4、Eye frame 0、Hair 38、Brow 0、HairT 17、Cloth 19、Emission 9。其余特殊 frame 没有被声称为原模型 VS 验证。
- 原始 DXBC oracle 同样接收声明的受控 VS 输出；它不是游戏原模型 VS。原始 per-draw fallback 合同中没有启用 `0x10` 蒙皮标志，不能由本组推论原蒙皮帧或原角色骨骼路径已验证。

**original-vertex**

- Manifest：`D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholePsSnapshot_20261114\original-vertex-fixtures.json`
- Manifest SHA-256：`415DA86828B27D0EE9283F6754854C5A6FA189C364F42501A6205C49B2B78E61`
- 生产报告：`D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T093936670Z\native-material-replay-checks.json`
- 报告 SHA-256：`B9CB302162DDB9B124F4000B0F2F263F4D3967E68A7F46F99631BF033CE28EFC`

**raw-varying**

- Manifest：`D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholePsSnapshot_20261114\raw-varying-fixtures.json`
- Manifest SHA-256：`D552EBFA12EA6411F02320E4AB3DA69725FB315CF9C99762A9636EE053BA2E9F`
- 生产报告：`D:\Unity_Fork\HoShader\Tests~\ZMD_URP\UnityProject\TestResults\NativeMaterialReplayChecks\20261114T094142716Z\native-material-replay-checks.json`
- 报告 SHA-256：`6D1565D6E11BDCB47CDC75143F85B9C898ABF65804DD408BC2621E860E6AD52E`

Runner：`D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Editor\EndfieldNativeBodyReplayChecks.cs`；其工程内副本也逐字节核对。

SHA-256：`2B54E4E7F5098BA501C91F35C3C49DF725775A8F9C7C8F6B5C7D324846328FB4`。

聚合脚本 `Tests~/ZMD_URP/Tools/aggregate_native_replay_manifests.py` 的 SHA-256 为 `E79685137AD21BD08626C3B73E019B3165A7B4D253453CDBA38EC777E1D7C9B6`。本审计未调用它重建或覆盖证据。

## 2. 原始 fixture 权威与独立 rename-only 核查

审计直接读取 11 份源 manifest 及各自 `facingReport`，逐一核对聚合中保存的 SHA-256。从每个源 row 重新构造一份字典，唯一操作是将 `name` 改为 `label--原名`，再与聚合 row 逐字段、逐顺序完整比较。字典 key 缺省也参与比较：未声明的 flag 不补零，expected、input/report/raw 路径与 hash、材料映射、采样数据、varyings、校准和负例要求全部保留。两份聚合均通过。

聚合顶层 `facingReport` 是首个源报告的身份锚，并不表示全部行使用首个家族的 shader；每条生产 observation 都执行并核对了自己的 facing draw。

| 源组 | 条数 | 正式顶点 | 额外生产 VS | maxAbs | maxRel |
| --- | --- | --- | --- | --- | --- |
| body40 | 40 | 生产 VS | 0 | 2.384185791015625e-07 | 1.832301563808869e-07 |
| body7 | 7 | 生产 VS | 0 | 5.960464477539063e-08 | 1.2149942563155491e-07 |
| face20 | 20 | 生产 VS | 0 | 1.1920928955078125e-07 | 3.8808508406873443e-07 |
| face16 | 16 | 生产 VS | 0 | 8.940696716308594e-08 | 2.656842355008848e-07 |
| iris20 | 20 | raw adapter | 4 | 4.76837158203125e-07 | 2.534526970521256e-07 |
| eyeframe8 | 8 | raw adapter | 0 | 1.1920928955078125e-07 | 1.80594838639081e-07 |
| hair47 | 47 | raw adapter | 38 | 1.1920928955078125e-07 | 2.0119117039030243e-07 |
| brow20 | 20 | raw adapter | 0 | 7.450580596923828e-09 | 1.5647562179310626e-07 |
| hairt20 | 20 | raw adapter | 17 | 1.1920928955078125e-07 | 2.1772626723759458e-07 |
| cloth24 | 24 | raw adapter | 19 | 5.960464477539063e-08 | 2.3336052379363537e-07 |
| emission10 | 10 | raw adapter | 9 | 1.1920928955078125e-07 | 1.4082608856824663e-07 |

| 源组 | 源 manifest SHA-256 | 源 facing/report SHA-256 |
| --- | --- | --- |
| body40 | `F7F5D4650F6CD878FA872CE5BD6EB4E5AFD21A50B07F45CC5E78EC9312EDC1F3` | `670302734C024B272C91FE12583F59FFB3A9662DE26350F457F4BFF038B563D0` |
| body7 | `392FD0DBE7B5E0133E6045CFC3C5CE075769338F3A891427F255DEB6C9C1D419` | `670302734C024B272C91FE12583F59FFB3A9662DE26350F457F4BFF038B563D0` |
| face20 | `00FF81CDD5AB2494C27F03322F47DBE5864E7FBB94D1DA46E02B7ACAAF97CFB4` | `605E0A442E5AD9A42B249C67DDFB4BAC5C93DE522BEC8078B731CA78B19927D0` |
| face16 | `406C1D8FE1A24D4C9F1707D6CB41E20148A9D69A6CD95AFECA44CD5CDEF81E49` | `605E0A442E5AD9A42B249C67DDFB4BAC5C93DE522BEC8078B731CA78B19927D0` |
| iris20 | `5277C418E961E945CE4C930C03228AE7352FE4B2FEDEDDD28F3453E68D19429E` | `C61E68652806DA0843AF522649EE548BE108079D92688C7A589A1B0C124D7396` |
| eyeframe8 | `0B84FAD217D7667A5AA8B02CEC5F23D12DC1261145A6178FC28AFA546D6EEE41` | `2ED628CE992BFEB7EDBA3ED87A2CDBBBB69D2C30B5D1B5BB7FA1D0583C5AF949` |
| hair47 | `95A64B4D3500F80F55C406661AF5B8FA02B2DC99B4CCD7A6613DF8FB14F2F7A7` | `559E29BE8100914B76B3D4D24348B348FDE5E727D702A7C4C70272A188FB7630` |
| brow20 | `EE02E36DAA73C549331A601AA7C485EF1A8FDAB900FE41C82D3D2F1A313F3264` | `801A61725B20328E86F535157EB40DA1FBFAD103970C2A96418E0F09A63318B5` |
| hairt20 | `4967EA6282905DDA3B78828037891F1EBE804C76771C5FA34C20B043ED2D748F` | `3A64F7BFE7E30C93FDBA1518B0B45D668ABBF0A1A4475ADB109153210086380D` |
| cloth24 | `AAB2F36544C2E57C61790E66A3D1B9B1716DE97B1079A9227DF69F2ADE6DACAD` | `6C423E1DA00AE4A46BD54258F323CD9B0888DD20984CFBE87DD38FBF2E64C128` |
| emission10 | `FCF1531FC8EFDA6C4934110EDCA8FA0A612C07208588AC85CF46B32314A44AFB` | `3A654E919F41984CC63336D7F5907C296084998E786424054D9BF30957A79E78` |

完整源路径见 read-back JSON 的 `groups[].path`／`facingReport`，完整 232 条 expected／actual／误差／顶点路径见 `rows`。共有 232 个不同的原始输入文件及文件 hash、8 个不同的原始 PS DXBC。去除路径、label、output、说明文本，并以 PS hash、空白归一化 controlled VS、原始 CB／资源 hash 与 bytes、纹理／buffer 布局、采样器声明、尺寸和 winding 构造身份后，只有 **230 个声明内容身份**。这仍是声明输入身份计数，不是 230 个独立 shader 变体或真实生产器覆盖。两对重复如下。

| 声明内容 SHA-256 | 重复回归记录 |
| --- | --- |
| `D23AEED6E38CA03A87043D880A9D0E11D5B0BC1AF53E9EA40CAFED5BB058052F` | body7--s-active-post-on；body7--rawao-tintalpha-1 |
| `D10C0DAC6A19F6568190DF25BC103B3FDF3C46393620DFDBD2886F9ED1C26080` | brow20--raw-nonunit；brow20--palette-identity |

## 3. 原始资源链、生产上传与 EXR 读回

每条 original material oracle 均核对：输入与报告文件 hash、`passed`、`originalPixelShaderUnchanged=true`、`drawCount=1`、varying signature，实际 DXBC 文件的 `DXBC` magic／长度／hash；8 个 PS constant buffer 的 float32 重打包字节与报告 hash；所有纹理／typed buffer 的原始文件、hash、byte count 和声明布局；两个 raw MRT 的文件 hash、尺寸、全量 finite 与中心 float32。原始 RT0 全图为同一受控像素，且中心正是 manifest expected。RT1 仅按其原本辅助输出读取，不把它擅自命名为法线或 facing。

| 原始 oracle 绑定／输出 | 重复读证次数 | 重复绑定 byte 总量 |
| --- | --- | --- |
| PS constant buffer | 1856 | 24523120 |
| 纹理 | 3917 | 11549408 |
| Typed buffer | 696 | 178176 |
| Raw MRT | 464 | 1900544 |

| 生产报告 | 纹理上传记录 | 源 payload bytes（含重复） | 实际上传 pixel bytes（含重复） | EXR |
| --- | --- | --- | --- | --- |
| original-vertex | 551 | 348992 | 392816 | 264 |
| raw-varying | 875 | 11215216 | 11293888 | 1137 |

生产上传共 1,426 条；审计按 runner 顺序重构各行的默认 Body maps、显式材料 maps、实际 screen slot（Hair 为 t5，其余为 t4），或 HairT 单独解析 tuple 的 t−1 上传。逐记录核对 path、hash、源行距与 byte count、上传尺寸、Repeat／Clamp。扩大到 17×17 的资源必须所有原 texel 位值相同，且只复制恒定数据；不能把非恒定 screen texture 重采样后冒充原输入。Emission map 的 Repeat 单独保留。

独立 OpenEXR 解析器读取所有 **1,401** 张无压缩 FLOAT RGBA 输出，验证文件结构、17×17 尺寸、每一个像素分量 finite，并将中心值与对应生产报告 observation 精确比较。误差重新按记录的 float32 actual／expected 计算；绝对／相对阈值为 `2e-5 + 2e-5 × max(abs(expectedRGBA))`，与记录的 x64 运行时乘加舍入一致。这里正式误差比较的是受控中心，未声称已做真实场景的全图残差验收。

数量分解：83×3（正式颜色／facing／normal）＋149×7（再加四个 raw read-back）＋87 额外生产 VS＋22 负例＝1,401。所有 EXR 的相对文件名和实际 hash 按序拼接为身份列表，审计核对目录中没有缺少或额外 EXR。

| EXR 身份列表 | SHA-256 |
| --- | --- |
| original-vertex | `0EAF5C6CAB2602C0A23F1AF51121F6C9F0DAC05A32ED198077A2C61FB84532A9` |
| raw-varying | `7F955FCABF744BFD7206B749237B8EC16B4D6F6E865EAB3D949E4521C1347D42` |
| 合计 1,401 | `45DF34C25501A79FC3BA7C7DF473DF8CFD8F731B91ADED95B4D6D9AF22B508F1` |

## 4. 真 GPU 负例：18 省略 S＋2 错误重排＋2 tint-alpha AO

这些是冻结 runner 复制生产 shader 后只改指定切点的 GPU draw，均有实际 EXR 和 observation；没有用 CPU 模拟值替代负例。`省略 S` 将原主色饱和度函数返回改成 mainColor；`重排` 把 post-main additive 错误放进 S；`tint-alpha AO` 将 raw Base alpha 错换成乘 tint 后的 alpha。每个负例必须 `error > max(0.001, tolerance×100)` 且 finite 才会被拒绝。下表 22 个全部满足原严格门槛，没有降低门槛或重写 expected。

| 记录 | 变异 | 实际 maxAbs | 严格拒绝阈值 |
| --- | --- | --- | --- |
| body40--cp7-z-hdr | 省略 S | 0.02247631549835205 | 0.004246040713042021 |
| body40--albedo-hdr-bright | 省略 S | 0.3082965314388275 | 0.007681431248784065 |
| body40--metallic-one | 省略 S | 0.28206396102905273 | 0.007695341482758522 |
| body40--saturation-near-0p999 | 省略 S | 0.22779476642608643 | 0.006283259950578213 |
| body40--saturation-near-1p0 | 省略 S | 0.22893750667572021 | 0.006289376877248287 |
| body40--saturation-near-1p001 | 省略 S | 0.22916662693023682 | 0.006293667014688253 |
| body7--s-active-post-off | 省略 S | 0.3879880905151367 | 0.008279881440103054 |
| body7--s-active-post-on | 省略 S | 0.3879880905151367 | 0.008608320727944374 |
| body7--s-active-post-on | 错误重排 | 0.028101682662963867 | 0.008608320727944374 |
| body7--rawao-tintalpha-0 | 省略 S | 0.3879880905151367 | 0.008608320727944374 |
| body7--rawao-tintalpha-0 | tint-alpha AO | 1.6871092319488525 | 0.008608320727944374 |
| body7--rawao-tintalpha-0p6 | 省略 S | 0.3879880905151367 | 0.008608320727944374 |
| body7--rawao-tintalpha-0p6 | tint-alpha AO | 0.6212079524993896 | 0.008608320727944374 |
| body7--rawao-tintalpha-1 | 省略 S | 0.3879880905151367 | 0.008608320727944374 |
| face20--highlight-hdr-back | 省略 S | 0.21778011322021484 | 0.007194895297288895 |
| iris20--cp13-post-main | 省略 S | 0.0578303337097168 | 0.00728781521320343 |
| iris20--cp13-post-main | 错误重排 | 0.03397965431213379 | 0.00728781521320343 |
| hair47--hdr-saturation | 省略 S | 0.046566009521484375 | 0.004182087257504463 |
| brow20--hdr-main | 省略 S | 0.07733464241027832 | 0.004240240901708603 |
| brow20--cp13-nonconsumer | 省略 S | 0.07733464241027832 | 0.004240240901708603 |
| emission10--hdr-emission | 省略 S | 0.04480975866317749 | 0.003999999724328518 |
| emission10--hdr-emission-off | 省略 S | 0.04480975866317749 | 0.003999999724328518 |

负例只覆盖这 22 个明确 draw。没有负例的 HairT、Cloth24 等行仍是完整颜色 consumer 对照，不能补写为已验证所有组成顺序。省略 S 的 legacy 选择只适用于无 emission 的 final luminance/chroma 条件；Cloth emission 行通过显式原始 main-stage 标记决定，原因见第 6 节。

## 5. HairT：外部 RG／cast tuple 的来源仍单独标识

HairT20 每行原始完整 native226 PS 的 expected 完全未变。生产 consumer 接收的 `(sceneR, roleG, cast, 1)` 来自另一个明确标记 `originalPixelShaderUnchanged=false` 的原源码前缀校准。本审计重新读取 20 份校准 input/report／40 个 raw MRT，核对与对应原始 material 的 VS、全部 CB、samplers、纹理／buffer 内容身份完全同源，并核对生产 observation 中四个校准身份 hash 与实际绑定 tuple。

保留的原始前缀通过反向还原 TEXCOORD 编号平移、SV_Position 声明位置和 entry 名，逐字符恢复为原始精确符号源码的整个截断前缀；输出改写也逐字核对。校准编译的 DXBC 身份只存在报告 hash 中，未保存该二进制，不声称本审计重新 hash 了不存在的 DXBC 文件。

审计另从 CB5 row34.x strength、row35.z／w=1 的 scene 分支、原始 roleRaw 与 CP1.z 重算 `R=1+strength×(sceneRaw−1)`、`G=1+strength×(roleRaw−1)`、`cast=R+CP1.z×(1−R)`，与校准 raw 及生产绑定一致。这证明受控 resolved-shadow consumer 输入来源与强度／cast 约定；真实 CSM／ASM／cloud／jitter、动态角色 atlas 生产器不在本轮覆盖内。原始 role Gather/filter 的更细原始输入审计见 `WholeHairTDxbcParityAudit.md`。

## 6. Cloth diffuse alpha 与 post-S emission 的当前快照

当前生产快照在 `EndfieldIlluminationBinding.hlsl` 的 dry Cloth 分支对主 diffuse 乘 `P=lerp(1, s.alpha, _NativeAlphaPremultiply)`，原主 specular 独立于 P。`EndfieldLighting.hlsl` 的 emission 使用 `sampler_EmissionMap`，原 Cloth emission 也乘 P，加入位置在主色 S 之后、最终 exposure 之前。Cloth24 和 Emission10 都在上述同一快照实跑，不能以之前未包含这些更正的历史结果替代。

Emission10 的 v2 manifest 只在冻结 v1 原始行上增加 `sourceMainSaturation` 与显式 `requireOmittedSaturationNegative`；审计剥去这两个新增字段后，逐行严格等于 v1。原始 material input/report／raw expected 从未改写。10 份独立 main-stage cut 的所有 CB／资源／VS 与对应原 material 相同，受控程序明确 `originalPixelShaderUnchanged=false`。本审计也对完整保留源码前缀做了与 HairT 同样的逐字反向还原。

校准输出：RT0 为 `(mainRGB, mainY)`；RT1 为 `(S multiplier, exposureY, 实际P, measuredOmittedError)`。RT1.w 包含原 GPU 计算的 omission delta，HDR 两条不是零。CPU 仅验证该校准因果，绝不替代完整原 PS 的 expected。

主阶段校准报告：`D:\ZMD_unpack\work\native_dxbc_replay\cloth04-emission-20261114-v2\cloth04-main-saturation-results.json`

SHA-256：`4C581103769EA199A350AE05E94946E95948F25B984A0CD4697676462FCBCDDF`。

| Emission 控制 | main Y | S | 实际 P | 原 GPU omission | 生产 GPU omission | 要求负例 |
| --- | --- | --- | --- | --- | --- | --- |
| emission-off | 0.15808872878551483 | 1.0 | 1.0 | 0.0 | 0.0 | 否 |
| emission-authored | 0.15808872878551483 | 1.0 | 1.0 | 0.0 | 0.0 | 否 |
| emission-color | 0.15808872878551483 | 1.0 | 1.0 | 0.0 | 0.0 | 否 |
| alpha04-emission | 0.05390435829758644 | 1.0 | 0.1720000058412552 | 0.0 | 0.0 | 否 |
| alpha04-emission-off | 0.05390435829758644 | 1.0 | 0.1720000058412552 | 0.0 | 0.0 | 否 |
| hdr-emission | 1.8107550144195557 | 1.25 | 1.0 | 0.044809769839048386 | 0.04480975866317749 | 是 |
| hdr-emission-off | 1.8107550144195557 | 1.25 | 1.0 | 0.044809769839048386 | 0.04480975866317749 | 是 |
| emission-repeat | 0.15808872878551483 | 1.0 | 1.0 | 0.0 | 0.0 | 否 |
| alpha0-emission | 0.03226219862699509 | 1.0 | 0.0 | 0.0 | 0.0 | 否 |
| alpha0-emission-off | 0.03226219862699509 | 1.0 | 0.0 | 0.0 | 0.0 | 否 |

两条 HDR 原始 mainRGB 均为 `[1.712593913078308, 1.7882624864578247, 2.322866439819336]`，mainY=`1.8107550144195557`，S=`1.25`，exposureY=`0.3499999940395355`，P=`1`。三种误差需要区分：原始 main-cut GPU 测量 `0.044809769839048386`；由同一读回 mainRGB/Y/S/exposure 独立 CPU 重算 `0.044809748959375284`；本轮生产 omitted-S GPU draw `0.04480975866317749`。彼此差距小于 `1e-6`，且都大于约 `0.004` 的严格负例门槛。

其余 8 条 mainY 低于 0.5、S=1、原始 measured omission 为零。`emission-authored` 的最终 RGB 可以超过 1.12，但主阶段仍未激活 S，因此不得由最终亮度强迫负例。alpha0 的主阶段仍有独立 specular；P=0 不表示整个颜色都应归零。runner 现在优先使用显式源 cut 标记；对于非零 Cloth emission，禁用从最终亮度推断主 S 的旧选择。

上述 20 HairT＋10 Emission cut 共独立核对 240 次 CB、590 次纹理、90 次 typed buffer、60 个 raw MRT，详细身份与读回数据在 JSON 的对应 calibration rows。它们是单独校准链，未混算成 232 条未修改完整 PS 的 PASS 数。

## 7. 19 份同快照生产源码

两个生产报告的列表逐项完全相等；审计也逐份 hash 当前 `ZMD_URP/Runtime/Shaders/` 文件。该结论固定于此快照；任一源码之后变化都必须重新运行相关回归，不能沿用本表冒称新源码已测。

| 文件 | SHA-256 |
| --- | --- |
| EndfieldCharacter.shader | `C43044E59603C23F407D9AB855C0A59D0CBA08AFBF8F88FEFE588767690B7361` |
| EndfieldEnvironment.hlsl | `05937100E4A1B3F9A4E3F373F0AC5764E757A2F056A19694E7D74A90FD26C51B` |
| EndfieldEye.hlsl | `0C9EB43A22A7C1605FBBD544E51D895CB6520C85C30E082E4782BFE4BB7E3DD6` |
| EndfieldGeometry.hlsl | `3BF6829FFC67A2D61E98705F197C601437A40D1B60A6CBD1CB91F41E726AFF2A` |
| EndfieldHair.hlsl | `A6EC2BFF60CA64E2D76F0B7426E7B2373A4F1F8D4001786A19B88CBE91972E06` |
| EndfieldHairCore.hlsl | `2C1879F603B508807498D8D9B5C4C570D0760CAA8315C8CAB06C911DB0CCD02D` |
| EndfieldIllumination.hlsl | `35182480B07C915774BB460E800A578EA2808089174E838335C7062A528B1CAA` |
| EndfieldIlluminationBinding.hlsl | `F9AF1016B3E50D581C5206213581F7A5282938456AA085AFC79B1F75FB013F50` |
| EndfieldInput.hlsl | `8A4B03271628A219CA11D5DC3DD604B35CAA4FE675C445E9B881A2E806A8CC25` |
| EndfieldLighting.hlsl | `82DB1B2CA38E2C8F1F9551F44DDC520A181583AFF56C8007A87BCC67D1BF504B` |
| EndfieldNativeMainComposition.hlsl | `3289A4FFC17EE842B1BF29F44F5F7EB826539A13C29EB861AF49CB2F2D261983` |
| EndfieldNativeNormalCore.hlsl | `495F631AF4F75C0A4EE1B6BA99ADE5F846DDD99F89E8766F26B4D91819834BFA` |
| EndfieldOutline.hlsl | `2426A9F8A1B4AD5CDB71B2ED2788FD1FF0E4D6F01E3FC4DBB23DFA2FA67EF8F6` |
| EndfieldPunctual.hlsl | `C1647036448BB416AD6CE01221DFD86AB07706F346BD345132FC21A2E4F002D3` |
| EndfieldPunctualAttenuation.hlsl | `DEB0AE30651938B376560530315C88C47448201142C09B8023416F7F2960502F` |
| EndfieldPunctualBinding.hlsl | `EDC0F060C72548227EBFFC91B76F77C4674476E313687B69E7443F49A6B1FA8D` |
| EndfieldPunctualDiffuse.hlsl | `31D013E4529E7C217DD804D0145F4B3CDD20CBF651F6B9BB1F3B691E609CFF65` |
| EndfieldSecondarySpecular.hlsl | `A1EA2D9B95AD4C70C2B97DAB44ECCFA613AF4FCC6D6DB8AAE7D346A54BA7A111` |
| EndfieldSkin.hlsl | `2A91C6E7F84174741EFE75408DFE550EFE7355B91B475B3390E1D75AC5B06014` |

## 8. 验收边界与继续工作

本轮建立的是 8 个明确选定原始 PS 在声明 dry、受控资源／常量／帧、无额外 punctual／weather／IV／fog 等条件下，与当前生产 consumer 的颜色一致性，以及指定顺序错误可被真负例抓获。不能据此验收“完全彻底复刻”或完整角色预览。尤其仍需独立完成／持续保留以下边界：

- 原始角色 VS、蒙皮／骨骼矩阵、frame palette、切线插值、真实动画姿态及原模型的顶点到 PS 合同；raw adapter 的特殊 frame 成功不能代替这些工作。
- 原始材质全部 native keyword 组合、VFX color adjustment、未测 alpha/emission 通道变体、Cloth clearcoat／iridescent、非零 CharMaxCubemap IBL，以及各家族深度 rim／描边等未激活分支。Cloth 的原 cubemap 在本组刻意 unbound，并仅代表黑零环境输入。
- 压缩纹理、真实 mip 链、minification／导数、global mip bias、采样 seam；当前大量输入为合成单 mip float32。Face16 也不能扩展成未测的离中心 SDF mirroring 或所有 Highlight displacement／repeat seam。
- 真实场景 lighting／CP／Auto IV／点光与角色／场景阴影等生产器，以及随帧变化的矩阵、资源与 camera depth；HairT tuple consumer 与原始受控 filter 不等同于重建整个 shadow pipeline。
- HairT 保留 surface classification，但本 raw PS 对比在材质验证之后明确恢复 One／Zero，未验收透明排序、framebuffer blending、depth／outline 或复杂叠层。
- 终末地角色界面场景、真实灯光／曝光／后处理、与游戏同帧 reference 的逐区域残差、动态相机和连续动画稳定性；本轮受控中心颜色 PASS 不代替最终视觉验收。

各源 manifest 中历史 `untested` 可能保留当时尚未生产对照的叙述；本轮只将 232 条明确 frozen consumer draw 升级为当前快照的 PASS，不自动抹去其余边界。历史单家族文档继续保留其实际修前／修后、输入／runner 身份；本文件才是这次统一快照重跑的聚合证据。

## 9. 独立审计产物

- CPU 审计脚本：`D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\audit_whole_ps_snapshot_20261114.py`
- 脚本 SHA-256：`D0903D2058A262AC1DCA1D5AFEF367862476CC2C28BFBD68086F0E6116ECAC48`
- 详细 read-back：`D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\WholePsSnapshotEvidenceReadback_20261114.json`
- Read-back SHA-256：`FA13A1BBE08E32BB42F91988D9F48D2C882C257442068B25A1CD905DC0C6F370`

脚本可在原本机证据仍存在时以 Python 标准库复核；没有 Unity／GPU 执行入口。输出含两次快照、11 组源身份、全部 232 行、22 个实际负例、两组校准因果与 EXR 身份列表摘要。
