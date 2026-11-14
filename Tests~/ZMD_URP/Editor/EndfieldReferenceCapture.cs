using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    // Local research harness. The third-party shader source is copied explicitly
    // into the ignored project by Preview.ps1 -Action Reference, never the UPM.
    public static class EndfieldReferenceCapture
    {
        static readonly Dictionary<Material,Material> references = new Dictionary<Material,Material>();
        static readonly List<string> evidence = new List<string>();
        static string output;
        static Camera camera;
        static GameObject character;
        static int tick;
        static bool alignSourceCp;
        static Vector3 fullPosition;
        static Quaternion fullRotation;
        static float fullFov;

        const string OriginalRoot="Assets/EndfieldLocal/Original";
        const string PayloadManifest=OriginalRoot+"/unity_texture_payloads.json";
        [Serializable] sealed class TextureBinding
        {
            public string renderer,material,shader,slot,bindingSource,textureName,assetPath,dimension,textureFormat,graphicsFormat;
            public bool rendererEnabled,activeInHierarchy,bound,sRGB;
            public int materialSlotIndex,width,height,mips,textureInstanceId;
            public Vector2 scale,offset;
            public string representation,nativePayloadName,nativePayloadRelativeSource,nativePayloadAbsoluteSource;
            public string expectedNativeAssetPath,nativePayloadSourceCab;
            public long nativePayloadSourcePathId;
            public string expectedPayloadSha256,boundRawSha256,rawVerificationError;
            public int expectedPayloadBytes,boundRawBytes;
            public bool nativePayloadAssetPathMatches,nativePayloadVerified;
        }
        [Serializable] sealed class TextureSnapshot
        {
            public string phase,capturedAtUtc;
            public int bindings,boundTextures,sourcePayloadBindings,nativePayloadBindings,verifiedNativePayloadBindings;
            public List<TextureBinding> slots=new List<TextureBinding>();
        }
        [Serializable] sealed class TextureAudit
        {
            public string schema="endfield-reference-texture-binding-audit-v1";
            public string sourceBuild,sourceClosureAbsolutePath,manifestAssetPath,manifestAbsolutePath,manifestSha256;
            public bool nativePayloadManifestAvailable;
            public string scope="Actual material texture bindings observed before the first draw of each comparison phase. Binding evidence is not proof of pass coverage or shader sampling; disabled renderers remain explicitly marked.";
            public List<TextureSnapshot> snapshots=new List<TextureSnapshot>();
        }
        [Serializable] sealed class PayloadProvenance
        { public string name=null,sourceCab=null; public long sourcePathId=0; }
        [Serializable] sealed class PayloadProvenanceDocument
        { public string input=null; public PayloadProvenance[] textures=null; }
        static TextureAudit textureAudit;
        static EndfieldOriginalTexturePayloads.Document payloadDocument;
        static PayloadProvenanceDocument payloadProvenance;

        public static void Run()
        {
            try
            {
                ShaderUtil.allowAsyncCompilation=false;
                output=Path.GetFullPath("TestResults/ReferenceComparison");Directory.CreateDirectory(output);
                // Reference initialization must not overwrite the package audit.
                EndfieldOriginalMaterials.BeginImport(Path.Combine(output,"OriginalInputs"));
                InitializeTextureAudit();
                EditorSceneManager.OpenScene("Assets/EndfieldPreview/EndministratorPreview.unity");
                camera=Camera.main;character=GameObject.Find("Endministrator - animated material study");
                if(camera==null||character==null)throw new InvalidOperationException("Build the animated preview first.");
                var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                var rendererAsset=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/EndfieldPreview/PreviewRenderer.asset");
                if(pipeline==null||rendererAsset==null||rendererAsset.rendererFeatures.Count!=0)
                    throw new InvalidOperationException("A feature-free URP preview is required.");
                var animator=character.GetComponent<Animator>();animator.enabled=false;
                var clip=animator.runtimeAnimatorController.animationClips.First(c=>c.name.Contains("overview_loop"));
                clip.SampleAnimation(character,0.5f);character.GetComponent<EndfieldHeadBasis>().Apply();
                // Show the actual face in both paths. Visor state is identical.
                foreach(var r in character.GetComponentsInChildren<Renderer>(true))
                    if(r.name.Contains("cloth_03_lod0")||r.name.Contains("cloth_05_lod0"))r.enabled=false;
                fullPosition=camera.transform.position;fullRotation=camera.transform.rotation;fullFov=camera.fieldOfView;
                evidence.Add("Same mesh, source textures, pose t=0.5, camera, scene lights, Volume, and renderer. Zero Renderer Features. Character-cubemap bindings are recorded separately; the stage reflection cube is a distinct resource.");
                evidence.Add("Both paths use current-build material DTO values. Actual texture asset paths, formats, sRGB, mip counts and native-payload raw hashes are recorded per slot in texture-bindings.json; reference input is never back-converted from package controls.");
                evidence.Add("HGRP Fix reference uses its own default CharacterParams, not recovered game controller values; visual differences are not a game-parity score.");
                alignSourceCp=false;
                tick=-5;EditorApplication.update+=Tick;
            }
            catch(Exception e){Finish(e);}
        }

        static void Tick()
        {
            try
            {
                if(++tick<0){EditorApplication.QueuePlayerLoopUpdate();return;}
                if(tick==0){RecordTextureBindings("package-before-first-draw");Capture("01-package-full",false);Capture("02-package-face",true);Convert();}
                if(tick==3){RecordTextureBindings("hgrp-reference-before-first-draw");Capture("03-hgrp-fix-full",false);Capture("04-hgrp-fix-face",true);alignSourceCp=true;}
                if(tick==6){RecordTextureBindings("hgrp-source-cp-experiment-before-first-draw");Capture("05-hgrp-source-cp-full",false);Capture("06-hgrp-source-cp-face",true);Finish(null);return;}
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }

        static void Convert()
        {
            var illumination=character.GetComponent<EndfieldIlluminationPublisher>();
            var sourceCube=illumination!=null&&illumination.profile!=null?illumination.profile.characterCubemap:null;
            bool nativeCube=sourceCube!=null&&!string.IsNullOrWhiteSpace(illumination.profile.cubemapEvidence);
            foreach(var renderer in character.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterials=renderer.sharedMaterials.Select(source=>
                {
                    if(source==null||source.shader.name!="HoShader/Endfield/URP/Character")return source;
                    if(references.TryGetValue(source,out var cached))return cached;
                    int type=Mathf.RoundToInt(source.GetFloat("_MaterialType"));
                    if(type==5)return source;
                    string shaderName=type==0||type==2?"HGRP/CharacterNPR_Skin_Fix":
                        type==3?"HGRP/CharacterNPR_Hair_Fix":type==4?"HGRP/CharacterNPR_Eye_Fix":"HGRP/CharacterNPR_Fix";
                    var shader=Shader.Find(shaderName);if(shader==null)throw new InvalidOperationException("Missing local reference "+shaderName);
                    var target=new Material(shader){name=source.name+"_HGRP_REFERENCE"};references[source]=target;
                    string originalName=source.name.EndsWith("_ZMD",StringComparison.Ordinal)
                        ?source.name.Substring(0,source.name.Length-4):source.name;
                    if(!EndfieldOriginalMaterials.ApplyToReference(target,originalName))
                        throw new InvalidOperationException("No exact original material DTO for reference "+originalName);
                    if(target.HasProperty("_EnableOutline"))target.SetFloat("_EnableOutline",0); // isolate the surface equations
                    if(target.HasProperty("_CharMaxCubemap"))
                    {
                        target.SetTexture("_CharMaxCubemap",nativeCube?sourceCube:RenderSettings.customReflectionTexture);
                        evidence.Add(originalName+" _CharMaxCubemap="+(nativeCube?AssetDatabase.GetAssetPath(sourceCube)+"; same original profile resource as the package; "+illumination.profile.cubemapEvidence
                            :"STAGE REFLECTION ADAPTER; original profile cubemap unavailable; cube inputs are not equivalent."));
                    }
                    evidence.Add(originalName+" -> "+shaderName+" original DTO applied; queue="+target.renderQueue+" keywords="+string.Join(",",target.shaderKeywords));
                    return target;
                }).ToArray();
                var head=character.GetComponent<EndfieldHeadBasis>();
                var basis=head.head!=null?head.head:character.transform;
                Vector3 f=basis.TransformDirection(head.localForward).normalized;
                Vector3 up=basis.TransformDirection(head.localUp).normalized;
                var block=new MaterialPropertyBlock();renderer.GetPropertyBlock(block);
                block.SetVector("_FaceForward",f);block.SetVector("_FaceRight",Vector3.Cross(up,f).normalized);
                renderer.SetPropertyBlock(block);
            }
        }

        static void Capture(string name,bool portrait)
        {
            camera.transform.SetPositionAndRotation(fullPosition,fullRotation);camera.fieldOfView=fullFov;
            if(portrait)EndfieldMenuStage.ConfigureSourceCamera(camera,EndfieldMenuStage.CameraPreset.ActiveClosePortrait);
            var publisher=character.GetComponent<EndfieldIlluminationPublisher>();
            if(publisher!=null)publisher.Apply(camera);
            if(alignSourceCp && publisher!=null && publisher.profile!=null)
            {
                var profile=publisher.profile;
                foreach(var m in references.Values)
                {
                    for(int slot=0;slot<17;slot++)
                    {
                        string property="_CharacterParams"+slot;if(!m.HasProperty(property))continue;
                        Vector4 value=profile.characterParams[slot];
                        if(slot==11&&profile.cameraFollow)
                        {
                            Vector3 direction=EndfieldIlluminationProfile.CameraFollowDirection(camera.transform.forward,profile.cameraFollowBias);
                            value.x=direction.x;value.y=direction.y;value.z=direction.z;
                        }
                        m.SetVector(property,value);
                    }
                    if(m.HasProperty("_EnvironmentGlobalParams0"))m.SetVector("_EnvironmentGlobalParams0",profile.environmentGlobalParams0);
                    if(m.HasProperty("_ExposureParams"))m.SetVector("_ExposureParams",profile.exposureWithMiscParams);
                }
                evidence.Add(name+": source-static CP experiment. Only properties exposed by the historical Fix shader are assigned. Its lightInt=1 and independent face-frame adapter are retained; this is not matching native globals or a game-parity score.");
            }
            int width=portrait?1000:1200,height=portrait?1000:1400;
            var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGBHalf){antiAliasing=4};rt.Create();
            var previous=RenderTexture.active;var texture=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,width,height),0,0);texture.Apply();
                var pixels=texture.GetPixels();int invalid=pixels.Count(c=>float.IsNaN(c.r)||float.IsInfinity(c.r)||float.IsNaN(c.g)||float.IsInfinity(c.g)||float.IsNaN(c.b)||float.IsInfinity(c.b));
                if(invalid!=0)throw new InvalidOperationException(name+" nonfinite="+invalid);
                var png=new Texture2D(width,height,TextureFormat.RGB24,false);
                png.SetPixels(pixels.Select(c=>c.gamma).ToArray());png.Apply();File.WriteAllBytes(Path.Combine(output,name+".png"),png.EncodeToPNG());Object.DestroyImmediate(png);
                evidence.Add(name+" finite pixels; full-frame float readback.");
            }
            finally{RenderTexture.active=previous;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(texture);}
        }

        static void InitializeTextureAudit()
        {
            textureAudit=new TextureAudit
            {
                nativePayloadManifestAvailable=EndfieldOriginalTexturePayloads.Available,
                manifestAssetPath=PayloadManifest,
                manifestAbsolutePath=Path.GetFullPath(PayloadManifest)
            };
            payloadDocument=null;payloadProvenance=null;
            if(textureAudit.nativePayloadManifestAvailable)
            {
                byte[] bytes=File.ReadAllBytes(PayloadManifest);
                textureAudit.manifestSha256=Hash(bytes);
                payloadDocument=JsonUtility.FromJson<EndfieldOriginalTexturePayloads.Document>(File.ReadAllText(PayloadManifest));
                if(payloadDocument==null||payloadDocument.schema!="endfield-unity-texture-payloads-v1"||payloadDocument.failures!=0)
                    throw new InvalidDataException("Invalid source texture payload manifest for reference audit.");
                textureAudit.sourceBuild=payloadDocument.sourceBuild;
                payloadProvenance=JsonUtility.FromJson<PayloadProvenanceDocument>(File.ReadAllText(PayloadManifest));
                textureAudit.sourceClosureAbsolutePath=payloadProvenance?.input;
            }
            WriteTextureAudit();
        }

        static void RecordTextureBindings(string phase)
        {
            var snapshot=new TextureSnapshot{phase=phase,capturedAtUtc=DateTime.UtcNow.ToString("O")};
            // Do not reuse a previous phase's hash: the snapshot must describe
            // the texture object that is actually bound at this phase.
            var rawHashes=new Dictionary<int,string>();
            var rawSizes=new Dictionary<int,int>();
            foreach(var renderer in character.GetComponentsInChildren<Renderer>(true))
            {
                var rendererBlock=new MaterialPropertyBlock();renderer.GetPropertyBlock(rendererBlock);
                var materials=renderer.sharedMaterials;
                for(int materialIndex=0;materialIndex<materials.Length;materialIndex++)
                {
                    var material=materials[materialIndex];if(material==null)continue;
                    var materialBlock=new MaterialPropertyBlock();renderer.GetPropertyBlock(materialBlock,materialIndex);
                    var effectiveBlock=materialBlock.isEmpty?rendererBlock:materialBlock;
                    var shader=material.shader;
                    for(int index=0;index<shader.GetPropertyCount();index++)
                    {
                        if(shader.GetPropertyType(index)!=ShaderPropertyType.Texture)continue;
                        string slot=shader.GetPropertyName(index);
                        bool overridden=effectiveBlock.HasTexture(Shader.PropertyToID(slot));
                        var texture=overridden?effectiveBlock.GetTexture(slot):material.GetTexture(slot);
                        var row=new TextureBinding
                        {
                            renderer=AnimationUtility.CalculateTransformPath(renderer.transform,character.transform),
                            rendererEnabled=renderer.enabled,activeInHierarchy=renderer.gameObject.activeInHierarchy,
                            material=material.name,materialSlotIndex=materialIndex,shader=shader.name,slot=slot,bound=texture!=null,
                            bindingSource=overridden?(materialBlock.isEmpty?"renderer property block":"material-index property block"):"material",
                            scale=material.GetTextureScale(slot),offset=material.GetTextureOffset(slot),
                            representation=texture==null?"unbound":"non-native texture; inspect assetPath"
                        };
                        snapshot.slots.Add(row);
                        if(texture==null)continue;
                        row.textureName=texture.name;row.textureInstanceId=texture.GetInstanceID();
                        row.assetPath=AssetDatabase.GetAssetPath(texture);row.dimension=texture.dimension.ToString();
                        row.width=texture.width;row.height=texture.height;
                        row.graphicsFormat=texture.graphicsFormat.ToString();
                        row.sRGB=GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat);
                        var tex2d=texture as Texture2D;
                        row.mips=tex2d!=null?tex2d.mipmapCount:texture is Cubemap cube?cube.mipmapCount:0;
                        row.textureFormat=tex2d!=null?tex2d.format.ToString():texture is Cubemap cubeFormat?cubeFormat.format.ToString():"not Texture2D/Cubemap";
                        row.representation=string.IsNullOrEmpty(row.assetPath)?"generated or built-in texture"
                            :row.assetPath.EndsWith(".png",StringComparison.OrdinalIgnoreCase)?"decoded PNG asset"
                            :"non-native asset";
                        var payload=payloadDocument?.textures?.FirstOrDefault(p=>p.status=="exported"
                            &&(p.name==texture.name||row.assetPath==OriginalRoot+"/NativeTextures/"+p.name+".asset"));
                        if(payload==null)continue;
                        row.expectedNativeAssetPath=OriginalRoot+"/NativeTextures/"+payload.name+".asset";
                        row.nativePayloadAssetPathMatches=row.assetPath==row.expectedNativeAssetPath;
                        if(row.nativePayloadAssetPathMatches)row.representation="original native GPU payload asset";
                        row.nativePayloadName=payload.name;row.nativePayloadRelativeSource=payload.relativePath;
                        row.nativePayloadAbsoluteSource=Path.GetFullPath(Path.Combine(OriginalRoot,payload.relativePath));
                        var provenance=payloadProvenance?.textures?.FirstOrDefault(p=>p.name==payload.name);
                        row.nativePayloadSourceCab=provenance?.sourceCab;
                        row.nativePayloadSourcePathId=provenance?.sourcePathId??0;
                        row.expectedPayloadSha256=payload.sha256;row.expectedPayloadBytes=payload.bytes;
                        try
                        {
                            if(tex2d==null)throw new InvalidDataException("Native payload binding is not Texture2D.");
                            if(!rawHashes.TryGetValue(row.textureInstanceId,out var actualHash))
                            {
                                byte[] raw=tex2d.GetRawTextureData<byte>().ToArray();
                                actualHash=Hash(raw);rawHashes[row.textureInstanceId]=actualHash;rawSizes[row.textureInstanceId]=raw.Length;
                            }
                            row.boundRawSha256=actualHash;row.boundRawBytes=rawSizes[row.textureInstanceId];
                            row.nativePayloadVerified=row.nativePayloadAssetPathMatches&&actualHash==payload.sha256&&row.boundRawBytes==payload.bytes
                                &&row.width==payload.width&&row.height==payload.height&&row.mips==payload.mipCount
                                &&(int)tex2d.format==payload.formatId&&row.sRGB==payload.sRGB;
                            if(!row.nativePayloadVerified)row.rawVerificationError="Bound source texture asset path/raw bytes/format/mips/sRGB differ from source payload manifest.";
                        }
                        catch(Exception error){row.rawVerificationError=error.ToString();}
                    }
                }
            }
            snapshot.bindings=snapshot.slots.Count;snapshot.boundTextures=snapshot.slots.Count(r=>r.bound);
            snapshot.sourcePayloadBindings=snapshot.slots.Count(r=>r.nativePayloadName!=null);
            snapshot.nativePayloadBindings=snapshot.slots.Count(r=>r.nativePayloadAssetPathMatches);
            snapshot.verifiedNativePayloadBindings=snapshot.slots.Count(r=>r.nativePayloadVerified);
            textureAudit.snapshots.Add(snapshot);WriteTextureAudit();
            if(snapshot.sourcePayloadBindings!=snapshot.verifiedNativePayloadBindings
                ||(textureAudit.nativePayloadManifestAvailable&&snapshot.sourcePayloadBindings==0))
                throw new InvalidDataException(phase+": bound native texture payload verification failed; inspect texture-bindings.json.");
            evidence.Add(phase+": actual texture slots="+snapshot.bindings+", native bindings="+snapshot.nativePayloadBindings
                +", raw/format/mip/sRGB verified="+snapshot.verifiedNativePayloadBindings+"; see texture-bindings.json.");
        }

        static string Hash(byte[] bytes)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        }

        static void WriteTextureAudit()
        {
            if(output!=null&&textureAudit!=null)
                File.WriteAllText(Path.Combine(output,"texture-bindings.json"),JsonUtility.ToJson(textureAudit,true));
        }

        static void Finish(Exception exception)
        {
            EditorApplication.update-=Tick;
            foreach(var reference in references.Values)
            {
                var messages=ShaderUtil.GetShaderMessages(reference.shader).Where(m=>m.severity.ToString()=="Error").ToArray();
                if(messages.Length!=0)exception=new InvalidOperationException(reference.shader.name+": "+string.Join(";",messages.Select(m=>m.message)));
            }
            WriteTextureAudit();
            if(output!=null)File.WriteAllText(Path.Combine(output,"comparison.txt"),string.Join("\n",evidence)+"\n"+(exception==null?"RESULT=PASS":exception.ToString()));
            if(exception!=null)Debug.LogException(exception);
            // Do not save: the main preview always retains package materials.
            if(Application.isBatchMode)EditorApplication.Exit(exception==null?0:1);
        }
    }
}
