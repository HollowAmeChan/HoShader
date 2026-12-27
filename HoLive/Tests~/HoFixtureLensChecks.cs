using System;
using HoLive;
using HoLive.Fixtures;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Copy to Assets/Editor in an isolated host. Run with -executeMethod HoFixtureLensChecks.Run.
public static class HoFixtureLensChecks
{
    static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }

    public static void Run()
    {
        const string path = "Packages/com.hollow.holive/Runtime/Stock/Fixtures.asset";
        var stock = AssetDatabase.LoadAssetAtPath<HoFixtureLibrary>(path);
        Require(stock, "Missing fixture stock");
        var root = new GameObject("HoLive lens samples");
        var paint = new MaterialPropertyBlock();
        var time = new HoLiveTime(1.25);
        int checkedHeads = 0;
        try
        {
            root.transform.localScale = new Vector3(1.4f, .9f, 1.2f);
            foreach (HoFixtureModel model in Enum.GetValues(typeof(HoFixtureModel)))
            foreach (bool compact in new[] { false, true })
            foreach (bool hung in new[] { false, true })
            {
                var f = stock.Create(root.transform, "Test", model, Vector3.zero, hung, HoFixtureOutput.Lens, compact);
                Require(!f.lamp && !f.volume, "Lens-only fixture created a beam");
                f.Aim(27, -12);
                var state = f.initial;
                state.lensPower = 2;
                state.color = Color.cyan;
                f.Apply(state, time);
                Require(HoFixtureLens.TryRead(f, out var lens), "Dark fixture " + model);
                Require(lens.Radius > 0 && lens.Power == 2, "Invalid optical face " + model);
                Require(Vector3.Dot(lens.Center - f.lens.bounds.center, lens.Forward) > 0, "Lens cap " + model);
                Require(Mathf.Abs(lens.Radius - HoFixtureAperture.Measure(f.lens, f.emitter)) < 1e-6f, "Exit radius " + model);
                float broad = lens.Response(lens.Center + lens.Forward, 1, out float halo);
                Require(Mathf.Abs(broad - 1) < 1e-5f && Mathf.Abs(halo - 1) < 1e-4f, "Front response");
                var offAxis = Quaternion.AngleAxis(50, f.emitter.right) * lens.Forward;
                broad = lens.Response(lens.Center + offAxis, 1, out halo);
                Require(broad > .7f && broad * halo > .02f && broad * halo < .03f, "Narrow halo");
                Require(lens.Response(lens.Center - lens.Forward, 0, out _) == 0, "Back response");
                f.PaintLens(Color.red, 3, time);
                Require(HoFixtureLens.TryRead(f, out var painted, paint) && painted.Power == 3 &&
                    painted.LinearTint.r > .99f && painted.LinearTint.g == 0, "Direct paint");
                f.PaintLens(Color.white, 1, time, new HoLensCells(0, 0, Color.black));
                Require(!HoFixtureLens.TryRead(f, out _, paint), "All cells off");
                if (f.CellCount == 25)
                {
                    f.PaintLens(Color.white, 1, time, new HoLensCells(1 << 24, 0, Color.black));
                    Require(HoFixtureLens.TryRead(f, out _, paint), "Cell 25 is lit");
                }
                f.Blackout();
                Require(!HoFixtureLens.TryRead(f, out _) && !HoFixtureLens.TryRead(f, out _, paint), "Blackout");
                Object.DestroyImmediate(f.gameObject);
                checkedHeads++;
            }
            float angle = HoFixtureLens.MatchBeamAngle(8, .109f, 5);
            Require(Mathf.Abs(.109f + 5 * Mathf.Tan(angle * Mathf.Deg2Rad / 2) -
                5 * Mathf.Tan(4 * Mathf.Deg2Rad)) < .0001f, "Outer width");
            Require(HoFixtureLens.MatchBeamAngle(1, .5f, 1) > 0, "Narrow beam reverted to Light angle");
            Require(checkedHeads == HoFixtureLibrary.Variants, "Incomplete set");
            Debug.Log("HoLive optical face checks passed: " + checkedHeads);
        }
        finally { Object.DestroyImmediate(root); }
    }
}
