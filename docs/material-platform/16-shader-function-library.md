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

当前登记同步 16 份权威文件与 77 份包内副本。三阶阴影覆盖 8 个包。屏幕阴影协议覆盖 Cloth、Hair、Skin、Environment 与 Effect URP。管线本地 HoPass 镜像另行只读检查。参数声明在各家族原有 CBUFFER 内包含，BIRP 使用原有全局 uniform 区域。

`Lighting/HoAdditionalLightResponse.hlsl` 由 Skin、Hair、Cloth、Fur、Effect 五个 URP 包引用，统一[附加光颜色和峰值限制](20-additional-light-response.md)。函数只接收颜色和标量，灯光循环、光层、材质高光及结果累加仍在各家族内部维护。

编辑权威源码后执行 python Tools~/ShaderLibrary/sync.py --write，检查执行 --check，省略选项也是只读检查。所有路径、包身份、已有文件 GUID 在任何写入前完成验证；已有 .meta 内容保持不变。首次登记前须确认资产身份，发现 GUID 漂移直接失败。

## 已实现的 Receiver 库与剩余归属边界

各包从 ShaderLibrary/Shadow/Receiver 读取身份和屏幕阴影协议。Cloth、Hair 与 Skin 同时持有分层接收协议。已保留这些副本与目录的 GUID。旧 Cast、Character 与 RT 图集接收镜像已从发布包移除。旧预览用例可以从 HoShader `a6a1699` 复跑。

ownershipRecords 只登记归属，automaticSync 必须为 false；实际同步仅执行 entries。记录内的历史外部来源不构成运行时依赖。其余算法扩展仍须先明确 ABI、能力差异和测试责任。

| 范围 | 当前实际位置与差异 | 归属与后续边界 |
|---|---|---|
| Shadow Receiver 协议 | 根目录 ShaderLibrary~/Shadow/Receiver 持有身份、不透明和分层接收的权威源码 | 各包同步匹配接收域的本地镜像，保持 LF 字节和资产 GUID |
| 阴影解析 | Ho Shadows Renderer Feature 解析主光、角色及附加灯可见度 | HoURP 材质读取已解析产物，标准 URP 编译原生阴影 |
| RTGI | Ho 管线的 12 个 HLSL 已实际迁入 ShaderLibrary/RTGI，Runtime/RTGI/Shaders 保留 shader/compute 入口与宿主调度 | 射线查询、求解和材质分类依然属于管线；材质包经 Ho 数据 pass 参与，不复制求解器。相同 lib 布局不代表全部文件应跨包无差别同步 |
| HoPass 编码 ABI | 根 ShaderLibrary~/HoPass/Encoding 权威、5 个材质包及管线同路径独立镜像；原 HoSurfaceBufferCommon 保留兼容入口 | 已实际提取 owner16、byte/semantic、oct 与 Geometry RGB 编码；MRT/coverage/采样/标签表继续属于 adapter。管线镜像用独立只读 checker，详见 17-ho-pass-encoding.md |
| HoPass 材质适配 | ClothHoBuffers/ObjectBuffer，Hair Geometry/Object/Surface/Semantic，Skin/EyeHoBuffers，Environment Object/SurfaceBuffer，Effect geometry/surface/semantic/outline | alpha、UV、法线、PBR、几何覆盖与材质语义属于家族，保留 Runtime/Shaders adapter；不整 pass 同步 |
| Rim 候选算法 | ClothHoRim 与 HairHoRim 去前缀/注释/空白后相同 | 提取时保留家族 public wrapper，并审核 producer 数据布局 |
| Tension | ClothTension 与 SkinHoTension 去前缀后仍有真实差异；使用管线 GeometryData 协议 | buffer ABI 可统一，底色/法线/张力映射继续属于材质适配 |

## 检查责任

sync.py 检查文件字节、路径和资产身份，不声称验证渲染结果。check_three_band_contracts.py 另行检查三阶字段、默认值、退休输入、纯数学限制和 Native 模式边界。两者通过后仍需 Unity 导入编译、实际 GPU 数值和材质资产迁移检查。新增公共算法不能通过把家族差异写入多个“权威副本”绕过契约。

权威 HLSL 与副本统一为 UTF-8/LF，与仓库 .gitattributes 的 *.hlsl text eol=lf 一致。工具在检查与写入前拒绝带 CR 的权威源码，即使所有副本当前都相同，也不能用 Windows 工作区的 CRLF 摘要冒充跨平台契约。

公共材质函数已扩展到 AO、PBR、基础 GGX、发光、MatCap、描边及环境 Cubemap，职责与调用约定见 [18-material-foundation.md](18-material-foundation.md)。
