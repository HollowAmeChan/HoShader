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
using HoLive.Control;
using HoLive.Audience;
using HoUrpExtension.CameraOutput;
using HoShader.EffectURP;
using Object=UnityEngine.Object;

public static class HoLiveControlChecks
{
    static readonly List<string> log=new();
    static string dir;
    static void Require(bool condition, string what)
    {
        if(!condition)throw new InvalidOperationException(what);
        log.Add("PASS\t"+what);
        File.WriteAllLines(Path.Combine(dir,"controls.tsv"),log);
    }
    public static void Run()
    {
        if(!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("GPU batch editor only");
        string[] args=Environment.GetCommandLineArgs();
        int a=Array.IndexOf(args,"-fixtureOut");
        dir=a<0?"Review/ControlChecks":args[a+1];
        Directory.CreateDirectory(dir);
        ShaderUtil.allowAsyncCompilation=false;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var lib=HoStockBuilder.Load();
        Require(lib.audience && lib.audience.shader.isSupported && !ShaderUtil.ShaderHasError(lib.audience.shader),"Audience material and shader");
        var root=new GameObject("HoLive test stage").transform;
        var mixer=root.gameObject.AddComponent<HoLiveRig>();
        var follow=new GameObject("Follow target").transform;
        follow.position=new Vector3(1,0,3.5f);
        var f=new[]{lib.Create(root,"A",HoFixtureModel.Spot,new Vector3(-1,3,0),true),
            lib.Create(root,"B",HoFixtureModel.Wash,new Vector3(1,3,0),true)};
        var l=HoAudienceLayout.Default;l.rows=9;l.columns=24;l.radius=16;l.step=.27f;l.occupancy=.97f;
        var crowd=HoAudienceSection.Create(root,"lower bowl",new Vector3(0,-1,-2.85f),Quaternion.identity,l,lib.audience);
        l.distant=true;l.seed=984;l.rows=6;l.columns=32;l.step=.36f;l.spacing=.67f;l.radius=25;
        var high=HoAudienceSection.Create(root,"upper bowl",new Vector3(0,2,-11.5f),Quaternion.identity,l,lib.audience);
        mixer.groups=new[]{new HoGroup{id="front",fixtures=f,follow=follow},new HoGroup{id="floor",audience=new[]{crowd,high}}};
        CheckAppearance(crowd,high);
        mixer.library=lib;
        var info=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(HoStockBuilder.LibraryPath);
        var json=File.ReadAllText(Path.Combine(info.resolvedPath,"Samples~/Automation/Performance.json"));
        var highMask=HoCueSheet.Parse(json.Replace("\"cellMask\": -1","\"cellMask\": 16777217")
            .Replace("\"cellAlt\": 7","\"cellAlt\": 16777216"));
        Require(highMask.channels.SelectMany(c=>c.keys).Any(k=>k.cellMask==16777217 && k.cellAlt==16777216),
            "JSON keeps first and last cell in 25-bit masks");
        var wrap=new HoLensCells(16777217,16777216,Color.red).Shift(25,1);
        Require(wrap.onMask==3 && wrap.alternateMask==1 && wrap.Shift(25,-1).onMask==16777217,
            "Cell 24 wraps through cell zero");
        mixer.Load(json);
        Require(mixer.Sheet.channels.Length==2 && mixer.Sheet.channels[0].keys[0].inner>.1f,"Valid JSON and omitted field defaults");
        var sheet=mixer.Sheet;
        void Bad(string input)
        {
            bool rejected=false;
            try{mixer.Load(input);}catch(FormatException){rejected=true;}catch(InvalidOperationException){rejected=true;}catch(ArgumentException){rejected=true;}
            Require(rejected && ReferenceEquals(mixer.Sheet,sheet),"Invalid plan rejected without partial binding");
        }
        Bad(json.Replace("\"front\"","\"not-bound\""));
        Bad(json.Replace("\"frame\": 90","\"frame\": 0"));
        Bad(json.Replace("\"gobo\": 2","\"gobo\": 30"));
        Bad(json.Replace("\"bpm\": 120","\"bpm\": 0"));
        Bad(json.Replace("\"aim\": \"Fan\"","\"aim\": \"spurious\""));
        Bad(json.Replace("\"cellAlt\": 7","\"cellAlt\": 33554432"));
        Bad(json.Replace("\"cellMask\": -1","\"cellMask\": -2"));
        Bad(json.Replace("\"cellMix\": 0.8","\"cellMix\": 1.1"));
        Bad(json.Replace("\"cellColor\": \"#FFAB45\"","\"cellColor\": \"bad\""));
        Bad(" ");
        Bad("{");
        var originalGroups=mixer.groups;
        mixer.groups=null;Bad(json);
        mixer.groups=Array.Empty<HoGroup>();Bad(json);
        mixer.groups=originalGroups;
        CheckAddresses(mixer,root,follow,f,crowd,high,sheet);
        CheckInterruptions(mixer,f,crowd,lib);
        CheckAudienceHistory(crowd);
        mixer.SetFrame(112);
        var pattern=f[1].LastState.cells;
        Require(pattern.onMask==0x7ffff&&pattern.alternateMask==(7<<5)&&Mathf.Approximately(pattern.mix,.8f),
            "JSON rotates a 19-cell Wash backwards by 14 positions");
        mixer.SetFrame(12);
        var map=new MaterialPropertyBlock();
        f[1].lens.GetPropertyBlock(map);
        Require(map.GetVector("_CellMap")==Vector4.zero,"A plain key clears the per-cell pattern on seek");
        mixer.SetFrame(112);
        Require(f[1].LastState.cells.alternateMask==pattern.alternateMask,"Cell playback is independent of sample order");
        Require(crowd.People>180 && high.People>140 && crowd.Sticks>crowd.People && high.Sticks>high.People,
            $"Seats {crowd.People+high.People} / rods {crowd.Sticks+high.Sticks}");
        var mesh=crowd.GeneratedMesh;var copy=mesh.vertices;
        var intervals=new[]{0,1,15,30,90,92,96,102,120,210,232,900};
        foreach(int k in intervals)
        {
            mixer.SetFrame(k);
            var before=f[0].LastState;
            var q=f[0].lamp.transform.rotation;
            mixer.SetFrame(k+35);mixer.SetFrame(k);
            Require(Quaternion.Dot(q,f[0].lamp.transform.rotation)>.999999f &&
                before.color==f[0].LastState.color && before.lensPower==f[0].LastState.lensPower &&
                before.roll==f[0].LastState.roll && f[0].lamp.cookie==before.cookie,
                "Seek reproduces lamp state at frame "+k);
        }
        Require(crowd.GeneratedMesh==mesh && copy.SequenceEqual(mesh.vertices),"Sampling did not rebuild or edit crowd geometry");
        follow.position=new Vector3(-2,1,8);
        mixer.SetFrame(233);
        Require(Vector3.Dot(f[1].emitter.forward,(follow.position+Vector3.up*.5f-f[1].emitter.position).normalized)>.99999f,
            "Follow mode respects moved target");
        var keys=sheet.channels[0].keys;
        sheet.channels[0].keys=keys.Append(new HoKey {frame=300, fade=10, aim="Fixed", center=Vector3.up}).ToArray();
        mixer.Bind(sheet);
        Object.DestroyImmediate(follow.gameObject);
        mixer.SetFrame(301);
        Require(!f[0].lamp.enabled,"A missing target safely blacks out a transitioning fixture");
        mixer.SetFrame(310);
        Require(f[0].lamp.enabled,"Completed fades stop evaluating destroyed targets");
        crowd.Rebuild();
        Require(crowd.GeneratedMesh!=mesh && copy.SequenceEqual(crowd.GeneratedMesh.vertices),"Repeatable seeded audience mesh");
        foreach(var lamp in f)lamp.gameObject.SetActive(false);
        var cam=new GameObject("Audience viewing camera").AddComponent<Camera>();
        cam.enabled=false;cam.nearClipPlane=.08f;cam.farClipPlane=55;cam.fieldOfView=41;cam.aspect=16f/9;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.002f,.003f,.008f);
        cam.allowHDR=true;cam.allowMSAA=false;
        cam.transform.position=new Vector3(3.1f,3.05f,4.3f);cam.transform.LookAt(new Vector3(0,1.6f,-6));
        cam.GetUniversalAdditionalCameraData().renderPostProcessing=false;
        var rt=RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
        cam.targetTexture=rt;
        var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGBAFloat,false,true);
        var rgb=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        var prior=RenderTexture.active;
        Color32[] Draw(int k,string label)
        {
            mixer.SetFrame(k);
            cam.Render();cam.Render();
            RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);tex.Apply();
            var data=tex.GetPixels();
            for(int i=0;i<data.Length;i++)data[i]=data[i].gamma;
            rgb.SetPixels(data);rgb.Apply();
            File.WriteAllBytes(Path.Combine(dir,label+".png"),rgb.EncodeToPNG());
            return rgb.GetPixels32();
        }
        try
        {
            var first=Draw(20,"Sway");var second=Draw(112,"Wave");var third=Draw(224,"Jump");var again=Draw(20,"Replay");
            Require(first.Count(x=>x.b>120)>350 && third.Count(x=>x.r>120)>350,"Sticks render and change palette");
            Require(first.Zip(second,(x,y)=>Math.Abs((int)x.b-y.b)).Sum()>80000,"Spatial audience motion and wave");
            double mae=first.Zip(again,(x,y)=>Math.Abs((int)x.b-y.b)).Average();
            Require(mae<.05,"Seek returns to the same image MAE "+mae.ToString("F6"));
            CheckProgramFeed(cam);
            var old=crowd.GeneratedMesh;
            crowd.enabled=false;Require(!old && !crowd.GeneratedMesh,"Runtime mesh released when section disabled");
        }
        finally
        {
            cam.targetTexture=null;RenderTexture.active=prior;RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(tex);Object.DestroyImmediate(rgb);Object.DestroyImmediate(root.gameObject);
        }
        Debug.Log("[HoLive] control checks OK "+log.Count);
    }

    static void CheckProgramFeed(Camera cam)
    {
        var original=HoStageScreen.ProgramFeedFactory;
        int streams=HoCameraOutput.StreamCount;
        try
        {
            HoStageScreen.ProgramFeedFactory=null;
            HoLiveProgramFeed.Install();
            using var feed=HoStageScreen.ProgramFeedFactory(cam,320,180);
            using var lease=HoCameraOutput.Acquire(cam,320,180);
            Require(feed!=null && feed.Source==cam && !feed.Unavailable && lease!=null &&
                feed.Image==lease.Image && lease.Consumers==2,"Stage screen shares the HoURP program output");
            cam.Render();
            Require(feed.Count>0 && feed.Count==lease.Count,"Program camera publishes a frame");
            var version=HoCameraHistory.Version(cam);
            HoCameraHistory.Cut(cam);
            Require(HoCameraHistory.Version(cam)==version+1 && feed.Count>0,"One cut keeps the last frame");
            HoCameraHistory.Cut(cam,clearOutput:true);
            Require(feed.Count==0 && !lease.Ready,"Hard cut clears the shared feed");
        }
        finally { HoStageScreen.ProgramFeedFactory=original; }
        Require(HoCameraOutput.StreamCount==streams,"Last consumer releases the program output");
    }

    static void CheckAddresses(HoLiveRig mixer,Transform root,Transform follow,HoFixture[] lamps,
        HoAudienceSection low,HoAudienceSection high,HoCueSheet manual)
    {
        const string bank = "{\"version\":1,\"fps\":30,\"bpm\":120,\"channels\":["+
            "{\"group\":\"pick\",\"fixtures\":[\"B\",\"A\"],\"keys\":[{\"frame\":0,\"primary\":\"#FF0000\",\"secondary\":\"#0000FF\"}]},"+
            "{\"group\":\"wave\",\"audience\":[\"lower bowl\"],\"keys\":[{\"frame\":0,\"call\":\"Wave\"}]}]}";
        var original=mixer.groups;
        lamps[1].gameObject.SetActive(false);
        lamps[1].transform.SetAsFirstSibling();
        var inventory=HoLiveInventory.Capture(root);
        Require(inventory.fixtures.Length==2 && inventory.fixtures[0].address=="A" &&
            inventory.fixtures[1].cells==19 && inventory.fixtures[0].output=="Volume" &&
            !inventory.fixtures[1].active && inventory.fixtures[0].position==lamps[0].transform.localPosition,
            "Inventory includes inactive devices in stable address order and stage space");
        Require(inventory.audience.Length==2 && inventory.audience[0].sticks==low.Sticks &&
            inventory.audience[1].people==high.People && inventory.audience[1].distant,
            "Inventory reports actual people, light sticks and section detail");
        var inventoryJson=JsonUtility.ToJson(inventory);
        lamps[0].transform.SetAsFirstSibling();
        Require(JsonUtility.ToJson(HoLiveInventory.Capture(root))==inventoryJson,"Inventory ignores sibling order");
        mixer.LoadByAddress(bank,root);
        var current=mixer.Sheet;
        Require(mixer.Controls(lamps[1])&&mixer.Controls(lamps[0])&&mixer.Controls(low)&&!mixer.Controls(high),
            "Only explicitly addressed targets, including inactive fixtures, are reserved");
        lamps[1].gameObject.SetActive(true);
        mixer.SetFrame(0);
        Require(lamps[1].LastState.color.r>.999f && lamps[0].LastState.color.b>.999f,
            "Channel order, independent of hierarchy order, determines color");
        void Reject(Action action,string reason)
        {
            bool failed=false;
            try{action();}catch(InvalidOperationException){failed=true;}catch(ArgumentException){failed=true;}
            Require(failed && ReferenceEquals(current,mixer.Sheet) && ReferenceEquals(original,mixer.groups)
                && mixer.Controls(low) && !mixer.Controls(high),"Atomic address binding rejects "+reason);
        }
        Reject(()=>mixer.Load(bank),"addresses on the manual API");
        Reject(()=>mixer.LoadByAddress(bank,null),"missing root");
        Reject(()=>mixer.LoadByAddress(bank.Replace("\"B\"","\"b\""),root),"wrong case");
        Reject(()=>mixer.LoadByAddress(bank.Replace("\"B\"","\" \""),root),"blank address");
        Reject(()=>mixer.LoadByAddress(bank.Replace("lower bowl","unknown"),root),"unknown audience section");
        Reject(()=>mixer.LoadByAddress(bank.Replace("\"B\"","\"A\""),root),"repeated address");
        Reject(()=>mixer.LoadByAddress(bank.Replace("\"audience\":[\"lower bowl\"],",""),root),"partly addressed sheet");
        Reject(()=>mixer.LoadByAddress(bank.Replace("\"group\":\"wave\"","\"group\":\"wave\",\"fixtures\":[\"A\"]"),root),
            "one device in two channels");
        string tracking=bank.Replace("\"primary\"","\"aim\":\"Follow\",\"primary\"");
        Reject(()=>mixer.LoadByAddress(tracking,root),"missing follow transform");
        high.address=low.address;
        Reject(()=>HoLiveInventory.Capture(root),"ambiguous inventory export");
        Reject(()=>mixer.LoadByAddress(bank,root),"ambiguous section");
        high.address="upper bowl";
        mixer.LoadByAddress(tracking,root,follow);
        mixer.SetFrame(30);
        Require(Vector3.Dot(lamps[0].emitter.forward,(follow.position-lamps[0].emitter.position).normalized)>.99999f,
            "Addressed fixtures follow the supplied performer");
        mixer.Bind(manual);
        Require(mixer.Controls(high)&&ReferenceEquals(original,mixer.groups)&&!mixer.stageSpace,
            "Rebinding the authored groups restores all targets without changing scene references");
    }

    // A body is optional, seat timing and individual stick assignments are part of the score.
    static void CheckAppearance(HoAudienceSection near,HoAudienceSection far)
    {
        var skin=ScriptableObject.CreateInstance<HoAudienceAppearance>();
        var a=new Mesh { name="Custom audience test" };
        var b=new Mesh { name="Custom audience distant test" };
        try
        {
            a.vertices=new[]{Vector3.zero,Vector3.right,Vector3.up,Vector3.forward};
            a.triangles=new[]{0,1,2,0,2,3,0,3,1,1,3,2};
            a.RecalculateNormals();
            b.vertices=new[]{Vector3.zero,Vector3.right,Vector3.up};
            b.triangles=new[]{0,1,2};
            b.RecalculateNormals();
            skin.body=a;
            Require(skin.ResolveBody(true)==a,"Missing distant appearance uses the primary body");
            skin.distantBody=b;
            skin.scale=.145f;
            foreach(var area in new[]{near,far})
            {
                var original=area.GeneratedMesh.vertices;
                int people=area.People,rods=area.Sticks;
                var expected=RodKeys(area.GeneratedMesh);
                area.SetAppearance(skin);
                Mesh mesh=area.GeneratedMesh;
                var src=area.layout.distant?b:a;
                Require(area.People==people&&area.Sticks==rods&&expected.SequenceEqual(RodKeys(mesh)),
                    "Custom body keeps hand, seat, palette and per-stick variation");
                Require(mesh.subMeshCount==1&&mesh.uv.Count(x=>x.x<-.5f)==people*src.vertexCount&&
                    mesh.HasVertexAttribute(VertexAttribute.TexCoord3),"Custom body LOD and colour data share one batch");
                area.SetAppearance(skin);
                Require(mesh==area.GeneratedMesh,"Reapplying the same appearance keeps the mesh");
                area.SetAppearance(null);
                Require(!mesh&&original.SequenceEqual(area.GeneratedMesh.vertices),"Null appearance restores default seats");
            }
        }
        finally
        {
            near.SetAppearance(null);far.SetAppearance(null);
            Object.DestroyImmediate(skin);Object.DestroyImmediate(a);Object.DestroyImmediate(b);
        }

        static IEnumerable<(Vector4,float,Color32)> RodKeys(Mesh mesh)
        {
            var seat=new List<Vector4>();mesh.GetUVs(2,seat);
            var part=mesh.uv;var color=mesh.colors32;
            var keys=new List<(Vector4,float,Color32)>();
            for(int i=0;i<part.Length;i++)if(part[i].x>2.5f)keys.Add((seat[i],part[i].y,color[i]));
            return keys;
        }
    }

    // Run without -quit. Two real camera contexts share a frame, then the driver
    // stops submitting poses. A synchronous duplicate Apply cannot simulate this.
    public static void RunHold()
    {
        if(!Application.isBatchMode || SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null ||
            Environment.GetCommandLineArgs().Contains("-quit"))
            throw new InvalidOperationException("Use a GPU batch editor without -quit for RunHold.");
        string[] args=Environment.GetCommandLineArgs();
        int outIndex=Array.IndexOf(args,"-fixtureOut");
        dir=outIndex<0?"Review/AudienceHold":args[outIndex+1];
        Directory.CreateDirectory(dir);
        log.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var root=new GameObject("HoLive hold check");
        var lib=HoStockBuilder.Load();
        var layout=HoAudienceLayout.Default;
        layout.rows=1;layout.columns=4;layout.occupancy=1;
        var crowd=HoAudienceSection.Create(root.transform,"seats",Vector3.zero,Quaternion.identity,layout,lib.audience);
        var renderer=crowd.GetComponent<MeshRenderer>();
        var mesh=crowd.GeneratedMesh;
        var block=new MaterialPropertyBlock();
        var rt=RenderTexture.GetTemporary(256,144,24,RenderTextureFormat.ARGBHalf);
        Camera View(float x)
        {
            var cam=new GameObject("Hold camera").AddComponent<Camera>();
            cam.enabled=false;cam.targetTexture=rt;
            cam.transform.SetParent(root.transform,false);
            cam.transform.position=new Vector3(x,1.5f,5);
            cam.transform.LookAt(Vector3.up);
            cam.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            return cam;
        }
        var left=View(-1);
        var right=View(1);
        var sway=HoAudienceState.Default;
        var jump=sway;
        jump.call=HoCall.Jump;jump.motion=1.36f;jump.sync=.88f;jump.phase=.17f;
        jump.horizontalWave=.84f;jump.rowWave=.32f;jump.secondaryFraction=.53f;
        var a=new HoLiveTime(1.25);
        var b=new HoLiveTime(a.Seconds+1.0/30);
        var c=new HoLiveTime(b.Seconds+1.0/30);
        Vector4 Pose(HoAudienceState s,HoLiveTime t) =>
            new Vector4((int)s.call,s.motion,s.sync,t.Phase(s.beatsPerCycle,s.phase));
        void Check(HoAudienceState current,HoLiveTime now,HoAudienceState prev,HoLiveTime then,string label)
        {
            renderer.GetPropertyBlock(block);
            var expected=Pose(prev,then);
            var shape=block.GetVector("_HoCall");
            var rhythm=block.GetVector("_HoRhythm");
            var waves=block.GetVector("_HoWaves");
            Require(block.GetVector("_HoPreviousPose")==expected &&
                new Vector4(shape.x,shape.y,rhythm.z,rhythm.x)==Pose(current,now) &&
                Mathf.Approximately(shape.w,expected.w) && Mathf.Approximately(shape.z,current.secondaryFraction) &&
                waves==new Vector4(current.horizontalWave,current.rowWave,prev.horizontalWave,prev.rowWave) &&
                Mathf.Approximately(rhythm.y,current.intensity) && mesh && mesh==crowd.GeneratedMesh,label);
        }
        int step=0,lastFrame=-1;
        double timeout=EditorApplication.timeSinceStartup+90;
        void Finish(Exception error)
        {
            EditorApplication.update-=Tick;
            left.targetTexture=right.targetTexture=null;
            Object.DestroyImmediate(root);
            RenderTexture.ReleaseTemporary(rt);
            if(error!=null)Debug.LogException(error);
            else Debug.Log("[HoLive] audience hold checks OK "+log.Count);
            EditorApplication.Exit(error==null?0:1);
        }
        void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>timeout)throw new TimeoutException("Waiting for an editor frame.");
                EditorApplication.QueuePlayerLoopUpdate();
                if(Time.frameCount==lastFrame)return;
                lastFrame=Time.frameCount;
                switch(step++)
                {
                    case 0:
                        crowd.ResetHistory();
                        crowd.Apply(sway,a);
                        left.Render();
                        Check(sway,a,sway,a,"First draw has no deformation velocity");
                        break;
                    case 1:
                        crowd.Apply(jump,b);
                        left.Render();
                        Check(jump,b,sway,a,"First view sees the complete previous pose");
                        crowd.Apply(jump,b);
                        right.Render();
                        Check(jump,b,sway,a,"Repeated evaluation and a second camera retain motion");
                        renderer.GetPropertyBlock(block);
                        block.SetFloat("_HoHoldProbe",.42f);
                        renderer.SetPropertyBlock(block);
                        break;
                    case 2:
                        // No Apply and no time advance on this frame.
                        right.Render();
                        Check(jump,b,jump,b,"First held draw settles the arms and seat waves");
                        left.Render();
                        Check(jump,b,jump,b,"Both cameras see a stationary pose on hold");
                        Require(Mathf.Approximately(block.GetFloat("_HoHoldProbe"),.42f),"Hold preserves unrelated renderer overrides");
                        break;
                    case 3:
                        left.Render();
                        Check(jump,b,jump,b,"A longer pause keeps the same clock and mesh");
                        crowd.Apply(sway,c);
                        right.Render();
                        Check(sway,c,jump,b,"Resume after a held render uses the last sampled pose");
                        crowd.ResetHistory();
                        crowd.Apply(sway,c);
                        left.Render();
                        Check(sway,c,sway,c,"An explicit cut still clears motion after resume");
                        Finish(null);
                        break;
                }
            }
            catch(Exception ex){Finish(ex);}
        }
        EditorApplication.update+=Tick;
        EditorApplication.QueuePlayerLoopUpdate();
    }

    static void CheckAudienceHistory(HoAudienceSection crowd)
    {
        var props=new MaterialPropertyBlock();
        var renderer=crowd.GetComponent<MeshRenderer>();
        bool Previous(HoAudienceState expected,HoLiveTime clock)
        {
            renderer.GetPropertyBlock(props);
            var pose=props.GetVector("_HoPreviousPose");
            var waves=props.GetVector("_HoWaves");
            float cycle=clock.Phase(expected.beatsPerCycle,expected.phase);
            return pose==new Vector4((int)expected.call,expected.motion,expected.sync,cycle)
                && Mathf.Approximately(waves.z,expected.horizontalWave)&&Mathf.Approximately(waves.w,expected.rowWave);
        }
        var sway=HoAudienceState.Default;
        var jump=sway;
        jump.call=HoCall.Jump;jump.motion=1.31f;jump.sync=.91f;
        jump.horizontalWave=.82f;jump.rowWave=.29f;
        var first=new HoLiveTime(1.25);
        crowd.Apply(sway,first);
        crowd.Apply(jump,new HoLiveTime(first.Seconds+1.0/30));
        Require(Previous(sway,first),"Sway to Jump preserves the previous gesture, phase and seat waves");
        var second=new HoLiveTime(first.Seconds+1.0/30);
        crowd.Apply(jump,second);
        Require(Previous(sway,first),"Repeat evaluation in one frame keeps the previous pose");
        crowd.ResetHistory();
        crowd.Apply(jump,second);
        Require(Previous(jump,second),"A camera cut clears the previous pose");
        var back=new HoLiveTime(.625);
        crowd.Apply(jump,back);
        Require(Previous(jump,back),"Reverse seek resets audience motion vectors to the current pose");
    }

    static void CheckInterruptions(HoLiveRig mixer,HoFixture[] lamps,HoAudienceSection section,HoFixtureLibrary library)
    {
        var block=new MaterialPropertyBlock();
        float Lens(HoFixture f)
        {
            f.lens.GetPropertyBlock(block);
            return block.GetFloat("_Intensity");
        }
        bool Dark(HoFixture f) => !f.lamp.enabled && !f.volume.enabled && Lens(f)==0;
        bool Lit(HoFixture f) => f.lamp.enabled && f.volume.enabled && Lens(f)>0;
        mixer.SetFrame(20);
        Require(lamps.All(Lit),"All outputs active before muting");
        var first=lamps[0];
        var state=first.LastState;
        first.enabled=false;
        mixer.SetFrame(21);
        Require(Dark(first)&&Lit(lamps[1]),"Disabled fixture silences only its own three outputs");
        first.Apply(state,new HoLiveTime(0));
        Require(Dark(first),"An external driver cannot relight a disabled fixture");
        first.enabled=true;
        mixer.SetFrame(20);
        Require(lamps.All(Lit),"Sampling resumes after enabling a fixture");

        var scratch=ScriptableObject.CreateInstance<HoFixtureLibrary>();
        var pattern=new Texture2D(2,2);
        try
        {
            scratch.gobos=new[]{library.gobos[0],pattern};
            mixer.library=scratch;
            mixer.SetFrame(20);
            Require(first.lamp.cookie==pattern,"A replacement library is sampled without rebinding");
            Object.DestroyImmediate(pattern);
            mixer.SetFrame(20);
            Require(lamps.All(Dark),"An unloaded Gobo cannot become an open beam");
            mixer.SetFrame(112);
            // Lens() reads the lamp block. Keep the audience probe independent.
            var audience=new MaterialPropertyBlock();
            section.GetComponent<MeshRenderer>().GetPropertyBlock(audience);
            Require(lamps.All(Dark)&&audience.GetVector("_HoCall").x==(int)HoCall.Wave,
                "A shortened library does not stop the next audience channel");
            mixer.library=null;
            mixer.SetFrame(112);
            Require(lamps.All(Dark),"Missing fixture library keeps the affected group muted");
            mixer.SetFrame(232);
            Require(lamps.All(Lit) && !first.lamp.cookie,"A key without a Gobo works without a library");
        }
        finally
        {
            mixer.library=library;
            if(pattern)Object.DestroyImmediate(pattern);
            Object.DestroyImmediate(scratch);
        }
        mixer.SetFrame(112);
        Require(lamps.All(Lit) && first.lamp.cookie==library.gobos[2],"Restored library recovers at the current cue");
    }
}
