using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using HoUrpExtension.CameraOutput;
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
using static CameraBoundaryProbe;

// Exercise public camera cuts and volume switches. Inspect history without adding runtime counters.
public static class TemporalBoundaryProbe
{
    static object Read(object source, string name)
    {
        if (source == null)
            return null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var t = source.GetType();
        return t.GetField(name, flags)?.GetValue(source) ?? t.GetProperty(name, flags)?.GetValue(source);
    }

    static object History(object feature, Camera camera)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        return feature.GetType().GetMethod("ContextForCamera", flags).Invoke(feature, new object[] { camera });
    }

    public static void Run()
    {
        Open();
        try
        {
            RunTemporal();
        }
        finally
        {
            Close();
        }
    }

    static void RunTemporal()
    {
        bool dxr = SystemInfo.supportsRayTracing && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D12;
        var f = Features().ToArray();
        var gtao = f.OfType<HoGTAORendererFeature>().Single();
        var rtdi = f.OfType<HoRTDIRendererFeature>().Single();
        var rtgi = f.OfType<HoRTGIRendererFeature>().Single();
        var shadow = f.OfType<HoRTShadowRendererFeature>().Single();
        var profile = Profile();
        var ip = profile.Add<HoPostVolume>();
        ip.Enable.Override(false);
        var ao = profile.Add<HoGTAOVolume>();
        ao.enable.Override(true);
        ao.temporalFrameCount.Override(8);
        ao.publishAOTextureOnly.Override(false);
        var gd = profile.Add<HoGeometryDataVolume>();
        gd.enable.Override(true);
        var surf = profile.Add<HoSurfaceBufferVolume>();
        surf.enable.Override(true);
        surf.alwaysProduce.Override(true);
        surf.materialSurface.Override(true);
        profile.Add<HoRTVolume>().enable.Override(dxr);
        var di = profile.Add<HoRTDIVolume>();
        di.enable.Override(dxr);
        di.temporal.Override(true);
        di.denoise.Override(dxr);
        var indirect = profile.Add<HoRTGIVolume>();
        indirect.enable.Override(dxr);
        indirect.denoise.Override(dxr);
        var rtShadow = profile.Add<HoRTShadowVolume>();
        rtShadow.enable.Override(dxr);
        rtShadow.reconstruction.Override(HoRTShadowReconstruction.SigmaPreview);
        rtShadow.angularDiameter.Override(.8f);
        var ss = profile.Add<HoShadowsVolume>();
        ss.enable.Override(true);
        ss.regularShadows.Override(true);
        ss.rayTracedShadows.Override(dxr);
        ss.managedRayTracedShadows.Override(false);
        var sun = LightAt("Main", LightType.Directional, new Vector3(0, 5, 0), new Vector3(55, 35, 0));
        RenderSettings.sun = sun;
        sun.intensity = 1.8f;
        var spot = LightAt("Extra", LightType.Spot, new Vector3(0, 1, -3), new Vector3(12, 12, 0));
        spot.intensity = 3;
        var blue = LightAt("Blue", LightType.Point, new Vector3(-1, 1, -2), Vector3.zero);
        blue.color = Color.blue;
        blue.intensity = 2.5f;
        sun.cullingMask = spot.cullingMask = blue.cullingMask = -1;
        var receivers = new System.Collections.Generic.List<UnityEngine.Object>();
        void Item(PrimitiveType type, Vector3 pos, Vector3 size, Color color)
        {
            var o = Keep(GameObject.CreatePrimitive(type));
            o.transform.position = pos;
            o.transform.localScale = size;
            var material = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            material.SetColor("_BaseColor", color);
            o.GetComponent<Renderer>().sharedMaterial = material;
            receivers.Add(o.GetComponent<Renderer>());
        }

        Item(PrimitiveType.Cube, new Vector3(0, -1.1f, 0), new Vector3(12, .2f, 9), Color.gray);
        Item(PrimitiveType.Cube, new Vector3(0, 1.4f, 2), new Vector3(12, 5, .25f), Color.white);
        Item(PrimitiveType.Cube, new Vector3(-.82f, -.12f, 0), new Vector3(1.45f, 1.76f, 1), Color.red);
        Item(PrimitiveType.Sphere, new Vector3(.72f, 0, 0), new Vector3(2, 2, 2), Color.white);
        var group = Node("RT receivers").AddComponent<HoObjectBufferGroup>();
        group.useExplicitSurfaceScope = true;
        group.surfaceScope = receivers.ToArray();
        group.selections.Add(new HoObjectBufferSelectionEntry { name = "all", localId = "all", renderers = group.surfaceScope });
        group.Apply();
        var receiver = group.gameObject.AddComponent<HoRTShadowReceiver>();
        receiver.objectGroup = group;
        receiver.receiverSelectionIds.Add("all");
        var A = Cam("A", Target(256, 144));
        var B = Cam("B", Target(256, 144));
        foreach (var c in new[]
        {
            A,
            B
        }

        )
        {
            c.orthographic = false;
            c.fieldOfView = 39;
            c.transform.position = new Vector3(c == A ? 0 : .25f, .5f, -6);
            c.transform.LookAt(Vector3.zero);
        }

        var a = Sub(A, 256, 144);
        var b = Sub(B, 256, 144);
        string log = Path.Combine(Folder, "history.tsv");
        File.WriteAllText(log, "step\tcam\tcut\tGTAOUse\tGTAOCut\tDICut\tGICut\tDITemporal\tGITemporal\tDIReset\tGIReset\tSigmaReset\tSigmaFrame\tDIRender\tGIRender\tFrame\tSigmaCut\n");
        void Draw(Camera c, string name, bool? expect, bool inspect = false)
        {
            var stream = c == A ? a : b;
            var n = stream.Count;
            c.Render();
            uint cut = HoCameraHistory.Version(c);
            float useAO = Shader.GetGlobalFloat("_HoGTAOHistoryValid");
            var aoContext = ((IDictionary)Read(gtao, "cameraHistories"))[c];
            var diContext = History(rtdi, c);
            var indirectContext = History(rtgi, c);
            var aoVersion = Read(aoContext, "cutVersion");
            var diVersion = Read(diContext, "cutVersion");
            var indirectVersion = Read(indirectContext, "cutVersion");
            var diTemporal = Read(diContext, "lastTemporal");
            var giTemporal = Read(indirectContext, "lastTemporal");
            var diReset = Read(diContext, "lastNrdReset");
            var giReset = Read(Read(indirectContext, "nrd"), "lastReset");
            var sigma = shadow.LightOutputs.FirstOrDefault(x => x.Light == sun);
            var row = $"{name}\t{c.name}\t{cut}\t{useAO}\t{aoVersion}\t{diVersion}\t{indirectVersion}\t{diTemporal}\t{giTemporal}\t{diReset}\t{giReset}\t{(sigma.Light ? sigma.HistoryReset.ToString() : "-")}\t{sigma.HistoryFrame}\t{Read(diContext, "frame")}\t{Read(indirectContext, "frame")}\t{Time.frameCount}";
            var scheduled = (IEnumerable)Read(Read(shadow, "producer"), "scheduled");
            var sunOutput = scheduled.Cast<object>().SingleOrDefault(output => ReferenceEquals(Read(output, "light"), sun));
            var sigmaVersion = Read(Read(sunOutput, "sigma"), "cutVersion");
            row += "\t" + sigmaVersion;
            File.AppendAllText(log, row + "\n");
            if (inspect)
            {
                var snap = new Snapshot(stream.Image, name + "-program");
                Info($"{name}: {snap}");
                Info($"  DI={rtdi.Status}  GI={rtgi.Status}  Shadow={shadow.Status} {sigma.Width}x{sigma.Height} {sigma.Reconstruction}");
                Info($"  denoise DI={Read(diContext, "nrdStatus")} GI={Read(indirectContext, "nrdStatus")} sigma={sigma.Reconstruction}");
            }

            Check($"{name} output", stream.Ready && stream.Count == n + 1, row);
            if (!expect.HasValue)
                return;
            bool reuse = expect.Value;
            Check($"{name} GTAO", Equals(aoVersion, cut) && (useAO > .5f) == reuse && Equals(Read(aoContext, "Valid"), true), row);
            if (!dxr)
                return;
            Check($"{name} DI", Equals(diVersion, cut) && Equals(diTemporal, reuse), row);
            Check($"{name} GI", Equals(indirectVersion, cut) && Equals(giTemporal, reuse), row);
            Check($"{name} DI NRD", Read(diContext, "nrd") != null && Equals(diReset, !reuse), row);
            Check($"{name} GI NRD", Equals(giReset, !reuse), row);
            Check($"{name} SIGMA", sigma.Light && sigma.HistoryReset != reuse && (sigma.HistoryFrame > 0) == reuse, row);
        }

        Draw(A, "warm-A1", null, true);
        Draw(A, "warm-A2", null);
        Draw(B, "warm-B1", null);
        Draw(B, "warm-B2", null);
        A.targetTexture = Target(192, 160);
        Draw(A, "resize-no-cut-A", false);
        Draw(A, "resize-no-cut-recover-A", true);
        A.targetTexture = Target(256, 144);
        Draw(A, "restore-no-cut-A", false);
        Draw(A, "before-A", true, true);
        Draw(B, "before-B", true);
        HoCameraHistory.Cut(A);
        Draw(A, "cut-A", false, true);
        Draw(B, "unchanged-B", true);
        Draw(A, "recover-A", true);
        HoCameraHistory.Cut(B);
        HoCameraHistory.Cut(B, true);
        Check("queued cuts", b.Count == 0 && a.Ready && HoCameraHistory.Version(B) == 2 && HoCameraHistory.Version(A) == 1);
        Draw(B, "cut-B-2", false);
        Draw(A, "unchanged-A", true);
        Draw(B, "recover-B", true);
        A.targetTexture = Target(192, 160);
        Draw(A, "resize-A", false);
        Draw(A, "resize-recover-A", true);
        Draw(A, "resize-third-A", true);
        ao.enable.Override(false);
        di.enable.Override(false);
        indirect.enable.Override(false);
        rtShadow.enable.Override(false);
        Draw(A, "disable-A", null);
        HoCameraHistory.Cut(A);
        ao.enable.Override(true);
        di.enable.Override(dxr);
        indirect.enable.Override(dxr);
        rtShadow.enable.Override(dxr);
        Draw(A, "restart-cut-A", false, true);
        Draw(A, "restart-recover-A", true);
        Draw(A, "restart-third-A", true);
        B = Cam("C", Target(256, 144));
        B.orthographic = false;
        B.fieldOfView = 39;
        B.transform.position = A.transform.position;
        B.transform.rotation = A.transform.rotation;
        b = Sub(B, 256, 144);
        HoCameraHistory.Cut(B);
        Draw(B, "cut-before-first", false);
        Draw(B, "cut-before-second", true);
        Draw(B, "cut-before-third", true);
    }
}
