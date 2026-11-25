using System;
using System.Reflection;
using HoShader.ClothURP.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class ClothInspectorChecks : EditorWindow
{
    private readonly ClothShaderGUI _gui = new ClothShaderGUI();
    private Material _first, _second;
    private MaterialEditor _editor;
    private int _layouts, _paints;
    private Vector2 _scroll;

    public static void Run()
    {
        bool had = EditorPrefs.HasKey(ClothShaderGUI.LanguagePreference);
        bool language = EditorPrefs.GetBool(ClothShaderGUI.LanguagePreference, false);
        var window = CreateInstance<ClothInspectorChecks>();
        try
        {
            window.position = new Rect(0,0,510,900); window.ShowUtility();
            var shader = Shader.Find("HoShader/Cloth URP");
            window._first = new Material(shader); window._second = new Material(shader);
            window._first.SetFloat("_SurfaceMode",1); window._second.SetFloat("_SurfaceMode",2);
            window._second.SetFloat("_PBRInputMode",1); window._second.SetFloat("_QueueControl",1);
            window._second.renderQueue = 3127; window._second.SetFloat("_Metallic",.7f);
            string[] ids = (string[])typeof(ClothShaderGUI).GetField("GroupIds",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
            foreach (string id in ids) SessionState.SetBool("HoShader.ClothURP.GUI."+shader.name+"."+id,true);
            foreach (bool english in new[] {false,true})
            foreach (bool mixed in new[] {false,true})
            {
                if(window._editor != null) DestroyImmediate(window._editor);
                window._editor = (MaterialEditor)Editor.CreateEditor(mixed ? new Object[] {window._first,window._second} : new Object[] {window._first},typeof(MaterialEditor));
                EditorPrefs.SetBool(ClothShaderGUI.LanguagePreference,english);
                string beforeA=EditorJsonUtility.ToJson(window._first), beforeB=EditorJsonUtility.ToJson(window._second);
                int dirtyA=EditorUtility.GetDirtyCount(window._first),dirtyB=EditorUtility.GetDirtyCount(window._second);
                window._layouts=window._paints=0;
                window.SendEvent(new Event {type=EventType.Layout}); window.SendEvent(new Event {type=EventType.Repaint});
                Require(window._layouts>0 && window._paints>0,"actual GUI events");
                Require(beforeA==EditorJsonUtility.ToJson(window._first) && beforeB==EditorJsonUtility.ToJson(window._second),"passive GUI leaves serialized data untouched");
                Require(dirtyA==EditorUtility.GetDirtyCount(window._first) && dirtyB==EditorUtility.GetDirtyCount(window._second),"passive GUI leaves dirty state untouched");
            }
            // Explicit edits register one undo before synchronizing all derived state.
            ClothShaderGUI.SyncMaterial(window._first);
            string before=EditorJsonUtility.ToJson(window._first);
            Undo.RecordObject(window._first,"Cloth surface edit");
            window._first.SetFloat("_SurfaceMode",2); window._first.SetFloat("_UseHoOIT",1);
            ClothShaderGUI.SyncMaterial(window._first); Undo.FlushUndoRecordObjects(); Undo.PerformUndo();
            Require(before==EditorJsonUtility.ToJson(window._first),"Undo restores surface and derived states");
            CheckSaveReload(window._second);
            Debug.Log("CLOTH_INSPECTOR_CHECKS_OK bilingual/mixed passive paint + explicit edit Undo + save/reload");
        }
        finally
        {
            if(had) EditorPrefs.SetBool(ClothShaderGUI.LanguagePreference,language); else EditorPrefs.DeleteKey(ClothShaderGUI.LanguagePreference);
            if(window._editor!=null) DestroyImmediate(window._editor);
            if(window._first!=null) DestroyImmediate(window._first);
            if(window._second!=null) DestroyImmediate(window._second);
            window.Close();
        }
    }
    private static void CheckSaveReload(Material source)
    {
        if(!AssetDatabase.IsValidFolder("Assets/ClothChecksScratch")) AssetDatabase.CreateFolder("Assets","ClothChecksScratch");
        string path=AssetDatabase.GenerateUniqueAssetPath("Assets/ClothChecksScratch/Roundtrip.mat");
        string texturePath=AssetDatabase.GenerateUniqueAssetPath("Assets/ClothChecksScratch/RoundtripTexture.asset");
        var texture=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true); texture.SetPixel(0,0,Color.white); texture.Apply();
        AssetDatabase.CreateAsset(texture,texturePath);
        var saved=new Material(source);
        saved.SetTexture("_MetallicGlossMap",texture); saved.SetFloat("_HoTesionEnabled",1);
        ClothShaderGUI.SyncMaterial(saved);
        AssetDatabase.CreateAsset(saved,path); AssetDatabase.SaveAssets();
        try
        {
            Resources.UnloadAsset(saved);
            var loaded=AssetDatabase.LoadAssetAtPath<Material>(path);
            Require(loaded!=null&&loaded.shader.name=="HoShader/Cloth URP","saved shader reference");
            Require(loaded.renderQueue==3127&&loaded.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")&&loaded.IsKeywordEnabled("_HO_GD_TENSION"),"saved queue and keywords");
            Require(loaded.GetVector("_PBRMapFlags").y==1&&loaded.GetTexture("_MetallicGlossMap")!=null,"saved texture assignment and derived flag");
        }
        finally {AssetDatabase.DeleteAsset(path);AssetDatabase.DeleteAsset(texturePath);}
    }
    private void OnGUI()
    {
        if(_editor==null) return;
        using var scroll = new EditorGUILayout.ScrollViewScope(_scroll);
        _scroll = scroll.scrollPosition;
        EventType type=Event.current.type;
        _gui.OnGUI(_editor,MaterialEditor.GetMaterialProperties(_editor.targets));
        if(type==EventType.Layout) _layouts++;
        if(type==EventType.Repaint) _paints++;
    }
    private static void Require(bool condition,string message) { if(!condition) throw new InvalidOperationException("Cloth Inspector: "+message); }
}

public static class ClothReadbackChecks
{
    public static void Run()
    {
        ClothSurfaceReadback.Run();
        ClothForwardReadback.Run();
        ClothOutlineReadback.Run();
        ClothInspectorChecks.Run();
        Debug.Log("CLOTH_READBACK_CHECKS_OK");
    }
}

public static class ClothValidation
{
    public static void Run()
    {
        ClothPackageChecks.Run();
        ClothAdvancedChecks.Run();
        Debug.Log("CLOTH_VALIDATION_OK");
    }
}
