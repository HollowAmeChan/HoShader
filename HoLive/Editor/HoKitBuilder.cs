using System;
using System.IO;
using HoLive.Fixtures;
using HoLive.Structures;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using V = UnityEngine.Vector3;

namespace HoLive.Editor
{
    /// <summary>Small, unpackable arrangements. Keep original prefab connections, including individual lamps.</summary>
    public static class HoKitBuilder
    {
        const string Prefabs = HoStockBuilder.Root + "/Prefabs";
        public const string Folder = Prefabs + "/Kits";

        public static void Bake()
        {
            HoStockBuilder.CreateFolder(Folder);
            Kit("Plaza PA", Plaza);
            Kit("Loaded Cart", root =>
            {
                Prop(root, "Platform Cart");
                Prop(root, "Road Case", new V(0, .2f, .042f), 90);
            });
            Kit("Array Pair", ArrayPair);
            BakeLightKits();
        }

        static void BakeLightKits()
        {
            Kit("Beam Bridge", Bridge);
            Kit("Four PAR Stand", LightStand);
            Kit("Deck Edge", Edge);
        }

        // Editing nested lamps in place keeps the IDs of the prefab instances.
        // Rebuilding these kits can break local overrides on an existing stage.
        internal static void ResetStockLightColours()
        {
            foreach (var name in new[] { "Beam Bridge", "Four PAR Stand", "Deck Edge" })
            {
                var path = Folder + "/" + name + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool changed = false;
                    foreach (var f in root.GetComponentsInChildren<HoFixture>(true))
                    {
                        if (f.initial.color == Color.white && (!f.lamp || f.lamp.color == Color.white)) continue;
                        f.initial.color = Color.white;
                        f.Apply(f.initial, new HoLiveTime(0));
                        Record(f, f.lamp);
                        changed = true;
                    }
                    if (changed && !PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
        }

        static void Kit(string name, Action<Transform> build)
        {
            var root = new GameObject(name);
            try
            {
                build(root.transform);
                string path = Folder + "/" + name + ".prefab";
                if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException(path);
            }
            finally { Object.DestroyImmediate(root); }
        }

        static GameObject Place(Transform root, string path, string label, V position, Quaternion rotation)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path + ".prefab");
            if (!asset) throw new FileNotFoundException(path);
            var obj = (GameObject)PrefabUtility.InstantiatePrefab(asset, root);
            obj.name = label;
            obj.transform.localPosition = position;
            obj.transform.localRotation = rotation;
            Record(obj, obj.transform);
            return obj;
        }

        static void Record(params Object[] values)
        {
            foreach (var value in values)
                if (value) PrefabUtility.RecordPrefabInstancePropertyModifications(value);
        }

        static void Prop(Transform root, string name, V position = default, float yaw = 0, string suffix = "")
        {
            Place(root, HoPropBuilder.Folder + "/" + name, name + suffix, position, Quaternion.Euler(0, yaw, 0));
        }

        static void Lamp(Transform root, string address, HoFixtureModel model, V position, bool hanging,
                         float pan, float tilt)
        {
            var src = Prefabs + "/" + model + (hanging ? " Hanging" : " Floor");
            var obj = Place(root, src, model + " " + address.Substring(address.LastIndexOf('/') + 1),
                            position, Quaternion.Euler(0, 0, hanging ? 180 : 0));
            var f = obj.GetComponent<HoFixture>();
            f.address = address;
            f.initialPanTilt = new Vector2(pan, tilt);
            f.initial.color = Color.white;
            f.initial.lensPower = 1.4f;
            f.Aim(pan, tilt);
            f.Apply(f.initial, new HoLiveTime(0));
            Record(f, f.pan, f.tilt, f.lamp, f.volume);
        }

        static void Plaza(Transform root)
        {
            // Origin under the stand. The performer faces +Z and monitors point back at them.
            Prop(root, "Mic Stand", default, 180);
            foreach (int s in new[] { -1, 1 })
            {
                string side = s < 0 ? " -X" : " +X";
                Prop(root, "Tripod PA", new V(3.64f * s, 0, 1.12f), 8 * s, side);
                Prop(root, "Wedge Monitor", new V(.82f * s, 0, 1.45f), 180 + s * 29, side + " near");
                Prop(root, "Wedge Monitor", new V(2.55f * s, 0, .71f), 180 + s * 57, side + " wing");
            }
        }

        static void ArrayPair(Transform root)
        {
            Prop(root, "Truss 2m");
            var a = new V(-.42f, -.50f, 0);
            var b = new V(.42f, -.77f, 0);
            Prop(root, "Line Array 6", a, 0, " High");
            Prop(root, "Line Array 6", b, 0, " Low");
            var lines = new GameObject("Suspension");
            lines.transform.SetParent(root, false);
            HoPropBuilder.Part(lines.transform, "Suspension", HoStockBuilder.Load(), builder =>
            {
                foreach (var top in new[] { a, b })
                foreach (int s in new[] { -1, 1 })
                    builder.Hanger(new V(top.x, -.18f, .18f * s), top + new V(0, .026f, .112f * s));
            });
        }

        static void Bridge(Transform root)
        {
            Prop(root, "Truss 4m");
            const float y = -.18f + HoFixtureGeometry.ClampCentreY;
            Lamp(root, "bridge/01", HoFixtureModel.Beam, new V(-1.54f, y, .18f), true, -17, 41);
            Lamp(root, "bridge/02", HoFixtureModel.Par7, new V(-.90f, y, .18f), true, 8, 28);
            Lamp(root, "bridge/03", HoFixtureModel.Strobe, new V(0, y, .18f), true, 0, 15);
            Lamp(root, "bridge/04", HoFixtureModel.Par7, new V(.90f, y, .18f), true, -8, 28);
            Lamp(root, "bridge/05", HoFixtureModel.Beam, new V(1.54f, y, .18f), true, 17, 41);
        }

        static void LightStand(Transform root)
        {
            Prop(root, "Light Stand");
            const float y = HoStructureBuilder.LightStandHeight + HoFixtureGeometry.ClampCentreY;
            Lamp(root, "stand/01", HoFixtureModel.Par7, new V(-.73f, y, 0), true, 19, 12);
            Lamp(root, "stand/02", HoFixtureModel.Par, new V(-.235f, y, 0), true, 6, 20);
            Lamp(root, "stand/03", HoFixtureModel.Par, new V(.235f, y, 0), true, -6, 20);
            Lamp(root, "stand/04", HoFixtureModel.Par7, new V(.73f, y, 0), true, -19, 12);
        }

        static void Edge(Transform root)
        {
            // Repeat at 2.6 m pitch. Both central banks remain independently addressable.
            Lamp(root, "edge/01", HoFixtureModel.Foot5, new V(-1.05f, 0, 0), false, 0, 9);
            Lamp(root, "edge/02", HoFixtureModel.Par, new V(-.68f, 0, 0), false, 0, 52);
            Lamp(root, "edge/03", HoFixtureModel.TwinBar, V.zero, false, 0, 13);
            Lamp(root, "edge/04", HoFixtureModel.Par, new V(.68f, 0, 0), false, 0, 52);
            Lamp(root, "edge/05", HoFixtureModel.Foot5, new V(1.05f, 0, 0), false, 0, 9);
        }
    }
}
