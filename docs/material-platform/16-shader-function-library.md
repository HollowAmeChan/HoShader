# Shader 函数库与源码归属

公共算法以根目录 ShaderLibrary~/ 为权威源码，在各 UPM 的同路径 ShaderLibrary/ 下发布独立副本。公共代码不依赖某个材质家族，也不增加运行时 Common UPM。Library 是 Unity 缓存目录名称，不能作为函数库目录名，以免被发布清理规则排除。

~~~text
ShaderLibrary~/Shadow/HoThreeBandShadow.hlsl
ShaderLibrary~/Shadow/HoThreeBandShadowParameters.hlsl
<package>/ShaderLibrary/Shadow/HoThreeBandShadow.hlsl
<package>/ShaderLibrary/Shadow/HoThreeBandShadowParameters.hlsl
Tools~/ShaderLibrary/manifest.json
Tools~/ShaderLibrary/sync.py
~~~

当前同步三阶阴影纯数学/统一参数声明及三份 Receiver 协议头：加上 HoPass 纯编码共 6 份权威文件、30 份包内副本；管线本地 HoPass 第六份镜像另行只读检查。三阶阴影覆盖 8 个包；Receiver 覆盖 Cloth、Skin、Environment 三包，各持有完整的 5 个 Receiver HLSL。Runtime/Shaders 调用点使用 ../../ShaderLibrary/Shadow/...。参数声明在各家族原有 CBUFFER 内原位置包含；BIRP 仍使用原全局 uniform 区域，不改变字段次序或存储类型。

编辑权威源码后执行 python Tools~/ShaderLibrary/sync.py --write，检查执行 --check，省略选项也是只读检查。所有路径、包身份、已有文件 GUID 在任何写入前完成验证；已有 .meta 内容保持不变。首次登记前须确认资产身份，发现 GUID 漂移直接失败。

## 已实现的 Receiver 库与剩余归属边界

Cloth、Skin、Environment 的 Receiver 已从 Runtime/Shaders/HoShadowReceiver 实际迁入各包 ShaderLibrary/Shadow/Receiver，文件和目录 meta 的 GUID 保持不变。管线自己的五份 Receiver 也使用 ShaderLibrary/Shadow/Receiver。HoShadowCastShaderContract、HoRTShadowSampling、HoRendererIdentity 三份逻辑相同的头文件持有根目录权威源码，并登记同步。HoShadowCastSampling 和 HoCharacterShadowSampling 同样已迁入函数库，但保留各包策略差异，不强制字节一致。Runtime/Shaders 的调用点使用 ../../ShaderLibrary/Shadow/Receiver/...；库内依赖使用同目录相对包含。

ownershipRecords 只登记归属，automaticSync 必须为 false；实际同步仅执行 entries。记录内的历史外部来源不构成运行时依赖。其余算法扩展仍须先明确 ABI、能力差异和测试责任。

| 范围 | 当前实际位置与差异 | 归属与后续边界 |
|---|---|---|
| Shadow Receiver 协议 | Cloth、Skin、Environment 的 ShaderLibrary/Shadow/Receiver；三份协议头已规范为相同 LF 字节 | 根目录 ShaderLibrary~/Shadow/Receiver 权威源码及 entries 已启用；管线 ABI 来源仍保留归属记录 |
| Cast 接收采样 | 上述包的 HoShadowCastSampling：Cloth 下限 0/0；Skin、Environment 与 Cloth 均使用原始可见度，不保留 Native 隐藏下限；宏覆盖及模式策略不同 | 已实际迁入各包同路径函数库；接收下限和家族策略保留 adapter，不能直接哈希统一 |
| Character Shadow PCF | Skin 展开 4×4 采样循环；Cloth/Environment 使用循环以控制 FXC 编译开销 | 已实际迁入各包同路径函数库；保留各自编译策略 |
| RTGI | Ho 管线的 12 个 HLSL 已实际迁入 ShaderLibrary/RTGI，Runtime/RTGI/Shaders 保留 shader/compute 入口与宿主调度 | 射线查询、求解和材质分类依然属于管线；材质包经 Ho 数据 pass 参与，不复制求解器。相同 lib 布局不代表全部文件应跨包无差别同步 |
| HoPass 编码 ABI | 根 ShaderLibrary~/HoPass/Encoding 权威、5 个材质包及管线同路径独立镜像；原 HoSurfaceBufferCommon 保留兼容入口 | 已实际提取 owner16、byte/semantic、oct 与 Geometry RGB 编码；MRT/coverage/采样/标签表继续属于 adapter。管线镜像用独立只读 checker，详见 17-ho-pass-encoding.md |
| HoPass 材质适配 | ClothHoBuffers/ObjectBuffer，Hair Geometry/Object/Surface/Semantic，Skin/EyeHoBuffers，Environment Object/SurfaceBuffer，Effect geometry/surface/semantic/outline | alpha、UV、法线、PBR、几何覆盖与材质语义属于家族，保留 Runtime/Shaders adapter；不整 pass 同步 |
| Rim 候选算法 | ClothHoRim 与 HairHoRim 去前缀/注释/空白后相同 | 提取时保留家族 public wrapper，并审核 producer 数据布局 |
| Tension | ClothTension 与 SkinHoTension 去前缀后仍有真实差异；使用管线 GeometryData 协议 | buffer ABI 可统一，底色/法线/张力映射继续属于材质适配 |

## 检查责任

sync.py 检查文件字节、路径和资产身份，不声称验证渲染结果。check_three_band_contracts.py 另行检查三阶字段、默认值、退休输入、纯数学限制和 Native 模式边界。两者通过后仍需 Unity 导入编译、实际 GPU 数值和材质资产迁移检查。新增公共算法不能通过把家族差异写入多个“权威副本”绕过契约。

权威 HLSL 与副本统一为 UTF-8/LF，与仓库 .gitattributes 的 *.hlsl text eol=lf 一致。工具在检查与写入前拒绝带 CR 的权威源码，即使所有副本当前都相同，也不能用 Windows 工作区的 CRLF 摘要冒充跨平台契约。

公共材质函数已扩展到 AO、PBR、基础 GGX、发光、MatCap、描边及环境 Cubemap，职责与调用约定见 [18-material-foundation.md](18-material-foundation.md)。
