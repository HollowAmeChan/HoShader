# 04 Stage And Pipeline

技术 ID：`STAGE-WUWA-001`、`PIPE-WUWA-001`。Viewer 已包含原始角色预览的天空球、银河穹顶和地面几何，但环境 shader 是独立的复建层，不等于游戏后处理。

观察到的阶段是 surface MRT → draw171–175 AO producer → draw197 toon consumer → depth/contact shadow 与 screen-rim → SSR/history → exposure/composite。当前只有 surface 和 toon consumer 的可移植局部进入 UPM Forward；后续阶段必须先确认 writer、consumer、RT format、生命周期和 draw order。

下一实验是为同一 fullbody camera 记录每个 RT 的 resource hash、尺寸、颜色空间和读写 epoch；在此之前不调整环境亮度来“补偿”角色材质。
