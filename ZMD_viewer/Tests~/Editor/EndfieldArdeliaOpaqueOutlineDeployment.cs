using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP.Universal;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Reopens the unmodified original disk scene to discard only
    /// agent-owned transient tests. Installs directly on the inactive Ardelia
    /// entry. No Select/Pause/Reset/sample/render or component JSON roundtrip.</summary>
    public static class EndfieldArdeliaOpaqueOutlineDeployment
    {
        const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Before="9c2cda13f1c76a431913aa867a847b36992766ec0e121aac9eb591eda75ab4e0";
        const string Output="TestResults/ArdeliaFurSource/OpaqueOutline";
        public static void DeployFromOriginalDisk()
        {
            Need(Application.isBatchMode,"Only the agent-owned sole hidden Viewer session is supported.");
            Need(Hash(File.ReadAllBytes(Scene))==Before,"Original disk scene changed; do not overwrite it.");
            foreach(var path in new[]{"outline-main-production-gpu.json","outline-opaque-rim-production-gpu.json",
                "OutlineNormalInputs/outline-normal-production-gpu.json","OutlineNormalInputs/producer-scene-gpu.json","OpaqueOutline/scene-gpu.json"})
            {
                var report=JObject.Parse(File.ReadAllText("TestResults/ArdeliaFurSource/"+path));
                Need(report.Value<bool>("passed"),"Production acceptance report is not passing: "+path);
            }
            Directory.CreateDirectory(Output);File.WriteAllBytes(Output+"/scene-before-deployment.unity.txt",File.ReadAllBytes(Scene));
            var scene=EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
            var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
            Need(viewer!=null,"Original Viewer missing.");int selected=viewer.selectedCharacter;
            var entry=viewer.characters.Single(x=>x?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId);
            Need(!entry.root.activeSelf,"Deployment must not select/activate the Ardelia actor.");
            var hair=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_ardelia_hair_01_lod0");
            var material=hair.sharedMaterials[0];string materialPath=AssetDatabase.GetAssetPath(material);
            Need(material.GetFloat("_OutlineNative")==0,"Expected original Hair01 native gate0 before deployment.");
            File.WriteAllBytes(Output+"/hair-before-deployment.mat.txt",File.ReadAllBytes(materialPath));
            var component=EndfieldArdeliaOpaqueOutline.Configure(entry);
            Need(component.sourceMaterial==material&&component.subject==entry.root.transform,"Configured caller differs from the inactive entry.");
            Need(viewer.selectedCharacter==selected&&!entry.root.activeSelf,"Installer changed Viewer selection/activation.");
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssetIfDirty(material);
            Need(EditorSceneManager.SaveScene(scene),"Original scene save failed.");
            File.WriteAllText(Output+"/scene-deployment.json",JsonConvert.SerializeObject(new {
                schema="endfield-ardelia-opaque-outline-deployment-v1",saved=true,
                beforeSceneSHA256=Before,afterSceneSHA256=Hash(File.ReadAllBytes(Scene)),
                selectedCharacterBefore=selected,selectedCharacterAfter=viewer.selectedCharacter,
                ardeliaActive=entry.root.activeSelf,materialPath,
                scope="Targeted configuration/save only. Separate full YAML/GUID/reference audit determines disk preservation. No saved-reopen GPU claim."
            },Formatting.Indented));
            Debug.Log("ZMD_ARDELIA_OPAQUE_OUTLINE_DEPLOYMENT_SAVED");
        }
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    }
}
