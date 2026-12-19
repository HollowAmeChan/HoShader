using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Copy this file and HoPassEncodingChecks.shader into a disposable host Assets/Editor
// and Assets respectively. Run with -executeMethod HoPassEncodingChecks.Run.
public static class HoPassEncodingChecks
{
    [Serializable] private sealed class Report
    {
        public bool passed;
        public string unity;
        public string graphics;
        public int cases;
        public int assertions;
        public string error;
        public string[] abi = { "owner16-RG-high-low", "owner16-MSAA", "owner-pair", "semantic-byte-lane-pair", "surface-oct-branch-and-optimized", "geometry-normal-RGB", "selection-row" };
    }
    private static Material material;
    private static RenderTexture target;
    private static Texture2D readback;
    private static Report report;

    public static void Run()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).Replace('\\','/');
        if (!Application.isBatchMode || (!File.Exists(Path.Combine(project, "HoValidationHost.txt"))
            && !project.StartsWith("D:/Temp/", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("Run in batch mode in a disposable host marked with HoValidationHost.txt.");
        string output = Environment.GetEnvironmentVariable("HO_HOPASS_ENCODING_REPORT");
        if (String.IsNullOrEmpty(output) || !Path.IsPathRooted(output) || File.Exists(output))
            throw new InvalidOperationException("Provide a fresh absolute HO_HOPASS_ENCODING_REPORT path.");
        string absolute = Path.GetFullPath(output);
        if (absolute.StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The report must be outside Assets.");
        if (!Directory.Exists(Path.GetDirectoryName(absolute))) throw new DirectoryNotFoundException(absolute);
        report = new Report { unity = Application.unityVersion, graphics = SystemInfo.graphicsDeviceType.ToString() };
        RenderTexture previous = RenderTexture.active;
        try
        {
            Shader shader = Shader.Find("Hidden/Ho/Tests/HoPassEncoding");
            if (shader == null || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("HoPass encoding fixture did not compile.");
            if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBFloat)) throw new NotSupportedException("ARGBFloat readback is required.");
            material = new Material(shader);
            target = new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            target.Create();
            readback = new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);
            Owners(); Semantics(); Normals(); Selection();
            report.passed = true;
        }
        catch (Exception error) { report.error = error.ToString(); throw; }
        finally
        {
            RenderTexture.active = previous;
            if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
            if (readback != null) UnityEngine.Object.DestroyImmediate(readback);
            if (material != null) UnityEngine.Object.DestroyImmediate(material);
            File.WriteAllText(absolute, JsonUtility.ToJson(report,true));
        }
    }

    private static Color Read(int mode)
    {
        material.SetFloat("_ProbeMode",mode);
        Graphics.Blit(Texture2D.whiteTexture,target,material);
        RenderTexture.active=target;
        readback.ReadPixels(new Rect(0,0,1,1),0,0,false);
        readback.Apply(false,false);
        return readback.GetPixel(0,0);
    }
    private static Color Check(int mode,string label)
    {
        Color actual=Read(mode),legacy=Read(mode+100);
        Equal(actual,legacy,label+" original ABI");
        report.cases++;
        return actual;
    }
    private static void Equal(Color actual,Color expected,string label)
    {
        for(int channel=0;channel<4;channel++)
        {
            float a=actual[channel],e=expected[channel];
            if(Single.IsNaN(a)||Single.IsInfinity(a)||Mathf.Abs(a-e)>0.00001f)
                throw new InvalidOperationException(label+" channel "+channel+": "+a+" != "+e);
            report.assertions++;
        }
    }
    private static void Owners()
    {
        int[] owners={0,1,127,128,255,256,257,4660,32767,32768,43981,65534,65535,65536,109517};
        foreach(int raw in owners)
        {
            int owner=raw & 65535,other=65535-owner;
            material.SetFloat("_OwnerA",raw);material.SetFloat("_OwnerB",other);
            Color value=Check(0,"owner "+raw);
            Equal(value,new Color((owner>>8)/255f,(owner&255)/255f,owner,owner/65535f),"owner known bytes "+raw);
            value=Check(1,"owner pair "+raw);
            Equal(value,new Color((owner>>8)/255f,(owner&255)/255f,(other>>8)/255f,(other&255)/255f),"owner pair known bytes");
        }
    }
    private static void Semantics()
    {
        float[] ids={-3,0,0.49f,0.5f,0.51f,1.5f,127.5f,254.5f,255,260};
        float[] masks={-1,0,0.49f,0.5f,0.51f,1,2,3,256};
        foreach(float id in ids) foreach(float mask in masks)
        {
            material.SetFloat("_Tags",3);
            material.SetVector("_Values",new Vector4(id,id,0,0.37f));
            material.SetVector("_Masks",new Vector4(mask,2,0,0));
            Color value=Check(2,"byte/lane "+id+"/"+mask);
            float encoded=Mathf.Round(Mathf.Clamp(id,0,255))/255f;
            bool matches=(3 & (int)Mathf.Round(Mathf.Max(mask,0)))!=0;
            Equal(value,new Color(encoded,matches?encoded:0,matches?0.37f:0,0),"semantic known clamped byte and tag mask");
        }
        foreach(float weight in new[]{0f,0.37f,1f,1.25f}) foreach(int tags in new[]{0,1,2,3,255})
        {
            material.SetFloat("_Tags",tags);
            material.SetVector("_Values",new Vector4(-1,256,0,weight));
            material.SetVector("_Masks",new Vector4(1,2,0,0));
            Color value=Check(3,"semantic pair "+tags+"/"+weight);
            Equal(value,new Color(0,(tags&1)!=0?weight:0,(tags&2)!=0?1:0,(tags&2)!=0?weight:0),"semantic pair known matching lanes including explicit zero weight");
        }
    }
    private static void Normals()
    {
        Vector3[] vectors={Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back,
            new Vector3(0.2f,0.4f,-0.7f).normalized,new Vector3(-0.6f,0.1f,-0.3f).normalized,
            new Vector3(0.13f,-0.91f,0.29f).normalized,Vector3.zero,new Vector3(-1e-8f,-3e-8f,-1e-8f)};
        foreach(Vector3 n in vectors)
        {
            material.SetVector("_Values",new Vector4(n.x,n.y,n.z,7.25f));
            Color oct=Check(4,"two oct expressions "+n);
            Color rgb=Check(6,"geometry RGB "+n);
            Equal(rgb,new Color(n.x*0.5f+0.5f,n.y*0.5f+0.5f,n.z*0.5f+0.5f,7.25f),"geometry known RGB and unchanged depth");
            if(n.sqrMagnitude>0.9f)
            {
                material.SetVector("_Values",new Vector4(oct.r,oct.g,0,0));
                Color decoded=Check(5,"branch oct decode "+n);
                Equal(decoded,new Color(n.x,n.y,n.z,1),"branch oct axis/asymmetric round trip");
                material.SetVector("_Values",new Vector4(oct.b,oct.a,0,0));
                decoded=Check(5,"optimized oct decode "+n);
                Equal(decoded,new Color(n.x,n.y,n.z,1),"optimized oct axis/asymmetric round trip");
            }
        }
        foreach(Vector2 encoded in new[]{Vector2.zero,Vector2.one,new Vector2(0.5f,0.5f),new Vector2(0.17f,0.93f)})
        {
            material.SetVector("_Values",new Vector4(encoded.x,encoded.y,0,0));
            Check(5,"raw oct decode "+encoded);
        }
    }
    private static void Selection()
    {
        foreach(Vector2 coverage in new[]{new Vector2(-1,2),new Vector2(0,1),new Vector2(0.37f,0.83f)})
        {
            material.SetFloat("_OwnerA",511);material.SetFloat("_OwnerB",256);
            material.SetVector("_Values",new Vector4(coverage.x,coverage.y,0,0));
            Color packed=Check(7,"selection low-byte/saturated coverage "+coverage);
            Equal(packed,new Color(1,Mathf.Clamp01(coverage.x),0,Mathf.Clamp01(coverage.y)),"selection known low-byte identity");
            material.SetVector("_Values",new Vector4(packed.r,packed.g,packed.b,packed.a));
            Color unpacked=Check(8,"selection decode "+coverage);
            Equal(unpacked,new Color(255,packed.g,0,packed.a),"selection known decoded ids");
        }
        material.SetVector("_Values",new Vector4(-1,-0.25f,2,1.5f));
        Equal(Check(8,"selection raw out-of-range channels"),new Color(0,-0.25f,255,1.5f),"selection decoder only clamps IDs");
    }
}
