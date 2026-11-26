using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy into a private Unity 6000.3 host Assets/Editor. This fixture does not depend on LWGUI.
public sealed class LwguiInspectorContracts : EditorWindow
{
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static int assertions;
    private MaterialEditor editor;
    private Vector2 scroll;
    private int layouts, repaints;

    private sealed class Case
    {
        public string shader, gui, edited, keyword;
        public float value;
        public bool keywordEnabled = true;
        public string[] required;
    }

    [Serializable] private sealed class Result
    {
        public string project, unity, expectedMode, startedUtc;
        public int assertions;
        public Entry[] cases;
    }

    [Serializable] private sealed class Entry
    {
        public string shader, gui, assembly, mode;
        public int layouts, repaints, editableRoutes, inlineRoutes;
        public bool mixed, passive, validation, undo;
    }

    public static void Run()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        Require(project.StartsWith(Path.GetFullPath("D:/Temp/"), StringComparison.OrdinalIgnoreCase), "private host only");
        string mode = Environment.GetEnvironmentVariable("HO_LWGUI_CONTRACTS_MODE");
        Require(mode == "LWGUI" || mode == "Fallback", "HO_LWGUI_CONTRACTS_MODE must be LWGUI or Fallback");
        string output = Environment.GetEnvironmentVariable("HO_LWGUI_CONTRACTS_OUTPUT");
        Require(!string.IsNullOrEmpty(output) && Path.IsPathRooted(output), "absolute external result path");
        Require(!File.Exists(output), "new result path preserves prior evidence");
        assertions = 0;
        var result = new Result
        {
            project = project, unity = Application.unityVersion, expectedMode = mode,
            startedUtc = DateTime.UtcNow.ToString("o")
        };
        var entries = new List<Entry>();
        RenderPipelineAsset oldDefault = GraphicsSettings.defaultRenderPipeline;
        RenderPipelineAsset oldQuality = QualitySettings.renderPipeline;
        string oldShaderPipeline = Shader.globalRenderPipeline;
        var rendererData = CreateInstance<UniversalRendererData>();
        UniversalRenderPipelineAsset pipeline = UniversalRenderPipelineAsset.Create(rendererData);
        pipeline.name = "Ho temporary Inspector contracts URP";
        try
        {
            foreach (Case item in Cases())
            {
                // Material.GetTag selects the active pipeline's SubShader, including utility guards.
                bool birp = item.shader.Contains("/BIRP/");
                GraphicsSettings.defaultRenderPipeline = birp ? null : pipeline;
                QualitySettings.renderPipeline = birp ? null : pipeline;
                // A synchronous batch method has no intervening render frame to publish this native tag.
                Shader.globalRenderPipeline = birp ? string.Empty : "UniversalPipeline";
                entries.Add(Check(item, mode));
            }
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = oldDefault;
            QualitySettings.renderPipeline = oldQuality;
            Shader.globalRenderPipeline = oldShaderPipeline;
            DestroyImmediate(pipeline); DestroyImmediate(rendererData);
        }
        result.cases = entries.ToArray();
        result.assertions = assertions;
        File.WriteAllText(output, JsonUtility.ToJson(result, true));
        Debug.Log("HO_LWGUI_INSPECTOR_CONTRACTS_OK " + mode + " shaders=" + entries.Count + " assertions=" + assertions + " output=" + output);
    }

    private static Case[] Cases() => new[]
    {
        New("Ho/Cloth/URP/Cloth", "HoShader.ClothURP.Editor.ClothShaderGUI", "_SurfaceMode", 2, "_SURFACE_TYPE_TRANSPARENT", "_BaseMap", "_BaseColor", "_Metallic", "_Smoothness", "_SurfaceMode"),
        New("Ho/Hair/URP/Hair", "HoShader.HairURP.Editor.HairShaderGUI", "_SurfaceMode", 2, "_SURFACE_TYPE_TRANSPARENT", "_BaseMap", "_BaseColor", "_SurfaceMode", "_UseEnvironmentLighting", "_UseSpecular", "_UseMatCap", "_UseRim", "_OutlineEnabled", "_UseAODarkening", "_UseLightRim"),
        New("Ho/Skin/URP/Stylized", "HoShader.SkinStylizedURP.Editor.SkinShaderGUI", "_AlphaClip", 1, "_ALPHATEST_ON", "_BaseMap", "_BaseColor", "_AlphaClip"),
        New("Ho/Skin/URP/Eye", "HoShader.SkinStylizedURP.Editor.EyeShaderGUI", "_SurfaceMode", 2, "_SURFACE_TYPE_TRANSPARENT", "_BaseMap", "_BaseColor", "_SurfaceMode"),
        New("Ho/Environment/URP/Lit", "HoShader.EnvironmentURP.Editor.EnvironmentShaderGUI", "_Surface", 1, "_SURFACE_TYPE_TRANSPARENT", "_BaseMap", "_BaseColor", "_Surface", "_Blend", "_QueueControl"),
        New("Ho/Effect/URP/Layered Toon", "HoShader.EffectURP.Editor.EffectShaderGUI", "_Layer2Enabled", 1, "_EFFECT_LAYER2", "_MainTex", "_Color", "_RenderMode", "_UseShadow"),
        New("Ho/Fur/URP/Fuzz", "HoShader.FurURP.Editor.FurUrpShaderGUI", "_EnableFuzz", 0, "_FUZZ_SHELLS_OFF", "_BaseMap", "_BaseColor", "_EnableFuzz"),
        New("Ho/Skin/URP/Commercial", "HoShader.SkinURP.Editor.SkinUrpShaderGUI", "_AlphaClip", 1, "_ALPHATEST_ON", "_BaseMap", "_BaseColor", "_AlphaClip"),
        New("Ho/Environment/URP/Sky/Sphere", "HoShader.EnvironmentURP.Editor.EnvironmentSkyShaderGUI", "_HdrExposure", 2, null, "_HdrTex", "_HdrExposure", "_Top", "_UseHdr"),
        New("Ho/Environment/URP/Sky/Gradient", "HoShader.EnvironmentURP.Editor.EnvironmentSkyShaderGUI", "_Exposure", 2, null, "_Top", "_Bottom", "_Exposure"),
        New("Ho/Environment/URP/Sky/Cubemap", "HoShader.EnvironmentURP.Editor.EnvironmentSkyShaderGUI", "_Exposure", 2, null, "_Tex", "_Tint", "_Exposure"),
        New("Ho/Environment/URP/Sky/6 Sided", "HoShader.EnvironmentURP.Editor.EnvironmentSkyShaderGUI", "_Exposure", 2, null, "_FrontTex", "_BackTex", "_Tint", "_Exposure"),
        New("Ho/Effect/BIRP/Layered Toon", "HoShader.EffectBIRP.Editor.EffectShaderGUI", "_Layer2Enabled", 1, "_EFFECT_LAYER2", "_MainTex", "_Color", "_RenderMode", "_UseShadow")
    };

    private static Case New(string shader, string gui, string edited, float value, string keyword, params string[] required) =>
        new Case { shader = shader, gui = gui, edited = edited, value = value, keyword = keyword, required = required };

    private static Entry Check(Case item, string expectedMode)
    {
        Type[] candidates = TypeCache.GetTypesDerivedFrom<ShaderGUI>().Where(type => type.FullName == item.gui).ToArray();
        Require(candidates.Length == 1, item.shader + " has exactly one active GUI type, got " + candidates.Length);
        Type type = candidates[0];
        bool usesLwgui = IsLwgui(type);
        Require(usesLwgui == (expectedMode == "LWGUI"), item.shader + " expected GUI mode " + expectedMode);
        string assetPath = ShaderPath(item.shader);
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(assetPath);
        Require(shader != null, item.shader + " installed at " + assetPath);
        string shaderErrors = string.Join(" | ", ShaderUtil.GetShaderMessages(shader).Select(message => "line " + message.line + ": " + message.message));
        Require(!ShaderUtil.ShaderHasError(shader), item.shader + " has no shader import errors: " + shaderErrors);
        Require(shader.name == item.shader, item.shader + " imported with stable name, actual=" + shader.name + " diagnostics=" + shaderErrors);
        var first = new Material(shader) { name = "Ho Inspector Contract A" };
        var second = new Material(shader) { name = "Ho Inspector Contract B" };
        UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(first, true);
        UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(second, true);
        var window = CreateInstance<LwguiInspectorContracts>();
        var errors = new List<string>();
        Application.LogCallback capture = (message, stack, kind) =>
        {
            bool drawerWarning = kind == LogType.Warning && message.IndexOf("drawer", StringComparison.OrdinalIgnoreCase) >= 0
                && (message.IndexOf("fail", StringComparison.OrdinalIgnoreCase) >= 0 || message.IndexOf("could not", StringComparison.OrdinalIgnoreCase) >= 0 || message.IndexOf("exception", StringComparison.OrdinalIgnoreCase) >= 0);
            if (kind == LogType.Error || kind == LogType.Exception || kind == LogType.Assert || drawerWarning) errors.Add(message + "\n" + stack);
        };
        Application.logMessageReceived += capture;
        var entry = new Entry { shader = item.shader, gui = item.gui, assembly = type.Assembly.GetName().Name, mode = expectedMode };
        try
        {
            var initialGui = (ShaderGUI)Activator.CreateInstance(type);
            initialGui.ValidateMaterial(first);
            initialGui.ValidateMaterial(second);
            window.position = new Rect(0, 0, 760, 940);
            window.ShowUtility();
            foreach (bool mixed in new[] { false, true })
            {
                if (mixed)
                {
                    // Keep the edited feature mixed without introducing deliberately stale derived state.
                    second.SetFloat(item.edited, Different(second.GetFloat(item.edited), item.value));
                    initialGui.ValidateMaterial(second);
                    string color = item.required.FirstOrDefault(name => shader.FindPropertyIndex(name) >= 0 && shader.GetPropertyType(shader.FindPropertyIndex(name)) == UnityEngine.Rendering.ShaderPropertyType.Color);
                    if (color != null) second.SetColor(color, new Color(.21f, .43f, .67f, .81f));
                }
                if (window.editor != null) DestroyImmediate(window.editor);
                window.editor = (MaterialEditor)UnityEditor.Editor.CreateEditor(mixed ? new Object[] { first, second } : new Object[] { first }, typeof(MaterialEditor));
                Require(window.editor.isVisible, item.shader + " native MaterialEditor is expanded");
                // First paints initialize MaterialEditor and LWGUI's deferred metadata/drawer validation.
                window.Paint(3);
                Require(window.editor.customShaderGUI != null && window.editor.customShaderGUI.GetType() == type,
                    item.shader + " native MaterialEditor owns the active GUI");
                ExpandGroups(window.editor.customShaderGUI);
                window.Paint(2);
                MaterialProperty[] props = MaterialEditor.GetMaterialProperties(window.editor.targets);
                foreach (string name in item.required)
                {
                    MaterialProperty prop = props.SingleOrDefault(value => value.name == name);
                    Require(prop != null, item.shader + " required field exists " + name);
                    Require((prop.flags & MaterialProperty.PropFlags.HideInInspector) == 0, item.shader + " field remains reachable without LWGUI " + name);
                }
                int inline;
                int routes = CheckEditableRoutes(window.editor, props, usesLwgui, item.shader, out inline);
                entry.editableRoutes = Math.Max(entry.editableRoutes, routes);
                entry.inlineRoutes = Math.Max(entry.inlineRoutes, inline);
                string beforeA = EditorJsonUtility.ToJson(first), beforeB = EditorJsonUtility.ToJson(second);
                int dirtyA = EditorUtility.GetDirtyCount(first), dirtyB = EditorUtility.GetDirtyCount(second);
                window.Paint(3);
                Require(beforeA == EditorJsonUtility.ToJson(first) && beforeB == EditorJsonUtility.ToJson(second), item.shader + " passive repaint preserves serialized materials mixed=" + mixed);
                Require(dirtyA == EditorUtility.GetDirtyCount(first) && dirtyB == EditorUtility.GetDirtyCount(second), item.shader + " passive repaint preserves dirty counts mixed=" + mixed);
                entry.layouts += window.layouts; entry.repaints += window.repaints;
                Require(window.layouts > 0 && window.repaints > 0, item.shader + " real Layout and Repaint events");
                entry.mixed |= mixed;
            }
            entry.passive = true;
            // An explicit grouped edit must keep derived material state in the same Undo transaction.
            ShaderGUI gui = window.editor.customShaderGUI;
            gui.ValidateMaterial(first); gui.ValidateMaterial(second);
            window.Paint(2);
            string undoA = EditorJsonUtility.ToJson(first), undoB = EditorJsonUtility.ToJson(second);
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Ho LWGUI contract multi-material edit");
            Undo.RecordObjects(new Object[] { first, second }, "Ho LWGUI contract multi-material edit");
            MaterialProperty edited = MaterialEditor.GetMaterialProperties(window.editor.targets).Single(prop => prop.name == item.edited);
            edited.floatValue = item.value;
            foreach (Material material in new[] { first, second }) gui.ValidateMaterial(material);
            foreach (Material material in new[] { first, second })
            {
                Require(material.GetFloat(item.edited) == item.value, item.shader + " explicit multi edit applied");
                if (item.keyword != null) Require(material.IsKeywordEnabled(item.keyword) == item.keywordEnabled,
                    item.shader + " derived keyword synchronized " + item.keyword + " edited=" + material.GetFloat(item.edited)
                    + " supported=" + material.shader.isSupported + " furTag=" + material.GetTag("HoShaderFurProfile", false)
                    + " activePipeline=" + (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null ? "Built-in" : UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline.name)
                    + " keywords=" + string.Join(",", material.shaderKeywords));
            }
            Undo.FlushUndoRecordObjects();
            Undo.CollapseUndoOperations(undoGroup);
            Undo.PerformUndo();
            Require(undoA == EditorJsonUtility.ToJson(first) && undoB == EditorJsonUtility.ToJson(second), item.shader + " one Undo restores both complete serialized material states");
            entry.validation = true; entry.undo = true;
            Require(errors.Count == 0, item.shader + " no Inspector errors: " + string.Join("\n", errors));
            Debug.Log("HO_LWGUI_INSPECTOR_CASE_OK " + expectedMode + " " + item.shader + " editableRoutes=" + entry.editableRoutes + " inline=" + entry.inlineRoutes);
            return entry;
        }
        finally
        {
            Application.logMessageReceived -= capture;
            if (window.editor != null) DestroyImmediate(window.editor);
            window.Close();
            DestroyImmediate(first); DestroyImmediate(second);
        }
    }

    private static int CheckEditableRoutes(MaterialEditor editor, MaterialProperty[] props, bool lwgui, string shader, out int inline)
    {
        inline = 0;
        int routes = 0;
        object metadata = GetMetadata(editor.customShaderGUI);
        var staticData = new Dictionary<string, object>();
        if (lwgui)
        {
            Require(metadata != null, shader + " LWGUI metadata initialized by native Inspector");
            foreach (MaterialProperty prop in props) staticData[prop.name] = Invoke(metadata, "GetPropStaticData", prop.name);
            CheckGroupBoundaries(staticData, shader);
        }
        foreach (MaterialProperty prop in props)
        {
            if ((prop.flags & MaterialProperty.PropFlags.HideInInspector) != 0) continue;
            routes++;
            if (!lwgui)
            {
                Require(editor.GetPropertyHeight(prop, prop.displayName) > 0, shader + " native fallback draws " + prop.name);
                continue;
            }
            object data = staticData[prop.name];
            Require(data != null, shader + " LWGUI route exists " + prop.name);
            if ((bool)Field(data, "isHidden"))
            {
                bool paired = staticData.Values.Any(owner => owner != null && !(bool)Field(owner, "isHidden") && Contains(Field(owner, "extraPropNames"), prop.name));
                Require(paired, shader + " hidden editable property is attached to a visible owner " + prop.name);
                inline++;
            }
            string group = (string)Field(data, "groupName");
            if (!string.IsNullOrEmpty(group) && !(bool)Field(data, "isMain"))
            {
                object parent = Field(data, "parent");
                Require(parent != null, shader + " sub-property has a resolvable group " + prop.name);
                Require((string)Field(parent, "groupName") == group, shader + " sub-property belongs to its exact group " + prop.name);
                Require(string.IsNullOrEmpty((string)Field(data, "conditionalDisplayKeyword")), shader + " no accidental keyword suffix from prefix-based grouping " + prop.name);
            }
        }
        Require(routes > 0, shader + " has editable fields");
        return routes;
    }

    private static void CheckGroupBoundaries(Dictionary<string, object> properties, string shader)
    {
        string[] groups = properties.Values.Where(data => data != null && (bool)Field(data, "isMain"))
            .Select(data => (string)Field(data, "groupName")).Where(group => !string.IsNullOrEmpty(group)).ToArray();
        Require(groups.Length > 0, shader + " declares LWGUI groups");
        Require(groups.Distinct(StringComparer.Ordinal).Count() == groups.Length, shader + " main group ids are unique");
        for (int i = 0; i < groups.Length; i++)
            for (int j = i + 1; j < groups.Length; j++)
                Require(!groups[i].StartsWith(groups[j], StringComparison.Ordinal) && !groups[j].StartsWith(groups[i], StringComparison.Ordinal),
                    shader + " group ids cannot capture each other's Sub fields: " + groups[i] + " / " + groups[j]);
    }

    private static void ExpandGroups(ShaderGUI gui)
    {
        object metadata = GetMetadata(gui);
        if (metadata == null) return;
        object shaderData = Field(metadata, "perShaderData");
        var fields = (IDictionary)Field(shaderData, "propStaticDatas");
        foreach (object data in fields.Values) data.GetType().GetField("isExpanding", Members).SetValue(data, true);
    }

    private static object GetMetadata(ShaderGUI gui)
    {
        for (Type type = gui.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField("metaDatas", Members | BindingFlags.DeclaredOnly);
            if (field != null) return field.GetValue(gui);
        }
        return null;
    }

    private static object Field(object target, string name) => target.GetType().GetField(name, Members).GetValue(target);
    private static object Invoke(object target, string name, string value) => target.GetType().GetMethod(name, new[] { typeof(string) }).Invoke(target, new object[] { value });
    private static bool Contains(object values, string name) => ((IEnumerable)values).Cast<object>().Any(value => (string)value == name);
    private static string ShaderPath(string shader) => shader switch
    {
        "Ho/Cloth/URP/Cloth" => "Packages/com.hoshader.cloth-urp/Runtime/Shaders/Cloth.shader",
        "Ho/Hair/URP/Hair" => "Packages/com.hoshader.hair-urp/Runtime/Shaders/Hair.shader",
        "Ho/Skin/URP/Stylized" => "Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/Skin.shader",
        "Ho/Skin/URP/Eye" => "Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/Eye.shader",
        "Ho/Environment/URP/Lit" => "Packages/com.hoshader.environment-urp/Runtime/Shaders/Environment.shader",
        "Ho/Effect/URP/Layered Toon" => "Packages/com.hoshader.effect-urp/Runtime/Shaders/EffectToon.shader",
        "Ho/Fur/URP/Fuzz" => "Packages/com.hoshader.fur-urp/Runtime/Shaders/FuzzUrp.shader",
        "Ho/Skin/URP/Commercial" => "Packages/com.hoshader.skin-urp/Runtime/Shaders/SkinUrp.shader",
        "Ho/Environment/URP/Sky/Sphere" => "Packages/com.hoshader.environment-urp/Runtime/Sky/EnvironmentSkySphere.shader",
        "Ho/Environment/URP/Sky/Gradient" => "Packages/com.hoshader.environment-urp/Runtime/Sky/EnvironmentGradientSky.shader",
        "Ho/Environment/URP/Sky/Cubemap" => "Packages/com.hoshader.environment-urp/Runtime/Sky/EnvironmentCubemapSky.shader",
        "Ho/Environment/URP/Sky/6 Sided" => "Packages/com.hoshader.environment-urp/Runtime/Sky/EnvironmentSixSidedSky.shader",
        "Ho/Effect/BIRP/Layered Toon" => "Packages/com.hoshader.effect-birp/Runtime/Shaders/EffectToon.shader",
        _ => throw new ArgumentException("Unknown shader fixture " + shader)
    };
    private static bool IsLwgui(Type type) { for (; type != null; type = type.BaseType) if (type.FullName == "LWGUI.LWGUI") return true; return false; }
    private static float Different(float current, float desired) => current == desired ? (desired > .5f ? 0f : 1f) : desired;
    private static void Require(bool condition, string message) { assertions++; if (!condition) throw new InvalidOperationException("LWGUI Inspector contract: " + message); }

    private void Paint(int count)
    {
        layouts = repaints = 0;
        for (int i = 0; i < count; i++)
        {
            SendEvent(new Event { type = EventType.Layout });
            SendEvent(new Event { type = EventType.Repaint });
        }
    }

    private void OnGUI()
    {
        if (editor == null) return;
        using (var view = new EditorGUILayout.ScrollViewScope(scroll))
        {
            scroll = view.scrollPosition;
            EventType kind = Event.current.type;
            using (new EditorGUILayout.VerticalScope()) editor.OnInspectorGUI();
            if (kind == EventType.Layout) layouts++;
            if (kind == EventType.Repaint) repaints++;
        }
    }
}
