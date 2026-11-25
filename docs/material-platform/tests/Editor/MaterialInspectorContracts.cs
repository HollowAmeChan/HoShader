using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// Repository-level checks. Copy into a private host containing these independent packages.
public sealed class MaterialInspectorContracts : EditorWindow
{
    private ShaderGUI _gui;
    private MaterialEditor _editor;
    private Vector2 _scroll;
    private int _layouts,_paints;

    public static void RunSkin()
    {
        bool had=EditorPrefs.HasKey("HoShader.GUI.Language.English"),english=EditorPrefs.GetBool("HoShader.GUI.Language.English",false);
        try
        {
            Check(new[]{"HoShader/Skin URP","HoShader.SkinStylizedURP.Editor.SkinShaderGUI, HoShader.SkinStylizedURP.Editor","HoShader.SkinStylizedURP.Editor.SkinShaderGUI, HoShader.SkinStylizedURP.Editor","SyncMaterial","_UseFaceSdf"});
            Check(new[]{"HoShader/Eye URP","HoShader.SkinStylizedURP.Editor.EyeShaderGUI, HoShader.SkinStylizedURP.Editor","HoShader.SkinStylizedURP.Editor.EyeShaderGUI, HoShader.SkinStylizedURP.Editor","SyncMaterial","_UseHoCastShadows"});
        }
        finally {if(had)EditorPrefs.SetBool("HoShader.GUI.Language.English",english);else EditorPrefs.DeleteKey("HoShader.GUI.Language.English");}
        Debug.Log("SKIN_EYE_INSPECTOR_CONTRACTS_OK passive bilingual mixed paint, language click and Undo");
    }

    public static void Run()
    {
        string[][] cases={
            new[]{"HoShader/Effect/URP/Layered Toon","HoShader.EffectURP.Editor.EffectShaderGUI, HoShader.EffectURP.Editor","HoShader.EffectURP.Editor.EffectMaterialUtility, HoShader.EffectURP.Editor","Sync","_UseMatCap"},
            new[]{"HoShader/Fur/URP/Fuzz","HoShader.FurURP.Editor.FurUrpShaderGUI, HoShader.FurURP.Editor","HoShader.FurURP.Editor.FurMaterialUtility, HoShader.FurURP.Editor","Validate","_EnableFuzz"},
            new[]{"HoShader/Skin/URP/Skin","HoShader.SkinURP.Editor.SkinUrpShaderGUI, HoShader.SkinURP.Editor","HoShader.SkinURP.Editor.SkinMaterialUtility, HoShader.SkinURP.Editor","ValidateMaterial","_EnableRim"}
        };
        bool had=EditorPrefs.HasKey("HoShader.GUI.Language.English");
        bool english=EditorPrefs.GetBool("HoShader.GUI.Language.English",false);
        try {foreach(var entry in cases) Check(entry);}
        finally
        {
            if(had) EditorPrefs.SetBool("HoShader.GUI.Language.English",english);else EditorPrefs.DeleteKey("HoShader.GUI.Language.English");
        }
        Debug.Log("MATERIAL_INSPECTOR_CONTRACTS_OK Effect/Fur/CommercialSkin passive bilingual mixed paint and Undo");
    }

    private static void Check(string[] entry)
    {
        Shader shader=Shader.Find(entry[0]); Require(shader!=null,"shader "+entry[0]);
        var first=new Material(shader); var second=new Material(shader);
        second.SetFloat(entry[4],1-first.GetFloat(entry[4]));
        bool skin=entry[0]=="HoShader/Skin URP";
        string outlineSection="HoShader.SkinURP.Skin.Section.outline";
        bool oldOutlineOpen=SessionState.GetBool(outlineSection,false);
        if(skin) {SessionState.SetBool(outlineSection,true);first.SetFloat("_OutlineEnabled",1);second.SetFloat("_OutlineEnabled",1);}
        var window=CreateInstance<MaterialInspectorContracts>();
        try
        {
            window._gui=(ShaderGUI)Activator.CreateInstance(Type.GetType(entry[1],true));
            window.position=new Rect(0,0,520,900);window.ShowUtility();
            foreach(bool en in new[]{false,true})
            foreach(bool mixed in new[]{false,true})
            foreach(int unit in skin?new[]{0,1,2}:new[]{0})
            {
                if(skin) {first.SetFloat("_OutlineWidthMode",unit);second.SetFloat("_OutlineWidthMode",(unit+1)%3);}
                if(window._editor!=null) DestroyImmediate(window._editor);
                window._editor=(MaterialEditor)Editor.CreateEditor(mixed?new Object[]{first,second}:new Object[]{first},typeof(MaterialEditor));
                EditorPrefs.SetBool("HoShader.GUI.Language.English",en);
                // Deliberately keep a stale derived keyword. A view must not repair it.
                string keyword=entry[0].Contains("Fur")?"_FUZZ_SHELLS_OFF":entry[0].Contains("Effect")?"_EFFECT_MATCAP":entry[0]=="HoShader/Eye URP"?"_SKIN_HO_CAST_SHADOWS":entry[0]=="HoShader/Skin URP"?"_HO_GD_TENSION":"_SKIN_RIM";
                first.EnableKeyword(keyword);
                string a=EditorJsonUtility.ToJson(first),b=EditorJsonUtility.ToJson(second);
                int dirtyA=EditorUtility.GetDirtyCount(first),dirtyB=EditorUtility.GetDirtyCount(second);
                window._layouts=window._paints=0;
                window.SendEvent(new Event{type=EventType.Layout});window.SendEvent(new Event{type=EventType.Repaint});
                Require(window._layouts>0&&window._paints>0,"actual GUI events "+entry[0]);
                Require(a==EditorJsonUtility.ToJson(first)&&b==EditorJsonUtility.ToJson(second),"passive serialized state "+entry[0]);
                Require(dirtyA==EditorUtility.GetDirtyCount(first)&&dirtyB==EditorUtility.GetDirtyCount(second),"passive dirty state "+entry[0]);
            }
            EditorPrefs.SetBool("HoShader.GUI.Language.English",false);
            window._scroll=Vector2.zero;
            window.SendEvent(new Event{type=EventType.Layout});window.SendEvent(new Event{type=EventType.Repaint});
            string beforeClickA=EditorJsonUtility.ToJson(first),beforeClickB=EditorJsonUtility.ToJson(second);
            int beforeClickDirtyA=EditorUtility.GetDirtyCount(first),beforeClickDirtyB=EditorUtility.GetDirtyCount(second);
            float languageX=entry[0].Contains("Effect")?window.position.width-110:entry[0].Contains("Fur")?window.position.width-35:window.position.width-30;
            var position=new Vector2(languageX,16);
            window.SendEvent(new Event{type=EventType.MouseDown,button=0,mousePosition=position});
            window.SendEvent(new Event{type=EventType.MouseUp,button=0,mousePosition=position});
            Require(EditorPrefs.GetBool("HoShader.GUI.Language.English",false),"actual language click "+entry[0]);
            Require(beforeClickA==EditorJsonUtility.ToJson(first)&&beforeClickB==EditorJsonUtility.ToJson(second),"language click leaves material state "+entry[0]);
            Require(beforeClickDirtyA==EditorUtility.GetDirtyCount(first)&&beforeClickDirtyB==EditorUtility.GetDirtyCount(second),"language click leaves dirty state "+entry[0]);
            var sync=Type.GetType(entry[2],true).GetMethod(entry[3],BindingFlags.Public|BindingFlags.Static);
            sync.Invoke(null,new object[]{first});
            string before=EditorJsonUtility.ToJson(first);
            Undo.RecordObject(first,"Explicit component edit");first.SetFloat(entry[4],1-first.GetFloat(entry[4]));sync.Invoke(null,new object[]{first});
            Undo.FlushUndoRecordObjects();Undo.PerformUndo();
            Require(before==EditorJsonUtility.ToJson(first),"explicit edit Undo "+entry[0]);
            Debug.Log("MATERIAL_INSPECTOR_OK "+entry[0]);
        }
        finally
        {
            if(window._editor!=null) DestroyImmediate(window._editor);
            if(skin)SessionState.SetBool(outlineSection,oldOutlineOpen);
            window.Close();DestroyImmediate(first);DestroyImmediate(second);
        }
    }

    private void OnGUI()
    {
        if(_editor==null||_gui==null)return;
        using var scope=new EditorGUILayout.ScrollViewScope(_scroll);_scroll=scope.scrollPosition;
        EventType type=Event.current.type;
        _gui.OnGUI(_editor,MaterialEditor.GetMaterialProperties(_editor.targets));
        if(type==EventType.Layout)_layouts++;if(type==EventType.Repaint)_paints++;
    }
    private static void Require(bool condition,string text){if(!condition)throw new InvalidOperationException("Material UI contract: "+text);}
}
