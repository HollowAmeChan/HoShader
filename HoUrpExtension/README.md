# HoUrpExtension

[扩展手册](Documentation~/index.md) · [帧数据与材质接口](Documentation~/FrameData.md) · [49 项后处理目录](Documentation~/Effects.md) · [相机输出](Documentation~/Output.md)

HoURP 的 15 对 Renderer Feature 与 Volume 可独立配置。几何和材质写入表面信息，区域登记限定角色与表面，阴影、光追、透明和分层后处理按相机消费这些输入。只做全屏调色时单独启用 Ho 后处理。

**运行环境**　Windows、Unity 6.3（6000.3）、HoURP 17.3、Direct3D 12，使用 Render Graph。光追还需要支持 DXR 和内联光追的设备。普通后处理可以独立使用。

## 依赖与安装验证

1. 先安装 [HoUrpConfig17.0.3](https://github.com/HollowAmeChan/HoUrpConfig17.0.3) 和 [HoUrp17.3.0](https://github.com/HollowAmeChan/HoUrp17.3.0)。确认 Graphics、当前 Quality 档和相机实际使用的 Renderer。
2. 从 [HoShader 发布页](https://github.com/HollowAmeChan/HoShader/releases) 下载 `com.hoshader.urp-extension-日期号.tgz`。在 Package Manager 选择 **Install package from tarball**。本地开发也可以直接选择本目录的 `package.json`。
3. 在 Renderer 的 **Add Renderer Feature** 中添加 **Ho 后处理**。在相机可见的 Global Volume 上创建 Profile，选择 **Add Override → Ho 后处理**。
4. 勾选「启用图层」左侧的覆盖框，再开启它。添加「色阶」，将「输出白场」拉到 0.5。用图层开关比较开关前后的画面。

**挂载后默认关闭。** 每项效果都由当前相机收到的 Volume 配置决定。初次使用时保持「仅使用 Ho 后处理」关闭，方便和内置后处理一起检查。

## 按需配置

- [Renderer 和 Volume](Documentation~/Renderer.md) 列出 15 个独立入口、推荐顺序、区域遮罩和角色阴影的配置方法。
- [光追按需计算](Documentation~/Renderer.md#按相机和混合层决定是否计算) 对照 RTDI 和 RTGI 的图层、视图与历史释放条件。
- [固定背景灯](Documentation~/Renderer.md#给固定背景灯烘焙空气遮挡) 列出可烘焙的灯与布景。[平面反射](Documentation~/Renderer.md#平面反射的镜中阴影) 说明逐探针阴影和每相机三个探针的选择规则。
- [后处理](Documentation~/Post.md) 介绍列表、预设、混合、焦点、区域控制与光追叠加。
- [切镜和输出](Documentation~/Output.md) 给出订阅代码、取图时机、历史重置与故障定位。
- [更新记录](CHANGELOG.md) 和 [第三方声明](Third%20Party%20Notices.md) 随包提供。

Ho 材质包按需选装，表面属性、专用阴影和光追响应取决于材质提供的通道。同次发布的安装包共用日期号，Package Manager 显示本包自己的版本。请在新 Profile 和 Renderer 中配置，本包不会改写已有工程资产。
