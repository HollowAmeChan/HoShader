using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    // Isolate model/export defects from shading and animation retarget defects.
    public static class EndfieldSkinningDiagnostics
    {
        public static void Run()
        {
            string output = Path.GetFullPath("TestResults/SkinningDiagnostics");
            Directory.CreateDirectory(output);
            try
            {
                EditorSceneManager.OpenScene("Assets/EndfieldPreview/EndministratorPreview.unity");
                var previous = GameObject.Find("Endministrator - animated material study");
                previous.SetActive(false);
                var camera = Camera.main;
                var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                material.SetColor("_BaseColor", new Color(.6f,.6f,.6f));
                var report = new StringBuilder();
                foreach (string path in new[] {"Assets/EndfieldLocal/Original/endminf.fbx", "Assets/EndfieldLocal/ENDMINF/endminf.fbx"})
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (prefab == null) continue;
                    var character = Object.Instantiate(prefab);
                    var animator = character.GetComponent<Animator>(); if (animator != null) animator.enabled = false;
                    var renderers = character.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    foreach (var renderer in renderers) { renderer.sharedMaterials = renderer.sharedMaterials.Select(_=>material).ToArray(); renderer.updateWhenOffscreen=true; }
                    string name = path.Contains("Original") ? "original" : "legacy";
                    report.AppendLine(path);
                    foreach (var renderer in renderers)
                    {
                        var mesh = renderer.sharedMesh;
                        var baked = new Mesh(); renderer.BakeMesh(baked);
                        var weights = mesh.boneWeights.Select(w=>w.weight0+w.weight1+w.weight2+w.weight3).ToArray();
                        report.AppendLine(renderer.name+" raw="+mesh.bounds+" baked="+baked.bounds+" bones="+renderer.bones.Length+" weightSum="+(weights.Length==0?"NONE":weights.Min()+".."+weights.Max()));
                        var bind = mesh.bindposes;
                        for (int i=0;i<renderer.bones.Length&&i<bind.Length;i++)
                        {
                            var bone=renderer.bones[i]; if(bone==null)continue;
                            var matrix=renderer.transform.worldToLocalMatrix*bone.localToWorldMatrix*bind[i];
                            float error=0; for(int k=0;k<16;k++)error=Mathf.Max(error,Mathf.Abs(matrix[k]-Matrix4x4.identity[k]));
                            if(error>.01f)report.AppendLine("  bind mismatch "+bone.name+" max="+error+" matrix="+matrix.ToString("F5"));
                        }
                        Object.DestroyImmediate(baked);
                    }
                    foreach(var transform in character.GetComponentsInChildren<Transform>(true).Where(t=>t.name.Contains("Head")||t.name=="Root"||t.name.Contains("Pelvis")))
                        report.AppendLine("  transform "+AnimationUtility.CalculateTransformPath(transform,character.transform)+" position="+transform.localPosition.ToString("F6")+" rotation="+transform.localRotation.ToString("F6")+" scale="+transform.localScale.ToString("F6"));
                    Capture(camera,Path.Combine(output,name+"-rest.png"));
                    var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/EndfieldLocal/"+(name=="original"?"PreparedOriginal":"Prepared")+"/A_actor_endminf_ui_overview_loop.anim");
                    if(clip!=null){clip.SampleAnimation(character,.5f);Capture(camera,Path.Combine(output,name+"-animated.png"));}
                    Object.DestroyImmediate(character);
                }
                File.WriteAllText(Path.Combine(output,"diagnostics.txt"),report.ToString());
                EditorApplication.Exit(0);
            }
            catch(Exception exception){File.WriteAllText(Path.Combine(output,"failure.txt"),exception.ToString());Debug.LogException(exception);EditorApplication.Exit(1);}
        }

        static void Capture(Camera camera,string path)
        {
            var rt = new RenderTexture(800,1000,24,RenderTextureFormat.ARGBHalf);rt.Create();
            var previous=RenderTexture.active;
            var texture=new Texture2D(800,1000,TextureFormat.RGBAFloat,false,true);
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
            RenderTexture.active=rt;texture.ReadPixels(new Rect(0,0,800,1000),0,0);texture.Apply();
            var png=new Texture2D(800,1000,TextureFormat.RGB24,false);
            png.SetPixels(texture.GetPixels().Select(c=>c.gamma).ToArray());png.Apply();File.WriteAllBytes(path,png.EncodeToPNG());
            RenderTexture.active=previous;Object.DestroyImmediate(texture);Object.DestroyImmediate(png);rt.Release();Object.DestroyImmediate(rt);
        }
    }
}
