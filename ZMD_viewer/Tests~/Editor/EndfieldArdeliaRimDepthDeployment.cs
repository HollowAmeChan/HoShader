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
    public static class EndfieldArdeliaRimDepthDeployment
    {
        const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Before="acedc3af87bcef58f7f6c4bfc18acd2b927f90be4719799d4069da71c1f64bf4";
        const string Output="TestResults/ArdeliaFurSource/StageDepth";
        public static void DeployFromOriginalDisk()
        {
            Need(Application.isBatchMode,"Require the agent-owned sole original Viewer session.");
            Need(Hash(File.ReadAllBytes(Scene))==Before,"Saved original scene changed; do not overwrite it.");
            Need(File.Exists(Output+"/assets-before-deployment.json"),"Take the independent original material/mesh asset snapshot first.");
            foreach(var path in new[]{"depth-only-outline-geometry-production-gpu.json","outline-vertex-normalize-production-gpu.json",
                "StageDepth/stage-production-kernel-gpu.json","StageDepth/scene-gpu.json"})
                Need(JObject.Parse(File.ReadAllText("TestResults/ArdeliaFurSource/"+path)).Value<bool>("passed"),"Production gate failed: "+path);
            Directory.CreateDirectory(Output);File.WriteAllBytes(Output+"/scene-before-deployment.unity.txt",File.ReadAllBytes(Scene));
            // Discard only our transient checks by reading the original file.
            // No character selection, animation sampling or camera reset here.
            var scene=EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
            var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
            Need(viewer!=null,"Original Viewer missing.");int selected=viewer.selectedCharacter;
            var entry=viewer.characters.Single(x=>x?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId);
            Need(!entry.root.activeSelf&&entry.controls.previewCamera.GetComponent<EndfieldNativeRimDepth>()==null,
                "Require the inactive original Ardelia entry before source-depth deployment.");
            var configured=EndfieldArdeliaNativeRimDepth.Configure(entry);
            Need(configured.subject==entry.root.transform&&configured.hulls.Length==3&&configured.stage.Length==2,
                "Configured source-depth contract differs from this original entry.");
            Need(viewer.selectedCharacter==selected&&!entry.root.activeSelf,"Installer changed selection or activated the actor.");
            EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"Original scene save failed.");
            File.WriteAllText(Output+"/scene-deployment.json",JsonConvert.SerializeObject(new {
                schema="endfield-ardelia-source-rim-depth-deployment-v1",saved=true,
                beforeSceneSHA256=Before,afterSceneSHA256=Hash(File.ReadAllBytes(Scene)),
                selectedCharacterBefore=selected,selectedCharacterAfter=viewer.selectedCharacter,ardeliaActive=entry.root.activeSelf,
                scope="Only targeted component/scene save; no assets saved. Full independent YAML/reference/asset-byte audit remains separate."
            },Formatting.Indented));
            Debug.Log("ZMD_ARDELIA_SOURCE_RIM_DEPTH_DEPLOYMENT_SAVED");
        }
        static string Hash(byte[] data){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();}
        static void Need(bool value,string reason){if(!value)throw new InvalidOperationException(reason);}
    }
}
