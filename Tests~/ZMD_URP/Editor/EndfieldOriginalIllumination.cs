using System;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Tests
{
    // Only the isolated project consumes actor/game constants. The UPM is a data contract.
    public static class EndfieldOriginalIllumination
    {
        [Serializable] public class Slot { public Vector4 value; }
        [Serializable] public class Inputs
        {
            public string schema, source, sha256, sceneEvidence, sceneSource, sceneSha256;
            public bool frameCaptured;
            public Slot[] slots;
            public EndfieldIlluminationProfile.ChannelEvidence[] evidence;
            public Vector2 cameraBias;
            public Vector4 environment, exposure, directionalCustomData1;
        }
        public static EndfieldIlluminationPublisher Configure(GameObject actor, Camera camera, string generated, string results)
        {
            const string path="ProjectSettings/EndfieldIlluminationInputs.json";
            if (!EndfieldOriginalMaterials.Enabled || !File.Exists(path)) return null;
            var input=JsonUtility.FromJson<Inputs>(File.ReadAllText(path));
            if(input.schema!="endfield-isolated-illumination-inputs-v1" || input.slots?.Length!=17 || input.frameCaptured)
                throw new InvalidOperationException("Invalid source-static illumination DTO.");
            var profile=ScriptableObject.CreateInstance<EndfieldIlluminationProfile>();
            profile.name="Endmin Overview - source static stack with explicit frame adapters";
            profile.characterParams=input.slots.Select(s=>s.value).ToArray();
            profile.evidence=input.evidence;profile.permitConstructorFallbacks=true;
            profile.cameraFollow=true;profile.cameraFollowBias=input.cameraBias;
            profile.sourceEvidence=input.source+" SHA256="+input.sha256+"; static actor Overview over upper30001/base30000; not a captured frame.";
            profile.environmentGlobalParams0=input.environment;profile.exposureWithMiscParams=input.exposure;
            profile.nativeDirectionalInputs=true;profile.directionalCustomData1=input.directionalCustomData1;
            profile.sceneInputEvidence=input.sceneEvidence+" Scene DTO "+input.sceneSource+" SHA256="+input.sceneSha256;
            profile.characterCubemap=EndfieldOriginalCubemap.Import(results,out string cubeEvidence);
            profile.cubemapEvidence=cubeEvidence;
            profile.allowURPAdditionalLights=false;
            EndfieldCapturedSceneShadow.Configure(profile,results);
            EndfieldCapturedSampling.Configure(profile,results);
            if(!profile.CanPublish(out string error))throw new InvalidOperationException(error);
            AssetDatabase.CreateAsset(profile,generated+"/EndminOverviewIllumination.asset");
            var publisher=actor.AddComponent<EndfieldIlluminationPublisher>();
            publisher.profile=profile;publisher.targetRenderers=actor.GetComponentsInChildren<Renderer>(true);
            publisher.permitGeometricProbeAdapter=false;
            EndfieldOriginalSkinningFrames.BindOrigin(publisher);
            foreach(var material in publisher.targetRenderers.SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Distinct())
                if(material.HasProperty("_NativeIllumination"))material.SetFloat("_NativeIllumination",1);
            publisher.Apply(camera);
            File.WriteAllText(Path.Combine(results,"illumination-profile-inputs.json"),JsonUtility.ToJson(input,true));
            File.WriteAllText(Path.Combine(results,"illumination-publication.txt"),publisher.LastPublicationStatus+"\n"+profile.sourceEvidence+"\n"+profile.sceneInputEvidence);
            return publisher;
        }
    }
}
