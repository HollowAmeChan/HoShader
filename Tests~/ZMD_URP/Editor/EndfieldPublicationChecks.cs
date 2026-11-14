using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Independent publication/lifecycle and manifest negative controls; no draw or scene replacement.</summary>
    public static class EndfieldPublicationChecks
    {
        [Serializable] sealed class Check { public string name, detail; public bool passed; }
        [Serializable] sealed class Report
        {
            public string schema="endfield-publication-contract-checks-v1",unity,error;
            public string boundary="Checks real Unity renderer/material-index MPBs, component lifecycle and source DTO pass replay. Camera routes use Apply(camera); this does not claim a rendered camera-event test or image parity. Cubemap negative controls contain generated numeric bytes only.";
            public bool passed;
            public int expectedChecks=56;
            public List<Check> checks=new List<Check>();
        }
        static Report report;
        static readonly List<Object> owned=new List<Object>();
        static readonly int Tint=Shader.PropertyToID("_BaseColor"), Foreign=Shader.PropertyToID("_PublicationForeignSentinel");
        static readonly int State=Shader.PropertyToID("_EndfieldIlluminationState");
        static readonly int Skin=Shader.PropertyToID("_SkinNativeReferenceFrameEnabled"), Hair=EndfieldHairReferenceFrame.EnabledId;
        static readonly Color[] Tints={new Color(.11f,.29f,.43f,1),new Color(.73f,.17f,.31f,1),new Color(.23f,.83f,.47f,1)};

        [MenuItem("HoShader/Endfield/Run publication contract checks")]
        public static void Run()
        {
            report=new Report{unity=Application.unityVersion};owned.Clear();
            string output=Path.GetFullPath("TestResults/PublicationChecks");
            try
            {
                Directory.CreateDirectory(output);
                var profile=ValidProfile();
                FiniteChecks(profile);
                PublicationChecks(profile);
                ManifestChecks();
                PassReplayChecks(output);
            }
            catch(Exception e){report.error=e.ToString();}
            finally
            {
                foreach(var item in owned.AsEnumerable().Reverse())if(item!=null)Object.DestroyImmediate(item);
                owned.Clear();
            }
            report.passed=string.IsNullOrEmpty(report.error)&&report.checks.Count==report.expectedChecks&&report.checks.All(c=>c.passed);
            try{Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"publication-checks.json"),JsonUtility.ToJson(report,true));}
            catch(Exception e){report.passed=false;report.error=(report.error??"")+"\nReport write: "+e;}
            string summary="ZMD_PUBLICATION_CHECKS "+(report.passed?"PASS ":"FAIL ")+output+" checks="+report.checks.Count+" "+report.error;
            if(report.passed)Debug.Log(summary);else Debug.LogError(summary);
            if(Application.isBatchMode)EditorApplication.Exit(report.passed?0:1);
        }
        static T Keep<T>(T value) where T:Object{owned.Add(value);return value;}
        static GameObject NewObject(string name)=>Keep(new GameObject(name){hideFlags=HideFlags.HideAndDontSave});
        static void That(string name,bool passed,string detail="")=>report.checks.Add(new Check{name=name,passed=passed,detail=detail});
        static bool Near(Vector4 a,Vector4 b)=>Vector4.Distance(a,b)<1e-6f;
        static bool Near(Color a,Color b)=>Near((Vector4)a,(Vector4)b);
        static EndfieldIlluminationProfile ValidProfile()
        {
            var p=Keep(ScriptableObject.CreateInstance<EndfieldIlluminationProfile>());
            p.characterParams=Enumerable.Repeat(Vector4.one,17).ToArray();p.characterParams[1]=new Vector4(0,1,0,1);
            p.evidence=Enumerable.Range(0,68).Select(i=>new EndfieldIlluminationProfile.ChannelEvidence{
                channel="CP"+(i/4)+"."+"xyzw"[i%4],status=EndfieldIlluminationProfile.EvidenceStatus.Adapter,source="Generated publication fixture"}).ToArray();
            p.cameraFollow=true;p.cameraFollowBias=new Vector2(32,-19);p.nativeDirectionalInputs=true;
            p.directionalDirection=new Vector4(0,-1,0,0);p.directionalCustomData1=Vector4.one;
            p.environmentGlobalParams0=Vector4.one;p.exposureWithMiscParams=Vector4.one;
            p.autoIVMain=p.autoIVSkin=Vector4.one;p.sceneInputEvidence="Generated publication fixture; no game profile.";
            p.characterCubemap=Keep(new Cubemap(1,TextureFormat.RGBA32,false));p.cubemapEvidence="Generated one-pixel binding fixture; no native-cube claim.";
            return p;
        }
        static void FiniteChecks(EndfieldIlluminationProfile p)
        {
            That("Finite complete profile publishes",p.CanPublish(out _));
            p.directionalShadowStrength=float.NaN;That("NaN shadow strength rejected",!p.CanPublish(out _));p.directionalShadowStrength=1;
            var bias=p.cameraFollowBias;p.cameraFollowBias=new Vector2(float.NaN,0);That("NaN camera-follow bias rejected",!p.CanPublish(out _));p.cameraFollowBias=bias;
            p.directionalCustomData1=new Vector4(1,1,float.PositiveInfinity,1);That("Nonfinite native radiance rejected",!p.CanPublish(out _));p.directionalCustomData1=Vector4.one;
            p.nativeDirectionalDirection=true;p.directionalDirection=new Vector4(float.NaN,-1,0,0);That("Nonfinite enabled native direction rejected",!p.CanPublish(out _));p.directionalDirection=new Vector4(0,-1,0,0);p.nativeDirectionalDirection=false;
            p.characterParams[1]=new Vector4(0,0,0,1);p.resolvedAutoIV=true;
            p.autoIVMain=new Vector4(1,1,1,float.NaN);That("NaN resolved Auto IV intensity rejected",!p.CanPublish(out _));p.autoIVMain=Vector4.one;
            p.autoIVSkin=new Vector4(float.NaN,1,1,1);That("NaN resolved Auto IV tint rejected",!p.CanPublish(out _));p.autoIVSkin=Vector4.one;
            p.characterParams[1]=new Vector4(0,1,0,1);p.resolvedAutoIV=false;
            That("Restored finite profile publishes",p.CanPublish(out _));
        }
        static void PublicationChecks(EndfieldIlluminationProfile profile)
        {
            var shader=Shader.Find("HoShader/Endfield/URP/Character");
            if(shader==null)throw new InvalidOperationException("Production Endfield shader missing.");
            var material=Keep(new Material(shader));
            var owner=NewObject("Publication contract fixture");var targetObject=NewObject("Three material renderer");targetObject.transform.SetParent(owner.transform,false);
            var target=targetObject.AddComponent<MeshRenderer>();target.sharedMaterials=new[]{material,material,material};
            var scratch=new MaterialPropertyBlock();
            for(int level=-1;level<=1;level++)
            {
                scratch.Clear();scratch.SetColor(Tint,Tints[level+1]);scratch.SetFloat(Foreign,23+level);
                if(level<0)target.SetPropertyBlock(scratch);else target.SetPropertyBlock(scratch,level);
            }
            var cameraA=NewObject("Publication camera A").AddComponent<Camera>();cameraA.transform.rotation=Quaternion.Euler(10,70,0);
            var cameraB=NewObject("Publication camera B").AddComponent<Camera>();cameraB.transform.rotation=Quaternion.Euler(45,-30,0);
            cameraA.enabled=cameraB.enabled=false;
            var publisher=owner.AddComponent<EndfieldIlluminationPublisher>();publisher.profile=profile;publisher.targetRenderers=new Renderer[]{target};publisher.permitGeometricProbeAdapter=true;
            var skin=owner.AddComponent<EndfieldSkinReferenceFrame>();skin.referenceFrame=owner.transform;skin.nativeToReference=Matrix4x4.Scale(new Vector3(2,3,4));skin.sourceEvidence="Generated adapter fixture";skin.targetRenderers=new Renderer[]{target};
            var hair=owner.AddComponent<EndfieldHairReferenceFrame>();hair.referenceFrame=owner.transform;hair.nativeToReference=Matrix4x4.Scale(new Vector3(5,6,7));hair.sourceEvidence="Generated frame fixture";hair.targetRenderers=new Renderer[]{target};
            publisher.Apply(cameraA);skin.Apply();hair.Apply();
            VerifyLevels(target,"Initial publish",1,1,1);
            bool axes=true;
            for(int level=-1;level<=1;level++)
            {
                if(level<0)target.GetPropertyBlock(scratch);else target.GetPropertyBlock(scratch,level);
                axes&=Near(scratch.GetVector("_SkinNativeReferenceFrameX"),new Vector4(2,0,0,0))
                    &&Near(scratch.GetVector("_SkinNativeReferenceFrameY"),new Vector4(0,3,0,0))
                    &&Near(scratch.GetVector("_SkinNativeReferenceFrameZ"),new Vector4(0,0,4,0))
                    &&Near(scratch.GetVector("_SkinNativeReferenceFrameOrigin"),new Vector4(0,0,0,1))
                    &&Near(scratch.GetVector(EndfieldHairReferenceFrame.XId),new Vector4(5,0,0,0))
                    &&Near(scratch.GetVector(EndfieldHairReferenceFrame.YId),new Vector4(0,6,0,0))
                    &&Near(scratch.GetVector(EndfieldHairReferenceFrame.ZId),new Vector4(0,0,7,0));
            }
            That("Scaled frame columns reach both MPB precedence levels",axes);
            target.GetPropertyBlock(scratch,2);That("Initially empty material slot remains empty",scratch.isEmpty);
            Vector3 expectedA=EndfieldIlluminationProfile.CameraFollowDirection(cameraA.transform.forward,profile.cameraFollowBias);
            VerifyDirection(target,expectedA,"Camera A");
            publisher.Apply(cameraB);Vector3 expectedB=EndfieldIlluminationProfile.CameraFollowDirection(cameraB.transform.forward,profile.cameraFollowBias);
            VerifyDirection(target,expectedB,"Camera B");
            That("Two camera routes produce different CP11",Vector3.Distance(expectedA,expectedB)>.1f);
            publisher.verifiedPaletteOrigin=cameraA.transform;publisher.verifiedPaletteOriginLocalOffset=new Vector3(.12f,-.23f,.34f);
            publisher.paletteOriginEvidence="Generated explicit native-origin coordinate fixture";publisher.permitGeometricProbeAdapter=false;
            publisher.Apply(cameraB);bool originPublished=true;
            Vector3 expectedOrigin=cameraA.transform.TransformPoint(publisher.verifiedPaletteOriginLocalOffset);
            for(int level=-1;level<=1;level++)
            {
                if(level<0)target.GetPropertyBlock(scratch);else target.GetPropertyBlock(scratch,level);
                originPublished&=scratch.GetVector(State).x==1&&scratch.GetVector(State).z==1
                    &&Vector3.Distance(scratch.GetVector("_EndfieldIlluminationPaletteOrigin"),expectedOrigin)<1e-6f;
            }
            That("Verified native-origin local coordinate reaches both MPB levels",originPublished);
            publisher.verifiedPaletteOriginLocalOffset=new Vector3(float.NaN,0,0);publisher.Apply(cameraB);target.GetPropertyBlock(scratch);
            That("Invalid native-origin offset disables source-only publication",scratch.GetVector(State).x==0);
            publisher.verifiedPaletteOriginLocalOffset=Vector3.zero;publisher.paletteOriginEvidence="";publisher.Apply(cameraB);target.GetPropertyBlock(scratch);
            That("Missing native-origin evidence disables source-only publication",scratch.GetVector(State).x==0);
            publisher.verifiedPaletteOrigin=null;publisher.permitGeometricProbeAdapter=true;publisher.Apply(cameraB);
            publisher.enabled=false;VerifyLevels(target,"Publisher disable",0,1,1);
            publisher.Apply(cameraA);VerifyLevels(target,"Disabled explicit Apply",0,1,1);
            publisher.enabled=true;publisher.Apply(cameraA);
            publisher.targetRenderers=Array.Empty<Renderer>();publisher.Apply(cameraA);VerifyLevels(target,"Removed publisher target",0,1,1);
            That("Empty publisher target status is explicit",publisher.LastPublicationStatus=="No target renderers.");
            publisher.targetRenderers=new Renderer[]{target};publisher.Apply(cameraA);
            skin.targetRenderers=Array.Empty<Renderer>();skin.Apply();VerifyLevels(target,"Removed Skin target",1,0,1);
            skin.targetRenderers=new Renderer[]{target};skin.Apply();skin.enabled=false;skin.Apply();VerifyLevels(target,"Disabled Skin Apply",1,0,1);
            skin.enabled=true;skin.Apply();
            hair.targetRenderers=Array.Empty<Renderer>();hair.Apply();VerifyLevels(target,"Removed Hair target",1,1,0);
            hair.targetRenderers=new Renderer[]{target};hair.Apply();hair.enabled=false;hair.Apply();VerifyLevels(target,"Disabled Hair Apply",1,1,0);
            hair.enabled=true;hair.Apply();
            skin.nativeToReference=Matrix4x4.zero;skin.Apply();VerifyLevels(target,"Invalid Skin matrix clears",1,0,1);
            skin.nativeToReference=Matrix4x4.identity;skin.Apply();
            profile.directionalShadowStrength=float.NaN;publisher.Apply(cameraA);VerifyLevels(target,"Invalid profile clears publication",0,1,1);profile.directionalShadowStrength=1;
            publisher.Apply(cameraA);owner.SetActive(false);VerifyLevels(target,"Inactive owner clears all components",0,0,0);
            owner.SetActive(true);publisher.Apply(cameraB);skin.Apply();hair.Apply();VerifyLevels(target,"Re-enabled components publish",1,1,1);
            // A slot block added after the original publication must receive
            // current state on the next update, without importing another tint.
            scratch.Clear();scratch.SetColor(Tint,Color.yellow);scratch.SetFloat(Foreign,99);target.SetPropertyBlock(scratch,2);
            publisher.Apply(cameraB);skin.Apply();hair.Apply();target.GetPropertyBlock(scratch,2);
            That("New material-index block receives all three publishers",scratch.GetVector(State).x==1&&scratch.GetFloat(Skin)==1&&scratch.GetFloat(Hair)==1
                &&Near(scratch.GetColor(Tint),Color.yellow)&&scratch.GetFloat(Foreign)==99);
            publisher.enabled=skin.enabled=hair.enabled=false;target.GetPropertyBlock(scratch,2);
            That("New material-index block also clears without losing tint",scratch.GetVector(State).x==0&&scratch.GetFloat(Skin)==0&&scratch.GetFloat(Hair)==0
                &&Near(scratch.GetColor(Tint),Color.yellow)&&scratch.GetFloat(Foreign)==99);
        }
        static void VerifyDirection(Renderer target,Vector3 expected,string name)
        {
            var block=new MaterialPropertyBlock();bool equal=true;
            for(int level=-1;level<=1;level++)
            {if(level<0)target.GetPropertyBlock(block);else target.GetPropertyBlock(block,level);equal&=Vector3.Distance((Vector3)block.GetVector("_EndfieldCharacterParams11"),expected)<1e-6f;}
            That(name+" CP11 reaches both MPB precedence levels",equal);
        }
        static void VerifyLevels(Renderer target,string stage,float state,float skin,float hair)
        {
            var block=new MaterialPropertyBlock();bool flags=true,preserved=true;
            for(int level=-1;level<=1;level++)
            {
                if(level<0)target.GetPropertyBlock(block);else target.GetPropertyBlock(block,level);
                flags&=block.GetVector(State).x==state&&block.GetFloat(Skin)==skin&&block.GetFloat(Hair)==hair;
                flags&=block.GetFloat("_EndfieldCharacterCubemapValid")==state;
                preserved&=Near(block.GetColor(Tint),Tints[level+1])&&block.GetFloat(Foreign)==23+level;
            }
            That(stage+" own flags match at renderer and material slots",flags);
            That(stage+" preserves foreign tint and sentinel",preserved);
        }
        static void Reject(string name,Action action)
        {
            try{action();That(name,false,"Expected InvalidDataException but validation returned.");}
            catch(InvalidDataException){That(name,true);}
        }
        static EndfieldOriginalCubemap.Document Clone(EndfieldOriginalCubemap.Document value)=>JsonUtility.FromJson<EndfieldOriginalCubemap.Document>(JsonUtility.ToJson(value));
        static void ManifestChecks()
        {
            byte[] bytes=new byte[131232];for(int i=0;i<bytes.Length;i++)bytes[i]=(byte)((i*37+11)&255);
            var p=new EndfieldOriginalCubemap.Payload{name="NumericFixture",relativePath="generated.bytes",formatName="BC6H",format=24,
                width=128,height=128,mipCount=8,imageCount=6,bytes=bytes.Length,sha256=Hash(bytes),slices=new EndfieldOriginalCubemap.Slice[48]};
            int offset=0;
            for(int i=0;i<48;i++)
            {
                int mip=i%8,size=Math.Max(1,128>>mip),count=Math.Max(1,(size+3)/4)*Math.Max(1,(size+3)/4)*16;
                p.slices[i]=new EndfieldOriginalCubemap.Slice{face=i/8,mip=mip,width=size,height=size,offset=offset,bytes=count,sha256=Hash(bytes,offset,count)};offset+=count;
            }
            var doc=new EndfieldOriginalCubemap.Document{schema="endfield-native-cubemap-payloads-v1",cubemaps=new[]{p}};
            EndfieldOriginalCubemap.ValidateDocument(doc);EndfieldOriginalCubemap.ValidatePayload(p,bytes);That("Generated complete 48-slice cube contract passes",true);
            var changed=Clone(doc);changed.cubemaps=Array.Empty<EndfieldOriginalCubemap.Payload>();Reject("Empty cube array fails closed",()=>EndfieldOriginalCubemap.ValidateDocument(changed));
            changed=Clone(doc);changed.cubemaps[0].slices=Array.Empty<EndfieldOriginalCubemap.Slice>();Reject("Empty slice array fails closed",()=>EndfieldOriginalCubemap.ValidateDocument(changed));
            changed=Clone(doc);changed.schema="wrong";Reject("Wrong cube schema rejected",()=>EndfieldOriginalCubemap.ValidateDocument(changed));
            changed=Clone(doc);changed.cubemaps[0].slices=changed.cubemaps[0].slices.Take(47).ToArray();Reject("Missing face/mip slice rejected",()=>EndfieldOriginalCubemap.ValidateDocument(changed));
            changed=Clone(doc);changed.cubemaps[0].slices[8].face=0;Reject("Duplicate face/mip rejected",()=>EndfieldOriginalCubemap.ValidateDocument(changed));
            changed=Clone(doc);changed.cubemaps[0].slices[0].offset=1;Reject("Noncontiguous payload range rejected",()=>EndfieldOriginalCubemap.ValidateDocument(changed));
            changed=Clone(doc);changed.cubemaps[0].sha256=new string('0',64);Reject("Incorrect full payload hash rejected",()=>EndfieldOriginalCubemap.ValidatePayload(changed.cubemaps[0],bytes));
            changed=Clone(doc);changed.cubemaps[0].slices[0].sha256=new string('0',64);Reject("Incorrect slice hash rejected",()=>EndfieldOriginalCubemap.ValidatePayload(changed.cubemaps[0],bytes));
            var corrupt=(byte[])bytes.Clone();corrupt[0]^=1;Reject("Changed payload bytes rejected",()=>EndfieldOriginalCubemap.ValidatePayload(p,corrupt));
        }
        static void PassReplayChecks(string output)
        {
            EndfieldOriginalMaterials.BeginImport(Path.Combine(output,"OriginalInputs"));
            var shader=Shader.Find("HoShader/Endfield/URP/Character");if(shader==null)throw new InvalidOperationException("Production shader missing for pass replay.");
            var cloth=Keep(new Material(shader));cloth.SetFloat("_Surface",1);EndfieldMaterialUtility.Validate(cloth,true);cloth.SetShaderPassEnabled("ShadowCaster",false);
            EndfieldOriginalMaterials.ApplyRenderState(cloth,"M_actor_endminf_cloth_02");
            That("Actual Cloth02 DTO restores enabled ShadowCaster",cloth.GetShaderPassEnabled("ShadowCaster"));
            That("Actual Cloth02 DTO keeps DepthOnly disabled",!cloth.GetShaderPassEnabled("DepthOnly"));
            var hair=Keep(new Material(shader));hair.SetShaderPassEnabled("ShadowCaster",true);
            EndfieldOriginalMaterials.ApplyRenderState(hair,"M_actor_endminf_hairt_01");
            That("Actual HairT DTO disables ShadowCaster",!hair.GetShaderPassEnabled("ShadowCaster"));
        }
        static string Hash(byte[] bytes,int start=0,int count=-1)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes,start,count<0?bytes.Length:count)).Replace("-","");}
    }
}
