using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Calls the actual Gem core through a temporary private-host shader. No MenuItem.
public static class GemMatCapMaskChecks
{
    const int Size=16;
    const string ProductionShader="Ho/Gem/BIRP/Crystal Gem Transparent";
    [Serializable] sealed class Report
    {
        public bool passed,temporaryAssetsDeleted,sourceUnchanged;public int assertions;
        public string unity,graphics,shaderAsset,coreAsset,coreHash,error;public List<Row> modes=new();
    }
    [Serializable] sealed class Row {public string mode;public Color zeroStrength,black,white,gray,expectedWhite,expectedGray;}
    static Report report;
    static void Need(bool ok,string message){++report.assertions;if(!ok)throw new InvalidOperationException("GEM_MATCAP_MASK: "+message);}
    static float Delta(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
    static readonly Color Base=new(.24f,.46f,.68f,1);
    public static void Run()
    {
        string data=Path.GetFullPath(Application.dataPath).Replace('\\','/');
        if(!data.StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Disposable D:/Temp host required.");
        string output=Environment.GetEnvironmentVariable("HO_GEM_MATCAP_REPORT");
        if(string.IsNullOrEmpty(output)||!Path.IsPathRooted(output)||File.Exists(output)||Path.GetFullPath(output).Replace('\\','/').StartsWith(data,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Fresh report outside Assets required.");
        Directory.CreateDirectory(Path.GetDirectoryName(output));report=new Report{unity=Application.unityVersion,graphics=SystemInfo.graphicsDeviceType.ToString()};
        string oldTag=Shader.globalRenderPipeline;bool oldAsync=ShaderUtil.allowAsyncCompilation;
        string folder="Assets/__HoGemMaskProbe_"+Guid.NewGuid().ToString("N");string absolute=Path.GetFullPath(Path.Combine(Application.dataPath,"..",folder));
        if(!absolute.Replace('\\','/').StartsWith(data+"/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Probe folder escaped private Assets.");
        var objects=new List<Object>();string sourcePath=null,corePath=null,sourceHash=null;
        try
        {
            Need(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"real graphics device");ShaderUtil.allowAsyncCompilation=false;Shader.globalRenderPipeline=string.Empty;
            Shader production=Shader.Find(ProductionShader);Need(production!=null,"production Gem Shader installed or copied into host");
            report.shaderAsset=AssetDatabase.GetAssetPath(production);sourcePath=PhysicalPath(report.shaderAsset);string source=File.ReadAllText(sourcePath);sourceHash=Hash(File.ReadAllBytes(sourcePath));
            string shaderDirectory=report.shaderAsset.Substring(0,report.shaderAsset.LastIndexOf('/'));
            report.coreAsset=shaderDirectory+"/crystal_gem_transparent_core.hlsl";corePath=PhysicalPath(report.coreAsset);report.coreHash=Hash(File.ReadAllBytes(corePath));
            string properties=ExtractProperties(source);
            int includeStart=source.IndexOf("CGINCLUDE",StringComparison.Ordinal)+"CGINCLUDE".Length;
            int includeEnd=source.IndexOf("ENDCG",includeStart,StringComparison.Ordinal);Need(includeStart>8 && includeEnd>includeStart,"production CGINCLUDE block");
            string declarations=source.Substring(includeStart,includeEnd-includeStart);
            const string originalInclude="#include \"crystal_gem_transparent_core.hlsl\"";
            Need(declarations.Contains(originalInclude),"production core include stays explicit");
            declarations=declarations.Replace(originalInclude,"#include \""+report.coreAsset+"\"");
            string generated="Shader \"Hidden/HoShader/Tests/GemMatCapMaskProbe\" {\n"+properties+"\nCGINCLUDE\n"+declarations+@"
// Keep the real sampler-owner texture live even in this isolated call graph.
// Production uses this texture elsewhere; the probe binds this uniform to zero.
float _HoGemProbeKeepOpacitySamplerAlive;
struct GemMaskProbeVaryings { float4 positionCS:SV_POSITION;float2 uv:TEXCOORD0; };
GemMaskProbeVaryings GemMaskProbeVert(appdata_img input)
{
    GemMaskProbeVaryings output;output.positionCS=float4(input.vertex.xy,0,1);output.uv=input.texcoord;return output;
}
half4 GemMaskProbeFrag(GemMaskProbeVaryings input):SV_Target
{
    GemVaryings gem=(GemVaryings)0;gem.uv=input.uv;
    GemSurface surface=(GemSurface)0;surface.normalWS=float3(0,0,-1);
    half3 result=CrystalApplyMatCapBlend(half3(.24,.46,.68),CrystalMatCap(gem,surface));
    result+=UNITY_SAMPLE_TEX2D(_OpacityMaskTex,input.uv).r*_HoGemProbeKeepOpacitySamplerAlive;
    return half4(result,1);
}
ENDCG
SubShader { Pass { Name ""MASK_PROBE"" Cull Off ZWrite Off ZTest Always Blend One Zero
CGPROGRAM
#pragma vertex GemMaskProbeVert
#pragma fragment GemMaskProbeFrag
ENDCG
} }
Fallback Off
}";
            AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
            string asset=folder+"/GemMatCapMaskProbe.shader";File.WriteAllText(Path.Combine(absolute,"GemMatCapMaskProbe.shader"),generated);
            AssetDatabase.ImportAsset(asset,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
            Shader probe=AssetDatabase.LoadAssetAtPath<Shader>(asset);Need(probe!=null,"temporary probe imports");
            var material=new Material(probe);objects.Add(material);Need(material.FindPass("MASK_PROBE")>=0,"real probe pass");ShaderUtil.CompilePass(material,0,true);Need(!ShaderUtil.ShaderHasError(probe),"actual production core compiles in probe");
            var target=new RenderTexture(Size,Size,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);objects.Add(target);Need(target.Create(),"HDR float output");
            var readback=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);objects.Add(readback);
            var gray=Texture(1,new[]{new Color(.5f,.5f,.5f,1)},objects);var split=Texture(2,new[]{Color.black,Color.white},objects);
            var mesh=new Mesh();objects.Add(mesh);mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(1,-1,0),new Vector3(1,1,0),new Vector3(-1,1,0)};
            mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up};mesh.triangles=new[]{0,1,2,0,2,3};mesh.RecalculateBounds();
            material.SetTexture("_MatCapTex",Texture2D.whiteTexture);material.SetTexture("_OpacityMaskTex",Texture2D.whiteTexture);material.SetColor("_MatCapColor",new Color(.8f,.2f,.6f,1));
            material.SetTextureScale("_MatCapStrengthMask",Vector2.one);material.SetTextureOffset("_MatCapStrengthMask",Vector2.zero);
            // Independent precomputed values for the existing white-mask formulas
            // at strength .6. The shader probe never reimplements either function.
            var expected=new[]{new Color(.72f,.58f,1.04f,1),new Color(.2112f,.2392f,.5168f,1),new Color(.6048f,.5248f,.7952f,1)};
            var names=new[]{"Add","Multiply","Screen"};
            Color Draw()
            {
                using(var cmd=new CommandBuffer())
                {
                    cmd.SetRenderTarget(target);cmd.ClearRenderTarget(false,true,Color.clear);cmd.SetViewport(new Rect(0,0,Size,Size));cmd.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.identity);
                    cmd.SetGlobalFloat("_HoGemProbeKeepOpacitySamplerAlive",0);
                    cmd.DrawMesh(mesh,Matrix4x4.identity,material,0,0);Graphics.ExecuteCommandBuffer(cmd);
                }
                var previous=RenderTexture.active;try{RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply(false);return readback.GetPixel(Size/2,Size/2);}finally{RenderTexture.active=previous;}
            }
            for(int mode=0;mode<3;mode++)
            {
                material.SetFloat("_MatCapBlendMode",mode);material.SetFloat("_MatCapStrength",0);material.SetTexture("_MatCapStrengthMask",Texture2D.whiteTexture);
                var row=new Row{mode=names[mode],zeroStrength=Draw(),expectedWhite=expected[mode]};report.modes.Add(row);
                Need(Delta(row.zeroStrength,Base)<.003f,"strength0 base control "+row.mode);
                material.SetFloat("_MatCapStrength",.6f);material.SetTexture("_MatCapStrengthMask",Texture2D.blackTexture);row.black=Draw();
                Need(Delta(row.black,row.zeroStrength)<.003f,"black mask neutral "+row.mode+" "+row.black);
                material.SetTexture("_MatCapStrengthMask",Texture2D.whiteTexture);row.white=Draw();
                Need(Delta(row.white,row.zeroStrength)>.02f,"white mask positive control "+row.mode);
                Need(Delta(row.white,row.expectedWhite)<.004f,"white retains existing blend formula "+row.mode+" actual="+row.white);
                material.SetTexture("_MatCapStrengthMask",gray);row.gray=Draw();row.expectedGray=Color.Lerp(Base,row.expectedWhite,.5f);
                Need(Delta(row.gray,row.expectedGray)<.004f,"gray mask interpolates contribution "+row.mode+" actual="+row.gray);
                material.SetTexture("_MatCapStrengthMask",split);material.SetTextureScale("_MatCapStrengthMask",Vector2.zero);material.SetTextureOffset("_MatCapStrengthMask",new Vector2(.25f,.5f));
                Need(Delta(Draw(),row.zeroStrength)<.003f,"independent mask ST selects black "+row.mode);
                material.SetTextureOffset("_MatCapStrengthMask",new Vector2(.75f,.5f));Need(Delta(Draw(),row.white)<.004f,"independent mask ST selects white "+row.mode);
                material.SetTextureScale("_MatCapStrengthMask",Vector2.one);material.SetTextureOffset("_MatCapStrengthMask",Vector2.zero);
            }
            report.sourceUnchanged=sourceHash==Hash(File.ReadAllBytes(sourcePath)) && report.coreHash==Hash(File.ReadAllBytes(corePath));Need(report.sourceUnchanged,"production shader/core are read-only");report.passed=true;
        }
        catch(Exception error){report.error=error.ToString();throw;}
        finally
        {
            // Record read-only source evidence even if import or compilation failed.
            report.sourceUnchanged=sourcePath!=null && corePath!=null && sourceHash!=null && report.coreHash!=null
                && File.Exists(sourcePath) && File.Exists(corePath)
                && sourceHash==Hash(File.ReadAllBytes(sourcePath)) && report.coreHash==Hash(File.ReadAllBytes(corePath));
            for(int i=objects.Count-1;i>=0;i--)if(objects[i])Object.DestroyImmediate(objects[i]);
            if(AssetDatabase.IsValidFolder(folder))AssetDatabase.DeleteAsset(folder);
            report.temporaryAssetsDeleted=!Directory.Exists(absolute);
            Shader.globalRenderPipeline=oldTag;ShaderUtil.allowAsyncCompilation=oldAsync;
            File.WriteAllText(output,JsonUtility.ToJson(report,true));
        }
        Debug.Log("GEM_MATCAP_MASK_OK assertions="+report.assertions+" report="+output);
    }
    static Texture2D Texture(int width,Color[] colors,List<Object> objects){var t=new Texture2D(width,1,TextureFormat.RGBAFloat,false,true);t.SetPixels(colors);t.Apply();objects.Add(t);return t;}
    static string Hash(byte[] bytes){using var sha=SHA256.Create();return BitConverter.ToString(sha.ComputeHash(bytes));}
    static string PhysicalPath(string asset)
    {
        if(asset.StartsWith("Assets/",StringComparison.Ordinal))return Path.GetFullPath(Path.Combine(Application.dataPath,"..",asset));
        var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asset);
        if(package==null)throw new InvalidOperationException("Unknown source asset path "+asset);
        return Path.Combine(package.resolvedPath,asset.Substring(package.assetPath.Length).TrimStart('/'));
    }
    static string ExtractProperties(string shader)
    {
        int key=shader.IndexOf("Properties",StringComparison.Ordinal),start=shader.IndexOf('{',key),depth=0;bool quoted=false,escaped=false;
        for(int i=start;i<shader.Length;i++)
        {
            char c=shader[i];if(quoted){if(escaped)escaped=false;else if(c=='\\')escaped=true;else if(c=='"')quoted=false;continue;}
            if(c=='"'){quoted=true;continue;}if(c=='{')depth++;else if(c=='}' && --depth==0)return "Properties "+shader.Substring(start,i-start+1);
        }
        throw new InvalidOperationException("Unbalanced production Properties block");
    }
}
