# 00 Evidence And Baseline

技术 ID：`PIPE-WUWA-EVIDENCE`。结论词：`observed` 只表示直接看到；`validated` 需要固定输入和控制实验；`hypothesis` 必须保留待验证条件；`unknown` 不可用近似实现替代。

| 轴 | 通过最小条件 | 当前锁暝状态 |
|---|---|---|
| S | build/capture/draw/hash 可追溯 | validated：3.8.0-resource3.8.12，WWMI fullbody/closeup |
| R | format、mip、sRGB、sampler、CB/RT layout 可追溯 | validated：主材质 CB、纹理绑定和坐标转换；后处理资源部分 unknown |
| A | ASM/DXBC、固定输入、容差、负例 | validated：Body/Hair/Face/Lighting helper；Eye 有 SM5 编译和受控对照 |
| I | 活动相机/当前帧真正执行 | validated：Unity URP ForwardRecovered 与 7 组 HDR 输出 |
| P | 保存重开、自然 Animator、普通启动 | validated：Viewer runtime validation；静态 capture mesh batch import |
| V | 同姿态/相机/曝光与游戏图比较 | partial：参考图已固定，MRT 像素对照仍是 P0/P1 |

负例：draw195 的通用 BRDF、把 MRT2 当 BaseColor、把 Face/Hair 套 Body normal、把 PNG 视觉相同当原始 payload，均不得作为当前实现。
