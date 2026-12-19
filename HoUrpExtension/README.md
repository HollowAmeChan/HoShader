# HoUrpExtension

HoURP 的独立渲染扩展。目标环境为 Windows、Unity 6000.3、HoURP 17.3 和 Direct3D 12。仅支持 Render Graph。

## 安装

1. 先在工程中装入 HoURP 及其配套配置包。确认正在使用的质量档和图形设置指向同一个 HoURP 管线资源。
2. 在 Package Manager 选择 Install package from tarball，打开发布页中的 com.hoshader.urp-extension 安装包。仓库开发时可从本目录的 package.json 安装。
3. 打开相机使用的 Renderer，按需添加各个 Renderer Feature。挂载只提供能力。请在相机可见的 Volume Profile 中添加相应组件，勾选启用项左侧的覆盖框，再打开开关。

基础功能无需安装材质包。材质缓冲、专用阴影和光追材质响应需要对应的 Shader 通道。光追还要求支持 DXR 的设备及管线配置。

同一批安装包共用发布页的日期号。Package Manager 显示各包自己的版本。首版请在新工程中配置，旧工程资源不会自动改写。
