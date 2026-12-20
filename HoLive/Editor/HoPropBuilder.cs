using System;
using System.IO;
using System.Linq;
using HoLive.Fixtures;
using HoLive.Structures;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using V = UnityEngine.Vector3;

namespace HoLive.Editor
{
    /// <summary>Static stage equipment. Baked prefabs need no runtime builder or update loop.</summary>
    public static class HoPropBuilder
    {
        public const string Folder = HoStockBuilder.Root + "/Prefabs/Props";
        const string MeshFolder = "Meshes/Props/";

        public static void Bake()
        {
            var library = HoStockBuilder.Load();
            HoStockBuilder.CreateFolder(Folder);
            HoStockBuilder.CreateFolder(HoStockBuilder.Root + "/Meshes/Props");
            var zero = V.zero;
            var q = Quaternion.identity;
            Prop("Wedge Monitor", b => b.WedgeMonitor(zero, q));
            Prop("Tripod PA", b => b.TripodPA(zero, q));
            Prop("Light Stand", b => b.LightStand(zero, q));
            Prop("Amp Half Stack", b => b.AmpStack(zero, q, 1));
            Prop("Amp Full Stack", b => b.AmpStack(zero, q, 2));
            Prop("Road Case", b => b.RoadCase(zero, q));
            Prop("Platform Cart", b => b.PlatformCart(zero, q));
            Prop("Crowd Barrier", b => b.CrowdBarrier(zero, q));
            Prop("Line Array 6", b => b.LineArray(zero, q, 6, .68f, 3, 5));
            Prop("Line Array 12", b => b.LineArray(zero, q, 12, .90f, 1, 3));
            Prop("Bass Cabinet", b => b.BassCabinet(new V(0, .6f, .38f), q, 1));
            Prop("Truss 2m", b => b.Span(V.left, V.right));
            Prop("Truss 4m", b => b.Span(V.left * 2, V.right * 2));
            Prop("Vocal Mic", b => b.VocalMic(zero, q));
            var stand = new GameObject("Mic Stand");
            try
            {
                Part(stand.transform, stand.name, library, b => b.MicStand(zero, q));
                var clip = new GameObject("Clip");
                clip.transform.SetParent(stand.transform, false);
                clip.transform.localPosition = HoStructureBuilder.MicStandPivot;
                clip.transform.localRotation = Quaternion.Euler(-20, 0, 0);
                Part(clip.transform, "Mic Clip", library, b => b.MicClip(zero, q));
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Vocal Mic.prefab");
                var mic = (GameObject)PrefabUtility.InstantiatePrefab(source, clip.transform);
                mic.transform.localPosition = HoStructureBuilder.MicGripOffset;
                mic.transform.localRotation = q;
                SavePrefab(stand);
            }
            finally { Object.DestroyImmediate(stand); }
            HoKitBuilder.Bake();
            AssetDatabase.SaveAssets();

            void Prop(string label, Action<HoStructureBuilder> build)
            {
                var go = new GameObject(label);
                try
                {
                    Part(go.transform, label, library, build);
                    SavePrefab(go);
                }
                finally { Object.DestroyImmediate(go); }
            }
        }

        static void SavePrefab(GameObject root)
        {
            string path = Folder + "/" + root.name + ".prefab";
            if (!PrefabUtility.SaveAsPrefabAsset(root, path)) throw new IOException(path);
        }

        internal static void Part(Transform owner, string label, HoFixtureLibrary stock, Action<HoStructureBuilder> build)
        {
            var group = owner.gameObject.AddComponent<LODGroup>();
            var levels = new LOD[2];
            for (int i = 0; i < 2; i++)
            {
                var b = new HoStructureBuilder(i == 1, preserveFinishes: true);
                build(b);
                string name = label + (i == 0 ? "" : " Compact");
                var part = b.Build(name);
                var mesh = HoStockBuilder.Save(part.Mesh, MeshFolder + name + ".asset");
                var level = new GameObject("LOD" + i);
                level.transform.SetParent(owner, false);
                level.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = level.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = part.Slots.Select(slot => stock.finishes[(int)slot]).ToArray();
                levels[i] = new LOD(i == 0 ? .18f : 0, new Renderer[] { renderer });
            }
            group.SetLODs(levels);
            group.RecalculateBounds();
        }
    }
}
