using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    // One targeted material save; never saves scene or all dirty assets.
    public static class EndfieldArdeliaForwardHairRimDeployment
    {
        const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string SceneSHA="aad3ba5743c80ada0c3a68b46409f38775dfac6508edea28e3146fecfea3f77f";
        const string Output="TestResults/ArdeliaFurSource/ForwardHairRim";
        public static void DeployFromOriginalDisk()
        {
            Need(Application.isBatchMode,"Use the sole agent-owned Viewer.");
            Need(Hash(File.ReadAllBytes(Scene))==SceneSHA,"Original saved scene changed.");
            foreach(var path in new[]{"forward-hair01-rim-production-gpu.json","ForwardHairRim/scene-gpu.json"})
                Need(JObject.Parse(File.ReadAllText("TestResults/ArdeliaFurSource/"+path)).Value<bool>("passed"),"Production validation failed: "+path);
            const string audit="TestResults/ArdeliaFurSource/forward-hair01-rim-depth-source-audit.json";
            Need(Hash(File.ReadAllBytes(audit))=="b34e46099ed8a32c2a0e83dff02814b9a6c741a38486bf239d2c318512e6dff8","Frozen Forward source audit changed.");
            var source=JObject.Parse(File.ReadAllText(audit));var proof=source["sourcePS"]["source"];
            Need(source.Value<bool>("passed")&&source["sourcePS"].Value<string>("runtimeHash")=="3d2d6ee19fc7732f"
                &&Hash(File.ReadAllBytes(proof.Value<string>("path")))==proof.Value<string>("sha256"),"Original Hair01 program bytes changed.");
            Directory.CreateDirectory(Output);
            var before=Directory.GetFiles("Assets","*.mat",SearchOption.AllDirectories).ToDictionary(x=>x,File.ReadAllBytes);
            File.WriteAllText(Output+"/material-sha-before.json",JsonConvert.SerializeObject(before.ToDictionary(x=>x.Key,x=>Hash(x.Value)),Formatting.Indented));
            EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
            string materialPath=AssetDatabase.GUIDToAssetPath("890313970b6012f4a8d4f17efdf9c121");
            var material=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            Need(material!=null&&material.name=="M_actor_ardelia_hair_01"&&material.shader.name=="HoShader/Endfield/URP/Character"
                &&material.GetFloat("_MaterialType")==3&&material.GetFloat("_Surface")==0&&material.GetFloat("_NativeIllumination")==1,
                "Require original audited opaque native Hair01 material.");
            Need(material.GetFloat("_NativeHairRimSource")==0,"Source consumer already enabled or changed.");
            File.WriteAllBytes(Output+"/material-before-deployment.mat.txt",File.ReadAllBytes(materialPath));
            material.SetFloat("_NativeHairRimSource",1);EditorUtility.SetDirty(material);AssetDatabase.SaveAssetIfDirty(material);
            var changed=before.Keys.Where(x=>!before[x].SequenceEqual(File.ReadAllBytes(x))).ToArray();
            Need(changed.Length==1&&Path.GetFullPath(changed[0])==Path.GetFullPath(materialPath),"Targeted save changed an unrelated material.");
            Need(Directory.GetFiles("Assets","*.mat",SearchOption.AllDirectories).Length==before.Count,"Material inventory changed.");
            Need(Hash(File.ReadAllBytes(Scene))==SceneSHA,"Targeted material save changed the scene.");
            File.WriteAllText(Output+"/material-deployment.json",JsonConvert.SerializeObject(new {
                schema="endfield-ardelia-forward-hair-rim-material-deployment-v1",saved=true,
                materialPath,originalSceneSHA256=SceneSHA,materialCount=before.Count,changedMaterials=changed,
                beforeMaterialSHA256=Hash(before[changed[0]]),afterMaterialSHA256=Hash(File.ReadAllBytes(materialPath)),
                sourceAuditSHA256=Hash(File.ReadAllBytes(audit)),
                scope="Only this material saved after original program and production checks. Independent serialized-field audit and saved-reopen GPU remain separate. No scene save."
            },Formatting.Indented));
        }
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    }
}
