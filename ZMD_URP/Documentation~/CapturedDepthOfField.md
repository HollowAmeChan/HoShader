# 061736 原景深程序与输入

2026-11-15。仅离线分析用户已提供的 `061736` 抓帧及本机原始资源；未操作游戏、桌面或新增捕获。已识别实际使用的原生计算程序和绑定，**尚未移植 DoF，也未完成景深画面对照**。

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

后续先补原DXBC受控数值对照，再决定接入现有HoURP调度或最小适配模块。现有native compute runner已有多SRV/UAV及多sampler，但尚未支持实际CoC/alpha所需R16_FLOAT；严格格式链验证前须补该格式，必要时补R32_FLOAT深度、R10G10B10A2_UNORM运动输入。不得直接把整条链换成RGBAFloat后称为原始中间存储精度。

当前dump没有深度/HDR/运动/历史/CoC/near/far/最终纹理像素，只有descriptor与CB。日志的sampler handle也没有filter/address创建描述；shader声明只能确认slot。FNV0是64位运行时程序标识匹配，缺独立live bytecode payload，不能写成已逐字节比对运行时代码。程序识别、公式移植、历史资源、GPU数值验证、同帧视觉分别验收；本轮只关闭第一项及实际绑定审计。

| 证据（相对 `Tests~/ZMD_URP/Research/Live061736CameraLight_20261115/`） | SHA256 |
|---|---|
| `dof-live-bindings.json` | `EB56B532AB497BB8A2B58341B5683B4D6BBE7EDE14FF4EABAD1D51EF170FB2D2` |
| `dof-live-bindings.md` | `BE62D0AB940E3B8A8485CE4D8932A5D7A6A2D1763B1ADA3202E382DAD12C69DC` |
| `dof-active-math-note.md` | `9D78281FD9EF343AFCF301DAB1F0D63A2A90F72691B23F2C518CD456F98BE39B` |
| `dof-selected-source-report.json`（11源码/符号还原/CPU编译） | `2ABB3D87AADF92E64D17B2C53DC1ECBB7101B9F962F9A341977B24F1B60D0FB8` |
| 共同160-byte DoF source payload | `44F33563AEA9B36BD44199BF38A6F952D9AC5238AC15DCF735F07A3DA0885891` |

原始bundle、完整程序及反汇编仅保留在隔离Research，不随UPM包分发。
