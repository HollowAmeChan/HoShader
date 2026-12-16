# Ho 材质包规范

各材质包独立发布，使用契约对齐输入、UI 顺序与 Ho pass。现役材质包为 Cloth、Hair、Skin/Eye、Environment、Effect、Fur 与 Commercial Skin；其他研究材质保留自己的渲染边界。

- [公共契约](01-common-contract.md) / [机器可读契约](contract.json)
- [Cloth 范围](02-cloth-scope.md)
- [材质职责](04-current-capabilities.md)
- [LWGUI 安装与回退](11-lwgui-adoption.md)
- [三段阴影响应与默认值](15-three-band-shadow.md)
- [Shader 函数库与同步规则](16-shader-function-library.md)
- [HoPass 编码 ABI](17-ho-pass-encoding.md)
- [Ho 阴影接收编译开销实测](19-ho-shadow-compile-cost.md)
- [附加光强度、颜色和峰值限制](20-additional-light-response.md)
- [Native Ramp 与历史资产](12-shadow-ramp-recovery.md)
- [表面与着色参数审查](14-surface-shading-parameter-review.md)
- [公开 Shader 菜单契约](../shader-menu/README.md)

Shader 入口统一收录在 `Ho/`，按材质家族、管线与 Shader 分层；Eye 与 Skin 同组，天空属于 Environment。菜单路径只影响选择和名称查找，材质继续以原 Shader GUID 引用。

各通道含义不同的 Vector 显示为独立命名滑条，保留原属性、默认值与 Vector 存储。真正的方向、位置、欧拉角和 UV ST 继续按向量编辑。滑条的推荐范围不限制数值框，也不在被动绘制时修改旧值。

旧 lilToon 材质已经退役。一次性换代、转换、Ramp 恢复、导入档案切换与计划生成工具已从 UPM 执行路径和工作区清理，不再作为日常功能维护。实现与执行记录保存在 Git 历史，既有曲线、材质、来源配方及外部备份继续保留。

验证入口：

```text
python docs/material-platform/check_material_contracts.py
python docs/material-platform/check_localization.py
python docs/material-platform/check_three_band_contracts.py
python Tools~/ShaderLibrary/sync.py --check
python -m unittest discover -s docs/material-platform/tests
```

Shader、Editor、数据契约与回归夹具同步更新。UI 采用契约共享；纯算法使用权威函数库及包内镜像，不建立材质族之间的运行依赖。
