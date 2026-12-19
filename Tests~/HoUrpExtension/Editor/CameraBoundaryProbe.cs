using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoUrpExtension.CameraOutput;
using HoUrpExtension.Debugging;
using HoUrpExtension.PostProcessing;
using HoUrpExtension.Shadows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UObject = UnityEngine.Object;
using Lease = HoUrpExtension.CameraOutput.HoCameraOutput.Lease;

// Batch-only probe for a disposable host. No serialized scene, renderer or asset edits.
public static class CameraBoundaryProbe
{
    public static readonly List<UObject> own = new();
    public static readonly List<Lease> leases = new();
    static string dir;
    static int count, failed;
    static bool asyncWas;
    public static string Folder => dir;

    public static void Open()
    {
        if (!Application.isBatchMode || Application.isPlaying || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("Run in a disposable batch-mode Editor with a graphics device");
        dir = HoValidationRenderer.Output();
        count = failed = 0;
        File.WriteAllText(Path.Combine(dir, "checks.tsv"), "ok\tlabel\tdetail\n");
        File.WriteAllText(Path.Combine(dir, "run.txt"), "");
        asyncWas = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var asset = UniversalRenderPipeline.asset;
        Info($"Unity {Application.unityVersion} {SystemInfo.graphicsDeviceType} {SystemInfo.graphicsDeviceName} DXR={SystemInfo.supportsRayTracing} {asset.name} scale={asset.renderScale}");
        foreach (var f in Features())
            if (f)
                Info($"{f.GetType().Name}\tactive={f.isActive}");
    }

    public static IEnumerable<ScriptableRendererFeature> Features()
    {
        using var so = new SerializedObject(UniversalRenderPipeline.asset);
        var array = so.FindProperty("m_RendererDataList");
        var data = (ScriptableRendererData)array.GetArrayElementAtIndex(so.FindProperty("m_DefaultRendererIndex").intValue).objectReferenceValue;
        foreach (var feature in data.rendererFeatures)
            yield return feature;
    }

    public static void Close()
    {
        foreach (var lease in leases)
            lease?.Dispose();
        leases.Clear();
        for (int i = own.Count - 1; i >= 0; --i)
            if (own[i] is GameObject)
                UObject.DestroyImmediate(own[i]);
        for (int i = own.Count - 1; i >= 0; --i)
            if (own[i])
                UObject.DestroyImmediate(own[i]);
        own.Clear();
        HoCameraOutput.Collect();
        ShaderUtil.allowAsyncCompilation = asyncWas;
        string text = $"[CameraBoundary] checks={count} failed={failed} streams={HoCameraOutput.StreamCount} dir={dir}";
        Info(text);
        Debug.Log(text);
        if (failed > 0)
            throw new InvalidOperationException($"[CameraBoundary] {failed} check(s) failed. Inspect {dir}/checks.tsv");
    }

    public static void Info(string text) => File.AppendAllText(Path.Combine(dir, "run.txt"), text + "\n");
    public static void Check(string label, bool ok, string detail = "")
    {
        ++count;
        if (!ok)
            ++failed;
        File.AppendAllText(Path.Combine(dir, "checks.tsv"), $"{(ok ? 1 : 0)}\t{label}\t{detail.Replace("\n", " ").Replace("\r", " ")}\n");
    }

    public static T Keep<T>(T obj)
        where T : UObject
    {
        own.Add(obj);
        return obj;
    }

    public static GameObject Node(string name, int layer = 0) => Keep(new GameObject(name) { layer = layer });
    public static RenderTexture Target(int w, int h)
    {
        var target = Keep(new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = $"QA_{w}x{h}" });
        if (!target.Create())
            throw new InvalidOperationException("No target");
        return target;
    }

    public static Camera Cam(string name, RenderTexture target, int layer = 0)
    {
        var c = Node(name).AddComponent<Camera>();
        c.transform.position = new Vector3(0, 0, -6);
        c.nearClipPlane = .1f;
        c.farClipPlane = 40;
        c.allowHDR = true;
        c.allowMSAA = false;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = Color.black;
        c.targetTexture = target;
        c.enabled = !target;
        c.orthographic = true;
        c.orthographicSize = 2;
        c.cullingMask = 1 << layer;
        c.useOcclusionCulling = false;
        var d = c.GetUniversalAdditionalCameraData();
        d.renderPostProcessing = false;
        d.requiresDepthTexture = true;
        d.antialiasing = AntialiasingMode.None;
        if (!target)
            d.renderType = CameraRenderType.Overlay;
        return c;
    }

    public static VolumeProfile Profile()
    {
        var v = Node("Probe volume").AddComponent<Volume>();
        v.isGlobal = true;
        v.priority = 10000;
        var profile = Keep(ScriptableObject.CreateInstance<VolumeProfile>());
        v.sharedProfile = profile;
        return profile;
    }

    public static Lease Sub(Camera c, int w, int h, bool before = false)
    {
        var sub = HoCameraOutput.Acquire(c, w, h, before ? HoCameraColorStage.BeforePost : HoCameraColorStage.Program);
        if (sub != null)
            leases.Add(sub);
        return sub;
    }

    static GameObject Card(string name, int layer, Vector3 pos, Vector3 size, Color color)
    {
        var ob = Keep(GameObject.CreatePrimitive(PrimitiveType.Quad));
        ob.name = name;
        ob.layer = layer;
        ob.transform.position = pos;
        ob.transform.localScale = size;
        var m = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
        m.SetColor("_BaseColor", color);
        ob.GetComponent<Renderer>().sharedMaterial = m;
        return ob;
    }

    public sealed class Snapshot
    {
        public readonly Color[] pixels;
        public readonly int w, h;
        public readonly double r, g, b, chroma, ry, gy;
        public double Sum => r + g + b;

        public Snapshot(RenderTexture source, string save = null)
        {
            var old = RenderTexture.active;
            w = source.width;
            h = source.height;
            var tex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            try
            {
                RenderTexture.active = source;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                pixels = tex.GetPixels();
            }
            finally
            {
                RenderTexture.active = old;
                UObject.DestroyImmediate(tex);
            }

            double rr = 0, gg = 0, bb = 0, c = 0, yr = 0, yg = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                var x = pixels[i];
                rr += x.r;
                gg += x.g;
                bb += x.b;
                c += Math.Abs(x.r - x.g) + Math.Abs(x.g - x.b) + Math.Abs(x.b - x.r);
                yr += x.r * (i / w + .5);
                yg += x.g * (i / w + .5);
            }

            r = rr / pixels.Length;
            g = gg / pixels.Length;
            b = bb / pixels.Length;
            chroma = c / pixels.Length;
            ry = yr / Math.Max(.00001, rr * h);
            gy = yg / Math.Max(.00001, gg * h);
            if (!String.IsNullOrEmpty(save))
            {
                var png = new Texture2D(w, h, TextureFormat.RGB24, false, true);
                try
                {
                    png.SetPixels(pixels.Select(p => p.gamma).ToArray());
                    png.Apply();
                    File.WriteAllBytes(Path.Combine(dir, save + ".png"), png.EncodeToPNG());
                }
                finally
                {
                    UObject.DestroyImmediate(png);
                }
            }
        }

        public double Error(Snapshot other, bool invert = false)
        {
            double v = 0;
            for (int y = 0; y < h; ++y)
                for (int x = 0; x < w; ++x)
                {
                    int j = (int)((y + .5) * other.h / h);
                    if (invert)
                        j = other.h - 1 - j;
                    var diff = pixels[x + y * w] - other.pixels[(int)((x + .5) * other.w / w) + other.w * j];
                    v += Math.Abs(diff.r) + Math.Abs(diff.g) + Math.Abs(diff.b);
                }

            return v / (3 * w * h);
        }

        public override string ToString() => FormattableString.Invariant($"{w}x{h} rgb={r:f4},{g:f4},{b:f4} chroma={chroma:f4} ry={ry:f3} gy={gy:f3}");
    }

    public static string Lines(Camera c) => $"CUT {HoCameraHistory.Version(c)}";
    public static string Describe(Camera c) => $"{c.name} {Lines(c)}";
    public static Light LightAt(string name, LightType type, Vector3 pos, Vector3 euler, int mask = 1)
    {
        var l = Node(name).AddComponent<Light>();
        l.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
        l.type = type;
        l.range = 15;
        l.spotAngle = 60;
        l.shadows = LightShadows.Hard;
        l.intensity = 1;
        l.cullingMask = mask;
        return l;
    }

    public static void Run()
    {
        Open();
        try
        {
            Outputs();
        }
        finally
        {
            Close();
        }
    }

    static void Outputs()
    {
        var profile = Profile();
        var ip = profile.Add<HoPostVolume>();
        ip.Enable.Override(false);
        ip.ReplaceBuiltinPostProcessing.Override(false);
        var ca = profile.Add<ColorAdjustments>();
        ca.saturation.Override(-100);
        ca.postExposure.Override(.5f);
        var ss = profile.Add<HoShadowsVolume>();
        ss.enable.Override(true);
        ss.regularShadows.Override(true);
        ss.characterShadows.Override(false);
        ss.rayTracedShadows.Override(false);
        ss.additionalLightBudget.Override(2);
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(new Color(.05f, .02f, .45f), 0), new GradientColorKey(new Color(.9f, .5f, .02f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
        ip.layers.Override(new List<HoPostLayer> { new() { name = "Map", effect = HoPostEffect.GradientMap, ramp = gradient, parameters0 = new Vector4(0, 0, 1, 0) } });
        Card("Base red", 0, new Vector3(-.75f, .71f, 0), new Vector3(1.2f, .9f, 1), Color.red);
        Card("Overlay green", 10, new Vector3(.76f, -.74f, 0), new Vector3(1.2f, .92f, 1), Color.green);
        Card("Overlay blue", 11, new Vector3(.49f, .57f, 0), new Vector3(.78f, .92f, 1), Color.blue);
        var spot = LightAt("Spot", LightType.Spot, new Vector3(0, 0, -3), Vector3.zero);
        var point = LightAt("Point", LightType.Point, new Vector3(0, .5f, -2), Vector3.zero);
        var A = Cam("Base A", Target(512, 288));
        var B = Cam("Base B", Target(320, 240));
        var G = Cam("Overlay Green", null, 10);
        var U = Cam("Overlay Blue", null, 11);
        var dA = A.GetUniversalAdditionalCameraData();
        var dB = B.GetUniversalAdditionalCameraData();
        var dG = G.GetUniversalAdditionalCameraData();
        var target = A.targetTexture;
        var triggers = new List<string>();
        void OnDraw(ScriptableRenderContext c, Camera cam) => triggers.Add(cam.name);
        void Draw(Camera c, string label)
        {
            triggers.Clear();
            RenderPipelineManager.beginCameraRendering += OnDraw;
            try
            {
                c.Render();
            }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= OnDraw;
            }

            Info($"{label} [{string.Join(" > ", triggers)}] {Describe(c)}");
            if (triggers.Contains(G.name))
                Info("  " + Describe(G));
            if (triggers.Contains(U.name))
                Info("  " + Describe(U));
        }

        Check("reject Overlay/zero/null", Sub(G, 96, 54) == null && Sub(A, 0, 32) == null && Sub(null, 32, 32) == null);
        var a = Sub(A, 512, 288);
        var a2 = Sub(A, 512, 288);
        var sm = Sub(A, 257, 143);
        var portrait = Sub(A, 192, 256);
        var raw = Sub(A, 512, 288, true);
        var b = Sub(B, 320, 240);
        var br = Sub(B, 320, 240, true);
        bool State(Lease s, ulong copies) => !s.Unavailable && s.Count == copies && s.Ready == (copies > 0);
        Check("leases initially black", State(a, 0) && State(raw, 0) && !b.Ready && new Snapshot(a.Image).Sum < .001);
        Check("4+2 streams", HoCameraOutput.StreamCount == 6 && a.Consumers == 2 && a.Image == a2.Image && a.Image != raw.Image);
        Snapshot Assess(string label, Camera c, Lease p, Lease r, bool same, bool save = false)
        {
            var dst = new Snapshot(c.targetTexture, save ? label + "-target" : null);
            var pp = new Snapshot(p.Image, save ? label + "-program" : null);
            var pre = new Snapshot(r.Image, save ? label + "-before" : null);
            double err = pp.Error(dst), flip = pp.Error(dst, true), delta = pp.Error(pre);
            string summary = FormattableString.Invariant($"P#{p.Count} B#{r.Count} err={err:g5} flip={flip:g5} stages={delta:g5}    P {pp}    B {pre}    T {dst}");
            Info("  " + summary);
            Check(label + " copied", p.Ready && r.Ready && !p.Unavailable && !r.Unavailable, summary);
            Check(label + " output matches target", err < .0025 && pp.Sum > .001, summary);
            Check(label + " stage difference", same ? delta < .001 : delta > .004, summary);
            return pp;
        }

        Draw(A, "off");
        var clean = Assess("off", A, a, raw, true, true);
        Check("off red top", clean.r > .02 && clean.g < .002 && clean.b < .002 && clean.ry > .59, clean.ToString());
        Check("only A rendered", State(a, 1) && State(raw, 1) && State(sm, 1) && State(portrait, 1) && State(b, 0));
        var sample = new Snapshot(sm.Image);
        var tall = new Snapshot(portrait.Image);
        Check("different sizes orientation and scale", sample.Error(clean) < .004 && tall.Error(clean) < .004 && sample.ry > .59 && tall.ry > .59, $"{sample} {tall}");
        dA.cameraStack.Add(G);
        dA.cameraStack.Add(U);
        Draw(A, "stack");
        var stack = Assess("stack", A, a, raw, true, true);
        Check("stack overlays visible", stack.r > .02 && stack.g > .02 && stack.b > .01 && stack.ry > .59 && stack.gy < .41, stack.ToString());
        Check("one per completed stack", State(a, 2) && State(raw, 2) && triggers.Count == 3, string.Join(" ", triggers));
        dB.cameraStack.Add(G);
        spot.enabled = false;
        Draw(B, "shared-overlay");
        var shared = Assess("shared-overlay", B, b, br, true, true);
        Check("shared overlay routing", State(a, 2) && State(b, 1) && shared.g > .02 && shared.b < .002 && new Snapshot(a.Image).Error(stack) < .00001);
        spot.enabled = true;
        U.enabled = false;
        Draw(A, "last-disabled");
        var active = Assess("last-disabled", A, a, raw, true);
        Check("disabled last overlay", active.g > .02 && active.b < .002 && State(a, 3) && State(b, 1), active.ToString());
        G.enabled = false;
        Draw(A, "both-disabled");
        var off = Assess("both-disabled", A, a, raw, true);
        Check("both overlays disabled", off.Error(clean) < .0001 && State(a, 4));
        G.enabled = true;
        U.enabled = true;
        Draw(A, "resume-stack");
        var resumed = Assess("resume-stack", A, a, raw, true);
        Check("resumed stack", resumed.Error(stack) < .0001 && State(a, 5));
        U.enabled = false;
        dG.renderPostProcessing = true;
        Draw(A, "overlay-native");
        var overlayPost = Assess("overlay-native", A, a, raw, false, true);
        Check("native post on overlay", overlayPost.chroma < .002 && new Snapshot(raw.Image).chroma > .05, overlayPost.ToString());
        dG.renderPostProcessing = false;
        dA.renderPostProcessing = true;
        Draw(A, "base-native-overlay-off");
        var postBase = Assess("base-native-overlay-off", A, a, raw, true, true);
        Check("base native post before overlay", postBase.r > .002 && postBase.b > .002 && postBase.g > postBase.r * 2, postBase.ToString());
        dA.cameraStack.Clear();
        Draw(A, "native");
        var native = Assess("native", A, a, raw, false, true);
        Check("native program desaturated only", native.chroma < .002 && new Snapshot(raw.Image).chroma > .05, native.ToString());
        dA.renderPostProcessing = false;
        ip.Enable.Override(true);
        ip.ReplaceBuiltinPostProcessing.Override(true);
        Draw(A, "ho");
        var ipSnap = Assess("ho", A, a, raw, false, true);
        Check("Ho filter changes image", ipSnap.b > .03, Describe(A));
        ip.Enable.Override(false);
        dB.cameraStack.Clear();
        Draw(B, "B-post-off");
        Draw(A, "off-after-post");
        Check("Ho filter off restores image", new Snapshot(a.Image).Error(clean) < .001, Describe(A));
        ulong aCount = a.Count;
        ulong bCount = b.Count;
        HoCameraHistory.Cut(A);
        Check("cut preserves image", HoCameraHistory.Version(A) == 1 && HoCameraHistory.Version(B) == 0 && State(a, aCount) && State(b, bCount) && Lines(A).Contains("CUT 1"), Lines(A));
        HoCameraHistory.Cut(A, true);
        Check("cut clears only source", HoCameraHistory.Version(A) == 2 && State(a, 0) && State(raw, 0) && State(sm, 0) && State(portrait, 0) && new Snapshot(a.Image).Sum < .0001 && State(b, bCount));
        A.gameObject.SetActive(false);
        Draw(B, "A-inactive");
        Check("inactive does not copy", State(a, 0) && State(b, bCount + 1));
        A.gameObject.SetActive(true);
        Draw(A, "A-reactivate");
        Check("reactivated source", State(a, 1) && new Snapshot(a.Image).Error(clean) < .0001);
        a.Image.Release();
        Check("lost RT unavailable", !a.Ready);
        Draw(A, "A-RT-recreate");
        Check("recreate RT", State(a, 2) && new Snapshot(a.Image).Error(clean) < .0001);
        A.targetTexture = Target(360, 480);
        Draw(A, "portrait-source");
        var resize = Assess("portrait-source", A, a, raw, true, true);
        Check("portrait aspect recomputed", resize.r > clean.r * 1.7 && Math.Abs(resize.ry - clean.ry) < .02 && State(a, 3), resize.ToString());
        A.targetTexture = target;
        Draw(A, "original-size");
        var original = Assess("original-size", A, a, raw, true);
        Check("aspect restored", original.Error(clean) < .0001 && State(a, 4));
        point.enabled = false;
        spot.enabled = false;
        A.allowDynamicResolution = true;
        Draw(A, "dynamic-shadow-exclusion");
        A.allowDynamicResolution = false;
        Draw(A, "no-lights");
        point.enabled = true;
        spot.enabled = true;
        a2.Dispose();
        a2.Dispose();
        Check("partial release", a.Consumers == 1 && a.Ready && a2.Unavailable);
        a.Dispose();
        raw.Dispose();
        sm.Dispose();
        portrait.Dispose();
        Check("dispose all A", HoCameraOutput.StreamCount == 2 && b.Ready);
        var fresh = Sub(A, 512, 288);
        Check("fresh stream", State(fresh, 0) && new Snapshot(fresh.Image).Sum < .0001);
        Draw(A, "fresh");
        Check("fresh after draw", State(fresh, 1) && new Snapshot(fresh.Image).Error(clean) < .0001);
        b.Dispose();
        br.Dispose();
        fresh.Dispose();
        Check("unhook on final release", HoCameraOutput.StreamCount == 0);
        fresh = Sub(A, 512, 288);
        Draw(A, "reacquired");
        Check("re-hook", State(fresh, 1) && new Snapshot(fresh.Image).Error(clean) < .0001);
        UObject.DestroyImmediate(A.gameObject);
        HoCameraOutput.Collect();
        Check("source destroyed", HoCameraOutput.StreamCount == 0 && fresh.Unavailable && fresh.Image == null && !fresh.Ready);
    }
}
