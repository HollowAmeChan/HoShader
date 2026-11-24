using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

public static class EndfieldOutlinePositionWChecks
{
    public static void Run()
    {
        const string output="TestResults/ArdeliaFurSource/outline-position-w-raster-gpu.json";
        var report=new JObject{["schema"]="endfield-outline-position-w-raster-gpu-v1",["passed"]=false,
            ["scope"]="Actual D3D11 PS SV_Position.w compared with perspective interpolation of vertex clipW. No source actor raster or depth texture is injected."};
        Material material=null;RenderTexture target=null;CommandBuffer command=null;
        bool old=ShaderUtil.allowAsyncCompilation;var rows=new JArray();report["rows"]=rows;
        try
        {
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new Exception("D3D11 required.");
            AssetDatabase.ImportAsset("Assets/Editor/EndfieldOutlinePositionWChecks.shader",ImportAssetOptions.ForceUpdate);
            var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/OutlinePositionW");
            if(shader==null)throw new Exception("Stage the position-W raster shader.");
            ShaderUtil.allowAsyncCompilation=false;material=new Material(shader);ShaderUtil.CompilePass(material,0,true);
            target=new RenderTexture(4,4,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            if(!target.Create())throw new Exception("Float target allocation failed.");command=new CommandBuffer();
            foreach(var w in new[]{new Vector4(2,2,2,0),new Vector4(4,4,4,0),new Vector4(8,8,8,0),new Vector4(2,4,8,0)})
            {
                material.SetVector("_ClipW",w);command.Clear();command.SetRenderTarget(target);command.ClearRenderTarget(false,true,Color.clear);
                command.SetViewport(new Rect(0,0,4,4));command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3);
                Graphics.ExecuteCommandBuffer(command);
                var errors=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").ToArray();
                if(errors.Length>0)throw new Exception(string.Join("\n",errors.Select(x=>x.message)));
                var request=AsyncGPUReadback.Request(target);request.WaitForCompletion();if(request.hasError)throw new Exception("Raw float readback failed.");
                var values=request.GetData<float>();float maximum=0;var pixels=new JArray();
                for(int pixel=0;pixel<16;pixel++)
                {
                    float actual=values[pixel*4],interpolated=values[pixel*4+1];maximum=Mathf.Max(maximum,Mathf.Abs(actual-interpolated));
                    pixels.Add(new JArray(actual,interpolated,values[pixel*4+2],values[pixel*4+3]));
                }
                rows.Add(new JObject{["vertexClipW"]=new JArray(w.x,w.y,w.z),["maxRawPositionWVsInterpolatedClipW"]=maximum,["pixels"]=pixels});
                if(maximum>2e-6f)throw new Exception("Actual PS position.w differs from perspective-interpolated clipW: "+maximum);
            }
            report["passed"]=true;Debug.Log("ZMD_OUTLINE_POSITION_W_RASTER_PASS");
        }
        catch(Exception e){report["error"]=e.ToString();throw;}
        finally
        {
            ShaderUtil.allowAsyncCompilation=old;command?.Release();if(material!=null)Object.DestroyImmediate(material);
            if(target!=null){target.Release();Object.DestroyImmediate(target);}Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,report.ToString(Formatting.Indented));
        }
    }
}
