# HoShader 任务入口

[当前手册](Documentation~/index.md) · [研发工作区](docs/README.md) · [四仓目录约定](https://github.com/HollowAmeChan/HoUnityTools/blob/master/docs/repository-layout.md)

这里是多包仓库。仓库手册汇总跨包契约，每个发布模块的 `Documentation~/index.md` 定义该模块实际接口。先定位真正使用的材质族、相机 Renderer 和包清单。修改共享源时检查对应生成器及各消费包，保留上游授权和同步清单。

## 按任务选择技能

| 技能 | 适用范围 |
| --- | --- |
| [HoShader 材质](.agents/skills/ho-materials/SKILL.md) | 按材质槽、贴图语义和表面数据定位 HoShader 的着色与面板问题。 |
| [Ho 渲染扩展](.agents/skills/ho-urp-extension/SKILL.md) | 分析 HoUrpExtension 的相机、表面通道、光照与后处理依赖。 |
| [HoLive 舞台](.agents/skills/ho-live/SKILL.md) | 校验 HoLive 器材、舞台编排 JSON、灯格与镜头输出的配套关系。 |
| [HoLive 动作处理](.agents/skills/ho-live-motion/SKILL.md) | 规划 FlowHMR 视频动捕，用 RGBMoCap 复查接触区间和表情。定位演员与剪辑，处理手型、打点、补帧、骨架导出与换人换装后的蒙皮接触。按需生成独立版本，单次换片、局部覆盖、叠加修改量和独立撤回。 |

## 维护边界

- `Documentation~/` 保存用户与 AI 共用的现行功能、数据格式、依赖和排错依据。按安装包的 `version_info.json` 确认版本，界面或数据契约变化时同时更新手册。
- `docs/` 保存设计、研究与验证。引用计划时标出当前源码已经实现的范围。
- `.agents/skills/<name>/` 保存任务操作、可复用脚本与协议参考。新技能使用独立名称和 `SKILL.md`，在本页链接，直接引用已有手册。
- 在仓库根目录运行 `python -m unittest discover -s .github/tests -v` 验证发布与文档契约。其他验证见[工作索引](docs/README.md)。
- 新增或迁移技能时，把「验收后清理」写进各自的 `SKILL.md`，确保单独安装也能区分交付、回退依赖和任务独占的临时产物。跨对话借用结束前保留现场。
