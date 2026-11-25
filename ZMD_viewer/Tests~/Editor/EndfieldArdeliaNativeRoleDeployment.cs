using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP.Universal;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldArdeliaNativeRoleDeployment
    {
        const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Before="aad3ba5743c80ada0c3a68b46409f38775dfac6508edea28e3146fecfea3f77f";
        const string Output="TestResults/ArdeliaFurSource/RoleReceiver";
        public static void DeployFromOriginalDisk()
        {
            Need(Application.isBatchMode,"Require sole background Viewer.");
            Need(Hash(File.ReadAllBytes(Scene))==Before,"Original saved scene changed.");
            foreach(var path in new[]{"kernel-original14-gpu.json","scene-gpu.json"})
                Need(JObject.Parse(File.ReadAllText(Output+"/"+path)).Value<bool>("passed"),"Production gate failed: "+path);
            var snapshot=JObject.Parse(File.ReadAllText(Output+"/assets-before-deployment.json"));
            Need(snapshot.Value<bool>("passed")&&snapshot.Value<string>("sceneSHA256")==Before,"Take independent asset snapshot before deployment.");
            File.WriteAllBytes(Output+"/scene-before-deployment.unity.txt",File.ReadAllBytes(Scene));
            var scene=EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
            var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Saved Viewer missing.");
            int selected=viewer.selectedCharacter;
            var entry=viewer.characters.Single(x=>x?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId);
            Need(!entry.root.activeSelf&&entry.controls.previewCamera.GetComponent<EndfieldNativeRoleReceiver>()==null,"Require inactive original Ardelia before native Role deployment.");
            var normal=entry.controls.previewCamera.GetComponent<EndfieldNativePreGB>();
            Need(normal!=null&&normal.bindings.All(x=>x.packedOwner==0),"Original owner fields changed.");
            var result=EndfieldArdeliaNativeRoleReceiver.Configure(entry);
            Need(result.subject==entry.root.transform&&normal.bindings.All(x=>x.packedOwner==258),"Native Role deployment differs from source ownership.");
            Need(viewer.selectedCharacter==selected&&!entry.root.activeSelf,"Installer changed selection/activation.");
            EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"Targeted scene save failed.");
            File.WriteAllText(Output+"/scene-deployment.json",JsonConvert.SerializeObject(new {
                schema="endfield-native-role-deployment-v1",saved=true,beforeSceneSHA256=Before,afterSceneSHA256=Hash(File.ReadAllBytes(Scene)),
                selectedCharacterBefore=selected,selectedCharacterAfter=viewer.selectedCharacter,ardeliaActive=entry.root.activeSelf,
                scope="One typed Role component and ten owner fields; scene save only. Independent disk/source/asset audit and saved-reopen GPU remain separate."
            },Formatting.Indented));
        }
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}
