# 主线配套与跨包排错

[功能索引](index.md) · [材质选型](materials.md) · [主线变化](changes.md) · [发行包](https://github.com/HollowAmeChan/HoShader/releases)

**完整演出工程**　Windows、Unity 6000.3、D3D12、Render Graph、线性颜色空间。启用光追还需要硬件与驱动支持 DXR、内联光线查询。仅做基础表面时，六个 URP 材质包可直接配标准 URP 17.3.0。Fuzz 另需 SM5 几何着色器。

## 按依赖装配

同一包 ID 在项目中只保留一个来源。下载所需的 `.tgz`，Package Manager 使用 **Install package from tarball**，源码联调用各包的 `package.json`。HoShader 根目录管理多个包。发行批次选自[同一张清单](https://github.com/HollowAmeChan/HoShader/releases/latest)，跨仓库以各自 `version_info.json` 里的标签和提交核对。

| 依赖 | 解决的问题 | 项目中应核对的值 |
| --- | --- | --- |
| SRP Core、Shader Graph | 管线公共 API 与着色器图 | 两者均为 `17.3.0` |
| [HoURP Config](https://github.com/HollowAmeChan/HoUrpConfig17.0.3/blob/main/Documentation~/index.md) | 平台灯光预算、雾与生成头 | `com.unity.render-pipelines.universal-config` 17.0.3，依赖 Core 17.3.0。需显式提供 |
| [HoURP](https://github.com/HollowAmeChan/HoUrp17.3.0/blob/main/Documentation~/index.md) | 单相机阴影请求、抗锯齿、渲染顺序与画面输出 | `com.unity.render-pipelines.universal` 17.3.0。清单只声明 Core 与 Shader Graph，同版本号的原版管线缺少 Ho 接口 |
| [HoShader LWGUI](../LWGUI/Documentation~/index.md) | 可选的材质 Inspector、分组与搜索 | `com.jasonma.lwgui` 1.41.6。面板回落到原生列表时核对实际解析的版本与程序集 |
| [角色和场景材质](materials.md) | 几何和表面信息、透明、描边及场景外观 | 按槽选包。Effect URP 还需内置 Video 模块。切换 Shader 或拷贝属性后同步材质状态 |
| [HoUrpExtension](../HoUrpExtension/Documentation~/index.md) | 角色、光照、区域、图层、相机输出 | `com.hoshader.urp-extension` 0.1.0。核对 Graphics、当前 Quality 和相机选中的 Renderer，按需挂 Feature 与 Volume |
| [HoLive](../HoLive/Documentation~/index.md) | 库存、编排、观众和节目回授 | `com.hollow.holive` 0.1.0 需要上述管线和扩展，以及 Effect URP 0.2.0、Environment URP 0.1.1。见[包清单](../HoLive/package.json) |

## 四条可以独立核对的链路

### 角色变形与表面

[HoTools 的 HoFBX](https://github.com/HollowAmeChan/HoTools/blob/main/Documentation~/13-工作流/1-HoFBX角色装配.md) 输出网格、骨架和伴随数据。[HoUnityTools](https://github.com/HollowAmeChan/HoUnityTools/blob/master/Documentation~/hofbx.md) 完成 Avatar、约束、集合与修型装配。之后按材质槽分配 Skin、Eye、Hair、Cloth 或 Fuzz。导入后的网格和骨架是两边的交接点。

- **形变正确，布料没有响应**　检查参考网格是否来自当前的 Skinned Mesh Renderer。先看 GeometryData 的拉伸、挤压热图，再检查材质的响应贴图和强度。换网格后重新生成[参考状态](../HoUrpExtension/Documentation~/Renderer.md#几何张力和皮肤散射)。
- **描边断裂或错向**　区分上游已经烘焙的顶点色与几何扩展生成的修正数据。核对材质选的是哪种来源，以及导入器是否覆盖了同一通道。

### 局部效果与光照

几何深度与法线、材质表面与语义、区域成员分别提供几何、材质类别和目标身份。想限定一个角色的一件衣服，先看角色区域，再看衣服语义，最后查图层组合与遮罩。详见[作用域](../HoUrpExtension/Documentation~/FrameData.md#区域查询与作用域)。

- **全屏有效，限定后消失**　核对材质实现的 Pass、区域覆盖率和对目标相机生效的 Volume。缺失遮罩做反选也不会覆盖全屏。
- **调试能看到光照，节目画面没有**　分别检查光照是否产出、[混合图层](../HoUrpExtension/Documentation~/FrameData.md#光照产品和叠加)是否消费以及最终遮罩。脚本单独读取光照纹理时留意按需计算。
- **地台有反射但阴影不同**　核对该探针的单相机阴影策略、接收材质槽和优先级。[平面反射](../Environment_URP/Documentation~/index.md#平面探针与镜面地台)使用独立渲染请求。

### 舞台与时间

[场馆清单与 JSON](../HoLive/Documentation~/Cues.md) 绑定分组或设备地址。宿主提供绝对时间和跟随目标。灯面走 Stage Marquee，场景照明走 Light，空气光束走体积光。三者可单独验证。

- **亮灯却没有照到角色**　先辨认看到的是镜片、光束还是照明。核对逐像素附加灯、范围和层，密集灯组再看 Forward+ 与 [Config 灯光预算](https://github.com/HollowAmeChan/HoUrpConfig17.0.3/blob/main/Documentation~/light-budget.md)。
- **烘焙清单缺灯**　固定机位或静止灯具仍可能带 HoLive 组件。固定背景灯另用独立 Light 与 Ho Volume Light Source。叠加场景共享一个启用区域，[收集与排除条件](../HoUrpExtension/Documentation~/Renderer.md#单独控制光束里的阴影)会影响哪些投影物参与。

### 节目画面与交付

[HoCameraOutput](../HoUrpExtension/Documentation~/Output.md) 从真实渲染的单视图 Game Base 机位取图。`BeforePost` 提供后处理前的颜色，`Program` 包含普通后处理，位于最终显示编码及屏幕覆盖层之前。订阅按机位、尺寸、阶段复用纹理。

- **大屏黑场或停在上一帧**　检查源相机是否真正渲染、[节目复制计数](../HoLive/Documentation~/Rendering.md)是否递增、是否发生切镜清空。输出纹理不能同时作为源机位的目标。
- **需要成片**　大屏消费共享 RenderTexture。录制另有 [HoUnityTools 快速渲染](https://github.com/HollowAmeChan/HoUnityTools/blob/master/Documentation~/capture.md) 的游戏视图或指定相机路径。两者的取图阶段、UI 覆盖和时钟分别核对。编码、文件命名和输出目录由录制端控制。
