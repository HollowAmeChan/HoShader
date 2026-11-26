# HoPass 编码函数库

权威源码位于 ShaderLibrary~/HoPass/Encoding/HoBufferEncoding.hlsl。Cloth、Hair、Skin（含 Eye）、Environment、Effect URP 持有自己的 ShaderLibrary/HoPass/Encoding 副本。Ho 管线也持有本地副本，原 HoSurfaceBufferCommon.hlsl 仅保留兼容 include 入口，因此已有消费者的路径和 HoSurface* 函数名不变。无 HoPass 的包不增加空库。

| 编码 | 保留的实际协议 |
|---|---|
| Owner RG | 低 16 bit；R 高字节、G 低字节；字节除以 255，解码时 saturate + round |
| Owner MSAA | 同一身份除以 65535，仍只有单样本身份，不更改 resolve 或附件类型 |
| 双 Owner | RG/BA 各装一个身份，维持 ObjectBuffer 非 MSAA 层布局 |
| Surface normal | RG/BA 分别装映射法线和网格法线的 [0,1] oct；保留原分支式和 Unity 优化式两套算术入口 |
| Geometry/Outline normal | RGB = normal × 0.5 + 0.5；不改写 eye depth、归一化或 coverage |
| Semantic/Profile byte | clamp 到 0–255 后 round，再除以 255；匹配 lane 的零 weight 依旧是明确写入 |
| Selection row | 保留低 8 bit 身份和饱和覆盖率；解码只 clamp 身份，覆盖率按原值输出 |

两种 oct 在正常单位向量上使用相同的存储协议，但近零向量的算术行为可能不同；本次保留各 producer 原入口，不借提取之机强制改写。普通 URP DepthNormals 的 888 打包继续使用 URP 自己的函数。

Runtime/Shaders 仍然拥有主色、PBR、法线和厚度取样、UV、alpha、透明覆盖、材质分类、标签查表、vertex/fragment 入口及 MRT struct。SurfaceBuffer 的薄度、F0、mesh-normal 可用性、writer flag 等每家族数据不统一为一个大 pass。Palette 的结构化表和资源访问也没有塞进纯函数库。

Tools~/ShaderLibrary/manifest.json 的 ho-pass.encoding 登记 5 份材质副本及原有文件 GUID。sync.py 只在 HoShader 内同步。管线副本登记在 pipeline.ho-pass-wire-abi.externalMirror，check_ho_pass_encoding.py 独立检查字节、package ID、GUID，不扩大 writer 的边界。

## GPU ABI 回归

Tools~/ShaderLibrary/tests/GPU/HoPassEncodingChecks.shader 保留提取前的 Legacy* 数学表达式，逐项与库调用的 GPU 输出比较；C# 同时检查已知身份字节、Semantic tag/零 weight、轴与非对称法线的 round trip、Geometry RGB/depth、Selection 溢出处理。近零向量也分别对照各自旧公式，不以两个新函数互比代替参考值。

将 HoPassEncodingChecks.cs 复制到一个 D:/Temp 私有 Unity host 的 Assets/Editor，将同名 shader 复制到 Assets；该 host 需要引用 Ho 管线包。设置 HO_HOPASS_ENCODING_REPORT 为 Assets 外尚不存在的绝对 JSON 路径，然后调用 HoPassEncodingChecks.Run（-executeMethod）。此测试不保存材质或场景，不启动 Unity，也不替代各材质完整 pass 的导入编译回归。

例：

~~~powershell
$env:HO_HOPASS_ENCODING_REPORT = 'D:/Temp/ho-pass-encoding-result.json'
# 将此 execute method 加入私有 host 的既有 Unity CLI run 调用：
# -executeMethod HoPassEncodingChecks.Run
~~~

静态检查：python Tools~/ShaderLibrary/sync.py --check 与 python Tools~/ShaderLibrary/check_ho_pass_encoding.py。GPU fixture 的通过结果必须来自实际 Unity 执行，源码及 Roslyn 编译本身不代表 GPU 已验证。

2026-11-26 使用 Unity 6000.3.15f1 / D3D12 实测通过 191 个 case、1468 项数值检查；同一轮九个材质 Shader 的 83 个现用 pass 编译和三段渲染检查也通过。
