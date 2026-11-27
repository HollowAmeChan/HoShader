using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using LWGUI;
using Object = UnityEngine.Object;

// Copy to Assets/Editor in a disposable host with Cloth, Hair, Skin and LWGUI.
// No scene/material assets or menu tools are created by this entry point.
public static class ClipboardStateChecks
{
    [Serializable] sealed class Report { public string unity, error; public bool passed; public int assertions; public List<string> checks = new(); }
    static Report report;
    static readonly List<Object> owned = new();
    static void Need(bool ok, string message) { report.assertions++; if (!ok) throw new InvalidOperationException("LWGUI_CLIPBOARD: " + message); }
    static T Own<T>(T value) where T:Object { owned.Add(value); return value; }
    static Material Make(string shader) { var value=Shader.Find(shader);Need(value,"shader installed " + shader);return Own(new Material(value)); }
    static MaterialProperty Prop(Material material,string name) => MaterialEditor.GetMaterialProperties(new Object[]{material}).Single(p=>p.name==name);
    static MaterialEditor EditorFor(params Material[] materials) => Own((MaterialEditor)Editor.CreateEditor(materials.Cast<Object>().ToArray()));
    static PropertyStaticData Row(string name) => new PropertyStaticData{name=name};
    static PropertyStaticData Scope(Shader shader,string root)
    {
        var result=new PropertyStaticData{name=root,isMain=true};
        int index=shader.FindPropertyIndex(root);Need(index>=0,"scope header " + root);
        string main=shader.GetPropertyAttributes(index).Single(a=>a.StartsWith("Main("));
        string group=main.Substring(5).Split(',')[0].Trim();
        for(int i=0;i<shader.GetPropertyCount();i++)
        {
            if(i==index)continue;
            foreach(string attribute in shader.GetPropertyAttributes(i))
            {
                int open=attribute.IndexOf('(');if(open<0)continue;
                string kind=attribute.Substring(0,open);
                if(!(kind.StartsWith("Sub")||kind=="Tex"||kind=="ShadowRamp"||kind=="PackedVector"))continue;
                if(attribute.Substring(open+1).Split(',')[0].Trim().TrimEnd(')')!=group)continue;
                result.children.Add(Row(shader.GetPropertyName(i)));break;
            }
        }
        return result;
    }
    public static void Run()
    {
        if(!Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Disposable host required.");
        string output=Environment.GetEnvironmentVariable("HO_LWGUI_CLIPBOARD_REPORT");
        if(string.IsNullOrEmpty(output)||!Path.IsPathRooted(output)||File.Exists(output))throw new InvalidOperationException("Fresh absolute report path required.");
        if(Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Report outside Assets required.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));report=new Report{unity=Application.unityVersion};
        try
        {
            CheckST();CheckGroups();CheckRows();CheckDerivedAndUndo();CheckPresets();CheckValuesOnly();CheckAlphaConditions();report.passed=true;
        }
        catch(Exception error){report.error=error.ToString();throw;}
        finally
        {
            ContextMenuHelper.CopyMaterial(null);
            for(int i=owned.Count-1;i>=0;i--)if(owned[i]){Undo.ClearUndo(owned[i]);Object.DestroyImmediate(owned[i]);}
            owned.Clear();File.WriteAllText(output,JsonUtility.ToJson(report,true));
        }
        Debug.Log("LWGUI_CLIPBOARD_CHECKS_OK assertions="+report.assertions+" report="+output);
    }
    static void CheckST()
    {
        var source=Make("Ho/Hair/URP/Hair");var target=Make("Ho/Hair/URP/Hair");var defaults=Make("Ho/Hair/URP/Hair");
        var texture=Own(new Texture2D(2,2));source.SetTexture("_BaseMap",texture);
        source.SetTextureScale("_BaseMap",new Vector2(2,3));source.SetTextureOffset("_BaseMap",new Vector2(.1f,.2f));
        ContextMenuHelper.CopyMaterial(source);ContextMenuHelper.PastePropertiesToMaterial(target);
        Need(target.GetTexture("_BaseMap")==texture,"whole material includes texture");
        Need(Prop(target,"_BaseMap").textureScaleAndOffset==Prop(source,"_BaseMap").textureScaleAndOffset,"whole material includes ST");
        target.SetTexture("_BaseMap",defaults.GetTexture("_BaseMap"));
        target.SetTextureScale("_BaseMap",new Vector2(4,5));target.SetTextureOffset("_BaseMap",new Vector2(.3f,.4f));
        Need(!Helper.PropertyValueEquals(Prop(defaults,"_BaseMap"),Prop(target,"_BaseMap")),"ST-only change is modified");
        RevertableHelper.SetPropertyToDefault(Prop(defaults,"_BaseMap"),Prop(target,"_BaseMap"));
        Need(Helper.PropertyValueEquals(Prop(defaults,"_BaseMap"),Prop(target,"_BaseMap")),"reset includes ST");
        var before=Prop(target,"_BaseMap").textureScaleAndOffset;var priorTexture=target.GetTexture("_BaseMap");
        ContextMenuHelper.PastePropertiesToMaterial(target,3u); // Float | Vector, no textures.
        Need(target.GetTexture("_BaseMap")==priorTexture && Prop(target,"_BaseMap").textureScaleAndOffset==before,"numbers-only leaves texture and ST");
        report.checks.Add("texture+ST copying, reset, modified and values-only mask");
    }
    static void CheckGroups()
    {
        var cloth=Make("Ho/Cloth/URP/Cloth");var skin=Make("Ho/Skin/URP/Stylized");var hair=Make("Ho/Hair/URP/Hair");
        cloth.SetFloat("_UseShadow",1);cloth.SetFloat("_ShadowStrength",.37f);cloth.SetFloat("_ShadowAOInfluence",.12f);
        cloth.SetColor("_ShadowColor",new Color(.1f,.2f,.3f,.4f));
        var texture=Own(new Texture2D(2,2));cloth.SetTexture("_ShadowColorTex",texture);
        var native=Own(new Texture2D(2,2));skin.SetTexture("_RampMap",native);skin.SetFloat("_ShadowMode",0);
        var tint=new Color(.8f,.7f,.6f,.5f);skin.SetColor("_ShadowTint",tint);skin.SetFloat("_ReceiveCastShadows",0);
        var from=Scope(cloth.shader,"_UseShadow");var to=Scope(skin.shader,"_UseShadow");
        Need(to.children.Any(p=>p.name=="_RampMap")&&to.children.Any(p=>p.name=="_ShadowStrength"),"scope retains hidden Native and ThreeBand members");
        ContextMenuHelper.CopyProperty(cloth,from);ContextMenuHelper.PastePropertyToMaterials(EditorFor(skin),to);
        Need(skin.GetFloat("_ShadowMode")==0,"family mode not overwritten by strength");
        Need(skin.GetTexture("_RampMap")==native && skin.GetColor("_ShadowTint")==tint && skin.GetFloat("_ReceiveCastShadows")==0,"family-only inputs retained");
        Need(skin.GetFloat("_UseShadow")==1 && skin.GetFloat("_ShadowStrength")==.37f && skin.GetFloat("_ShadowAOInfluence")==.12f,"shared fields matched by ID");
        Need(skin.GetTexture("_ShadowColorTex")==texture&&skin.GetColor("_ShadowColor")==cloth.GetColor("_ShadowColor"),"shared color/texture retain types");
        ContextMenuHelper.PastePropertyToMaterials(EditorFor(hair),Scope(hair.shader,"_UseShadow"));
        Need(hair.GetFloat("_ShadowStrength")==.37f && hair.GetFloat("_UseShadow")==1,"same schema cross family");
        report.checks.Add("Cloth to Skin Native/hidden members and Hair component copy");
    }
    static void CheckRows()
    {
        var source=Make("Hidden/HoShader/Tests/ClipboardState");var target=Make("Hidden/HoShader/Tests/ClipboardState");var editor=EditorFor(target);
        Need(source.shader.GetPropertyType(source.shader.FindPropertyIndex("_IntA"))==UnityEngine.Rendering.ShaderPropertyType.Int,"integer fixture storage");
        source.SetInteger("_IntA",16777219);ContextMenuHelper.CopyProperty(source,Row("_IntA"));
        ContextMenuHelper.PastePropertyToMaterials(editor,Row("_IntB"));Need(target.GetInteger("_IntB")==16777219,"integer copied without float precision loss");
        target.SetFloat("_Scalar",.43f);ContextMenuHelper.PastePropertyToMaterials(editor,Row("_Scalar"));Need(target.GetFloat("_Scalar")==.43f,"int to float incompatible storage skipped");
        source.SetColor("_TintA",Color.magenta);ContextMenuHelper.CopyProperty(source,Row("_TintA"));
        ContextMenuHelper.PastePropertyToMaterials(editor,Row("_TintB"));Need(target.GetColor("_TintB")==Color.magenta,"single color cross-name paste retained");
        var texture=Own(new Texture2D(2,2));target.SetTexture("_Map2D",texture);
        ContextMenuHelper.CopyProperty(source,Row("_MapCube"));ContextMenuHelper.PastePropertyToMaterials(editor,Row("_Map2D"));Need(target.GetTexture("_Map2D")==texture,"incompatible texture dimension skipped");
        report.checks.Add("single row cross-name, exact integer and incompatible types/dimensions");
    }
    static void CheckValuesOnly()
    {
        var source=Make("Ho/Cloth/URP/Cloth");var target=Make("Ho/Cloth/URP/Cloth");
        var a=Own(new Texture2D(2,2));var b=Own(new Texture2D(2,2));
        source.SetTexture("_ShadowColorTex",a);target.SetTexture("_ShadowColorTex",b);
        target.SetTextureScale("_ShadowColorTex",new Vector2(3,4));source.SetFloat("_ShadowBorder",.23f);
        var scope=Scope(source.shader,"_UseShadow");ContextMenuHelper.CopyPropertyValues(source,scope);
        ContextMenuHelper.PastePropertyToMaterials(EditorFor(target),Scope(target.shader,"_UseShadow"));
        Need(target.GetFloat("_ShadowBorder")==.23f,"values-only component copy includes scalar values");
        Need(target.GetTexture("_ShadowColorTex")==b&&target.GetTextureScale("_ShadowColorTex")==new Vector2(3,4),"values-only component copy leaves texture and ST untouched");
    }
    static void CheckAlphaConditions()
    {
        var material=Make("Ho/Cloth/URP/Cloth");
        var conditions=new List<ShowIfDecorator.ShowIfData>{new ShowIfDecorator("_Shadow3rdColor.a","Greater",0).showIfData};
        material.SetColor("_Shadow3rdColor",new Color(1,0,0,0));Need(!ShowIfDecorator.GetShowIfResultFromMaterial(conditions,material),"alpha-zero band hides its children");
        material.SetColor("_Shadow3rdColor",new Color(1,0,0,.2f));Need(ShowIfDecorator.GetShowIfResultFromMaterial(conditions,material),"positive alpha restores band controls without erasing values");
    }
    static void CheckDerivedAndUndo()
    {
        var source=Make("Ho/Cloth/URP/Cloth");var a=Make("Ho/Cloth/URP/Cloth");var b=Make("Ho/Cloth/URP/Cloth");
        var texture=Own(new Texture2D(2,2));source.SetTexture("_MetallicGlossMap",texture);
        source.SetTextureScale("_MetallicGlossMap",new Vector2(2,3));source.SetTextureOffset("_MetallicGlossMap",new Vector2(.1f,.2f));
        var editor=EditorFor(a,b);Need(editor.customShaderGUI!=null,"actual target ShaderGUI validation");
        ContextMenuHelper.CopyProperty(source,Row("_MetallicGlossMap"));
        Undo.IncrementCurrentGroup();int group=Undo.GetCurrentGroup();ContextMenuHelper.PastePropertyToMaterials(editor,Row("_MetallicGlossMap"),4u);
        Undo.FlushUndoRecordObjects();Undo.CollapseUndoOperations(group);
        foreach(var material in new[]{a,b})Need(material.GetTexture("_MetallicGlossMap")==texture&&material.GetVector("_PBRMapFlags").y==1,"multi-target paste validates derived texture flag");
        Undo.PerformUndo();foreach(var material in new[]{a,b})Need(material.GetTexture("_MetallicGlossMap")==null&&Prop(material,"_MetallicGlossMap").textureScaleAndOffset==new Vector4(1,1,0,0),"Undo restores texture and ST");
        Undo.PerformRedo();foreach(var material in new[]{a,b})Need(material.GetTexture("_MetallicGlossMap")==texture&&Prop(material,"_MetallicGlossMap").textureScaleAndOffset==new Vector4(2,3,.1f,.2f),"Redo restores texture and ST");
        report.checks.Add("multi-select texture paste refreshes derived state and supports Undo/Redo");
    }
    static void CheckPresets()
    {
        var source=Make("Ho/Hair/URP/Hair");var target=Make("Ho/Hair/URP/Hair");
        source.SetTextureScale("_BaseMap",new Vector2(2,3));source.SetTextureOffset("_BaseMap",new Vector2(.1f,.2f));
        var value=new LwguiShaderPropertyPreset.PropertyValue(Prop(source,"_BaseMap"));
        Need(value.hasTextureScaleAndOffset,"new preset captures ST marker");value.Apply(target,true);
        Need(Prop(target,"_BaseMap").textureScaleAndOffset==Prop(source,"_BaseMap").textureScaleAndOffset,"new preset applies ST");
        value.hasTextureScaleAndOffset=false;target.SetTextureScale("_BaseMap",new Vector2(4,5));value.Apply(target,true);
        Need(target.GetTextureScale("_BaseMap")==new Vector2(4,5),"old preset without marker retains UV");
        report.checks.Add("preset captures ST and absent legacy marker retains existing UV");
    }
}
