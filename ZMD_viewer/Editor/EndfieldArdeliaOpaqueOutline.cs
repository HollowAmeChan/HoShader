using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP.Universal;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>One original opaque Hair01 caller. Does not select an actor,
    /// render, save, or claim the source stage-depth sequence was installed.</summary>
    public static class EndfieldArdeliaOpaqueOutline
    {
        public const string Contract="TestResults/ArdeliaFurSource/outline-opaque-captured-branch-source-audit.json";
        public const string ContractSHA256="86668e1106bc82ba017fb05dedba3bec2098f4199971422bb3f7045b2dfb9c26";
        const string HairGUID="890313970b6012f4a8d4f17efdf9c121";
        [Serializable] sealed class Program { public string runtimeHash; }
        [Serializable] sealed class Pool { public string resolvedPath; }
        [Serializable] sealed class Window { public int slot,offsetBytes,lengthBytes;public string windowSHA256;public Pool pool; }
        [Serializable] sealed class Manifest { public bool passed;public int @event;public Program sourcePS;public string sourceMaterialName;public Window[] physicalConstantWindows; }

        public static EndfieldNativeOpaqueOutline Configure(EndfieldViewerCharacter entry)
        {
            if(entry?.definition?.characterId!=EndfieldArdeliaNativePreGB.CharacterId||entry.root==null||entry.controls?.previewCamera==null)
                throw new InvalidOperationException("Require the original Ardelia Viewer entry and camera.");
            byte[] bytes=File.ReadAllBytes(Contract);
            using(var sha=SHA256.Create())
                if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant()!=ContractSHA256)
                    throw new InvalidOperationException("Re-audit the selected opaque Outline94 source contract.");
            var manifest=JsonUtility.FromJson<Manifest>(System.Text.Encoding.UTF8.GetString(bytes));
            if(!manifest.passed||manifest.@event!=94||manifest.sourcePS?.runtimeHash!=EndfieldNativeOpaqueOutline.Program
                ||manifest.sourceMaterialName!="M_actor_ardelia_hair_01")
                throw new InvalidOperationException("Only the audited original Hair01 opaque variant is installed.");
            var hair=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(x=>x.name=="S_actor_ardelia_hair_01_lod0");
            var material=hair.sharedMaterials[0];
            if(material==null||AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(material))!=HairGUID
                ||material.FindPass("EndfieldNativeOpaqueOutline")<0)
                throw new InvalidOperationException("Ardelia Hair01 target/pass changed.");
            var camera=entry.controls.previewCamera;
            var normal=camera.GetComponent<EndfieldNativePreGB>();
            if(normal==null||normal.subject!=entry.root.transform||normal.bindings?.Length!=10)
                throw new InvalidOperationException("Install the ten audited source PreGB bindings first.");
            var result=camera.GetComponent<EndfieldNativeOpaqueOutline>();
            if(result==null)result=camera.gameObject.AddComponent<EndfieldNativeOpaqueOutline>();
            result.subject=entry.root.transform;result.sourceRenderer=hair;result.sourceMaterial=material;
            result.materialSlot=0;result.sourceProgram=EndfieldNativeOpaqueOutline.Program;
            var globals=manifest.physicalConstantWindows.Single(x=>x.slot==1);
            var punctual=entry.root.GetComponentInChildren<EndfieldPunctualPublisher>(true);
            if(punctual==null||globals.offsetBytes!=66048||globals.lengthBytes!=3328
                ||globals.windowSHA256!="7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6")
                throw new InvalidOperationException("Require this exact source Globals window and installed actor coordinate map.");
            result.SetFogContract(EndfieldCapturedLightingInputs.ReadWindow(globals.pool.resolvedPath,
                globals.offsetBytes,globals.lengthBytes,globals.windowSHA256),punctual.sourceToWorld,
                "Original Outline94 PSb1 rows71..87; physical byte66048/3328 SHA256="+globals.windowSHA256);
            result.sourceEvidence="Ardelia capture2 opaque Hair01 Outline94; source contract SHA256="+ContractSHA256
                +". Native PreGB normals/RoleRG/Spot9, original Main/no-LUT and depth-gated NPR3; current preview depth adapter, source50..58 not replayed.";
            result.enabled=true;material.SetFloat("_OutlineNative",1);
            EditorUtility.SetDirty(result);EditorUtility.SetDirty(material);
            return result;
        }
    }
}
