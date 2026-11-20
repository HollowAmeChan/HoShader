# 07 Expansion Checklist

技术 ID：`PIPE-WUWA-EXPANSION`。新角色或新游戏版本不能直接复制锁暝的 CB 偏移、区域范围、灯光常量或 Feature 设置。

1. **S 身份**：记录 build、角色、prefab、mesh、material、shader map、capture 和 hash。
2. **R 资源**：验证原始 BC/float、mip、sRGB、sampler、UV、顶点色、切线、骨骼和 submesh。
3. **A 算法**：每个 material parent/PS 建立自己的输入输出合同，保留 ASM/DXBC、控制组、负例和容差。
4. **I 集成**：按 surface → consumer → Feature 顺序接入；没有 producer 时禁用并标注 unknown。
5. **P 持久**：保存重开、普通 Editor 启动、自然 Animator、暂停/seek/loop 和资源重载。
6. **V 视觉**：至少 fullbody/closeup、正侧背、两个自然动作时刻，在同相机/曝光下比较。

输出必须包含代码入口、证据路径、未支持项和下一最小实验；旧失败报告进入 Archive，不用新结论覆盖。
