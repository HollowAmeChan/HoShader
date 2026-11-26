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

当前只同步三阶阴影纯数学和统一参数声明：8 个包、16 份文件。Runtime/Shaders 调用点使用 ../../ShaderLibrary/Shadow/...。参数声明在各家族原有 CBUFFER 内原位置包含；BIRP 仍使用原全局 uniform 区域，不改变字段次序或存储类型。

编辑权威源码后执行 python Tools~/ShaderLibrary/sync.py --write，检查执行 --check，省略选项也是只读检查。所有路径、包身份、已有文件 GUID 在任何写入前完成验证；已有 .meta 内容保持不变。首次登记前须确认资产身份，发现 GUID 漂移直接失败。

## 已登记但尚未同步的边界

以下内容仅存在于 manifest 的 ownershipRecords；automaticSync 必须为 false，工具不会解析其外部来源或复制文件。未来可以沿相同目录扩展函数库，但必须先明确 ABI、能力差异和测试责任。

| 范围 | 当前实际位置与差异 | 归属与后续边界 |
|---|---|---|
| Shadow Receiver 协议 | Cloth、Skin、Environment 的 Runtime/Shaders/HoShadowReceiver；HoShadowCastShaderContract、HoRTShadowSampling、HoRendererIdentity 当前仅换行不同 | 协议来源为 Ho 管线；确认版本后才可提取到 ShaderLibrary/Shadow/Receiver |
| Cast 接收采样 | 上述包的 HoShadowCastSampling：Cloth 下限 0/0；Skin Native 保留 0.35/0.15，启用 ThreeBand 时为 0/0；Environment Native 接收下限 0.15，启用 ThreeBand 时为原始 0；宏覆盖及模式策略不同 | 采样核心可评估提取，接收下限和家族策略保留 adapter，不能直接哈希统一 |
| Character Shadow PCF | Skin 展开 4×4 采样循环；Cloth/Environment 使用循环以控制 FXC 编译开销 | 算法相近不等于源码应强制一致，先定义编译策略 |
| RTGI | Ho 管线 Runtime/RTGI/Shaders/HoRTGIApplicationBridge、HoRTGISecondarySurface/Data/Material，及 Runtime/RT/HoRTMaterialFamilies | 求解、射线场景查询和材质分类属于管线；材质包经 Ho 数据 pass 参与，不复制整个求解器。当前管线工作区修改不在本次规范化范围 |
| HoPass 编码 ABI | 管线 HoSurfaceBufferCommon、HoObjectBufferPalette、HoRendererIdentity；Effect URP 直接包含部分公共头，其余家族多为本地编码 | 可提取纯编码到 ShaderLibrary/HoPass/Encoding，先审核法线和 16-bit owner 编码协议 |
| HoPass 材质适配 | ClothHoBuffers/ObjectBuffer，Hair Geometry/Object/Surface/Semantic，Skin/EyeHoBuffers，Environment Object/SurfaceBuffer，Effect geometry/surface/semantic/outline | alpha、UV、法线、PBR、几何覆盖与材质语义属于家族，保留 Runtime/Shaders adapter；不整 pass 同步 |
| Rim 候选算法 | ClothHoRim 与 HairHoRim 去前缀/注释/空白后相同 | 提取时保留家族 public wrapper，并审核 producer 数据布局 |
| Tension | ClothTension 与 SkinHoTension 去前缀后仍有真实差异；使用管线 GeometryData 协议 | buffer ABI 可统一，底色/法线/张力映射继续属于材质适配 |

## 检查责任

sync.py 检查文件字节、路径和资产身份，不声称验证渲染结果。check_three_band_contracts.py 另行检查三阶字段、默认值、退休输入、纯数学限制和 Native 模式边界。两者通过后仍需 Unity 导入编译、实际 GPU 数值和材质资产迁移检查。新增公共算法不能通过把家族差异写入多个“权威副本”绕过契约。

权威 HLSL 与副本统一为 UTF-8/LF，与仓库 .gitattributes 的 *.hlsl text eol=lf 一致。工具在检查与写入前拒绝带 CR 的权威源码，即使所有副本当前都相同，也不能用 Windows 工作区的 CRLF 摘要冒充跨平台契约。
