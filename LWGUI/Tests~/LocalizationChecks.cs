using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using LWGUI;
using Object = UnityEngine.Object;

public sealed class LocalizationChecks : EditorWindow
{
    private static int assertions;
    private MaterialEditor inspector;
    private bool buttonChanged;
    private int repaints;
    private static void Check(bool condition, string message)
    {
        ++assertions;
        if (!condition) throw new InvalidOperationException("LOCALIZATION: " + message);
    }
    private static bool HasChinese(string value) => value.Any(c => c >= 0x3400 && c <= 0x9fff);
    private static string Snapshot(Material material) => EditorJsonUtility.ToJson(material);
    public static void Run()
    {
        Check(Application.dataPath.Replace('\\', '/').StartsWith("D:/Temp/", StringComparison.OrdinalIgnoreCase), "disposable host only");
        bool hadPreference = EditorPrefs.HasKey(Localization.PreferenceKey);
        bool previous = Localization.English;
        LocalizationChecks window = null;
        Material a = null, b = null;
        try
        {
            EditorPrefs.DeleteKey(Localization.PreferenceKey);
            Check(!Localization.English, "Chinese is default for a fresh preference");
            var cloth = Shader.Find("Ho/Cloth/URP/Cloth");
            var effect = Shader.Find("Ho/Effect/URP/Layered Toon");
            Check(cloth && effect, "catalog material shaders installed");
            string chinese = Localization.Translate("Base Map", cloth);
            Check(HasChinese(chinese), "package-specific Chinese label");
            Localization.English = true;
            Check(Localization.Translate("Base Map", cloth) == "Base Map", "original English label");
            Check(!HasChinese(Localization.Translate("采样模式", effect)), "English override for Chinese ShaderLab labels");
            Check(Localization.SearchText("Base Map", cloth).Contains(chinese), "Chinese search remains available in English mode");
            Check(Localization.SearchText("采样模式", effect).Contains("采样模式"), "source Chinese remains searchable in English mode");
            using (Localization.Use(cloth))
            {
                Check(Localization.Translate("Base Map") == "Base Map", "shader scope applies catalog");
                using (Localization.Use(effect)) Check(!HasChinese(Localization.Translate("采样模式")), "nested scope selects catalog");
                Check(Localization.Translate("Base Map") == "Base Map", "nested scope restores catalog");
            }
            var source = new GUIContent("Copy", "Copy Material Properties");
            Localization.English = false;
            Check(Localization.Content(source).text == "复制" && source.text == "Copy", "cached source content stays immutable");
            Check(Localization.Content(source).tooltip == "复制材质属性", "toolbar tooltip localized");
            Check(Localization.Content("Create Shadow Ramp").text == "新建阴影色带", "ramp dialog label");
            Check(Localization.Content("LWGUI Gradient Editor").text == "LWGUI 曲线编辑器", "curve editor title");
            var options = new[] { new GUIContent("Multiply"), new GUIContent("Opaque") };
            using (Localization.Use(cloth)) Check(HasChinese(Localization.Contents(options, true)[0].text), "display-only enum localization");
            Check(options[0].text == "Multiply" && options[1].text == "Opaque", "enum source identifiers retained");
            var renderEnum = new SubEnumDrawer("_", "UnityEngine.Rendering.CullMode");
            var preserve = typeof(KWEnumDrawer).GetField("preserveOptionIdentifiers", BindingFlags.Instance | BindingFlags.NonPublic);
            Check((bool)preserve.GetValue(renderEnum), "render-state enum symbols retained");
            Check(!(bool)preserve.GetValue(new SubEnumDrawer("_", "Off", 0, "Multiply", 1)), "ordinary feature enums translated");
            Localization.English = true;
            Check(Localization.Content(source).text == "Copy", "cached menu returns to English immediately");
            Check(Localization.Translate("Cloth_URP Cloth", cloth) == "Cloth_URP Cloth", "repository-shader title stays unchanged");

            a = new Material(cloth); b = new Material(cloth);
            a.SetVector("_ColorAdjustment", new Vector4(.1f, .7f, 1.2f, .9f));
            b.SetVector("_ColorAdjustment", new Vector4(-.3f, 1.8f, .4f, 1.7f));
            window = CreateInstance<LocalizationChecks>();
            window.inspector = (MaterialEditor)Editor.CreateEditor(new Object[] { a, b });
            window.position = new Rect(0, 0, 900, 1000);
            UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(a, true);
            UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(b, true);
            window.ShowUtility(); window.Paint();
            var gui = window.inspector.customShaderGUI as LWGUI.LWGUI;
            Check(gui?.metaDatas != null && window.repaints > 0, "real material inspector paints");
            foreach (var pair in gui.metaDatas.perShaderData.propStaticDatas) pair.Value.isExpanding = true;
            window.Paint();
            EditorUtility.ClearDirty(a); EditorUtility.ClearDirty(b);
            string first = Snapshot(a), second = Snapshot(b);
            var folding = gui.metaDatas.perShaderData.propStaticDatas.ToDictionary(p => p.Key, p => p.Value.isExpanding);
            window.buttonChanged = false;
            window.Click(20, 15);
            Check(!Localization.English, "actual Chinese toolbar click");
            window.Click(52, 15);
            Check(Localization.English, "actual English toolbar click");
            Check(!window.buttonChanged, "language-only clicks do not propagate GUI.changed");
            Check(first == Snapshot(a) && second == Snapshot(b), "all mixed material properties and keywords preserved by switching");
            Check(!EditorUtility.IsDirty(a) && !EditorUtility.IsDirty(b), "switch leaves materials clean");
            Check(folding.All(p => gui.metaDatas.perShaderData.propStaticDatas[p.Key].isExpanding == p.Value), "foldout states retained");
            gui.metaDatas.perShaderData.searchString = chinese;
            gui.metaDatas.perShaderData.UpdateSearchFilter();
            Check(gui.metaDatas.GetPropStaticData("_BaseMap").isSearchMatched, "real metadata Chinese search in English mode");
            gui.metaDatas.perShaderData.searchString = "Base Map";
            gui.metaDatas.perShaderData.UpdateSearchFilter();
            Check(gui.metaDatas.GetPropStaticData("_BaseMap").isSearchMatched, "real metadata English search");

            string report = Environment.GetEnvironmentVariable("HO_LOCALIZATION_REPORT");
            if (string.IsNullOrEmpty(report)) report = Path.Combine(Path.GetTempPath(), "ho-localization-checks.json");
            File.WriteAllText(report, "{\"passed\":true,\"assertions\":" + assertions + ",\"actualToolbarClicks\":2}");
            Debug.Log("LOCALIZATION_OK assertions=" + assertions);
        }
        finally
        {
            if (window) { if (window.inspector) DestroyImmediate(window.inspector); window.Close(); }
            if (a) DestroyImmediate(a); if (b) DestroyImmediate(b);
            if (hadPreference) EditorPrefs.SetBool(Localization.PreferenceKey, previous); else EditorPrefs.DeleteKey(Localization.PreferenceKey);
        }
    }
    private void Click(float x, float y)
    {
        SendEvent(new Event { type = EventType.MouseDown, button = 0, mousePosition = new Vector2(x, y) });
        SendEvent(new Event { type = EventType.MouseUp, button = 0, mousePosition = new Vector2(x, y) });
        Paint();
    }
    private void Paint()
    {
        for (int i = 0; i < 3; ++i) { SendEvent(new Event { type = EventType.Layout }); SendEvent(new Event { type = EventType.Repaint }); }
    }
    private void OnGUI()
    {
        EditorGUI.BeginChangeCheck();
        Localization.DrawLanguageButtons(new Rect(4, 4, 64, 22));
        buttonChanged |= EditorGUI.EndChangeCheck();
        GUILayout.Space(30);
        if (inspector) inspector.OnInspectorGUI();
        if (Event.current.type == EventType.Repaint) ++repaints;
    }
}
