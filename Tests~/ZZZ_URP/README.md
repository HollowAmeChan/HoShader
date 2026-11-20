# ZZZ URP 独立验证工程

正式包为 `../../ZZZ_URP`，唯一预览工程为本目录下的 `UnityProject`。
初始基线沿用 Unity `6000.3.15f1` / 官方 URP `17.3.0`。

`ProjectTemplate~` 保存可提交的最小工程清单；忽略的 `UnityProject` 已放置相同
清单、版本文件与空 `Assets` 目录。首个角色的静态输入和 Blender 验收结果已放在
`D:\ZZZ_unpack`，没有复制游戏资产进本工程。**尚未启动 Unity，尚无 URP Pipeline Asset、
Renderer Asset、场景、材质或编译/视觉验收结果。**

相对本地包路径以工程的 `Packages` 目录为基准：

```json
{
  "dependencies": {
    "com.hoshader.zzz-urp": "file:../../../../ZZZ_URP",
    "com.unity.render-pipelines.universal": "17.3.0"
  }
}
```

没有自定义 registry 或 fork URL。首次打开时解析官方 URP，记录实际
`packages-lock.json`、来源和导入结果，再创建固定对照场景。
不复用 ZMD/WUWA 工程的 PackageCache、Renderer 或项目设置。

游戏模型、贴图、动作、截图、输出与 Unity 生成数据留在忽略的 `UnityProject`。
可复用检查脚本后续单独放在本目录并明确放行 Git。材料输入要求见
[输入合同](../../ZZZ_URP/Documentation~/EvidenceContract.md)。
