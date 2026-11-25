using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldSpecRampMaterialDeployment
    {
        const string Root="TestResults/RossiSpecRamp";
        const string MaterialPath="Assets/EndfieldLocal/Wulfa/Materials/M_actor_wulfa_cloth_03.mat";
        const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string SceneSHA="2da0e8af6dcf70c5bfccc9016aef901a013d33bfce63a8e75627df5e2d306b5e";
        public static void CheckImporter()
        {
            Type importer=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("HoShader.ZMD.Viewer.Editor.EndfieldFormalActorImporter")).FirstOrDefault(t=>t!=null);
            Need(importer!=null,"Real formal importer missing.");const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic;
            Type documentType=importer.GetNestedType("MaterialDocument",flags),recordType=importer.GetNestedType("MaterialRecord",flags),reportType=importer.GetNestedType("Report",flags);
            var document=JsonUtility.FromJson(File.ReadAllText("Assets/EndfieldLocal/Wulfa/material_properties.json"),documentType);
            object original=((Array)documentType.GetField("materials").GetValue(document)).Cast<object>().Single(x=>(string)recordType.GetField("name").GetValue(x)=="M_actor_wulfa_cloth_03");
            var textures=new Dictionary<string,Texture2D>();
            foreach(var guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/EndfieldLocal/Wulfa/SourceTextures"}))
            {var path=AssetDatabase.GUIDToAssetPath(guid);var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(path);if(texture!=null&&(!textures.ContainsKey(texture.name)||path.EndsWith(".asset")))textures[texture.name]=texture;}
            Need(textures.TryGetValue("T_actor_wulfa_cloth_03_RS",out var rs)&&rs.isReadable&&Hash(rs.GetRawTextureData())=="8e5c45196a01b785fc02897688f87028d20b15b082d2474dd95739be127b9a69","Loaded original RS payload differs.");
            Need(rs.format==TextureFormat.RGBA32&&rs.width==256&&rs.height==256&&rs.mipmapCount==1
                &&!UnityEngine.Experimental.Rendering.GraphicsFormatUtility.IsSRGBFormat(rs.graphicsFormat),"Loaded RS must retain original RGBA32 Linear256-square/one-mip format.");
            var instance=Activator.CreateInstance(importer,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{"Wulfa","Rossi","chr_0028_wulfa",3219298152177537347L,20,1.6f,"SourceTextures",false,null,null},null);
            var apply=importer.GetMethod("ApplyMaterial",BindingFlags.Instance|BindingFlags.NonPublic);Need(apply!=null,"Real ApplyMaterial missing.");
            var shader=Shader.Find("HoShader/Endfield/URP/Character");Need(shader!=null,"Character shader missing.");
            var rows=new JArray();
            for(int index=0;index<4;index++)
            {
                var source=JsonUtility.FromJson(JsonUtility.ToJson(original),recordType);
                if(index==1)recordType.GetField("valid_keywords").SetValue(source,((string[])recordType.GetField("valid_keywords").GetValue(source)).Where(x=>x!="_SPEC_RAMP_ON").ToArray());
                if(index==2)recordType.GetField("name").SetValue(source,"M_actor_wulfa_hair_01");
                if(index==3)
                {
                    var scalar=((Array)recordType.GetField("floats").GetValue(source)).Cast<object>().Single(x=>(string)x.GetType().GetField("name").GetValue(x)=="_SpecRampIridescentMode");
                    scalar.GetType().GetField("value").SetValue(scalar,1.3f);
                }
                var target=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                try
                {
                    apply.Invoke(instance,new object[]{source,target,Activator.CreateInstance(reportType,true),textures,null});
                    float expectedMode=index==3?1.3f:1;
                    Need(target.GetFloat("_SpecRampIridescentMode")==expectedMode,"Source continuous mode was lost/clamped.");
                    Need(target.GetFloat("_UseSpecRamp")==(index==1?0:1),"Source RS keyword authority changed.");
                    if(index==0||index==3)Need(target.GetFloat("_ClothRsStrength")==1&&target.GetFloat("_SpecRampStrength")==1,"Formal Cloth source ramp weight is not1.");
                    if(index==2)Need(target.GetFloat("_ClothRsStrength")==.35f,"Cloth-only weight policy leaked into Hair.");
                    rows.Add(new JObject{["case"]=index,["mode"]=target.GetFloat("_SpecRampIridescentMode"),["enabled"]=target.GetFloat("_UseSpecRamp"),["clothWeight"]=target.GetFloat("_ClothRsStrength"),["rampAsset"]=AssetDatabase.GetAssetPath(target.GetTexture("_SpecRampMap"))});
                }
                finally{Object.DestroyImmediate(target);}
            }
            Directory.CreateDirectory(Root);File.WriteAllText(Root+"/importer-checks.json",new JObject{["schema"]="endfield-spec-ramp-formal-importer-v1",["passed"]=true,["realApplyMaterialInvoked"]=true,["savedAssets"]=false,["rows"]=rows}.ToString());
        }
        public static void SaveSourceScalars()
        {
            Need(Application.isBatchMode&&Hash(File.ReadAllBytes(Scene))==SceneSHA,"Use the sole original saved scene.");
            foreach(var name in new[]{"production-gpu.json","actual-forward-gpu.json","importer-checks.json","scene-inputs-gpu.json"})
                Need(JObject.Parse(File.ReadAllText(Root+"/"+name)).Value<bool>("passed"),"Required scoped gate failed: "+name);
            Need(File.Exists(Root+"/material-deployment-before.json"),"Take the independent original-byte snapshot first.");
            var material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Need(material!=null&&material.GetFloat("_SpecRampIridescentMode")==0&&material.GetFloat("_ClothRsStrength")==.35f,"Original scalar baseline changed.");
            byte[] original=File.ReadAllBytes(MaterialPath);Need(!(original.Length>=3&&original[0]==239&&original[1]==187&&original[2]==191),"Unexpected BOM.");
            string text=Encoding.UTF8.GetString(original),eol=text.Contains("\r\n")?"\r\n":"\n";
            Need(!text.Contains("    - _SpecRampIridescentMode:"),"Source mode already serialized.");
            var weight=new Regex(@"(?m)^    - _ClothRsStrength: 0\.35(?=\r?$)");Need(weight.Matches(text).Count==1,"Expected one original .35 weight.");
            string changed=weight.Replace(text,"    - _ClothRsStrength: 1");
            var anchor=new Regex(@"(?m)^    - _SpecRampStrength:");Need(anchor.Matches(changed).Count==1,"Expected one ramp insertion anchor.");
            changed=anchor.Replace(changed,"    - _SpecRampIridescentMode: 1"+eol+"    - _SpecRampStrength:");
            File.WriteAllBytes(MaterialPath,Encoding.UTF8.GetBytes(changed));
            AssetDatabase.ImportAsset(MaterialPath,ImportAssetOptions.ForceUpdate);
            material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            Need(material.GetFloat("_SpecRampIridescentMode")==1&&material.GetFloat("_ClothRsStrength")==1,"Saved scalars did not reload.");
            Need(Hash(File.ReadAllBytes(Scene))==SceneSHA,"Scene bytes changed.");
            File.WriteAllText(Root+"/material-deployment.json",new JObject{["schema"]="endfield-spec-ramp-source-material-deployment-v1",["passed"]=true,["material"]=MaterialPath,["beforeSHA256"]=Hash(original),["afterSHA256"]=Hash(File.ReadAllBytes(MaterialPath)),["sceneSHA256"]=SceneSHA,["boundary"]="Only source-mode/unit-weight scalar persistence. Input-transport checks are not zero-error beauty or native IBL acceptance. No scene saves or full-material serialization."}.ToString());
        }
        static string Hash(byte[] bytes){using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}
