using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoUrpExtension.GeometryData;
using HoUrpExtension.GTAO;
using HoUrpExtension.ObjectBuffer;
using HoUrpExtension.PostProcessing;
using HoUrpExtension.RT;
using HoUrpExtension.RTDI;
using HoUrpExtension.RTGI;
using HoUrpExtension.RTShadow;
using HoUrpExtension.Shadows;
using HoUrpExtension.SurfaceBuffer;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public sealed class HoPlayerProbe : MonoBehaviour
{
    public ScriptableRendererData features;
    public string[] names;
    public Material surface;
    private Camera view;
    private string folder;
    private int count;
    private int failed;

    private void Report(string text) => File.AppendAllText(Path.Combine(folder, "player.txt"), text + "\n");

    private void Check(string label, bool ok)
    {
        count++;
        if (!ok) failed++;
        Report((ok ? "PASS " : "FAIL ") + label);
    }

    private IEnumerator Start()
    {
        // Hold the simulated interval fixed. NRD can still see different real frame intervals.
        Time.captureDeltaTime = 1f / 30f;
        string[] args = Environment.GetCommandLineArgs();
        folder = args[Array.IndexOf(args, "-outDir") + 1];
        File.WriteAllText(Path.Combine(folder, "player.txt"), string.Empty);
        Report($"Unity {Application.unityVersion} {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName} DXR={SystemInfo.supportsRayTracing}");
        var steps = Exercise();
        while (true)
        {
            bool advance;
            try { advance = steps.MoveNext(); }
            catch (Exception ex)
            {
                Report("Exception " + ex);
                failed++;
                break;
            }
            if (!advance) break;
            yield return steps.Current;
        }
        Report($"[HoTest] checks={count} failed={failed}");
        Application.Quit(failed == 0 ? 0 : 1);
    }

    private IEnumerator Exercise()
    {
        Check("D3D12", SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12);
        Check("Hardware ray tracing", SystemInfo.supportsRayTracing);
        Check("15 features mounted", features.rendererFeatures.Count == 15 && features.rendererFeatures.All(f => f != null && f.isActive));
        foreach (string name in names)
        {
            var shader = Shader.Find(name);
            Check("Shader " + name, shader != null && shader.isSupported);
        }
        Check("Fixture " + surface.shader.name, surface.shader.isSupported);
        var sun = new GameObject("Main").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.intensity = .85f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray * .25f;
        sun.transform.rotation = Quaternion.Euler(55, 28, 0);
        RenderSettings.sun = sun;
        var point = new GameObject("Indirect light").AddComponent<Light>();
        point.type = LightType.Point;
        point.transform.position = new Vector3(-1.3f, 1, -2);
        point.range = 8;
        point.color = new Color(.25f, .5f, 1);
        point.intensity = 1.6f;
        var group = new GameObject("RT receivers").AddComponent<HoObjectBufferGroup>();
        group.useExplicitSurfaceScope = true;
        group.surfaceScope = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Cast<Object>().ToArray();
        group.selections.Add(new HoObjectBufferSelectionEntry { name = "all", localId = "all", renderers = group.surfaceScope });
        group.Apply();
        var receiver = group.gameObject.AddComponent<HoRTShadowReceiver>();
        receiver.objectGroup = group;
        receiver.receiverSelectionIds.Add("all");
        var volume = new GameObject("Effects").AddComponent<Volume>();
        volume.isGlobal = true;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile = profile;
        view = new GameObject("Proof").AddComponent<Camera>();
        view.enabled = false;
        view.allowMSAA = false;
        view.allowHDR = true;
        view.fieldOfView = 37;
        view.transform.position = new Vector3(.1f, .35f, -5.5f);
        view.transform.LookAt(Vector3.zero);
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(.36f,.56f,.85f,1);
        view.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        view.targetTexture = new RenderTexture(256, 144, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        view.targetTexture.Create();
        yield return null;
        var initial = Draw("off");
        var post = profile.Add<HoPostVolume>();
        post.Enable.Override(true);
        var levels = new HoPostLayer
        {
            effect = HoPostEffect.LevelAdjustment,
            parameters0 = new Vector4(0,1,1,0), parameters1 = new Vector4(.5f,0,0,0)
        };
        post.layers.Override(new List<HoPostLayer> { levels });
        yield return null;
        var changed = Draw("levels");
        Check("Levels changed midtones", Different(initial, changed));
        profile.Add<HoGeometryDataVolume>().enable.Override(true);
        var surfaces = profile.Add<HoSurfaceBufferVolume>();
        surfaces.enable.Override(true);
        surfaces.alwaysProduce.Override(true);
        surfaces.materialSurface.Override(true);
        profile.Add<HoObjectBufferVolume>().enable.Override(true);
        levels.useMask = true;
        yield return null;
        var region = Draw("region");
        // ReadPixels starts at the lower left. The floor covers the bottom edge.
        int w = view.targetTexture.width;
        int h = view.targetTexture.height;
        int sky = (h - 1) * w;
        int sphere = h / 2 * w + w / 2;
        int ground = 5 * w + w / 2;
        Check("Top edge is background and stays unfiltered", Enumerable.Range(sky, w)
            .All(i => !Different(initial, region, i) && Different(initial, changed, i)));
        Check("Sphere receives levels", Different(initial, region, sphere) && !Different(changed, region, sphere));
        Check("Ground receives levels", Different(initial, region, ground) && !Different(changed, region, ground));
        var ao = profile.Add<HoGTAOVolume>();
        ao.enable.Override(true);
        var shadows = profile.Add<HoShadowsVolume>();
        shadows.enable.Override(true);
        shadows.regularShadows.Override(true);
        shadows.managedRayTracedShadows.Override(false);
        shadows.rayTracedShadows.Override(true);
        post.Enable.Override(false);
        yield return null;
        var raster = Draw("raster");
        var world = profile.Add<HoRTVolume>();
        world.enable.Override(true);
        var direct = profile.Add<HoRTDIVolume>();
        direct.enable.Override(true);
        direct.denoise.Override(true);
        var indirect = profile.Add<HoRTGIVolume>();
        indirect.enable.Override(true);
        indirect.denoise.Override(true);
        var visibility = profile.Add<HoRTShadowVolume>();
        visibility.enable.Override(true);
        visibility.reconstruction.Override(HoRTShadowReconstruction.SigmaPreview);
        visibility.angularDiameter.Override(.8f);
        post.Enable.Override(true);
        post.layers.Override(new List<HoPostLayer>
        {
            new() { effect = HoPostEffect.RTDI },
            new() { effect = HoPostEffect.RTGI }
        });
        yield return null;
        var warm = Draw("warm");
        Check("RT layers affect the raster image", Different(raster, warm));
        // Test repeated sampling without advancing the simulation. A separate capture
        // exercises motion/history on the next frame, including NRD's real frame clock.
        var sampling = Draw("sampling");
        Check("Same-frame sampling advances", Different(warm, sampling));
        yield return null;
        var lighting = Draw("lighting");
        Check("Next-frame lighting is still composited", Different(raster, lighting));
        var di = features.rendererFeatures.OfType<HoRTDIRendererFeature>().Single();
        var gi = features.rendererFeatures.OfType<HoRTGIRendererFeature>().Single();
        var shadow = features.rendererFeatures.OfType<HoRTShadowRendererFeature>().Single();
        Report("Direct " + di.Status);
        Report("Indirect " + gi.Status);
        Report("Shadows " + shadow.Status);
        Check("Direct RELAX", di.Status.Contains("RELAX"));
        Check("Indirect RELAX", gi.Status.Contains("RELAX"));
        Check("Main light SIGMA", shadow.LightOutputs.Any(p => p.Light == sun && p.Reconstruction == HoRTShadowReconstruction.SigmaPreview));
        foreach (var component in profile.components) component.active = false;
        yield return null;
        var disabled = Draw("disabled");
        Check("Turning effects off restores the frame", !Different(initial, disabled));
        // Explicitly request camera and object vectors without GTAO/TAA, then
        // prove the shipping variant draws and a cut restores the unfiltered view.
        post.active = true;
        var motion = HoPostLayer.Create(HoPostEffect.MotionBlur);
        motion.parameters0.x = 180;
        post.layers.Override(new List<HoPostLayer> { motion });
        yield return null;
        Check("Motion starts without a prior image", !Different(disabled, Draw(null)));
        yield return null;
        view.transform.position += Vector3.right * .33f;
        var moved = Draw(null);
        HoUrpExtension.CameraOutput.HoCameraHistory.Cut(view);
        var cut = Draw(null);
        motion.parameters0.x = 0;
        var sharp = Draw(null);
        Check("Camera pan blurs without GTAO", Different(moved, sharp));
        Check("A cut matches zero shutter", !Different(cut, sharp));
        CheckStageCue(post);
        view.targetTexture.Release();
    }

    private void CheckStageCue(HoPostVolume post)
    {
        // Exercise deserialization, repeated filters and actual material uploads in a built Player.
        var lift = HoPostLayer.Create(HoPostEffect.LevelAdjustment);
        lift.parameters1.x = .5f;
        var other = lift.Duplicate();
        lift.bindingKey = "镜头";
        other.bindingKey = "背景";
        other.intensity = .3f;
        post.layers.Override(new List<HoPostLayer> { other, lift });
        lift.intensity = .75f;
        var manual = Draw(null);
        lift.intensity = .2f;
        var rest = Draw(null);
        var timeline = HoPostTimeline.Parse(@"{""version"":2,""fpsNum"":30,""fpsDen"":1,""tracks"":[
            {""id"":""base"",""bindingKey"":""镜头"",""effect"":""LevelAdjustment"",""field"":""intensity"",
             ""clips"":[{""id"":""a"",""start"":0,""end"":30,""op"":""multiply"",""value"":[2]}]},
            {""id"":""beat"",""bindingKey"":""镜头"",""effect"":""LevelAdjustment"",""field"":""intensity"",""priority"":1,
             ""clips"":[{""id"":""b"",""start"":0,""end"":30,""op"":""add"",""value"":[0.35]}]}]}");
        using var playback = timeline.Compile(post).Bind(view);
        playback.SetFrame(15);
        Check("Stage cue changes actual output and matches hand settings",
            Different(rest, manual) && !Different(manual, Draw(null)));
        playback.SetFrame(30);
        Check("Stage cue restores the profile without touching its peer",
            !Different(rest, Draw(null)) && lift.intensity == .2f && other.intensity == .3f);
    }

    private static bool Different(Color[] a, Color[] b, int only = -1)
    {
        if (only >= 0) return Vector4.Distance(a[only], b[only]) > .005f;
        for (int i = 0; i < a.Length; i++)
            if (Vector4.Distance(a[i], b[i]) > .005f) return true;
        return false;
    }

    private Color[] Draw(string name)
    {
        VolumeManager.instance.Update(view.transform, 1);
        view.Render();
        var target = view.targetTexture;
        var tmp = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
        var old = RenderTexture.active;
        RenderTexture.active = target;
        tmp.ReadPixels(new Rect(0,0,target.width,target.height), 0, 0);
        tmp.Apply();
        RenderTexture.active = old;
        var pixels = tmp.GetPixels();
        Destroy(tmp);
        Check((name ?? "Frame") + " finite", pixels.All(c => float.IsFinite(c.r) && float.IsFinite(c.g) && float.IsFinite(c.b) && float.IsFinite(c.a)));
        Check((name ?? "Frame") + " no pink error material", !pixels.Any(c => c.r > .95f && c.g < .01f && c.b > .95f));
        if (name == null) return pixels;
        var png = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, true);
        png.SetPixels(pixels.Select(c => c.gamma).ToArray());
        png.Apply();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), png.EncodeToPNG());
        // Keep the exact RGBA8 input for a bounded cross-frame comparison without an image library.
        if (name == "lighting") File.WriteAllBytes(Path.Combine(folder, "lighting.rgba32"), png.GetRawTextureData());
        Destroy(png);
        return pixels;
    }
}
