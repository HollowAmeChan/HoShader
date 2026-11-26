using System;
using System.Collections.Generic;
using System.IO;
using HoShader.ClothURP.Editor;
using HoShader.EnvironmentURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Private-host GPU checks against the original analytical three-band response.
// Copy this file and ClothShadowResponseProbe.shader into the host's Assets/Editor.
public static class ClothShadowResponseChecks
{
    const int Width = 16384;
    static readonly List<Object> Owned = new();
    static readonly List<string> Checks = new();
    static float maxError;

    sealed class Source
    {
        public Vector3 albedo = new(.42f,.67f,.83f), original = Vector3.forward, normal = Vector3.forward;
        public Vector3 direction = new(.8f,0,-.6f), light = new(1.2f,.8f,.6f), indirect = Vector3.zero;
        public Vector3 normalStrength = Vector3.one, receive = Vector3.one;
        public Vector3 border = new(.55f,.3f,.14f), blur = new(.18f,.12f,.1f);
        public Color color1 = new(.63f,.41f,.28f,1), color2 = new(.28f,.38f,.62f,.8f), color3 = new(.09f,.18f,.31f,.65f);
        public Color borderColor = new(.7f,.16f,.04f,1), strengthMask = Color.white;
        public Color tex1 = Color.clear, tex2 = Color.clear, tex3 = Color.clear, bakedAO = Color.white;
        public float visibility = .7f, strength = .76f, mainStrength, envStrength, backface;
        public float maskType, flatBorder = 1, flatBlur = 1, aoStrength = 1, borderRange = .07f;
        public float receiveMask = 1, faceSign = 1, aoSource = 3, aoWeight = 1, aoLevel, aoContrast = 1, aoMask = 1;
        public float realtimeAvailable = 1, realtime = 1;
        public bool enabled = true;
    }

    [Serializable] sealed class Report
    {
        public string unity, device;
        public bool success;
        public float maxReferenceError, narrowBandMaxError, stepMaxError;
        public string quantizationNote;
        public string[] checks;
    }

    public static void Run()
    {
        string project = Path.GetFullPath(Application.dataPath).Replace('\\','/');
        Require(project.StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase),"private host only");
        Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null,"GPU required");
        PlayerSettings.colorSpace = ColorSpace.Linear;
        ShaderUtil.allowAsyncCompilation = false;
        var shader = Shader.Find("Hidden/HoShader/Shadow Response Probe");
        Require(shader != null,"probe shader installed");
        var material = Own(new Material(shader));
        var target = Own(new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear));
        target.Create();
        try
        {
            Check(new Source(),"transparent-black shader defaults retain albedo",true);
            Check(new Source { receive = new Vector3(1,0,.43f), visibility = .23f },"independent receive before LUT");
            Check(new Source { original = new(.8f,0,.6f), normal = new(-.6f,0,.8f), normalStrength = new(0,.27f,1), direction = Vector3.forward },"independent unnormalised normal interpolation");
            Check(new Source { tex1 = new(.8f,.3f,.1f,.46f),tex2 = new(.2f,.4f,.7f,.85f),tex3 = new(.1f,.8f,.3f,.7f),mainStrength=.25f },"spatial RGBA color maps and main-strength tint");
            Check(new Source { mainStrength=1,envStrength=.67f,indirect=new(.18f,.42f,.7f),direction=new(.9165f,0,.4f) },"albedo-dependent tint, environment blend and upper clamp");
            Check(new Source { faceSign=-1,backface=1 },"backface forces all four weights");
            Check(new Source { strengthMask=new(.35f,.6f,.75f,.8f),strength=.52f },"strength mask weights first layer only");
            Check(new Source { receiveMask=.36f,receive=new(1,.1f,.8f),visibility=.08f },"spatial receive mask");
            Check(new Source { maskType=2,strengthMask=new(.15f,.78f,.2f,.6f),flatBlur=.18f,direction=new(-.8f,.3f,.52f) },"source SDF channels and object axes");
            Check(new Source { maskType=1,strengthMask=new(.43f,.2f,.1f,1),flatBorder=.4f,flatBlur=.8f },"legacy flat mask interpolation");
            Check(new Source { realtime=.37f,aoLevel=-.14f,aoContrast=1.41f,aoMask=.62f,aoWeight=.7f,bakedAO=new(.48f,.71f,.92f,1) },"mixed AO is masked per input then multiplied");
            Check(new Source { realtime=.05f,realtimeAvailable=0,aoLevel=.8f },"unavailable realtime AO is neutral before remap");
            Check(new Source { enabled=false,visibility=0,realtime=0 },"disabled source shadows remain unshaded");
            CompileFamily("HoShader/Cloth URP",ClothMaterialUtility.SyncMaterial);
            CompileFamily("HoShader/Environment URP",EnvironmentMaterialUtility.SyncMaterial);

            var report = new Report { success=true,unity=Application.unityVersion,device=SystemInfo.graphicsDeviceType.ToString(),
                maxReferenceError=maxError,narrowBandMaxError=Quantization(.49995f,.0001f),stepMaxError=Quantization(.5f,0),
                quantizationNote="16384 endpoint samples with bilinear filtering approximate steps and sub-texel transitions; these errors are reported separately from runtime formula checks.",checks=Checks.ToArray() };
            string destination=Environment.GetEnvironmentVariable("HO_SHADOW_RUNTIME_REPORT");
            if (string.IsNullOrEmpty(destination)) destination=Path.GetDirectoryName(Application.dataPath)+"/../shadow-response-report.json";
            File.WriteAllText(destination,JsonUtility.ToJson(report,true));
            Debug.Log("HO_SHADOW_RESPONSE_CHECKS_OK "+JsonUtility.ToJson(report));
        }
        finally
        {
            foreach (var owned in Owned) if (owned) Object.DestroyImmediate(owned);
            Owned.Clear();
        }

        void Check(Source s,string name,bool defaults=false)
        {
            var lut=CreateRamp(s);
            material.SetTexture("_ShadowRamp",lut);
            material.SetFloat("_ShadowResponseEnabled",s.enabled?1:0);
            material.SetVector("_ShadowResponseNormal",s.normalStrength);
            material.SetVector("_ShadowResponseReceive",s.receive);
            material.SetVector("_ShadowResponseParams",new(s.strength,s.mainStrength,s.envStrength,s.backface));
            material.SetVector("_ShadowResponseMaskParams",new(s.maskType,s.flatBorder,s.flatBlur,s.aoStrength));
            material.SetVector("_ShadowResponseAOParams",new(s.aoSource,s.aoWeight,s.aoLevel,s.aoContrast));
            // These non-HDR Color properties retain source authoring values;
            // Unity converts their RGB to shader-linear values in this host.
            material.SetColor("_ShadowResponseColor1",s.color1);
            material.SetColor("_ShadowResponseColor2",s.color2);
            material.SetColor("_ShadowResponseColor3",s.color3);
            material.SetColor("_ShadowResponseBorderColor",s.borderColor);
            material.SetVector("_ProbeAlbedo",s.albedo);
            material.SetVector("_ProbeOriginal",s.original);
            material.SetVector("_ProbeNormal",s.normal);
            material.SetVector("_ProbeLight",new(s.direction.x,s.direction.y,s.direction.z,s.visibility));
            material.SetVector("_ProbeColor",s.light);
            material.SetVector("_ProbeGI",s.indirect);
            material.SetVector("_ProbeFaceAO",new(s.faceSign,s.realtimeAvailable,s.realtime,0));
            material.SetTexture("_ShadowResponseStrengthMask",Solid(s.strengthMask));
            material.SetTexture("_ShadowResponseReceiveMask",Solid(new(s.receiveMask,0,0,1)));
            material.SetTexture("_ShadowResponseAOMap",Solid(s.bakedAO));
            material.SetTexture("_ShadowResponseAOMask",Solid(new(s.aoMask,0,0,1)));
            if (!defaults)
            {
                material.SetTexture("_ShadowResponseColorTex1",Solid(s.tex1));
                material.SetTexture("_ShadowResponseColorTex2",Solid(s.tex2));
                material.SetTexture("_ShadowResponseColorTex3",Solid(s.tex3));
            }
            Near(Sample(),Reference(s),name);
            material.SetVector("_ProbeFaceAO",new(s.faceSign,s.realtimeAvailable,s.realtime,1));
            Near(Sample(),ReferenceAO(s),name+" AO");
        }

        Vector3 Sample()
        {
            ShaderUtil.CompilePass(material,0,true);
            Require(!ShaderUtil.ShaderHasError(shader),"probe compiles: "+ShaderMessages(shader));
            using var commands=new CommandBuffer();
            commands.SetRenderTarget(target); commands.ClearRenderTarget(false,true,Color.magenta);
            commands.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3);
            Graphics.ExecuteCommandBuffer(commands);
            var read=AsyncGPUReadback.Request(target);read.WaitForCompletion();
            Require(!read.hasError,"probe readback");
            Color color=read.GetData<Color>()[0];
            return new(color.r,color.g,color.b);
        }
    }

    static void CompileFamily(string name,Action<Material> sync)
    {
        var shader=Shader.Find(name);Require(shader!=null,"family installed "+name);
        var material=Own(new Material(shader));
        var source=new Source();var weights=CreateRamp(source);weights.name="HoShadowResponse.Weights";
        material.SetTexture("_ShadowRamp",weights);sync(material);
        Require(material.GetFloat("_ShadowResponseMode")==1,"weights marker enables "+name);
        material.SetTexture("_ShadowRamp",Texture2D.whiteTexture);sync(material);
        Require(material.GetFloat("_ShadowResponseMode")==0,"ordinary texture resets "+name);
        material.SetTexture("_ShadowRamp",null);sync(material);
        Require(material.GetFloat("_ShadowResponseMode")==0,"null resets "+name);
        material.SetTexture("_ShadowRamp",weights);sync(material);
        for(int pass=0;pass<material.passCount;++pass)
        {
            ShaderUtil.CompilePass(material,pass,true);
            Require(ShaderUtil.IsPassCompiled(material,pass)&&!ShaderUtil.ShaderHasError(shader),name+" pass "+pass+": "+ShaderMessages(shader));
        }
        foreach(string keyword in new[]{"_MAIN_LIGHT_SHADOWS_CASCADE","_ADDITIONAL_LIGHTS","_ADDITIONAL_LIGHT_SHADOWS","_SCREEN_SPACE_OCCLUSION","LIGHTMAP_ON","PROBE_VOLUMES_L1","_CLUSTER_LIGHT_LOOP"})
        {
            Shader.EnableKeyword(keyword);
            try {ShaderUtil.CompilePass(material,0,true);Require(!ShaderUtil.ShaderHasError(shader),name+" "+keyword+": "+ShaderMessages(shader));}
            finally {Shader.DisableKeyword(keyword);}
        }
        Checks.Add(name+" all passes, lighting variants and explicit encoding selection");
    }

    static Vector3 Reference(Source s)
    {
        Vector3 direct=Mul(s.albedo,s.light);
        if(!s.enabled)return direct;
        Vector3 h=new(Grade(s,0),Grade(s,1),Grade(s,2));
        Color mask=s.strengthMask;
        if(s.maskType==2)
        {
            float sdf=s.direction.x>0?mask.g:mask.r;
            Vector3 f=new(0,0,1),l=s.direction;l.y*=s.flatBlur;l=l.normalized;
            float g=Mathf.Clamp01(Vector3.Dot(l,f)*.5f+sdf*.5f+.25f);
            h=Vector3.LerpUnclamped(Vector3.one*g,h,mask.b);mask.r=mask.a;
        }
        Vector3 ao=ReferenceAO(s);
        for(int i=0;i<3;++i)h[i]*=Mathf.LerpUnclamped(1,Mathf.Clamp01(s.visibility),s.receive[i]*s.receiveMask)*Mathf.LerpUnclamped(1,ao[i],s.aoStrength);
        Vector4 t=new(Toon(h.x,s.border.x,s.blur.x),Toon(h.y,s.border.y,s.blur.y),Toon(h.z,s.border.z,s.blur.z),Toon(h.x,s.border.x,s.blur.x,s.borderRange));
        t*=s.faceSign<0?1-s.backface:1;
        float strength=s.strength;
        if(s.maskType==1)
        {
            float flat=Mathf.Clamp01((Vector3.Dot(new Vector3(0,.25f,1).normalized,s.direction)+s.flatBorder)/s.flatBlur);
            flat*=Mathf.LerpUnclamped(1,Mathf.Clamp01(s.visibility),s.receive.x);
            t=Vector4.LerpUnclamped(Vector4.one*flat,t,mask.r);
        }
        else strength*=mask.r;
        t.x=Mathf.LerpUnclamped(1,t.x,strength);
        Vector3 first=Mul(Vector3.LerpUnclamped(s.albedo,RGB(s.tex1),s.tex1.a),RGB(s.color1.linear));
        Vector3 second=Mul(Vector3.LerpUnclamped(s.albedo,RGB(s.tex2),s.tex2.a),RGB(s.color2.linear));
        Vector3 third=Mul(Vector3.LerpUnclamped(s.albedo,RGB(s.tex3),s.tex3.a),RGB(s.color3.linear));
        Vector3 dark=Vector3.LerpUnclamped(first,second,s.color2.a*(1-t.y));
        dark=Vector3.LerpUnclamped(dark,third,s.color3.a*(1-t.z));
        dark=Mul(Vector3.LerpUnclamped(dark,Mul(dark,s.albedo),s.mainStrength),s.light);
        for(int i=0;i<3;++i)
        {
            dark[i]=Mathf.LerpUnclamped(dark[i],s.albedo[i],Mathf.Clamp01(s.indirect[i]*s.envStrength));
            dark[i]=Math.Min(dark[i],direct[i]);
            dark[i]=Mathf.LerpUnclamped(dark[i],direct[i],t.w*s.borderColor.linear[i]);
        }
        return Vector3.LerpUnclamped(dark,direct,t.x);
    }
    static float Grade(Source s,int i)=>Mathf.Clamp01(Vector3.Dot(s.direction,Vector3.LerpUnclamped(s.original,s.normal,s.normalStrength[i]))*.5f+.5f);
    static Vector3 ReferenceAO(Source s)
    {
        if(s.aoSource==0)return Vector3.one;
        Vector3 result=Vector3.one;
        if(s.aoSource==1||s.aoSource==3)result=Vector3.LerpUnclamped(Vector3.one,RGB(s.bakedAO),s.aoMask);
        if(s.realtimeAvailable>.5f&&(s.aoSource==2||s.aoSource==3))
        {
            float realtime=Mathf.Clamp01((s.realtime-.5f)*(s.aoContrast>0?s.aoContrast:1)+.5f-s.aoLevel);
            result*=Mathf.LerpUnclamped(1,realtime,s.aoMask*(s.aoSource==3?s.aoWeight:1));
        }
        return result;
    }
    static Texture2D CreateRamp(Source source)
    {
        var texture=Own(new Texture2D(Width,1,TextureFormat.RGBAHalf,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp});
        var pixels=new Color[Width];
        for(int i=0;i<Width;++i){float h=i/(float)(Width-1);pixels[i]=new(Toon(h,source.border.x,source.blur.x),Toon(h,source.border.y,source.blur.y),Toon(h,source.border.z,source.blur.z),Toon(h,source.border.x,source.blur.x,source.borderRange));}
        texture.SetPixels(pixels);texture.Apply(false,false);return texture;
    }
    static float Quantization(float border,float blur)
    {
        float error=0;
        for(int i=0;i<=4000;++i)
        {
            float h=border-.001f+i*.002f/4000;
            float x=Mathf.Clamp01(h)*(Width-1);int lo=Mathf.FloorToInt(x);int hi=Math.Min(lo+1,Width-1);
            float sampled=Mathf.LerpUnclamped(Toon(lo/(float)(Width-1),border,blur),Toon(hi/(float)(Width-1),border,blur),x-lo);
            error=Math.Max(error,Math.Abs(sampled-Toon(h,border,blur)));
        }
        return error;
    }
    static float Toon(float h,float border,float blur,float range=0)
    {float min=Mathf.Clamp01(border-blur*.5f-range),max=Mathf.Clamp01(border+blur*.5f);return max<=min?(h>=min?1:0):Mathf.Clamp01((h-min)/(max-min));}
    static Texture2D Solid(Color color){var t=Own(new Texture2D(1,1,TextureFormat.RGBAFloat,false,true));t.SetPixel(0,0,color);t.Apply();return t;}
    static T Own<T>(T value)where T:Object{Owned.Add(value);return value;}
    static Vector3 RGB(Color c)=>new(c.r,c.g,c.b);
    static Vector3 Mul(Vector3 a,Vector3 b)=>Vector3.Scale(a,b);
    static string ShaderMessages(Shader shader)=>string.Join("; ",Array.ConvertAll(ShaderUtil.GetShaderMessages(shader),m=>m.message+" "+m.file+":"+m.line));
    static void Near(Vector3 actual,Vector3 expected,string name)
    {
        float error=Math.Max(Math.Abs(actual.x-expected.x),Math.Max(Math.Abs(actual.y-expected.y),Math.Abs(actual.z-expected.z)));
        maxError=Math.Max(maxError,error);Require(error<.002f,name+" expected "+expected+" got "+actual+" delta "+error);Checks.Add(name);
    }
    static void Require(bool value,string message){if(!value)throw new InvalidOperationException("Shadow response: "+message);}
}
