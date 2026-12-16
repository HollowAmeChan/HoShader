// Quality check for the six Ho character/effect materials and both stage packages.
// In an independent Unity 6000.3 Forward+ test project copy this file to Assets/Editor.
// -batchmode -quit -force-d3d12 -executeMethod HoStageMaterialProbe.Run -stageMaterialOut Review/StageMaterials
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HoShader.EffectURP;
using HoShader.EnvironmentURP.Editor;
using Object = UnityEngine.Object;

public static class HoStageMaterialProbe
{
    static readonly string[] Names = { "Skin/URP/Stylized", "Skin/URP/Eye", "Hair/URP/Hair", "Cloth/URP/Cloth", "Fur/URP/Fuzz", "Effect/URP/Layered Toon" };
    const int Cell = 128;
    const string Saturation = "_AdditionalLightSaturation", Limit = "_AdditionalLightLimit", Specular = "_AdditionalLightSpecular";

    static string Gain(Material m) => m.HasProperty("_AdditionalLightIntensity") ? "_AdditionalLightIntensity" : "_AdditionalLightStrength";

    static void F(Material m, string key, float value)
    {
        if (m.HasProperty(key)) m.SetFloat(key, value);
    }

    static void Controls(Material m, float gain = 1, float saturation = 1, float limit = 0, float specular = 0)
    {
        F(m,Gain(m),gain);
        F(m,Saturation,saturation);
        F(m,Limit,limit);
        F(m,Specular,specular);
    }

    static void Standard(Material m)
    {
        foreach (var key in new[] {"_BaseMap", "_MainTex","_ShadowReceiveMask","_ShadowStrengthMask"})
            if(m.HasProperty(key)) m.SetTexture(key, Texture2D.whiteTexture);
        foreach (var key in new[] {"_BaseColor","_Color"})
            if(m.HasProperty(key)) m.SetColor(key,new Color(.8f,.8f,.8f,1));
        foreach (var key in new[]{"_UseShadow","_UseEnvironmentLighting","_UseEmission","_UseMatCap","_Metallic","_LightMin",
            "_UseFaceSdf","_UseRim","_UseOutline","_UseAODarkening","_RootOcclusion","_UseBacklight","_UseSilk","_Surface",
            "_SurfaceMode","_RenderMode","_AlphaClip","_AlphaToCoverage","_DstBlend","_DebugMode","_PrimaryHighlightShift",
            "_SecondaryHighlightShift","_HairFlowStrength","_HairShiftStrength","_AOInput","_AOSource"}) F(m,key,0);
        foreach (var key in new[]{"_Lighting","_ZWrite","_SurfaceEnabled","_SrcBlend","_MainLightStrength","_UseSpecular",
            "_SpecularStrength","_ApplySpecular","_DirectSpecularStrength","_PrimaryHighlightStrength"}) F(m,key,1);
        F(m,"_Smoothness",.46f);
        F(m,"_PrimaryHighlightWidth",.4f);
        F(m,"_LayerCount",4);
        F(m,"_FurLength",.002f);
        F(m,"_LightMax",8);
        F(m,"_Cull",2);
        m.renderQueue=(int)RenderQueue.Geometry;
    }

    public static void Run()
    {
        if (!Application.isBatchMode || Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("Use a fresh batch editor with a GPU.");
        for (int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++)
            if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                throw new InvalidOperationException("An editor scene has unsaved changes.");
        var args=Environment.GetCommandLineArgs();
        int arg=Array.IndexOf(args,"-stageMaterialOut");
        string dir=Path.GetFullPath(arg<0?"Review/StageMaterials":args[arg+1]);
        Directory.CreateDirectory(dir);
        string status=Path.Combine(dir,"result.txt");
        File.WriteAllText(status,"RUNNING\n");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var asyncCompile=ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation=false;
        var owned=new List<Object>();
        T Own<T>(T o) where T:Object { owned.Add(o);return o; }
        var checks=new List<string>();
        var comparisons=new List<string>{"case\tshader\tmax_pixel_delta"};
        var readings=new List<string>{"case\tshader\tr\tg\tb"};
        var errors=new List<string>();
        void Check(bool ok,string name)
        {
            checks.Add((ok?"PASS\t":"FAIL\t")+name);
            if(!ok)errors.Add(name);
        }
        Material New(string name)
        {
            var s=Shader.Find(name);
            if(!s||!s.isSupported)throw new InvalidOperationException("Missing shader "+name);
            return Own(new Material(s));
        }

        try
        {
            var screen=New(HoStageScreen.ShaderName);
            screen.SetTexture("_MainTex",Texture2D.whiteTexture);
            screen.SetFloat("_ScreenAspect",5);
            screen.SetFloat("_ScreenTime",42);
            screen.SetFloat("_Blackout",.25f);
            foreach(HoScreenStyle style in Enum.GetValues(typeof(HoScreenStyle)))
            {
                HoStagePresets.ApplyScreen(screen,style);
                Check(screen.GetTexture("_MainTex")==Texture2D.whiteTexture && screen.GetFloat("_ScreenAspect")==5 &&
                    screen.GetFloat("_ScreenTime")==42 && screen.GetFloat("_Blackout")==.25f,"preserve inputs "+style);
            }
            Check(new[]{"_LEDStrength","_TubeStrength","_Phosphor","_ScanlineStrength","_Chroma","_Curvature","_Vignette"}
                .All(k=>screen.GetFloat(k)==0),"clean preset resets masks");
            var lamp=New(HoStagePresets.MarqueeShaderName);
            HoStagePresets.ApplyMarquee(lamp,Color.yellow,3,134,.7f,.2f,-.25f,5,.33f);
            Check(lamp.GetFloat("_Tempo")==134 && lamp.GetFloat("_Speed")==-.25f,"marquee chase");
            var signal=New(HoStagePresets.SignalShaderName);
            HoStagePresets.ApplySignal(signal,8,5);
            Check(signal.GetFloat("_Pattern")==8 && signal.GetFloat("_Aspect")==5,"screen signal");
            var environment=New(EnvironmentMaterialUtility.ShaderName);
            foreach (HoStageSurface style in Enum.GetValues(typeof(HoStageSurface)))
            {
                HoStageSurfacePresets.Apply(environment,style);
                Check(!EnvironmentMaterialUtility.HasMutedDirectLight(environment),"direct response "+style);
            }
            HoStageSurfacePresets.Apply(environment,HoStageSurface.BlackMirror);
            Check(environment.GetFloat("_Metallic")==.865f && environment.GetFloat("_Smoothness")==.917f &&
                environment.GetFloat("_SpecularHighlights")==1,"black mirror");
            environment.SetFloat("_Metallic",1);
            environment.SetFloat("_SpecularHighlights",0);
            Check(EnvironmentMaterialUtility.HasMutedDirectLight(environment),"near-metallic warning");


            if (args.Contains("-stageReference"))
            {
                void Sample(string name, Material expected, string fields, bool keywords=false)
                {
                    var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/StageReferenceAssets/"+name+".mat");
                    if (!mat || mat.shader!=expected.shader)
                        throw new InvalidOperationException("Sample or shader missing for "+name);
                    var diff=new List<string>();
                    foreach (var field in fields.Split(' '))
                    {
                        if (!mat.HasProperty(field)) { diff.Add(field); continue; }
                        if (field=="_BaseColor")
                        {
                            if (((Vector4)(mat.GetColor(field)-expected.GetColor(field))).sqrMagnitude>1e-8f)
                                diff.Add(field);
                        }
                        else if (Mathf.Abs(mat.GetFloat(field)-expected.GetFloat(field))>.00001f)
                            diff.Add(field);
                    }
                    if (keywords && !mat.shaderKeywords.OrderBy(k=>k).SequenceEqual(expected.shaderKeywords.OrderBy(k=>k)))
                        diff.Add("keywords");
                    Check(diff.Count==0,"UPM sample "+name+" "+string.Join(", ",diff));
                }
                var screens=new[]{"Screen LED","Screen Tubes","Screen CRT","Screen Clean"};
                foreach (HoScreenStyle style in Enum.GetValues(typeof(HoScreenStyle)))
                {
                    HoStagePresets.ApplyScreen(screen,style);
                    Sample("StageDisplays/"+screens[(int)style],screen,
                        "_Brightness _Contrast _Saturation _BlackLevel _LEDStrength _Rows _DotSize _PixelSnap _Phosphor " +
                        "_TubeStrength _TubeCount _TubeAxis _ScanlineStrength _Scanlines _ScanSpeed _Curvature _Chroma _Vignette");
                }
                HoStagePresets.ApplyMarquee(lamp,new Color(1,.69f,.18f),2);
                lamp.SetFloat("_ExternalTime",0);
                Sample("StageDisplays/Marquee Chase",lamp,
                    "_BaseColor _Intensity _Tempo _Sweep _Pulse _Speed _Count _Swing _ExternalTime");
                HoStagePresets.ApplySignal(signal,5,16f/9f);
                Sample("StageDisplays/Signal Arcs",signal,"_Pattern _Aspect _Gain _Softness");
                var surfaces=new[]{"Black Mirror","Satin Deck","Truss","Fixture","Black Drape"};
                foreach (HoStageSurface style in Enum.GetValues(typeof(HoStageSurface)))
                {
                    HoStageSurfacePresets.Apply(environment,style);
                    Sample("StageSurfaces/"+surfaces[(int)style],environment,
                        "_BaseColor _Metallic _Smoothness _EnvironmentDiffuseStrength _EnvironmentReflectionStrength " +
                        "_SpecularHighlights _ProbeReflections _EnvironmentReflections _UseEnvironmentLighting _DiffuseLightLimit " +
                        "_AdditionalLightIntensity _UseShadow _ReceiveShadows _HoRPShadowMode",true);
                }
            }

            var root=Own(new GameObject("Additional lights test"));
            GameObject Node(string name)
            {
                var go=new GameObject(name);
                go.transform.SetParent(root.transform,false);
                return go;
            }
            RenderSettings.skybox=null;RenderSettings.fog=false;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=Color.black;
            RenderSettings.ambientIntensity=0;
            RenderSettings.ambientProbe=new SphericalHarmonicsL2();
            RenderSettings.reflectionIntensity=0;
            var profile=Own(ScriptableObject.CreateInstance<VolumeProfile>());
            foreach (var type in TypeCache.GetTypesDerivedFrom<VolumeComponent>().Where(t=>!t.IsAbstract &&
                (t.Name.StartsWith("Ho",StringComparison.Ordinal) || t.Name=="ImageProcessStackVolume")))
            {
                var field=type.GetField("enable")??type.GetField("Enable")??type.GetField("enableAtmosphere");
                if (field==null || field.FieldType!=typeof(BoolParameter)) continue;
                var c=Own(profile.Add(type,false));
                ((BoolParameter)field.GetValue(c)).Override(false);
            }
            var volume=Node("Isolate material response").AddComponent<Volume>();
            volume.isGlobal=true;volume.priority=10000;volume.sharedProfile=profile;
            var camera=Node("orthographic").AddComponent<Camera>();
            camera.transform.position=new Vector3(0,0,-14);
            camera.enabled=false;camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.black;camera.orthographic=true;
            camera.orthographicSize=.75f;camera.nearClipPlane=.1f;camera.farClipPlane=40;
            camera.allowHDR=true;camera.allowMSAA=false;camera.useOcclusionCulling=false;
            var urp=camera.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing=false;urp.renderShadows=false;urp.antialiasing=AntialiasingMode.None;
            urp.requiresDepthTexture=true;urp.SetRenderer(0);
            int width=Cell*Names.Length;
            var rt=Own(new RenderTexture(width,Cell,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear));
            if(!rt.Create())throw new InvalidOperationException("ARGBHalf unavailable");
            camera.targetTexture=rt;camera.aspect=Names.Length;
            var tex=Own(new Texture2D(width,Cell,TextureFormat.RGBAFloat,false,true));
            var quad=Own(new Mesh());
            const float a=.645f;
            quad.vertices=new[]{new Vector3(-a,-a,0),new Vector3(-a,a,0),new Vector3(a,a,0),new Vector3(a,-a,0)};
            quad.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};quad.uv2=quad.uv;
            quad.normals=Enumerable.Repeat(Vector3.back,4).ToArray();
            quad.tangents=Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray();
            quad.colors=Enumerable.Repeat(Color.white,4).ToArray();
            quad.triangles=new[]{0,1,2,0,2,3};quad.RecalculateBounds();
            var targets=new MeshRenderer[Names.Length];
            var mats=new Material[Names.Length];
            for(int i=0;i<mats.Length;i++)
            {
                var go=Node(Names[i]);
                go.transform.localPosition=new Vector3((i-(Names.Length-1)*.5f)*1.5f,0,0);
                go.AddComponent<MeshFilter>().sharedMesh=quad;
                var m=mats[i]=New("Ho/"+Names[i]);
                Check(m.HasProperty(Saturation)&&m.GetFloat(Saturation)==1&&m.HasProperty(Limit)&&m.GetFloat(Limit)==0 &&
                    m.HasProperty(Gain(m))&&m.GetFloat(Gain(m))==1,Names[i]+" neutral defaults");
                if(i!=5)Check(m.HasProperty(Specular)&&m.GetFloat(Specular)==(i==2?0:1),Names[i]+" specular default");
                Standard(m);
                var renderer=targets[i]=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=m;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
            Light Lamp(string name,LightType type,Color color,float intensity)
            {
                var l=Node(name).AddComponent<Light>();
                l.type=type;l.color=color;l.intensity=intensity;l.range=25;
                l.lightmapBakeType=LightmapBakeType.Realtime;l.shadows=LightShadows.None;
                l.transform.position=new Vector3(0,0,-10);
                if(type==LightType.Spot){l.spotAngle=106;l.innerSpotAngle=87;}
                l.enabled=false;
                return l;
            }
            var key=Lamp("key",LightType.Directional,Color.white,.47f);
            var red=Lamp("point",LightType.Point,Color.red,80);
            var blue=Lamp("spot",LightType.Spot,Color.blue,40);
            Color[] Read(string label)
            {
                camera.Render();camera.Render();
                var old=RenderTexture.active;
                try
                {
                    RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,width,Cell),0,0,false);tex.Apply(false,false);
                }
                finally { RenderTexture.active=old; }
                var pixels=tex.GetPixels();
                var values=new Color[mats.Length];
                for(int i=0;i<mats.Length;i++)
                {
                    Color mean=Color.clear;
                    for(int y=32;y<96;y++)for(int x=32;x<96;x++)mean+=pixels[y*width+i*Cell+x];
                    mean/=4096;values[i]=mean;
                    readings.Add(FormattableString.Invariant($"{label}\t{Names[i]}\t{mean.r:G9}\t{mean.g:G9}\t{mean.b:G9}"));
                }
                return values;
            }
            float Peak(Color value)=>Mathf.Max(Mathf.Abs(value.r),Mathf.Max(Mathf.Abs(value.g),Mathf.Abs(value.b)));
            if (args.Contains("-stageReference"))
            {
                var old=Names.Select(name=>New("Hidden/HoStageReference/"+name)).ToArray();
                foreach(var m in old) Standard(m);
                key.enabled=red.enabled=blue.enabled=true;
                RenderSettings.sun=key;
                var fill=Lamp("fill",LightType.Directional,new Color(.05f,.93f,.21f),.15f);
                fill.enabled=true;
                void Compare(string label)
                {
                    // Match the centre 64x64 of each card, checking every HDR pixel before averaging.
                    Read("current_"+label);
                    var current=tex.GetPixels();
                    for(int i=0;i<old.Length;i++) targets[i].sharedMaterial=old[i];
                    Read("legacy_"+label);
                    var legacy=tex.GetPixels();
                    for(int i=0;i<old.Length;i++)
                    {
                        targets[i].sharedMaterial=mats[i];
                        float difference=0;
                        for(int y=32;y<96;y++) for(int x=32;x<96;x++)
                        {
                            var index=y*width+i*Cell+x;
                            difference=Mathf.Max(difference,Peak(current[index]-legacy[index]));
                        }
                        comparisons.Add(FormattableString.Invariant($"{label}\t{Names[i]}\t{difference:G9}"));
                        Check(difference<.001f,Names[i]+" legacy "+label);
                    }
                }
                Compare("mixed");
                foreach (var mat in mats.Concat(old)) { F(mat,"_UseShadow",1); F(mat,"_ShadowMode",1); }
                Compare("shadow_mode");
                for (int i=0;i<old.Length;i++)
                {
                    if (!old[i].HasProperty(Gain(old[i]))) continue;
                    F(old[i],Gain(old[i]),.37f);
                    F(mats[i],Gain(mats[i]),.37f);
                }
                Compare("custom_gain");
                foreach (var m in mats) { Standard(m); F(m,Gain(m),1); }
                key.enabled=red.enabled=blue.enabled=fill.enabled=false;
                RenderSettings.sun=null;
            }
            var dark=Read("dark");
            key.enabled=true;RenderSettings.sun=key;
            var main=Read("main");
            foreach(var m in mats)Controls(m,0,0,.02f,0);
            var keyAfter=Read("main_after");
            key.enabled=false;RenderSettings.sun=null;red.enabled=true;
            var off=Read("point_off");
            foreach(var m in mats)Controls(m);
            var full=Read("point");
            foreach(var m in mats)Controls(m,.5f);
            var half=Read("point_half");
            foreach(var m in mats)Controls(m,1,0);
            var grey=Read("point_grey");
            foreach(var m in mats)Controls(m,1,.5f);
            var tint=Read("point_tint");
            foreach(var m in mats)Controls(m,1,1,0,1);
            var spec=Read("point_highlight");
            foreach(var m in mats)Controls(m);
            blue.enabled=true;
            var both=Read("both");
            foreach(var m in mats)Controls(m,1,1,.07f);
            var limited=Read("both_limited");
            key.enabled=true;RenderSettings.sun=key;
            var mixed=Read("mixed_limited");
            key.enabled=false;RenderSettings.sun=null;
            foreach(var m in mats)Controls(m);
            var again=Read("both_restored");
            for(int i=0;i<mats.Length;i++)
            {
                string id=Names[i]+" ";
                Check(Peak(main[i]-dark[i])>.01f && Peak(main[i]-keyAfter[i])<.002f,id+"unchanged key");
                Check(Peak(off[i]-dark[i])<.002f,id+"zero gain");
                float r=full[i].r-dark[i].r;
                Check(r>.08f && Mathf.Abs((half[i].r-dark[i].r)/r-.5f)<.01f,id+"half gain");
                Check(grey[i].g-full[i].g>.01f && grey[i].b-full[i].b>.01f && full[i].r-grey[i].r>.01f,id+"desaturate");
                Check(Peak(grey[i]-dark[i]-new Color(.2126f,.2126f,.2126f)*r)<.001f,id+"luma on neutral base");
                Check(Peak(tint[i]-(grey[i]+full[i])*.5f)<.001f,id+"saturation midpoint");
                Check(Peak(mixed[i]-limited[i]-main[i]+dark[i])<.002f,id+"limit leaves key intact");
                Check(both[i].b-full[i].b>.03f && Peak(both[i]-again[i])<.002f,id+"spot and restore");
                var low=limited[i]-dark[i];var high=both[i]-dark[i];
                Check(Peak(low)<=.071f && low.r>.02f && Mathf.Abs(low.b/low.r-high.b/high.r)<.025f,id+"peak and chroma");
                if(i!=5)Check(spec[i].r-full[i].r>.00001f,id+"highlight response");
            }
            foreach(var shader in owned.OfType<Material>().Select(m=>m.shader).Distinct())
            {
                var messages=ShaderUtil.GetShaderMessages(shader).Where(m=>m.severity.ToString()=="Error").ToArray();
                Check(messages.Length==0,shader.name+" compilation "+string.Join(" | ",messages.Take(2).Select(m=>m.message)));
            }
            camera.targetTexture=null;
            rt.Release();
            volume.sharedProfile=null;profile.components.Clear();
            if(errors.Count!=0)throw new InvalidOperationException(string.Join(" | ",errors));
            File.WriteAllText(status,$"PASS {checks.Count}\n{Application.unityVersion}\n{SystemInfo.graphicsDeviceName}\n{SystemInfo.graphicsDeviceType}\n");
            Debug.Log($"[HoStageMaterial] PASS {checks.Count} {dir}");
        }
        catch(Exception ex)
        {
            File.WriteAllText(status,"FAIL\n"+ex);
            throw;
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation=asyncCompile;
            foreach(var x in owned.OfType<RenderTexture>())if(x) x.Release();
            foreach(var x in owned.OfType<GameObject>())if(x)Object.DestroyImmediate(x);
            for(int i=owned.Count-1;i>=0;i--)if(owned[i])Object.DestroyImmediate(owned[i]);
            File.WriteAllLines(Path.Combine(dir,"checks.tsv"),checks);
            File.WriteAllLines(Path.Combine(dir,"readings.tsv"),readings);
            if (comparisons.Count>1) File.WriteAllLines(Path.Combine(dir,"comparisons.tsv"),comparisons);
        }
    }
}
