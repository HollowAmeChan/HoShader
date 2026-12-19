using System;
using System.Collections.Generic;
using System.IO;
using HoUrpExtension.CameraOutput;
using HoUrpExtension.PostProcessing;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static CameraBoundaryProbe;
using UObject = UnityEngine.Object;

// Run alongside CameraBoundaryProbe in a disposable RenderGraph project.
// Uses an in-memory URP clone to vary scale. No pipeline, renderer or scene is saved.
public static class CameraScaleProbe
{
    static void Card(string name, int layer, Vector3 pos, Vector3 size, Color color)
    {
        var ob = Keep(GameObject.CreatePrimitive(PrimitiveType.Quad));
        ob.name = name;
        ob.layer = layer;
        ob.transform.position = pos;
        ob.transform.localScale = size;
        var m = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
        m.SetColor("_BaseColor", color);
        ob.GetComponent<Renderer>().sharedMaterial = m;
    }

    public static void Run()
    {
        Open();
        var oldQuality = QualitySettings.renderPipeline;
        try
        {
            var clone = Keep(UObject.Instantiate(UniversalRenderPipeline.asset));
            clone.name = "Disposable Scale Probe RP";
            clone.hideFlags = HideFlags.HideAndDontSave;
            clone.msaaSampleCount = 4;
            clone.renderScale = 1;
            clone.upscalingFilter = UpscalingFilterSelection.Linear;
            QualitySettings.renderPipeline = clone;
            Scale(clone);
        }
        finally
        {
            QualitySettings.renderPipeline = oldQuality;
            Close();
        }
    }

    static void Scale(UniversalRenderPipelineAsset settings)
    {
        var profile = Profile();
        var ip = profile.Add<HoPostVolume>();
        ip.Enable.Override(false);
        ip.ReplaceBuiltinPostProcessing.Override(false);
        var ca = profile.Add<ColorAdjustments>();
        ca.saturation.Override(-100);
        ca.postExposure.Override(.4f);
        Card("Base red", 0, new Vector3(-.58f, .8f, 0), new Vector3(.87f, 1, 1), Color.red);
        Card("Overlay green", 10, new Vector3(.43f, -.78f, 0), new Vector3(.81f, .9f, 1), Color.green);
        var orig = Target(424, 240);
        var A = Cam("Viewport", orig);
        var G = Cam("Overlay", null, 10);
        var data = A.GetUniversalAdditionalCameraData();
        data.antialiasing = AntialiasingMode.None;
        var extra = G.GetUniversalAdditionalCameraData();
        var controls = new System.Collections.Generic.Dictionary<int, Snapshot>();
        foreach (float scale in new[]
        {
            1f,
            .5f,
            .75f,
            1.35f,
            1f
        }

        )
        {
            settings.renderScale = scale;
            data.renderPostProcessing = true;
            A.Render();
            var image = new Snapshot(orig, "control-" + Mathf.RoundToInt(scale * 100));
            Info("control " + scale + " " + image);
            controls[Mathf.RoundToInt(100 * scale)] = image;
            Check($"control {scale} post exposure", image.ry > .67 && image.ry < .73 && image.Sum > .02, image.ToString());
            data.renderPostProcessing = false;
        }

        settings.renderScale = .625f;
        data.cameraStack.Add(G);
        extra.renderPostProcessing = true;
        A.Render();
        var stackControl = new Snapshot(orig, "control-stack");
        extra.renderPostProcessing = false;
        data.cameraStack.Clear();
        settings.renderScale = 1;
        var raw = Sub(A, 424, 240, true);
        HoCameraOutput.Lease final = null;
        Info($"Game screen {Screen.width}x{Screen.height} displays={Display.displays.Length}");
        var rows = Path.Combine(Folder, "scale.tsv");
        File.WriteAllText(rows, "label\twidth\theight\trenderScale\tmsaa\tstack\tpost\tProgramCount\tBeforeCount\tProgramChroma\tBeforeChroma\tProgramRedY\tBeforeRedY\tProgramGreenY\tBeforeGreenY\tProgramVsTarget\tProgramVsPre\tBeforeMeanRed\tProgramMeanRed\n");
        Snapshot Draw(string name, bool save = false, bool compare = true)
        {
            var preCount = raw?.Count;
            var postCount = final?.Count;
            bool post = data.cameraStack.Count > 0 ? extra.renderPostProcessing : data.renderPostProcessing;
            A.Render();
            var pre = raw == null ? null : new Snapshot(raw.Image, save ? name + "-before" : null);
            var view = final == null ? null : new Snapshot(final.Image, save ? name + "-program" : null);
            var dst = A.targetTexture ? new Snapshot(A.targetTexture, save ? name + "-target" : null) : null;
            var detail = $"stage={(post ? "post" : "raw")} scale={UniversalRenderPipeline.asset.renderScale} program={view} before={pre} dst={dst} {Lines(A)}";
            Info(name + "  " + detail);
            File.AppendAllText(rows, FormattableString.Invariant($"{name}\t{A.pixelWidth}\t{A.pixelHeight}\t{UniversalRenderPipeline.asset.renderScale}\t{A.allowMSAA}\t{data.cameraStack.Count}\t{post}\t{final?.Count}\t{raw?.Count}\t{view?.chroma:f6}\t{pre?.chroma:f6}\t{view?.ry:f5}\t{pre?.ry:f5}\t{view?.gy:f5}\t{pre?.gy:f5}\t{(dst == null ? -1 : view?.Error(dst)):f7}\t{(pre == null ? -1 : view?.Error(pre)):f7}\t{pre?.r:f6}\t{view?.r:f6}\n"));
            Check(name + " correct asset", UniversalRenderPipeline.asset == settings, UniversalRenderPipeline.asset.name);
            if (pre != null)
            {
                Check(name + " BeforePost", raw.Ready && !raw.Unavailable && raw.Count == preCount + 1 && pre.chroma > .012 && pre.ry > .58, detail);
                if (data.cameraStack.Count > 0)
                    Check(name + " BeforePost overlay", pre.g > .006 && pre.gy < .42, detail);
            }

            if (view != null)
            {
                Check(name + " Program", final.Ready && !final.Unavailable && final.Count == postCount + 1 && (post ? view.chroma < .002 : view.ry > .58), detail);
                if (!post && data.cameraStack.Count > 0)
                    Check(name + " Program overlay", view.g > .006 && view.gy < .42, detail);
                if (dst != null && compare)
                    Check(name + " native target", view.Error(dst) < .004, detail);
            }

            if (pre != null && view != null)
                Check(name + " stage semantics", post ? view.Error(pre) > .003 : view.Error(pre) < .003, detail);
            return pre ?? view;
        }

        var baseline = Draw("before-only");
        data.renderPostProcessing = true;
        Draw("before-only-PP");
        settings.renderScale = .5f;
        Draw("before-only-PP-half");
        Check("BeforePost alone preserves native PP at 0.5", new Snapshot(orig).Error(controls[50]) < .001);
        settings.renderScale = 1;
        raw.Dispose();
        raw = null;
        final = Sub(A, 424, 240);
        Draw("program-only-PP");
        settings.renderScale = .5f;
        Draw("program-only-PP-half", true);
        Check("Program alone preserves native PP at 0.5", new Snapshot(final.Image).Error(controls[50]) < .001, new Snapshot(final.Image).ToString());
        settings.renderScale = 1;
        data.renderPostProcessing = false;
        Draw("program-only");
        raw = Sub(A, 424, 240, true);
        foreach (float scale in new[]
        {
            .5f,
            .75f,
            1.35f,
            1f
        }

        )
        {
            settings.renderScale = scale;
            string name = "scale-" + Mathf.RoundToInt(scale * 100);
            var snap = Draw(name, scale == .5f);
            Check(name + " same normalized coverage", Math.Abs(snap.r - baseline.r) < .002 && Math.Abs(snap.ry - baseline.ry) < .012, snap.ToString());
            data.renderPostProcessing = true;
            Draw(name + "-post", true);
            var post = new Snapshot(final.Image);
            var expected = controls[Mathf.RoundToInt(scale * 100)];
            Check(name + " preserves native PP", post.Error(expected) < .001 && Math.Abs(post.ry - expected.ry) < .01, $"mae={post.Error(expected):g6} {post} expected {expected}");
            data.renderPostProcessing = false;
        }

        data.cameraStack.Add(G);
        settings.renderScale = .625f;
        Draw("stack-scaled", true);
        extra.renderPostProcessing = true;
        Draw("stack-scaled-pp", true);
        var stacked = new Snapshot(final.Image);
        Check("scaled stack preserves native PP", stacked.Error(stackControl) < .002, $"mae={stacked.Error(stackControl):g6} {stacked} expected {stackControl}");
        extra.renderPostProcessing = false;
        data.cameraStack.Clear();
        settings.renderScale = 1;
        var multi = Keep(new RenderTexture(424, 240, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 4, name = "MSAATarget" });
        if (multi.Create() && multi.antiAliasing > 1)
        {
            A.targetTexture = multi;
            A.allowMSAA = true;
            Draw("msaa4", true);
            data.renderPostProcessing = true;
            Draw("msaa4-pp");
            data.renderPostProcessing = false;
            A.allowMSAA = false;
        }

        A.targetTexture = orig;
        A.rect = new Rect(.25f, .2f, .5f, .6f);
        Draw("subrect", true, false);
        data.renderPostProcessing = true;
        Draw("subrect-post", true, false);
        Check("subrect post full normalized height", Math.Abs(new Snapshot(final.Image).ry - .7) < .025, new Snapshot(final.Image).ToString());
        data.renderPostProcessing = false;
        A.rect = new Rect(0, 0, 1, 1);
        Draw("full-rect");
        Check("resumed output after subrect", new Snapshot(raw.Image).Error(baseline) < .0005);
        A.allowDynamicResolution = true;
        var dynamic = Draw("dynamic-on");
        Check("dynamic flag stable", dynamic.Error(baseline) < .001, dynamic.ToString());
        A.allowDynamicResolution = false;
        var cube = Keep(new RenderTexture(96, 96, 24, RenderTextureFormat.ARGBHalf) { dimension = TextureDimension.Cube });
        var C = Cam("Cube unsupported", cube);
        Check("cube RT rejected", Sub(C, 96, 96) == null);
        UObject.DestroyImmediate(A.GetUniversalAdditionalCameraData());
        var oldCount = final.Count;
        A.Render();
        Check("no-additional-camera-data", final.Count == oldCount + 1 && new Snapshot(final.Image).Error(baseline) < .001);
        raw.Dispose();
        final.Dispose();
        Matrix(settings, ip);
    }

    static void Matrix(UniversalRenderPipelineAsset settings, HoPostVolume ip)
    {
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(new Color(.05f, .02f, .45f), 0), new GradientColorKey(new Color(.9f, .5f, .02f), 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
        ip.layers.Override(new List<HoPostLayer> { new() { name = "Map", effect = HoPostEffect.GradientMap, ramp = gradient, parameters0 = new Vector4(0, 0, 1, 0) } });
        var wide = Target(424, 240);
        var tall = Target(240, 320);
        var root = Cam("Matrix base", wide);
        var overlay = Cam("Matrix overlay", null, 10);
        var bd = root.GetUniversalAdditionalCameraData();
        var od = overlay.GetUniversalAdditionalCameraData();
        string file = Path.Combine(Folder, "matrix.tsv");
        File.WriteAllText(file, "name\tstage\twidth\theight\tscale\tx\ty\tw\th\tstack\trefMean\ttargetMAE\tprogramMAE\tpreMean\tprogramMean\tIPLayers\n");
        var full = new Rect(0, 0, 1, 1);
        var subrect = new Rect(.125f, .25f, .75f, .5f);
        var views = new (string label, RenderTexture target, float scale, Rect viewport, bool stack)[]
        {
            ("full", wide, 1, full, false),
            ("half", wide, .5f, full, false),
            ("stack", wide, .625f, full, true),
            ("portrait", tall, .75f, full, false),
            ("supersample", wide, 1.35f, full, false),
            ("subrect", wide, 1, subrect, false),
            ("subrect-half", wide, .5f, subrect, false),
            ("subrect-stack", tall, .75f, subrect, true)
        };
        void Render()
        {
            var old = RenderTexture.active;
            try
            {
                RenderTexture.active = root.targetTexture;
                GL.Clear(true, true, Color.black);
            }
            finally
            {
                RenderTexture.active = old;
            }

            root.Render();
        }

        foreach (string mode in new[]
        {
            "off",
            "native",
            "ho",
            "mixed",
            "fxaa"
        }

        )
            foreach (var view in views)
            {
                string name = mode + "-" + view.label;
                bool useIP = mode == "ho" || mode == "mixed";
                bool useNative = mode == "native" || mode == "mixed" || mode == "fxaa";
                ip.Enable.Override(useIP);
                ip.ReplaceBuiltinPostProcessing.Override(mode == "ho");
                settings.renderScale = view.scale;
                root.targetTexture = view.target;
                root.rect = view.viewport;
                root.ResetAspect();
                bd.cameraStack.Clear();
                if (view.stack)
                    bd.cameraStack.Add(overlay);
                bd.renderPostProcessing = !view.stack && useNative;
                od.renderPostProcessing = view.stack && useNative;
                bd.antialiasing = od.antialiasing = mode == "fxaa" ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
                Check(name + " control has no output", HoCameraOutput.StreamCount == 0);
                Render();
                var control = new Snapshot(view.target);
                Check(name + " non-empty image", control.Sum > .001, control.ToString());
                int w = root.pixelWidth, h = root.pixelHeight;
                var rect = root.pixelRect;
                int offsetX = Mathf.RoundToInt(rect.x), offsetY = Mathf.RoundToInt(rect.y);
                double ViewError(Snapshot actual)
                {
                    double e = 0;
                    for (int y = 0; y < h; ++y)
                        for (int x = 0; x < w; ++x)
                        {
                            Color diff = actual.pixels[x + w * y] - control.pixels[x + offsetX + (y + offsetY) * control.w];
                            e += Math.Abs(diff.r) + Math.Abs(diff.g) + Math.Abs(diff.b);
                        }

                    return e / (3 * w * h);
                }

                foreach (string stage in new[]
                {
                    "before",
                    "program",
                    "both"
                }

                )
                {
                    using var pre = stage == "program" ? null : Sub(root, w, h, true);
                    using var pgm = stage == "before" ? null : Sub(root, w, h);
                    Render();
                    var target = new Snapshot(view.target);
                    var raw = pre == null ? null : new Snapshot(pre.Image);
                    var output = pgm == null ? null : new Snapshot(pgm.Image);
                    double targetError = target.Error(control);
                    double programError = output == null ? -1 : ViewError(output);
                    var row = FormattableString.Invariant($"{name}\t{stage}\t{control.w}\t{control.h}\t{view.scale}\t{offsetX}\t{offsetY}\t{w}\t{h}\t{view.stack}\t{control.Sum:g7}\t{targetError:g7}\t{programError:g7}\t{raw?.Sum:g7}\t{output?.Sum:g7}\tn/a");
                    File.AppendAllText(file, row + "\n");
                    Check(name + " " + stage + " image equivalence", targetError < .001, row);
                    if (stage != "program")
                        Check(name + " " + stage + " BeforePost", pre != null && pre.Ready && pre.Count == 1 && raw.Sum > .001, row);
                    // FXAA runs after the Program stage. The final target may differ at edges.
                    if (stage != "before")
                        Check(name + " " + stage + " Program", pgm != null && pgm.Ready && pgm.Count == 1 && output.Sum > .001 && programError < (mode == "fxaa" ? .012 : .002), row);
                }
            }

        Check("no matrix streams left", HoCameraOutput.StreamCount == 0);
    }
}
