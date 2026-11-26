using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Persistent regression fixture. Copy to a disposable host's Assets/Editor; no LWGUI dependency.
public sealed class NativePackedChannelContracts : EditorWindow
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private const string Zmd = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/";
    private const string Zzz = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/";
    private static readonly List<string> Passed = new();
    private static readonly Case[] Cases = {
        new Case(Zmd + "EndfieldCharacter.shader", "_VFXSpecialParam", 4, true),
        new Case(Zmd + "EndfieldEffect.shader", "_MainTexUVSpeed", 4),
        new Case(Zmd + "EndfieldEffect.shader", "_SampleTex0UVSpeed", 4),
        new Case(Zmd + "EndfieldEffect.shader", "_SampleTex1UVSpeed", 4),
        new Case(Zmd + "EndfieldEffect.shader", "_SampleTex2UVSpeed", 4),
        new Case(Zmd + "EndfieldEffect.shader", "_SampleTex3UVSpeed", 4),
        new Case(Zmd + "EndfieldEffect.shader", "_OffsetSpeed", 4),
        new Case(Zmd + "EndfieldEffect.shader", "_MainTexUVWeights", 2),
        new Case(Zmd + "EndfieldEffect.shader", "_SampleTex0UVWeights", 2),
        new Case(Zmd + "EndfieldEffect.shader", "_SampleTex1UVWeights", 2),
        new Case(Zmd + "EndfieldEffect.shader", "_SampleTex2UVWeights", 2),
        new Case(Zmd + "EndfieldEffect.shader", "_SampleTex3UVWeights", 2),
        new Case(Zmd + "EndfieldEffect.shader", "_OffsetDir", 4),
        new Case(Zmd + "EndfieldRefract.shader", "_RefractUVSpeed", 4),
        new Case(Zmd + "EndfieldRefract.shader", "_BlendTexUVSpeed", 4),
        new Case(Zzz + "ZZZCharacter.shader", "_DecolorizationContrast", 2, true)
    };
    private sealed class Case
    {
        public readonly string shaderPath, property;
        public readonly int channels;
        public readonly bool keyboard;
        public Case(string shader, string property, int channels, bool keyboard = false)
        { shaderPath = shader; this.property = property; this.channels = channels; this.keyboard = keyboard; }
    }
    [Serializable] private sealed class Result
    {
        public string project, unity;
        public int assertions, properties, exposedChannels, keyboardCases, layouts, repaints;
        public string[] passed;
    }
    private MaterialEditor editor;
    private string propertyName, focusRequest;
    private Rect propertyRect;
    private int layouts, repaints;
    private bool changedOnLastEvent;

    public static void Run()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        Need(project.StartsWith(Path.GetFullPath("D:/Temp/"), StringComparison.OrdinalIgnoreCase), "disposable host only");
        string output = Environment.GetEnvironmentVariable("HO_NATIVE_PACKED_CONTRACTS_OUTPUT");
        Need(!string.IsNullOrEmpty(output) && Path.IsPathRooted(output) && !File.Exists(output), "fresh external result path");
        Passed.Clear();
        string folder = "Assets/__NativePackedChannels_" + Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
        var result = new Result { project = project, unity = Application.unityVersion, properties = Cases.Length };
        NativePackedChannelContracts window = null;
        try
        {
            CheckAnnotationScope();
            foreach (Case item in Cases)
            {
                Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(item.shaderPath);
                Need(shader != null && !ShaderUtil.ShaderHasError(shader), item.property + " real shader imports without errors");
                var a = new Material(shader); var b = new Material(shader);
                string stem = item.property.TrimStart('_');
                AssetDatabase.CreateAsset(a, folder + "/" + stem + "A.mat");
                AssetDatabase.CreateAsset(b, folder + "/" + stem + "B.mat");
                window = CreateInstance<NativePackedChannelContracts>();
                window.editor = (MaterialEditor)UnityEditor.Editor.CreateEditor(new Object[] { a, b }, typeof(MaterialEditor));
                window.propertyName = item.property;
                window.editor.customShaderGUI?.ValidateMaterial(a);
                window.editor.customShaderGUI?.ValidateMaterial(b);
                Vector4 first = new Vector4(9.25f, -8.5f, 17.75f, -19.125f);
                Vector4 second = new Vector4(9.25f, 22.5f, -37.75f, 39.875f);
                a.SetVector(item.property, first); b.SetVector(item.property, second);
                EditorUtility.SetDirty(a); EditorUtility.SetDirty(b);
                AssetDatabase.SaveAssetIfDirty(a); AssetDatabase.SaveAssetIfDirty(b);
                MaterialProperty property = Property(window.editor, item.property);
                Need(property.type == MaterialProperty.PropType.Vector, item.property + " original Vector storage");
                MaterialPropertyDrawer drawer = BoundDrawer(shader, item.property);
                string expected = item.shaderPath.StartsWith(Zmd, StringComparison.Ordinal)
                    ? "HoShader.ZMDURP.Editor.EndfieldPackedChannelsDrawer" : "HoShader.ZZZURP.Editor.ZzzPackedChannelsDrawer";
                Need(drawer != null && drawer.GetType().FullName == expected, item.property + " actual native attribute binding");
                Need(!drawer.GetType().Assembly.GetReferencedAssemblies().Any(n => n.Name.StartsWith("LWGUI", StringComparison.Ordinal)), item.property + " drawer assembly is independent of LWGUI");
                var names = (string[])drawer.GetType().GetField("names", Members).GetValue(drawer);
                var ranges = (Vector2[])drawer.GetType().GetField("ranges", Members).GetValue(drawer);
                Need(names.Length == item.channels && names.All(n => !n.Contains('_')), item.property + " semantic channel labels");
                Need(ranges.Length == item.channels && ranges.All(r => r.y > r.x), item.property + " native constructor bounds");
                float lower = item.property.Contains("Weights") || item.property == "_DecolorizationContrast" ? 0 : item.property == "_OffsetDir" ? -1 : -2;
                Need(ranges[0].x == lower, item.property + " numeric and Neg token bounds parse");
                float height = (item.channels + 1) * EditorGUIUtility.singleLineHeight + item.channels * EditorGUIUtility.standardVerticalSpacing;
                Need(Mathf.Abs(window.editor.GetPropertyHeight(property, property.displayName) - height) < .01f, item.property + " bound native property height");
                window.propertyRect = new Rect(10, 10, 620, height);
                window.position = new Rect(20, 20, 650, 220);
                window.ShowUtility(); window.Focus();
                string stateA = EditorJsonUtility.ToJson(a), stateB = EditorJsonUtility.ToJson(b);
                int dirtyA = EditorUtility.GetDirtyCount(a), dirtyB = EditorUtility.GetDirtyCount(b);
                byte[] diskA = File.ReadAllBytes(folder + "/" + stem + "A.mat");
                byte[] metaA = File.ReadAllBytes(folder + "/" + stem + "A.mat.meta");
                window.Paint(); window.Paint();
                Need(window.layouts > 0 && window.repaints > 0 && !window.changedOnLastEvent, item.property + " real passive Layout/Repaint");
                Need(EditorJsonUtility.ToJson(a) == stateA && EditorJsonUtility.ToJson(b) == stateB
                    && EditorUtility.GetDirtyCount(a) == dirtyA && EditorUtility.GetDirtyCount(b) == dirtyB, item.property + " passive values and dirty state untouched outside suggested range");
                Need(diskA.SequenceEqual(File.ReadAllBytes(folder + "/" + stem + "A.mat"))
                    && metaA.SequenceEqual(File.ReadAllBytes(folder + "/" + stem + "A.mat.meta")), item.property + " passive material/meta bytes untouched");
                MethodInfo mixed = drawer.GetType().GetMethod("ChannelIsMixed", Members);
                MethodInfo apply = drawer.GetType().GetMethod("ApplyChannel", Members);
                for (int channel = 0; channel < 4; ++channel)
                    Need((bool)mixed.Invoke(null, new object[] { property, channel }) == (channel != 0), item.property + " per-channel mixed " + channel);
                foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity, first.x })
                    apply.Invoke(null, new object[] { property, 0, invalid });
                Need(EditorJsonUtility.ToJson(a) == stateA && EditorJsonUtility.ToJson(b) == stateB
                    && EditorUtility.GetDirtyCount(a) == dirtyA && EditorUtility.GetDirtyCount(b) == dirtyB, item.property + " same-value and nonfinite inputs are no-ops");
                for (int channel = 0; channel < item.channels; ++channel)
                {
                    string unrelatedA = Unrelated(a, item.property), unrelatedB = Unrelated(b, item.property);
                    float entered = 100.5f + channel * 7;
                    Undo.IncrementCurrentGroup();
                    apply.Invoke(null, new object[] { Property(window.editor, item.property), channel, entered });
                    Undo.FlushUndoRecordObjects();
                    CheckChannel(a.GetVector(item.property), first, channel, entered, item.property + " first target");
                    CheckChannel(b.GetVector(item.property), second, channel, entered, item.property + " second target");
                    Need(Unrelated(a, item.property) == unrelatedA && Unrelated(b, item.property) == unrelatedB, item.property + " other vectors/colors/directions/render state unchanged");
                    Undo.PerformUndo();
                    Need(a.GetVector(item.property) == first && b.GetVector(item.property) == second, item.property + " one Undo restores both vectors channel " + channel);
                    Undo.PerformRedo();
                    CheckChannel(a.GetVector(item.property), first, channel, entered, item.property + " Redo first");
                    CheckChannel(b.GetVector(item.property), second, channel, entered, item.property + " Redo second");
                    Undo.PerformUndo();
                    ++result.exposedChannels;
                }
                if (item.keyboard)
                {
                    Undo.IncrementCurrentGroup();
                    string unrelatedA = Unrelated(a, item.property), unrelatedB = Unrelated(b, item.property);
                    window.Commit(0, "42.75"); Undo.FlushUndoRecordObjects();
                    CheckChannel(a.GetVector(item.property), first, 0, 42.75f, item.property + " native keyboard first");
                    CheckChannel(b.GetVector(item.property), second, 0, 42.75f, item.property + " native keyboard second");
                    Need(Unrelated(a, item.property) == unrelatedA && Unrelated(b, item.property) == unrelatedB, item.property + " keyboard preserves unrelated inputs");
                    Undo.PerformUndo();
                    Need(a.GetVector(item.property) == first && b.GetVector(item.property) == second, item.property + " keyboard edit one-step Undo");
                    Undo.PerformRedo();
                    Need(a.GetVector(item.property).x == 42.75f && b.GetVector(item.property).x == 42.75f, item.property + " keyboard Redo");
                    ++result.keyboardCases;
                }
                result.layouts += window.layouts; result.repaints += window.repaints;
                DestroyImmediate(window.editor); window.editor = null; window.Close(); window = null;
                Undo.ClearAll();
            }
            result.assertions = Passed.Count; result.passed = Passed.ToArray();
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            File.WriteAllText(output, JsonUtility.ToJson(result, true));
            Debug.Log("HO_NATIVE_PACKED_CHANNEL_CONTRACTS_OK assertions=" + result.assertions + " properties=" + result.properties + " keyboard=" + result.keyboardCases);
        }
        finally
        {
            if (window != null) { if (window.editor != null) DestroyImmediate(window.editor); window.Close(); }
            Undo.ClearAll();
            AssetDatabase.DeleteAsset(folder);
        }
    }
    private void OnGUI()
    {
        if (editor == null || string.IsNullOrEmpty(propertyName)) return;
        EventType kind = Event.current.type; GUI.changed = false;
        EditorGUIUtility.labelWidth = 190;
        MaterialProperty p = Property(editor, propertyName);
        editor.ShaderProperty(propertyRect, p, p.displayName);
        if (!string.IsNullOrEmpty(focusRequest) && kind == EventType.Repaint)
        { EditorGUI.FocusTextInControl(focusRequest); focusRequest = null; }
        changedOnLastEvent = GUI.changed;
        if (kind == EventType.Layout) ++layouts;
        if (kind == EventType.Repaint) ++repaints;
    }
    private void Paint() { SendEvent(new Event { type = EventType.Layout }); SendEvent(new Event { type = EventType.Repaint }); }
    private void Commit(int channel, string value)
    {
        Focus(); focusRequest = "NativePacked/" + propertyName + "/" + channel; Paint();
        SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.A, modifiers = EventModifiers.Control, character = 'a' });
        SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Backspace, character = '\b' });
        foreach (char c in value) SendEvent(new Event { type = EventType.KeyDown, character = c });
        SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Return, character = '\n' });
        SendEvent(new Event { type = EventType.KeyUp, keyCode = KeyCode.Return }); Paint();
    }
    private static MaterialProperty Property(MaterialEditor editor, string name) => MaterialEditor.GetMaterialProperties(editor.targets).Single(p => p.name == name);
    private static MaterialPropertyDrawer BoundDrawer(Shader shader, string property)
    {
        Type type = typeof(MaterialEditor).Assembly.GetType("UnityEditor.MaterialPropertyHandler", true);
        MethodInfo method = type.GetMethods(Members).Single(m => m.Name == "GetHandler" && m.GetParameters().Length == 2 && m.GetParameters()[0].ParameterType == typeof(Shader));
        object handler = method.Invoke(null, new object[] { shader, property });
        Need(handler != null, property + " Unity property handler exists");
        PropertyInfo getter = type.GetProperties(Members).FirstOrDefault(p => typeof(MaterialPropertyDrawer).IsAssignableFrom(p.PropertyType));
        return getter != null ? (MaterialPropertyDrawer)getter.GetValue(handler)
            : (MaterialPropertyDrawer)type.GetFields(Members).First(f => typeof(MaterialPropertyDrawer).IsAssignableFrom(f.FieldType)).GetValue(handler);
    }
    private static void CheckAnnotationScope()
    {
        foreach (var group in Cases.GroupBy(c => c.shaderPath))
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(group.Key);
            Need(shader != null, group.Key + " exists");
            var actual = Enumerable.Range(0, shader.GetPropertyCount()).Where(i => shader.GetPropertyAttributes(i)
                .Any(a => a.StartsWith("EndfieldPackedChannels(", StringComparison.Ordinal) || a.StartsWith("ZzzPackedChannels(", StringComparison.Ordinal)))
                .Select(shader.GetPropertyName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Need(actual.SequenceEqual(group.Select(c => c.property).OrderBy(n => n, StringComparer.Ordinal)), group.Key + " only intended packed properties are annotated");
        }
    }
    private static void CheckChannel(Vector4 actual, Vector4 before, int channel, float value, string label)
    {
        for (int i = 0; i < 4; ++i) Need(actual[i].Equals(i == channel ? value : before[i]), label + " preserves component " + i + " while editing " + channel);
    }
    private static string Unrelated(Material material, string except)
    {
        var text = new StringBuilder(material.renderQueue + "/" + material.enableInstancing + "/" + material.doubleSidedGI + "/" + material.globalIlluminationFlags + "/" + string.Join(",", material.shaderKeywords.OrderBy(k => k)));
        Shader shader = material.shader;
        for (int i = 0; i < shader.GetPropertyCount(); ++i)
        {
            string name = shader.GetPropertyName(i); if (name == except) continue;
            text.Append('|').Append(name).Append('=');
            switch (shader.GetPropertyType(i))
            {
                case ShaderPropertyType.Vector: text.Append(JsonUtility.ToJson(material.GetVector(name))); break;
                case ShaderPropertyType.Color: text.Append(JsonUtility.ToJson(material.GetColor(name))); break;
                case ShaderPropertyType.Texture:
                    var t = material.GetTexture(name); text.Append(t ? t.GetInstanceID() : 0).Append(JsonUtility.ToJson(material.GetTextureScale(name))).Append(JsonUtility.ToJson(material.GetTextureOffset(name))); break;
                case ShaderPropertyType.Int: text.Append(material.GetInteger(name)); break;
                default: text.Append(material.GetFloat(name).ToString("R", CultureInfo.InvariantCulture)); break;
            }
        }
        return text.ToString();
    }
    private static void Need(bool condition, string message)
    { if (!condition) throw new InvalidOperationException("Native packed channel contract: " + message); Passed.Add(message); }
}
