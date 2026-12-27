using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HoLive;
using HoLive.Fixtures;
using HoLive.Editor;
using HoLive.Structures;
using Object = UnityEngine.Object;

public static class HoFixtureChecks
{
    static readonly List<string> checks = new();
    static string dir;
    static void Check(bool ok, string what)
    {
        if (!ok) throw new InvalidOperationException(what);
        checks.Add("PASS\t" + what);
    }

    static float Aperture(HoFixture lamp)
    {
        using var data = new SerializedObject(lamp.volume);
        return data.FindProperty("apertureRadius")?.floatValue ?? 0;
    }

    static void CheckApertures(HoFixtureLibrary stock,Transform parent)
    {
        foreach (var level in new[] { HoFixtureOutput.Lens, HoFixtureOutput.Surface })
        {
            var bare=stock.Create(parent,"Bare",HoFixtureModel.Beam,Vector3.zero,output:level);
            Check(!bare.volume && !bare.GetComponent<HoFixtureAperture>(),level+" has no beam driver");
            Object.DestroyImmediate(bare.gameObject);
        }
        var old=stock.CreateLegacy(parent,"Existing beam",HoFixtureModel.Beam,Vector3.zero);
        Check(!old.GetComponent<HoFixtureAperture>() && Aperture(old)==0 && old.initial.beamPower==340 &&
            old.initial.airAngle==3.8f && old.volume.sourceRadius==.56f,"Legacy factory keeps original beam");
        Object.DestroyImmediate(old.gameObject);

        if (!HoFixtureAperture.Supported)
        {
            var point=stock.Create(parent,"Fallback",HoFixtureModel.Beam,Vector3.zero);
            Check(!point.GetComponent<HoFixtureAperture>() && !HoFixtureLibrary.SetLensDefaults(point) &&
                  point.initial.beamPower==340 && point.initial.airAngle==3.8f && point.volume.sourceRadius==.56f &&
                  point.volume.intensity==340 && point.volume.beamAngle==3.8f,"Older renderer preserves point settings");
            Object.DestroyImmediate(point.gameObject);
            return;
        }
        var beam=stock.Create(parent,"Scale",HoFixtureModel.Beam,Vector3.zero);
        var optics=beam.GetComponent<HoFixtureAperture>();
        parent.localScale=new Vector3(2,.5f,1);
        beam.transform.localRotation=Quaternion.Euler(0,0,45);
        beam.Aim(0,0);
        Check(Mathf.Abs(Aperture(beam)-.109f*.5f)<1e-5f,"Minor axis under rotated non-uniform parent");
        var state=beam.initial;
        state.airAngle=7;state.beamPower=37;state.roll=76;state.cookie=stock.gobos[1];
        parent.localScale=Vector3.one*2;
        beam.Apply(state,new HoLiveTime(0));
        Check(Mathf.Abs(Aperture(beam)-.218f)<1e-5f && beam.volume.intensity==37 && beam.volume.beamAngle==7 &&
            beam.lamp.cookie==state.cookie,"World scale applied once, cue wins and roll leaves radius intact");
        optics.enabled=false;
        Check(Aperture(beam)==0,"Disable aperture to return to point emission");
        parent.localScale=Vector3.one;
        optics.enabled=true;
        Check(Mathf.Abs(Aperture(beam)-.109f)<1e-5f,"Re-enable measures current size");
        Object.DestroyImmediate(beam.gameObject);

        int count=0;
        foreach (var kit in new[] { "Beam Bridge", "Four PAR Stand", "Deck Edge" })
        {
            var path="/Kits/"+kit+".prefab";
            var original=AssetDatabase.LoadAssetAtPath<GameObject>(HoStockBuilder.Root+"/Prefabs"+path);
            var variant=AssetDatabase.LoadAssetAtPath<GameObject>(HoStockBuilder.ApertureFolder+path);
            var lamps=variant.GetComponentsInChildren<HoFixture>(true);
            Check(PrefabUtility.GetCorrespondingObjectFromSource(variant)==original &&
                lamps.Select(f=>f.address).SequenceEqual(original.GetComponentsInChildren<HoFixture>(true).Select(f=>f.address)) &&
                lamps.All(f=>f.GetComponent<HoFixtureAperture>() && Aperture(f)>0),kit+" linked and addressed aperture lights");
            count+=lamps.Length;
        }
        Check(count==14,"All nested kit lights");
    }

    static void ProbeCells(HoFixture f,Camera camera)
    {
        const int dim=512;
        var mesh=f.lens.GetComponent<MeshFilter>().sharedMesh;
        var uv=mesh.uv;
        var timing=mesh.uv2;
        var vertices=mesh.vertices;
        var other=f.GetComponentsInChildren<Renderer>().Where(r=>r!=f.lens).ToArray();
        foreach(var body in other)body.enabled=false;
        var at=f.lens.bounds.center;
        camera.transform.SetPositionAndRotation(at+f.lens.transform.forward*2,Quaternion.LookRotation(-f.lens.transform.forward));
        camera.orthographic=true;
        camera.orthographicSize=Mathf.Max(f.lens.bounds.extents.x,f.lens.bounds.extents.y)*1.1f;
        camera.aspect=1;
        var rt=RenderTexture.GetTemporary(dim,dim,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        var tex=new Texture2D(dim,dim,TextureFormat.RGBAFloat,false,true);
        var previous=RenderTexture.active;
        try
        {
            camera.targetTexture=rt;
            int n=f.CellCount;
            var centers=Enumerable.Repeat(-1,n).ToArray();
            for(int k=0;k<uv.Length;++k)
                if((uv[k]-Vector2.one*.5f).sqrMagnitude<.00001f)
                    centers[Mathf.RoundToInt(timing[k].x*n)]=k;
            Check(centers.All(k=>k>=0),f.model+" center vertex for every cell");
            var split=new HoLensCells(0xDB6DB6,0x924924,Color.red);
            foreach(int step in new[]{0,1,-1,n+1,0})
            {
                var cells=split.Shift(n,step);
                bool reset=step==n+1;
                f.PaintLens(Color.blue,1,new HoLiveTime(0),reset?default:cells);
                camera.Render();camera.Render();
                RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,dim,dim),0,0,false);
                for(int i=0;i<n;++i)
                {
                    var point=camera.WorldToViewportPoint(f.lens.transform.TransformPoint(vertices[centers[i]]));
                    var c=tex.GetPixel((int)(point.x*dim),(int)(point.y*dim));
                    int src=((i-step)%n+n)%n;
                    bool active=reset||src%3!=0;
                    bool alt=!reset&&src%3==2;
                    if(active?(alt?c.r<.75f||c.b>.05f:c.b<.75f||c.r>.05f):c.maxColorComponent>.05f)
                        throw new InvalidOperationException($"{f.model} cell {i} shift {step} expected active={active}, alt={alt}, got {c}");
                }
                Check(true,$"{f.model} GPU readback for {n} cells, shift {step}, reset {reset}");
            }
        }
        finally
        {
            camera.orthographic=false;
            camera.targetTexture=null;
            RenderTexture.active=previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(tex);
            foreach(var body in other)body.enabled=true;
        }
    }

    public static void Run()
    {
        if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("A separate batch editor with GPU is required.");
        var args = Environment.GetCommandLineArgs();
        int n = Array.IndexOf(args, "-fixtureOut");
        dir = n < 0 ? "Review/Fixtures" : args[n+1];
        Directory.CreateDirectory(dir);
        if (Array.IndexOf(args, "-bakeStock") >= 0) HoStockBuilder.Bake();
        var stock = HoStockBuilder.Load();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ShaderUtil.allowAsyncCompilation = false;
        var space = new GameObject("Fixture bench").transform;
        try
        {
            Check(stock.sets.Length==HoFixtureLibrary.Variants && stock.finishes.All(m=>m && m.shader.isSupported) &&
                stock.emission && stock.emission.HasProperty("_CellMapHigh"),
                "Complete library with supported finishes");
            Color rim=stock.emission.GetColor("_EdgeColor");
            Check(stock.emission.GetColor("_BaseColor")==Color.white &&
                Mathf.Approximately(rim.r,rim.g) && Mathf.Approximately(rim.b,rim.g),
                "Neutral stock emission and rim");
            Check(stock.gobos.Length==4 && stock.gobos.All(x=>x && x.width==192), "All procedural cookies baked");
            CheckApertures(stock,space);
            var slots = new HashSet<int>();
            foreach(HoFixtureModel model in Enum.GetValues(typeof(HoFixtureModel)))
            for(int v=0;v<4;v++)
            {
                bool hanging=(v&1)!=0, compact=(v&2)!=0;
                int i=HoFixtureLibrary.Index(model,hanging,compact);
                Check(slots.Add(i) && ((int)model>=4 || i==(int)model+4*v),model+" stable library slot "+i);
                var g=stock.sets[i];
                string label=g.Base.Mesh.name;
                foreach(var part in new[]{g.Base,g.Pan,g.Tilt})
                {
                    Check(part.Mesh && part.Slots.Length==part.Mesh.subMeshCount &&
                        part.Mesh.vertices.All(p=>float.IsFinite(p.sqrMagnitude)) &&
                        part.Mesh.normals.All(p=>p.sqrMagnitude>.92f), label+" / "+part.Mesh.name+" slots, positions and normals");
                }
                Check(g.Lens.uv2.Length==g.Lens.vertexCount && g.Lens.uv.Length==g.Lens.vertexCount, label+" lens UV0 and cell phase");
                if((int)model >= (int)HoFixtureModel.Bank8)
                {
                    Check(g.Lens.bounds.max.z < g.Emitter.z && g.Emitter.x==0 && g.Emitter.y==0,
                        label+" emitter clears front cover");
                    var points=g.Lens.vertices.Concat(g.Tilt.Mesh.vertices);
                    float foot=g.PanPivot.y+g.TiltPivot.y;
                    Check(points.All(p=>float.IsFinite(p.sqrMagnitude) && p.y*p.y+p.z*p.z < foot*foot),
                        label+" clears floor through tilt");
                    Check(g.Lens.normals.All(x=>Mathf.Abs(x.sqrMagnitude-1)<.002f),
                        label+" normalised diffuser normals");
                }
                var r=stock.Create(space,label,model,new Vector3(.6f,1.2f,-.83f),hanging,HoFixtureOutput.Volume,compact,0,17,.81f);
                var extents=g.Lens.bounds.extents;
                float nominal=Mathf.Min(extents.x,extents.y);
                if (HoFixtureAperture.Supported)
                    Check(Mathf.Abs(Aperture(r)-nominal*.81f)<1e-5f && r.initial.airAngle>0 &&
                        r.volume.beamAngle==r.initial.airAngle && r.volume.intensity==r.initial.beamPower,
                        label+" actual lens and calibrated initialization");
                else Check(!r.GetComponent<HoFixtureAperture>(),label+" older renderer fallback");
                Check(g.Lens.uv2.Select(t=>Mathf.RoundToInt(t.x*r.CellCount)).Distinct().OrderBy(k=>k)
                    .SequenceEqual(Enumerable.Range(0,r.CellCount)),label+" cell address continuity");
                foreach(var target in new[]{new Vector3(.2f,0,3),new Vector3(-1,2,-3),new Vector3(2,4,0)})
                {
                    r.AimAt(target);
                    var state=HoFixtureState.Default;state.roll=58;state.cookie=stock.gobos[0];state.angle=1.2f;state.airAngle=1.7f;
                    r.Apply(state,new HoLiveTime(.5));
                    Check(Vector3.Dot(r.lamp.transform.forward,(target-r.lamp.transform.position).normalized)>.99999f &&
                        Mathf.Abs(r.lamp.spotAngle-2.6f)<.001f && r.lamp.cookie==stock.gobos[0] && r.volume.enabled &&
                        Mathf.Abs(r.volume.beamAngle-1.7f)<.001f,label+" target, optical axis, roll and narrow angle");
                }
                r.Blackout();
                Check(!r.lamp.enabled && !r.volume.enabled && r.LastState.lensPower==0,label+" blackout");
                Object.DestroyImmediate(r.gameObject);
                if(compact)continue;
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(HoStockBuilder.Root+"/Prefabs/"+model+(hanging?" Hanging":" Floor")+".prefab");
                Check(prefab && prefab.GetComponent<HoFixture>() && prefab.GetComponentsInChildren<MeshFilter>().Length==4 &&
                    prefab.GetComponentsInChildren<MeshRenderer>().All(m=>m.sharedMaterials.All(v=>v)),label+" prefab bindings");
                var loaded=prefab.GetComponent<HoFixture>();
                Check(!loaded.GetComponent<HoFixtureAperture>() && Aperture(loaded)==0,label+" base prefab unchanged");
                if (HoFixtureAperture.Supported)
                {
                    var variant=AssetDatabase.LoadAssetAtPath<GameObject>(HoStockBuilder.ApertureFolder+"/"+prefab.name+".prefab");
                    var optical=variant.GetComponent<HoFixture>();
                    Check(PrefabUtility.GetCorrespondingObjectFromSource(variant)==prefab && optical.GetComponent<HoFixtureAperture>() &&
                        Mathf.Abs(Aperture(optical)-nominal)<1e-5f && optical.initial.lightPower==loaded.initial.lightPower &&
                        optical.initial.angle==loaded.initial.angle && optical.initial.lensPower==loaded.initial.lensPower &&
                        (optical.initial.beamPower>0)==(loaded.initial.beamPower>0) &&
                        optical.initial.airAngle==optical.volume.beamAngle && optical.initial.beamPower==optical.volume.intensity,
                        label+" linked variant, surface, lens, standby and volume");
                }
                Check(loaded.initial.color==Color.white && loaded.initial.cells.mix==0 &&
                    loaded.lamp.color==Color.white && Mathf.Approximately(loaded.initial.lensPower,1.12f),
                    label+" neutral lens and spot");
            }
            space.rotation=Quaternion.identity;
            var camera=new GameObject("Camera").AddComponent<Camera>();
            camera.enabled=false;camera.allowHDR=true;camera.allowMSAA=false;camera.nearClipPlane=.02f;camera.farClipPlane=18;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.012f,.018f,.031f);
            var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=false;data.antialiasing=AntialiasingMode.None;
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.052f,.069f,.095f);
            Light Key(Vector3 eye,Color color,float intensity)
            {
                var l=new GameObject("Studio light").AddComponent<Light>();
                l.type=LightType.Directional;l.transform.position=eye;l.transform.LookAt(Vector3.up*.3f);
                l.color=color;l.intensity=intensity;
                return l;
            }
            var main=Key(new Vector3(-3.1f,4,2),new Color(.86f,.94f,1),1.03f);
            RenderSettings.sun=main;main.shadows=LightShadows.Soft;main.shadowBias=.016f;main.shadowNormalBias=.06f;
            Light Studio(Vector3 at, Vector3 target, Color c, float value, float angle)
            {
                var l=Key(at,c,value);l.type=LightType.Spot;l.spotAngle=angle;l.innerSpotAngle=.44f*angle;
                l.range=9;l.transform.LookAt(target);return l;
            }
            Studio(new Vector3(-1.63f,1.2f,-1.67f),Vector3.up*.44f,new Color(.12f,.52f,1),19,76);
            Studio(new Vector3(1.6f,2.28f,-1.01f),Vector3.up*.4f,new Color(1,.52f,.24f),15,70);
            Studio(new Vector3(-.46f,1.44f,1.92f),Vector3.up*.42f,new Color(.63f,.78f,1),3.4f,70);
            var plinth=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            plinth.SetColor("_BaseColor",new Color(.009f,.013f,.025f));plinth.SetFloat("_Metallic",.095f);
            plinth.SetFloat("_Smoothness",.19f);
            GameObject Box(Vector3 center,Vector3 size,Material finish)
            {
                var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.transform.position=center;obj.transform.localScale=size;
                var surface=obj.GetComponent<Renderer>();surface.sharedMaterial=finish;
                return obj;
            }
            var floor=Box(new Vector3(0,-.061f,0),new Vector3(80,.12f,80),plinth);
            void Shot(string id, Vector3 at,Vector3 look,float fov,int width=1280,int height=820)
            {
                camera.transform.SetPositionAndRotation(at,Quaternion.LookRotation(look-at,Vector3.up));camera.fieldOfView=fov;
                camera.aspect=(float)width/height;
                var rt=RenderTexture.GetTemporary(width*2,height*2,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
                var reduced=RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
                rt.filterMode=FilterMode.Bilinear;
                var prev=RenderTexture.active;
                var linear=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);
                var rgb=new Texture2D(width,height,TextureFormat.RGB24,false);
                try
                {
                    camera.targetTexture=rt;
                    for(int k=0;k<3;++k)camera.Render();
                    Graphics.Blit(rt,reduced);RenderTexture.active=reduced;linear.ReadPixels(new Rect(0,0,width,height),0,0);
                    var v=linear.GetPixels();float high=0,low=100;
                    for(int k=0;k<v.Length;k++)
                    {
                        if(!float.IsFinite(v[k].grayscale))throw new Exception("Bad framebuffer");
                        low=Mathf.Min(low,v[k].grayscale);high=Mathf.Max(high,v[k].grayscale);
                        v[k]=v[k].gamma;
                    }
                    Check(high-low>.08f,id+" rendered with visible contrast");
                    rgb.SetPixels(v);rgb.Apply();File.WriteAllBytes(Path.Combine(dir,id+".png"),rgb.EncodeToPNG());
                }
                finally
                {
                    camera.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);RenderTexture.ReleaseTemporary(reduced);
                    Object.DestroyImmediate(linear);Object.DestroyImmediate(rgb);
                }
            }
            for (int i=4;i<HoFixtureLibrary.ModelCount;i++)
            {
                var model=(HoFixtureModel)i;
                var r=stock.Create(space,model.ToString(),model,Vector3.zero,false,HoFixtureOutput.Lens);
                try { ProbeCells(r,camera); }
                finally { Object.DestroyImmediate(r.gameObject); }
            }
            foreach (HoFixtureModel model in Enum.GetValues(typeof(HoFixtureModel)))
            {
                var r=stock.Create(space,model+" Compact",model,Vector3.zero,false,HoFixtureOutput.Lens,true);
                try { ProbeCells(r,camera); }
                finally { Object.DestroyImmediate(r.gameObject); }
            }
            var fixtures=new List<HoFixture>();
            for(int i=0;i<4;i++)
            {
                var model=(HoFixtureModel)i;
                var r=stock.Create(space,model.ToString(),model,Vector3.zero,false,HoFixtureOutput.Lens);
                ProbeCells(r,camera);
                foreach(var mesh in r.GetComponentsInChildren<MeshRenderer>())mesh.shadowCastingMode=ShadowCastingMode.On;
                r.Aim(i==0?8:-3,i==2?12:18);
                var s=HoFixtureState.Default;s.lensPower=.28f;s.color=new Color(.32f,.64f,1);
                r.Apply(s,new HoLiveTime(0));
                float height=new[]{.345f,.312f,.26f,.172f}[i];
                var target=Vector3.up*height;
                Shot(model+"-front",new Vector3(.73f,.79f,1.37f),target,new[]{31,30,26,29}[i],960,800);
                Shot(model+"-rear",new Vector3(-.805f,.82f,-1.345f),target,new[]{31,30,26,29}[i],960,800);
                r.gameObject.SetActive(false);fixtures.Add(r);
            }
            var shelf=Box(new Vector3(.29f,.0775f,0),new Vector3(2.08f,.155f,.60f),plinth);
            var rail=Box(new Vector3(.29f,.128f,.301f),new Vector3(2.074f,.005f,.007f),stock.finishes[2]);
            for(int i=0;i<4;i++)
            {
                var r=fixtures[i];r.gameObject.SetActive(true);
                r.transform.localPosition=new Vector3(new[]{.96f,.3f,-.36f,.36f}[i],i==3?0:.155f,i==3?.66f:0);
                r.transform.localRotation=Quaternion.Euler(0,new[]{-15,3,14,0}[i],0);
                var s=r.LastState;s.lensPower=new[]{1.52f,2.1f,1.46f,1.91f}[i];
                s.color=i==2?new Color(1,.63f,.28f):new Color(.18f,.67f,1);r.Apply(s,new HoLiveTime(0));
            }
            Shot("family",new Vector3(1.12f,1.31f,3.8f),new Vector3(.31f,.39f,.25f),20,1920,1080);
            foreach(var item in fixtures)
            {
                var cells=item.model switch{
                    HoFixtureModel.Wash=>new HoLensCells(-1,0x7E,new Color(1,.5f,.075f)),
                    HoFixtureModel.Strip=>new HoLensCells(0x777,0x222,new Color(1,.55f,.07f)),
                    HoFixtureModel.Blinder=>new HoLensCells(-1,9,new Color(.12f,.65f,1)),
                    _=>default
                };
                item.PaintLens(item.LastState.color,item.LastState.lensPower,new HoLiveTime(1),cells);
            }
            Shot("cells",new Vector3(1.12f,1.31f,3.8f),new Vector3(.31f,.39f,.25f),20,1920,1080);
            foreach(var item in fixtures)item.gameObject.SetActive(false);
            floor.SetActive(false);shelf.SetActive(false);rail.SetActive(false);
            var works=new HoStructureBuilder(false);
            var span=works.Span(new Vector3(-2.5f,1,0),new Vector3(2.5f,1,0));
            for(int i=0;i<4;i++)
            {
                float t=.235f+i*.19f;
                var r=stock.Create(space,"FX"+i,(HoFixtureModel)i,span.ClampRoot(t),true,HoFixtureOutput.Lens);
                r.transform.localRotation=span.ClampRotation(t);
                r.AimAt(new Vector3(0,-1,3));
                var s=HoFixtureState.Default;s.lensPower=1.6f;
                s.color=i%2==0 ? new Color(1,.52f,.16f) : new Color(.16f,.52f,1);
                r.Apply(s,new HoLiveTime(0));
            }
            works.LineArray(span.Center(.066f)-Vector3.up*.22f,Quaternion.Euler(0,16,0),6,.64f);
            foreach(float t in new[]{.08f,.54f,.92f})
            foreach(int side in new[]{-1,1})
                works.Hanger(span.Center(t)+Vector3.up*1.1f,span.Chord(t,side,1));
            var structure=works.Build("Demo span");
            var truss=new GameObject("Overhead");
            truss.AddComponent<MeshFilter>().sharedMesh=structure.Mesh;
            truss.AddComponent<MeshRenderer>().sharedMaterials=structure.Slots.Select(s=>stock.finishes[(int)s]).ToArray();
            Check(structure.Mesh.subMeshCount==structure.Slots.Length,"Structure finish bindings");
            Shot("Hanging",new Vector3(1.73f,-1.5f,7.28f),new Vector3(.16f,.49f,0),24,1920,1080);
            Object.DestroyImmediate(structure.Mesh);Object.DestroyImmediate(plinth);
            Debug.Log("[HoLive] fixture validation OK "+checks.Count);
        }
        finally { File.WriteAllLines(Path.Combine(dir,"fixtures.tsv"),checks); }
    }
}
