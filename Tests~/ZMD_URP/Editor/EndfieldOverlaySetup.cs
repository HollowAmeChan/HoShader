using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Local original assets to the one formal Overlay material chain.
    /// No scene save, renderer save, unrelated material reset or Unity exit.</summary>
    public static class EndfieldOverlaySetup
    {
        const string Materials="Assets/EndfieldPreview/Materials/";
        const string Original="Assets/EndfieldLocal/Original/";
        const string FogRelative="../../Research/NativeMenuFloor_20261115/captured-input-v1/87/87-ps-cb1.bin";
        const string FogSha="3688CCDE9116279E735236303579FCA1BC48B39C970A9FEBD4BDD190C6DEA387";
        const string Semantics="D:/ZMD_unpack/work/live_capture_20261114/character-cb-semantics-20261115-final/character-cb-semantics.json";
        const string SemanticsSha="8CC3F3F594149B1FFCFE54E8237367901B6646FACC7FC3983DBD1A15DB04BC12";
#pragma warning disable 0649
        [Serializable] sealed class Named { public string name; public float[] float32; }
        [Serializable] sealed class Row { public Named[] namedFields; }
        [Serializable] sealed class SemanticDocument { public string schema; public Row[] rows; }
#pragma warning restore 0649

        public static void Configure(Camera camera, Transform subject, UniversalRendererData rendererData)
        {
            if(camera==null || subject==null || rendererData==null)throw new ArgumentNullException("Assign current camera, actor and renderer.");
            var source=JsonUtility.FromJson<EndfieldOriginalMaterials.MaterialDocument>(File.ReadAllText(Original+"unity_material_inputs.json"));
            var settings=JsonUtility.FromJson<EndfieldOriginalMaterials.ResourceDocument>(File.ReadAllText(Original+"unity_resource_settings.json"));
            if(source?.schema!="endfield-unity-material-inputs-v1" || source.materials==null || settings?.materials==null)
                throw new InvalidDataException("Original material DTO/settings are missing or invalid.");
            var shader=Shader.Find("HoShader/Endfield/URP/Character");
            if(shader==null)throw new InvalidOperationException("The formal Character shader must import first.");
            var renderers=subject.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var eye=renderers.Single(r=>r.name=="S_actor_endminf_eyeshadow_01_lod0");
            var hair=renderers.Single(r=>r.sharedMaterials.Any(m=>m!=null && m.name=="M_hairshadow_common_03_ZMD"));
            if(eye.sharedMesh==null || eye.sharedMesh.subMeshCount!=1 || hair.sharedMesh==null)
                throw new InvalidDataException("Require the original shared eyeshadow mesh and original hairshadow geometry.");
            Material Restore(string name)
            {
                var dto=source.materials.Single(x=>x.name==name && x.shader=="HGRP/CharacterNPR_OverlayShadow");
                var state=settings.materials.Single(x=>x.name==name);
                if(Float(dto,"_EnableDither")!=0)throw new NotSupportedException("This selected native Overlay variant has dither disabled.");
                string path=Materials+name+"_ZMD.mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(material==null){material=new Material(shader){name=name+"_ZMD"};AssetDatabase.CreateAsset(material,path);}
                if(material.shader!=shader)throw new InvalidOperationException("Existing formal Overlay uses an unexpected shader.");
                material.SetFloat("_MaterialType",5);material.SetFloat("_OverlayNative",1);
                foreach(string property in new[]{"_UseGrayAsAlpha","_EnablePreDepthPass","_EnableSceneDepthClip","_SceneDepthClipThreshold","_EnableVFXColorAdjustment","_ShadowAngleRange"})
                    material.SetFloat(property,Float(dto,property));
                material.SetFloat("_OverlayDisableDrawUnderHair",dto.keywords.Contains("DISABLE_DRAW_UNDER_HAIR")?1:0);
                material.SetFloat("_OverlayStencilRef",Float(dto,"_ShadowOverIris"));
                foreach(string property in new[]{"_BaseColor","_ColorAdjustmentColorBlend"})
                    material.SetColor(property,dto.colors.Single(c=>c.name==property).value);
                var texture=dto.textures.Single(x=>x.name=="_BaseMap");
                // Empty original BaseMap means the authored white default.
                material.SetTexture("_BaseMap",string.IsNullOrEmpty(texture.textureName)?null:EndfieldOriginalTexturePayloads.Load(texture.textureName));
                material.SetTextureScale("_BaseMap",texture.scale);material.SetTextureOffset("_BaseMap",texture.offset);
                material.SetFloat("_Surface",1);material.SetFloat("_RenderStateMode",1);
                material.SetFloat("_SrcBlend",0);material.SetFloat("_DstBlend",(float)BlendMode.SrcColor);
                material.SetFloat("_AlphaSrcBlend",1);material.SetFloat("_AlphaDstBlend",1);
                material.SetFloat("_ZWrite",0);material.SetFloat("_ZTest",(float)CompareFunction.LessEqual);
                material.SetFloat("_Cull",(float)CullMode.Back);
                material.renderQueue=state.renderQueue;material.enableInstancing=state.enableInstancing;material.doubleSidedGI=state.doubleSidedGI;
                for(int p=0;p<material.passCount;p++)
                {
                    string pass=material.GetPassName(p);
                    material.SetShaderPassEnabled(pass,pass=="EndfieldOverlay" || pass=="EndfieldOverlayPreDepth" && Float(dto,"_EnablePreDepthPass")>.5f);
                }
                EditorUtility.SetDirty(material);return material;
            }
            var white=Restore("M_eyewhiteshadow_common_01");var iris=Restore("M_eyeshadow_common_03");var hairShadow=Restore("M_hairshadow_common_03");
            // Original renderer has TWO material slots sharing this mesh. FBX
            // dropped the second; Unity's final-submesh reuse restores the draw.
            // Source PathID8059721880286651616; no fabricated duplicate mesh.
            eye.sharedMaterials=new[]{white,iris};hair.sharedMaterials=new[]{hairShadow};
            foreach(var renderer in new[]{eye,hair})
            {
                renderer.enabled=true;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                EditorUtility.SetDirty(renderer);PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            var receiver=camera.GetComponent<EndfieldCharacterReceiver>();
            if(receiver==null)receiver=camera.gameObject.AddComponent<EndfieldCharacterReceiver>();
            receiver.subject=subject;receiver.generateReceivers=true;
            Ensure<EndfieldCharacterReceiverRendererFeature>(rendererData,"Endfield current actor classified receivers");
            var overlay=camera.GetComponent<EndfieldCharacterOverlay>();
            if(overlay==null)overlay=camera.gameObject.AddComponent<EndfieldCharacterOverlay>();
            overlay.subject=subject;overlay.visualEnabled=true;overlay.enabled=true;
            var overview=Object.FindFirstObjectByType<EndfieldSourceOverviewCamera>();
            if(overview==null)throw new InvalidOperationException("Require the recovered source-to-preview transform.");
            string fog=Path.GetFullPath(Path.Combine(Application.dataPath,FogRelative));
            overlay.SetFogContract(Read(fog,FogSha),overview.sourceToPreview,fog+" SHA256="+FogSha+"; exact captured globals71..87, complete fog alpha consumer.");
            var semantics=JsonUtility.FromJson<SemanticDocument>(System.Text.Encoding.UTF8.GetString(Read(Semantics,SemanticsSha)));
            if(semantics?.schema!="endfield-live-character-cb-semantics-v1" || semantics.rows?.Length!=20)
                throw new InvalidDataException("Captured directional-light audit changed.");
            var x=semantics.rows.SelectMany(r=>r.namedFields).Where(f=>f.name=="_DirectionalLightDirection").Select(f=>f.float32[0]).Distinct().ToArray();
            if(x.Length!=1)throw new InvalidDataException("Captured light.X is not unanimous across the selected draws.");
            overlay.sourceDirectionalLightX=x[0];
            var illumination=Object.FindFirstObjectByType<EndfieldIlluminationPublisher>();
            var punctual=Object.FindFirstObjectByType<EndfieldPunctualPublisher>();
            if(illumination==null || punctual==null)throw new InvalidOperationException("Require the formal CP and punctual publishers.");
            illumination.targetRenderers=(illumination.targetRenderers??Array.Empty<Renderer>()).Concat(new Renderer[]{eye,hair}).Distinct().ToArray();
            punctual.targetRenderers=(punctual.targetRenderers??Array.Empty<Renderer>()).Concat(new Renderer[]{eye,hair}).Distinct().ToArray();
            illumination.Apply(camera);punctual.Apply(camera);
            Ensure<EndfieldCharacterOverlayRendererFeature>(rendererData,"Endfield native eye and hair Overlay");
            foreach(Object value in new Object[]{receiver,overlay,illumination,punctual,rendererData})EditorUtility.SetDirty(value);
            rendererData.SetDirty();
        }
        static T Ensure<T>(UniversalRendererData renderer,string name)where T:ScriptableRendererFeature
        {
            var feature=renderer.rendererFeatures.OfType<T>().SingleOrDefault();
            if(feature==null){feature=ScriptableObject.CreateInstance<T>();feature.name=name;AssetDatabase.AddObjectToAsset(feature,renderer);renderer.rendererFeatures.Add(feature);}
            feature.SetActive(true);feature.Create();EditorUtility.SetDirty(feature);return feature;
        }
        static float Float(EndfieldOriginalMaterials.MaterialInput dto,string name)=>dto.floats.Single(x=>x.name==name).value;
        static byte[] Read(string path,string sha)
        {
            var bytes=File.ReadAllBytes(path);
            using(var hash=SHA256.Create())if(BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","")!=sha)
                throw new InvalidDataException("Pinned original input changed: "+path);
            return bytes;
        }
    }
}
