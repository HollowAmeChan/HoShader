using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LWGUI
{
    /// <summary>Editor-only presentation. Catalogs never change ShaderLab identities or material data.</summary>
    [InitializeOnLoad]
    public static class LocalizationCore
    {
        public const string PreferenceKey = "HoShader.GUI.Language.English";
        public const string CatalogRelativePath = "Editor/Localization/HoShader.zh-CN.json";
        [Serializable] private sealed class Entry { public string source, translation, english; }
        [Serializable] private sealed class Catalog { public Entry[] entries; }
        private static readonly Dictionary<Shader, Dictionary<string, Entry>> Catalogs = new();
        private static Shader currentShader;
        private static readonly Dictionary<string, string> Chinese = new(StringComparer.Ordinal)
        {
            ["Advanced"] = "高级",
            ["Create Ramp"] = "新建色带",
            ["Create New Ramp Texture"] = "新建色带贴图",
            ["Create Ramp Atlas"] = "新建色带图集",
            ["Clone Ramp Atlas"] = "另存色带图集副本",
            ["Create a Ramp Atlas SO"] = "新建色带图集资产",
            ["Invalid Path"] = "路径无效",
            ["Please select a subdirectory of '{0}'"] = "请选择 '{0}' 下的目录",
            ["Please select a subdirectory of '{0}' or a Package asset"] = "请选择 '{0}' 下的目录或包内资产",
            ["Retry"] = "重试",
            ["Cancel"] = "取消",
            ["OK"] = "确定",
            ["Time conflicts of Keys were detected! \nPlease avoid the time when inputting too close to existing Keys!"] = "关键帧时间发生冲突！\n请输入与现有关键帧保持足够间隔的时间。",
            ["Atlas height ({0}) is less than total row count ({1}). Please increase the height before saving."] = "图集高度（{0}）小于总行数（{1}），请增加高度后再保存。",
            ["Invalid Preset File: {0}. Try reimporting LWGUI."] = "预设文件无效：{0}。请尝试重新导入 LWGUI。",
            ["Out of Index Range"] = "预设索引超出范围",
            ["A Lightweight, Flexible, Powerful Unity Shader GUI system."] = "轻量、灵活的 Unity Shader 界面框架。",
            ["Ramp data corrupted! Check Console for details."] = "色带数据损坏，请查看 Console。",
            ["Ramp data missing or corrupted! Check Console for details."] = "色带数据缺失或损坏，请查看 Console。",
            ["Presets"] = "预设",
            ["RGB Average"] = "RGB 平均值",
            ["RGB Luminance"] = "RGB 亮度",
            ["Copy"] = "复制",
            ["Paste"] = "粘贴",
            ["Copy Display Name"] = "复制显示名称",
            ["Copy Including Textures"] = "复制（包含贴图）",
            ["Copy Values Only"] = "复制数值",
            ["Copy Property Names"] = "复制属性名",
            ["Copy Material Properties"] = "复制材质属性",
            ["Paste Material Properties\n\nRight-click to paste values by type."] = "粘贴材质属性\n\n右键可按类型粘贴。",
            ["Select the Material Asset\n\nUsed to jump from a Runtime Material Instance to a Material Asset."] = "定位材质资产\n\n从运行时材质实例跳转到原始资产。",
            ["Expand All Groups"] = "展开全部",
            ["Collapse All Groups"] = "折叠全部",
            ["Display Shader Performance Stats"] = "显示 Shader 性能统计",
            ["Display Mode"] = "显示模式",
            ["Paste Number Values"] = "粘贴数值",
            ["Paste Texture Values"] = "粘贴贴图",
            ["Paste Keywords"] = "粘贴 Keywords",
            ["Paste RenderQueue"] = "粘贴 RenderQueue",
            ["Show All Advanced Properties"] = "显示全部高级参数",
            ["Show All Hidden Properties"] = "显示全部隐藏参数",
            ["Show Only Modified Properties"] = "仅显示已修改参数",
            ["Show Only Modified Properties by Group"] = "按组显示已修改参数",
            ["Label Width"] = "标签宽度",
            ["Default"] = "默认",
            ["Auto"] = "自动",
            ["Group"] = "组分",
            ["Property"] = "参数",
            ["Keyword Overrides"] = "Keyword 覆盖",
            ["Enabled"] = "启用",
            ["Override"] = "覆盖",
            ["Copy Keyword"] = "复制 Keyword",
            ["Compiler Settings"] = "编译器设置",
            ["Install FXC (Windows SDK)"] = "安装 FXC (Windows SDK)",
            ["Install Mali Offline Compiler"] = "安装 Mali Offline Compiler",
            ["Shader Performance Stats"] = "Shader 性能统计",
            ["Compiler"] = "编译器",
            ["Find"] = "查找",
            ["No shader compiler is available. Please install FXC (Windows SDK) or Mali Offline Compiler to view shader performance stats."] = "未找到 Shader 编译器。安装 FXC (Windows SDK) 或 Mali Offline Compiler 后可查看性能统计。",
            ["Property Name"] = "属性名",
            ["Default Value"] = "默认值",
            ["On"] = "开启",
            ["Off"] = "关闭",
            ["Add"] = "新建",
            ["Clone"] = "另存副本",
            ["Edit"] = "编辑",
            ["Edit a Copy"] = "编辑副本",
            ["Legacy Weights"] = "旧权重",
            ["Ramp Encoding"] = "渐变编码",
            ["Color Ramp"] = "颜色渐变",
            ["Create Editable Copy"] = "创建可编辑副本",
            ["This preset is read-only. Create an editable copy to change its curve without modifying the source."] = "此预设只读。创建可编辑副本后即可修改曲线，源预设保持原样。",
            ["Legacy response weights: RGB control imported shadow transitions, A controls the border response. Shadow colours remain separate material inputs."] = "旧版响应权重：RGB 控制导入的阴影过渡，A 控制边界响应。阴影颜色仍由材质中的独立输入决定。",
            ["Editing creates a writable copy in Assets and assigns it to this material. The source preset or texture stays unchanged."] = "编辑时会在 Assets 中创建可写副本并赋给当前材质；源预设或贴图保持原样。",
            ["Discard"] = "放弃修改",
            ["Save"] = "保存",
            ["Ramp Selector"] = "色带选择",
            ["Ramp Selector (Atlas)"] = "色带图集选择",
            ["No Ramp data available"] = "没有可用的色带数据",
            ["Create Shadow Ramp"] = "新建阴影色带",
            ["Save an editable linear HDR ramp asset."] = "保存可编辑的线性 HDR 色带资产。",
            ["Update to Preset"] = "更新预设",
            ["Remove from Preset"] = "从预设移除",
            ["Add to Preset"] = "添加到预设",
            ["All"] = "全部",
            ["Add Key"] = "添加关键帧",
            ["sRGB Preview"] = "sRGB 预览",
            ["Channels"] = "通道",
            ["Channel"] = "通道",
            ["Time Range"] = "时间范围",
            ["Time"] = "时间",
            ["Location"] = "位置",
            ["Value"] = "数值",
            ["LWGUI Gradient Editor"] = "LWGUI 曲线编辑器",
            ["Gradient"] = "渐变曲线",
            ["Save Ramp Atlas Texture"] = "保存色带图集",
            ["Slider"] = "滑条范围",
            ["to"] = "至",
            ["numeric input may exceed this range."] = "数值输入可超出此范围。",
            ["Vector Value"] = "向量",
            ["Property Type"] = "属性类型",
            ["Float Value"] = "数值",
            ["Int Value"] = "整数",
            ["Color Value"] = "颜色",
            ["Texture Value"] = "贴图",
            ["Include Texture ST"] = "包含贴图 ST",
            ["Tiling"] = "平铺",
            ["Offset"] = "偏移",
            ["Preset Name"] = "预设名",
            ["Property Values"] = "属性值",
            ["Render Queue"] = "RenderQueue",
            ["GPU Instancing"] = "GPU Instancing",
            ["Double Sided GI"] = "双面 GI",
            ["Emission GI"] = "发光 GI",
            ["None"] = "无",
            ["Realtime"] = "实时",
            ["Baked"] = "烘焙",
            ["Use Shader Default"] = "使用 Shader 默认值",
            ["Black"] = "黑色",
            ["White"] = "白色",
        };

        static LocalizationCore() { EditorApplication.projectChanged += ClearCache; }
        public static bool English
        {
            get => EditorPrefs.GetBool(PreferenceKey, false);
            set
            {
                if (English == value) return;
                EditorPrefs.SetBool(PreferenceKey, value);
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            }
        }
        public static void ClearCache() => Catalogs.Clear();
        public static Shader SwapShader(Shader next)
        {
            var previous = currentShader;
            currentShader = next;
            return previous;
        }

        private static Dictionary<string, Entry> Entries(Shader shader)
        {
            if (!shader) return null;
            if (Catalogs.TryGetValue(shader, out var cached)) return cached;
            var entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
            string directory = Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader))?.Replace('\\', '/');
            while (!string.IsNullOrEmpty(directory))
            {
                var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(directory + "/" + CatalogRelativePath);
                if (asset)
                {
                    try
                    {
                        var catalog = JsonUtility.FromJson<Catalog>(asset.text);
                        foreach (var entry in catalog?.entries ?? Array.Empty<Entry>())
                            if (!string.IsNullOrEmpty(entry.source)) entries[entry.source] = entry;
                    }
                    catch (ArgumentException error) { Debug.LogWarning("LWGUI localization: " + asset.name + ": " + error.Message); }
                    break;
                }
                directory = Path.GetDirectoryName(directory)?.Replace('\\', '/');
            }
            Catalogs[shader] = entries;
            return entries;
        }
        public static string Translate(string source, Shader shader = null) => TranslateForLanguage(source, English, shader);
        public static string SearchText(string source, Shader shader = null) => source + " " + TranslateForLanguage(source, false, shader) + " " + TranslateForLanguage(source, true, shader);
        public static string TranslateForLanguage(string source, bool english, Shader shader = null)
        {
            if (string.IsNullOrEmpty(source)) return source;
            var entries = Entries(shader ? shader : currentShader);
            if (entries != null && entries.TryGetValue(source, out var entry))
                return english ? (string.IsNullOrEmpty(entry.english) ? source : entry.english)
                    : (string.IsNullOrEmpty(entry.translation) ? source : entry.translation);
            if (!english && Chinese.TryGetValue(source, out string result)) return result;
            // Tooltips can compose several independently authored messages.
            if (source.IndexOf('\n') >= 0)
            {
                var lines = source.Split('\n');
                for (int i = 0; i < lines.Length; ++i) lines[i] = TranslateForLanguage(lines[i], english, shader);
                return string.Join("\n", lines);
            }
            return source;
        }
        public static GUIContent Content(string source) => new(Translate(source));
        public static GUIContent Content(string source, string tooltip) => new(Translate(source), Translate(tooltip));
        public static GUIContent Content(GUIContent source) => source == null ? null
            : new GUIContent(Translate(source.text), source.image, Translate(source.tooltip));
        public static GUIContent[] Contents(GUIContent[] sources, bool options = false)
        {
            var result = new GUIContent[sources.Length];
            for (int i = 0; i < result.Length; ++i)
                result[i] = options ? new GUIContent(Translate(sources[i].text.Replace('_', ' ')), sources[i].image, Translate(sources[i].tooltip)) : Content(sources[i]);
            return result;
        }
        public static void DrawLanguageToolbar(ref Rect available)
        {
            const float width = 64;
            var rect = new Rect(available.xMax - width, available.y, width, available.height);
            available.xMax = rect.xMin - 4;
            DrawLanguageButtons(rect);
        }
        public static void DrawLanguageButtons(Rect rect)
        {
            // Presentation preferences must not trigger outer MaterialEditor change checks.
            bool changed = GUI.changed;
            try
            {
                var chinese = new Rect(rect.x, rect.y, rect.width * .5f, rect.height);
                var english = new Rect(chinese.xMax, rect.y, rect.width * .5f, rect.height);
                bool en = English;
                GUI.SetNextControlName("HoShader.Language.Chinese");
                if (GUI.Toggle(chinese, !en, new GUIContent("中", "中文"), EditorStyles.toolbarButton) && en) English = false;
                GUI.SetNextControlName("HoShader.Language.English");
                if (GUI.Toggle(english, en, new GUIContent("EN", "English"), EditorStyles.toolbarButton) && !en) English = true;
            }
            finally { GUI.changed = changed; }
        }
    }
}
