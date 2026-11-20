# WUWA URP 独立验证工程

正式包：`../../WUWA_URP`。唯一 Unity 工程：`UnityProject`。
该工程位于带 `~` 的测试根目录内，并在 UPM 根目录之外。

初始基线为 Unity `6000.3.15f1` / 官方 URP `17.3.0`。
`ProjectTemplate~` 保存可提交的最小工程清单；本次已在忽略的
`UnityProject` 建立相同清单与空 `Assets` 目录。

**当前尚未启动 Unity，没有 URP Pipeline Asset、Renderer Asset、场景或角色资产。**
后续第一次打开时由官方注册表解析 URP，然后创建 URP 配置和固定对照场景。
`packages-lock.json`、解析后的包来源和实际导入/编译结果应纳入首次验证记录；
不能把清单创建成功写成 Unity 兼容性通过。

相对本地包路径以工程的 `Packages` 目录为基准：

```json
{
  "dependencies": {
    "com.hoshader.wuwa-urp": "file:../../../../WUWA_URP",
    "com.unity.render-pipelines.universal": "17.3.0"
  }
}
```

工程没有自定义 registry 或 fork URL。实际解析后再次核对使用官方 URP，
不要直接复用终末地工程的 PackageCache、Renderer、材质或项目设置。

本地游戏模型、贴图、动作、Unity 生成数据、对照图与 Player 全部留在忽略的
`UnityProject`，可复用的检查脚本后续单独保存到本目录并按需放行 Git。
