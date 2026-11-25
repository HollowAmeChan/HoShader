using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldNativeRimTintDeployment
    {
        const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Before="2da0e8af6dcf70c5bfccc9016aef901a013d33bfce63a8e75627df5e2d306b5e";
        const string Output="TestResults/ArdeliaFurSource/RimTint";
        public static void SaveAuditedMaterialFlags()
        {
            Need(Application.isBatchMode&&Hash(File.ReadAllBytes(Scene))==Before,"Use the sole original saved Viewer.");
            foreach(var path in new[]{"NativeOracle/result-audit.json","NativeOracleEnergy/result-audit.json","production-gpu-with-legacy-control.json","production-energy-gpu.json","actual-forward-gpu.json","actual-forward-energy-gpu.json","scene-gpu.json"})
                Need(JObject.Parse(File.ReadAllText(Output+"/"+path)).Value<bool>("passed"),"Required gate failed: "+path);
            var core=JObject.Parse(File.ReadAllText(Output+"/production-gpu-with-legacy-control.json"));
            Need(core.Value<string>("prepareSHA256")==Hash(File.ReadAllBytes(Output+"/NativeOracle/prepare-report.json")),"Frozen source oracle changed.");
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeRimTint.hlsl");
            Need(package!=null&&Hash(File.ReadAllBytes(Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldNativeRimTint.hlsl")))==core.Value<string>("productionModuleSHA256"),"Production module changed after testing.");
            string[] names={"M_actor_ardelia_hair_01","M_actor_ardelia_fur_02"};
            var paths=names.Select(x=>"Assets/EndfieldLocal/Ardelia/Materials/"+x+".mat").ToArray();
            var materials=paths.Select(AssetDatabase.LoadAssetAtPath<Material>).ToArray();
            Need(materials.All(x=>x!=null&&x.shader.name=="HoShader/Endfield/URP/Character"&&x.GetFloat("_NativeIllumination")==1&&x.GetFloat("_NativeRimTintSource")==0),"Require original unmodified source tint materials.");
            Need(materials[0].GetFloat("_MaterialType")==3&&materials[0].GetFloat("_Surface")==0&&materials[1].IsKeywordEnabled("_CHARACTER_FUR")&&materials[1].GetFloat("_UsePackedMap")==0&&materials[1].GetFloat("_Metallic")==0,"Changed source material variants.");
            Directory.CreateDirectory(Output);var inventory=Directory.GetFiles("Assets","*.mat",SearchOption.AllDirectories).SelectMany(x=>new[]{x,x+".meta"}).ToDictionary(x=>x,x=>Hash(File.ReadAllBytes(x)));
            File.WriteAllText(Output+"/materials-before-sha.json",JsonConvert.SerializeObject(inventory,Formatting.Indented));
            for(int i=0;i<paths.Length;i++)File.WriteAllBytes(Output+"/"+names[i]+"-before.mat.txt",File.ReadAllBytes(paths[i]));
            // Saving a live Material also serializes newly materialized shader
            // defaults unrelated to this change. Preserve the authorized disk
            // representation and edit only the one named YAML float instead.
            foreach(string path in paths)
            {
                File.WriteAllBytes(path,WithSourceFlag(File.ReadAllBytes(path)));
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            }
            var changed=inventory.Keys.Where(x=>Hash(File.ReadAllBytes(x))!=inventory[x]).ToArray();
            Need(changed.Length==2&&changed.All(x=>paths.Any(p=>Path.GetFullPath(p)==Path.GetFullPath(x))),"Unrelated material/meta changed during targeted save.");
            Need(Hash(File.ReadAllBytes(Scene))==Before,"Material save altered scene bytes.");
            File.WriteAllText(Output+"/material-deployment.json",JsonConvert.SerializeObject(new{
                schema="endfield-native-rim-tint-material-deployment-v1",saved=true,sceneSHA256=Before,
                changedMaterials=paths,materialCount=inventory.Count/2,prepareSHA256=core.Value<string>("prepareSHA256"),
                scope="Only two audited hidden source-profile flags saved. Independent serialized-field/material inventory audit and saved-reopen scene GPU remain separate."
            },Formatting.Indented));
            EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
            foreach(string path in paths)AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
        }
        static byte[] WithSourceFlag(byte[] original)
        {
            string text=Encoding.UTF8.GetString(original),newline=text.Contains("\r\n")?"\r\n":"\n";
            var expression=new Regex(@"^    - _NativeRimTintSource: [^\r\n]+",RegexOptions.Multiline);
            if(expression.IsMatch(text))
            {
                Need(expression.Matches(text).Count==1&&expression.Match(text).Value.TrimEnd().EndsWith(": 0"),"Original source tint scalar changed.");
                text=expression.Replace(text,"    - _NativeRimTintSource: 1",1);
            }
            else
            {
                string marker="    m_Floats:"+newline;
                Need(text.Split(new[]{marker},StringSplitOptions.None).Length==2,"Expected one original material float map.");
                text=text.Replace(marker,marker+"    - _NativeRimTintSource: 1"+newline);
            }
            return Encoding.UTF8.GetBytes(text);
        }
        public static void ReloadSavedMaterialFlags()
        {
            foreach(string name in new[]{"M_actor_ardelia_hair_01","M_actor_ardelia_fur_02"})
                AssetDatabase.ImportAsset("Assets/EndfieldLocal/Ardelia/Materials/"+name+".mat",ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
        }
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    }
}
