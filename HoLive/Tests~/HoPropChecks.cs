// Copy to Assets/Editor along with the other HoLive batch checks.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoLive.Control;
using HoLive.Editor;
using HoLive.Fixtures;
using HoLive.Structures;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using V = UnityEngine.Vector3;

public static class HoPropChecks
{
    static readonly List<string> rows = new();

    static void Check(bool ok, string description)
    {
        if (!ok) throw new InvalidOperationException(description);
        rows.Add("PASS\t" + description);
    }

    static IEnumerable<V> Points(Transform root, int lod) =>
        root.GetComponentsInChildren<MeshFilter>().Where(m => m.name != "LOD" + (1-lod))
            .SelectMany(m => m.sharedMesh.vertices.Select(p => m.transform.TransformPoint(p)));

    static void CheckParts(GameObject obj)
    {
        foreach (var group in obj.GetComponentsInChildren<LODGroup>())
        {
            var levels = group.GetLODs();
            string id = obj.name + " / " + group.name;
            Check(levels.Length == 2 && levels[0].screenRelativeTransitionHeight > 0 &&
                levels[1].screenRelativeTransitionHeight == 0 && group.size > 0, id + " LOD layout");
            int prev = int.MaxValue;
            for (int i = 0; i < 2; i++)
            {
                var r = levels[i].renderers.Single();
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                Check(mesh && mesh.triangles.Length > 0 && mesh.triangles.Length < prev &&
                    r.transform.parent == group.transform && r.name == "LOD" + i &&
                    r.sharedMaterials.Length == mesh.subMeshCount && r.sharedMaterials.All(m => m && m.shader.isSupported),
                    id + " renderer " + i);
                prev = mesh.triangles.Length;
            }
        }
    }

    static void CheckKit(GameObject obj)
    {
        var t = obj.transform;
        var inv = HoLiveInventory.Capture(t);
        var (children, lights) = obj.name switch
        {
            "Loaded Cart" => (2, 0),
            "Plaza PA" => (7, 0),
            "Array Pair" => (4, 0),
            "Beam Bridge" => (6, 5),
            "Four PAR Stand" => (5, 4),
            "Deck Edge" => (5, 5),
            _ => throw new InvalidOperationException(obj.name)
        };
        Check(t.childCount == children && inv.fixtures.Length == lights, obj.name + " layout");
        foreach (Transform piece in t)
            if (piece.name != "Suspension")
                Check(PrefabUtility.IsAnyPrefabInstanceRoot(piece.gameObject), obj.name + " nested " + piece.name);
        foreach (var f in obj.GetComponentsInChildren<HoFixture>())
        {
            Check(f.initial.color == Color.white && f.initial.cells.mix == 0 && f.lamp.color == Color.white,
                f.address + " neutral kit without a cue");
            Check(f.address.Contains("/") && f.initialPanTilt.y >= 0 &&
                Quaternion.Angle(f.pan.localRotation, Quaternion.AngleAxis(f.initialPanTilt.x, V.up)) < .1f &&
                Quaternion.Angle(f.tilt.localRotation, Quaternion.AngleAxis(-f.initialPanTilt.y, V.right)) < .1f,
                f.address + " stored pan and tilt");
            if (obj.name == "Deck Edge") continue;
            bool rail = obj.name == "Beam Bridge";
            float y = rail ? -.18f : HoStructureBuilder.LightStandHeight;
            var seat = f.transform.TransformPoint(0, HoFixtureGeometry.ClampCentreY, 0);
            float x = Mathf.Abs(seat.x);
            float offset = HoFixtureGeometry.ClampHalfSpan(f.model);
            Check(Mathf.Abs(seat.y - y) < 1e-4f && Mathf.Abs(seat.z - (rail ? .18f : 0)) < 1e-4f &&
                x + offset < (rail ? 1.96f : .965f) && V.Dot(f.transform.up, V.down) > .9999f,
                f.address + " hanging on both clamps");
        }
        if (obj.name == "Plaza PA")
            foreach (Transform piece in t)
                if (piece.name.StartsWith("Wedge"))
                    Check(V.Dot(piece.forward, -piece.position.normalized) > .9f, piece.name + " toward performer");
        if (obj.name == "Loaded Cart")
            for (int i = 0; i < 2; i++)
            {
                var pts = Points(t.Find("Road Case"), i).ToArray();
                Check(Mathf.Abs(pts.Min(v => v.y) - .2f) < .001f && pts.All(v =>
                    Mathf.Abs(v.x) < .312f && Mathf.Abs(v.z - .042f) < .494f), "Cart load and deck " + i);
            }
    }

    static void CheckLighting()
    {
        var root = new GameObject("Kit check");
        try
        {
            void Add(string name, V position)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(HoKitBuilder.Folder + "/" + name + ".prefab");
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform);
                instance.transform.localPosition = position;
            }
            Add("Deck Edge", new V(0, 0, 2.04f));
            Add("Four PAR Stand", new V(-2.98f, 0, -1.55f));
            Add("Beam Bridge", new V(0, 3.72f, -1.55f));
            var rig = root.AddComponent<HoLiveRig>();
            rig.library = HoStockBuilder.Load();
            var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(HoStockBuilder.LibraryPath);
            var path = Path.Combine(info.resolvedPath, "Samples~/Automation/KitLighting.json");
            rig.LoadByAddress(File.ReadAllText(path), root.transform);
            var lamps = root.GetComponentsInChildren<HoFixture>();
            Check(lamps.Length == 14 && lamps.All(f => rig.Controls(f)), "Three kits with 14 unique bindings");
            rig.SetFrame(74);
            var targets = lamps.Select(f => f.emitter.forward).ToArray();
            var masks = lamps.Select(f => f.LastState.cells.alternateMask).ToArray();
            Check(lamps.Count(f => f.volume.enabled) == 10 && lamps.All(f => f.LastState.lensPower > 0),
                "Kit sample with ten shafts and all faces lit");
            rig.SetFrame(159);
            Check(lamps.Where((f, i) => f.model == HoFixtureModel.Beam &&
                V.Dot(targets[i], f.emitter.forward) < .995f).Count() == 2, "Both beams sweep");
            Check(!masks.SequenceEqual(lamps.Select(f => f.LastState.cells.alternateMask)), "Advancing cell patterns");
            rig.SetFrame(74);
            Check(lamps.Select((f, i) => V.Dot(targets[i], f.emitter.forward) > .99999f &&
                f.LastState.cells.alternateMask == masks[i]).All(v => v), "Seek restores aim and both banks");
        }
        finally { Object.DestroyImmediate(root); }
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a separate batch editor.");
        rows.Clear();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        foreach (var folder in new[] { HoPropBuilder.Folder, HoKitBuilder.Folder })
        {
            bool kit = folder == HoKitBuilder.Folder;
            var guids = AssetDatabase.FindAssets("t:Prefab", new[] { folder });
            Check(guids.Length == (kit ? 6 : 15), folder + " prefab count");
            foreach (var path in guids.Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var o = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                try
                {
                    Check(o.GetComponentsInChildren<Transform>().All(t =>
                        GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) == 0),
                        path + " script references");
                    CheckParts(o);
                    if (kit) CheckKit(o);
                    else
                    {
                        Check(o.GetComponent<LODGroup>(), o.name + " root LOD");
                        if (o.name.StartsWith("Line Array") || o.name.StartsWith("Truss") || o.name == "Vocal Mic")
                            continue;
                        for (int i = 0; i < 2; i++)
                        {
                            float y = Points(o.transform, i).Min(v => v.y);
                            Check(Mathf.Abs(y) < .001f, $"{o.name} LOD{i} foot at {y}");
                        }
                        if (o.name == "Mic Stand")
                        {
                            var clip = o.transform.Find("Clip");
                            var grip = clip.Find("Vocal Mic");
                            Check((clip.localPosition - HoStructureBuilder.MicStandPivot).sqrMagnitude < 1e-9f &&
                                (grip.localPosition - HoStructureBuilder.MicGripOffset).sqrMagnitude < 1e-9f &&
                                PrefabUtility.IsAnyPrefabInstanceRoot(grip.gameObject), "Mic grip and pitch pivot");
                        }
                    }
                }
                finally { Object.DestroyImmediate(o); }
            }
        }
        CheckLighting();
        var stock = HoStockBuilder.Load();
        foreach (HoFixtureModel model in Enum.GetValues(typeof(HoFixtureModel)))
        foreach (bool compact in new[] { false, true })
        {
            var set = stock.sets[HoFixtureLibrary.Index(model, false, compact)];
            // Conservatively use the complete circle around the tilt axle.
            float radius = set.Tilt.Mesh.vertices.Concat(set.Lens.vertices)
                .Max(v => Mathf.Sqrt(v.y * v.y + v.z * v.z));
            float clearance = set.PanPivot.y + set.TiltPivot.y - radius;
            Check(clearance > 0, $"{model} compact={compact} head clears floor by {clearance:F4} m");
        }
        var args = Environment.GetCommandLineArgs();
        int k = Array.IndexOf(args, "-fixtureOut");
        string dir = k < 0 ? "Review/Props" : args[k+1];
        Directory.CreateDirectory(dir);
        File.WriteAllLines(Path.Combine(dir, "props.tsv"), rows);
        Debug.Log("[HoLive] prop checks OK " + rows.Count);
    }
}
