using System;
using System.IO;
using System.Linq;
using System.Reflection;
using LWGUI;
using LWGUI.LwguiGradientEditor;
using LWGUI.Runtime.LwguiGradient;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// A file-policy override exercises the real Edit button without a modal native dialog.
public sealed class EditableCopyFixtureDrawer : ShadowRampDrawer
{
    public static string NextPath;
    public static int PathRequests, Draws;
    public static Rect Position;
    public EditableCopyFixtureDrawer(string group) : base(group, "RGB", "Endpoints") { }
    protected override string PickPath(string name, MaterialProperty property) { ++PathRequests; return NextPath; }
    public override void DrawProp(Rect rect, MaterialProperty property, GUIContent label, MaterialEditor editor)
    {
        Position = rect;
        ++Draws;
        base.DrawProp(rect, property, label, editor);
    }
}

public sealed class ShadowRampEditabilityChecks : EditorWindow
{
    private MaterialEditor inspector;
    private UnityEditor.Editor assetInspector;
    private static int assertions;
    private static float maximumSampleError;
    private static void Check(bool value, string message)
    {
        ++assertions;
        if (!value) throw new InvalidOperationException("SHADOW_RAMP_EDITABILITY: " + message);
    }
    private static float Error(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r-b.r), Mathf.Abs(a.g-b.g), Mathf.Abs(a.b-b.b), Mathf.Abs(a.a-b.a));
    private static string Hash(string path)
    {
        if (path.StartsWith("Packages/", StringComparison.Ordinal))
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(path);
            path = Path.Combine(package.resolvedPath, path.Substring(package.assetPath.Length).TrimStart('/'));
        }
        return BitConverter.ToString(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(path)));
    }
    private static string Snapshot(Material material) => EditorJsonUtility.ToJson(material);
    private static Texture2D Texture(string path, Color[] pixels, string name = "Raw linear ramp")
    {
        var texture = new Texture2D(pixels.Length, 1, TextureFormat.RGBAFloat, false, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        texture.SetPixels(pixels);
        texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        // Main-asset creation can initialise its name from the filename. Restore the
        // explicit semantic marker after creation, as the production LUT baker does.
        texture.name = name;
        EditorUtility.SetDirty(texture);
        AssetDatabase.SaveAssetIfDirty(texture);
        return texture;
    }
    private static void Samples(Texture2D texture, ShadowRampSampling sampling, int[] expectedLengths)
    {
        var gradient = ShadowRampStorage.FromTexture(texture, sampling);
        for (int c = 0; c < 4; ++c) Check(gradient.rawCurves[c].length == expectedLengths[c], "only necessary exact handles, channel " + c + " " + sampling);
        for (int x = 0; x < texture.width; ++x)
        {
            float t = sampling == ShadowRampSampling.Centers ? (x + .5f) / texture.width : x / (float)(texture.width - 1);
            float delta = Error(gradient.Evaluate(t), texture.GetPixel(x, 0));
            maximumSampleError = Mathf.Max(maximumSampleError, delta);
            Check(delta < .000002f, "texel reconstruction within measured float roundoff " + sampling + " " + x);
        }
    }
    public static void Run()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        Check(project.Replace('\\', '/').StartsWith("D:/Temp/", StringComparison.OrdinalIgnoreCase), "disposable host only");
        string report = Environment.GetEnvironmentVariable("HO_SHADOW_RAMP_EDITABILITY_REPORT");
        Check(!string.IsNullOrEmpty(report) && Path.IsPathRooted(report) && !File.Exists(report), "fresh external report");
        string folder = "Assets/__ShadowRampEditability_" + Guid.NewGuid().ToString("N");
        AssetDatabase.CreateFolder("Assets", Path.GetFileName(folder));
        ShadowRampEditabilityChecks window = null;
        Material material = null;
        try
        {
            var constant = Texture(folder + "/constant.asset", Enumerable.Repeat(new Color(.25f,.5f,2f,1f), 1024).ToArray());
            var linear = Texture(folder + "/linear.asset", Enumerable.Range(0,17).Select(x => new Color(x/16f,.25f,1-x/16f,.75f)).ToArray());
            var bent = Texture(folder + "/bent.asset", Enumerable.Range(0,17).Select(x => new Color(x<=8?x/8f:(16-x)/8f,.25f,x<5?0:1,x/16f)).ToArray());
            foreach (var sampling in new[] { ShadowRampSampling.Centers, ShadowRampSampling.Endpoints })
            {
                Samples(constant, sampling, new[] {2,2,2,2});
                Samples(linear, sampling, new[] {2,2,2,2});
                Samples(bent, sampling, new[] {3,2,4,2});
            }
            Check(!ShadowRampStorage.CanEdit(linear), "unowned texture stays immutable");
            string originalHash = Hash(folder + "/linear.asset"), originalMeta = Hash(folder + "/linear.asset.meta");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/ShadowRampEditabilityFixture.shader");
            Check(shader && !ShaderUtil.ShaderHasError(shader), "actual fixture shader imports");
            material = new Material(shader);
            material.SetTexture("_Ramp", linear);
            window = CreateInstance<ShadowRampEditabilityChecks>();
            window.inspector = (MaterialEditor)Editor.CreateEditor(material);
            UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(material, true);
            window.position = new Rect(20,20,850,650);
            window.ShowUtility();
            window.Paint();
            var gui = window.inspector.customShaderGUI as LWGUI.LWGUI;
            Check(gui != null && gui.metaDatas != null, "actual LWGUI Inspector");
            foreach (var item in gui.metaDatas.perShaderData.propStaticDatas.Values) item.isExpanding = true;
            window.Paint();
            Check(EditableCopyFixtureDrawer.Draws > 0, "actual subclassable shadow ramp control draws");
            EditorUtility.ClearDirty(material);
            string originalMaterial = Snapshot(material);
            EditableCopyFixtureDrawer.NextPath = null;
            int requests = EditableCopyFixtureDrawer.PathRequests;
            window.ClickEdit();
            Check(EditableCopyFixtureDrawer.PathRequests == requests + 1, "read-only Edit offers editable copy");
            Check(material.GetTexture("_Ramp") == linear && Snapshot(material) == originalMaterial, "cancelling preserves material and binding");
            Check(!EditorUtility.IsDirty(material), "cancelling leaves material clean");
            Check(!LwguiGradientWindow.visible, "cancel never opens editable window on immutable source");
            EditableCopyFixtureDrawer.NextPath = folder + "/editable.asset";
            Undo.IncrementCurrentGroup();
            int bindingGroup = Undo.GetCurrentGroup();
            window.ClickEdit();
            var copied = AssetDatabase.LoadAssetAtPath<LwguiShadowRampAsset>(EditableCopyFixtureDrawer.NextPath);
            Check(copied && copied.ResponseEncoding == ShadowRampResponseEncoding.Color, "Edit creates native colour curve owner");
            Check(material.GetTexture("_Ramp") == copied.LookupTexture && ShadowRampStorage.CanEdit(copied.LookupTexture), "copy is bound and writable");
            Check(LwguiGradientWindow.visible, "same Edit click opens curve editor");
            Check(copied.ReadGradient().rawCurves[0].length == 2, "editable copy has usable compact handles");
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            LwguiGradientWindow.instance.lwguiGradient.rawCurves[0] = AnimationCurve.Linear(0,.125f,1,.875f);
            typeof(LwguiGradientWindow).GetMethod("SendChangedEvent", BindingFlags.NonPublic|BindingFlags.Instance).Invoke(LwguiGradientWindow.instance,new object[]{false});
            window.Paint();
            Check(Mathf.Abs(copied.LookupTexture.GetPixel(0,0).r-.125f)<.001f && ShadowRampStorage.IsDirty(copied.LookupTexture), "actual editor change event rebakes assigned LUT");
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            Check(Mathf.Abs(copied.LookupTexture.GetPixel(0,0).r)<.001f, "Undo restores curve and LUT");
            Undo.PerformRedo();
            Check(Mathf.Abs(copied.LookupTexture.GetPixel(0,0).r-.125f)<.001f, "Redo restores edited curve and LUT");
            ShadowRampStorage.Save(copied.LookupTexture);
            Check(!ShadowRampStorage.IsDirty(copied.LookupTexture), "explicit save accepts edited gradient");
            Check(Hash(folder + "/linear.asset")==originalHash && Hash(folder + "/linear.asset.meta")==originalMeta, "source pixels/meta unchanged after editing copy");
            LwguiGradientWindow.CloseWindow();
            Undo.RevertAllDownToGroup(bindingGroup);
            Check(material.GetTexture("_Ramp") == linear, "Undo copy assignment restores original binding");
            var weights = Texture(folder + "/weights.asset", Enumerable.Repeat(Color.white,16).ToArray(),LwguiShadowRampAsset.WeightTextureName);
            var persistedWeights = AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/weights.asset");
            Check(persistedWeights == weights && persistedWeights.name == LwguiShadowRampAsset.WeightTextureName
                && ShadowRampStorage.GetEncoding(persistedWeights) == ShadowRampResponseEncoding.Weights,
                "raw marker fixture retains its requested name and encoding after asset creation/save");
            var clone = ShadowRampStorage.Clone(persistedWeights,folder + "/weights-copy.asset",ShadowRampSampling.Centers);
            Check(clone.ResponseEncoding==ShadowRampResponseEncoding.Weights && clone.Sampling==ShadowRampSampling.Endpoints,"generic clone preserves legacy weight semantics");
            var preset = AssetDatabase.LoadAssetAtPath<Texture2D>("Packages/com.hoshader.cloth-urp/Runtime/Ramps/ShadowRamp-Neutral.asset");
            if (!preset) preset = AssetDatabase.LoadAllAssetsAtPath("Packages/com.hoshader.cloth-urp/Runtime/Ramps/ShadowRamp-Neutral.asset").OfType<Texture2D>().FirstOrDefault();
            Check(preset && !ShadowRampStorage.CanEdit(preset), "real package preset is immutable");
            string packagePath = AssetDatabase.GetAssetPath(preset);
            string packageHash = Hash(packagePath), packageMeta = Hash(packagePath + ".meta");
            if (ShadowRampStorage.TryGetSource(preset,out var owner) && owner.Owner is LwguiShadowRampAsset native)
            {
                EditorUtility.ClearDirty(native);
                native.Bake();
                Check(!EditorUtility.IsDirty(native), "native package preset never dirtied by Bake");
                window.assetInspector = UnityEditor.Editor.CreateEditor(native);
                window.Paint();
                Check(!EditorUtility.IsDirty(native), "direct package curve Inspector remains passive and read-only");
                DestroyImmediate(window.assetInspector);
                window.assetInspector = null;
            }
            var presetClone = ShadowRampStorage.Clone(preset,folder + "/preset-copy.asset",ShadowRampSampling.Centers);
            Check(ShadowRampStorage.CanEdit(presetClone.LookupTexture), "package preset clones into editable asset");
            Check(Hash(packagePath)==packageHash && Hash(packagePath+".meta")==packageMeta,"package preset bytes/meta unchanged");
            File.WriteAllText(report,"{\"passed\":true,\"assertions\":"+assertions+",\"maximumSampleError\":"+maximumSampleError.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+",\"actualEditCopyClicks\":2}");
            Debug.Log("SHADOW_RAMP_EDITABILITY_OK assertions="+assertions+" maxError="+maximumSampleError);
        }
        finally
        {
            LwguiGradientWindow.CloseWindow();
            if(window) { if(window.assetInspector) DestroyImmediate(window.assetInspector); if(window.inspector) DestroyImmediate(window.inspector); window.Close(); }
            if(material) DestroyImmediate(material);
            AssetDatabase.DeleteAsset(folder);
        }
    }
    private void Paint()
    {
        for(int i=0;i<3;++i) { SendEvent(new Event{type=EventType.Layout}); SendEvent(new Event{type=EventType.Repaint}); }
    }
    private void ClickEdit()
    {
        var rect = EditableCopyFixtureDrawer.Position;
        rect.yMin = rect.yMax - EditorGUIUtility.singleLineHeight;
        rect = MaterialEditor.GetRectAfterLabelWidth(rect);
        var point = new Vector2(rect.x + rect.width*.1f,rect.center.y);
        SendEvent(new Event{type=EventType.MouseDown,button=0,mousePosition=point});
        SendEvent(new Event{type=EventType.MouseUp,button=0,mousePosition=point});
        Paint();
    }
    private void OnGUI() { if(assetInspector) assetInspector.OnInspectorGUI(); else if(inspector) inspector.OnInspectorGUI(); }
}
