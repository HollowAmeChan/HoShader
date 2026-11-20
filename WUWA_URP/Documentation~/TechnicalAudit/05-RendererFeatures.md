# 05 Renderer Features

技术 ID：`FEATURE-WUWA-AO`、`FEATURE-WUWA-SHADOW`、`FEATURE-WUWA-SSR`、`POST-WUWA-EXPOSURE`。

| Feature | 当前状态 | 进入条件 |
|---|---|---|
| AO | interface only | draw171–175 producer、capsule/RT、consumer 和 A/B |
| shadow atlas/contact | interface only | caster/receiver、矩阵、atlas format 和 draw order |
| screen rim | interface only | depth resource、屏幕坐标、阈值和固定相机对照 |
| SSR/history | interface only | history 生命周期、motion/depth、颜色空间 |
| exposure/composite | interface only | HDR 输入、曝光常量、tone map/post 顺序 |

所有开关默认关闭。没有真实 producer/consumer 时，禁用比使用白图或猜测的深度更符合证据合同。每个 Feature 必须通过 I/P/V 轴后才进入 Viewer 默认路径。
