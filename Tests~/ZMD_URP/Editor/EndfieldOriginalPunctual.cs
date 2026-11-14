using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
#pragma warning disable 0649
    // Actor-specific source inputs stay in the ignored isolated project.
    public static class EndfieldOriginalPunctual
    {
        [Serializable] sealed class PreparedEntry
        {
            public string name,sourceCab,referenceName,referencePathId;
            public Vector3 parentEuler;
            public EndfieldPunctualPublisher.Entry settings;
        }
        [Serializable] sealed class Prepared
        {
            public string schema,source,sha256,colorsSource,colorsSha256,qualification;
            public PreparedEntry[] entries;
        }
        [Serializable] sealed class SourceTransform { public float[] prefabRootRelativePosition,authoredForwardPlusZ; }
        [Serializable] sealed class Npr { public int type;public bool characterOnly;public float falloffExponent;public float[] packedFloat4AtSteadyGroupAlpha1; }
        [Serializable] sealed class Cull { public int m_LightPriority;public bool m_EnableOBBCullingBox,m_ShadowOnly,m_UseCullingDistance; }
        [Serializable] sealed class Platform { public int defaultParam; }
        [Serializable] sealed class Shadow { public Platform m_PlatformSpecificType; }
        [Serializable] sealed class Follow
        {
            public bool enabled,targetScaleUsed; public int followType;
            public string targetNodeName,targetSourceTransformPathId;
            public float[] positionOffsetWorld,localPositionRotatedByTargetQuaternion,localRotationEulerDegrees;
        }
        [Serializable] sealed class SourceLight
        {
            public string name,lightPathId,sourceAsset;
            public int nativeLightType,index;
            public float range,sourceSpecularIntensity,spotAngleDegrees,innerSpotAngleDegrees;
            public SourceTransform sourceTransform;
            public Npr NPR; public Cull cullingSource; public Shadow shadowSource; public Follow follow;
        }
        [Serializable] sealed class Source { public string schema;public int lightCount;public SourceLight[] lights; }
        [Serializable] sealed class ColorEntry { public string name,lightPathId;public float[] publishedRGBAtSourceSteadyAlpha1; }
        [Serializable] sealed class Colors { public string schema,status,sourceIdentitySha256;public ColorEntry[] lights; }
        [Serializable] sealed class Report
        {
            public string schema="endfield-isolated-punctual-publication-v1",qualification,status,sourceHash,colorsHash;
            public string snapshotPhase,cameraName;
            public Vector3 cameraPosition,cameraForward;
            public int originalLightCount,publishedCount,shadowDependentCount;
            public string[] identityOrder;
            public Vector4 state;
        }
        static Prepared activeInputs;
        public static EndfieldPunctualPublisher Configure(GameObject actor,Camera camera,string results)
        {
            if(!EndfieldOriginalMaterials.Enabled)return null;
            const string path="ProjectSettings/EndfieldPunctualInputs.json";
            if(!File.Exists(path))throw new FileNotFoundException("Prepare original punctual inputs before building.",path);
            var prepared=Read<Prepared>(path);
            Require(prepared.schema=="endfield-isolated-punctual-inputs-v1"&&prepared.entries?.Length==12,"Invalid prepared punctual input coverage.");
            Require(Hash(prepared.source)==prepared.sha256.ToUpperInvariant()&&Hash(prepared.colorsSource)==prepared.colorsSha256.ToUpperInvariant(),"Original light/color source hash changed.");
            var source=Read<Source>(prepared.source);var colors=Read<Colors>(prepared.colorsSource);
            Require(source.schema=="endfield-endmin-overview-lights-source-route-v1"&&source.lightCount==12&&source.lights?.Length==12
                &&colors.schema=="endfield-current-native-punctual-color-v1"&&colors.status=="PASS"&&colors.lights?.Length==12
                &&string.Equals(colors.sourceIdentitySha256,prepared.sha256,StringComparison.OrdinalIgnoreCase),"Mismatched original source provenance.");
            Require(prepared.entries.Select(e=>e.settings.sourceId).Distinct().Count()==12&&source.lights.Select(e=>e.lightPathId).Distinct().Count()==12,"Duplicate source identity.");
            foreach(var entry in prepared.entries)
            {
                var setting=entry.settings;
                var original=source.lights.Single(l=>l.lightPathId==setting.sourceId);
                var color=colors.lights.Single(l=>l.lightPathId==setting.sourceId);
                Require(entry.name==original.name&&entry.sourceCab==original.sourceAsset&&color.name==entry.name,"Light CAB/PPtr/name mismatch.");
                Require((original.nativeLightType==0||original.nativeLightType==2)&&!original.cullingSource.m_EnableOBBCullingBox
                    &&!original.cullingSource.m_ShadowOnly&&!original.cullingSource.m_UseCullingDistance,"Unsupported source geometry flags.");
                Require(setting.kind==(original.nativeLightType==0?EndfieldPunctualPublisher.Kind.Spot:EndfieldPunctualPublisher.Kind.Point)
                    &&(int)setting.nprKind==original.NPR.type&&setting.enabled
                    &&setting.priority==original.cullingSource.m_LightPriority&&setting.range==original.range
                    &&setting.specularMultiplier==original.sourceSpecularIntensity&&setting.falloffExponent==original.NPR.falloffExponent
                    &&setting.characterOnly==original.NPR.characterOnly&&setting.requiresShadow==(original.shadowSource.m_PlatformSpecificType.defaultParam!=0)
                    &&setting.shadowVisibilitySlice==original.index&&Matches(setting.npr,original.NPR.packedFloat4AtSteadyGroupAlpha1)
                    &&Matches(setting.publishedRGB,color.publishedRGBAtSourceSteadyAlpha1)
                    &&Matches(setting.authoredSourcePosition,original.sourceTransform.prefabRootRelativePosition)
                    &&Matches(setting.authoredSourceForward,original.sourceTransform.authoredForwardPlusZ),"Prepared values differ from original light/color: "+entry.name);
                if(original.nativeLightType==0)
                {
                    float outer=Mathf.Cos((original.spotAngleDegrees/360f)*Mathf.PI),inner=Mathf.Cos((original.innerSpotAngleDegrees/360f)*Mathf.PI);
                    Require(Mathf.Abs(setting.cosineOuter-outer)<2e-7f&&Mathf.Abs(setting.inverseCosineGap-1/(inner-outer))<1e-4f,"Source spot formula differs.");
                }
                var follow=original.follow;bool follows=follow!=null&&follow.enabled;
                var mode=!follows?EndfieldPunctualPublisher.FollowMode.Static:follow.followType==0
                    ?EndfieldPunctualPublisher.FollowMode.FixedWorldOffset:EndfieldPunctualPublisher.FollowMode.ParentWithoutScale;
                Require(setting.follow==mode&&(!follows||!follow.targetScaleUsed&&follow.followType>=0&&follow.followType<=1),"Unverified follower mode.");
                if(follows)
                {
                    Require(entry.referenceName==follow.targetNodeName&&entry.referencePathId==follow.targetSourceTransformPathId
                        &&Matches(setting.positionOffset,follow.followType==0?follow.positionOffsetWorld:follow.localPositionRotatedByTargetQuaternion),"Follower identity/offset differs.");
                    EndfieldOriginalSkinningFrames.GetFollowerReference(entry.referencePathId,entry.referenceName,out var reference,out var correction);
                    setting.followedReference=reference;setting.nativeToReference=correction;
                    if(follow.followType==1)
                    {
                        Require(Matches(entry.parentEuler,follow.localRotationEulerDegrees),"Follower Euler source changed.");
                        setting.parentRotationOffset=Quaternion.Euler(entry.parentEuler);
                    }
                }
            }
            var publisher=actor.AddComponent<EndfieldPunctualPublisher>();
            publisher.lights=prepared.entries.Select(e=>e.settings).ToArray();
            publisher.targetRenderers=actor.GetComponentsInChildren<Renderer>(true);
            publisher.sourceToWorld=EndfieldOriginalSkinningFrames.SourceToPreview;
            publisher.sourceEvidence=prepared.source+" SHA256="+prepared.sha256+"; native color producer "+prepared.colorsSource+" SHA256="+prepared.colorsSha256;
            publisher.orderEvidence="Current SetupState 0xc12cd58 -> closed NativeSort DefaultComparer 0xbd96158 -> comparer 0xc132078: priority descending, squared distance to current Camera.position ascending. See ZMD_unpack native/current-light-order-generics.json. Equal-key Fog order is rejected.";
            publisher.verifiedPriorityDistanceSort=true;
            publisher.Apply(camera);
            Require(publisher.LastPublishedCount==12,"Source punctual publication rejected: "+publisher.LastPublicationStatus);
            activeInputs=prepared;
            CaptureCameraSnapshot(actor,camera,results,"source-punctual-bindings.json","import, before source Overview camera is applied");
            return publisher;
        }
        public static void CaptureCameraSnapshot(GameObject actor,Camera camera,string results,string filename,string phase)
        {
            var publisher=actor.GetComponent<EndfieldPunctualPublisher>();
            if(publisher==null)return;
            Require(activeInputs!=null,"Source punctual snapshot needs original Configure in this builder session.");
            publisher.Apply(camera);
            var block=new MaterialPropertyBlock();publisher.targetRenderers[0].GetPropertyBlock(block);
            var metadata=block.GetVectorArray("_EndfieldPunctualMetadata");
            var report=new Report{qualification=activeInputs.qualification+" Snapshot uses explicit CPU Apply(camera), not GPU readback or a camera-event proof.",
                status=publisher.LastPublicationStatus,sourceHash=activeInputs.sha256,
                colorsHash=activeInputs.colorsSha256,snapshotPhase=phase,cameraName=camera.name,cameraPosition=camera.transform.position,cameraForward=camera.transform.forward,
                originalLightCount=12,publishedCount=publisher.LastPublishedCount,
                shadowDependentCount=publisher.LastShadowDependentCount,state=block.GetVector("_EndfieldPunctualState"),
                identityOrder=metadata.Take(12).Select(m=>publisher.lights[(int)m.w].sourceId).ToArray()};
            File.WriteAllText(Path.Combine(results,filename),JsonUtility.ToJson(report,true));
        }
        static T Read<T>(string path)=>JsonUtility.FromJson<T>(File.ReadAllText(path));
        static string Hash(string path){using(var sha=SHA256.Create())using(var stream=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");}
        static void Require(bool value,string reason){if(!value)throw new InvalidDataException(reason);}
        static bool Matches(Vector3 value,float[] source)=>source?.Length==3&&value.x==source[0]&&value.y==source[1]&&value.z==source[2];
        static bool Matches(Vector4 value,float[] source)=>source?.Length==4&&value.x==source[0]&&value.y==source[1]&&value.z==source[2]&&value.w==source[3];
    }
#pragma warning restore 0649
}
