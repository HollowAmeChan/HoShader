using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Installs only the original Ardelia receiver inputs and packed
    /// owner258 on the existing ten PreGB bindings. Entire preflight is read
    /// only. No saving, actor selection, rendering, material writes or scene
    /// JSON snapshots. This is not a GPU or original-frame acceptance claim.</summary>
    public static class EndfieldArdeliaNativeRoleReceiver
    {
        public const string Contract="TestResults/ArdeliaFurSource/RoleReceiver/role-receiver-source-audit.json";
        public const string ContractSHA256="94d87a3e6a91c1df372b137c416b6a1de9cd7bddf1adcc35eac37f18a25d103e";
        const uint SourceOwner=258;
        [Serializable]sealed class Proof{public string path,resolvedPath,sha256;public long bytes;}
        [Serializable]sealed class Program{public string runtimeHash;public Proof source;}
        [Serializable]sealed class Window{public int slot,offsetBytes,lengthBytes;public string windowSHA256;public Proof pool;}
        [Serializable]sealed class SourceProgram
        {
            public int @event,nativeEntry,parameterEntry;
            public string pixelRuntimeHash,vertexRuntimeHash;
            public Proof pixel,vertex,existingRecovery;
            public Window[] physicalConstantWindows;
        }
        [Serializable]sealed class OwnerEncoding{public uint word;public int[] typedR10G10B10A2;}
        [Serializable]sealed class SourceDraw
        {
            public int @event,instanceID,wordOffset;
            public uint packedWord;
            public string renderer;
            public Window sourcePerDrawCB;
            public OwnerEncoding encoding;
        }
        [Serializable]sealed class SourceFamily{public Program pixelProgram;public int sourceCBSlot;public int[] events;}
        [Serializable]sealed class Owner{public SourceDraw[] sourceEncodedPerDraw;public SourceFamily[] selectedPixelPrograms;public OwnerEncoding actual;}
        [Serializable]sealed class Count{public float sourceValue,currentRegistryValue;public bool actualRole0BranchEquivalent;}
        [Serializable]sealed class Manifest
        {public string schema;public bool passed;public SourceProgram sourceProgram;public Owner owner;public Count activeCount;}
        sealed class Plan
        {
            public Camera camera;
            public Transform subject;
            public EndfieldPunctualPublisher sourceFrame;
            public Matrix4x4 sourceToWorld;
            public EndfieldNativePreGB normal;
            public EndfieldNativePreGB.Binding[] bindings;
        }

        public static EndfieldNativeRoleReceiver Configure(EndfieldViewerCharacter entry)
        {
            var plan=Preflight(entry);
            var existing=plan.camera.GetComponent<EndfieldNativeRoleReceiver>();
            Need(existing==null||existing.subject==null||existing.subject==plan.subject,"Do not replace another actor's source Role receiver owner.");
            Transform oldSubject=existing!=null?existing.subject:null;
            var oldFrame=existing!=null?existing.sourceFrame:null;
            Matrix4x4 oldMap=existing!=null?existing.sourceToWorld:Matrix4x4.identity;
            string oldEvidence=existing!=null?existing.sourceEvidence:null;
            bool oldEnabled=existing!=null&&existing.enabled,oldDirty=existing!=null&&EditorUtility.IsDirty(existing);
            bool normalDirty=EditorUtility.IsDirty(plan.normal),cameraDirty=EditorUtility.IsDirty(plan.camera.gameObject);
            uint[] oldOwner=plan.bindings.Select(binding=>binding.packedOwner).ToArray();
            var prefabRoot=PrefabUtility.GetNearestPrefabInstanceRoot(plan.camera.gameObject);
            var modifications=prefabRoot!=null?PrefabUtility.GetPropertyModifications(prefabRoot):null;
            var result=existing;
            try
            {
                // Preserve the Binding array and every renderer/material/PPtr;
                // only this independently proven uint field is changed.
                foreach(var binding in plan.bindings)binding.packedOwner=SourceOwner;
                if(result==null)result=plan.camera.gameObject.AddComponent<EndfieldNativeRoleReceiver>();
                result.subject=plan.subject;result.sourceFrame=plan.sourceFrame;result.sourceToWorld=plan.sourceToWorld;
                result.sourceEvidence="Ardelia capture2 Resolve74 VS7012cccc7727b990/PS1be870a2fa6e28c3 native3/ref2; source contract SHA256="
                    +ContractSHA256+". Original PreGB40..49 packedOwner258 (role0) on the exact ten mapped material-normal bindings, "
                    +"installed source40..58 depth inputs and existing source coordinate publisher. Source count5/current registry1 is qualified only "
                    +"for captured role0; other roles/multi-actor/source frame are not inferred. Installation is not GPU acceptance.";
                result.enabled=true;
                EditorUtility.SetDirty(plan.normal);EditorUtility.SetDirty(result);
                if(prefabRoot!=null)
                {
                    PrefabUtility.RecordPrefabInstancePropertyModifications(plan.normal);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(result);
                }
                EditorSceneManager.MarkSceneDirty(plan.camera.gameObject.scene);
                return result;
            }
            catch(Exception failure)
            {
                try
                {
                    for(int index=0;index<plan.bindings.Length;index++)plan.bindings[index].packedOwner=oldOwner[index];
                    if(normalDirty)EditorUtility.SetDirty(plan.normal);else EditorUtility.ClearDirty(plan.normal);
                    if(existing==null&&result!=null)Object.DestroyImmediate(result);
                    else if(existing!=null)
                    {
                        existing.subject=oldSubject;existing.sourceFrame=oldFrame;existing.sourceToWorld=oldMap;
                        existing.sourceEvidence=oldEvidence;existing.enabled=oldEnabled;
                        if(oldDirty)EditorUtility.SetDirty(existing);else EditorUtility.ClearDirty(existing);
                    }
                    if(prefabRoot!=null)PrefabUtility.SetPropertyModifications(prefabRoot,modifications);
                    if(cameraDirty)EditorUtility.SetDirty(plan.camera.gameObject);else EditorUtility.ClearDirty(plan.camera.gameObject);
                    // Do not clear the scene dirty flag or hide unrelated work.
                }
                catch(Exception rollback){throw new AggregateException("Role receiver installation and typed rollback failed.",failure,rollback);}
                throw;
            }
        }

        static Plan Preflight(EndfieldViewerCharacter entry)
        {
            Need(entry?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId&&entry.root!=null&&entry.controls?.previewCamera!=null
                &&entry.root.scene.IsValid()&&entry.root.scene==entry.controls.previewCamera.gameObject.scene,
                "Require the canonical Ardelia Viewer entry and its own camera.");
            string path=Path.Combine(Directory.GetParent(Application.dataPath).FullName,Contract);
            byte[] bytes=File.ReadAllBytes(path);Need(Hash(bytes)==ContractSHA256,"Frozen Role receiver source contract changed.");
            var source=JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF'));
            Need(source!=null&&source.passed&&source.schema=="endfield-ardelia-role-receiver-source-v1"
                &&source.sourceProgram?.@event==74&&source.sourceProgram.nativeEntry==3&&source.sourceProgram.parameterEntry==2
                &&source.sourceProgram.pixelRuntimeHash=="1be870a2fa6e28c3"&&source.sourceProgram.vertexRuntimeHash=="7012cccc7727b990"
                &&source.sourceProgram.physicalConstantWindows?.Length==4&&source.owner?.sourceEncodedPerDraw?.Length==10
                &&source.owner.selectedPixelPrograms?.Length==6&&source.activeCount?.sourceValue==5
                &&source.activeCount.currentRegistryValue==1&&source.activeCount.actualRole0BranchEquivalent,
                "Require the bounded captured Role0/source-count5 receiver contract.");
            CheckEncoding(source.owner.actual);
            var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
            var hashes=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            CheckProgram(source.sourceProgram.pixel,source.sourceProgram.pixelRuntimeHash,files,hashes);
            CheckProgram(source.sourceProgram.vertex,source.sourceProgram.vertexRuntimeHash,files,hashes);
            CheckProof(source.sourceProgram.existingRecovery,files,hashes);
            foreach(var window in source.sourceProgram.physicalConstantWindows)CheckWindow(window,files,hashes);
            foreach(var family in source.owner.selectedPixelPrograms)
            {
                Need(family?.pixelProgram!=null&&family.events!=null&&family.events.Length>0,"Missing source owner encoder family.");
                CheckProgram(family.pixelProgram.source,family.pixelProgram.runtimeHash,files,hashes);
            }
            // Dry-run validates exact formal prefab/mesh/material GUIDs,
            // original normal/clip textures and all existing source inputs.
            // It does not reinstall anything or touch the material state.
            var expected=EndfieldArdeliaNativePreGB.Configure(entry,true);
            var camera=entry.controls.previewCamera;var normal=camera.GetComponent<EndfieldNativePreGB>();
            var rim=camera.GetComponent<EndfieldNativeRimDepth>();var shadow=camera.GetComponent<EndfieldCharacterShadow>();
            var frames=entry.root.GetComponentsInChildren<EndfieldPunctualPublisher>(true);
            Need(frames.Length==1&&frames[0].enabled&&frames[0].transform.IsChildOf(entry.root.transform),"Require the existing unique source coordinate publisher.");
            var frame=frames[0];
            Need(normal!=null&&normal.enabled&&normal.subject==entry.root.transform&&normal.bindings?.Length==10
                &&rim!=null&&rim.enabled&&rim.subject==entry.root.transform&&rim.sourceFrame==frame&&rim.sourceToWorld.Equals(frame.sourceToWorld)
                &&rim.hulls?.Length==3&&rim.stage?.Length==2&&!string.IsNullOrWhiteSpace(rim.sourceEvidence)
                &&rim.sourceEvidence.Contains(EndfieldArdeliaNativeRimDepth.HullContractSHA256)
                &&rim.sourceEvidence.Contains(EndfieldArdeliaNativeRimDepth.StageContractSHA256)
                &&rim.sourceEvidence.Contains(EndfieldArdeliaNativeRimDepth.CopyContractSHA256)
                &&shadow!=null&&shadow.subject==entry.root.transform&&shadow.punctualPublisher==frame,
                "Require existing normal10/RimDepth/Shadow inputs for the same actor and exact publisher map.");
            Need(Rigid(frame.sourceToWorld),"Source coordinate map is not finite, rigid and right handed.");
            for(int index=0;index<10;index++)
            {
                var actual=normal.bindings[index];var reference=expected.Bindings[index];var draw=source.owner.sourceEncodedPerDraw[index];
                Need(actual!=null&&actual.sourceEvent==40+index&&reference.sourceEvent==actual.sourceEvent&&draw.@event==actual.sourceEvent
                    &&actual.renderer==reference.renderer&&actual.material==reference.material&&actual.materialSlot==reference.materialSlot
                    &&actual.sourceProgram==reference.sourceProgram&&actual.normalMode==reference.normalMode&&actual.normalMode>0
                    &&actual.clipMode==reference.clipMode&&actual.cull==reference.cull&&actual.stencilRef==reference.stencilRef
                    &&actual.stencilReadMask==reference.stencilReadMask&&actual.stencilWriteMask==reference.stencilWriteMask
                    &&actual.stencilCompare==reference.stencilCompare&&draw.renderer==actual.renderer.name
                    &&draw.instanceID==0&&draw.wordOffset==88&&draw.packedWord==SourceOwner,
                    "Original owner/material/normal binding changed at source event"+(40+index)+".");
                Need(actual.packedOwner==0||actual.packedOwner==SourceOwner,"Existing binding contains unrelated nonzero ownership.");
                CheckEncoding(draw.encoding);
                byte[] window=CheckWindow(draw.sourcePerDrawCB,files,hashes);
                Need(draw.wordOffset+sizeof(uint)<=window.Length&&BitConverter.ToUInt32(window,draw.wordOffset)==SourceOwner,
                    "Original physical per-draw owner is not258.");
                var family=source.owner.selectedPixelPrograms.Single(item=>item.events.Contains(actual.sourceEvent));
                var match=Regex.Match(actual.sourceProgram,@"^VS[0-9a-f]{16}/PS([0-9a-f]{16}); PS DXBC ([0-9a-fA-F]{64})$");
                Need(draw.sourcePerDrawCB.slot==family.sourceCBSlot&&match.Success&&match.Groups[1].Value==family.pixelProgram.runtimeHash
                    &&match.Groups[2].Value.Equals(family.pixelProgram.source.sha256,StringComparison.OrdinalIgnoreCase),
                    "Existing PreGB source program is not the original owner encoder family.");
            }
            for(int index=0;index<3;index++)
            {
                var hull=rim.hulls[index];var normalBinding=normal.bindings[index+7];
                Need(hull!=null&&hull.sourceEvent==50+index&&hull.renderer==normalBinding.renderer&&hull.material==normalBinding.material
                    &&hull.materialSlot==normalBinding.materialSlot&&!string.IsNullOrWhiteSpace(hull.sourceProgram),"Installed source hull differs from original47..49 ownership.");
            }
            for(int index=0;index<2;index++)Need(rim.stage[index]!=null&&rim.stage[index].sourceEvent==53+index&&rim.stage[index].mesh!=null,
                "Installed source stage53/54 depth inputs are missing.");
            return new Plan{camera=camera,subject=entry.root.transform,sourceFrame=frame,sourceToWorld=frame.sourceToWorld,normal=normal,bindings=normal.bindings};
        }
        static void CheckEncoding(OwnerEncoding value)
        {Need(value!=null&&value.word==SourceOwner&&value.typedR10G10B10A2?.Length==4
            &&value.typedR10G10B10A2.SequenceEqual(new[]{258,0,0,0}),"Original typed R10G10B10A2 owner encoding changed.");}
        static byte[] CheckWindow(Window window,Dictionary<string,byte[]> files,Dictionary<string,string> hashes)
        {
            Need(window!=null&&window.offsetBytes>=0&&window.lengthBytes>0,"Missing original physical receiver/owner CB window.");
            byte[] pool=CheckProof(window.pool,files,hashes);
            Need(window.offsetBytes<=pool.Length-window.lengthBytes,"Original receiver/owner CB window exceeds its pool.");
            var raw=new byte[window.lengthBytes];Buffer.BlockCopy(pool,window.offsetBytes,raw,0,raw.Length);
            Need(Hash(raw)==window.windowSHA256,"Original receiver/owner CB window SHA changed.");return raw;
        }
        static byte[] CheckProof(Proof proof,Dictionary<string,byte[]> files,Dictionary<string,string> hashes)
        {
            Need(proof!=null&&!string.IsNullOrWhiteSpace(proof.path)&&!string.IsNullOrWhiteSpace(proof.sha256),"Missing original receiver source proof.");
            string path=Path.GetFullPath(string.IsNullOrWhiteSpace(proof.resolvedPath)?proof.path:proof.resolvedPath);
            string expected=proof.sha256.ToLowerInvariant();
            if(files.TryGetValue(path,out var old)){Need(hashes[path]==expected&&old.LongLength==proof.bytes,"Conflicting original receiver proof.");return old;}
            byte[] bytes=File.ReadAllBytes(path);Need(bytes.LongLength==proof.bytes&&Hash(bytes)==expected,"Original receiver source SHA/length changed: "+path);
            files.Add(path,bytes);hashes.Add(path,expected);return bytes;
        }
        static void CheckProgram(Proof proof,string runtime,Dictionary<string,byte[]> files,Dictionary<string,string> hashes)
        {
            byte[] bytes=CheckProof(proof,files,hashes);ulong value=0;
            foreach(byte b in bytes)value=unchecked(value*0x100000001b3UL)^b;
            Need(value.ToString("x16")==runtime,"Original receiver program FNV association changed.");
        }
        static bool Rigid(Matrix4x4 m)
        {
            for(int i=0;i<16;i++)if(!float.IsFinite(m[i]))return false;
            if(m.m30!=0||m.m31!=0||m.m32!=0||m.m33!=1)return false;
            Vector3 x=m.GetColumn(0),y=m.GetColumn(1),z=m.GetColumn(2);
            return Mathf.Abs(x.sqrMagnitude-1)<1e-4f&&Mathf.Abs(y.sqrMagnitude-1)<1e-4f&&Mathf.Abs(z.sqrMagnitude-1)<1e-4f
                &&Mathf.Abs(Vector3.Dot(x,y))<1e-4f&&Mathf.Abs(Vector3.Dot(x,z))<1e-4f&&Mathf.Abs(Vector3.Dot(y,z))<1e-4f
                &&Mathf.Abs(Vector3.Dot(Vector3.Cross(x,y),z)-1)<1e-4f;
        }
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}
