using System;
using HoLive;
using HoLive.Control;
using HoLive.Fixtures;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy into an isolated host's Assets/Editor. Run with -executeMethod HoLiveGlareChecks.Run.
public static class HoLiveGlareChecks
{
    public static void Run()
    {
        const string path = "Packages/com.hollow.holive/Runtime/Stock/Fixtures.asset";
        var library = AssetDatabase.LoadAssetAtPath<HoFixtureLibrary>(path);
        if (!library) throw new InvalidOperationException(path);
        int tests = 0;
        void Check(bool pass, string test)
        {
            if (!pass) throw new InvalidOperationException(test);
            ++tests;
        }

        var root = new GameObject("HoLive glare samples");
        try
        {
            var rig = root.AddComponent<HoLiveRig>();
            var time = new HoLiveTime(1.5);
            var head = library.Create(root.transform, "A", HoFixtureModel.Matrix25,
                Vector3.zero, false, HoFixtureOutput.Lens);
            var beam = library.CreateLegacy(root.transform, "B", HoFixtureModel.Beam,
                Vector3.right * .7f, false, HoFixtureOutput.Volume);
            head.PaintLens(Color.cyan, 5, time);
            beam.PaintLens(Color.white, 4, time);
            Check(HoFixtureLens.TryRead(head, out var face, new MaterialPropertyBlock()), "head");
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.enabled = false;
            camera.aspect = 16f / 9;
            camera.transform.position = face.Center + face.Forward * 4;
            camera.transform.LookAt(face.Center);
            var fx = camera.gameObject.AddComponent<HoLiveGlare>();
            fx.automatic = false;
            fx.glowGain = 0;
            Check(fx.Sample() == 0, "unbound");
            fx.fixtures = new[] { head, null, head };
            if (!HoLiveGlare.Supported)
            {
                Check(fx.Sample() == 0 && !fx.SupportsGlow && !head.lamp && !head.volume, "old renderer");
                Debug.Log("HoLiveGlareChecks passed (legacy renderer, disabled)");
                return;
            }

            void Count(int expected, string label) =>
                Check(fx.Sample() == expected && fx.Submitted == expected, label);
            Count(1, "single distinct face");
            fx.Clear();
            Check(fx.Submitted == 0, "clear");
            fx.rig = rig;
            rig.groups = new[]
            {
                new HoGroup { id = "A", fixtures = new[] { head, head } },
                null,
                new HoGroup { id = "B", fixtures = new[] { beam } }
            };
            Count(2, "ignore null group and duplicates");
            fx.groupIds = new[] { "B" };
            Count(2, "group plus explicit");
            fx.fixtures = null;
            Count(1, "group only");
            fx.groupIds[0] = "a";
            Count(0, "case sensitive");
            fx.groupIds[0] = "A";
            var stored = head.initial;
            head.lens.SetPropertyBlock(null);
            head.initial.color = Color.black;
            head.initial.lensPower = 3;
            head.initial.cells = new HoLensCells(1 << 24, 1 << 24, Color.cyan);
            Count(1, "reopened scene, alternate 25");
            Check(!head.lens.HasPropertyBlock(), "preview must not paint");
            head.initial.lensPower = 0;
            Count(0, "dark serialized source");
            head.initial = stored;
            head.PaintLens(Color.cyan, 3, time);
            var mask = camera.cullingMask;
            camera.cullingMask &= ~(1 << head.lens.gameObject.layer);
            Count(0, "camera layer");
            camera.cullingMask = mask;
            head.lens.enabled = false;
            Count(0, "hidden");
            head.lens.enabled = true;
            head.lens.forceRenderingOff = true;
            Count(0, "forced off");
            head.lens.forceRenderingOff = false;
            head.PaintLens(Color.cyan, 0, time);
            Count(0, "zero power");
            head.PaintLens(Color.black, 2, time);
            Count(0, "black");
            head.PaintLens(Color.yellow, 2, time, new HoLensCells(0, 0, Color.white));
            Count(0, "masked");
            const int bit25 = 1 << 24;
            head.PaintLens(Color.black, 2, time, new HoLensCells(bit25, bit25, Color.red));
            Count(1, "only alternate 25");
            head.PaintLens(Color.cyan, 2, time, new HoLensCells(bit25, bit25, Color.black));
            Count(0, "only black alternate");
            head.PaintLens(Color.yellow, 2, time, new HoLensCells(0, 0, Color.white, .4f));
            Count(1, "partial mix");
            camera.orthographic = true;
            Count(0, "orthographic");
            camera.orthographic = false;
            var data = camera.GetUniversalAdditionalCameraData();
            data.renderType = CameraRenderType.Overlay;
            Count(0, "overlay");
            data.renderType = CameraRenderType.Base;
            camera.transform.position = face.Center - face.Forward * 4;
            camera.transform.LookAt(face.Center);
            Count(0, "back");
            camera.transform.position = face.Center + face.Forward * 4;
            Count(0, "behind camera");
            camera.transform.LookAt(face.Center);
            camera.transform.Rotate(0, 0, 32);
            Count(1, "roll");
            camera.farClipPlane = 2;
            Count(0, "far");
            camera.farClipPlane = 100;
            camera.nearClipPlane = 5;
            Count(0, "near");
            camera.nearClipPlane = .1f;
            fx.lengthAt1080 = 0;
            Count(0, "zero length");
            fx.lengthAt1080 = 64;
            fx.spikeGain = 0;
            Count(0, "no gains");
            fx.glowGain = 1;
            Count(fx.SupportsGlow ? 1 : 0, "halo only");
            fx.spikeGain = 1;
            fx.enabled = false;
            Count(0, "disabled");
            fx.enabled = true;
            Count(1, "rebind");
            float light = beam.lamp.intensity, volume = beam.volume.intensity;
            fx.groupIds = null;
            fx.closeup = 0;
            Count(2, "fixed length");
            Check(!head.lamp && !head.volume && beam.lamp.intensity == light &&
                beam.volume.intensity == volume && !beam.GetComponent<HoFixtureAperture>(), "no fixture migration");
            Debug.Log($"HoLiveGlareChecks passed ({tests} checks)");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }
}
