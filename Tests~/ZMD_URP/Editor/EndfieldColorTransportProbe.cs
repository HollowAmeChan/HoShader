using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>GPU calibration of native-CB raw values through Color properties.</summary>
    public static class EndfieldColorTransportProbe
    {
        [Serializable] sealed class Row
        {
            public string property, method;
            public Vector4 input, stored;
            public Color gpu, expected;
            public float rawError, expectedError;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-color-transport-probe-v2", unity, api, colorSpace, error;
            public bool passed;
            public string boundary="Temporary complete production shader clone changes only its final fragment return to raw _BaseColor or _SDFRimColor. No production sources modified. DrawMesh/MPB and material property transports observed on GPU.";
            public List<Row> rows=new List<Row>();
        }
        public static void Run()
        {
            string temp=null, output=Path.GetFullPath("TestResults/ColorTransportProbe/"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"));
            var report=new Report{unity=Application.unityVersion,api=SystemInfo.graphicsDeviceType.ToString(),colorSpace=QualitySettings.activeColorSpace.ToString()};
            var disposables=new List<Object>();
            int exit=0;
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use isolated batchmode Unity.");
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new InvalidOperationException("Probe requires D3D11.");
                temp=AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldColorTransportProbe");Directory.CreateDirectory(temp);
                string production=AssetDatabase.GetAssetPath(Shader.Find("HoShader/Endfield/URP/Character"));
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(production);
                string resolved=package==null?Path.GetFullPath(production):Path.Combine(package.resolvedPath,production.Substring(package.assetPath.Length).TrimStart('/','\\'));
                foreach(string source in Directory.GetFiles(Path.GetDirectoryName(resolved)).Where(x=>x.EndsWith(".hlsl")||x.EndsWith(".shader")))
                    File.Copy(source,Path.Combine(temp,Path.GetFileName(source)));
                string shader=Path.Combine(temp,Path.GetFileName(resolved));
                string text=File.ReadAllText(shader).Replace("Shader \"HoShader/Endfield/URP/Character\"","Shader \"Hidden/HoShader/Endfield/RawColorTransportProbe\"");
                File.WriteAllText(shader,text);
                string lighting=Path.Combine(temp,"EndfieldLighting.hlsl");text=File.ReadAllText(lighting);
                const string original="return half4(MixFog(color,input.fog),_Surface > 0.5h ? s.alpha : 1.0h);";
                if(text.Split(new[]{original},StringSplitOptions.None).Length!=2)throw new InvalidOperationException("Expected one production final return.");
                File.WriteAllText(lighting,text.Replace(original,"return _DebugMode < -1.5 ? _SDFRimColor : _BaseColor;"));
                AssetDatabase.ImportAsset(shader.Replace('\\','/'),ImportAssetOptions.ForceSynchronousImport);
                var s=AssetDatabase.LoadAssetAtPath<Shader>(shader.Replace('\\','/'));if(!s)throw new InvalidOperationException("Probe shader missing.");
                var mesh=new Mesh{vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)},
                    uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up},normals=Enumerable.Repeat(Vector3.back,4).ToArray(),
                    tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray(),triangles=new[]{0,1,2,0,2,3}};
                disposables.Add(mesh);
                var target=new RenderTexture(8,8,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);target.Create();disposables.Add(target);
                var readback=new Texture2D(8,8,TextureFormat.RGBAFloat,false,true);disposables.Add(readback);
                foreach(string property in new[]{"_BaseColor","_SDFRimColor"})
                foreach(string method in new[]{"Material.SetVector","Material.SetColor","MPB.SetVector","MPB.SetColor","Material.SetColor.gamma"})
                {
                    var input=property=="_BaseColor"?new Vector4(.7f,1.3f,.4f,.6f):new Vector4(.15f,.55f,1.8f,1);
                    var material=new Material(s);disposables.Add(material);material.SetFloat("_DebugMode",property=="_BaseColor"?-1:-2);
                    material.SetFloat("_Cull",0);material.SetFloat("_Surface",0);EndfieldMaterialUtility.Validate(material,true);
                    var block=new MaterialPropertyBlock();
                    if(method=="Material.SetVector")material.SetVector(property,input);
                    else if(method=="Material.SetColor")material.SetColor(property,(Color)input);
                    else if(method=="MPB.SetVector")block.SetVector(property,input);
                    else if(method=="MPB.SetColor")block.SetColor(property,(Color)input);
                    else material.SetColor(property,((Color)input).gamma);
                    int pass=material.FindPass("ForwardLit");ShaderUtil.CompilePass(material,pass,true);
                    if(!ShaderUtil.IsPassCompiled(material,pass))throw new InvalidOperationException("Probe pass not compiled.");
                    var cmd=new CommandBuffer();cmd.SetRenderTarget(target);cmd.ClearRenderTarget(true,true,Color.magenta);
                    cmd.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.Ortho(-1,1,-1,1,-1,1));
                    cmd.DrawMesh(mesh,Matrix4x4.identity,material,0,pass,block);Graphics.ExecuteCommandBuffer(cmd);cmd.Dispose();
                    var previous=RenderTexture.active;RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,8,8),0,0);readback.Apply();RenderTexture.active=previous;
                    Color gpu=readback.GetPixel(4,4);
                    Color expected=method=="MPB.SetVector"||method=="Material.SetColor.gamma"?(Color)input:((Color)input).linear;
                    float error=0,expectedError=0;for(int c=0;c<4;c++){error=Mathf.Max(error,Mathf.Abs(gpu[c]-input[c]));expectedError=Mathf.Max(expectedError,Mathf.Abs(gpu[c]-expected[c]));}
                    report.rows.Add(new Row{property=property,method=method,input=input,stored=material.GetVector(property),gpu=gpu,expected=expected,rawError=error,expectedError=expectedError,passed=expectedError<2e-6f});
                }
                report.passed=report.rows.Count==10&&report.rows.All(x=>x.passed);
                if(!report.passed)throw new InvalidOperationException("GPU color transport did not match declared transport expectations.");
            }
            catch(Exception e){report.error=e.ToString();exit=1;Debug.LogException(e);}
            finally
            {
                Directory.CreateDirectory(output);File.WriteAllText(Path.Combine(output,"color-transport-probe.json"),JsonUtility.ToJson(report,true));
                foreach(var item in disposables)if(item)Object.DestroyImmediate(item);
                if(temp!=null)AssetDatabase.DeleteAsset(temp);
                Debug.Log("ZMD_COLOR_TRANSPORT_REPORT "+output);EditorApplication.Exit(exit);
            }
        }
    }
}
